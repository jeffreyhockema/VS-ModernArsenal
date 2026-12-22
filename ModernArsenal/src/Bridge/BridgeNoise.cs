using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Bridge
{
    /// <summary>
    /// v07-bridge: the public noise event <c>modernarsenal:noise</c>. Pushed ALWAYS (whatever NoiseAttractsMobs says) once per shot sweep
    /// (the same 500 ms per-shooter throttle as NoiseAggro) and once per grenade, flashbang, rocket and 40 mm HE explosion; a dud 40 mm and
    /// the bayonet push nothing. The event bus is synchronous: listeners run inside the push, so a throwing listener is caught here.
    /// </summary>
    public static class BridgeNoise
    {
        public const string KindShot = "shot", KindLaunch = "launch", KindExplosion = "explosion", KindFlash = "flash";

        /// <summary>Base noise radius (blocks) of the explosions, before NoiseRadiusMult (contract).</summary>
        public const float FragRadius = 64f, FlashRadius = 48f, Grenade40Radius = 72f, RocketRadius = 90f;

        /// <summary>Which explosion a push is for (the radii above).</summary>
        public enum Blast { Frag, Flash, Grenade40, Rocket }

        public static float BaseRadius(Blast b) => b switch { Blast.Flash => FlashRadius, Blast.Grenade40 => Grenade40Radius, Blast.Rocket => RocketRadius, _ => FragRadius };

        public static string KindOf(Blast b) => b == Blast.Flash ? KindFlash : KindExplosion;

        /// <summary>Noise radius of an explosion: the base radius times NoiseRadiusMult (a negative or NaN multiplier counts as 0).</summary>
        public static float ExplosionRadius(Blast b, float noiseRadiusMult)
            => BaseRadius(b) * (float.IsNaN(noiseRadiusMult) || noiseRadiusMult < 0f ? 0f : noiseRadiusMult);

        /// <summary>
        /// The event payload (contract: x, y, z, radius, suppressed, kind, entityId, item). review-2026-12: plus <c>selftest</c> = true on the two
        /// boot self-test pushes only (additive, contract version unchanged; absent on every real event).
        /// </summary>
        public static TreeAttribute BuildTree(double x, double y, double z, float radius, bool suppressed, string kind, long entityId, string item, bool selfTest = false)
        {
            var t = new TreeAttribute();
            t.SetDouble("x", x);
            t.SetDouble("y", y);
            t.SetDouble("z", z);
            t.SetFloat("radius", radius);
            t.SetBool("suppressed", suppressed);
            t.SetString("kind", kind ?? KindShot);
            t.SetLong("entityId", entityId);
            t.SetString("item", item ?? "");
            if (selfTest) t.SetBool("selftest", true);
            return t;
        }

        /// <summary>The payload of the most recent push (for <c>/arsenal noisetest</c> and tests; never read by gameplay code).</summary>
        public static TreeAttribute Last;

        /// <summary>One line with the fields of a noise payload.</summary>
        public static string Describe(ITreeAttribute t)
            => t == null ? "(nothing pushed)" : $"kind={t.GetString("kind")} item={t.GetString("item")} radius={t.GetFloat("radius"):0.##} suppressed={t.GetBool("suppressed")} entityId={t.GetLong("entityId")} x={t.GetDouble("x"):0.##} y={t.GetDouble("y"):0.##} z={t.GetDouble("z"):0.##}";

        /// <summary>SERVER: pushes one noise event. Never throws (a foreign listener may).</summary>
        public static void Push(IWorldAccessor world, Vec3d at, float radius, bool suppressed, string kind, long entityId, string item, bool selfTest = false)
        {
            if (!(world?.Api is ICoreServerAPI sapi) || at == null) return;
            try { Last = BuildTree(at.X, at.Y, at.Z, radius, suppressed, kind, entityId, item, selfTest); sapi.Event.PushEvent(BridgeRules.EventNoise, Last); }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.bridge.noise", "A listener of modernarsenal:noise failed", e); }
        }

        /// <summary>
        /// THE shot-noise path: the radius is the one NoiseAggro uses (attachments, subsonic cap, NoiseRadiusMult, GunOverrides; before EnclosedNoiseMult)
        /// and the event is pushed with it. The real shot / launch code and <c>/arsenal noisetest</c> both call this. Returns the radius pushed.
        /// </summary>
        public static float PushShot(IWorldAccessor world, Vec3d at, ModernArsenal.Shared.FirearmStats stats, ModernArsenal.Firearms.Ballistics.ShotBallistics ballistic, string kind, long entityId, string itemCode, bool selfTest = false)
        {
            float radius = ModernArsenal.Firearms.Server.NoiseAggro.RadiusOf(stats, ballistic);
            Push(world, at, radius, stats.Suppressed, kind, entityId, itemCode, selfTest);
            return radius;
        }

        /// <summary>The entity id of whoever threw / fired it: the entity when we have it, else the online player of the uid, else 0.</summary>
        public static long OwnerId(IWorldAccessor world, Entity shooter, string uid)
            => shooter?.EntityId ?? (uid != null ? world?.PlayerByUid(uid)?.Entity?.EntityId ?? 0 : 0);

        /// <summary>SERVER: an explosion went off at <paramref name="at"/>.</summary>
        public static void PushExplosion(IWorldAccessor world, Vec3d at, Blast blast, long entityId, string item, bool selfTest = false)
            => Push(world, at, ExplosionRadius(blast, ArsenalConfig.Current.NoiseRadiusMult), false, KindOf(blast), entityId, item, selfTest);
    }
}
