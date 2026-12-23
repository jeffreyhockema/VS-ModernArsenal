using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>A lead mark stuck on the plate: follows the swing (W2 attached decal).</summary>
    public sealed class PlateAnchor : IDecalAnchor
    {
        private readonly MABESteelTarget be;
        private readonly ICoreClientAPI capi;
        private readonly float px, py, pz, rotZ, size;
        private readonly bool backFace;
        private readonly Matrixf m = new Matrixf();
        private readonly Vec3d position;

        /// <param name="px">hit point on the plate in shape space, 1/16 block (z already offset off the plate face).</param>
        /// <param name="backFace">true: the mark sits on the +Z face (facing +Z), false: on the -Z face.</param>
        public PlateAnchor(ICoreClientAPI capi, MABESteelTarget be, float px, float py, float pz, bool backFace, float rotZRad, float size)
        {
            this.capi = capi; this.be = be; this.px = px; this.py = py; this.pz = pz; this.backFace = backFace; rotZ = rotZRad; this.size = size;
            position = new Vec3d(be.Pos.X + 0.5, be.Pos.InternalY + 0.5, be.Pos.Z + 0.5);   // review-2026-12: world position = InternalY
        }

        public Vec3d Position => position;
        public bool Dead => be.Gone;

        public bool TryGetMatrix(float[] o)
        {
            SteelPlateRenderer r = be.Renderer;
            if (r == null || be.Gone) return false;
            Vec3d camPos = capi.World.Player?.Entity?.CameraPos; if (camPos == null) return false;   // v06r-gorebal GORE-7
            r.FillPlateMatrix(m, camPos);
            m.Translate(px / 16f, py / 16f, pz / 16f);
            if (!backFace) m.RotateY((float)Math.PI);   // the quad faces +Z; the -Z face needs it turned around
            m.RotateZ(rotZ);
            m.Scale(size, size, 1f);
            Array.Copy(m.Values, o, 16);
            return true;
        }
    }
}
