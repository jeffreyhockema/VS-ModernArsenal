using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Util;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Gunsmith;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms
{
    /// <summary>
    /// Item class of every gun ("MAItemFirearm"). Gameplay lives in FirearmClient (input/prediction) and FirearmServer
    /// (authority); this class suppresses vanilla held-item behaviour, renders the view model and builds the tooltip.
    /// </summary>
    public class MAItemFirearm : Item, Vintagestory.GameContent.IContainedMeshSource
    {
        private WorldInteraction[] interactions;
        private static bool rendererFailed;
        /// <summary>Called when a client session starts so one failure does not disable attachment visuals for later worlds.</summary>
        public static void ResetRendererFailed() => rendererFailed = false;

        public FirearmProps Props => FirearmProps.FromCollectible(this);

        /// <summary>v060-fix-back: vanilla display blocks (leaned guns, ground storage, shelves, display cases, tool racks) draw the gun with its
        /// finish and attachments (<see cref="Showcase.ContainedGunMesh"/>).</summary>
        public MeshData GenMesh(ItemSlot slot, ITextureAtlasAPI targetAtlas, Vintagestory.API.MathTools.BlockPos atBlockPos)
            => Showcase.ContainedGunMesh.GenMesh(api as ICoreClientAPI, slot?.Itemstack, atBlockPos);

        public string GetMeshCacheKey(ItemSlot slot) => Showcase.ContainedGunMesh.CacheKey(slot?.Itemstack);

        public override void OnLoaded(ICoreAPI api)
        {
            base.OnLoaded(api);
            if (api.Side != EnumAppSide.Client) return;
            // Interaction help (bottom of the crosshair). Keys shown are the ACTUAL bound ones (HotKeyCode lookup). ShouldApply runs
            // per frame: keep it allocation-free (the held stack comes from the player's active slot).
            ICoreClientAPI capi = (ICoreClientAPI)api;
            ItemStack Held() => capi.World?.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack;
            interactions = new[]
            {
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-fire", MouseButton = EnumMouseButton.Left },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-ads", MouseButton = EnumMouseButton.Right,
                    ShouldApply = (wi, bs, es) => !ClientConfigAdsToggle() },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-ads-toggle", MouseButton = EnumMouseButton.Right,
                    ShouldApply = (wi, bs, es) => ClientConfigAdsToggle() },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-reload", HotKeyCode = FirearmClient.HotkeyReload, MouseButton = EnumMouseButton.None,
                    ShouldApply = (wi, bs, es) => !GunStackUtil.IsJammed(Held()) },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-unjam", HotKeyCode = FirearmClient.HotkeyReload, MouseButton = EnumMouseButton.None,
                    ShouldApply = (wi, bs, es) => GunStackUtil.IsJammed(Held()) },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-firemode", HotKeyCode = FirearmClient.HotkeyFireMode, MouseButton = EnumMouseButton.None,
                    ShouldApply = (wi, bs, es) => Props.FireModes.Length > 1 },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-ammotype", HotKeyCode = FirearmClient.HotkeyAmmoType, MouseButton = EnumMouseButton.None,
                    ShouldApply = (wi, bs, es) => HasSeveralAmmoTypes(capi) },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-inspect", HotKeyCode = FirearmClient.HotkeyInspect, MouseButton = EnumMouseButton.None },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-use", HotKeyCodes = new[] { "sneak" }, MouseButton = EnumMouseButton.Right,
                    ShouldApply = (wi, bs, es) => bs != null || es != null },
                new WorldInteraction { ActionLangCode = "modernarsenal:heldhelp-broken", MouseButton = EnumMouseButton.None,
                    ShouldApply = (wi, bs, es) => GunStackUtil.IsBroken(Held()) },
            };
        }

        private int severalTypes = -1;   // cached: ammo types of the caliber are fixed after load
        private bool HasSeveralAmmoTypes(ICoreClientAPI capi)
        {
            if (!AmmoTypes.Enabled) return false;
            if (severalTypes < 0) severalTypes = !Props.HasProjectile && AmmoTypes.TypesFor(capi.World, Props.Caliber).Length > 1 ? 1 : 0;
            return severalTypes == 1;
        }

        private static bool ClientConfigAdsToggle() => Config.ArsenalClientConfig.Current.AdsToggle;

        public override void OnUnloaded(ICoreAPI api)
        {
            if (api.Side == EnumAppSide.Client) EmptyLauncherMesh.Dispose();
            base.OnUnloaded(api);
        }

        // ------------------------------------------------------------------ vanilla suppression
        // Firing and ADS are driven by FirearmClient from the raw mouse state. These overrides make sure vanilla does nothing:
        // no swing/attack, no block breaking (PreventDefault + OnBlockBreaking), no "interactstatic" use animation.
        // Base OnHeldAttackStep/Cancel return false, which would end the use immediately, so Step/Cancel return true.

        public override void OnHeldAttackStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandHandling handling)
        {
            handling = EnumHandHandling.PreventDefault;
        }

        public override bool OnHeldAttackStep(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel) => true;

        public override bool OnHeldAttackCancel(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel, EnumItemUseCancelReason cancelReason) => true;

        public override void OnHeldAttackStop(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel) { }

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
        {
            // Sneak + RMB on a block/entity: leave it NotHandled so vanilla uses the block or entity (doors, chests, traders, the
            // gunsmith bench). Otherwise RMB is ADS, which is read from the raw mouse state.
            if (byEntity.Controls.ShiftKey && (blockSel != null || entitySel != null))
            {
                // ctrl + sneak on a block: the GroundStorable behavior may lean the gun against a wall / put it on the floor
                if (byEntity.Controls.CtrlKey && blockSel != null) base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            // The gunsmith bench always gets a plain right click (otherwise the gun would go into ADS next to the bench).
            if (blockSel?.Block is MABlockGunsmithBench || blockSel?.Block is Showcase.MABlockGunRack) return;   // gun rack: plain right click puts the gun on it
            if (Tripod.TripodHooks.IsTripod(blockSel?.Block)) return;   // v06-tripod: plain right click mounts the gun / mans the tripod
            handling = EnumHandHandling.PreventDefault;
        }

        public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel) => true;

        public override bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, EnumItemUseCancelReason cancelReason) => true;

        public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel) { }

        public override float OnBlockBreaking(IPlayer player, BlockSelection blockSel, ItemSlot itemslot, float remainingResistance, float dt, int counter)
            => remainingResistance;

        public override string GetHeldTpUseAnimation(ItemSlot activeHotbarSlot, Entity forEntity) => null;

        // Vanilla held-ready / held-idle animations are disabled: EntityPlayer.HandleHandAnimations stops them whenever LMB or RMB
        // is down (StartHeldHitAnim/StartHeldUseAnim call StopHeldReadyAnim), which would drop the hand - and the gun, which
        // tpHandTransform poses relative to that hand - every time the player fires or aims. FirearmServer/FirearmClient keep
        // the gun's pose animation (TpPose: hold / aim / sprint / reload) running instead. (The default HeldRightReadyAnimation
        // would be "helditemready".)
        public override string GetHeldReadyAnimation(ItemSlot activeHotbarSlot, Entity forEntity, EnumHand hand) => null;

        public override string GetHeldTpIdleAnimation(ItemSlot activeHotbarSlot, Entity forEntity, EnumHand hand) => null;

        public override string GetHeldTpHitAnimation(ItemSlot slot, Entity byEntity) => null;

        /// <summary>v053-meteoric: a gun assembled only from meteoric iron metal parts is marked (look only, see MeteoricRules).</summary>
        public override void OnCreatedByCrafting(ItemSlot[] allInputSlots, ItemSlot outputSlot, IRecipeBase byRecipe)
        {
            base.OnCreatedByCrafting(allInputSlots, outputSlot, byRecipe);
            MeteoricRules.ApplyToCrafted(allInputSlots, outputSlot?.Itemstack);
        }

        public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
        {
            return interactions == null ? base.GetHeldInteractionHelp(inSlot) : interactions.Append(base.GetHeldInteractionHelp(inSlot));
        }

        // ------------------------------------------------------------------ rendering

        public override void OnBeforeRender(ICoreClientAPI capi, ItemStack itemstack, EnumItemRenderTarget target, ref ItemRenderInfo renderinfo)
        {
            // 1. Composite gun + attachments mesh (GUNSMITH). Guarded so a renderer bug can never break item rendering.
            if (!rendererFailed)
            {
                try
                {
                    // v052-heavy: a player's bipod legs out (third person): the stage of the unfold
                    int bipodStage = target == EnumItemRenderTarget.HandTp && Props.Bipod != null
                        ? Client.BipodVisuals.StageFor(capi, (renderinfo.InSlot?.Inventory as InventoryBasePlayer)?.Player?.Entity, Props) : 0;
                    AttachmentRenderer.ApplyToRender(capi, itemstack, target, ref renderinfo, bipodStage);
                }
                catch (Exception e)
                {
                    rendererFailed = true;
                    capi.Logger.Warning("[ModernArsenal] AttachmentRenderer.ApplyToRender failed, attachment visuals disabled: {0}", e);
                }
            }

            // Steps 2-3 run inside every item render on the client: an exception here would end the session.
            try
            {
                // 2. Launchers: hide the warhead when unloaded (only when no attachment mesh replaced the model).
                if (Props.HasProjectile && GunStackUtil.GetAmmo(itemstack) <= 0 && !AttachmentUtil.HasAnyAttachment(itemstack))
                {
                    MultiTextureMeshRef empty = EmptyLauncherMesh.Get(capi, this);
                    if (empty != null) renderinfo.ModelRef = empty;
                }

                // 3. Local first-person gun. Normally drawn by the custom view-model renderer (Client/ViewModel/ViewModelRenderer: own
                //    FOV, CoD placement, sway/bob, animated parts), so the vanilla held item is hidden here (EntityShapeRenderer.RenderItem
                //    skips a null ModelRef). Legacy path (immersive first person, mesh failure): offsets on the vanilla held item.
                // v06-tripod: a player manning a tripod does not also show a gun in his hand (third person, every client)
                if (target == EnumItemRenderTarget.HandTp && Tripod.TripodHooks.MannedTripod((renderinfo.InSlot?.Inventory as InventoryBasePlayer)?.Player?.Entity) != null)
                {
                    renderinfo.ModelRef = null;
                    return;
                }
                FirearmClient fc = FirearmClient.Instance;
                if (fc != null && fc.IsLocalFirstPersonGun(itemstack, target, renderinfo))
                {
                    if (fc.ViewModelActive || fc.HideHeldGun) { renderinfo.ModelRef = null; return; }
                    fc.ApplyViewModel(ref renderinfo);
                }
            }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, "client.itemrender", "MAItemFirearm.OnBeforeRender failed", e);
            }
        }

        // ------------------------------------------------------------------ tooltip

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            ItemStack stack = inSlot?.Itemstack;
            if (stack == null) return;

            FirearmProps p = FirearmProps.FromStack(stack);
            if (!p.Valid) return;
            FirearmStats s = FirearmStats.Compute(stack, world);
            CultureInfo ci = CultureInfo.InvariantCulture;
            string L(string key, params object[] args) => Lang.Get("modernarsenal:" + key, args);

            string catKey = "modernarsenal:gun-category-" + p.Category;
            string cat = Lang.Get(catKey);
            dsc.AppendLine(L("tooltip-category", cat == catKey ? p.Category : cat));
            dsc.AppendLine(L("tooltip-caliber", FirearmClient.CaliberName(p.Caliber)));
            if (SimpleAmmoRules.On && SimpleAmmoRules.Active.HasClassItems(p.Caliber)) dsc.AppendLine(L("tooltip-simpleammo-gun", L("simpleammo-class-" + SimpleAmmoRules.Active.AmmoKey(p.Caliber))));   // v053-simpleammo

            if (Config.ArsenalConfig.Current.IsGunDisabled(p.GunId)) dsc.AppendLine("<font color=\"#ff5040\">" + L("tooltip-disabled") + "</font>");
            string eraLine = EraSystem.TooltipLine(this);   // v052-era
            if (eraLine != null) dsc.AppendLine("<font color=\"#e0b050\">" + eraLine + "</font>");
            if (GunStackUtil.IsBroken(stack)) dsc.AppendLine("<font color=\"#ff5040\">" + L("tooltip-broken") + "</font>");
            else if (GunStackUtil.IsJammed(stack)) dsc.AppendLine("<font color=\"#ff5040\">" + L("tooltip-jammed") + "</font>");
            if (stack.Attributes.GetBool(Shared.ArsenalAttr.Worn, false)) dsc.AppendLine("<font color=\"#e0b050\">" + L("tooltip-worn") + "</font>");   // restored from rust (Restoration)

            string camo = CamoUtil.GetCamo(stack);   // finish (camo) applied at the gunsmith bench
            if (camo != null) dsc.AppendLine(L("tooltip-finish", Lang.Get("modernarsenal:finish-" + camo)));
            if (MeteoricRules.IsMeteoric(stack)) dsc.AppendLine("<font color=\"#a9b8c9\">" + L("tooltip-meteoric") + "</font>");   // v053-meteoric: look only

            dsc.AppendLine(L("tooltip-loaded", GunStackUtil.GetAmmo(stack), s.MagSize));
            Launchers.LauncherTooltip.AppendGun(stack, p, dsc, world);   // v06-launchers: leaf sight, 40 mm HE, the fitted M203

            if (p.HasProjectile || Launchers.LauncherUtil.FiresGrenade(stack, p, world))   // v06-launchers: an M406 is not a bullet
            {
                if (p.HasProjectile) dsc.AppendLine(L("tooltip-launcher", s.Damage.ToString("0.#", ci)));
            }
            else
            {
                Ballistics.ShotBallistics sb = Ballistics.ShotBallistics.For(p, s);   // realistic mode: the real load decides pellets, damage and range
                float perHit = sb != null ? sb.Damage(s, sb.MuzzleEnergy) : s.Damage;
                int pellets = sb?.Pellets ?? s.Pellets;
                string dmg = perHit.ToString("0.#", ci);
                dsc.AppendLine(pellets > 1 ? L("tooltip-damage-pellets", dmg, pellets) : L("tooltip-damage", dmg));
                if (sb != null) dsc.AppendLine(L("tooltip-load", sb.Load.Name, Math.Round(sb.V0).ToString("0", ci)));
                else
                {
                    dsc.AppendLine(L("tooltip-range", s.FalloffStart.ToString("0", ci), s.Range.ToString("0", ci)));
                    if (s.Penetration > 0) dsc.AppendLine(L("tooltip-penetration", s.Penetration));
                }
                if (AmmoTypes.Enabled && AmmoTypes.TypesFor(world, p.Caliber).Length > 1)
                {
                    string shown = GunStackUtil.EffectiveType(stack), sel = GunStackUtil.GetSelectedType(stack);
                    dsc.AppendLine(L("tooltip-gunammo", AmmoTypes.Tag(world, p.Caliber, shown), s.DamageTier));
                    if (GunStackUtil.GetAmmo(stack) > 0 && sel != shown) dsc.AppendLine(L("tooltip-gunammonext", AmmoTypes.Tag(world, p.Caliber, sel)));
                }
                if (s.HeadshotMult > 1.001f) dsc.AppendLine(L("tooltip-headshot", s.HeadshotMult.ToString("0.0#", ci)));
            }

            dsc.AppendLine(L("tooltip-rpm", s.Rpm.ToString("0", ci)));
            var modes = new List<string>();
            foreach (string m in p.FireModes) modes.Add(Lang.Get("modernarsenal:firemode-" + m));
            dsc.AppendLine(L("tooltip-modes", string.Join(", ", modes)));
            dsc.AppendLine(p.ReloadsSingly ? L(p.ReloadType == GunActions.Charger ? "tooltip-reload-charger" : GunActions.StagesOf(p) != null || GunActions.IsLever(p) ? "tooltip-reload-round" : "tooltip-reload-shell", s.ReloadTime.ToString("0.0#", ci)) : L("tooltip-reload", s.ReloadTime.ToString("0.0#", ci)));   // 0.520: per charger   // v06g-mech: "per round"
            if (GunActions.TooltipKey(p) is string actKey) dsc.AppendLine(L(actKey));   // v06g-mech: how the action works
            dsc.AppendLine(L("tooltip-spread", s.HipSpread.ToString("0.0#", ci), s.AdsSpread.ToString("0.0#", ci)));
            dsc.AppendLine(L("tooltip-recoil", s.RecoilPitch.ToString("0.0#", ci)));
            dsc.AppendLine(L("tooltip-zoom", s.AdsZoom.ToString("0.0#", ci)));
            dsc.AppendLine(L("tooltip-noise", s.NoiseRadius.ToString("0", ci)));
            if (p.Reliability < 0.7f) dsc.AppendLine(L("tooltip-reliability-low"));
            else if (p.Reliability < 0.95f) dsc.AppendLine(L("tooltip-reliability-mid"));
            if (s.Suppressed) dsc.AppendLine(L("tooltip-suppressed"));

            // Installed attachments
            if (p.AttachmentSlots.Length > 0)
            {
                bool any = false;
                var sb = new StringBuilder();
                foreach (string slot in ArsenalAttr.Slots)
                {
                    ItemStack att = AttachmentUtil.GetAttachment(stack, slot, world);
                    if (att == null) continue;
                    any = true;
                    sb.AppendLine("  " + L("tooltip-attachment-line", L("attach-slot-" + slot), att.GetName()));
                }
                dsc.AppendLine(any ? L("tooltip-attachments") : L("tooltip-noattachments"));
                if (any) dsc.Append(sb);
            }
        }
    }
}
