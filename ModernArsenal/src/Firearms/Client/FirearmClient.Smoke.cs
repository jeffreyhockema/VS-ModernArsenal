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
    /// v052-heavy: barrel smoke (client setting <c>BarrelSmoke</c>): thin wisps rise from the muzzle of a hot gun for a few seconds after
    /// sustained fire, stronger the hotter (every gun, own and other players').
    /// v052-trim (2026-12-03): the heat behind it is client-only bookkeeping with no gameplay effect (Shared/BarrelHeat.cs): this client's own
    /// guns heat from its own shots (per hotbar slot and gun, so a gun put away and drawn again is still warm), other players' guns from their
    /// shot packets, both on this client's clock (<c>capi.ElapsedMilliseconds</c>). Nothing is read from or written to the gun stack.
    /// Checked 10 times a second; at most one wisp per gun per check and <see cref="SmokeMaxPerTick"/> per check in all, other players within
    /// <see cref="SmokeRange"/> blocks. Drawn by the soft smoke renderer (Feedback/SoftSmoke.cs); with SoftSmoke off there are no wisps.
    /// A glow on very hot barrels is not drawn: the barrel is not a separate mesh in third person and no shader input exists for it.
    /// </summary>
    public partial class FirearmClient
    {
        private const string CtxHeat = "client.heat";
        private const int SmokeMaxPerTick = 6, MaxHeatTracks = 128;
        private const double SmokeRange = 48, SmokeDelay = 0.25;
        private long heatTickId;
        private int heatTickN, heatLogN, heatLogGaps;
        private double heatLogLast, heatLogGapSum;
        /// <summary>Own guns, keyed by hotbar slot and item id (<see cref="OwnHeatKey"/>).</summary>
        private readonly Dictionary<long, HeatTrack> ownHeat = new Dictionary<long, HeatTrack>();
        /// <summary>Other players' held guns, keyed by entity id.</summary>
        private readonly Dictionary<long, HeatTrack> remoteHeat = new Dictionary<long, HeatTrack>();
        private readonly Random smokeRand = new Random();
        private IPlayer[] smokePlayers = Array.Empty<IPlayer>();

        private void StartHeat() => heatTickId = capi.Event.RegisterGameTickListener(OnHeatTick, SafeRun.ErrorHandler(capi.Logger, CtxHeat), 100);

        private void StopHeat()
        {
            if (heatTickId != 0) capi.Event.UnregisterGameTickListener(heatTickId);
            heatTickId = 0;
            remoteHeat.Clear();
            ownHeat.Clear();
        }

        /// <summary>This client's clock in seconds (never a wall clock: nothing here is compared with another machine).</summary>
        private double HeatNow() => capi.ElapsedMilliseconds / 1000.0;

        private long OwnHeatKey() => ((long)slotNum << 32) | (uint)heldItemId;

        /// <summary>The held gun's heat track (an empty one when it has not fired).</summary>
        private HeatTrack OwnTrack() => ownHeat.TryGetValue(OwnHeatKey(), out HeatTrack t) ? t : default;

        /// <summary>An own shot (FireOne): the held gun heats.</summary>
        private void HeatOnOwnShot()
        {
            if (props?.Heat == null) return;
            double now = HeatNow();
            HeatTrack t = OwnTrack();
            t.Shot(now, props.Heat);
            if (ownHeat.Count >= MaxHeatTracks) ownHeat.Clear();   // never grows without bound
            ownHeat[OwnHeatKey()] = t;
            if (!ViewModel.VmDebug.Enabled) return;
            // dev screenshot harness only: every 10 rounds the heat and the measured time between rounds over those rounds (gaps over 1 s, a
            // reload or a new burst, are left out), next to the gun's stat: the heat never changes the rate
            if (++heatLogN > 1 && now - heatLogLast < 1.0) { heatLogGapSum += now - heatLogLast; heatLogGaps++; }
            heatLogLast = now;
            if (heatLogN % 10 != 0) return;
            capi.Logger.Notification("[ModernArsenal] barrel heat {0:0.000} after {1} rounds (smoke {2:0.00}); measured {3:0} ms per round, gun stat {4:0} ms", t.H, heatLogN,
                BarrelHeat.SmokeStrength(t.H), heatLogGaps > 0 ? heatLogGapSum * 1000.0 / heatLogGaps : 0.0, stats != null ? stats.SecondsPerRound * 1000.0 : 0.0);
            heatLogGapSum = 0; heatLogGaps = 0;
        }

        /// <summary>Gun change: only the harness's burst counter restarts (the heat of each own gun keeps cooling in its track).</summary>
        private void ResetOwnHeat() { heatLogN = 0; heatLogGaps = 0; heatLogGapSum = 0; }

        /// <summary>Another player's shot packet: their barrel heats in this client's model (for the smoke only).</summary>
        private void HeatOnRemoteShot(Entity shooter, FirearmProps fp)
        {
            if (shooter == null || fp?.Heat == null || shooter.EntityId == capi.World?.Player?.Entity?.EntityId) return;
            double now = HeatNow();
            remoteHeat.TryGetValue(shooter.EntityId, out HeatTrack t);
            if (remoteHeat.Count >= MaxHeatTracks) remoteHeat.Clear();   // shooters come and go: never grows without bound
            t.Shot(now, fp.Heat);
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
            double now = HeatNow();
            int budget = SmokeMaxPerTick;

            // own gun
            if (props?.Heat != null && ent.Alive && !(stats != null && stats.ScopeOverlay && Ads.T > 0.5f))
            {
                HeatTrack t = OwnTrack();
                if (Smoking(t.At(now, props.Heat), t.SinceShot(now), out float strength))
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
            if ((++heatTickN & 1) == 0 || remoteHeat.Count == 0) return;
            smokePlayers = capi.World.AllOnlinePlayers ?? Array.Empty<IPlayer>();
            double r2 = SmokeRange * SmokeRange;
            foreach (IPlayer pl in smokePlayers)
            {
                if (budget <= 0) break;
                if (pl == me || pl.Entity is not EntityPlayer agent || !agent.Alive) continue;
                if (!remoteHeat.TryGetValue(agent.EntityId, out HeatTrack t)) continue;
                if (agent.Pos.SquareDistanceTo(ent.Pos.XYZ) > r2) continue;
                ItemSlot slot = Tripod.TripodHooks.MannedGunSlot(agent) ?? agent.RightHandItemSlot;
                ItemStack held = slot?.Itemstack;
                if (held?.Collectible is not MAItemFirearm gun || gun.Props?.Heat == null) continue;
                if (!Smoking(t.At(now, gun.Props.Heat), t.SinceShot(now), out float strength) || smokeRand.NextDouble() > 0.5 + 0.5 * strength) continue;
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
