using System;
using System.IO;
using Newtonsoft.Json;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Aim-down-sights: progress lerp, FOV zoom, mouse sensitivity, walk speed.
    /// VS has no camera-FOV API: the only lever is the PERSISTED client setting "fieldOfView" (int degrees; a settings watcher
    /// updates the projection immediately). Likewise "mouseSensivity" (sic). Both are written to clientsettings.json, so the
    /// originals are captured once per ADS, restored on every exit path, and also written to a small crash-recovery file that is
    /// applied on the next start if the game died mid-ADS.
    /// </summary>
    public class AdsController
    {
        private const string FovKey = "fieldOfView";
        private const string SensKey = "mouseSensivity";

        private class RestoreFile { public int Fov; public int Sens; }

        private readonly ICoreClientAPI capi;
        private readonly string restorePath;

        private bool captured;
        private int baseFov, baseSens;
        private int lastFov = -1, lastSens = -1;
        private bool walkApplied;
        private float walkMult = 1f;

        /// <summary>0 = hip, 1 = fully aimed.</summary>
        public float T { get; private set; }
        /// <summary>The player wants to aim (RMB held and allowed). Drives walk speed and the server's ADS state.</summary>
        public bool Target { get; private set; }
        public float CurrentZoom { get; private set; } = 1f;

        public AdsController(ICoreClientAPI capi)
        {
            this.capi = capi;
            try { restorePath = Path.Combine(capi.GetOrCreateDataPath(Path.Combine("ModData", ArsenalIds.ModId)), "ads-restore.json"); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] No data path for ADS crash recovery: {0}", e.Message); }
            RecoverFromCrash();
        }

        /// <param name="target">aim wanted this frame</param>
        /// <param name="zoom">effective zoom of the held gun (sniper integral scope / optic / gun)</param>
        /// <param name="adsTime">seconds from hip to full ADS</param>
        /// <param name="adsMoveMult">walk speed multiplier while aiming</param>
        /// <param name="cap">highest blend allowed this frame (1 = no limit)</param>
        /// <returns>true when <see cref="Target"/> changed (caller tells the server)</returns>
        public bool Update(float dt, bool target, float zoom, float adsTime, float adsMoveMult, float cap = 1f)
        {
            // Something else (a zoom-key mod, the settings dialog) wrote FOV / sensitivity while we were aiming: it owns them now.
            // Give up ownership instead of fighting it (and never overwrite its value on exit).
            if (captured && lastFov > 0 && (capi.Settings.Int[FovKey] != lastFov || capi.Settings.Int[SensKey] != lastSens))
            {
                capi.Logger.Notification("[ModernArsenal] FOV/sensitivity changed by something else while aiming; giving up the changed value, restoring the other.");
                bool wasAiming = Target;
                // v06r-client CLI-2: give up only the value that changed, restore the one that still holds our value.
                if (ShouldRestore(capi.Settings.Int[FovKey], lastFov, baseFov)) capi.Settings.Int[FovKey] = baseFov;
                if (ShouldRestore(capi.Settings.Int[SensKey], lastSens, baseSens)) capi.Settings.Int[SensKey] = baseSens;
                captured = false;
                lastFov = lastSens = -1;
                QueueFile(null);
                T = 0f;
                Target = false;
                CurrentZoom = 1f;
                SetWalk(false, 1f);
                return wasAiming;
            }

            bool changed = target != Target;
            Target = target;

            float rate = dt / Math.Max(0.01f, adsTime);
            // v052-gapfix: cap < 1 holds the blend part way (off the scope while the bolt is worked); the default 1 is the old behaviour
            float goal = target ? Math.Min(1f, cap) : 0f;
            if (T < goal) T = Math.Min(goal, T + rate);
            else if (T > goal) T = Math.Max(goal, T - rate * 1.4f);

            if (T > 0f)
            {
                Capture();
                // Smoothstep so the zoom eases in and out.
                float e = T * T * (3f - 2f * T);
                CurrentZoom = 1f + (Math.Max(1f, zoom) - 1f) * e;
                // Real magnification: fov' = 2 atan(tan(fov/2) / zoom)
                double half = baseFov * 0.5 * GameMath.DEG2RAD;
                int fov = (int)Math.Round(2 * Math.Atan(Math.Tan(half) / CurrentZoom) * GameMath.RAD2DEG);
                fov = GameMath.Clamp(fov, 1, baseFov);
                if (fov != lastFov) { capi.Settings.Int[FovKey] = fov; lastFov = fov; }

                var cc = Config.ArsenalClientConfig.Current;   // client option: multiplier and how strongly the zoom lowers the sensitivity
                int sens = Math.Max(1, (int)Math.Round(baseSens * cc.AdsSensitivityMult / Math.Pow(CurrentZoom, cc.AdsSensitivityExponent)));
                if (sens != lastSens) { capi.Settings.Int[SensKey] = sens; lastSens = sens; }
            }
            else
            {
                CurrentZoom = 1f;
                Restore();
            }

            SetWalk(target, adsMoveMult);
            return changed;
        }

        /// <summary>True when the setting still holds the value we wrote (and differs from the player's base), so it is ours to undo.</summary>
        internal static bool ShouldRestore(int current, int lastWritten, int baseValue) => current == lastWritten && lastWritten != baseValue;

        /// <summary>Immediately drops ADS and restores everything (slot change, death, leave world, dispose).</summary>
        public void Reset()
        {
            T = 0f;
            Target = false;
            CurrentZoom = 1f;
            Restore();
            SetWalk(false, 1f);
        }

        private void SetWalk(bool on, float mult)
        {
            var ent = capi.World?.Player?.Entity;
            if (ent == null) return;
            if (on && Math.Abs(mult - 1f) > 1e-4f)
            {
                if (walkApplied && Math.Abs(walkMult - mult) < 1e-4f) return;
                ent.Stats.Set("walkspeed", FirearmServer.StatAds, mult - 1f, false);
                walkApplied = true;
                walkMult = mult;
            }
            else if (walkApplied)
            {
                ent.Stats.Remove("walkspeed", FirearmServer.StatAds);
                walkApplied = false;
            }
        }

        private void Capture()
        {
            if (captured) return;
            baseFov = capi.Settings.Int[FovKey];
            baseSens = capi.Settings.Int[SensKey];
            if (baseFov <= 0) baseFov = 70;
            if (baseSens <= 0) baseSens = 50;
            captured = true;
            lastFov = baseFov;
            lastSens = baseSens;
            WriteRestoreFile();
        }

        private void Restore()
        {
            if (!captured) return;
            captured = false;
            // Only undo what we wrote: a value someone else set in the meantime stays.
            if (capi.Settings.Int[FovKey] == lastFov && lastFov != baseFov) capi.Settings.Int[FovKey] = baseFov;
            if (capi.Settings.Int[SensKey] == lastSens && lastSens != baseSens) capi.Settings.Int[SensKey] = baseSens;
            lastFov = lastSens = -1;
            QueueFile(null);
        }

        // ---- crash-recovery file: written / deleted off the render thread (an HDD or a virus scanner stalls the frame on every
        // aim otherwise). Only the LATEST wanted state is applied, so the order of the background tasks does not matter.
        private readonly object fileLock = new object();
        private RestoreFile wanted;

        private void WriteRestoreFile() => QueueFile(new RestoreFile { Fov = baseFov, Sens = baseSens });

        private void DeleteRestoreFile() => QueueFile(null);

        private void QueueFile(RestoreFile f)
        {
            if (restorePath == null) return;
            lock (fileLock) wanted = f;
            System.Threading.Tasks.Task.Run(FlushFile);
        }

        /// <summary>Applies the latest wanted file state synchronously (shutdown).</summary>
        public void FlushFile()
        {
            if (restorePath == null) return;
            lock (fileLock)
            {
                try
                {
                    if (wanted != null) File.WriteAllText(restorePath, JsonConvert.SerializeObject(wanted));
                    else if (File.Exists(restorePath)) File.Delete(restorePath);
                }
                catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Could not update {0}: {1}", restorePath, e.Message); }
            }
        }

        /// <summary>The previous session ended while zoomed: put the user's real FOV / sensitivity back.</summary>
        private void RecoverFromCrash()
        {
            if (restorePath == null || !File.Exists(restorePath)) return;
            try
            {
                RestoreFile f = JsonConvert.DeserializeObject<RestoreFile>(File.ReadAllText(restorePath));
                if (f != null && f.Fov > 0) capi.Settings.Int[FovKey] = f.Fov;
                if (f != null && f.Sens > 0) capi.Settings.Int[SensKey] = f.Sens;
                capi.Logger.Notification("[ModernArsenal] Restored field of view / mouse sensitivity left over from an interrupted aim.");
            }
            catch (Exception e)
            {
                capi.Logger.Warning("[ModernArsenal] Bad ADS restore file, ignoring: {0}", e.Message);
            }
            DeleteRestoreFile();
        }
    }
}
