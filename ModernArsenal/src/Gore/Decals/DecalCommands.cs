using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// Client dev command <c>.madecals</c>: count | stats | clear | test [set] | impact [caliber] [n] | scorch [radius] |
    /// attach [set] | fill [n]. Everything works on the looked-at block face / entity.
    /// </summary>
    public sealed class DecalCommands
    {
        private readonly ICoreClientAPI capi;
        private readonly GoreDecals decals;
        private readonly DecalRenderer renderer;
        private readonly BlockDecalStore blocks;
        private readonly AttachedDecalStore attached;
        private readonly DecalAtlas atlas;
        private readonly Random rand = new Random();
        private readonly List<int> testHandles = new List<int>();

        public DecalCommands(ICoreClientAPI capi, GoreDecals decals, DecalRenderer renderer, BlockDecalStore blocks, AttachedDecalStore attached, DecalAtlas atlas)
        {
            this.capi = capi;
            this.decals = decals;
            this.renderer = renderer;
            this.blocks = blocks;
            this.attached = attached;
            this.atlas = atlas;
        }

        public void Register()
        {
            CommandArgumentParsers parsers = capi.ChatCommands.Parsers;
            capi.ChatCommands.Create("madecals")
                .WithDescription("Modern Arsenal decals: count | stats | clear | test [set] | impact [caliber] [n] | scorch [radius] | attach [set] | fill [n] | reloadshaders")
                .WithArgs(parsers.OptionalWord("sub"), parsers.OptionalAll("args"))
                .HandleWith(args =>
                {
                    try { return Run((args[0] as string)?.ToLowerInvariant() ?? "count", (args[1] as string) ?? ""); }
                    catch (Exception e) { return TextCommandResult.Error("madecals failed: " + e.Message); }
                });
        }

        internal TextCommandResult Run(string sub, string rest)
        {
            string[] a = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            switch (sub)
            {
                case "count":
                    return TextCommandResult.Success(string.Format("{0} block decals ({1} pieces, cap {2}), {3} attached; shader {4}{5}",
                        blocks.Count, blocks.Pieces, GoreSettings.MaxDecals, attached.Count, renderer.ShaderOk ? "ok" : "OFF", atlas.IsPlaceholder ? ", placeholder atlas" : ""));
                case "stats":
                    return TextCommandResult.Success(string.Format("decals {0} / pieces {1} / static indices {2} / rebuilds {3} / attached {4} (drawn {5}) / lifetime {6:0}s / lod {7:0}",
                        blocks.Count, blocks.Pieces, blocks.IndexCount, blocks.Rebuilds, attached.Count, attached.DrawnLastFrame, GoreSettings.DecalLifetime, GoreSettings.LodDistance));
                case "clear":
                    decals.ClearAll();
                    testHandles.Clear();
                    return TextCommandResult.Success("Decals cleared.");
                case "test": return Test(a.Length > 0 ? a[0] : null);
                case "impact": return Impact(a);
                case "scorch": return Scorch(a);
                case "attach": return Attach(a.Length > 0 ? a[0] : "hole-wood");
                case "reloadshaders":
                    bool ok = capi.Shader.ReloadShaders();
                    return TextCommandResult.Success("Shaders reloaded (" + ok + "), decal shader " + (renderer.ShaderOk ? "ok" : "OFF"));
                case "fill": return Fill(a.Length > 0 && int.TryParse(a[0], out int n) ? n : 250);
                default: return TextCommandResult.Error("Unknown subcommand. count | stats | clear | test [set] | impact [caliber] [n] | scorch [radius] | attach [set] | fill [n]");
            }
        }

        /// <summary>The looked-at block face: an 8-block ray from the camera along the view (the vanilla selection can be stale right after a teleport or with the HUD hidden).</summary>
        /// <summary>The rendered eye: CameraPos is the feet, the eye offset lives in the camera matrix (eye = CameraPos - R^T t).</summary>
        private Vec3d Eye()
        {
            float[] m = capi.Render.CameraMatrixOriginf;
            return capi.World.Player.Entity.CameraPos.AddCopy(-(m[0] * m[12] + m[1] * m[13] + m[2] * m[14]), -(m[4] * m[12] + m[5] * m[13] + m[6] * m[14]), -(m[8] * m[12] + m[9] * m[13] + m[10] * m[14]));
        }

        private BlockSelection Sel()
        {
            EntityPlayer pe = capi.World.Player?.Entity;
            if (pe == null) return null;
            Vec3d from = Eye();
            // the rendered view direction (camera matrix, column-major: forward = -row 2)
            float[] v = capi.Render.CameraMatrixOriginf;
            Vec3d to = from.AddCopy(-v[2] * 8.0, -v[6] * 8.0, -v[10] * 8.0);
            BlockSelection hit = null;
            EntitySelection es = null;
            IBlockAccessor ba = capi.World.BlockAccessor;
            capi.World.RayTraceForSelection(from, to, ref hit, ref es, (p, b) => (b.GetCollisionBoxes(ba, p)?.Length ?? 0) > 0, e => false);
            if (GoreDecals.Trace) capi.Logger.Notification("[ModernArsenal] madecals ray from {0} dir {1:0.00},{2:0.00},{3:0.00} -> {4} {5}", from, -v[2], -v[6], -v[10], hit?.Position, hit?.Face?.Code);
            return hit ?? capi.World.Player?.CurrentBlockSelection;
        }

        private TextCommandResult Test(string set)
        {
            BlockSelection bs = Sel();
            if (bs == null) return TextCommandResult.Error("Look at a block face.");
            DecalClipper.Axes(bs.Face, out int k, out int tu, out int tv);
            Vec3d hit = bs.FullPosition;
            var sets = new List<string>();
            if (set != null) sets.Add(set);
            else foreach (string s in atlas.Index.Sets.Keys) sets.Add(s);
            sets.Sort(StringComparer.Ordinal);
            int placed = 0, i = 0;
            int cols = set != null ? Math.Max(1, atlas.VariantCount(set)) : (int)Math.Ceiling(Math.Sqrt(sets.Count));
            float step = set != null ? 0.45f : 0.42f;
            foreach (string s in sets)
            {
                int vars = set != null ? atlas.VariantCount(s) : 1;
                for (int v = 0; v < vars; v++, i++)
                {
                    int cx = i % cols, cy = i / cols;
                    double du = (cx - (cols - 1) * 0.5) * step, dv = -(cy - 0.5) * step;
                    Vec3d p = hit.Clone();
                    Add(p, tu, du); Add(p, tv, dv);
                    BlockPos bp = new BlockPos((int)Math.Floor(p.X), (int)Math.Floor(p.Y), (int)Math.Floor(p.Z), bs.Position.dimension);
                    // keep the block layer of the face
                    if (k == 0) bp.X = bs.Position.X; else if (k == 1) bp.Y = bs.Position.Y; else bp.Z = bs.Position.Z;
                    var spec = new BlockDecalSpec
                    {
                        Pos = bp, Face = bs.Face, Point = p, Size = s == "scorch" ? 0.4f : s.StartsWith("smear") ? 0.22f : 0.36f, RotDeg = 0f,
                        Kind = KindOf(s), Set = s, Variant = v, Seed = rand.Next(), Stretch = s.StartsWith("smear") || s.StartsWith("graze") ? 2f : 1f,
                        StretchDir = s.StartsWith("smear") ? new Vec3f(0, -1, 0) : null,
                    };
                    if (decals.AddBlockDecal(spec)) placed++;
                }
            }
            return TextCommandResult.Success("Stamped " + placed + " decals.");
        }

        private static void Add(Vec3d p, int axis, double d)
        {
            if (axis == 0) p.X += d; else if (axis == 1) p.Y += d; else p.Z += d;
        }

        public static DecalKind KindOf(string set)
        {
            if (set.StartsWith("hole-") || set == "lead-splash") return DecalKind.BulletHole;
            if (set == "scorch") return DecalKind.Scorch;
            if (set.StartsWith("drip-")) return DecalKind.Drip;
            if (set.StartsWith("smear-")) return DecalKind.Smear;
            if (set.StartsWith("pool-")) return DecalKind.Pool;
            return DecalKind.Splat;
        }

        private TextCommandResult Impact(string[] a)
        {
            BlockSelection bs = Sel();
            if (bs == null) return TextCommandResult.Error("Look at a block face.");
            CaliberClass cal = CaliberClass.Intermediate;
            if (a.Length > 0 && !Enum.TryParse(a[0], true, out cal)) cal = CaliberClass.Intermediate;
            int n = a.Length > 1 && int.TryParse(a[1], out int nn) ? GameMath.Clamp(nn, 1, 300) : 1;
            Vec3d eye = Eye();
            for (int i = 0; i < n; i++)
            {
                Vec3d hit = bs.FullPosition.Clone();
                if (i > 0)
                {
                    DecalClipper.Axes(bs.Face, out _, out int tu, out int tv);
                    Add(hit, tu, (rand.NextDouble() - 0.5) * 1.4);
                    Add(hit, tv, (rand.NextDouble() - 0.5) * 1.4);
                }
                Vec3d dir = hit.SubCopy(eye).Normalize();
                BlockPos bp = bs.Position;
                if (i > 0)
                {
                    DecalClipper.Axes(bs.Face, out int k, out _, out _);
                    bp = new BlockPos((int)Math.Floor(hit.X - bs.Face.Normali.X * 0.01), (int)Math.Floor(hit.Y - bs.Face.Normali.Y * 0.01), (int)Math.Floor(hit.Z - bs.Face.Normali.Z * 0.01), bs.Position.dimension);
                }
                decals.OnBulletImpact(hit, dir, bp, bs.Face, cal);
            }
            return TextCommandResult.Success("Impact x" + n + " (" + cal + ").");
        }

        private TextCommandResult Scorch(string[] a)
        {
            BlockSelection bs = Sel();
            if (bs == null) return TextCommandResult.Error("Look at a block face.");
            float r = a.Length > 0 && float.TryParse(a[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float rr) ? rr : 5f;
            Vec3d c = bs.FullPosition.AddCopy(bs.Face.Normalf.X * 0.6, bs.Face.Normalf.Y * 0.6, bs.Face.Normalf.Z * 0.6);
            decals.OnExplosion(c, r, rand.Next());
            return TextCommandResult.Success("Scorch r=" + r + ".");
        }

        private TextCommandResult Fill(int n)
        {
            BlockSelection bs = Sel();
            if (bs == null) return TextCommandResult.Error("Look at a block face.");
            return Impact(new[] { "Intermediate", n.ToString() });
        }

        private TextCommandResult Attach(string set)
        {
            EntitySelection es = capi.World.Player?.CurrentEntitySelection;
            if (es?.Entity == null) return TextCommandResult.Error("Look at an entity.");
            Vec3d eye = Eye();
            Vec3d hit = es.Position.AddCopy(es.HitPosition);
            Vec3d dir = hit.SubCopy(eye).Normalize();
            var anchor = new TestEntityAnchor(capi, es.Entity, hit, dir, 0.18f);
            int h = decals.AddAttached(anchor, new AttachedDecalSpec { Set = set, Variant = rand.Next(8), Color = 0, Lifetime = 0, Age = 0 });
            if (h == 0) return TextCommandResult.Error("Refused (unknown set '" + set + "' or decals off).");
            testHandles.Add(h);
            return TextCommandResult.Success("Attached " + set + " to " + es.Entity.Code + " (handle " + h + ").");
        }
    }

    /// <summary>
    /// Test anchor: a point on an entity's selection box, fixed in the entity's yaw frame (follows its position and body yaw).
    /// W3's WoundAnchor is the real thing (element space); this only exercises the attached-decal path.
    /// </summary>
    public sealed class TestEntityAnchor : IDecalAnchor
    {
        private readonly ICoreClientAPI capi;
        private readonly Entity e;
        private readonly double lx, ly, lz;      // local offset (entity yaw frame)
        private readonly double nx, ny, nz;      // local outward normal
        private readonly float size;
        private readonly Vec3d pos = new Vec3d();

        public TestEntityAnchor(ICoreClientAPI capi, Entity e, Vec3d hitWorld, Vec3d dir, float size)
        {
            this.capi = capi;
            this.e = e;
            this.size = size;
            double yaw = Yaw();
            double ox = hitWorld.X - e.Pos.X, oy = hitWorld.Y - e.Pos.Y, oz = hitWorld.Z - e.Pos.Z;
            Rot(ox, oz, -yaw, out lx, out lz); ly = oy;
            // the face of the selection box the ray hit gives the outward normal
            Cuboidf b = e.SelectionBox;
            double bx = ox, by = oy, bz = oz;
            double[] d = { Math.Abs(bx - b.X1), Math.Abs(bx - b.X2), Math.Abs(by - b.Y1), Math.Abs(by - b.Y2), Math.Abs(bz - b.Z1), Math.Abs(bz - b.Z2) };
            int best = 0; for (int i = 1; i < 6; i++) if (d[i] < d[best]) best = i;
            double wx = best == 0 ? -1 : best == 1 ? 1 : 0, wy = best == 2 ? -1 : best == 3 ? 1 : 0, wz = best == 4 ? -1 : best == 5 ? 1 : 0;
            Rot(wx, wz, -yaw, out nx, out nz); ny = wy;
        }

        private double Yaw() => e is EntityAgent ag ? ag.BodyYaw : e.Pos.Yaw;

        private static void Rot(double x, double z, double a, out double rx, out double rz)
        {
            double c = Math.Cos(a), s = Math.Sin(a);
            rx = x * c + z * s;
            rz = -x * s + z * c;
        }

        public Vec3d Position
        {
            get
            {
                Rot(lx, lz, Yaw(), out double wx, out double wz);
                pos.Set(e.Pos.X + wx, e.Pos.Y + ly, e.Pos.Z + wz);
                return pos;
            }
        }

        public bool Dead => e == null || !capi.World.LoadedEntities.ContainsKey(e.EntityId);

        public bool TryGetMatrix(float[] m)
        {
            if (e == null) return false;
            double yaw = Yaw();
            Rot(lx, lz, yaw, out double wx, out double wz);
            Rot(nx, nz, yaw, out double wnx, out double wnz);
            double wny = ny;
            Vec3d cam = capi.World.Player.Entity.CameraPos;
            // tangent: any vector perpendicular to the normal
            double tx, ty, tz;
            if (Math.Abs(wny) > 0.9) { tx = 1; ty = 0; tz = 0; } else { tx = -wnz; ty = 0; tz = wnx; }
            double tl = Math.Sqrt(tx * tx + ty * ty + tz * tz); tx /= tl; ty /= tl; tz /= tl;
            double bx = wny * tz - wnz * ty, by = wnz * tx - wnx * tz, bz = wnx * ty - wny * tx;
            for (int i = 0; i < 16; i++) m[i] = 0;
            m[0] = (float)(tx * size); m[1] = (float)(ty * size); m[2] = (float)(tz * size);
            m[4] = (float)(bx * size); m[5] = (float)(by * size); m[6] = (float)(bz * size);
            m[8] = (float)wnx; m[9] = (float)wny; m[10] = (float)wnz;
            m[12] = (float)(e.Pos.X + wx - cam.X); m[13] = (float)(e.Pos.Y + ly - cam.Y); m[14] = (float)(e.Pos.Z + wz - cam.Z);
            m[15] = 1;
            return true;
        }
    }
}
