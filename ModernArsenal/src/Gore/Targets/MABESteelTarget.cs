using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>
    /// Steel plate target block entity. SERVER: reacts to bullets (<see cref="IShotReactive"/>) and explosions, keeps the persisted
    /// state (plate knocked down towards +1 / -1, a repaint counter), resets itself after <c>resetSeconds</c> and on right-click,
    /// sends one <see cref="TargetFxPacket"/> per shot (all its pellets on this plate summed). CLIENT: owns the plate renderer (pendulum) and the lead marks, reacts to the
    /// packet with sparks, sound, a kick and a mark attached to the plate.
    /// </summary>
    public class MABESteelTarget : BlockEntity, IShotReactive, IExplosionReactive, ITargetFxReceiver
    {
        private const int MaxMarks = 12;
        // plate box in shape space (1/16 block): x0, x1, y0, y1, z0, z1, pivot xyz (defaults match shapes/block/target/steeltarget-*.json)
        private float[] plate = { 3.5f, 12.5f, 3f, 12f, 7.5f, 8.5f, 8f, 3.5f, 8f };

        public int DownDir { get; private set; }
        private int paint;
        private int lastPaint;
        private long resetCallback;
        private float toppleImpulse = 30f;
        private float resetSeconds = 6f;

        public bool Gone { get; private set; }
        public SteelPlateRenderer Renderer { get; private set; }
        private ICoreClientAPI capi;
        private readonly List<int> marks = new List<int>();
        private bool applied;

        private float RotY => Block?.Shape?.rotateY ?? 0f;

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            Gone = false;
            JsonObject at = Block?.Attributes;
            if (at != null)
            {
                float[] pl = at["plate"]?.AsArray<float>();
                if (pl != null && pl.Length >= 9) plate = pl;
                toppleImpulse = at["toppleImpulse"].AsFloat(30f);
                resetSeconds = at["resetSeconds"].AsFloat(6f);
            }
            if (api.Side == EnumAppSide.Server)
            {
                if (DownDir != 0) ScheduleReset(resetSeconds * 0.5f);   // a plate that was down when the chunk saved stands up soon
                return;
            }
            capi = api as ICoreClientAPI;
            try
            {
                string shapePath = at?["plateShape"].AsString("modernarsenal:shapes/block/target/steeltarget-plate.json");
                Shape shape = Shape.TryGet(api, new AssetLocation(shapePath));
                MeshData mesh = null;
                if (shape != null) capi.Tesselator.TesselateShape(Block, shape, out mesh);
                Renderer = new SteelPlateRenderer(capi, Pos, mesh, RotY, new[] { plate[6], plate[7], plate[8] }, TargetUtil.AtlasTexId(capi, Block, "plate"));
                capi.Event.RegisterRenderer(Renderer, EnumRenderStage.Opaque, "matarget-steel");
                Renderer.SetDown(DownDir, true);
                applied = true;
                lastPaint = paint;
            }
            catch (Exception e) { SafeRun.Warn(api.Logger, "client.target.steel.init", "Steel target renderer failed", e); }
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            DownDir = tree.GetInt("down");
            paint = tree.GetInt("paint");
            if (capi != null && Renderer != null)
            {
                if (paint != lastPaint) { lastPaint = paint; ClearMarks(); }
                Renderer.SetDown(DownDir, !applied);
                applied = true;
            }
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            tree.SetInt("down", DownDir);
            tree.SetInt("paint", paint);
        }

        public override void OnBlockRemoved()
        {
            CleanUp();
            base.OnBlockRemoved();
        }

        public override void OnBlockUnloaded()
        {
            CleanUp();
            base.OnBlockUnloaded();
        }

        private void CleanUp()
        {
            Gone = true;
            if (Api?.Side == EnumAppSide.Server)
            {
                if (resetCallback != 0) { Api.Event.UnregisterCallback(resetCallback); resetCallback = 0; }
                return;
            }
            ClearMarks();
            if (Renderer != null && capi != null)
            {
                capi.Event.UnregisterRenderer(Renderer, EnumRenderStage.Opaque);
                Renderer.Dispose();
                Renderer = null;
            }
        }

        // ------------------------------------------------------------------ server

        private bool OnPlate(double rx, double ry, double rz, out double lx, out double ly, out double lz)
        {
            TargetUtil.ToShapeSpace(RotY, rx - 0.5, rz - 0.5, out lx, out lz);
            ly = ry * 16.0;
            const double tol = 0.6;
            return lx >= plate[0] - tol && lx <= plate[1] + tol && ly >= plate[2] - tol && ly <= plate[3] + tol && lz >= plate[4] - 1.2 && lz <= plate[5] + 1.2;
        }

        /// <summary>
        /// review-2026-12: all pellets of one shot on this plate become ONE packet (it was one per pellet: nine dings and spark bursts
        /// for a buckshot load). The impulse is the sum (a stand hit counts 15 %), the main hit point the nearest pellet on the plate,
        /// the other plate pellets ride along as lead marks. Topple keeps the per-pellet rule (TargetUtil.SummarizeSteel).
        /// </summary>
        public void OnShotHits(GoreShotContext shot, IReadOnlyList<GoreBlockHit> hits, CaliberProfile profile)
        {
            if (!(Api is ICoreServerAPI sapi) || hits == null) return;
            int n = 0;
            foreach (GoreBlockHit h in hits) if (h?.HitWorld != null) n++;
            if (n == 0) return;
            var used = new GoreBlockHit[n];
            var rel = new double[n * 3];
            var onPlate = new bool[n];
            var dist = new double[n];
            int k = 0;
            bool up = DownDir == 0;   // the state at the start of the shot (a topple by this shot does not turn later pellets into stand pings)
            foreach (GoreBlockHit h in hits)
            {
                if (h?.HitWorld == null) continue;
                double rx = h.HitWorld.X - Pos.X, ry = h.HitWorld.Y - Pos.InternalY, rz = h.HitWorld.Z - Pos.Z;
                used[k] = h;
                rel[k * 3] = rx; rel[k * 3 + 1] = ry; rel[k * 3 + 2] = rz;
                onPlate[k] = up && OnPlate(rx, ry, rz, out _, out _, out _);
                dist[k] = h.Distance;
                k++;
            }
            float impulse = TargetUtil.ImpulseFor(shot, profile);
            TargetUtil.SteelShot s = TargetUtil.SummarizeSteel(onPlate, dist, impulse, toppleImpulse);
            int m = s.Main;
            Vec3d dir = used[m].Dir ?? new Vec3d(0, 0, 1);
            TargetUtil.DirToShapeSpace(RotY, dir.X, dir.Z, out _, out double dirLocalZ);

            var p = new TargetFxPacket
            {
                X = Pos.X, Y = Pos.Y, Z = Pos.Z, Kind = TargetKind.SteelHit,
                HitX = (float)rel[m * 3], HitY = (float)rel[m * 3 + 1], HitZ = (float)rel[m * 3 + 2],
                DirX = (float)dir.X, DirY = (float)dir.Y, DirZ = (float)dir.Z,
                Impulse = s.Impulse,   // a hit on the stand only pings (15 %)
                Seed = sapi.World.Rand.Next(),
                Caliber = (byte)(profile?.Class ?? CaliberClass.None),
                Hits = n,
            };
            if (s.PlateHits > 1)
            {
                int extra = Math.Min(s.PlateHits - 1, TargetUtil.MaxExtraMarks);
                var marks = new float[extra * 3];
                int j = 0;
                for (int i = 0; i < n && j < extra; i++)
                {
                    if (i == m || !onPlate[i]) continue;
                    marks[j * 3] = (float)rel[i * 3]; marks[j * 3 + 1] = (float)rel[i * 3 + 1]; marks[j * 3 + 2] = (float)rel[i * 3 + 2];
                    j++;
                }
                p.Marks = marks;
            }
            if (s.Topple)
            {
                Topple(dirLocalZ >= 0 ? 1 : -1);
                p.Kind = TargetKind.SteelTopple;
            }
            TargetUtil.SendFx(sapi, p, Pos.dimension);
        }

        public void OnExplosionNear(GoreExplosionContext blast, float strength)
        {
            if (!(Api is ICoreServerAPI sapi) || DownDir != 0 || strength < 0.25f) return;
            Topple(sapi.World.Rand.Next(2) == 0 ? 1 : -1);
            var p = new TargetFxPacket
            {
                X = Pos.X, Y = Pos.Y, Z = Pos.Z, Kind = TargetKind.SteelTopple,
                HitX = 0.5f, HitY = 0.4f, HitZ = 0.5f, DirX = 0f, DirY = 0f, DirZ = 1f,
                Impulse = 60f * strength, Seed = sapi.World.Rand.Next(), Caliber = (byte)CaliberClass.Explosive,
            };
            if (blast?.Center != null)
            {
                double dx = Pos.X + 0.5 - blast.Center.X, dy = Pos.InternalY + 0.5 - blast.Center.Y, dz = Pos.Z + 0.5 - blast.Center.Z, l = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy + dz * dz));
                p.DirX = (float)(dx / l); p.DirY = (float)(dy / l); p.DirZ = (float)(dz / l);
            }
            TargetUtil.SendFx(sapi, p, Pos.dimension);
        }

        private void Topple(int dir)
        {
            DownDir = dir;
            MarkDirty();
            ScheduleReset(resetSeconds);
        }

        private void ScheduleReset(float seconds)
        {
            if (resetCallback != 0) Api.Event.UnregisterCallback(resetCallback);
            resetCallback = Api.Event.RegisterCallback(dt =>
            {
                resetCallback = 0;
                try { Reset(); }
                catch (System.Exception e) { SafeRun.Warn(Api?.Logger, "server.steeltarget-reset", "Steel target reset failed", e); }   // v06-reliability: a throwing callback is re-raised by the event manager
            }, (int)(seconds * 1000f));
        }

        /// <summary>Stands the plate up again and repaints it (marks cleared on the clients). No-op on the client (the server answers).</summary>
        public void Reset()
        {
            if (Api == null || Api.Side != EnumAppSide.Server) return;
            if (resetCallback != 0) { Api.Event.UnregisterCallback(resetCallback); resetCallback = 0; }
            DownDir = 0;
            paint++;
            MarkDirty();
            ModernArsenal.Shared.SoundUtil.PlayTunedAt(Api.World, new AssetLocation("game:sounds/block/heavymetal-hit"), Pos.X + 0.5, Pos.InternalY + 0.5, Pos.Z + 0.5, null, true, 24f, 0.5f);
        }

        // ------------------------------------------------------------------ client

        public void OnTargetFx(TargetFxPacket p)
        {
            if (capi == null || Renderer == null || p == null) return;
            double wx = Pos.X + p.HitX, wy = Pos.InternalY + p.HitY, wz = Pos.Z + p.HitZ;   // review-2026-12: world positions use InternalY
            TargetUtil.DirToShapeSpace(RotY, p.DirX, p.DirZ, out _, out double dirLocalZ);
            bool onPlate = OnPlate(p.HitX, p.HitY, p.HitZ, out double lx, out double ly, out _);
            float sign = dirLocalZ >= 0 ? 1f : -1f;
            var rng = new GoreRng(p.Seed);

            // review-2026-12: one packet per shot; Hits pellets (0 from an older server = 1), the further plate pellets in Marks
            int hits = Math.Max(1, p.Hits);
            int extraMarks = p.Marks != null ? p.Marks.Length / 3 : 0;
            int plateHits = onPlate ? 1 + extraMarks : 0;
            float pellet = TargetUtil.PelletImpulse(p.Impulse, hits, plateHits);
            if (p.Kind == TargetKind.SteelTopple)
            {
                Renderer.SetDown(sign > 0 ? 1 : -1, false);
                TargetUtil.PlayAt(capi, GoreIds.SndSteelDing, wx, wy, wz, 1f, 64f);
                TargetUtil.PlayAt(capi, GoreIds.SndSteelTopple, Pos.X + 0.5, Pos.InternalY + 0.4, Pos.Z + 0.5, 1f, 48f);
            }
            else
            {
                if (onPlate) Renderer.Kick(sign * TargetUtil.ShotKick(pellet, plateHits));
                float size = onPlate ? 1f : 0.35f;
                TargetUtil.PlayAt(capi, GoreIds.SndSteelDing, wx, wy, wz, GameMath.Clamp(0.5f + p.Impulse * 0.02f, 0.5f, 1f) * size + 0.2f, 56f);
            }
            TargetFx.Sparks(capi, wx, wy, wz, -p.DirX, -p.DirY, -p.DirZ, TargetUtil.SteelSparks(p.Kind == TargetKind.SteelTopple, p.Impulse, hits), ref rng);

            if (onPlate && GoreClientServices.Decals != null && GoreSettings.BulletHoles)
            {
                float zOff = sign > 0 ? plate[4] - 0.12f : plate[5] + 0.12f;     // bullet moving +Z strikes the -Z face
                float markSize = GameMath.Clamp(0.16f + pellet * 0.006f, 0.16f, 0.4f);   // per pellet (the packet impulse is the shot's sum)
                AddMark(lx, ly, zOff, sign, markSize, ref rng);
                for (int i = 0; i < extraMarks; i++)
                {
                    if (!OnPlate(p.Marks[i * 3], p.Marks[i * 3 + 1], p.Marks[i * 3 + 2], out double mx, out double my, out _)) continue;
                    AddMark(mx, my, zOff, sign, markSize, ref rng);
                }
            }
        }

        private void AddMark(double lx, double ly, float zOff, float sign, float markSize, ref GoreRng rng)
        {
            var anchor = new PlateAnchor(capi, this, (float)lx, (float)ly, zOff, sign < 0, rng.Range(0f, 6.283f), markSize);
            int h = GoreClientServices.Decals.AddAttached(anchor, new AttachedDecalSpec { Set = "lead-splash", Variant = rng.Next(3), Color = ColorUtil.WhiteArgb, Lifetime = 0f, Age = 0f });
            if (h > 0)
            {
                marks.Add(h);
                while (marks.Count > MaxMarks) { GoreClientServices.Decals.RemoveAttached(marks[0]); marks.RemoveAt(0); }
            }
        }

        private void ClearMarks()
        {
            IGoreDecals d = GoreClientServices.Decals;
            if (d != null) foreach (int h in marks) d.RemoveAttached(h);
            marks.Clear();
        }
    }
}
