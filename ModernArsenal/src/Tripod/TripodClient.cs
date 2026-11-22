using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// CLIENT side of manning a tripod: keeps the local gunner's camera inside the M192's traverse / elevation arc (vanilla
    /// <c>EntityPlayer.HeadYawLimits</c> clamps the mouse yaw, the pitch is clamped here every frame, before the gun controller
    /// runs), turns the body with the gun, and does the same body turn for gunners other players see. Runs in the Before stage
    /// ahead of FirearmClient (RenderOrder 0.02 &lt; 0.05). Allocation-free per frame.
    /// </summary>
    public sealed class TripodClient : IRenderer, IDisposable
    {
        public static TripodClient Instance { get; private set; }

        private readonly ICoreClientAPI capi;
        private AngleConstraint headLimits, bodyLimits;
        private double limitsCentre = double.NaN, limitsRange;
        private readonly Action inner;
        private bool hinted;

        public double RenderOrder => 0.02;
        public int RenderRange => 0;

        public TripodClient(ICoreClientAPI capi)
        {
            this.capi = capi;
            Instance = this;
            inner = Frame;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "matripod-camera");
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage) => SafeRun.Guard(capi.Logger, "client.tripod.camera", inner, ClearLimits);

        private void Frame()
        {
            EntityPlayer self = capi.World?.Player?.Entity;
            if (self == null) return;
            MABETripod be = TripodHooks.MannedTripod(self);
            if (be != null)
            {
                TripodArc arc = be.Arc;
                if (headLimits == null || limitsCentre != arc.CentreYaw || limitsRange != arc.HalfTraverse || self.HeadYawLimits != headLimits)
                {
                    limitsCentre = arc.CentreYaw;
                    limitsRange = arc.HalfTraverse;
                    headLimits = new AngleConstraint((float)arc.CentreYaw, (float)arc.HalfTraverse);
                    bodyLimits = new AngleConstraint((float)arc.CentreYaw, (float)arc.HalfTraverse);
                    self.HeadYawLimits = headLimits;
                    self.BodyYawLimits = bodyLimits;
                }
                float yaw = (float)arc.ClampYaw(self.Pos.Yaw);
                if (Math.Abs(TripodArc.AngleDiff(yaw, self.Pos.Yaw)) > 1e-5) { self.Pos.Yaw = yaw; capi.Input.MouseYaw = yaw; }
                float pitch = (float)arc.ClampPitch(self.Pos.Pitch);
                if (Math.Abs(pitch - self.Pos.Pitch) > 1e-5) { self.Pos.Pitch = pitch; capi.Input.MousePitch = pitch; }
                self.BodyYaw = yaw;
                self.Pos.HeadYaw = 0f;
            }
            else if (headLimits != null) ClearLimits();

            // other gunners: body follows their (clamped) gun yaw
            foreach (MABETripod t in MABETripod.ClientLive)
            {
                EntityAgent op = t.MountedBy;
                if (op == null || op == self) continue;
                op.BodyYaw = (float)t.Arc.ClampYaw(op.Pos.Yaw);
            }
        }

        private void ClearLimits()
        {
            EntityPlayer self = capi.World?.Player?.Entity;
            if (self != null)
            {
                if (self.HeadYawLimits == headLimits) self.HeadYawLimits = null;
                if (self.BodyYawLimits == bodyLimits) self.BodyYawLimits = null;
            }
            headLimits = bodyLimits = null;
            limitsCentre = double.NaN;
        }

        /// <summary>Called from MABETripod.DidMount on this client's own entity.</summary>
        internal void OnLocalMounted(MABETripod be)
        {
            if (hinted) return;
            hinted = true;
            try { capi.TriggerIngameDiscovery(this, "matripod-manned", Lang.Get("modernarsenal:tripod-manned-hint")); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.tripod.hint", "Tripod hint failed", e); }
        }

        /// <summary>Called from MABETripod.DidUnmount on this client's own entity.</summary>
        internal void OnLocalUnmounted() => SafeRun.Guard(capi.Logger, "client.tripod.unmount", ClearLimits);

        public void Dispose()
        {
            ClearLimits();
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
            if (Instance == this) Instance = null;
        }
    }
}
