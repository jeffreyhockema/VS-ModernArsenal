using System;
using System.Collections.Generic;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// CLIENT overlay for target dummies: rising, fading damage numbers (headshots red with a tag) and a stats line above each
    /// dummy (last hit, total of the last 5 s, DPS). Fed by <see cref="DummyHitPacket"/>.
    ///
    /// No per-frame allocations: floaters live in a fixed pool, number textures are cached by text (a hit only allocates when it
    /// shows a new number), world-to-screen projection uses preallocated matrices, and the stats texture is regenerated at most
    /// every 100 ms and only when its text changed.
    /// </summary>
    public sealed class DummyOverlayRenderer : IRenderer
    {
        private const int PoolSize = 48;
        private const int RingSize = 64;
        private const long FloaterLifeMs = 1100;
        private const long WindowMs = 5000;
        private const long StatsVisibleMs = 8000;
        private const int MaxTextures = 160;

        private sealed class Floater
        {
            public bool Active;
            public double X, Y, Z;
            public long StartMs;
            public LoadedTexture Tex;
        }

        private sealed class Stats
        {
            public readonly float[] Dmg = new float[RingSize];
            public readonly long[] Ms = new long[RingSize];
            public int Next;
            public int Count;
            public float Last;
            public bool LastHead;
            public long LastHitMs;
            public LoadedTexture Tex;
            public string Text;
            public long TextMs;
        }

        private readonly ICoreClientAPI capi;
        private readonly Floater[] pool = new Floater[PoolSize];
        private readonly Dictionary<long, Stats> stats = new Dictionary<long, Stats>();
        private readonly Dictionary<string, LoadedTexture> numberTextures = new Dictionary<string, LoadedTexture>();
        private readonly List<long> staleScratch = new List<long>();
        private readonly double[] viewProj = new double[16];
        private readonly Vec4f tint = new Vec4f(1, 1, 1, 1);
        private readonly Random rand = new Random();
        private readonly CairoFont bodyFont;
        private readonly CairoFont headFont;
        private readonly CairoFont statsFont;
        private long lastSweepMs;

        public double RenderOrder => 0.9;
        public int RenderRange => 99;

        public DummyOverlayRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
            for (int i = 0; i < PoolSize; i++) pool[i] = new Floater();
            double[] black = { 0, 0, 0, 1 };
            bodyFont = new CairoFont(22, GuiStyle.StandardFontName, new double[] { 1, 1, 1, 1 }).WithStroke(black, 2.5).WithWeight(FontWeight.Bold);
            headFont = new CairoFont(27, GuiStyle.StandardFontName, new double[] { 1, 0.22, 0.18, 1 }).WithStroke(black, 3).WithWeight(FontWeight.Bold);
            statsFont = new CairoFont(16, GuiStyle.StandardFontName, new double[] { 1, 0.93, 0.7, 1 }).WithStroke(black, 2);
        }

        // ---------------------------------------------------------------- input (client main thread)

        public void OnHit(DummyHitPacket p)
        {
            Entity e = capi.World.GetEntityById(p.EntityId);
            if (e == null) return;
            long now = capi.World.ElapsedMilliseconds;

            // floating number
            Floater f = null;
            for (int i = 0; i < PoolSize; i++)
            {
                if (!pool[i].Active) { f = pool[i]; break; }
            }
            if (f == null) f = OldestFloater();
            f.Active = true;
            f.StartMs = now;
            f.X = e.Pos.X + (rand.NextDouble() - 0.5) * 0.5;
            f.Y = e.Pos.InternalY + Math.Max(0.2, p.HitY) + 0.15;
            f.Z = e.Pos.Z + (rand.NextDouble() - 0.5) * 0.5;
            f.Tex = NumberTexture(p.Damage, p.Headshot);

            // stats ring
            if (!stats.TryGetValue(p.EntityId, out Stats s))
            {
                s = new Stats();
                stats[p.EntityId] = s;
            }
            s.Dmg[s.Next] = p.Damage;
            s.Ms[s.Next] = now;
            s.Next = (s.Next + 1) % RingSize;
            if (s.Count < RingSize) s.Count++;
            s.Last = p.Damage;
            s.LastHead = p.Headshot;
            s.LastHitMs = now;
            s.TextMs = 0; // refresh the line at the next frame
        }

        private Floater OldestFloater()
        {
            Floater best = pool[0];
            for (int i = 1; i < PoolSize; i++)
            {
                if (pool[i].StartMs < best.StartMs) best = pool[i];
            }
            return best;
        }

        private LoadedTexture NumberTexture(float damage, bool head)
        {
            string text = damage >= 10f ? ((int)Math.Round(damage)).ToString() : damage.ToString("0.0");
            if (head) text += " " + Lang.Get(ArsenalTextKeys.Headshot);
            string key = head ? "h" + text : text;
            if (numberTextures.TryGetValue(key, out LoadedTexture tex)) return tex;

            if (numberTextures.Count >= MaxTextures)
            {
                // The cache is full: drop everything (floaters hold references, so clear them first).
                for (int i = 0; i < PoolSize; i++) { pool[i].Active = false; pool[i].Tex = null; }
                foreach (LoadedTexture t in numberTextures.Values) t.Dispose();
                numberTextures.Clear();
            }
            tex = capi.Gui.TextTexture.GenTextTexture(text, head ? headFont : bodyFont);
            numberTextures[key] = tex;
            return tex;
        }

        // ---------------------------------------------------------------- rendering

        public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
        {
            if (stage != EnumRenderStage.Ortho) return;
            bool anyFloater = false;
            for (int i = 0; i < PoolSize; i++)
            {
                if (pool[i].Active) { anyFloater = true; break; }
            }
            if (!anyFloater && stats.Count == 0) return;

            IRenderAPI render = capi.Render;
            Mat4d.Mul(viewProj, render.PerspectiveProjectionMat, render.PerspectiveViewMat);
            long now = capi.World.ElapsedMilliseconds;

            for (int i = 0; i < PoolSize; i++)
            {
                Floater f = pool[i];
                if (!f.Active) continue;
                long age = now - f.StartMs;
                if (age >= FloaterLifeMs || f.Tex == null || f.Tex.TextureId == 0) { f.Active = false; continue; }

                float t = age / (float)FloaterLifeMs;
                float rise = 1.3f * (1f - (1f - t) * (1f - t)); // ease-out
                float alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                if (!Project(f.X, f.Y + rise, f.Z, out float sx, out float sy, out double depth)) continue;

                float scale = Scale(depth);
                float w = f.Tex.Width * scale, h = f.Tex.Height * scale;
                tint.A = alpha;
                render.Render2DTexture(f.Tex.TextureId, sx - w / 2f, render.FrameHeight - sy - h / 2f, w, h, 30f, tint);
            }

            if (stats.Count == 0) return;
            bool sweep = now - lastSweepMs > 1000;
            if (sweep) { lastSweepMs = now; staleScratch.Clear(); }
            foreach (KeyValuePair<long, Stats> kv in stats)
            {
                Stats s = kv.Value;
                Entity e = capi.World.GetEntityById(kv.Key);
                if (e == null || now - s.LastHitMs > StatsVisibleMs)
                {
                    if (sweep) staleScratch.Add(kv.Key);
                    continue;
                }
                RenderStats(render, e, s, now);
            }
            if (sweep)
            {
                foreach (long id in staleScratch)
                {
                    if (stats.TryGetValue(id, out Stats dead)) { dead.Tex?.Dispose(); stats.Remove(id); }
                }
            }
        }

        private void RenderStats(IRenderAPI render, Entity e, Stats s, long now)
        {
            if (now - s.TextMs >= 100)
            {
                s.TextMs = now;
                float total = 0f;
                long oldest = now;
                for (int i = 0; i < s.Count; i++)
                {
                    if (now - s.Ms[i] <= WindowMs) { total += s.Dmg[i]; if (s.Ms[i] < oldest) oldest = s.Ms[i]; }
                }
                // DPS over the time actually covered by the window (at least 1 s, at most 5 s)
                float span = Math.Clamp((now - oldest) / 1000f, 1f, WindowMs / 1000f);
                string text = Lang.Get(ArsenalTextKeys.DummyStats, s.Last.ToString("0.#"), total.ToString("0.#"), (total / span).ToString("0.#"));
                if (text != s.Text)
                {
                    s.Text = text;
                    s.Tex ??= new LoadedTexture(capi);   // GenOrUpdateTextTexture does not create it (NullReferenceException in LoadOrUpdateCairoTexture on the first dummy hit, found by the gore W1 in-game run)
                    capi.Gui.TextTexture.GenOrUpdateTextTexture(text, statsFont, ref s.Tex);
                }
            }
            if (s.Tex == null || s.Tex.TextureId == 0) return;

            double top = e.Pos.InternalY + (e.SelectionBox != null ? e.SelectionBox.Y2 : 1.9) + 0.45;
            if (!Project(e.Pos.X, top, e.Pos.Z, out float sx, out float sy, out double depth)) return;
            float scale = Scale(depth);
            float w = s.Tex.Width * scale, h = s.Tex.Height * scale;
            long since = now - s.LastHitMs;
            tint.A = since < StatsVisibleMs - 1500 ? 1f : Math.Max(0f, (StatsVisibleMs - since) / 1500f);
            render.Render2DTexture(s.Tex.TextureId, sx - w / 2f, render.FrameHeight - sy - h, w, h, 29f, tint);
        }

        private static float Scale(double depth) => Math.Clamp(5f / Math.Max(1f, (float)depth), 0.45f, 1.1f);

        /// <summary>World to screen (pixels, y up) with the camera-relative matrices; false when the point is behind the camera.</summary>
        private bool Project(double x, double y, double z, out float sx, out float sy, out double depth)
        {
            double[] m = viewProj;
            double cx = m[0] * x + m[4] * y + m[8] * z + m[12];
            double cy = m[1] * x + m[5] * y + m[9] * z + m[13];
            double cw = m[3] * x + m[7] * y + m[11] * z + m[15];
            sx = sy = 0;
            depth = cw;
            if (cw <= 0.05) return false;
            sx = (float)((cx / cw + 1.0) * (capi.Render.FrameWidth / 2));
            sy = (float)((cy / cw + 1.0) * (capi.Render.FrameHeight / 2));
            return true;
        }

        // ---------------------------------------------------------------- lifetime

        public void Clear()
        {
            for (int i = 0; i < PoolSize; i++) { pool[i].Active = false; pool[i].Tex = null; }
            foreach (Stats s in stats.Values) s.Tex?.Dispose();
            stats.Clear();
        }

        public void Dispose()
        {
            Clear();
            foreach (LoadedTexture t in numberTextures.Values) t.Dispose();
            numberTextures.Clear();
        }
    }

    internal static class ArsenalTextKeys
    {
        public const string Headshot = "modernarsenal:testmenu-headshot";
        public const string DummyStats = "modernarsenal:testmenu-dummy-stats";
    }
}
