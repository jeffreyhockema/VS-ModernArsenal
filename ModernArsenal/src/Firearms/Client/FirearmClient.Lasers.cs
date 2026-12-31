using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Laser sight beams for the local player and for other nearby players holding a gun with a laser attachment.
    /// v0.600: the beams are drawn from the Opaque stage right after the entities (<see cref="LaserStage"/>, order 0.5, before the line
    /// renderer at 0.95), so in third person (and for every other player) the beam starts at the laser emitter of the gun as it is
    /// drawn this frame: the player's model matrix, the RightHand attachment pose and the gun's tpHandTransform, the same chain
    /// EntityShapeRenderer.RenderItem uses. With the gun shouldered (aim pose) the dot sits where the shot goes (the look ray); with it
    /// lowered (hold / sprint / reload / draw / stab poses) the beam runs along the barrel like a real laser. First person starts at the
    /// emitter of the view-model gun. The old eye-relative frame (MountPoints.ToWorld) is only the fallback.
    /// </summary>
    public partial class FirearmClient
    {
        private const double LaserRange = 48;
        private const float OtherLaserScanRange = 64f;
        private const string CtxLaserDraw = "client.lasers.draw";

        /// <summary>Other players holding a laser gun, with the beam start on their gun (shape units; refreshed every 500 ms).</summary>
        private readonly List<(long id, Vec3f pt)> otherLasers = new List<(long, Vec3f)>();
        /// <summary>v0.500: the laser traces (block + precise entity) run at most every <see cref="LaserTraceMs"/> per beam; in between the
        /// dot stays at the traced distance along the current aim line, so it never trails the crosshair.</summary>
        private const long LaserTraceMs = 50;
        private readonly Dictionary<long, (long ms, double dist)> laserDist = new Dictionary<long, (long, double)>();
        private SimpleParticleProperties laserDot;
        /// <summary>The local gun's beam start (shape units) and the stack it was computed for.</summary>
        private Vec3f ownLaserPt;
        private ItemStack ownLaserFor;
        /// <summary>Emitter centre on the front of each laser attachment shape (attachment shape units), by item code.</summary>
        private readonly Dictionary<string, Vec3f> emitterByItem = new Dictionary<string, Vec3f>();
        private LaserStage laserStage;

        /// <summary>Opaque-stage hook: the entity model matrices of this frame are ready (entities render at 0.4).</summary>
        private sealed class LaserStage : IRenderer
        {
            private readonly FirearmClient fc;
            private readonly System.Action draw;
            public LaserStage(FirearmClient fc) { this.fc = fc; draw = fc.DrawLasersFrame; }
            public double RenderOrder => 0.5;
            public int RenderRange => 999;
            public void OnRenderFrame(float dt, EnumRenderStage stage) => SafeRun.Guard(fc.capi.Logger, CtxLaserDraw, draw);
            public void Dispose() { }
        }

        private void StartLaserStage()
        {
            laserStage = new LaserStage(this);
            capi.Event.RegisterRenderer(laserStage, EnumRenderStage.Opaque, "modernarsenal-lasers");
        }

        private void StopLaserStage()
        {
            if (laserStage == null) return;
            capi.Event.UnregisterRenderer(laserStage, EnumRenderStage.Opaque);
            laserStage = null;
        }

        /// <summary>Every 500 ms: which other players currently hold a laser gun (FirearmStats.Compute is too costly per frame).</summary>
        private void RefreshOtherLasers(float dt)
        {
            otherLasers.Clear();
            IClientPlayer me = capi.World?.Player;
            if (me?.Entity == null) return;
            float r2 = OtherLaserScanRange * OtherLaserScanRange;
            foreach (IPlayer pl in capi.World.AllOnlinePlayers)
            {
                if (pl == me || pl.Entity is not EntityAgent agent || !agent.Alive) continue;
                if (agent.Pos.SquareDistanceTo(me.Entity.Pos.XYZ) > r2) continue;
                ItemStack held = (Tripod.TripodHooks.MannedGunSlot(agent) ?? agent.RightHandItemSlot)?.Itemstack;   // v052-gapfix: a gunner on a tripod holds the tripod gun
                if (held?.Collectible is not MAItemFirearm) continue;
                if (!AttachmentUtil.HasAnyAttachment(held)) continue;
                if (!FirearmStats.Compute(held, capi.World).Laser) continue;
                FirearmProps op = FirearmProps.FromStack(held);
                if (op.Valid) otherLasers.Add((agent.EntityId, LaserPoint(held, Mounts.Get(op))));
            }
        }

        private void DrawLasersFrame()
        {
            IClientPlayer plr = capi.World?.Player;
            if (plr?.Entity == null) return;
            DrawLasers(plr);
        }

        private void DrawLasers(IClientPlayer plr)
        {
            EntityPlayer ent = plr.Entity;
            if (props != null && stats != null && stats.Laser && ent.Alive && stack != null)
            {
                Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
                Vec3d fwd = AimMath.Forward(ent.Pos.Pitch, ent.Pos.Yaw);
                GunMounts m = Mounts.Get(props);
                Vec3f lp = OwnLaserPoint(m);
                bool fp = plr.CameraMode == EnumCameraMode.FirstPerson;
                if (!fp && Tripod.TripodHooks.TryGunLine(ent, m.Muzzle, out Vec3d tStart, out Vec3d tDir))   // v052-gapfix: third person on a tripod: from the mounted gun along its barrel
                {
                    // one trace per frame along the barrel (the eye ray must not fill the shared distance cache first: the dot sat at the eye distance)
                    Vec3d end = LaserEnd(tStart, tDir, ent.EntityId, withEntities: true);
                    Fx.Lines.AddLaser(tStart, end, FirearmEffects.LaserColor);
                    SpawnDot(end, tDir);
                }
                else if (!fp && TryTpGunPoint(ent, stack, lp, out Vec3d gStart, out Vec3d gDir))   // v0.600: third person: from the drawn gun
                {
                    DrawTpBeam(ent, props, gStart, gDir, eye, fwd, true);
                }
                else
                {
                    // The dot sits where the crosshair points; the beam starts at the gun (first person: the view-model emitter).
                    Vec3d end = LaserEnd(eye, fwd, ent.EntityId, withEntities: true);
                    Vec3d start = GunPointWorld(m, eye, ent.Pos.Pitch, ent.Pos.Yaw, lp, fp);
                    if (ReferenceEquals(lp, m.Muzzle)) start.Add(0, fp && ViewModelActive ? -0.012 : -0.03, 0);   // no emitter found: just under the muzzle (pre-0.600)
                    Fx.Lines.AddLaser(start, end, FirearmEffects.LaserColor);
                    SpawnDot(end, fwd);
                }
            }

            if (otherLasers.Count == 0) return;
            foreach ((long id, Vec3f pt) in otherLasers)
            {
                if (capi.World.GetEntityById(id) is not EntityAgent other || !other.Alive) continue;
                ItemStack held = (Tripod.TripodHooks.MannedGunSlot(other) ?? other.RightHandItemSlot)?.Itemstack;
                FirearmProps op = FirearmProps.FromStack(held);
                if (!op.Valid) continue;
                GunMounts om = Mounts.Get(op);
                if (Tripod.TripodHooks.TryGunLine(other, om.Muzzle, out Vec3d gStart, out Vec3d gDir))   // v052-gapfix: another player manning a tripod
                {
                    Vec3d gEnd = LaserEnd(gStart, gDir, other.EntityId, withEntities: false);
                    Fx.Lines.AddLaser(gStart, gEnd, FirearmEffects.LaserColor);
                    SpawnDot(gEnd, gDir);
                    continue;
                }
                Vec3d eye = other.Pos.XYZ.Add(other.LocalEyePos);
                Vec3d fwd = AimMath.Forward(other.Pos.Pitch, other.Pos.Yaw);
                if (TryTpGunPoint(other, held, pt, out Vec3d hStart, out Vec3d hDir))   // v0.600: from the gun as drawn
                {
                    DrawTpBeam(other, op, hStart, hDir, eye, fwd, false);
                    continue;
                }
                Vec3d end = LaserEnd(eye, fwd, other.EntityId, withEntities: false);
                Vec3d start = MountPoints.ToWorld(om, eye, other.Pos.Pitch, other.Pos.Yaw, om.Muzzle, false, 0f);
                Fx.Lines.AddLaser(start, end, FirearmEffects.LaserColor);
                SpawnDot(end, fwd);
            }
        }

        /// <summary>
        /// Third-person beam from the drawn emitter. Shouldered (aim pose, also right after a shot): to the look-ray hit, where the shot
        /// goes. Lowered (any other gun pose): along the barrel.
        /// </summary>
        private void DrawTpBeam(EntityAgent e, FirearmProps p, Vec3d start, Vec3d dir, Vec3d eye, Vec3d fwd, bool withEntities)
        {
            bool lowered = LoweredPose(e.AnimManager, p);
            Vec3d end = lowered ? LaserEnd(start, dir, e.EntityId, withEntities) : LaserEnd(eye, fwd, e.EntityId, withEntities);
            Fx.Lines.AddLaser(start, end, FirearmEffects.LaserColor);
            SpawnDot(end, lowered ? dir : fwd);
        }

        /// <summary>True when the gun's third-person pose is a lowered one (hold, sprint, reload, draw, stab), not the aim pose.</summary>
        private static bool LoweredPose(IAnimationManager am, FirearmProps p)
        {
            if (am == null || p?.AimAnimation == null || am.IsAnimationActive(p.AimAnimation)) return false;
            return Active(am, p.HoldAnimation) || Active(am, p.SprintAnimation) || Active(am, p.ReloadAnimation)
                   || Active(am, p.DrawAnimation) || Active(am, p.StabAnimation);
        }

        private static bool Active(IAnimationManager am, string code) => code != null && code != TpPose.Fallback && am.IsAnimationActive(code);

        // ------------------------------------------------------------------ the emitter on the gun

        private Vec3f OwnLaserPoint(GunMounts m)
        {
            // the stack object changes with every server sync (also when attachments change); the lookup is cheap enough for that
            if (ReferenceEquals(stack, ownLaserFor) && ownLaserPt != null) return ownLaserPt;
            ownLaserFor = stack;
            ownLaserPt = LaserPoint(stack, m);
            return ownLaserPt;
        }

        /// <summary>
        /// The beam start on a gun (gun shape units): the front of the laser attachment's "emitter" element, placed at the gun's mount
        /// point for the attachment's slot (as Gunsmith/AttachmentRenderer and the view model place it). Falls back to the muzzle.
        /// </summary>
        private Vec3f LaserPoint(ItemStack gun, GunMounts m)
        {
            foreach (string slot in ArsenalAttr.Slots)
            {
                ItemStack att = AttachmentUtil.GetAttachment(gun, slot, capi.World);
                if (att?.Item == null || !AttachmentProps.FromStack(att).Laser) continue;
                float[] mp = slot == ArsenalAttr.SlotUnderbarrel ? m.Underbarrel : slot == ArsenalAttr.SlotOptic ? m.Optic
                    : slot == ArsenalAttr.SlotMuzzle ? m.MuzzleAttach : null;
                Vec3f em = EmitterOf(att.Item);
                if (mp == null || mp.Length < 3 || em == null) break;
                float k = AttachmentProps.FromStack(att).ScaleFor(FirearmProps.FromStack(gun).Category);   // v0.700
                return new Vec3f(mp[0] + em.X * k, mp[1] + em.Y * k, mp[2] + em.Z * k);
            }
            return m.Muzzle;
        }

        private Vec3f EmitterOf(Item item)
        {
            string key = item.Code.ToString();
            if (emitterByItem.TryGetValue(key, out Vec3f v)) return v;
            v = null;
            try
            {
                Shape shape = item.Shape?.Base == null ? null : capi.TesselatorManager.GetCachedShape(item.Shape.Base);
                ShapeElement el = shape?.GetElementByName("emitter");
                if (el?.From != null && el.To != null)
                    v = new Vec3f((float)el.To[0], (float)(el.From[1] + el.To[1]) / 2f, (float)(el.From[2] + el.To[2]) / 2f);
            }
            catch (System.Exception e) { SafeRun.Warn(capi.Logger, "client.lasers.emitter", "Laser emitter lookup failed for " + key, e); }
            emitterByItem[key] = v;
            return v;
        }

        // ------------------------------------------------------------------ the gun as drawn in third person

        private readonly Matrixf tpGunMat = new Matrixf();
        private readonly Vec4f tpIn = new Vec4f(), tpA = new Vec4f(), tpB = new Vec4f();

        /// <summary>
        /// World position of a gun shape point (and the barrel direction, shape +X) on the gun held by <paramref name="e"/>, as drawn
        /// in third person this frame: EntityShapeRenderer.RenderItem's matrix chain (model matrix, RightHand attachment pose, the
        /// tpHandTransform). Call from the Opaque stage after the entity renderer. False when the entity was not drawn.
        /// </summary>
        private bool TryTpGunPoint(EntityAgent e, ItemStack held, Vec3f pt, out Vec3d at, out Vec3d dir)
        {
            at = dir = null;
            if (held?.Collectible == null || e == null || !e.IsRendered) return false;
            if (e.Properties?.Client?.Renderer is not EntityShapeRenderer er || er.ModelMat == null) return false;
            IAnimationManager am = e.AnimManager;
            if (am?.ActiveAnimationsByAnimCode != null && am.ActiveAnimationsByAnimCode.ContainsKey("lie")) return false;
            AttachmentPointAndPose apap = am?.Animator?.GetAttachmentPointPose("RightHand");
            AttachmentPoint ap = apap?.AttachPoint;
            if (ap == null || apap.AnimModelMatrix == null) return false;
            ModelTransform t = held.Collectible.TpHandTransform;
            if (t == null) return false;
            t = t.EnsureDefaultValues();
            FastVec3f o = t.Origin, tr = t.Translation, r = t.Rotation, s = t.ScaleXYZ;
            tpGunMat.Set(er.ModelMat).Mul(apap.AnimModelMatrix)
                .Translate(o.X, o.Y, o.Z)
                .Scale(s.X, s.Y, s.Z)
                .Translate(ap.PosX / 16.0 + tr.X, ap.PosY / 16.0 + tr.Y, ap.PosZ / 16.0 + tr.Z)
                .Rotate((float)(ap.RotationX + r.X) * GameMath.DEG2RAD, (float)(ap.RotationY + r.Y) * GameMath.DEG2RAD, (float)(ap.RotationZ + r.Z) * GameMath.DEG2RAD)
                .Translate(-o.X, -o.Y, -o.Z);
            tpIn.Set(pt.X / 16f, pt.Y / 16f, pt.Z / 16f, 1f);
            Mat4f.MulWithVec4(tpGunMat.Values, tpIn, tpA);
            tpIn.Set((pt.X + 16f) / 16f, pt.Y / 16f, pt.Z / 16f, 1f);
            Mat4f.MulWithVec4(tpGunMat.Values, tpIn, tpB);
            double dx = tpB.X - tpA.X, dy = tpB.Y - tpA.Y, dz = tpB.Z - tpA.Z, len = System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (!(len > 1e-6) || float.IsNaN(tpA.X)) return false;
            Vec3d cam = capi.World.Player.Entity.CameraPos;   // the origin of the camera-relative model matrices
            at = new Vec3d(cam.X + tpA.X, cam.Y + tpA.Y, cam.Z + tpA.Z);
            dir = new Vec3d(dx / len, dy / len, dz / len);
            return true;
        }

        // ------------------------------------------------------------------ trace and dot

        private Vec3d LaserEnd(Vec3d eye, Vec3d fwd, long ownerId, bool withEntities)
        {
            long now = capi.ElapsedMilliseconds;
            if (!laserDist.TryGetValue(ownerId, out var c) || now - c.ms >= LaserTraceMs || now < c.ms)
            {
                BlockTraceResult bt = ShotTracer.TraceBlocks(capi.World, eye, fwd, LaserRange, null);
                double dist = bt.Distance;
                if (withEntities)
                {
                    EntitySelection es = ShotTracer.TraceEntity(capi.World, eye, fwd, bt.Distance, ownerId, null);
                    if (es != null) dist = eye.DistanceTo(ShotTracer.HitPoint(es));
                }
                if (laserDist.Count > 64) laserDist.Clear();
                c = (now, dist);
                laserDist[ownerId] = c;
            }
            return eye.AddCopy(fwd.X * c.dist, fwd.Y * c.dist, fwd.Z * c.dist);
        }

        /// <summary>
        /// The red dot on the surface. v0.600: its size grows with the distance from the viewer (a quad particle is 0.25 blocks times
        /// the size: 0.1 was 2.5 cm, a few pixels hidden under the crosshair), so it reads as a dot of roughly 10-14 px up close and
        /// stays visible at range.
        /// </summary>
        private void SpawnDot(Vec3d at, Vec3d fwd)
        {
            laserDot ??= new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(255, 255, 40, 40), new Vec3d(), new Vec3d(),
                new Vec3f(), new Vec3f(), 0.04f, 0f, 0.1f, 0.12f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                WithTerrainCollision = false,
            };
            EntityPlayer me = capi.World.Player?.Entity;
            double d = me == null ? 5 : at.DistanceTo(me.Pos.X + me.LocalEyePos.X, me.Pos.InternalY + me.LocalEyePos.Y, me.Pos.Z + me.LocalEyePos.Z);   // review-2026-12: InternalY, like at
            float size = (float)GameMath.Clamp(0.3 + 0.025 * d, 0.3, 1.5);
            laserDot.MinSize = size;
            laserDot.MaxSize = size;
            laserDot.MinPos = at.AddCopy(-fwd.X * 0.03, -fwd.Y * 0.03, -fwd.Z * 0.03);
            capi.World.SpawnParticles(laserDot);
        }
    }
}
