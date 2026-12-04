using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v052-heavy: barrel heat on the client (Shared/BarrelHeat.cs; the server's value is authoritative for gameplay).
    /// <list type="bullet">
    /// <item><b>Rate prediction</b>: the held LMG's time between rounds follows the predicted heat (the larger of the stack's synced
    /// value and a local model that adds this client's own shots at once), so the client never fires faster than the server allows.</item>
    /// <item><b>Barrel smoke</b> (client setting <c>BarrelSmoke</c>): thin wisps rise from the muzzle of a hot gun for a few seconds after
    /// sustained fire, stronger the hotter (every gun, own and other players'). Other players' heat is the larger of their held stack's
    /// synced value and a model fed by their shot packets. Checked 10 times a second; at most one wisp per gun per check and
    /// <see cref="SmokeMaxPerTick"/> per check in all, other players within <see cref="SmokeRange"/> blocks. Drawn by the soft smoke
    /// renderer (Feedback/SoftSmoke.cs); with SoftSmoke off there are no wisps.</item>
    /// </list>
    /// A glow on very hot barrels is not drawn: the barrel is not a separate mesh in third person and no shader input exists for it.
    /// </summary>
    public partial class FirearmClient
    {
        private const string CtxHeat = "client.heat";
        private const int SmokeMaxPerTick = 6;
        private const double SmokeRange = 48, SmokeDelay = 0.25;
        private long heatTickId;
        private int heatTickN, heatLogN;
        private float ownHeat;
        private double ownHeatT, ownLastShot = -1e9;
        private struct HeatTrack { public float H; public double T; }
        private readonly Dictionary<long, HeatTrack> remoteHeat = new Dictionary<long, HeatTrack>();
        private readonly Random smokeRand = new Random();
        private IPlayer[] smokePlayers = Array.Empty<IPlayer>();

        private void StartHeat() => heatTickId = capi.Event.RegisterGameTickListener(OnHeatTick, SafeRun.ErrorHandler(capi.Logger, CtxHeat), 100);

        private void StopHeat()
        {
            if (heatTickId != 0) capi.Event.UnregisterGameTickListener(heatTickId);
            heatTickId = 0;
            remoteHeat.Clear();
        }

        private static float CoolOf(HeatSpec spec) => BarrelHeat.CoolSec(spec, ArsenalConfig.Current.BarrelHeatCoolingMult);

        /// <summary>The held gun's heat now: the larger of the server's (synced on the stack) and this client's own model.</summary>
        private float OwnHeat(double now)
        {
            if (props?.Heat == null) return 0f;
            float local = BarrelHeat.Decay(ownHeat, ownHeatT, now, CoolOf(props.Heat));
            return Math.Max(local, BarrelHeat.Get(stack, props.Heat, now, ArsenalConfig.Current.BarrelHeatCoolingMult));
        }

        /// <summary>A predicted own shot (FireOne): the local model heats at once, without waiting for the server's stack.</summary>
        private void HeatOnOwnShot()
        {
            if (props?.Heat == null) return;
            double now = BarrelHeat.Clock();
            ownHeat = BarrelHeat.AddShot(OwnHeat(now), props.Heat.PerShot, ArsenalConfig.Current.BarrelHeatGainMult);
            ownHeatT = now;
            ownLastShot = now;
            if (ViewModel.VmDebug.Enabled && ++heatLogN % 25 == 0)   // dev screenshot harness only: the heat of a long burst in the log
                capi.Logger.Notification("[ModernArsenal] barrel heat {0:0.000} after {1} rounds (rate x{2:0.00}, smoke {3:0.00})", ownHeat, heatLogN,
                    1f / HeatIntervalMult(), BarrelHeat.SmokeStrength(ownHeat));
        }

        private void ResetOwnHeat() { ownHeat = 0f; ownHeatT = 0; ownLastShot = -1e9; heatLogN = 0; }

        /// <summary>Multiplier on the held gun's time between rounds (1 unless a hot LMG with the server's heat option on).</summary>
        private float HeatIntervalMult()
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            if (!cfg.EnableBarrelHeat || props?.Heat == null || !props.Heat.Lmg) return 1f;
            return BarrelHeat.IntervalMult(OwnHeat(BarrelHeat.Clock()), cfg.BarrelHeatMaxRateLoss);
        }

        /// <summary>Another player's shot packet: their barrel heats in our model too (for the smoke only).</summary>
        private void HeatOnRemoteShot(Entity shooter, FirearmProps fp)
        {
            if (shooter == null || fp?.Heat == null) return;
            double now = BarrelHeat.Clock();
            remoteHeat.TryGetValue(shooter.EntityId, out HeatTrack t);
            if (remoteHeat.Count > 128) remoteHeat.Clear();   // shooters come and go: never grows without bound
            t.H = BarrelHeat.AddShot(BarrelHeat.Decay(t.H, t.T, now, CoolOf(fp.Heat)), fp.Heat.PerShot, ArsenalConfig.Current.BarrelHeatGainMult);
            t.T = now;
            remoteHeat[shooter.EntityId] = t;
        }

        private void OnHeatTick(float dt)
        {
            if (!ArsenalClientConfig.Current.BarrelSmoke) return;
            Feedback.SoftSmoke soft = Fx?.Soft;
            if (soft == null || !soft.Ready) return;
            IClientPlayer me = capi.World?.Player;
            EntityPlayer ent = me?.Entity;
            if (ent == null) return;
            double now = BarrelHeat.Clock();
            int budget = SmokeMaxPerTick;

            // own gun
            if (props?.Heat != null && ent.Alive && !(stats != null && stats.ScopeOverlay && Ads.T > 0.5f))
            {
                float h = OwnHeat(now);
                double last = Math.Max(ownLastShot, stack?.Attributes?.GetDouble(BarrelHeat.AttrTime, -1e9) ?? -1e9);
                if (Smoking(h, now - last, out float strength))
                {
                    bool fp = me.CameraMode == EnumCameraMode.FirstPerson;
                    GunMounts m = Mounts.Get(props);
                    Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
                    Vec3d muzzle = GunPointWorld(m, eye, ent.Pos.Pitch, ent.Pos.Yaw, m.Muzzle, fp);
                    if (!fp && Tripod.TripodHooks.TryGunPoint(ent, m.Muzzle, out Vec3d tm)) muzzle = tm;
                    Wisp(soft, muzzle, strength, fp);
                    budget--;
                }
            }

            // other players: every other check (5 times a second)
            if ((++heatTickN & 1) == 0) return;
            smokePlayers = capi.World.AllOnlinePlayers ?? Array.Empty<IPlayer>();
            double r2 = SmokeRange * SmokeRange;
            foreach (IPlayer pl in smokePlayers)
            {
                if (budget <= 0) break;
                if (pl == me || pl.Entity is not EntityPlayer agent || !agent.Alive) continue;
                if (agent.Pos.SquareDistanceTo(ent.Pos.XYZ) > r2) continue;
                ItemSlot slot = Tripod.TripodHooks.MannedGunSlot(agent) ?? agent.RightHandItemSlot;
                ItemStack held = slot?.Itemstack;
                if (held?.Collectible is not MAItemFirearm gun || gun.Props?.Heat == null) continue;
                HeatSpec spec = gun.Props.Heat;
                float h = BarrelHeat.Get(held, spec, now, ArsenalConfig.Current.BarrelHeatCoolingMult);
                double last = held.Attributes?.GetDouble(BarrelHeat.AttrTime, -1e9) ?? -1e9;
                if (remoteHeat.TryGetValue(agent.EntityId, out HeatTrack t))
                {
                    h = Math.Max(h, BarrelHeat.Decay(t.H, t.T, now, CoolOf(spec)));
                    last = Math.Max(last, t.T);
                }
                if (!Smoking(h, now - last, out float strength) || smokeRand.NextDouble() > 0.5 + 0.5 * strength) continue;
                GunMounts m = Mounts.Get(gun.Props);
                Vec3d eye = agent.Pos.XYZ.Add(agent.LocalEyePos);
                Vec3d muzzle = MountPoints.ToWorld(m, eye, agent.Pos.Pitch, agent.Pos.Yaw, m.Muzzle, false, 0f);
                if (Tripod.TripodHooks.TryGunPoint(agent, m.Muzzle, out Vec3d tm)) muzzle = tm;
                Wisp(soft, muzzle, strength, false);
                budget--;
            }
        }

        /// <summary>Smoke shows from a short moment after the last shot for <see cref="BarrelHeat.SmokeSeconds"/>, fading out.</summary>
        private bool Smoking(float heat, double sinceShot, out float strength)
        {
            strength = BarrelHeat.SmokeStrength(heat);
            if (strength <= 0f || sinceShot < SmokeDelay) return false;
            float secs = BarrelHeat.SmokeSeconds(heat);
            if (sinceShot > secs) return false;
            strength *= 1f - 0.6f * (float)(sinceShot / secs);   // thins out towards the end
            return true;
        }

        private int wispLogN;

        private void Wisp(Feedback.SoftSmoke soft, Vec3d at, float strength, bool firstPerson)
        {
            // sizes and opacity tuned in game (0.520): the first values (0.15 m, 20 %) were invisible in daylight, like the muzzle smoke
            // before v06-visual; the first-person wisp stays thinner (it is right in front of the sights)
            float j = firstPerson ? 0.01f : 0.03f;
            float s0 = firstPerson ? 0.03f : 0.08f, s1 = firstPerson ? 0.16f + 0.1f * strength : 0.4f + 0.35f * strength;
            float alpha = firstPerson ? 0.12f + 0.14f * strength : 0.3f + 0.35f * strength;
            if (ViewModel.VmDebug.Enabled && ++wispLogN % 10 == 1)   // dev screenshot harness only
                capi.Logger.Notification("[ModernArsenal] barrel smoke wisp {0} (strength {1:0.00}, {2})", wispLogN, strength, firstPerson ? "first person" : "third person");
            soft.Spawn(at.X + (smokeRand.NextDouble() - 0.5) * j, at.Y + (smokeRand.NextDouble() - 0.5) * j, at.Z + (smokeRand.NextDouble() - 0.5) * j,
                (float)(smokeRand.NextDouble() - 0.5) * 0.04f, 0.1f + 0.08f * strength, (float)(smokeRand.NextDouble() - 0.5) * 0.04f,
                s0, s1, 1.3f + (float)smokeRand.NextDouble() * 0.7f, 0xD2D2D2, alpha, 0.3f, 2.0f, 0.3f);   // rises more than it drifts (in game the 0.55 wind share carried the column about 1 m downwind)
        }
    }
}
