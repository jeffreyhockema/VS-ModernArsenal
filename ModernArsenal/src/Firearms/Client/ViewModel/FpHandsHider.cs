using System;
using System.IO;
using Vintagestory.API.Client;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// Hides the vanilla first-person hands while the custom gun view model is drawn. VS has no per-frame API for this: the only
    /// switch is the PERSISTED client setting "hideFpHands" (EntityPlayerShapeRenderer skips the FP hand mesh and the FP held
    /// items when it is set). Same safety rules as the ADS FOV: only changed when it was off, restored on every exit path
    /// (gun put away, third person, immersive mode, death, leave world, dispose), and a crash-recovery file restores it at the
    /// next start if the game died while a gun was held. If the player already had "hide FP hands" on, it is never touched.
    /// Why hide them: the vanilla hand is posed by the lantern hold animation and would float next to the gun once the gun moves
    /// (CoD placement, sway, bob, reload tilts); the user chose no custom arms, so the gun is drawn without hands.
    /// </summary>
    public class FpHandsHider
    {
        private const string Key = "hideFpHands";
        private readonly ICoreClientAPI capi;
        private readonly string restorePath;
        private bool weSet;

        public FpHandsHider(ICoreClientAPI capi)
        {
            this.capi = capi;
            try { restorePath = Path.Combine(capi.GetOrCreateDataPath(Path.Combine("ModData", ArsenalIds.ModId)), "fphands-restore.json"); }
            catch (Exception) { restorePath = null; }
            if (restorePath != null && File.Exists(restorePath))
            {
                try { capi.Settings.Bool[Key] = false; capi.Logger.Notification("[ModernArsenal] Restored 'hide first-person hands' left over from an interrupted session."); }
                catch (Exception) { }
                TryDelete();
            }
        }

        /// <summary>Call every frame: want = the custom view model is drawn and should be shown without the vanilla hands.</summary>
        public void Update(bool want)
        {
            if (want)
            {
                if (weSet || capi.Settings.Bool[Key]) return;
                capi.Settings.Bool[Key] = true;
                weSet = true;
                try { if (restorePath != null) File.WriteAllText(restorePath, "{\"hideFpHands\": false}"); } catch (Exception) { }
            }
            else Restore();
        }

        public void Restore()
        {
            if (!weSet) return;
            weSet = false;
            // Only undo our own write: if the player switched the setting off themselves while holding the gun, leave it alone.
            bool saved = false;
            try
            {
                if (capi.Settings.Bool[Key]) capi.Settings.Bool[Key] = false;
                // Found with the in-game harness: on quit, the client saves its settings BEFORE mods are disposed, so a restore at
                // that point never reached clientsettings.json (hands stayed hidden forever). Save right away; if that fails, keep
                // the crash-recovery file so the next start restores the setting.
                saved = Vintagestory.Client.NoObf.ClientSettings.Inst?.Save(true) ?? false;
            }
            catch (Exception) { }
            if (saved) TryDelete();
        }

        private void TryDelete()
        {
            try { if (restorePath != null && File.Exists(restorePath)) File.Delete(restorePath); } catch (Exception) { }
        }
    }
}
