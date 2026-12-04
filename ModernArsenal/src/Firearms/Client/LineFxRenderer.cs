using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Draws bullet tracers (a short bright streak travelling from muzzle to impact) and laser-sight beams as world-space lines.
    /// One preallocated dynamic line mesh (EnumDrawMode.Lines, up to <see cref="MaxSeg"/> segments) is refilled and drawn once per
    /// frame with the autocamera shader, the same shader / matrices / 2 px width IRenderAPI.RenderLine uses, but without creating
    /// and deleting a GL mesh per segment per frame. Positions are camera-relative floats. Depth tested, unlit.
    /// Exceptions never escape (client renderers are not guarded by VS): throttled warning, circuit breaker after repeats.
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
        private const int MaxSeg = 256;
        private const string GuardKey = "client.linefx";

        private readonly ICoreClientAPI capi;
        private readonly List<Tracer> tracers = new List<Tracer>();
        private readonly List<(Vec3d a, Vec3d b, int color)> lasers = new List<(Vec3d, Vec3d, int)>();
        private double timeSec;

        private readonly MeshData mesh;
        private MeshRef meshRef;
        private int segs;
        private double camX, camY, camZ;
        private readonly Action frame;

        public double RenderOrder => 0.95;
        public int RenderRange => 999;

        public LineFxRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
            mesh = new MeshData(MaxSeg * 2, MaxSeg * 2, false, false, true, false);
            mesh.SetMode(EnumDrawMode.Lines);
            for (int i = 0; i < MaxSeg * 2; i++)
            {
                mesh.AddVertexSkipTex(0, 0, 0, 0);
                mesh.AddIndex(i);
            }
            frame = Frame;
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

        /// <summary>One segment for this frame only (simulated bullet streaks, re-submitted every frame like the lasers).</summary>
        public void AddSegment(Vec3d from, Vec3d to, int color) => lasers.Add((from, to, color));

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            timeSec += dt;
            if (tracers.Count == 0 && lasers.Count == 0) return;
            SafeRun.Guard(capi.Logger, GuardKey, frame, () => { tracers.Clear(); lasers.Clear(); });
            lasers.Clear();
        }

        private void Frame()
        {
            Vec3d cam = capi.World.Player.Entity.CameraPos;
            camX = cam.X; camY = cam.Y; camZ = cam.Z;
            segs = 0;

            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                Tracer t = tracers[i];
                double head = (timeSec - t.Born) * TracerSpeed;
                double tail = head - StreakLength;
                if (tail >= t.Length) { tracers.RemoveAt(i); continue; }
                head = Math.Min(head, t.Length);
                tail = Math.Max(0, tail);
                if (head <= tail) continue;
                Put(t.Start.X + t.Dir.X * tail, t.Start.Y + t.Dir.Y * tail, t.Start.Z + t.Dir.Z * tail,
                    t.Start.X + t.Dir.X * head, t.Start.Y + t.Dir.Y * head, t.Start.Z + t.Dir.Z * head, t.Color);
            }
            foreach (var (a, b, color) in lasers) Put(a.X, a.Y, a.Z, b.X, b.Y, b.Z, color);
            if (segs == 0) return;

            IRenderAPI r = capi.Render;
            if (meshRef == null) meshRef = r.UploadMesh(mesh);
            mesh.VerticesCount = segs * 2;
            mesh.IndicesCount = segs * 2;
            r.UpdateMesh(meshRef, mesh);

            IShaderProgram prog = r.GetEngineShader(EnumShaderProgram.Autocamera);
            prog.Use();
            bool pushed = false;
            try
            {
                r.LineWidth = 2f;
                r.BindTexture2d(0);
                r.GlPushMatrix();
                pushed = true;
                r.GlLoadMatrix(r.CameraMatrixOrigin);
                prog.UniformMatrix("projectionMatrix", r.CurrentProjectionMatrix);
                prog.UniformMatrix("modelViewMatrix", r.CurrentModelviewMatrix);
                r.RenderMesh(meshRef);
            }
            finally
            {
                if (pushed) r.GlPopMatrix();
                prog.Stop();
                mesh.VerticesCount = MaxSeg * 2;   // keep the full capacity for the next fill
                mesh.IndicesCount = MaxSeg * 2;
            }
        }

        private void Put(double ax, double ay, double az, double bx, double by, double bz, int color)
        {
            if (segs >= MaxSeg) return;
            int v = segs * 2;
            float[] xyz = mesh.xyz;
            xyz[v * 3] = (float)(ax - camX); xyz[v * 3 + 1] = (float)(ay - camY); xyz[v * 3 + 2] = (float)(az - camZ);
            xyz[v * 3 + 3] = (float)(bx - camX); xyz[v * 3 + 4] = (float)(by - camY); xyz[v * 3 + 5] = (float)(bz - camZ);
            byte[] rgba = mesh.Rgba;
            // Same byte layout MeshData.AddVertexSkipTex writes for an int colour.
            for (int k = 0; k < 2; k++)
            {
                int o = (v + k) * 4;
                rgba[o] = (byte)color;
                rgba[o + 1] = (byte)(color >> 8);
                rgba[o + 2] = (byte)(color >> 16);
                rgba[o + 3] = (byte)(color >> 24);
            }
            segs++;
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
            tracers.Clear();
            lasers.Clear();
            meshRef?.Dispose();
            meshRef = null;
        }
    }
}
