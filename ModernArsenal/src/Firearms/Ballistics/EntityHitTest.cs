using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Body;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>How an entity hit was decided (v0.5 precise hits).</summary>
    public enum EntityHitKind
    {
        /// <summary>The ray struck a shape element of the posed model.</summary>
        Model,
        /// <summary>The ray passed within the HitForgiveness margin of an element (counted as a hit on that element's surface).</summary>
        Margin,
        /// <summary>No usable shape (or PreciseHits off): the selection box decided, as before 0.5.</summary>
        Box,
    }

    /// <summary>
    /// v0.5: everything the narrow phase learned about one bullet-vs-entity hit, for damage (headshot by part) and gore (the exact
    /// surface point, element and side, so the wound goes where the round struck without a second raycast).
    /// </summary>
    public sealed class EntityModelHit
    {
        public Entity Entity;
        public EntityHitKind Kind;
        /// <summary>Hit point relative to entity.Pos (X, InternalY, Z), like EntitySelection.HitPosition.</summary>
        public Vec3d HitRel;
        /// <summary>Unit outward world normal of the struck side (null for box hits).</summary>
        public Vec3d Normal;
        /// <summary>Distance from the ray origin.</summary>
        public double Distance;
        /// <summary>Struck element index in the flattened shape (-1 for box hits) and its name.</summary>
        public int Element = -1;
        public string ElementName;
        /// <summary>Gore part code of the struck element (null = torso / not part of a severable part).</summary>
        public string Part;
        /// <summary>The struck element lies in the creature's headshot zone (part map / heuristic).</summary>
        public bool Head;
        /// <summary>True when <see cref="Head"/> came from the model; false = the old selection-box rule decided.</summary>
        public bool HeadByPart;

        internal BodyShapeInfo Info;
        internal ElementHit Surface;
        internal bool HasSurface;

        /// <summary>The wound placement for this hit (a drawn side at the impact), when it was computed for the same shape.</summary>
        internal bool TryGetSurface(BodyShapeInfo info, out ElementHit hit)
        {
            hit = Surface;
            return HasSurface && info != null && ReferenceEquals(info, Info);
        }
    }

    /// <summary>An EntitySelection from <see cref="ShotTracer.TraceEntity"/> that carries the precise hit (v0.5).</summary>
    public class PreciseEntitySelection : EntitySelection
    {
        public EntityModelHit Model;
    }

    /// <summary>
    /// v0.5 narrow phase of the bullet trace. The selection box (axis-aligned, square footprint, not yawed: the polar bear's is 2.9
    /// blocks tall around a 1.3-block body) is only the broad phase; a hit counts when the ray strikes a solid element of the
    /// creature's POSED shape, each element grown by HitForgiveness. The pose and the flattened shape come from the gore body code
    /// (BodyShapeInfo: cached per shape tree; ServerPose: live poses for players / corpses, a shadow animator for living creatures,
    /// the client's own animator for prediction) and are cached per entity for one tick, so the pellets of a shotgun shell and the
    /// wound placement after the damage reuse them. Per thread (singleplayer runs the server and the client in one process).
    /// Never throws: an entity whose shape cannot be used falls back to its box (one Warning per entity code).
    /// </summary>
    internal static class EntityHitTest
    {
        public enum Result { Hit, Miss, NoShape }

        /// <summary>Extra slack (blocks) around the model's rest extent in the broad phase (animations reach a bit further).</summary>
        public const float BroadSlack = 0.3f;
        /// <summary>A drawn side this close behind the solid entry still counts as "where the round struck" (fur fringes, inset sides).</summary>
        private const double DrawnSlack = 0.35;
        /// <summary>Snap distance for the wound of an exact hit through a side that is not drawn (a few centimetres).</summary>
        public const float ExactSnap = 0.12f;
        /// <summary>Pose cache lifetime: shorter than one server tick (33 ms).</summary>
        private const long FreshMs = 30;
        private const int MaxRigs = 16;

        private sealed class Rig
        {
            public long EntityId;
            public long StampMs;
            public double X, Y, Z;
            public float Yaw, Pitch, Roll;
            public bool Alive;
            public string[] Severed;
            public BodyShapeInfo Info;
            public float[] Mats = new float[16 * 64];
            public readonly float[] Model = new float[16];
            public readonly ElementRaycast Ray = new ElementRaycast();
            public bool[] Skip = new bool[64];
            public ServerPose.Source Pose;
            public long LastUse;
        }

        /// <summary>Per shape tree: the headshot zone and the rest extent used by the broad phase.</summary>
        internal sealed class ShapeData
        {
            public bool[] HeadZone;
            /// <summary>false = no zone could be found (the box rule decides headshots); true with no element set = no weak spot.</summary>
            public bool HasHeadZone;
            public string HeadSource;
            public int SolidCount;
        }

        private struct RecentHit { public long EntityId; public double X, Y, Z; public bool Head; public long Ms; }

        private sealed class State
        {
            public readonly Dictionary<long, Rig> Rigs = new Dictionary<long, Rig>();
            public ServerPose Pose;
            public readonly RecentHit[] Recent = new RecentHit[32];
            public int RecentNext;
            public long Calls, NarrowTests, RigBuilds;
            public double NarrowMs;
        }

        [ThreadStatic] private static State state;
        private static State S => state ??= new State();

        private static readonly ConditionalWeakTable<BodyShapeInfo, ShapeData> shapeData = new ConditionalWeakTable<BodyShapeInfo, ShapeData>();
        private static readonly HashSet<string> warned = new HashSet<string>();

        // ------------------------------------------------------------------ narrow phase

        /// <summary>
        /// The precise test of one ray against one entity. <paramref name="origin"/> world (InternalY), <paramref name="dir"/>
        /// normalized, <paramref name="maxDist"/> blocks. <see cref="Result.NoShape"/>: use the box.
        /// </summary>
        public static Result Test(Entity e, Vec3d origin, Vec3d dir, double maxDist, float margin, out EntityModelHit hit)
        {
            hit = null;
            try
            {
                Rig rig = GetRig(e, out string why);
                if (rig == null) { WarnOnce(e, why); return Result.NoShape; }
                State st = S;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                st.NarrowTests++;
                double ox = origin.X - e.Pos.X, oy = origin.Y - e.Pos.InternalY, oz = origin.Z - e.Pos.Z;
                bool any = Narrow(rig.Info, rig.Ray, rig.Skip, ox, oy, oz, dir.X, dir.Y, dir.Z, maxDist, margin, out hit);
                st.NarrowMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (!any) return Result.Miss;
                hit.Entity = e;
                Remember(e, hit);
                return Result.Hit;
            }
            catch (Exception ex)
            {
                WarnOnce(e, "exception: " + ex.Message);
                return Result.NoShape;
            }
        }

        /// <summary>
        /// Pure narrow phase on a prepared body (entity-relative ray). Also used by the unit tests and the hit-test diagnostic.
        /// </summary>
        internal static bool Narrow(BodyShapeInfo info, ElementRaycast ray, bool[] skip, double ox, double oy, double oz, double dx, double dy, double dz, double maxDist, float margin, out EntityModelHit hit)
        {
            hit = null;
            if (!ray.CastSolid(info, ox, oy, oz, dx, dy, dz, maxDist, skip, Math.Max(0f, margin), out ElementHit solidHit, out bool exact)) return false;
            hit = new EntityModelHit { Kind = exact ? EntityHitKind.Model : EntityHitKind.Margin, Info = info, Element = solidHit.Element };
            // the wound placement: the drawn side the round runs into right there, else the closest drawn side facing the shooter
            // within a few centimetres (exact hit through an undrawn side) or within the margin (a margin hit)
            double maxT = Math.Min(maxDist, solidHit.T + DrawnSlack);
            float snap = exact ? ExactSnap : margin + 0.05f;
            double px = solidHit.WX, py = solidHit.WY, pz = solidHit.WZ;
            int sEl = solidHit.Element, sFace = solidHit.Face;
            if (ray.Cast(info, ox, oy, oz, dx, dy, dz, maxT, skip, snap, out ElementHit drawn))
            {
                bool snapped = drawn.Near;
                if (exact) drawn.Near = false;   // the round did strike the body: not a snapped mark (graze test, head bursts)
                hit.Surface = drawn;
                hit.HasSurface = true;
                // a direct drawn hit is what the shooter sees; a margin hit sits on the drawn side it was snapped to
                if (!snapped || !exact) { px = drawn.WX; py = drawn.WY; pz = drawn.WZ; sEl = drawn.Element; sFace = drawn.Face; }
            }
            else if (ray.Valid(solidHit.Element))
            {
                hit.Surface = solidHit;
                hit.HasSurface = true;
            }
            hit.HitRel = new Vec3d(px, py, pz);
            double vx = px - ox, vy = py - oy, vz = pz - oz;
            hit.Distance = Math.Sqrt(vx * vx + vy * vy + vz * vz);
            ray.WorldNormal(sEl, sFace, out double nx, out double ny, out double nz);
            hit.Normal = new Vec3d(nx, ny, nz);
            hit.ElementName = info.Elements[solidHit.Element].Name;
            hit.Part = info.PartOfElement(solidHit.Element)?.Code;
            ShapeData sd = DataFor(info);
            hit.HeadByPart = sd.HasHeadZone;
            hit.Head = sd.HasHeadZone && sd.HeadZone[solidHit.Element];
            return true;
        }

        // ------------------------------------------------------------------ per-entity pose cache

        private static Rig GetRig(Entity e, out string why)
        {
            why = null;
            State st = S;
            long now = e.World?.ElapsedMilliseconds ?? 0;
            string[] severed = GoreAttr.GetSevered(e);
            float yaw = e is EntityPlayer ep ? ep.BodyYaw : e.Pos.Yaw;
            if (st.Rigs.TryGetValue(e.EntityId, out Rig rig) && rig.Info != null && Math.Abs(now - rig.StampMs) <= FreshMs
                && rig.X == e.Pos.X && rig.Y == e.Pos.InternalY && rig.Z == e.Pos.Z && rig.Yaw == yaw && rig.Pitch == e.Pos.Pitch && rig.Roll == e.Pos.Roll
                && rig.Alive == e.Alive && ReferenceEquals(rig.Severed, severed))
            {
                rig.LastUse = now;
                return rig;
            }

            BodyShapeInfo info = InfoFor(e, out why);
            if (info == null) return null;
            if (DataFor(info).SolidCount == 0) { why = "no solid shape elements"; return null; }

            if (rig == null)
            {
                if (st.Rigs.Count >= MaxRigs)
                {
                    long oldId = 0, oldMs = long.MaxValue;
                    foreach (var kv in st.Rigs) if (kv.Value.LastUse < oldMs) { oldMs = kv.Value.LastUse; oldId = kv.Key; }
                    st.Rigs.Remove(oldId);
                }
                rig = new Rig { EntityId = e.EntityId };
                st.Rigs[e.EntityId] = rig;
            }
            if (rig.Mats.Length < info.Count * 16) rig.Mats = new float[info.Count * 16];
            if (rig.Skip.Length < info.Count) rig.Skip = new bool[info.Count];
            st.Pose ??= new ServerPose(e.Api?.Logger);
            rig.Pose = st.Pose.Evaluate(e, info, rig.Mats, now);
            AimBend.ApplyServer(e, info, rig.Mats);   // v0.500: a player aiming up / down bends the torso on the server as every client draws it
            BodyMath.EntityModelMatrix(e, rig.Model);
            CompositeShape cs = e.Properties.Client.Shape;
            rig.Ray.Prepare(info, rig.Mats, rig.Model, cs?.offsetX ?? 0, cs?.offsetY ?? 0, cs?.offsetZ ?? 0);
            info.SeveredMask(severed, rig.Skip);
            rig.Info = info;
            rig.StampMs = now; rig.LastUse = now;
            rig.X = e.Pos.X; rig.Y = e.Pos.InternalY; rig.Z = e.Pos.Z;
            rig.Yaw = yaw; rig.Pitch = e.Pos.Pitch; rig.Roll = e.Pos.Roll;
            rig.Alive = e.Alive;
            rig.Severed = severed;
            st.RigBuilds++;
            return rig;
        }

        /// <summary>The flattened shape of an entity (same lookup as the gore body code), or null with the reason.</summary>
        internal static BodyShapeInfo InfoFor(Entity e, out string why)
        {
            why = null;
            EntityClientProperties cp = e.Properties?.Client;
            if (cp == null) { why = "no client properties"; return null; }
            string renderer = cp.RendererName;
            if (renderer != null && renderer.IndexOf("shape", StringComparison.OrdinalIgnoreCase) < 0) { why = "renderer " + renderer; return null; }
            AnimatorBase anim = e.AnimManager?.Animator as AnimatorBase;
            Shape loaded = cp.LoadedShapeForEntity;
            ShapeElement[] roots = anim?.RootElements ?? loaded?.Elements;
            if (roots == null || roots.Length == 0) { why = "shape not loaded or empty"; return null; }
            BodyShapeInfo info = BodyShapeInfo.For(e, roots, loaded?.Animations, e.Api?.Logger);
            if (info == null) why = "shape has no elements";
            return info;
        }

        /// <summary>
        /// BodyServer reuse: copies this tick's pose of the entity (computed by the bullet trace) when it is still valid for the same
        /// shape, so the wound placement does not evaluate the animator a second time.
        /// </summary>
        internal static bool TryCopyPose(Entity e, BodyShapeInfo info, float[] mats, out ServerPose.Source source)
        {
            source = ServerPose.Source.Rest;
            if (e == null || info == null || state == null) return false;
            if (!state.Rigs.TryGetValue(e.EntityId, out Rig rig) || !ReferenceEquals(rig.Info, info)) return false;
            long now = e.World?.ElapsedMilliseconds ?? 0;
            float yaw = e is EntityPlayer ep ? ep.BodyYaw : e.Pos.Yaw;
            if (Math.Abs(now - rig.StampMs) > FreshMs * 2 || rig.X != e.Pos.X || rig.Y != e.Pos.InternalY || rig.Z != e.Pos.Z || rig.Yaw != yaw) return false;
            if (mats.Length < info.Count * 16) return false;
            Array.Copy(rig.Mats, mats, info.Count * 16);
            source = rig.Pose;
            return true;
        }

        /// <summary>Diagnostic access: the prepared body of an entity (live pose), or null with the reason.</summary>
        internal static bool TryPrepared(Entity e, out BodyShapeInfo info, out ElementRaycast ray, out bool[] skip, out string pose, out string why)
        {
            info = null; ray = null; skip = null; pose = null;
            Rig rig = GetRig(e, out why);
            if (rig == null) return false;
            info = rig.Info; ray = rig.Ray; skip = rig.Skip; pose = rig.Pose.ToString();
            return true;
        }

        public static void Forget(long entityId) { state?.Rigs.Remove(entityId); state?.Pose?.Forget(entityId); }

        public static void Clear()
        {
            if (state == null) return;
            state.Rigs.Clear();
            state.Pose?.Clear();
        }

        public static string Stats()
        {
            State st = S;
            return string.Format("traces {0}, narrow tests {1} ({2:0.0} us avg), pose builds {3}", st.Calls, st.NarrowTests,
                st.NarrowTests == 0 ? 0 : st.NarrowMs * 1000.0 / st.NarrowTests, st.RigBuilds);
        }

        internal static void CountTrace() => S.Calls++;

        // ------------------------------------------------------------------ shape facts

        private static readonly Regex HeadNameRx = new Regex(@"head|skull|cranium", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex NeckRx = new Regex(@"^neck", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static ShapeData DataFor(BodyShapeInfo info) => shapeData.GetValue(info, Build);

        private static ShapeData Build(BodyShapeInfo info)
        {
            int n = info.Count;
            var d = new ShapeData { HeadZone = new bool[n] };
            for (int i = 0; i < n; i++) if (info.Solid != null && info.Solid[i]) d.SolidCount++;
            GorePartMap map = info.Map;
            if (map?.Headshot != null)
            {
                // explicit list ([] = no weak spot at all)
                foreach (string name in map.Headshot)
                    for (int i = 0; i < n; i++)
                        if (string.Equals(info.Elements[i].Name, name, StringComparison.OrdinalIgnoreCase)) MarkSubtree(info, i, d.HeadZone);
                d.HasHeadZone = true;
                d.HeadSource = map.Headshot.Length == 0 ? "none (map)" : "map headshot";
                return d;
            }
            // the head part(s), minus their neck elements when anything else is left
            bool any = false;
            foreach (BodyPart p in info.Parts)
            {
                if (!p.IsHead) continue;
                bool nonNeck = false;
                foreach (int i in p.Elements) if (!NeckRx.IsMatch(info.Elements[i].Name ?? "")) { nonNeck = true; break; }
                foreach (int i in p.Elements)
                    if (!nonNeck || !NeckRx.IsMatch(info.Elements[i].Name ?? "")) { d.HeadZone[i] = true; any = true; }
            }
            if (any) { d.HasHeadZone = true; d.HeadSource = info.Map != null ? "head part" : "head part (guessed)"; return d; }
            // no head part: element names (head, skull and everything below them)
            for (int i = 0; i < n; i++)
                if (HeadNameRx.IsMatch(info.Elements[i].Name ?? "")) { MarkSubtree(info, i, d.HeadZone); any = true; }
            d.HasHeadZone = any;
            d.HeadSource = any ? "element names" : "hitbox rule";
            return d;
        }

        private static void MarkSubtree(BodyShapeInfo info, int root, bool[] into)
        {
            into[root] = true;
            for (int i = root + 1; i < info.Count; i++)
            {
                if (!info.IsDescendant(i, root)) break;
                into[i] = true;
            }
        }

        // ------------------------------------------------------------------ broad phase

        /// <summary>
        /// The broad-phase box relative to entity.Pos: the selection box joined with the model's rest extent (any yaw: a cylinder of
        /// its horizontal reach), grown by <see cref="BroadSlack"/> + the margin. Parts of the model outside the selection box
        /// (heads, rumps) can be hit; everything else is rejected by the narrow phase. Null when the entity has no usable shape.
        /// </summary>
        internal static Cuboidd BroadBox(Entity e, float margin)
        {
            Cuboidf sb = e.SelectionBox;
            var box = sb != null ? new Cuboidd(sb.X1, sb.Y1, sb.Z1, sb.X2, sb.Y2, sb.Z2) : new Cuboidd(-0.5, 0, -0.5, 0.5, 1, 0.5);
            BodyShapeInfo info = InfoFor(e, out _);
            if (info == null) return box;
            Extent(e, info, out double r, out double y1, out double y2);
            double g = BroadSlack + margin;
            box.X1 = Math.Min(box.X1, -r) - g; box.X2 = Math.Max(box.X2, r) + g;
            box.Z1 = Math.Min(box.Z1, -r) - g; box.Z2 = Math.Max(box.Z2, r) + g;
            box.Y1 = Math.Min(box.Y1, y1) - g; box.Y2 = Math.Max(box.Y2, y2) + g;
            return box;
        }

        private sealed class ExtentData { public float Size; public float H; public double R, Y1, Y2; }
        private static readonly ConditionalWeakTable<BodyShapeInfo, ExtentData> extents = new ConditionalWeakTable<BodyShapeInfo, ExtentData>();

        private static void Extent(Entity e, BodyShapeInfo info, out double r, out double y1, out double y2)
        {
            float size = e.Properties?.Client?.Size ?? 1f;
            float h = e.SelectionBox?.Y2 ?? 1f;
            ExtentData x;
            lock (extents)
            {
                if (!extents.TryGetValue(info, out x) || x.Size != size || x.H != h)
                {
                    CompositeShape cs = e.Properties?.Client?.Shape;
                    x = new ExtentData { Size = size, H = h };
                    var m = new float[16];
                    BodyMath.ModelMatrix(m, e is EntityPlayer, 0f, 0f, 0f, cs?.rotateX ?? 0, cs?.rotateY ?? 0, cs?.rotateZ ?? 0, size, h);
                    ComputeExtent(info, info.RestMats, m, out x.R, out x.Y1, out x.Y2);
                    extents.Remove(info);
                    extents.Add(info, x);
                }
            }
            r = x.R; y1 = x.Y1; y2 = x.Y2;
        }

        /// <summary>Horizontal reach from the entity's axis and the height range of all solid element corners (pure; tests).</summary>
        internal static void ComputeExtent(BodyShapeInfo info, float[] poseMats, float[] model, out double r, out double y1, out double y2)
        {
            r = 0; y1 = double.MaxValue; y2 = double.MinValue;
            var w = new float[16];
            for (int i = 0; i < info.Count; i++)
            {
                if (info.Solid == null || !info.Solid[i]) continue;
                Mat4f.Mul(w, model, Slice(poseMats, i));
                for (int c = 0; c < 8; c++)
                {
                    double lx = (c & 1) != 0 ? info.SizeX[i] : 0, ly = (c & 2) != 0 ? info.SizeY[i] : 0, lz = (c & 4) != 0 ? info.SizeZ[i] : 0;
                    BodyMath.TransformPoint(w, lx, ly, lz, out double wx, out double wy, out double wz);
                    r = Math.Max(r, Math.Sqrt(wx * wx + wz * wz));
                    y1 = Math.Min(y1, wy); y2 = Math.Max(y2, wy);
                }
            }
            if (y1 > y2) { y1 = 0; y2 = 0; }
        }

        private static float[] Slice(float[] src, int i)
        {
            var o = new float[16];
            Array.Copy(src, i * 16, o, 0, 16);
            return o;
        }

        // ------------------------------------------------------------------ recent hits (headshot for callers that only have a point)

        private static void Remember(Entity e, EntityModelHit h)
        {
            State st = S;
            ref RecentHit r = ref st.Recent[st.RecentNext];
            st.RecentNext = (st.RecentNext + 1) % st.Recent.Length;
            r.EntityId = e.EntityId; r.X = h.HitRel.X; r.Y = h.HitRel.Y; r.Z = h.HitRel.Z; r.Head = h.Head && h.HeadByPart; r.Ms = e.World?.ElapsedMilliseconds ?? 0;
            if (!h.HeadByPart) r.Ms = long.MinValue;   // the box rule decides for this entity anyway
        }

        /// <summary>
        /// The precise headshot result of a recent hit on this entity at exactly this point (the target dummy only gets the damage
        /// source's HitPosition, which the shot code fills with the precise hit point).
        /// </summary>
        internal static bool RecentHead(Entity e, Vec3d hitRel, out bool head)
        {
            head = false;
            if (state == null || e == null || hitRel == null) return false;
            long now = e.World?.ElapsedMilliseconds ?? 0;
            foreach (RecentHit r in state.Recent)
            {
                if (r.EntityId != e.EntityId || r.Ms == long.MinValue || now - r.Ms > 1000) continue;
                if (Math.Abs(r.X - hitRel.X) < 1e-6 && Math.Abs(r.Y - hitRel.Y) < 1e-6 && Math.Abs(r.Z - hitRel.Z) < 1e-6) { head = r.Head; return true; }
            }
            return false;
        }

        // ------------------------------------------------------------------ logging

        private static void WarnOnce(Entity e, string why)
        {
            string code = e?.Code?.ToString() ?? "?";
            lock (warned) { if (!warned.Add(code)) return; }
            e?.Api?.Logger?.Warning("[ModernArsenal] Precise hits: {0} has no usable shape ({1}); bullets use its selection box instead.", code, why ?? "unknown");
        }
    }
}
