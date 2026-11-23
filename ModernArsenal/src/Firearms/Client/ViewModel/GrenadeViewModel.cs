using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// First-person view model for hand grenades, with the gloved arms: the grenade sits in the right hand, the left hand on the
    /// pin ring. Holding RMB (cooking, vanilla HandUse = HeldItemInteract on <c>MAItemGrenade</c>) plays "grenade-cook": the left
    /// hand pulls the pin and reaches forward while the right arm winds back (held until release); releasing plays
    /// "grenade-throw" (the grenade leaves the hand at the release key), then a fresh grenade is raised from below.
    /// It reuses the gun view-model machinery (its own <see cref="ViewModelAnimator"/>, config/viewmodel.json categories.grenade +
    /// guns.grenade-frag / grenade-flash with anchors from tools/shapepreview/derive-anchors.js, the mesh builder and the renderer).
    /// Drawn by <see cref="ViewModelRenderer"/>; the vanilla FP hands (and with them the vanilla held grenade) are hidden through
    /// FpHandsHider while it is active (<see cref="Active"/> is read by FirearmClient). Gameplay is untouched (MAItemGrenade).
    /// </summary>
    public sealed class GrenadeViewModel : IRenderer
    {
        private const string Ctx = "client.viewmodel.grenade";
        private readonly ICoreClientAPI capi;
        public readonly ViewModelAnimator Anim = new ViewModelAnimator();
        private readonly ViewModelConfig cfg;
        private VmGunConfig gun;
        private FirearmProps rustedProps;   // rusted guns (L5): the donor gun's props, so the carry pose / anchors / arms are the real gun's
        private ItemStack lastStack;
        private int lastItemId;
        private bool cooking, throwing;
        private string debugClip;
        private float dtFrame;
        private readonly Action frame;

        /// <summary>The grenade view model is drawn this frame (local player, first person, grenade in hand, arms on).</summary>
        public static bool Active { get; private set; }
        public VmMeshSet Set { get; private set; }

        public double RenderOrder => 0.06;
        public int RenderRange => 0;

        public GrenadeViewModel(ICoreClientAPI capi, ViewModelConfig cfg)
        {
            this.capi = capi;
            this.cfg = cfg;
            Anim.Init(capi, cfg);
            SafeRun.Reset(Ctx);
            frame = () => Frame(dtFrame);
            capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "modernarsenal-grenadevm");
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            dtFrame = Math.Min(dt, 0.1f);
            if (!SafeRun.Guard(capi.Logger, Ctx, frame, Off)) Off();
        }

        private void Off()
        {
            Active = false;
            Set = null;
            lastStack = null;
            cooking = throwing = false;
        }

        private void Frame(float dt)
        {
            IClientPlayer plr = capi.World?.Player;
            EntityPlayer ent = plr?.Entity;
            ItemStack stack = plr?.InventoryManager?.ActiveHotbarSlot?.Itemstack;
            if (ent == null) { if (Active || Set != null) Off(); return; }   // v06r-client CLI-11: player exists but has no entity yet (join / respawn frame)
            string cls = stack?.Collectible?.GetType().Name;
            bool grenade = cls == "MAItemGrenade";
            bool rusted = cls == "MAItemRustedGun";
            bool fp = plr != null && plr.CameraMode == EnumCameraMode.FirstPerson && !capi.Settings.Bool["immersiveFpMode"] && ent.Alive
                      && plr.WorldData?.CurrentGameMode != EnumGameMode.Spectator;
            bool want = (grenade || rusted) && fp && cfg.Arms.Enabled && Anim.Arms != null && !Config.ArsenalClientConfig.Current.KeepFpHands && !ViewModelRenderer.Disabled;
            if (!want) { if (Active || Set != null) Off(); return; }

            // new grenade type in hand -> (re)configure and raise
            if (stack.Collectible.Id != lastItemId || gun == null)
            {
                lastItemId = stack.Collectible.Id;
                rustedProps = null;
                if (rusted)
                {
                    // rustedgun-<id> carries the real gun's pose: static carry (no firing, aiming or reload), arms on the grips
                    string path = stack.Collectible.Code.Path;
                    string gid = path.StartsWith("rustedgun-", StringComparison.Ordinal) ? path.Substring("rustedgun-".Length) : path;
                    Item donor = capi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + gid));
                    rustedProps = donor != null ? FirearmProps.FromCollectible(donor) : null;
                    gun = rustedProps != null && rustedProps.Valid ? cfg.For(rustedProps) : null;
                    if (gun == null) { lastItemId = -1; Off(); return; }
                }
                else gun = cfg.ForId("grenade-" + (stack.Collectible.Variant?["type"] ?? "frag"), "grenade");
                Anim.SetGun(gun);
                cooking = throwing = false;
            }
            lastStack = stack;
            Set = ViewModelMeshes.Get(capi, stack, rustedProps, gun, cfg, null);
            if (Set == null) { Active = false; return; }

            // ---- cook / throw from the vanilla use state (RMB held on MAItemGrenade), or the screenshot harness
            bool use = !rusted && ent.Controls.HandUse == EnumHandInteract.HeldItemInteract;
            if (rusted) { debugClip = null; cooking = throwing = false; }
            else if (VmDebug.Enabled && VmDebug.ClipRequest != null && VmDebug.ClipRequest.StartsWith("grenade-", StringComparison.Ordinal))
            {
                if (debugClip != VmDebug.ClipRequest) { debugClip = VmDebug.ClipRequest; PlayNamed(debugClip, VmDebug.ClipRequestSeconds); }
            }
            else
            {
                debugClip = null;
                if (use && !cooking) { cooking = true; throwing = false; PlayNamed("grenade-cook", 0.8f); }
                else if (!use && cooking)
                {
                    cooking = false; throwing = true;
                    PlayNamed("grenade-throw", 0.62f);
                }
                else if (throwing && !Anim.ClipActive)
                {
                    throwing = false;
                    Anim.SetGun(gun);   // next grenade: raise from below
                }
            }

            bool sprint = ent.Controls.Sprint && ent.Controls.TriesToMove && !cooking && !throwing;
            Anim.Update(dt, ent, 0f, sprint);
            Anim.ComputePose(Set, 0f, 1);
            Active = Anim.HasPose;
        }

        private void PlayNamed(string clip, float seconds)
        {
            gun.Clips["_g"] = clip;
            Anim.Play("_g", seconds);
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
            Active = false;
        }
    }
}
