using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// Thrown frag / flash grenade. Passivephysics supplies gravity and collision; the SERVER reflects the velocity on impact
    /// (damped), plays the bounce sound and counts down the fuse that was already burning in the player's hand.
    /// The remaining fuse is kept in a field while it flies and written to WatchedAttributes only when the entity is saved (ToBytes), so it survives a chunk unload.
    /// </summary>
    public class MAEntityGrenade : Entity
    {
        private const string AttrFuse = "ma:fuse";
        private const string AttrFiredBy = "ma:firedBy";
        private const string AttrFiredByUid = "ma:firedByUid";
        private const float RestRoll = GameMath.PIHALF;

        private bool beforeCollided, detonated;
        private readonly Vec3d motionBeforeCollide = new Vec3d();
        private long lastBounceMs;
        private Entity firedBy;
        private GrenadeProps props;

        public override bool IsInteractable => false;

        /// <summary>Seconds of fuse left. Set before spawning.</summary>
        public float Fuse
        {
            get { if (!fuseSet) { fuse = WatchedAttributes.GetFloat(AttrFuse, 3f); fuseSet = true; } return fuse; }
            set { fuse = value; fuseSet = true; }
        }

        // Kept in a field: writing WatchedAttributes every tick would resync the tree to all nearby clients 30x/s.
        private float fuse;
        private bool fuseSet;

        /// <summary>The countdown is persisted only when the entity is saved (never sent to clients).</summary>
        public override void ToBytes(System.IO.BinaryWriter writer, bool forClient)
        {
            if (!forClient && fuseSet) WatchedAttributes.SetFloat(AttrFuse, fuse);
            base.ToBytes(writer, forClient);
        }

        public Entity FiredBy
        {
            get => firedBy;
            set
            {
                firedBy = value;
                if (value == null) return;
                WatchedAttributes.SetLong(AttrFiredBy, value.EntityId);
                if (value is EntityPlayer ep) WatchedAttributes.SetString(AttrFiredByUid, ep.PlayerUID);
            }
        }

        public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
        {
            base.Initialize(properties, api, InChunkIndex3d);
            props = GrenadeProps.FromEntity(this);
        }

        public override void OnGameTick(float dt)
        {
            base.OnGameTick(dt);
            if (ShouldDespawn || detonated) return;

            EntityPos pos = Pos;
            if (Collided)
            {
                // on the ground a grenade lies on its side, spoon up (roll +90 degrees turns the shape's +X up); the entity JSON's shape
                // offsets (tools/datagen/gen.js grenadeShape) put its round body on the ground in this pose
                pos.Pitch = 0f;
                pos.Roll = RestRoll;
            }
            else if (World.Side == EnumAppSide.Client)
            {
                // tumble in flight (client only, purely visual: driving it on the server would make every tick a position packet)
                pos.Pitch = World.ElapsedMilliseconds / 250f % GameMath.TWOPI;
                pos.Yaw = World.ElapsedMilliseconds / 330f % GameMath.TWOPI;
            }

            if (World.Side == EnumAppSide.Server)
            {
                Fuse -= dt;
                if (Fuse <= 0f)
                {
                    Detonate();
                    return;
                }
            }

            beforeCollided = false;
            motionBeforeCollide.Set(pos.Motion.X, pos.Motion.Y, pos.Motion.Z);
        }

        /// <summary>Bounce: reflect the colliding axes with damping. Same once-per-contact pattern as vanilla thrown stones.</summary>
        public override void OnCollided()
        {
            EntityPos pos = Pos;
            if (!beforeCollided && World.Side == EnumAppSide.Server)
            {
                double impact = motionBeforeCollide.Length();

                if (CollidedHorizontally)
                {
                    // physics zeroed the blocked axis: that is the one to mirror
                    if (pos.Motion.X == 0 && motionBeforeCollide.X != 0) pos.Motion.X = -motionBeforeCollide.X * 0.45;
                    if (pos.Motion.Z == 0 && motionBeforeCollide.Z != 0) pos.Motion.Z = -motionBeforeCollide.Z * 0.45;
                }
                if (CollidedVertically && motionBeforeCollide.Y <= 0)
                {
                    double vy = -motionBeforeCollide.Y * 0.4;
                    pos.Motion.Y = vy < 0.02 ? 0 : GameMath.Clamp(vy, 0, 0.2);   // too weak -> settle
                    // ground friction on every landing
                    pos.Motion.X *= 0.7;
                    pos.Motion.Z *= 0.7;
                }

                long now = World.ElapsedMilliseconds;
                if (impact > 0.06 && now - lastBounceMs > 150)
                {
                    lastBounceMs = now;
                    string snd = (props ?? GrenadeProps.FromEntity(this)).SoundBounce;
                    ExplosiveSounds.PlayAt(World, snd ?? "modernarsenal:sounds/explosive/bounce",
                        pos.X, pos.Y, pos.Z, 32f, GameMath.Clamp((float)impact * 4f, 0.2f, 1f));
                }
                WatchedAttributes.MarkAllDirty();
            }
            beforeCollided = true;
        }

        private void Detonate()
        {
            if (detonated) return;
            detonated = true;
            try
            {
                string uid = WatchedAttributes.GetString(AttrFiredByUid, null);
                Entity owner;
                if (uid != null) owner = Explosion.ResolveOnline(World, uid, null);   // never a stale entity of a disconnected player
                else
                {
                    owner = firedBy;
                    if (owner == null)
                    {
                        long id = WatchedAttributes.GetLong(AttrFiredBy, 0);
                        if (id != 0) owner = World.GetEntityById(id);
                    }
                }
                Vec3d at = Pos.XYZ.AddCopy(0, 0.1, 0);
                (props ?? GrenadeProps.FromEntity(this)).Detonate(World, at, owner, this, uid);
            }
            catch (Exception e)
            {
                // v06-reliability: the grenade is gone either way (finally); an exception from other mods' damage code must not escape the entity tick
                ModernArsenal.Shared.SafeRun.Warn(World?.Logger, "server.grenade-detonate", "Grenade detonation failed", e);
            }
            finally
            {
                Die();
            }
        }
    }
}
