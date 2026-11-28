using System.Collections.Concurrent;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModernArsenal.Explosives
{
    /// <summary>Parsed <c>attributes.grenade</c> of an item (schema written by the data agent). Never null; defaults for missing keys.</summary>
    public class GrenadeProps
    {
        public string Type = "frag";
        public float Fuse = 3.5f;
        public float MaxThrowCharge = 0.5f;
        /// <summary>JSON "throwSpeed": interpreted as a relative power, see <see cref="MotionSpeed"/>.</summary>
        public float ThrowSpeed = 0.9f;
        public float InjureRadius = 5f, Damage = 30f, DestructionRadius = 2f;
        public float FlashRadius = 14f, FlashDuration = 4f, StunRadius = 8f, StunTime = 3f;
        public string Entity;
        public string SoundPin, SoundThrow, SoundBounce, SoundExplode, SoundRinging;

        public bool IsFlash => Type == "flash";

        /// <summary>Max throw speed in VS motion units (blocks per 1/60 s). 0.9 (JSON) -> 0.36 = ~21 blocks/s.</summary>
        public float MotionSpeed => ThrowSpeed * 0.4f;

        private static readonly ConcurrentDictionary<string, GrenadeProps> cache = new ConcurrentDictionary<string, GrenadeProps>();

        public static void ClearCache() => cache.Clear();

        public static GrenadeProps FromCollectible(CollectibleObject col)
        {
            if (col == null) return new GrenadeProps();
            return cache.GetOrAdd(col.Code?.ToString() ?? "", _ => Parse(col));
        }

        /// <summary>Looks up the item that matches a grenade entity code (entity "grenade-frag" -> item "grenade-frag").</summary>
        public static GrenadeProps FromEntity(Entity e)
        {
            Item item = e.World?.GetItem(new AssetLocation(e.Code.Domain, e.Code.Path));
            return FromCollectible(item);
        }

        private static GrenadeProps Parse(CollectibleObject col)
        {
            var p = new GrenadeProps();
            JsonObject g = col.Attributes?["grenade"];
            if (g == null || !g.Exists) return p;
            p.Type = g["type"].AsString(p.Type);
            p.Fuse = g["fuse"].AsFloat(p.Fuse);
            p.MaxThrowCharge = g["maxThrowCharge"].AsFloat(p.MaxThrowCharge);
            p.ThrowSpeed = g["throwSpeed"].AsFloat(p.ThrowSpeed);
            p.InjureRadius = g["injureRadius"].AsFloat(p.InjureRadius);
            p.Damage = g["damage"].AsFloat(p.Damage);
            p.DestructionRadius = g["destructionRadius"].AsFloat(p.DestructionRadius);
            p.FlashRadius = g["flashRadius"].AsFloat(p.FlashRadius);
            p.FlashDuration = g["flashDuration"].AsFloat(p.FlashDuration);
            p.StunRadius = g["stunRadius"].AsFloat(p.StunRadius);
            p.StunTime = g["stunTime"].AsFloat(p.StunTime);
            p.Entity = g["entity"].AsString(null);
            JsonObject s = g["sounds"];
            p.SoundPin = s["pin"].AsString(null);
            p.SoundThrow = s["throw"].AsString(null);
            p.SoundBounce = s["bounce"].AsString(null);
            p.SoundExplode = s["explode"].AsString(null);
            p.SoundRinging = s["ringing"].AsString(null);
            return p;
        }

        /// <summary>SERVER only. Goes off at <paramref name="pos"/> (frag: Explosion.Do, flash: Flashbang).</summary>
        public void Detonate(IWorldAccessor world, Vec3d pos, Entity shooter, Entity source, string shooterUid = null)
        {
            if (world.Side != EnumAppSide.Server) return;
            Bridge.BridgeNoise.PushExplosion(world, pos, IsFlash ? Bridge.BridgeNoise.Blast.Flash : Bridge.BridgeNoise.Blast.Frag, Bridge.BridgeNoise.OwnerId(world, shooter, shooterUid), source?.Code?.ToString() ?? ("modernarsenal:grenade-" + Type));   // v07-bridge
            if (IsFlash) Flashbang.Detonate(world, pos, this, shooter, shooterUid);   // v06r-security (SYS-3): uid for an offline thrower
            else Explosion.Do(world, pos, InjureRadius, Damage, DestructionRadius, shooter, source, SoundExplode, shooterUid);
        }
    }
}
