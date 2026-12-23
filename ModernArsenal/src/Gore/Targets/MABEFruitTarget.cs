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
    /// Ballistic gel and melon target block entity. SERVER: small rounds leave a hole (client side) and a jiggle, heavy rounds
    /// (class &gt;= FullPower, slugs, buckshot within 4 blocks, explosions) or enough small hits burst the block: it is removed
    /// without drops and a burst packet is sent. CLIENT: a short scale wobble (extra copy of the block mesh) on hits.
    /// </summary>
    public class MABEFruitTarget : BlockEntity, IShotReactive, IExplosionReactive, ITargetFxReceiver
    {
        private int hits;
        private int maxHits = 3;
        private bool gel;
        private FruitJiggleRenderer jiggle;
        private ICoreClientAPI capi;

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            JsonObject at = Block?.Attributes;
            gel = at?["kind"].AsString("melon") == "gel";
            maxHits = at?["hits"].AsInt(3) ?? 3;
            capi = api as ICoreClientAPI;
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            hits = tree.GetInt("hits");
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            tree.SetInt("hits", hits);
        }

        public override void OnBlockRemoved()
        {
            DisposeJiggle();
            base.OnBlockRemoved();
        }

        public override void OnBlockUnloaded()
        {
            DisposeJiggle();
            base.OnBlockUnloaded();
        }

        private void DisposeJiggle()
        {
            if (jiggle == null || capi == null) return;
            capi.Event.UnregisterRenderer(jiggle, EnumRenderStage.Opaque);
            jiggle.Dispose();
            jiggle = null;
        }

        // ------------------------------------------------------------------ server

        /// <summary>
        /// review-2026-12: all pellets of one shot on this target are one hit packet or one burst (it was a packet per pellet). Each
        /// pellet still counts against the hit budget; buckshot within 4 blocks bursts it as before. The main hit point is the nearest
        /// pellet, the burst size grows with the summed impulse.
        /// </summary>
        public void OnShotHits(GoreShotContext shot, IReadOnlyList<GoreBlockHit> pellets, CaliberProfile profile)
        {
            if (!(Api is ICoreServerAPI sapi) || pellets == null) return;
            CaliberClass cls = profile?.Class ?? CaliberClass.Intermediate;
            GoreBlockHit main = null;
            int n = 0;
            bool heavy = TargetUtil.IsHeavy(cls);
            foreach (GoreBlockHit h in pellets)
            {
                if (h?.HitWorld == null) continue;
                n++;
                if (main == null || h.Distance < main.Distance) main = h;
                if (cls == CaliberClass.Buckshot && h.Distance <= 4.0) heavy = true;
            }
            if (main == null) return;
            bool burst = TargetUtil.FruitBursts(ref hits, maxHits, n, heavy);
            Vec3d dir = main.Dir ?? new Vec3d(0, 0, 1);
            float impulse = TargetUtil.ImpulseFor(shot, profile) * n;
            var p = new TargetFxPacket
            {
                X = Pos.X, Y = Pos.Y, Z = Pos.Z,
                Kind = burst ? (gel ? TargetKind.GelBurst : TargetKind.MelonBurst) : (gel ? TargetKind.GelHit : TargetKind.MelonHit),
                HitX = (float)(main.HitWorld.X - Pos.X), HitY = (float)(main.HitWorld.Y - Pos.InternalY), HitZ = (float)(main.HitWorld.Z - Pos.Z),
                DirX = (float)dir.X, DirY = (float)dir.Y, DirZ = (float)dir.Z,
                Impulse = burst ? GameMath.Clamp(impulse / 20f, 0.6f, 3f) : 0.3f,
                Seed = sapi.World.Rand.Next(), Caliber = (byte)cls, Hits = n,
            };
            Finish(sapi, p, burst, shot?.Shooter);
        }

        public void OnExplosionNear(GoreExplosionContext blast, float strength)
        {
            if (!(Api is ICoreServerAPI sapi) || strength < 0.15f) return;
            var p = new TargetFxPacket
            {
                X = Pos.X, Y = Pos.Y, Z = Pos.Z, Kind = gel ? TargetKind.GelBurst : TargetKind.MelonBurst,
                HitX = 0.5f, HitY = 0.4f, HitZ = 0.5f, DirX = 0f, DirY = 1f, DirZ = 0f,
                Impulse = 1f + 2f * strength, Seed = sapi.World.Rand.Next(), Caliber = (byte)CaliberClass.Explosive,
            };
            if (blast?.Center != null)
            {
                double dx = Pos.X + 0.5 - blast.Center.X, dy = Pos.InternalY + 0.5 - blast.Center.Y, dz = Pos.Z + 0.5 - blast.Center.Z, l = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy + dz * dz));
                p.DirX = (float)(dx / l); p.DirY = (float)(dy / l); p.DirZ = (float)(dz / l);
            }
            Finish(sapi, p, true, (blast?.Shooter as EntityPlayer)?.Player);
        }

        private void Finish(ICoreServerAPI sapi, TargetFxPacket p, bool burst, IPlayer cause)
        {
            if (burst && !TargetUtil.MayBreak(sapi, Pos, cause))
            {
                // inside somebody else's land claim: the target takes the hit but is not destroyed
                burst = false;
                p.Kind = gel ? TargetKind.GelHit : TargetKind.MelonHit;
                p.Impulse = 0.3f;
            }
            TargetUtil.SendFx(sapi, p, Pos.dimension);
            if (burst) sapi.World.BlockAccessor.SetBlock(0, Pos);   // no drops: the target is destroyed (the packet carries the position, no BE needed)
            else MarkDirty();
        }

        // ------------------------------------------------------------------ client (hit / jiggle; bursts are handled by TargetFx without the BE)

        public void OnTargetFx(TargetFxPacket p)
        {
            if (capi == null || p == null) return;
            try
            {
                if (jiggle == null)
                {
                    capi.Tesselator.TesselateBlock(Block, out MeshData mesh);
                    jiggle = new FruitJiggleRenderer(capi, Pos, mesh, TargetUtil.AtlasTexId(capi, Block, gel ? "gel" : "rind"));
                    capi.Event.RegisterRenderer(jiggle, EnumRenderStage.Opaque, "matarget-fruit");
                }
                jiggle.Start(gel ? 0.05f : 0.08f);
                double wx = Pos.X + p.HitX, wy = Pos.InternalY + p.HitY, wz = Pos.Z + p.HitZ;   // review-2026-12: world positions use InternalY
                var rng = new GoreRng(p.Seed);
                TargetFx.Droplets(capi, wx, wy, wz, -p.DirX, -p.DirY, -p.DirZ, gel, 4 + Math.Min(8, 2 * Math.Max(0, p.Hits - 1)), ref rng);   // review-2026-12: one packet per shot, more droplets for more pellets
                TargetUtil.PlayAt(capi, GoreIds.SndFleshHit, wx, wy, wz, 0.5f, 24f);
            }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.target.fruit.jiggle", "Fruit target jiggle failed", e); }
        }
    }

    /// <summary>Draws a slightly larger copy of the block for 0.15 s after a hit (scale wobble). Registered on the first hit.</summary>
    public sealed class FruitJiggleRenderer : IRenderer, IDisposable
    {
        private const float Duration = 0.15f;
        private readonly ICoreClientAPI capi;
        private readonly BlockPos pos;
        private readonly int texId;
        private MeshRef meshRef;
        private readonly Matrixf mat = new Matrixf();
        private float t = Duration, amp;

        public double RenderOrder => GoreIds.RenderOrderTargets;
        public int RenderRange => 40;

        public FruitJiggleRenderer(ICoreClientAPI capi, BlockPos pos, MeshData mesh, int texId)
        {
            this.capi = capi;
            this.pos = pos.Copy();
            this.texId = texId;
            if (mesh != null) meshRef = capi.Render.UploadMesh(mesh);
        }

        public void Start(float amplitude) { t = 0f; amp = amplitude; }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (meshRef == null || t >= Duration) return;
            t += Math.Min(dt, 0.05f);
            float k = 1f - t / Duration;
            float s = 1f + amp * Math.Abs((float)Math.Sin(t / Duration * Math.PI * 3f)) * k;
            IRenderAPI rpi = capi.Render;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos; if (cam == null) return;   // v06r-gorebal GORE-7
            rpi.GlDisableCullFace();
            rpi.GlToggleBlend(true, EnumBlendMode.Standard);
            IStandardShaderProgram prog = rpi.PreparedStandardShader(pos.X, pos.InternalY, pos.Z, null);   // review-2026-12: InternalY (light lookup, camera space)
            prog.Tex2D = texId;
            prog.ModelMatrix = mat.Identity()
                .Translate((float)(pos.X - cam.X), (float)(pos.InternalY - cam.Y), (float)(pos.Z - cam.Z))
                .Translate(0.5f, 0f, 0.5f).Scale(s, 1f + (s - 1f) * 0.6f, s).Translate(-0.5f, 0f, -0.5f).Values;
            prog.ViewMatrix = rpi.CameraMatrixOriginf;
            prog.ProjectionMatrix = rpi.CurrentProjectionMatrix;
            rpi.RenderMesh(meshRef);
            prog.Stop();
        }

        public void Dispose()
        {
            meshRef?.Dispose();
            meshRef = null;
        }
    }
}
