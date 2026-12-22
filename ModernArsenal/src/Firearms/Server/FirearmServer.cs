using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// SERVER authority for every gun: validates and resolves shots, reload / unjam timing, fire mode, ADS and held movement
    /// speed, durability, jamming and noise. The client only predicts visuals.
    /// </summary>
    public partial class FirearmServer
    {
        public const string StatAds = "maads";
        public const string StatHeld = "maheld";
        public const int UnjamMs = GunTiming.UnjamMs;
        private const float OriginTolerance = 1.5f;
        private const double MaxSpeedAllowance = 2.0;
        private const double MaxAimLagDeg = 90.0;
        private const string CtxTick = "server.firearm-tick";

        private readonly ICoreServerAPI sapi;
        private readonly IServerNetworkChannel channel;
        private readonly Dictionary<string, ShooterState> states = new Dictionary<string, ShooterState>();
        private long tickId;
        /// <summary>Spent-case recovery (handloading).</summary>
        public CasingRecovery Casings { get; }

        public FirearmServer(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            channel = sapi.Network.GetChannel(ArsenalIds.ChannelFire);
            channel.SetMessageHandler<FirePacket>(OnFirePacket);
            channel.SetMessageHandler<GunActionPacket>(OnActionPacket);

            sapi.Event.AfterActiveSlotChanged += OnSlotChanged;
            sapi.Event.PlayerDeath += (p, src) =>
            {
                try { ResetPlayer(p, removeStats: true); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.death", "Firearm death reset failed", e); }
            };
            sapi.Event.PlayerDisconnect += p =>
            {
                // Must always drop the state, otherwise a reconnect inherits stale AppliedHeldMod values for a fresh entity.
                try { ResetPlayer(p, removeStats: true); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.disconnect", "Firearm disconnect reset failed", e); }
                finally
                {
                    states.Remove(p.PlayerUID);
                    SafeRun.Reset("warn:tick:" + p.PlayerUID);
                }
            };
            // The errorHandler turns any future slip into one throttled Warning instead of re-running (and re-failing) every tick
            // until VS shuts the server down.
            tickId = sapi.Event.RegisterGameTickListener(OnTick, SafeRun.ErrorHandler(sapi.Logger, CtxTick), 50);
            Casings = new CasingRecovery(sapi);
            Ballistic = new ServerBallistics(sapi, channel);   // realistic bullet flights (FirearmServer.Ballistics.cs)
            InitLaunchers();   // v06-launchers: M203 reload timer (FirearmServer.Launchers.cs)
            Holster.HolsterHooks.DrawPoseStart = StartDrawPose;   // v052-fixes: the draw pose is recorded as the hold animation
        }

        public void Dispose()
        {
            if (tickId != 0) sapi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            Casings?.Dispose();
            Ballistic?.Dispose();
            DisposeLaunchers();   // v06-launchers
            Holster.HolsterHooks.DrawPoseStart = null;   // v052-fixes
            states.Clear();
        }

        private ShooterState StateOf(IServerPlayer p)
        {
            if (!states.TryGetValue(p.PlayerUID, out ShooterState s))
            {
                s = new ShooterState { CreditMs = sapi.World.ElapsedMilliseconds };
                states[p.PlayerUID] = s;
            }
            return s;
        }

        private void SendEvent(IServerPlayer p, GunEvent ev, float duration = 0f, int ammo = -1, int ackSeq = 0, int hotbarSlot = -1, string type = null)
        {
            channel.SendPacket(new GunEventPacket
            {
                Event = (int)ev, Duration = duration, Ammo = ammo, AckSeq = ackSeq, Type = type,
                HotbarSlot = hotbarSlot >= 0 ? hotbarSlot : GunSlotNumber(p),   // v06-tripod: TripodHooks.MountSlot while manning
            }, p);
        }

        private static bool TryGetHeldGun(IServerPlayer p, out ItemSlot slot, out FirearmProps props)
        {
            // v06-tripod: while the player mans a tripod its gun (in the block entity) is the held gun (Tripod/TripodHooks.cs)
            slot = Tripod.TripodHooks.MannedGunSlot(p?.Entity) ?? p?.InventoryManager?.ActiveHotbarSlot;
            props = null;
            if (slot?.Itemstack?.Collectible is not MAItemFirearm) return false;
            props = FirearmProps.FromStack(slot.Itemstack);
            return props.Valid;
        }

        /// <summary>
        /// v06-tripod: the slot number gun packets / events must carry for this player: the active hotbar slot, or
        /// Tripod.TripodHooks.MountSlot while he mans a tripod (its gun lives in the block entity, not in a hotbar slot).
        /// </summary>
        private static int GunSlotNumber(IServerPlayer p)
            => Tripod.TripodHooks.MannedGunSlot(p?.Entity) != null ? Tripod.TripodHooks.MountSlot : p.InventoryManager.ActiveHotbarSlotNumber;

        /// <summary>True when no collidable block lies between a and b.</summary>
        private static bool ClearPath(IWorldAccessor world, Vec3d a, Vec3d b)
        {
            if (a.SquareDistanceTo(b) < 1e-6) return true;
            return Explosion.HasLineOfSight(world, a, b);
        }

        private static bool IsCreative(IServerPlayer p) => p.WorldData?.CurrentGameMode == EnumGameMode.Creative;

        // ================================================================== firing

        /// <summary>
        /// Packet handlers must never throw: on a dedicated server VS disconnects the player ("Threw an exception at the server"),
        /// and this handler runs other mods' code (entity damage behaviors, AI tasks, glass blocks).
        /// </summary>
        private void OnFirePacket(IServerPlayer player, FirePacket p)
        {
            try { HandleFire(player, p); }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.fire", "Fire packet from " + player?.PlayerName + " failed", e); }
        }

        private void HandleFire(IServerPlayer player, FirePacket p)
        {
            if (player?.Entity == null || !player.Entity.Alive || p == null) return;
            if (player.ConnectionState != EnumClientState.Playing) return;   // v06-reliability: a joining player's entity is not wired up yet
            if (player.WorldData?.CurrentGameMode == EnumGameMode.Spectator) return;
            if (p.HotbarSlot != GunSlotNumber(player)) return; // stale packet from a previous slot (v06-tripod: or the tripod)
            if (!TryGetHeldGun(player, out ItemSlot slot, out FirearmProps props)) return;
            MigrateCaliber(player, slot);   // 0.520: stale rounds of the old caliber come out first (the shot then finds the gun empty)
            MigrateAttachments(player, slot);   // 0.520: an attachment that no longer fits (the laser on a 1920s-30s gun) comes off before the shot

            ItemStack stack = slot.Itemstack;
            // A replayed or reused Seq is dropped (an honest client counts up per gun: FirearmClient.seqCounter starts above the gun's last
            // processed Seq). v06r-security: the shot seed no longer derives from the Seq (Shared.ShotSeq: server salt + shot index).
            // v06r-security (SRV-1): only a Seq 1..ShotSeq.Window ahead of the gun's last one is processed (and stored); a poisoned ma:seq is reset
            if (ShotSeq.Normalize(GunStackUtil.GetSeq(stack)) != GunStackUtil.GetSeq(stack)) GunStackUtil.SetSeq(stack, 0);
            if (!ShotSeq.Accept(GunStackUtil.GetSeq(stack), p.Seq)) return;
            ShooterState st = StateOf(player);
            long now = sapi.World.ElapsedMilliseconds;

            // Every processed packet is acknowledged (also rejected ones) so the client's ammo prediction resyncs. Rejects carry the
            // seq in the event instead of dirtying the stack (a full slot sync per rejected packet), and are coalesced: a spamming
            // client gets at most one ShotRejected per RejectReplyMs; the trailing edge is flushed from the tick.
            bool Reject(GunEvent ev)
            {
                GunStackUtil.SetSeq(stack, p.Seq);   // no MarkDirty: the next real slot sync carries it anyway
                st.RejectSeq = p.Seq;
                st.RejectEvent = ev;
                if (ev != GunEvent.ShotRejected || now - st.LastRejectSentMs >= ShooterState.RejectReplyMs) FlushReject(player, st, stack, now);
                return false;
            }

            if (ArsenalConfig.Current.IsGunDisabled(props.GunId))
            {
                Reject(GunEvent.ShotRejected);
                if (now - st.LastDisabledMsgMs >= 3000)
                {
                    st.LastDisabledMsgMs = now;
                    sapi.SendMessage(player, GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode ?? Lang.CurrentLocale, "modernarsenal:gun-disabled"), EnumChatType.Notification);
                }
                return;
            }
            // v06-launchers: GL mode fires the M203 (its own round and checks, FirearmServer.Launchers.cs); the M79 follows the launcher
            // switch; the rifle waits while the launcher is being loaded
            if (Launchers.LauncherUtil.IsGlMode(stack, props, sapi.World)) { HandleGlFire(player, slot, props, p, st, now, Reject); return; }
            if ((Launchers.LauncherIds.IsLauncherCaliber(props.Caliber) && !Launchers.LauncherUtil.Allowed(props.GunId)) || GlReloading(player)) { Reject(GunEvent.ShotRejected); return; }
            if (GunStackUtil.IsBroken(stack)) { Reject(GunEvent.Broken); return; }
            if (GunStackUtil.IsJammed(stack) || st.Unjamming) { Reject(GunEvent.ShotRejected); return; }
            if (st.Reloading && st.MechStage != ReloadStage.None) { MechFinishEarly(player, st, now); Reject(GunEvent.ShotRejected); return; }   // v06g-mech: an open break / revolver / bolt closes first (FirearmServer.Actions.cs)
            if (st.Reloading)
            {
                // Shell-by-shell reloads are interrupted by firing; magazine reloads are not.
                if (st.ReloadSingle) { st.CancelReload(); SendEvent(player, GunEvent.ReloadCancel); }
                else { Reject(GunEvent.ShotRejected); return; }
            }

            FirearmStats stats = FirearmStats.Compute(stack, sapi.World);
            string lobType = Launchers.LauncherUtil.FiresGrenade(stack, props, sapi.World) ? GunStackUtil.GetLoadedType(stack) : null;   // v06-launchers: an M406 in the M79
            double interval = stats.SecondsPerRound;
            if (props.NeedsCycle) interval = Math.Max(interval, stats.CycleTime);
            if (now < st.NoFireUntilMs - 150) { Reject(GunEvent.ShotRejected); return; }   // pump rack after an empty shell reload
            if (Holster.HolsterHooks.ServerDrawing(player.PlayerUID, now, stack)) { Reject(GunEvent.ShotRejected); return; }   // v06-holster: the drawn gun is still coming up (v06r-security: that stack only)
            if (!st.TryConsumeShot(now, interval)) { Reject(GunEvent.ShotRejected); return; }
            if (GunStackUtil.GetAmmo(stack) <= 0) { Reject(GunEvent.ShotRejected); return; }

            // --- #11 tier 1: the server knows the real controls (ordered on the same TCP stream as this packet).
            EntityPlayer ent = player.Entity;
            EntityControls ctl = ent.MountedOn == null ? ent.Controls : null;
            if (ctl != null && ctl.Sprint && ctl.TriesToMove) { Reject(GunEvent.ShotRejected); return; }   // DESIGN: sprinting cannot fire

            string fireMode = props.ModeAt(GunStackUtil.GetModeIndex(stack));
            if (fireMode == "burst")
            {
                // Server side of the client's burst lockout: after BurstCount rounds the trigger is locked for one interval + 100 ms
                // (the client waits 250 ms; the difference is jitter tolerance).
                double ivMs = interval * 1000.0;
                int burstCount = Math.Max(1, props.BurstCount);
                if (st.BurstShots >= burstCount)
                {
                    if (now - st.BurstLastMs < ivMs + GunTiming.BurstLockoutMs * 0.4) { Reject(GunEvent.ShotRejected); return; }
                    st.BurstShots = 0;
                }
                else if (now - st.BurstLastMs > ivMs * 1.6 + 250) st.BurstShots = 0;   // an interrupted burst: a new one starts
                st.BurstShots++;
                st.BurstLastMs = now;
            }
            else st.BurstShots = 0;

            // --- origin: must be near the server's view of the eye (lag + movement tolerance), otherwise use the server eye.
            Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
            var origin = new Vec3d(p.OriginX, p.OriginY, p.OriginZ);
            double speedAllowance = Math.Min(ent.Pos.Motion.Length() * 6, MaxSpeedAllowance);
            if (!AimMath.IsFinite(origin.X) || !AimMath.IsFinite(origin.Y) || !AimMath.IsFinite(origin.Z)
                || origin.DistanceTo(eye) > OriginTolerance + speedAllowance
                || !ClearPath(sapi.World, eye, origin))   // anti-wallhack: no firing from behind a wall
            {
                origin = eye;
            }

            // --- directions: pellets clamped to the gun's maximum cone around their mean; mean must be roughly where the player looks.
            Vec3d look = AimMath.Forward(ent.Pos.Pitch, ent.Pos.Yaw);
            ShotBallistics ballistic = ShotBallistics.For(props, stats);   // null: hitscan (config, launcher, or no load data)
            // pellets: realistic mode takes them from the load (00 buck 9, #4 buck 27, slug 1), hitscan from the gun / ammo type
            int pelletCount = ballistic?.Pellets ?? stats.Pellets;   // v06r-security
            double seededBase = ShotPattern.HalfAngleDeg(props.PatternInPerYd, stats.Ammo?.PatternMult ?? 1f, pelletCount);
            bool seeded = PatternSeeded(pelletCount, seededBase);   // v06r-security (SRV-2): a patterned shell: the client sends only its centre line
            Vec3d[] dirs = ParseDirs(p.Dirs, seeded ? 1 : pelletCount);   // slugs: one projectile, decided by the loaded ammo type
            if (dirs == null) dirs = new[] { look };
            Vec3d mean = seeded ? dirs[0] : Mean(dirs);
            if (AimMath.AngleDeg(mean, look) > MaxAimLagDeg) { mean = look; }
            if (Tripod.TripodHooks.OutsideArc(ent, mean)) { Reject(GunEvent.ShotRejected); return; }   // v06-tripod: beyond the tripod's traverse / elevation
            int shotSeed = ShotSeq.PeekSeed(stack, ent.EntityId);   // v06r-security (BAL-7): server-owned salt + shot index, not the client's Seq
            if (seeded) dirs = ShotPattern.SeededPellets(mean, ShotPattern.ClampClaim(p.Pattern, seededBase, AimedForPattern(st, now)), shotSeed, pelletCount);
            else if (pelletCount >= 2 && dirs.Length < pelletCount) dirs = ResampleCone(mean, stats.AdsSpread, pelletCount);   // v06r-security (SRV-2): the full pellet count
            // The real maximum cone the client can legitimately produce: spread while moving (or ADS if larger) plus the bloom cap
            // (2 x hip spread), with a little slack for the pellet mean not being exactly the aim axis.
            double baseCone = Math.Max(stats.HipSpread * Math.Max(1f, props.MoveSpreadMult), stats.AdsSpread);
            double maxCone = (baseCone + 2.0 * stats.HipSpread) * 1.25 + 0.5;
            if (!seeded) for (int i = 0; i < dirs.Length; i++) dirs[i] = AimMath.ClampToCone(dirs[i], mean, maxCone);

            // Shotguns: the pellets must actually spread (defeats "all pellets on one point"). A uniform disc of radius s has an RMS
            // angle of s / sqrt(2); anything far below the ADS cone is resampled with the server's RNG.
            if (!seeded && dirs.Length >= 4)   // v06r-security: only unpatterned multi-pellet loads still use this check
            {
                double ss = 0;
                foreach (Vec3d d in dirs) { double a = AimMath.AngleDeg(d, mean); ss += a * a; }
                // the pattern (not the pointing cone) is what spreads the pellets of one shell
                double patternDeg = ShotPattern.HalfAngleDeg(props.PatternInPerYd, stats.Ammo?.PatternMult ?? 1f, dirs.Length);
                // v06-smallwins: a crouched shooter's own ADS cone is smaller (CrouchAim), so the plausibility floor shrinks with it
                double crouch = CrouchAim.Factor(ent.Controls.Sneak, ent.Controls.TriesToMove, ent.OnGround, ArsenalConfig.Current.CrouchSpreadMult);
                double fullDeg = patternDeg > 0 ? patternDeg : stats.AdsSpread * crouch;
                double rms = Math.Sqrt(ss / dirs.Length), minRms = 0.35 * fullDeg / Math.Sqrt(2);
                if (rms < minRms)
                {
                    for (int i = 0; i < dirs.Length; i++) dirs[i] = patternDeg > 0 ? ShotPattern.Sample(mean, patternDeg, sapi.World.Rand) : AimMath.SampleCone(mean, stats.AdsSpread * crouch, sapi.World.Rand);
                }
            }

            // --- consume the round (authoritative)
            bool infinite = ArsenalTestHooks.InfiniteAmmo(player);
            string firedType = GunStackUtil.GetLoadedType(stack);   // v07-bridge
            int roundTier = infinite ? 0 : GunStackUtil.ConsumeRound(stack);   // test menu: infinite ammo; the case wear of THIS round
            if (MisfireNow(player, slot, stack, props, p, st, now, firedType, shotSeed, origin)) return;   // v07-bridge: a corroded round misfired (no shot, the gun jams)
            if (!infinite && props.EjectsCasings && GunActions.KeepsSpent(props)) GunActions.AddSpent(stack, GunStackUtil.GetLoadedType(stack), roundTier, stats.MagSize);   // v06g-mech: the case stays in the chamber until the reload (v06r-security SRV-4: the effective mag size)
            else if (!infinite && props.EjectsCasings)
            {
                try { Casings.OnShot(player, props.Caliber, ent.Pos.Yaw, GunStackUtil.GetLoadedType(stack), roundTier); }   // handloading: the spent case (batched)
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.casing", "Casing recovery failed", e); }
            }
            GunStackUtil.SetSeq(stack, p.Seq);
            ShotSeq.CommitShot(stack, sapi.World.Rand);   // v06r-security (BAL-7): the server counts the shot index
            st.LastShotMs = now;
            ApplyWear(player, slot, props, out bool jammedNow, out bool brokeNow);
            slot.MarkDirty();

            // --- the shot
            ShotOutcome outcome = null;
            float range = SoundRangeOf(props, stats, ballistic);
            if (props.HasProjectile)
            {
                Vec3d launch = origin.AddCopy(mean.X * 1.2, mean.Y * 1.2, mean.Z * 1.2);
                if (!ClearPath(sapi.World, origin, launch)) launch = origin.Clone();   // hugging a wall: do not spawn past it
                try { ExplosivesApi.LaunchRocket(ent, launch, mean, props.LaunchSpeed); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.rocket", "LaunchRocket failed", e); }
            }
            else if (lobType != null) LaunchLobbed(ent, origin, mean, stats, shotSeed);   // v06-launchers: the lobbed 40 mm grenade (v06r-security: server seed)
            else if (ballistic != null)
            {
                try { FireBallistic(player, stack, stats, ballistic, origin, dirs, p, range + 32f, shotSeed); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.ballistic", "Simulated shot failed", e); }
            }
            else
            {
                try { outcome = ShotResolver.Resolve(sapi, player, stats, origin, dirs); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.resolve", "Shot resolution failed", e); }
                if (outcome != null && outcome.AnyHit) channel.SendPacket(new HitConfirmPacket { Headshot = outcome.AnyHeadshot, Kill = outcome.AnyKill }, player);
            }

            // --- sound for everyone else (the shooter's client already played its own copy)
            string fireSound = stats.Suppressed && props.Sounds.FireSuppressed != null ? props.Sounds.FireSuppressed : props.Sounds.Fire;
            PlayShotRemote(fireSound, origin, player, props, stats, range);   // v06-audio: distant variant, delay, ear-ring data (was PlayRemote)
            MechAfterShot(player, stack, props, origin);   // v06g-mech: the en-bloc clip pings out after the last round
            if (props.NeedsCycle && props.Sounds.Cycle != null)
            {
                string cyc = props.Sounds.Cycle;
                sapi.Event.RegisterCallback(_ =>
                {
                    // A throwing callback is re-raised by the event manager: always catch.
                    try
                    {
                        if (player.Entity != null) PlayRemote(cyc, player.Entity.Pos.X, player.Entity.Pos.InternalY + 1.4, player.Entity.Pos.Z, player, 16f, 0.8f);   // v06r-integration: InternalY like the other CLI-4 calls
                    }
                    catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.cyclesound", "Cycle sound failed", e); }
                }, (int)(GunTiming.CycleSoundDelay * 1000));
            }

            if (ballistic == null)
            {
                try { BroadcastFx(player, stack, origin, dirs, outcome, stats.Suppressed, props.HasProjectile || lobType != null, range + 32f); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.fx", "Shot FX broadcast failed", e); }
            }

            if (jammedNow)
            {
                SendEvent(player, GunEvent.Jammed);
                PlayRemote(props.Sounds.Jam, origin.X, origin.Y, origin.Z, null, 16f, 1f);
            }
            if (brokeNow) SendEvent(player, GunEvent.Broken);

            // --- noise (throttled: one sweep per shooter per 0.5 s)
            if (now - st.LastNoiseMs >= 500)   // v07-bridge: the sweep always runs (the bridge event is pushed whatever the flags say); v06-smallwins: also scares prey
            {
                st.LastNoiseMs = now;
                float noiseRadius = Bridge.BridgeNoise.PushShot(sapi.World, origin, stats, ballistic, Bridge.BridgeNoise.KindShot, ent.EntityId, stack.Collectible.Code.ToString());   // v07-bridge: radius + push in one shared function
                if (ArsenalConfig.Current.NoiseAttractsMobs || ArsenalConfig.Current.NoiseScaresAnimals)
                    // v06-smallwins: seek/flee flags; v06-audio: radius x EnclosedNoiseMult in caves/tunnels/rooms
                    NoiseAggro.Alert(sapi.World, ent, origin, EnclosedNoiseRadius(noiseRadius, origin, stats), ArsenalConfig.Current.NoiseAttractsMobs, ArsenalConfig.Current.NoiseScaresAnimals);
            }
        }

        /// <summary>Sends the pending (coalesced) reject for this shooter: the acknowledged seq and the authoritative ammo.</summary>
        private void FlushReject(IServerPlayer player, ShooterState st, ItemStack stack, long now)
        {
            if (st.RejectSeq < 0) return;
            int seq = st.RejectSeq;
            st.RejectSeq = -1;
            st.LastRejectSentMs = now;
            SendEvent(player, st.RejectEvent, 0f, stack != null ? GunStackUtil.GetAmmo(stack) : -1, seq);
        }

        /// <summary>Durability per shot (x config) and the jam roll. Never destroys the gun (broken at 0).</summary>
        private void ApplyWear(IServerPlayer player, ItemSlot slot, FirearmProps props, out bool jammedNow, out bool brokeNow)
        {
            jammedNow = false;
            brokeNow = false;
            ItemStack stack = slot.Itemstack;
            ArsenalConfig cfg = ArsenalConfig.Current;

            if (cfg.EnableDurability && stack.Collectible.GetMaxDurability(stack) > 0 && !ArsenalTestHooks.NoDurabilityLoss(player))   // test menu: no durability loss
            {
                // DurabilityMult multiplies the shots a gun lasts: cost per shot = 1 / mult, the fraction applied probabilistically.
                double cost = 1.0 / Math.Max(0.01, cfg.DurabilityMult);
                int whole = (int)Math.Floor(cost);
                if (sapi.World.Rand.NextDouble() < cost - whole) whole++;
                if (whole > 0)
                {
                    bool was = GunStackUtil.IsBroken(stack);
                    stack.Collectible.DamageItem(sapi.World, player.Entity, slot, whole, destroyOnZeroDurability: false);
                    brokeNow = !was && GunStackUtil.IsBroken(stack);
                }
            }

            if (cfg.EnableJamming && !brokeNow && !GunStackUtil.IsJammed(stack))
            {
                if (sapi.World.Rand.NextDouble() < GunStackUtil.JamChance(stack, props))
                {
                    GunStackUtil.SetJammed(stack, true);
                    jammedNow = true;
                }
            }
        }

        private static Vec3d[] ParseDirs(float[] raw, int pellets)
        {
            if (raw == null || raw.Length < 3) return null;
            int n = Math.Min(raw.Length / 3, Math.Max(1, pellets));
            var list = new List<Vec3d>(n);
            for (int i = 0; i < n; i++)
            {
                double x = raw[i * 3], y = raw[i * 3 + 1], z = raw[i * 3 + 2];
                if (!AimMath.IsFinite(x) || !AimMath.IsFinite(y) || !AimMath.IsFinite(z)) continue;
                if (x * x + y * y + z * z < 1e-6) continue;
                list.Add(AimMath.Normalized(new Vec3d(x, y, z)));
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        private static Vec3d Mean(Vec3d[] dirs)
        {
            var m = new Vec3d();
            foreach (Vec3d d in dirs) m.Add(d);
            return AimMath.Normalized(m);
        }

        /// <summary>
        /// Gun sound for everyone in range except <paramref name="except"/> (null = everyone, shooter included). It is NOT played by the
        /// world on the server: each client plays it itself (GunSoundPacket) so the local WeaponVolume option applies.
        /// </summary>
        private void PlayRemote(string path, double x, double y, double z, IServerPlayer except, float range, float volume)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                float r2 = (range + 4f) * (range + 4f);
                var pos = new Vec3d(x, y, z);
                var targets = new List<IServerPlayer>();
                foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
                {
                    if (pl is not IServerPlayer sp || sp == except || sp.Entity == null) continue;
                    if (sp.ConnectionState != EnumClientState.Playing) continue;
                    if (sp.Entity.Pos.SquareDistanceTo(pos) <= r2) targets.Add(sp);
                }
                if (targets.Count == 0) return;
                channel.SendPacket(new GunSoundPacket { Path = path, X = x, Y = y, Z = z, Range = range, Volume = volume }, targets.ToArray());
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gunsound", "Gun sound broadcast failed", e); }
        }

        private void BroadcastFx(IServerPlayer shooter, ItemStack stack, Vec3d origin, Vec3d[] dirs, ShotOutcome outcome, bool suppressed, bool projectile, float radius, bool gl = false)
        {
            var pkt = new ShotFxPacket
            {
                ShooterId = shooter.Entity.EntityId,
                ItemId = stack.Id,
                OriginX = origin.X, OriginY = origin.Y, OriginZ = origin.Z,
                Suppressed = suppressed,
                Projectile = projectile,
                Gl = gl,
            };
            int n = outcome?.Ends?.Length ?? 0;
            pkt.Ends = new float[n * 3];
            pkt.HitTypes = new byte[n];
            for (int i = 0; i < n; i++)
            {
                pkt.Ends[i * 3] = (float)(outcome.Ends[i].X - origin.X);
                pkt.Ends[i * 3 + 1] = (float)(outcome.Ends[i].Y - origin.Y);
                pkt.Ends[i * 3 + 2] = (float)(outcome.Ends[i].Z - origin.Z);
                pkt.HitTypes[i] = (byte)outcome.Types[i];
            }
            if (projectile && dirs.Length > 0)
            {
                // Launchers: send the launch direction as a short "end" so observers can orient the backblast.
                pkt.Ends = new[] { (float)dirs[0].X, (float)dirs[0].Y, (float)dirs[0].Z };
                pkt.HitTypes = new[] { (byte)ShotHitType.None };
            }

            float r2 = radius * radius;
            var targets = new List<IServerPlayer>();
            foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
            {
                if (pl is not IServerPlayer sp || sp == shooter || sp.Entity == null) continue;
                if (sp.ConnectionState != EnumClientState.Playing) continue;
                if (sp.Entity.Pos.SquareDistanceTo(origin) <= r2) targets.Add(sp);
            }
            if (targets.Count > 0) channel.SendPacket(pkt, targets.ToArray());
        }

        // ================================================================== actions

        private void OnActionPacket(IServerPlayer player, GunActionPacket p)
        {
            try { HandleAction(player, p); }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.action", "Gun action from " + player?.PlayerName + " failed", e); }
        }

        private void HandleAction(IServerPlayer player, GunActionPacket p)
        {
            if (player?.Entity == null || p == null) return;
            if (player.ConnectionState != EnumClientState.Playing) return;   // v06-reliability: no state / animation work for a player that is still joining
            ShooterState st = StateOf(player);
            if (!st.AllowAction(sapi.World.ElapsedMilliseconds)) return;   // v06-reliability: flood guard (see ShooterState.AllowAction)
            bool sameSlot = p.HotbarSlot == GunSlotNumber(player);   // v06-tripod: MountSlot while manning
            // review-2026-12: like HandleFire, a dead player or a spectator does not reload, unjam, switch modes or aim (ADS off and a reload cancel are still taken)
            bool canAct = player.Entity.Alive && player.WorldData?.CurrentGameMode != EnumGameMode.Spectator;
            if (p.Action == (int)GunAction.CancelReload && player.Entity.Alive) canAct = true;

            if (p.Action == (int)GunAction.Ads)
            {
                FirearmProps aprops = null;
                bool ads = p.Value == 1 && sameSlot && canAct && TryGetHeldGun(player, out _, out aprops);
                if (st.Ads && !ads) st.AdsOffMs = sapi.World.ElapsedMilliseconds;   // v06r-security (SRV-2): aimed-pattern grace
                st.Ads = ads;
                ApplyMoveStats(player, st);
                // raise the gun at once (the tick keeps the pose up to date afterwards)
                if (ads && player.Entity.Alive) SetHoldAnimation(player, st, PoseFor(player, st, aprops, sapi.World.ElapsedMilliseconds));
                return;
            }

            if (!canAct || !sameSlot || !TryGetHeldGun(player, out ItemSlot slot, out FirearmProps props))
            {
                // Answer refusals so the client does not sit in "RELOADING" / "CLEARING JAM" until its safety timeout.
                if (p.Action == (int)GunAction.Reload) SendEvent(player, GunEvent.ReloadCancel, hotbarSlot: p.HotbarSlot);
                else if (p.Action == (int)GunAction.Unjam) SendEvent(player, GunEvent.UnjamCancel, hotbarSlot: p.HotbarSlot);
                return;
            }
            MigrateCaliber(player, slot);   // 0.520: stale rounds of the old caliber come out before a reload, unjam or type swap
            MigrateAttachments(player, slot);   // 0.520
            ItemStack stack = slot.Itemstack;
            long now = sapi.World.ElapsedMilliseconds;
            if (TryHandleGlAction(player, slot, props, st, p, now)) return;   // v06-launchers: M203 modes, reload, ammo type, leaf range

            switch ((GunAction)p.Action)
            {
                case GunAction.Reload:
                    if (GunStackUtil.IsJammed(stack)) { StartUnjam(player, slot, props, st, now); break; }
                    if (GunActions.IsEnbloc(props) && !EnblocReloadGate(player, slot, props, st, now, p.Value == 1)) break;   // v06g-mech: clip only when empty, or eject the partial clip first
                    StartReload(player, slot, props, st, now);
                    break;

                case GunAction.Unjam:
                    StartUnjam(player, slot, props, st, now);
                    break;

                case GunAction.CancelReload:
                    if (st.Reloading && st.MechStage != ReloadStage.None) { MechFinishEarly(player, st, now); break; }   // v06g-mech: close the open action
                    if (st.Reloading && st.ReloadSingle) { st.CancelReload(); SendEvent(player, GunEvent.ReloadCancel); }
                    break;

                case GunAction.Bayonet:   // v06-bayonet (FirearmServer.Bayonet.cs)
                    HandleBayonet(player, slot, props, st, now);
                    break;

                case GunAction.CycleAmmo:
                    CycleAmmo(player, slot, props, st);
                    break;

                case GunAction.Zero:
                    SetZero(slot, p.Value);
                    break;

                case GunAction.FireMode:
                    if (props.FireModes.Length > 1 && p.Value >= 0 && p.Value < props.FireModes.Length)
                    {
                        GunStackUtil.SetModeIndex(stack, p.Value);
                        slot.MarkDirty();
                    }
                    break;
            }
        }

        private void StartReload(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, long now)
        {
            ItemStack stack = slot.Itemstack;
            if (st.Busy || GunStackUtil.IsBroken(stack))
            {
                // Already reloading: the client mirrors that, keep quiet. Anything else (unjamming, broken): tell it to stop waiting.
                if (!st.Reloading) SendEvent(player, GunEvent.ReloadCancel);
                return;
            }

            FirearmStats stats = FirearmStats.Compute(stack, sapi.World);
            int loaded = GunStackUtil.GetAmmo(stack);
            bool creative = IsCreative(player);

            if (TryOpenToClear(player, slot, props, st, stats, now)) return;   // v06r-dataqol: open to clear the fired cases without ammunition

            // --- which ammo type this reload loads: the selected one; an empty gun falls back to the next type in the inventory
            string loadedType = GunStackUtil.GetLoadedType(stack);
            string target = AmmoTypes.Enabled ? GunStackUtil.GetSelectedType(stack) : AmmoTypes.Fmj;
            if (!creative && AmmoUtil.CountAmmo(player.Entity, props.Caliber, target) <= 0)
            {
                string alt = loaded <= 0 ? NextAvailableType(player, props.Caliber, target, false) : null;
                if (alt == null)
                {
                    if (loaded > 0 && AmmoTypes.Enabled && AmmoUtil.CountAmmo(player.Entity, props.Caliber) > 0)
                        SendEvent(player, GunEvent.NoneLeft, type: target);
                    SendEvent(player, GunEvent.ReloadCancel);
                    st.MechExtraSec = 0f;   // v06r-security (SRV-8): a refused reload does not carry the en-bloc ejection time to the next one
                    return;
                }
                target = alt;
                GunStackUtil.SetSelectedType(stack, target);
                slot.MarkDirty();   // v06r-security (SRV-8): the client shows the fallback type even if this reload is cancelled
                SendEvent(player, GunEvent.Fallback, type: target);
            }
            bool swap = loaded > 0 && target != loadedType;   // the loaded rounds go back to the inventory, the magazine is refilled with the new type
            if ((loaded >= stats.MagSize && !swap) || (!creative && AmmoUtil.CountAmmo(player.Entity, props.Caliber, target) <= 0))
            {
                SendEvent(player, GunEvent.ReloadCancel);
                st.MechExtraSec = 0f;   // v06r-security (SRV-8)
                return;
            }

            if (StartMechReload(player, slot, props, st, stats, now, loaded, target, swap)) return;   // v06g-mech: staged reload (FirearmServer.Actions.cs)
            // Tactical magazine reloads are shorter (the view model skips the charge); shells: per-shell time. A type swap is a full reload.
            float seconds = props.MagReloadSeconds(stats.ReloadTime, swap ? 0 : loaded) + st.MechExtraSec;   // v06g-mech: + the en-bloc clip ejection
            st.MechExtraSec = 0f;
            st.Reloading = true;
            st.ReloadSingle = props.ReloadsSingly;
            st.ShellSeconds = stats.ReloadTime;
            st.ReloadEndMs = now + (long)(seconds * 1000);
            st.ReloadSlot = GunSlotNumber(player);   // v06-tripod
            st.ReloadStack = stack;
            st.ReloadFromEmpty = loaded <= 0 || swap;
            st.ReloadType = target;
            st.ReloadSwap = swap;
            SendEvent(player, GunEvent.ReloadStart, seconds);

            // Other players hear the single reload-<category> sound once at the start (shell reloads: one per shell in OnTick).
            // The shooter's own client plays the per-keyframe component sounds instead (Client/ViewModel/ViewModelAnimator).
            if (!st.ReloadSingle)
            {
                EntityPlayer e = player.Entity;
                PlayRemote(props.Sounds.Reload, e.Pos.X, e.Pos.InternalY + 1.2, e.Pos.Z, player, 16f, 0.9f);
            }
        }

        private void StartUnjam(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, long now)
        {
            if (st.Busy || !GunStackUtil.IsJammed(slot.Itemstack))
            {
                if (!st.Unjamming) SendEvent(player, GunEvent.UnjamCancel);   // refused: the client must not wait for UnjamDone
                return;
            }
            st.Unjamming = true;
            st.UnjamEndMs = now + UnjamMs;
            st.UnjamSlot = GunSlotNumber(player);   // v06-tripod
            st.UnjamStack = slot.Itemstack;
            SendEvent(player, GunEvent.UnjamStart, UnjamMs / 1000f);
            EntityPlayer e = player.Entity;
            PlayRemote(props.Sounds.Unjam, e.Pos.X, e.Pos.InternalY + 1.2, e.Pos.Z, player, 16f, 0.9f);
        }

        // ================================================================== tick: reload/unjam completion, movement stats

        private void OnTick(float dt)
        {
            long now = sapi.World.ElapsedMilliseconds;
            foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
            {
                if (pl is not IServerPlayer player || player.Entity == null) continue;
                // Players still joining (e.g. "Delayed join, need to load one spawn chunk first") have an entity whose
                // animation managers are not wired up yet; touching them throws every tick and VS shuts the server down.
                if (player.ConnectionState != EnumClientState.Playing || !player.Entity.Alive) continue;
                try { TickPlayer(player, now); }
                catch (Exception ex)
                {
                    // Never let one player's bad state spam the log: VS shuts the server down after too many errors. Throttled per
                    // player (and forgotten on disconnect), so a later problem of the same player is still reported.
                    SafeRun.Warn(sapi.Logger, "tick:" + player.PlayerUID, "Firearm tick failed for " + player.PlayerName, ex);
                }
            }
        }

        private void TickPlayer(IServerPlayer player, long now)
        {
            {
                if (!states.TryGetValue(player.PlayerUID, out ShooterState st))
                {
                    // Only create state for players that actually hold a gun.
                    if (player.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible is not MAItemFirearm
                        && Tripod.TripodHooks.MannedGunSlot(player.Entity) == null) return;   // v06-tripod: or a manned tripod gun
                    st = StateOf(player);
                }

                bool holding = TryGetHeldGun(player, out ItemSlot slot, out FirearmProps props);
                int slotNum = GunSlotNumber(player);   // v06-tripod
                if (holding && player.Entity.Alive && !st.Reloading) MigrateCaliber(player, slot);   // 0.520: a held gun whose caliber changed gives its old rounds back
                if (holding && player.Entity.Alive && !st.Reloading) MigrateAttachments(player, slot);   // 0.520: a held gun gives back an attachment that no longer fits it

                if (st.RejectSeq >= 0) FlushReject(player, st, holding ? slot.Itemstack : null, now);   // trailing edge of coalesced rejects

                if (st.Reloading)
                {
                    // Identity is the stack object, not the item type: another M4A1 dragged into the slot mid-reload must not inherit it.
                    if (!holding || slotNum != st.ReloadSlot) st.CancelReload();
                    else if (!ReferenceEquals(slot.Itemstack, st.ReloadStack)) { st.CancelReload(); SendEvent(player, GunEvent.ReloadCancel); }
                    else if (now >= st.ReloadEndMs) TickReload(player, slot, props, st, now);
                }
                if (st.Unjamming)
                {
                    if (!holding || slotNum != st.UnjamSlot) st.CancelUnjam();
                    else if (!ReferenceEquals(slot.Itemstack, st.UnjamStack)) { st.CancelUnjam(); SendEvent(player, GunEvent.UnjamCancel); }
                    else if (now >= st.UnjamEndMs)
                    {
                        st.CancelUnjam();
                        GunStackUtil.SetJammed(slot.Itemstack, false);
                        slot.MarkDirty();
                        SendEvent(player, GunEvent.UnjamDone);
                    }
                }

                if (!holding) st.Ads = false;
                ApplyMoveStats(player, st, holding ? props : null);
                TickBipod(player, st, holding, props, now);   // v052-heavy (FirearmServer.Heavy.cs)
                SetHoldAnimation(player, st, holding && player.Entity.Alive ? PoseFor(player, st, props, now) : null);
            }
        }

        private void TickReload(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, long now)
        {
            if (st.MechStage != ReloadStage.None) { TickMechReload(player, slot, props, st, now); return; }   // v06g-mech: staged reload (FirearmServer.Actions.cs)
            ItemStack stack = slot.Itemstack;
            FirearmStats stats = FirearmStats.Compute(stack, sapi.World);
            int loaded = GunStackUtil.GetAmmo(stack);
            bool creative = IsCreative(player);
            string rtype = st.ReloadType;
            if (st.ReloadSwap) loaded = 0;   // the old rounds are replaced (returned once a new round is actually taken)
            int want = Math.Max(0, stats.MagSize - loaded);

            if (st.ReloadSingle)
            {
                List<(int tier, int count)> gotTiers = null;
                int got = want <= 0 ? 0 : (creative ? 1 : AmmoUtil.TakeAmmo(player.Entity, props.Caliber, 1, rtype, out gotTiers));
                if (got > 0)
                {
                    SwapOut(player, stack, props, st, creative);
                    LoadRounds(stack, rtype, got, gotTiers);
                    slot.MarkDirty();
                    SendEvent(player, GunEvent.ShellLoaded, ammo: loaded + got);
                    EntityPlayer e = player.Entity;
                    PlayRemote(props.Sounds.Reload, e.Pos.X, e.Pos.InternalY + 1.2, e.Pos.Z, player, 16f, 0.8f);
                }
                bool full = loaded + got >= stats.MagSize;
                bool empty = !creative && AmmoUtil.CountAmmo(player.Entity, props.Caliber, rtype) <= 0;
                if (got <= 0 || full || empty)
                {
                    st.CancelReload();
                    SendEvent(player, GunEvent.ReloadDone, ammo: GunStackUtil.GetAmmo(stack));
                    // An empty tube ends with the pump rack clip: firing waits for it (the client blocks the same time).
                    if (GunActions.RacksAfterEmptyLoad(props) && st.ReloadFromEmpty && GunStackUtil.GetAmmo(stack) > 0) st.NoFireUntilMs = now + GunTiming.PumpRackMs; // v06g-mech: also the lever
                }
                else
                {
                    // Advance from the previous deadline, not from "now" (a 50 ms tick would add up to 50 ms per shell); resync after a stall.
                    st.ReloadEndMs += (long)(st.ShellSeconds * 1000);
                    if (now - st.ReloadEndMs > 500) st.ReloadEndMs = now;
                }
                return;
            }

            // Magazine: tactical reload keeps the rounds still in the gun (no +1 in the chamber).
            List<(int tier, int count)> movedTiers = null;
            int moved = want <= 0 ? 0 : (creative ? want : AmmoUtil.TakeAmmo(player.Entity, props.Caliber, want, rtype, out movedTiers));
            if (moved > 0)
            {
                SwapOut(player, stack, props, st, creative);
                LoadRounds(stack, rtype, moved, movedTiers);
                slot.MarkDirty();
            }
            st.CancelReload();
            SendEvent(player, GunEvent.ReloadDone, ammo: GunStackUtil.GetAmmo(stack));
        }

        /// <summary>Adds <paramref name="count"/> rounds of the type behind the ones in the gun, each with its own case wear (<paramref name="tiers"/> null: factory rounds).</summary>
        private static void LoadRounds(ItemStack stack, string type, int count, List<(int tier, int count)> tiers)
        {
            List<(int tier, int count)> runs = GunStackUtil.GetLoadedRounds(stack);
            int tracked = 0;
            if (tiers != null) foreach (var t in tiers) { LoadedRounds.Append(runs, t.tier, t.count); tracked += t.count; }
            LoadedRounds.Append(runs, 0, count - tracked);
            GunStackUtil.SetLoadedType(stack, type);
            GunStackUtil.SetAmmo(stack, GunStackUtil.GetAmmo(stack) + count);
            GunStackUtil.SetLoadedRounds(stack, runs);
        }

        /// <summary>Type swap: gives the rounds still in the gun back to the inventory as the type they are, one stack per case tier (nothing in creative: it is infinite there).</summary>
        private void SwapOut(IServerPlayer player, ItemStack stack, FirearmProps props, ShooterState st, bool creative)
        {
            if (!st.ReloadSwap) return;
            st.ReloadSwap = false;
            if (!creative && GunStackUtil.GetAmmo(stack) > 0)
                AmmoUtil.GiveRounds(player.Entity, props.Caliber, GunStackUtil.GetLoadedType(stack), GunStackUtil.GetLoadedRounds(stack));
            GunStackUtil.SetAmmo(stack, 0);
            GunStackUtil.SetLoadedRounds(stack, null);
        }

        /// <summary>The next ammo type after <paramref name="current"/> (canonical order, wrapping) that has rounds in the inventory; null when there is none other than current.</summary>
        private string NextAvailableType(IServerPlayer player, string caliber, string current, bool creative)
        {
            List<string> avail = AmmoUtil.AvailableTypes(player.Entity, sapi.World, caliber, creative);
            if (avail.Count == 0) return null;
            int cur = AmmoTypes.OrderIndex(current);
            string best = null; int bestDist = int.MaxValue;
            int n = AmmoTypes.Order.Length;
            foreach (string t in avail)
            {
                if (t == current) continue;
                int d = ((AmmoTypes.OrderIndex(t) - cur) % n + n) % n;
                if (d < bestDist) { bestDist = d; best = t; }
            }
            return best;
        }

        /// <summary>Cycle key: selects the next type available for the caliber. It takes effect on the next reload (the loaded rounds keep their type).</summary>
        private void CycleAmmo(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st)
        {
            if (!AmmoTypes.Enabled || st.Reloading) return;
            ItemStack stack = slot.Itemstack;
            string cur = GunStackUtil.GetSelectedType(stack);
            string next = NextAvailableType(player, props.Caliber, cur, IsCreative(player));
            if (next == null)
            {
                SendEvent(player, GunEvent.NoOtherType);
                return;
            }
            GunStackUtil.SetSelectedType(stack, next);
            slot.MarkDirty();
        }

        /// <summary>
        /// Walk speed modifiers (additive "walkspeed" stat). Only re-set on change: Stats.Set is replicated via WatchedAttributes.
        /// The client sets the same values locally for instant response (player movement is client-authoritative).
        /// </summary>
        private void ApplyMoveStats(IServerPlayer player, ShooterState st, FirearmProps props = null)
        {
            if (props == null) TryGetHeldGun(player, out _, out props);
            EntityPlayer e = player.Entity;
            float held = props != null ? props.HeldMoveSpeedMult - 1f : 0f;
            float ads = props != null && st.Ads ? props.AdsMoveSpeedMult - 1f : 0f;

            if (Math.Abs(held - st.AppliedHeldMod) > 1e-4f)
            {
                if (Math.Abs(held) < 1e-4f) e.Stats.Remove("walkspeed", StatHeld);
                else e.Stats.Set("walkspeed", StatHeld, held, false);
                st.AppliedHeldMod = held;
            }
            if (Math.Abs(ads - st.AppliedAdsMod) > 1e-4f)
            {
                if (Math.Abs(ads) < 1e-4f) e.Stats.Remove("walkspeed", StatAds);
                else e.Stats.Set("walkspeed", StatAds, ads, false);
                st.AppliedAdsMod = ads;
            }
        }

        /// <summary>
        /// Third-person pose for the current state (TpPose.Select: reload / clearing a jam, aiming or just fired, sprinting, hold).
        /// The server knows the real controls; FirearmClient picks the same pose locally for an instant response.
        /// </summary>
        private string PoseFor(IServerPlayer player, ShooterState st, FirearmProps props, long now)
        {
            EntityPlayer e = player.Entity;
            EntityControls c = e.MountedOn == null ? e.Controls : null;
            bool sprinting = c != null && c.Sprint && c.TriesToMove;
            bool aim = st.Ads, fired = now - st.LastShotMs < TpPose.FireRaiseMs;
            Tripod.TripodHooks.GunnerPose(e, ref aim, ref fired);   // v06-tripod: a gunner's hands stay on the mounted gun
            // v052-gaps: the bayonet stab and the draw from the sling / holster (its speed follows the draw time, HolsterDrawTimeMult)
            bool stabbing = now < st.StabUntilMs;
            bool drawing = Holster.HolsterHooks.ServerDrawPose(player.PlayerUID, now, player.InventoryManager?.ActiveHotbarSlot?.Itemstack, out float drawSec);
            string code = TpPose.Select(props, aim, fired, sprinting, st.Busy, stabbing, drawing);
            st.PoseSpeed = drawing && code != null && code == props?.DrawAnimation ? TpPose.DrawSpeed(Holster.HolsterRules.BaseDrawSeconds(props.Category), drawSec) : 1f;
            return TpPose.Resolve(e, code, sapi.Logger);
        }

        /// <summary>
        /// The gun's pose animation (TpPose: hold / aim / sprint / reload, one at a time), kept running while a gun is held.
        /// Server-started animations are synced to every client. Vanilla's held-ready/idle keys are not used for guns: vanilla
        /// stops them whenever LMB or RMB is down (firing / aiming), which would drop the hands and the gun posed on them.
        /// Re-asserted every tick so a vanilla stop (slot change bookkeeping, death) cannot leave the gun unposed; a pose change
        /// stops the old animation (it eases out while the new one eases in).
        /// </summary>
        private static void SetHoldAnimation(IServerPlayer player, ShooterState st, string anim)
        {
            var am = player.Entity?.AnimManager;
            if (am == null) return;
            try
            {
                if (st.HoldAnim != anim)
                {
                    if (st.HoldAnim != null) am.StopAnimation(st.HoldAnim);
                    st.HoldAnim = anim;
                }
                if (anim != null && !am.IsAnimationActive(anim)) TpPose.Start(am, player.Entity, anim, st.PoseSpeed);   // v052-gaps: draw speed
            }
            catch (System.Exception)
            {
                // PlayerAnimationManager can throw while the player entity is (re)initialising (join, respawn, dimension
                // change). The hold pose is cosmetic and re-asserted next tick, so never let it take down the server tick.
                st.HoldAnim = null;
            }
        }

        /// <summary>v052-fixes: stops the recorded pose (draw, stab, hold ...); the tick restarts the right one for the gun in hand.</summary>
        private static void StopPose(IServerPlayer player, ShooterState st)
        {
            if (st.HoldAnim == null) return;
            try { player.Entity?.AnimManager?.StopAnimation(st.HoldAnim); } catch (Exception) { /* cosmetic */ }
            st.HoldAnim = null;
            st.PoseSpeed = 1f;
        }

        /// <summary>v052-fixes: HolsterServer.DrawPose starts the draw pose through here so it is recorded as the hold animation (and stopped on a slot change or death).</summary>
        private void StartDrawPose(IServerPlayer player, string code, float speed)
        {
            ShooterState st = StateOf(player);
            st.PoseSpeed = speed;
            SetHoldAnimation(player, st, code);
        }

        private void OnSlotChanged(IServerPlayer player, ActiveSlotChangeEventArgs args)
        {
            if (!states.TryGetValue(player.PlayerUID, out ShooterState st)) return;
            if (Tripod.TripodHooks.MannedGunSlot(player.Entity) != null) return;   // v06-tripod: the tripod gun does not change with the hotbar
            st.CancelReload();
            st.CancelUnjam();
            st.Ads = false;
            FoldBipod(player, st);   // v052-heavy
            st.StabUntilMs = -100000;   // v052-fixes: the next gun does not replay the lunge
            if (st.HoldAnim != null && (st.HoldAnim.StartsWith("ma-draw-", StringComparison.Ordinal) || st.HoldAnim.StartsWith("ma-stab-", StringComparison.Ordinal)))
                StopPose(player, st);   // v052-fixes: a draw / stab pose of the old gun never lingers (a plain hold pose is left for the tick to swap, no gap)
            // Movement stats are re-evaluated on the next tick for the new slot.
        }

        private void ResetPlayer(IServerPlayer player, bool removeStats)
        {
            if (player == null || !states.TryGetValue(player.PlayerUID, out ShooterState st)) return;
            st.CancelReload();
            st.CancelUnjam();
            st.Ads = false;
            st.BurstShots = 0;
            st.RejectSeq = -1;
            FoldBipod(player, st);   // v052-heavy
            st.StabUntilMs = -100000;   // v052-fixes
            st.PoseSpeed = 1f;
            // StopAnimation is the API that threw during the delayed join, and on death / disconnect the entity is being torn
            // down: it must not stop the stat removal below (or, on disconnect, the state removal).
            if (st.HoldAnim != null)
            {
                try { player.Entity?.AnimManager?.StopAnimation(st.HoldAnim); } catch (Exception) { /* cosmetic */ }
                st.HoldAnim = null;
            }
            if (removeStats && player.Entity != null)
            {
                try
                {
                    player.Entity.Stats.Remove("walkspeed", StatAds);
                    player.Entity.Stats.Remove("walkspeed", StatHeld);
                }
                catch (Exception) { /* entity being torn down */ }
                st.AppliedAdsMod = 0f;
                st.AppliedHeldMod = 0f;
            }
        }
    }
}
