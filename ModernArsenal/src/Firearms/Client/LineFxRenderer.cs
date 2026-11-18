using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Draws bullet tracers (a short bright streak travelling from muzzle to impact) and laser-sight beams as world-space lines.
    /// Uses IRenderAPI.RenderLine (uploads a 2-vertex line strip per call with the autocamera shader, depth tested; fine for the
    /// handful of lines per frame we draw). Lines are 2 px wide and unlit, which reads well as tracers.
    /// </summary>
    public class LineFxRenderer : IRenderer
    {
        private class Tracer
        {
            public Vec3d Start, Dir;
            public double Length;
            public double Born;
            public int Color;
        }

        public const double TracerSpeed = 450;   // blocks per second
        public const double StreakLength = 3.5;  // blocks
        private const int MaxTracers = 96;

        private readonly ICoreClientAPI capi;
        private readonly List<Tracer> tracers = new List<Tracer>();
        private readonly List<(Vec3d a, Vec3d b, int color)> lasers = new List<(Vec3d, Vec3d, int)>();
        private double timeSec;

        public double RenderOrder => 0.95;
        public int RenderRange => 999;

        public LineFxRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "modernarsenal-linefx");
        }

        public void AddTracer(Vec3d from, Vec3d to, int color)
        {
            double len = from.DistanceTo(to);
            if (len < 0.5) return;
            if (tracers.Count >= MaxTracers) tracers.RemoveAt(0);
            tracers.Add(new Tracer
            {
                Start = from.Clone(),
                Dir = new Vec3d((to.X - from.X) / len, (to.Y - from.Y) / len, (to.Z - from.Z) / len),
                Length = len,
                Born = timeSec,
                Color = color,
            });
        }

        /// <summary>Laser beams are re-submitted every frame by the controller; cleared after drawing.</summary>
        public void AddLaser(Vec3d from, Vec3d to, int color) => lasers.Add((from, to, color));

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            timeSec += dt;
            if (tracers.Count == 0 && lasers.Count == 0) return;

            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                Tracer t = tracers[i];
                double head = (timeSec - t.Born) * TracerSpeed;
                double tail = head - StreakLength;
                if (tail >= t.Length) { tracers.RemoveAt(i); continue; }
                head = Math.Min(head, t.Length);
                tail = Math.Max(0, tail);
                if (head <= tail) continue;
                DrawSegment(t.Start, t.Dir, tail, head, t.Color);
            }

            foreach (var (a, b, color) in lasers)
            {
                var origin = new BlockPos((int)Math.Floor(a.X), (int)Math.Floor(a.Y), (int)Math.Floor(a.Z));
                capi.Render.RenderLine(origin,
                    (float)(a.X - origin.X), (float)(a.Y - origin.Y), (float)(a.Z - origin.Z),
                    (float)(b.X - origin.X), (float)(b.Y - origin.Y), (float)(b.Z - origin.Z), color);
            }
            lasers.Clear();
        }

        private void DrawSegment(Vec3d start, Vec3d dir, double from, double to, int color)
        {
            double ax = start.X + dir.X * from, ay = start.Y + dir.Y * from, az = start.Z + dir.Z * from;
            double bx = start.X + dir.X * to, by = start.Y + dir.Y * to, bz = start.Z + dir.Z * to;
            var origin = new BlockPos((int)Math.Floor(ax), (int)Math.Floor(ay), (int)Math.Floor(az));
            capi.Render.RenderLine(origin,
                (float)(ax - origin.X), (float)(ay - origin.Y), (float)(az - origin.Z),
                (float)(bx - origin.X), (float)(by - origin.Y), (float)(bz - origin.Z), color);
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
            tracers.Clear();
            lasers.Clear();
        }
    }
}
