using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// CoD-style first-person view-model state: pose blending (hip / ADS / sprint / crouch / raise), mouse-look sway, walk bob,
    /// breathing, landing dip, recoil spring, keyframed clips (reload, unjam, fire mode, pump/bolt cycle, shell inserts) with
    /// their sound events, and the per-part matrices (magazine, slide/bolt/charging handle, pump, LMG lid and box, RPG warhead).
    ///
    /// The math is a 1:1 port of tools/shapepreview/viewmodel-emu.js (evaluate):
    ///   M = T(pos + motionPos) · Rmotion(eye: yaw Y, pitch X, roll Z) · RY(90°) · Rpose(gun: yaw Y, pitch Z, roll X)
    ///       · T(animPos) · T(pivot) · Ranim · T(-pivot) · S(scale) · T(-sight)
    ///   (v06p-pistols: with "hipAlign", "sight" here is HipGripAlign.Blend: the hand-normalized hip point at the hip, the sight at ADS)
    /// mapping mesh units (shape / 16) to GL eye space (x right, y up, -z forward). Part: Mpart = Mparent · T(pos/16) · Rabout(pivot).
    /// Everything is preallocated: Update + ComputePose allocate nothing per frame.
    ///
    /// Sounds are played client-side for the local player at the keyframe time. Fallback: when none of a clip's component
    /// sounds exist, the clip's legacy sound (e.g. reload-rifle) plays instead (see Play).
    /// </summary>
    public class ViewModelAnimator
    {
        private const int MaxParts = 8;
        private const float D2R = GameMath.DEG2RAD;

        public ViewModelConfig Cfg { get; private set; }
        /// <summary>Transform-based fallback used when the custom renderer is not active (immersive first person, mesh failure).</summary>
        public LegacyViewModel Legacy { get; } = new LegacyViewModel();

        private ICoreClientAPI capi;
        private VmGunConfig gun;
        private double now;

        // ---- motion state
        private float swayYaw, swayPitch, swayRoll, swayX, swayY, vSwayYaw, vSwayPitch, vSwayRoll, vSwayX, vSwayY;
        private float prevYaw, prevPitch;
        private bool havePrev;
        private float bobPhase, bobAmp, breathT;
        private float land, vLand;
        private bool wasOnGround = true;
        private float lastVy;
        private float steadyK = 1f;   // v06-smallwins: CrouchAim factor of this frame
        private float sprintW, crouchW, raise = 1f, shellW, shellTarget;
        private float kick, vKick, kickRollSign = 1f;
        private double blowStart = -10;
        private double thrustStart = -10;   // v06-bayonet
        private float thrustDur = 0.5f;
        private readonly Random rand = new Random();

        // ---- clip
        private VmClip clip;
        private string clipRole;
        private double clipStart;
        private float clipDur = 1f, clipLastT;
        private string clipLegacy;
        private float clipLegacyAt;
        private bool clipLegacyPending;
        private readonly int[] clipTrack = new int[MaxParts];
        private VmMeshSet clipTrackSet;
        private float blendW, bPx, bPy, bPz, bRx, bRy, bRz;      // previous clip offset, faded out after a clip switch
        private float curPx, curPy, curPz, curRx, curRy, curRz;  // last sampled clip gun offset
        private double reloadEndedAt = -10;
        private bool shellFromEmpty;

        // ---- outputs (eye space), valid after ComputePose
        public readonly float[] GunMat = Mat4f.Create();
        public readonly float[][] PartMats = new float[MaxParts][];
        public readonly bool[] PartHidden = new bool[MaxParts];
        public int PartCount { get; private set; }
        public float Fov { get; private set; } = 54f;
        public bool HasPose { get; private set; }
        /// <summary>The clip's gun track hides the item itself this frame ("hide" keys; a thrown grenade). Arms are still drawn.</summary>
        public bool GunHidden { get; private set; }
        /// <summary>First-person gloved arms (null when the rig failed to load). Bone matrices are valid while Arms.Active.</summary>
        public ArmsSolver Arms { get; private set; }
        /// <summary>Eye-space motion transform of this frame (sway, bob, breathing, landing dip): the arms' shoulders ride on it.</summary>
        public readonly float[] MotionMat = Mat4f.Create();
        private float lastDt = 1f / 60f;
        private float sprintVis;

        // ---- scratch
        private readonly float[] tmp = Mat4f.Create();
        private readonly bool[] partDone = new bool[MaxParts];
        private readonly float[] vin = new float[4], vout = new float[4];

        public ViewModelAnimator()
        {
            for (int i = 0; i < MaxParts; i++) PartMats[i] = Mat4f.Create();
        }

        public void Init(ICoreClientAPI capi, ViewModelConfig cfg)
        {
            this.capi = capi;
            Cfg = cfg;
            try { ArmsRig rig = ArmsRig.Load(capi); Arms = rig != null ? new ArmsSolver(rig) : null; }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] First-person arms rig (config/fparms.json) not loaded, arms disabled: {0}", e.Message); Arms = null; }
        }

        /// <summary>New gun in hand: reset everything and start the raise (draw) motion.</summary>
        public void SetGun(VmGunConfig g)
        {
            gun = g;
            Reset();
            raise = 0f;
        }

        /// <summary>v06-holster: restarts the raise (draw) motion with its own duration (a gun drawn from the sling / holster).</summary>
        public void SetRaiseSeconds(float seconds)
        {
            raiseSeconds = Math.Max(0f, seconds);
            raise = 0f;
        }
        private float raiseSeconds;   // v06-holster: 0 = the config RaiseSeconds

        public void Reset()
        {
            clip = null;
            clipRole = null;
            clipLegacyPending = false;
            blendW = 0f;
            kick = vKick = 0f;
            shellW = shellTarget = 0f;
            swayYaw = swayPitch = swayRoll = swayX = swayY = 0f;
            vSwayYaw = vSwayPitch = vSwayRoll = vSwayX = vSwayY = 0f;
            land = vLand = 0f;
            havePrev = false;
            raise = 1f;
            raiseSeconds = 0f;   // v06-holster
            HasPose = false;
            Arms?.Reset();
            Legacy.Reset();
        }

        /// <summary>v06-launchers: extra sway of the held gun (set per frame by FirearmClient.Launchers from the fitted attachment; 1 = none).</summary>
        public float SwayMult = 1f;
        /// <summary>v052-heavy: sway / breathing multiplier of a standing bipod (set per frame by FirearmClient.Heavy; 1 = none).</summary>
        public float BipodSteady = 1f;
        /// <summary>v052-heavy: item code path of the fitted magazine attachment (picks guns.&lt;id&gt;.attachClips; null = none).</summary>
        public string ClipVariant;
        /// <summary>v052-heavy: deploy weight of the bipod legs (0 folded .. 1 set up; set per frame by FirearmClient.Heavy).</summary>
        public float BipodW;

        public bool ClipActive => clip != null;
        public bool ReloadClipActive => clip != null && clipRole != null && clipRole.StartsWith("reload", StringComparison.Ordinal);

        // ================================================================== events (called by FirearmClient)

        /// <summary>v06-bayonet: starts the bayonet lunge (the whole gun jabs forward and recovers over <paramref name="seconds"/>).</summary>
        public void StartThrust(float seconds)
        {
            thrustStart = now;
            thrustDur = Math.Max(0.1f, seconds);
            if (clipRole == "inspect") StopClip();
        }

        /// <summary>Shot fired: recoil spring impulse, random roll, pistol slide blowback.</summary>
        public void Kick(float strength = 1f)
        {
            float w = (float)Math.Sqrt(Math.Max(1f, Cfg?.Motion.RecoilStiffness ?? 260f));
            vKick += strength * w * 2f;
            kickRollSign = (float)(rand.NextDouble() * 2 - 1);
            blowStart = now;
            Legacy.Kick(strength);
            if (clipRole == "inspect") StopClip();
        }

        /// <summary>
        /// Plays the clip mapped to <paramref name="role"/> for this gun (reloadEmpty, reloadTactical, unjam, firemode, cycle,
        /// shellInsert, pumpRack) over <paramref name="seconds"/>. If none of the clip's component sounds exist (or there is no
        /// clip), <paramref name="legacySound"/> plays at <paramref name="legacyAtSeconds"/> instead.
        /// </summary>
        public void Play(string role, float seconds, string legacySound = null, float legacyAtSeconds = 0f)
        {
            VmClip c = Cfg?.Clip(gun?.ClipName(role, ClipVariant));   // v052-heavy: per magazine attachment (the Thompson drum)
            if (c == null)
            {
                if (legacySound != null) PlaySound(legacySound);
                return;
            }
            if (clip != null && !c.Chain) { blendW = 1f; bPx = curPx; bPy = curPy; bPz = curPz; bRx = curRx; bRy = curRy; bRz = curRz; }   // v06g-mech: a chained clip continues the held pose
            if (!c.Grip || (clip != null && !clip.Grip)) Arms?.ClipChanged();   // v06p-pistols: the hands stay on the grip through a "grip" clip (no fade from a stale snapshot while the gun kicks)
            clip = c;
            clipRole = role;
            clipStart = now;
            clipDur = Math.Max(0.05f, seconds);
            clipLastT = -1f;
            clipTrackSet = null;
            clipLegacy = null;
            clipLegacyPending = false;
            if (legacySound != null && !AnyComponentSound(c))
            {
                clipLegacy = legacySound;
                clipLegacyAt = GameMath.Clamp(legacyAtSeconds / clipDur, 0f, 1f);
                clipLegacyPending = true;
            }
        }

        /// <summary>The server's duration differs from the predicted one (ReloadStart event): keep the elapsed part, rescale the rest.</summary>
        public void RescaleReload(float seconds)
        {
            if (!ReloadClipActive || seconds <= 0.05f) return;
            clipDur = Math.Max((float)(now - clipStart) + 0.05f, seconds);
        }

        public void StartReload(bool empty, float seconds, string legacySound)
        {
            Play(empty ? "reloadEmpty" : "reloadTactical", seconds, legacySound, 0f);
            Legacy.StartDip(seconds);
        }

        public void ReloadFinished()
        {
            reloadEndedAt = now;
            Legacy.StopDip();
        }

        public void StopClip()
        {
            if (clip != null) { blendW = 1f; bPx = curPx; bPy = curPy; bPz = curPz; bRx = curRx; bRy = curRy; bRz = curRz; if (!clip.Grip) Arms?.ClipChanged(); }   // v06p-pistols: grip clip
            clip = null;
            clipRole = null;
            clipLegacyPending = false;
            Legacy.StopDip();
        }

        public void BeginShells(bool fromEmpty, float shellSeconds, string legacySound, string role = "shellInsert")   // v06g-mech: role (the Win 21's second barrel)
        {
            shellTarget = 1f;
            shellFromEmpty = fromEmpty;
            Play(role, shellSeconds, legacySound, shellSeconds * 0.56f);
            Legacy.StartDip(shellSeconds);
        }

        public void NextShell(float shellSeconds, string legacySound, string role = "shellInsert")   // v06g-mech: role
        {
            shellTarget = 1f;
            Play(role, shellSeconds, legacySound, shellSeconds * 0.56f);
            Legacy.StartDip(shellSeconds);
        }

        /// <param name="completed">false when the player interrupted it by firing (no rack).</param>
        public void EndShells(bool completed, string legacyRackSound)
        {
            shellTarget = 0f;
            reloadEndedAt = now;
            Legacy.StopDip();
            if (completed && shellFromEmpty) Play("pumpRack", 0.6f, legacyRackSound, 0.15f);
            else if (clipRole == "shellInsert" || clipRole == "shellInsert2") StopClip();   // v06g-mech: shellInsert2
            shellFromEmpty = false;
        }

        public void Unjam(float seconds)
        {
            Play("unjam", seconds);
            Legacy.StartDip(seconds);
        }

        /// <summary>CoD-style weapon inspect (data-driven clip role "inspect"); only when nothing else is playing. Interrupted by
        /// firing, ADS, sprinting and any other clip. Duration = the clip's "duration" (seconds), default 3.2 s.</summary>
        public bool Inspect()
        {
            if (clip != null || gun == null) return false;
            VmClip c = Cfg?.Clip(gun.ClipName("inspect"));
            if (c == null) return false;
            Play("inspect", c.Duration > 0f ? c.Duration : 3.2f);
            return true;
        }

        public bool InspectActive => clipRole == "inspect";
        public string ClipRole => clipRole;

        public void FireMode()
        {
            if (clip == null) Play("firemode", 0.3f);
        }

        public void Cycle(float seconds, string legacySound, float legacyAt)
        {
            Play("cycle", seconds, legacySound, legacyAt);
            Legacy.StartCycle(seconds);
        }

        private bool AnyComponentSound(VmClip c)
        {
            foreach (VmEvent e in c.Events)
                if (SoundUtil.Resolve(capi, gun.SoundPath(e.Sound), warn: false) != null) return true;
            return false;
        }

        private void PlaySound(string path)
        {
            EntityPlayer e = capi?.World?.Player?.Entity;
            if (e == null || string.IsNullOrEmpty(path)) return;
            AssetLocation loc = SoundUtil.Resolve(capi, path, warn: false);
            if (loc == null) return;
            float factor = SoundTuning.Factor(path);   // v052-soundtest: reload keyframe sounds are tunable too
            float vol = 0.9f * Config.ArsenalClientConfig.Current.WeaponVolume * factor;   // WeaponVolume client option
            if (vol > 0.001f) SoundUtil.PlayLayeredAt(capi.World, loc, e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z, null, true, 16f, vol, factor);   // v052-loudset: layered above 100 %
        }

        // ================================================================== per frame

        /// <summary>Advances motion springs, clip time and sound events. Call once per frame while a gun is held.</summary>
        public void Update(float dt, EntityPlayer ent, float adsT, bool sprinting)
        {
            now += dt;
            lastDt = dt;
            Legacy.Update(dt);
            if (Cfg == null || gun == null || ent == null) return;
            VmMotion m = Cfg.Motion;
            float adsE = Smooth(adsT);

            // ---- clip time + events
            bool frozen = VmDebug.Enabled && VmDebug.ClipT >= 0f;
            if (clip != null && frozen)
            {
                clipStart = now - Math.Min(VmDebug.ClipT, 0.9999f) * clipDur;
                clipLastT = 2f;   // no sound events while frozen
                clipLegacyPending = false;
            }
            if (clip != null)
            {
                float t = (float)((now - clipStart) / clipDur);
                float tc = Math.Min(1f, t);
                foreach (VmEvent ev in clip.Events)
                    if (ev.T > clipLastT && ev.T <= tc) PlaySound(gun.SoundPath(ev.Sound));
                if (clipLegacyPending && clipLegacyAt <= tc) { clipLegacyPending = false; PlaySound(clipLegacy); }
                clipLastT = tc;
                if (t >= 1f && clip.Hold) { clipStart = now - clipDur; t = 1f; }
                if (t >= 1f && !clip.Hold)
                {
                    if (ReloadClipActive) reloadEndedAt = now;
                    if (!clip.Grip) Arms?.ClipChanged();   // v06p-pistols
                    clip = null;
                    clipRole = null;
                    curPx = curPy = curPz = curRx = curRy = curRz = 0f;
                }
            }
            blendW = Math.Max(0f, blendW - dt / 0.15f);

            if (clipRole == "inspect" && (adsT > 0.05f || sprinting)) StopClip();

            // ---- blends
            bool sprintPose = sprinting && !ReloadClipActive && clipRole != "unjam" && adsT < 0.05f;
            sprintW = Approach(sprintW, sprintPose ? 1f : 0f, dt * m.SprintRate);
            sprintVis = sprintW;
            bool sneak = VmDebug.Enabled && VmDebug.Crouch.HasValue ? VmDebug.Crouch.Value : ent.Controls.Sneak;
            crouchW = Approach(crouchW, sneak ? 1f : 0f, dt * 6f);
            raise = Approach(raise, 1f, dt / Math.Max(0.01f, raiseSeconds > 0f ? raiseSeconds : m.RaiseSeconds));   // v06-holster: draw duration
            shellW = Approach(shellW, shellTarget, dt / 0.22f);

            // ---- mouse-look sway (the gun lags behind the camera, spring damped, clamped)
            float yaw = ent.Pos.Yaw, pitch = ent.Pos.Pitch;
            float yawRate = 0f, pitchRate = 0f;
            if (havePrev && dt > 1e-4f)
            {
                yawRate = GameMath.AngleRadDistance(prevYaw, yaw) / dt * GameMath.RAD2DEG;   // + = turning left
                pitchRate = (pitch - prevPitch) / dt * GameMath.RAD2DEG;                   // + = looking down
            }
            prevYaw = yaw; prevPitch = pitch; havePrev = true;
            // v06-smallwins: a crouched shooter is steadier (CrouchAim, same factor as the spread; sway and breathing are scaled by it)
            steadyK = Shared.BipodRules.Steady(Shared.CrouchAim.Factor(ent.Controls.Sneak, ent.Controls.TriesToMove, ent.OnGround, Config.ArsenalConfig.Current.CrouchSpreadMult), BipodSteady);   // v052-fixes: a deployed bipod replaces the crouch bonus
            float swayK = (1f - (1f - m.SwayAds) * adsE) * Config.ArsenalClientConfig.Current.ViewModelSway * steadyK   // client option ViewModelSway (feedback agent)
                * SwayMult;   // v06-launchers: a heavy under-barrel launcher (M203) sways more
            float max = m.SwayMaxDeg;
            float tYaw = GameMath.Clamp(yawRate * m.SwayYaw, -max, max) * swayK;            // turning left: muzzle lags right (−yaw)
            float tPitch = GameMath.Clamp(pitchRate * m.SwayPitch, -max, max) * swayK;      // looking down: muzzle lags up
            float tRoll = GameMath.Clamp(yawRate * m.SwayRoll, -max, max) * swayK;
            float tX = GameMath.Clamp(yawRate * m.SwayPos, -0.03f, 0.03f) * swayK;
            float tY = GameMath.Clamp(pitchRate * m.SwayPos, -0.03f, 0.03f) * swayK;
            float k = m.SwayStiffness, c = m.SwayDamping;
            float lk = m.LandStiffness, lc = m.LandDamping;
            float rk = m.RecoilStiffness, rc = m.RecoilDamping;

            // ---- landing dip
            bool onGround = ent.OnGround;
            if (onGround && !wasOnGround)
            {
                float impact = GameMath.Clamp(-lastVy / Math.Max(0.05f, m.LandMaxSpeed), 0f, 1f);
                vLand -= m.LandDip * impact * (float)Math.Sqrt(lk) * (1f - 0.6f * adsE);
            }
            wasOnGround = onGround;
            lastVy = (float)ent.Pos.Motion.Y;

            // ---- springs (fixed substeps for stability at low frame rates)
            float left = Math.Min(dt, 0.1f);
            while (left > 1e-6f)
            {
                float h = Math.Min(left, 1f / 120f);
                left -= h;
                Spring(ref swayYaw, ref vSwayYaw, -tYaw, k, c, h);
                Spring(ref swayPitch, ref vSwayPitch, tPitch, k, c, h);
                Spring(ref swayRoll, ref vSwayRoll, -tRoll, k, c, h);
                Spring(ref swayX, ref vSwayX, tX, k, c, h);
                Spring(ref swayY, ref vSwayY, tY, k, c, h);
                Spring(ref land, ref vLand, 0f, lk, lc, h);
                Spring(ref kick, ref vKick, 0f, rk, rc, h);
            }

            // ---- walk bob (figure 8) and breathing
            double mx = ent.Pos.Motion.X, mz = ent.Pos.Motion.Z;
            float hspeed = (float)Math.Sqrt(mx * mx + mz * mz) * 60f;                         // blocks / s
            float wantAmp = onGround ? GameMath.Clamp(hspeed / 4.2f, 0f, 1.6f) : 0f;
            bobAmp = Approach(bobAmp, wantAmp, dt * 5f);
            bobPhase += dt * GameMath.TWOPI * m.BobFreq * GameMath.Clamp(0.55f + 0.45f * hspeed / 4.2f, 0.55f, 1.5f);
            if (bobPhase > 1000f) bobPhase -= 100f * GameMath.TWOPI;
            breathT += dt;

            if (VmDebug.Enabled)
            {
                if (VmDebug.FreezeMotion)
                {
                    swayYaw = swayPitch = swayRoll = swayX = swayY = 0f;
                    vSwayYaw = vSwayPitch = vSwayRoll = vSwayX = vSwayY = 0f;
                    land = vLand = 0f;
                    breathT = 0f;
                }
                if (VmDebug.BobPhase >= 0f) bobPhase = VmDebug.BobPhase;
                if (VmDebug.BobAmp >= 0f) bobAmp = VmDebug.BobAmp;
                if (!float.IsNaN(VmDebug.Kick)) { kick = VmDebug.Kick; vKick = 0f; }
            }
        }

        /// <summary>Builds GunMat / PartMats for this frame. <paramref name="ammo"/> = predicted loaded rounds (slide lock, warhead).</summary>
        public void ComputePose(VmMeshSet set, float adsT, int ammo)
        {
            HasPose = false;
            if (Cfg == null || gun == null || set == null) return;
            VmGunConfig g = gun;
            VmMotion m = Cfg.Motion;
            float adsE = Smooth(adsT), sw = Smooth(sprintW), rs = 1f - Smooth(raise);

            // ---- base pose: hip -> ADS (sight on the view axis, bore parallel) -> sprint, crouch, raise
            float[] hp = g.Hip.Pos, hr = g.Hip.Rot, opos = set.HipOffset?.Pos, orot = set.HipOffset?.Rot;   // v0.600 fix2: + the attachments' hip offset
            float hx = hp[0], hy = hp[1], hz = hp[2], hrx = hr[0], hry = hr[1], hrz = hr[2];
            if (opos != null) { hx += opos[0]; hy += opos[1]; hz += opos[2]; hrx += orot[0]; hry += orot[1]; hrz += orot[2]; }
            float px = Lerp(hx, 0f, adsE), py = Lerp(hy, 0f, adsE), pz = Lerp(hz, g.AdsDist, adsE);
            float rx = Lerp(hrx, 0f, adsE), ry = Lerp(hry, 0f, adsE), rz = Lerp(hrz, 0f, adsE);
            px = Lerp(px, g.Sprint.Pos[0], sw); py = Lerp(py, g.Sprint.Pos[1], sw); pz = Lerp(pz, g.Sprint.Pos[2], sw);
            rx = Lerp(rx, g.Sprint.Rot[0], sw); ry = Lerp(ry, g.Sprint.Rot[1], sw); rz = Lerp(rz, g.Sprint.Rot[2], sw);
            py -= m.CrouchDrop * Smooth(crouchW) * (1f - adsE);
            py -= 0.22f * rs;
            rz -= 35f * rs;

            // ---- gun-local animation offset: shell pose + clip gun track + previous-clip blend + kick
            float ax = 0, ay = 0, az = 0, arx = 0, ary = 0, arz = 0;
            if (g.ShellPose != null && shellW > 0f)
            {
                float s = Smooth(shellW);
                ax += g.ShellPose.Pos[0] * s; ay += g.ShellPose.Pos[1] * s; az += g.ShellPose.Pos[2] * s;
                arx += g.ShellPose.Rot[0] * s; ary += g.ShellPose.Rot[1] * s; arz += g.ShellPose.Rot[2] * s;
            }
            float ct = 0f;
            GunHidden = false;
            if (clip != null)
            {
                ct = GameMath.Clamp((float)((now - clipStart) / clipDur), 0f, 1f);
                clip.Gun.Sample(ct, out curPx, out curPy, out curPz, out curRx, out curRy, out curRz, out bool gunHide);
                GunHidden = gunHide;
                float cd = 1f - g.AdsClipDamp * adsE;   // v051-hands3: the clip's gun track damped at ADS (the cheek stays on the comb)
                ax += curPx * cd; ay += curPy * cd; az += curPz * cd; arx += curRx * cd; ary += curRy * cd; arz += curRz * cd;
            }
            if (blendW > 0f)
            {
                float b = Smooth(blendW);
                b *= 1f - g.AdsClipDamp * adsE;   // v051-hands3
                ax += bPx * b; ay += bPy * b; az += bPz * b; arx += bRx * b; ary += bRy * b; arz += bRz * b;
            }
            float tth = BayonetRules.ThrustCurve((float)((now - thrustStart) / thrustDur));   // v06-bayonet: lunge forward, muzzle dips a little
            if (tth > 0f) { ax += 0.42f * tth; ay -= 0.04f * tth; arz -= 4f * tth; }
            float kk = GameMath.Clamp(kick, -0.5f, 1.6f);
            ax -= g.KickBack * kk * (1f - 0.4f * adsE);
            arz += g.KickPitch * kk * (1f - 0.6f * adsE);
            arx += g.KickRoll * kk * kickRollSign;

            // ---- motion (eye space)
            float bobK = Config.ArsenalClientConfig.Current.ViewModelBob * Lerp(1f, m.BobAds, adsE) * bobAmp *   // client option ViewModelBob (feedback agent)
                        (sprintW > 0.5f ? Lerp(1f, m.BobSprintMult, sw) : 1f);
            float bs = (float)Math.Sin(bobPhase), b2 = (float)Math.Sin(2 * bobPhase);
            float breathK = Lerp(1f, m.BreathAds, adsE) * Config.ArsenalClientConfig.Current.ViewModelSway * steadyK;   // client option (feedback agent); v052-heavy: bipod
            float br = (float)Math.Sin(breathT * GameMath.TWOPI * m.BreathFreq), br2 = (float)Math.Sin(breathT * GameMath.TWOPI * m.BreathFreq + 0.6);
            float mpx = swayX + bs * m.BobX * bobK;
            float mpy = swayY + b2 * m.BobY * 0.5f * bobK - Math.Abs(bs) * m.BobY * 0.5f * bobK + br * m.BreathY * breathK + land;
            float myaw = swayYaw, mpitch = swayPitch + br2 * m.BreathPitch * breathK, mroll = swayRoll + bs * m.BobRoll * bobK;

            // ---- motion transform alone (the arms' shoulders ride on it)
            Mat4f.Identity(MotionMat);
            Mat4f.Translate(MotionMat, MotionMat, mpx, mpy, 0f);
            Mat4f.RotateY(MotionMat, MotionMat, myaw * D2R);
            Mat4f.RotateX(MotionMat, MotionMat, mpitch * D2R);
            Mat4f.RotateZ(MotionMat, MotionMat, mroll * D2R);

            // ---- matrix (see class doc)
            float[] M = GunMat;
            Mat4f.Identity(M);
            Mat4f.Translate(M, M, px + mpx, py + mpy, -(pz));
            Mat4f.RotateY(M, M, myaw * D2R);
            Mat4f.RotateX(M, M, mpitch * D2R);
            Mat4f.RotateZ(M, M, mroll * D2R);
            Mat4f.RotateY(M, M, 90f * D2R);
            Mat4f.RotateY(M, M, ry * D2R);
            Mat4f.RotateZ(M, M, rz * D2R);
            Mat4f.RotateX(M, M, rx * D2R);
            Mat4f.Translate(M, M, ax, ay, az);
            float sc = g.Scale;
            // v06p-pistols: the point the pose places: the sight, or (hipAlign) the hand-normalized hip point blending to the sight with ADS
            HipGripAlign.Blend(g.HipPoint, set.Sight, adsE, out float spx, out float spy, out float spz);
            float pvx = sc * (set.Grip[0] - spx) + g.Pivot[0];
            float pvy = sc * (set.Grip[1] - spy) + g.Pivot[1];
            float pvz = sc * (set.Grip[2] - spz) + g.Pivot[2];
            Mat4f.Translate(M, M, pvx, pvy, pvz);
            Mat4f.RotateY(M, M, ary * D2R);
            Mat4f.RotateZ(M, M, arz * D2R);
            Mat4f.RotateX(M, M, arx * D2R);
            Mat4f.Translate(M, M, -pvx, -pvy, -pvz);
            Mat4f.Scale(M, M, sc, sc, sc);
            Mat4f.Translate(M, M, -spx, -spy, -spz);

            // ---- parts
            int n = Math.Min(MaxParts, set.PartNames.Length);
            PartCount = n;
            if (clip != null && clipTrackSet != set) MapClipTracks(set);
            for (int i = 0; i < n; i++) partDone[i] = false;
            bool pistolLock = g.Category == "pistol" && ammo <= 0 && now - reloadEndedAt > 1.2;
            double blowT = now - blowStart;
            float blow = blowT < 0.025 ? (float)(blowT / 0.025) : blowT < 0.08 ? 1f - (float)((blowT - 0.025) / 0.055) : 0f;
            for (int pass = 0; pass < n; pass++)
            {
                bool all = true;
                for (int i = 0; i < n; i++)
                {
                    if (partDone[i]) continue;
                    int par = set.PartParent[i];
                    if (par >= 0 && par < n && !partDone[par]) { all = false; continue; }
                    float[] baseM = par >= 0 && par < n ? PartMats[par] : M;
                    bool hidden = par >= 0 && par < n && PartHidden[par];
                    float qx = 0, qy = 0, qz = 0, qrx = 0, qry = 0, qrz = 0;
                    string name = set.PartNames[i];
                    VmTrack tr = clip != null && clipTrack[i] >= 0 ? clip.PartTracks[clipTrack[i]] : null;
                    if (tr != null)
                    {
                        tr.Sample(ct, out qx, out qy, out qz, out qrx, out qry, out qrz, out bool h);
                        hidden |= h;
                        if (name == "action" && clip.ActionInSlideTravel) { qx *= g.SlideTravel; qy *= g.SlideTravel; qz *= g.SlideTravel; }
                    }
                    else if (name == "action" && g.Category == "pistol")
                    {
                        qx = -g.SlideTravel * (pistolLock ? 1f : Math.Max(0f, blow));
                    }
                    else if (name == "warhead" && ammo <= 0 && now - reloadEndedAt > 1.5)
                    {
                        hidden = true;
                    }
                    else if (ammo <= 0 && now - reloadEndedAt > 0.5 && (g.EmptyLock.Count > 0 || g.EmptyHide.Length > 0))   // v06g-mech: empty-gun state (Garand op rod back, clip gone)
                    {
                        if (g.EmptyLock.TryGetValue(name, out float[] lk)) { qx = lk[0]; qy = lk[1]; qz = lk[2]; }
                        if (Array.IndexOf(g.EmptyHide, name) >= 0) hidden = true;
                    }
                    if (adsE > 0f && g.AdsParts.Count > 0 && g.AdsParts.TryGetValue(name, out VmAdsPart adp))   // v051-hands3: ADS part offset (stock tilt)
                    {
                        float w = adp.Weight(adsE);
                        qx += adp.Pos[0] * w; qy += adp.Pos[1] * w; qz += adp.Pos[2] * w;
                        qrx += adp.Rot[0] * w; qry += adp.Rot[1] * w; qrz += adp.Rot[2] * w;
                    }
                    PartHidden[i] = hidden || set.PartRefs[i] == null;
                    float[] P = PartMats[i];
                    Mat4f.Translate(P, baseM, qx / 16f, qy / 16f, qz / 16f);
                    if (BipodW > 0f && g.BipodParts.Count > 0 && g.BipodParts.TryGetValue(name, out VmBipodPart bpp))   // v052-heavy: the legs swing down, then splay
                    {
                        float bw = BipodRules.Ease(BipodW);
                        float[] pv = set.PartPivot[i];
                        Mat4f.Translate(P, P, pv[0], pv[1], pv[2]);
                        Mat4f.RotateX(P, P, bpp.Splay * bw * D2R);
                        Mat4f.RotateZ(P, P, bpp.Fold * bw * D2R);
                        Mat4f.Translate(P, P, -pv[0], -pv[1], -pv[2]);
                    }
                    if (qrx != 0f || qry != 0f || qrz != 0f)
                    {
                        float[] pv = set.PartPivot[i];
                        Mat4f.Translate(P, P, pv[0], pv[1], pv[2]);
                        Mat4f.RotateY(P, P, qry * D2R);
                        Mat4f.RotateZ(P, P, qrz * D2R);
                        Mat4f.RotateX(P, P, qrx * D2R);
                        Mat4f.Translate(P, P, -pv[0], -pv[1], -pv[2]);
                    }
                    partDone[i] = true;
                }
                if (all) break;
            }

            // client option ViewModelFov (feedback agent): 0 = viewmodel.json default; otherwise hip FOV, ADS FOV scaled by the same ratio
            float userFov = Config.ArsenalClientConfig.Current.ViewModelFov, fk = userFov > 1f && Cfg.Fov > 1f ? userFov / Cfg.Fov : 1f;
            Fov = Lerp(Cfg.Fov * fk, (float.IsNaN(g.AdsFov) ? Cfg.AdsFov : g.AdsFov) * fk, adsE);   // v051-hands3: per-gun adsFov
            HasPose = true;

            // ---- first-person arms (hands on the anchors / clip hand tracks, IK from the shoulders)
            if (Arms != null)
            {
                var fr = new ArmsSolver.Frame
                {
                    Gun = g, Cfg = Cfg.Arms, Set = set, GunMat = M, MotionMat = MotionMat, PartMats = PartMats, PartCount = n,
                    Clip = clip, ClipT = ct, Sprint = Smooth(sprintVis), Ads = adsE, Dt = lastDt, Foregrip = set.Foregrip, GripGl = set.GripGl,
                    Native = Config.ArsenalClientConfig.Current.NativeArms,   // v060-fix-aim: native-only wrist positions (gripLfg)
                };
                Arms.Solve(ref fr);
            }
        }

        private void MapClipTracks(VmMeshSet set)
        {
            clipTrackSet = set;
            for (int i = 0; i < MaxParts; i++)
            {
                clipTrack[i] = -1;
                if (i >= set.PartNames.Length) continue;
                for (int k = 0; k < clip.PartNames.Length; k++)
                    if (clip.PartNames[k] == set.PartNames[i]) { clipTrack[i] = k; break; }
            }
        }

        /// <summary>
        /// Shape point (shape units) -> [right, up, forward] blocks relative to the eye, in the WORLD-FOV frame: the lateral offsets are
        /// rescaled by tan(worldFov/2)/tan(vmFov/2) so a particle spawned there lands on the drawn pixel (muzzle flash, casings, laser).
        /// </summary>
        public bool EyePoint(float sx, float sy, float sz, float worldFovDeg, out double right, out double up, out double fwd)
        {
            right = up = fwd = 0;
            if (!HasPose) return false;
            vin[0] = sx / 16f; vin[1] = sy / 16f; vin[2] = sz / 16f; vin[3] = 1f;
            Mat4f.MulWithVec4(GunMat, vin, vout);
            double kf = Math.Tan(worldFovDeg * GameMath.DEG2RAD / 2) / Math.Tan(Fov * GameMath.DEG2RAD / 2);
            right = vout[0] * kf;
            up = vout[1] * kf;
            fwd = -vout[2];
            return true;
        }

        // ================================================================== helpers

        private static void Spring(ref float x, ref float v, float target, float k, float c, float h)
        {
            v += (k * (target - x) - c * v) * h;
            x += v * h;
        }

        private static float Approach(float v, float target, float step) => v < target ? Math.Min(target, v + step) : Math.Max(target, v - step);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Smooth(float x) { x = GameMath.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }
    }
}
