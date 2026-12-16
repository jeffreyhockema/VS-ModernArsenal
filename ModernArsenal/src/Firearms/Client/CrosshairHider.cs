using System;
using System.Collections.Generic;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.Client.NoObf;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v0.600 fix pass: hides the vanilla crosshair while a scope overlay is up, so the reticle is the only aim point (it used to sit on
    /// the M40A3 reticle centre and just above the PSO-1 / PGO-7 / ACOG chevron tip). VS has no API for it: the crosshair is drawn by
    /// the engine's <c>SystemRenderAim</c> (Ortho stage, order 1.02, after the overlay at 0.9) from two private texture ids. While hidden
    /// both ids point at a fully transparent 1x1 texture; the saved ids are written back when the overlay goes away (unscope, weapon
    /// switch, death, menus: they all bring <see cref="OverlayRenderer.ScopeAlpha"/> to 0), on teardown and on dispose. An id the engine
    /// reloaded meanwhile (texture reload) is never overwritten with a stale one. If the engine class or its fields are not found the
    /// hider switches itself off with one log line and the crosshair simply stays (the pre-0.600 behaviour). Never throws.
    /// </summary>
    public sealed class CrosshairHider : IDisposable
    {
        private readonly ICoreClientAPI capi;
        private object aimSystem;
        private FieldInfo[] fields;
        private int[] saved;
        private LoadedTexture blank;
        private bool looked, unavailable, hidden;

        public CrosshairHider(ICoreClientAPI capi) { this.capi = capi; }

        /// <summary>Call every frame (before the engine draws the crosshair): true hides it, false restores it.</summary>
        public void Set(bool hide)
        {
            if (unavailable || (!hide && !hidden)) return;
            try
            {
                if (!Ensure()) return;
                int b = blank.TextureId;
                if (hide)
                {
                    for (int i = 0; i < fields.Length; i++)
                    {
                        int cur = (int)fields[i].GetValue(aimSystem);
                        if (cur == b) continue;
                        saved[i] = cur;   // first hide, or the engine reloaded its texture while we were hidden
                        fields[i].SetValue(aimSystem, b);
                    }
                    hidden = true;
                }
                else
                {
                    for (int i = 0; i < fields.Length; i++)
                        if ((int)fields[i].GetValue(aimSystem) == b) fields[i].SetValue(aimSystem, saved[i]);
                    hidden = false;
                }
            }
            catch (Exception e)
            {
                Disable("failed: " + e.Message);
            }
        }

        private bool Ensure()
        {
            if (looked) return fields != null && blank != null && blank.TextureId != 0;
            looked = true;
            if (capi.World is not ClientMain game || game.clientSystems == null) { Disable("engine client not found"); return false; }
            foreach (ClientSystem s in game.clientSystems)
                if (s is SystemRenderAim) { aimSystem = s; break; }
            if (aimSystem == null) { Disable("crosshair renderer not found"); return false; }
            var found = new List<FieldInfo>();
            foreach (FieldInfo f in aimSystem.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                if (f.FieldType == typeof(int) && f.Name.IndexOf("TextureId", StringComparison.OrdinalIgnoreCase) >= 0) found.Add(f);
            if (found.Count == 0) { Disable("crosshair texture fields not found"); return false; }
            fields = found.ToArray();
            saved = new int[fields.Length];
            blank = new LoadedTexture(capi, 0, 1, 1);
            capi.Render.LoadOrUpdateTextureFromRgba(new[] { 0 }, false, 0, ref blank);
            if (blank.TextureId == 0) { Disable("blank texture failed"); return false; }
            return true;
        }

        private void Disable(string why)
        {
            if (unavailable) return;
            unavailable = true;
            // best effort: never leave the crosshair on the blank texture
            try
            {
                if (hidden && fields != null && blank != null)
                    for (int i = 0; i < fields.Length; i++)
                        if ((int)fields[i].GetValue(aimSystem) == blank.TextureId) fields[i].SetValue(aimSystem, saved[i]);
            }
            catch (Exception) { }
            hidden = false;
            capi.Logger.Notification("[ModernArsenal] Crosshair hiding under scope overlays unavailable ({0}); the crosshair stays visible.", why);
        }

        public void Dispose()
        {
            Set(false);
            blank?.Dispose();
            blank = null;
        }
    }
}
