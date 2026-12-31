using System;
using ModernArsenal.Config;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Gunsmith bench block entity (vanilla openable-container pattern: server owns the inventory).</summary>
    public class MABEGunsmithBench : BlockEntityOpenableContainer
    {
        /// <summary>Client -> server: repair button pressed.</summary>
        public const int PacketRepair = 2001;
        /// <summary>Client -> server: restore button pressed (rusted gun in the gun slot).</summary>
        public const int PacketRestore = 2002;
        /// <summary>Client -> server: apply a finish (camo). Payload = UTF-8 finish id, empty = back to factory.</summary>
        public const int PacketCamo = 2003;
        /// <summary>v0.700, client -> server: cut the gun on the bench down (SawOff).</summary>
        public const int PacketSawOff = 2004;

        private readonly InventoryGunsmith inventory;

        // restoration state. Server: authoritative (not persisted: a restore interrupted by an unload simply never consumed anything).
        // Client: mirrored from the block entity tree (restoring flag + duration), progress is measured with the local clock.
        private bool restoring;
        private int restoreDurationMs;
        private long restoreStartMs;       // world clock of the side the value belongs to
        private long lastSoundMs;
        private string restorerUid;
        private long tickListenerId;

        public MABEGunsmithBench()
        {
            inventory = new InventoryGunsmith(null, null);
        }

        public override InventoryBase Inventory => inventory;
        public override string InventoryClassName => "magunsmith";

        /// <summary>True while a restoration is running (the bench slots are locked).</summary>
        public bool Restoring => restoring;

        /// <summary>0..1 progress of the running restoration.</summary>
        public float RestoreProgress
        {
            get
            {
                if (!restoring || restoreDurationMs <= 0 || Api == null) return 0f;
                return Math.Clamp((Api.World.ElapsedMilliseconds - restoreStartMs) / (float)restoreDurationMs, 0f, 1f);
            }
        }

        public virtual string DialogTitle => Lang.Get("modernarsenal:bench-title");

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api); // LateInitialize + resolve of the inventory
            inventory.BenchPos = Pos;
            // v0.700: the game sends slot changes only to players who have the bench open and sends nothing when a player opens it, so a
            // second player saw what lay on the bench when the chunk was sent to them. Every change syncs the block entity, like the quern.
            if (api.Side == EnumAppSide.Server) inventory.SlotModified += _ => MarkDirty();
            // 0.520: a gun left on the bench gives back an attachment that no longer fits it (the laser on a 1920s-30s gun);
            // deferred one tick (Initialize runs while the chunk loads)
            if (api.Side == EnumAppSide.Server)
                api.Event.RegisterCallback(_ =>
                {
                    try { if (Api != null && api.World.BlockAccessor.GetBlockEntity(Pos) == this && inventory.ReturnRetiredAttachments()) MarkDirty(true); }
                    catch (Exception e) { SafeRun.Warn(api.Logger, "server.bench-retired", "Gunsmith bench: giving back an attachment that no longer fits failed", e); }
                }, 0);
        }

        public override bool OnPlayerRightClick(IPlayer byPlayer, BlockSelection blockSel)
        {
            if (Api.Side == EnumAppSide.Client)
            {
                toggleInventoryDialogClient(byPlayer, () => new GuiDialogGunsmith(DialogTitle, Inventory, Pos, Api as ICoreClientAPI));
            }
            return true;
        }

        public override void OnReceivedClientPacket(IPlayer player, int packetid, byte[] data)
        {
            // v06-reliability: a throwing packet handler disconnects the player on a dedicated server; these run claim / inventory code.
            if (packetid == PacketRepair || packetid == PacketRestore || packetid == PacketCamo || packetid == PacketSawOff)
            {
                try
                {
                    if (player is not IServerPlayer sp || sp.ConnectionState != EnumClientState.Playing) return;
                    if (packetid == PacketRepair) TryRepair(player);
                    else if (packetid == PacketRestore) TryStartRestore(player);
                    else if (packetid == PacketCamo) TryApplyCamo(player, data);
                    else TrySawOff(player);
                }
                catch (Exception e) { SafeRun.Warn(Api?.Logger, "server.bench-packet", "Gunsmith bench packet " + packetid + " from " + player?.PlayerName + " failed", e); }
                return;
            }

            // slot moves arrive here (ids < 1000): remember who did it so surplus rounds go to them
            inventory.Actor = player;
            try
            {
                base.OnReceivedClientPacket(player, packetid, data);
            }
            finally
            {
                inventory.Actor = null;
            }
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            ITreeAttribute invTree = tree.GetTreeAttribute("inventory");
            if (invTree != null) Inventory.FromTreeAttributes(invTree); // same as vanilla quern
            if (Api != null) Inventory.AfterBlocksLoaded(Api.World);
            if (Api != null && Api.Side == EnumAppSide.Client)
            {
                bool r = tree.GetBool("restoring", false);
                if (r && !restoring) restoreStartMs = Api.World.ElapsedMilliseconds;
                restoring = r;
                restoreDurationMs = tree.GetInt("restoreMs", 0);
                inventory.PutLocked = inventory.TakeLocked = r;
            }
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            ITreeAttribute inv = new TreeAttribute();
            Inventory.ToTreeAttributes(inv);
            tree["inventory"] = inv;
            tree.SetBool("restoring", restoring);
            tree.SetInt("restoreMs", restoreDurationMs);
        }

        public override void OnBlockRemoved()
        {
            StopRestoreTimer();
            base.OnBlockRemoved();
        }

        public override void OnBlockUnloaded()
        {
            StopRestoreTimer();
            base.OnBlockUnloaded();
        }

        // ------------------------------------------------------------------ repair

        private void TryRepair(IPlayer player)
        {
            if (!(Api is ICoreServerAPI sapi) || !(player is IServerPlayer splayer)) return;

            if (!player.InventoryManager.HasInventory(inventory)) return;   // the bench must be open for this player
            if (player.Entity == null || player.Entity.Pos.XYZ.DistanceTo(new Vintagestory.API.MathTools.Vec3d(Pos.X + 0.5, Pos.Y + 0.5, Pos.Z + 0.5)) > 8.0) return;
            if (sapi.World.Claims.TestAccess(player, Pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return;

            ItemSlot gunSlot = inventory[InventoryGunsmith.GunSlotId];
            ItemSlot kitSlot = inventory[InventoryGunsmith.KitSlotId];
            ItemStack gun = inventory.GunStack;
            ItemStack kit = kitSlot.Itemstack;

            string lang = splayer.LanguageCode;
            if (gun == null) { Fail(splayer, "bench-err-no-gun", lang); return; }
            if (!(kit?.Collectible is MAItemGunKit)) { Fail(splayer, "bench-err-no-kit", lang); return; }

            CollectibleObject gc = gun.Collectible;
            int max = gc.GetMaxDurability(gun);
            int cur = gc.GetRemainingDurability(gun);
            bool jammed = gun.Attributes.GetBool(ArsenalAttr.Jammed, false);
            bool durOn = ArsenalConfig.Current.EnableDurability;
            bool worn = gun.Attributes.GetBool(ArsenalAttr.Worn, false);   // restored from rust: one repair makes it a proper gun
            if (restoring) return;
            if ((!durOn || cur >= max) && !jammed && !worn) { Fail(splayer, "bench-err-nothing", lang); return; }

            int before = gc.GetRemainingDurability(gun);   // v06r-dataqol: for the result message
            if (durOn && cur < max) gc.SetDurability(gun, Math.Min(max, cur + Math.Max(1, max / 2)));
            gun.Attributes.RemoveAttribute(ArsenalAttr.Jammed);
            if (!durOn || gc.GetRemainingDurability(gun) >= max) gun.Attributes.RemoveAttribute(ArsenalAttr.Worn);   // first full repair

            int left = kit.Collectible.GetRemainingDurability(kit) - 1;
            if (left <= 0) kitSlot.Itemstack = null;
            else kit.Collectible.SetDurability(kit, left);

            gunSlot.MarkDirty();
            kitSlot.MarkDirty();
            inventory.PlayBenchSound("modernarsenal:sounds/block/bench-repair");
            Api.World.BlockAccessor.GetChunkAtBlockPos(Pos)?.MarkModified();

            // v06r-dataqol: tell the player what the repair did ("+50%, 3 uses left")
            int gain = RestoreRules.GainPercent(before, gc.GetRemainingDurability(gun), max);
            string what = gain > 0 ? Lang.GetL(lang, "modernarsenal:bench-repair-part-gain", gain) : "";
            if (jammed) what += (what.Length > 0 ? ", " : "") + Lang.GetL(lang, "modernarsenal:bench-repair-part-jam");
            if (what.Length == 0) what = Lang.GetL(lang, "modernarsenal:bench-repair-part-worn");
            Tell(splayer, UsesMessage(lang, "bench-repair-result", what, Math.Max(0, left)));
        }

        /// <summary>Result line with the uses the kit has left (separate texts for 1 and 0).</summary>
        private static string UsesMessage(string lang, string key, string what, int usesLeft)
            => Lang.GetL(lang, "modernarsenal:" + key + (usesLeft <= 0 ? "-last" : usesLeft == 1 ? "-one" : ""), what, usesLeft);

        private static void Tell(IServerPlayer player, string text)
        {
            try { player.SendMessage(GlobalConstants.GeneralChatGroup, text, EnumChatType.Notification); }
            catch (Exception) { /* a chat hiccup must never undo a repair */ }
        }

        // ------------------------------------------------------------------ finish (camo)

        /// <summary>
        /// Server authoritative. Same range / open-inventory / claim checks as repair; the cost is verified and consumed in the same tick
        /// as the attribute is written (nothing to refund, nothing to dupe). Factory is free and just removes the attribute.
        /// </summary>
        private void TryApplyCamo(IPlayer player, byte[] data)
        {
            if (!(Api is ICoreServerAPI sapi) || !(player is IServerPlayer splayer)) return;
            if (restoring) return;
            if (!player.InventoryManager.HasInventory(inventory)) return;
            if (player.Entity == null || player.Entity.Pos.XYZ.DistanceTo(new Vintagestory.API.MathTools.Vec3d(Pos.X + 0.5, Pos.Y + 0.5, Pos.Z + 0.5)) > 8.0) return;
            if (sapi.World.Claims.TestAccess(player, Pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return;

            string lang = splayer.LanguageCode;
            ItemStack gun = inventory.GunStack;   // null for rusted guns and non-guns
            if (gun == null) { Fail(splayer, "bench-err-no-gun", lang); return; }

            string id = data == null ? "" : System.Text.Encoding.UTF8.GetString(data).Trim();
            string current = CamoUtil.GetCamo(gun);
            ItemSlot gunSlot = inventory[InventoryGunsmith.GunSlotId];

            if (id.Length == 0 || id == "factory")
            {
                if (current == null) { Fail(splayer, "bench-err-camo-same", lang); return; }
                gun.Attributes.RemoveAttribute(ArsenalAttr.Camo);
            }
            else
            {
                if (!CamoUtil.CanFinish(gun)) { Fail(splayer, "bench-err-camo-nogun", lang); return; }   // pack guns have no finish art
                CamoFinish f = CamoUtil.Find(sapi, id);
                if (f == null) { Fail(splayer, "bench-err-camo-unknown", lang); return; }
                if (current == id) { Fail(splayer, "bench-err-camo-same", lang); return; }
                int alt = CamoCost.Affordable(player, f);
                if (alt < 0) { Fail(splayer, "bench-err-camo-cost", lang); return; }
                CamoCost.Consume(player, f, alt);
                gun.Attributes.SetString(ArsenalAttr.Camo, id);
            }

            gunSlot.MarkDirty();
            inventory.PlayBenchSound("modernarsenal:sounds/block/bench-attach");
            Api.World.BlockAccessor.GetChunkAtBlockPos(Pos)?.MarkModified();
        }

        // ------------------------------------------------------------------ v0.700: cutting a gun down

        /// <summary>Server authoritative, with the checks of a repair. The saw's wear and the new gun happen in the same tick.</summary>
        private void TrySawOff(IPlayer player)
        {
            if (!(Api is ICoreServerAPI sapi) || !(player is IServerPlayer splayer)) return;
            if (restoring) return;
            if (!player.InventoryManager.HasInventory(inventory)) return;
            if (player.Entity == null || player.Entity.Pos.XYZ.DistanceTo(new Vintagestory.API.MathTools.Vec3d(Pos.X + 0.5, Pos.Y + 0.5, Pos.Z + 0.5)) > 8.0) return;
            if (sapi.World.Claims.TestAccess(player, Pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return;

            ItemSlot saw = SawOff.FindSaw(player);
            string err = SawOff.Problem(inventory.GunStack, sapi.World, saw != null);
            if (err != null) { Fail(splayer, err, splayer.LanguageCode); return; }
            ItemStack made = SawOff.Cut(inventory.GunStack, sapi.World);
            if (made == null) return;

            ItemSlot gunSlot = inventory[InventoryGunsmith.GunSlotId];
            gunSlot.Itemstack = made;
            saw.Itemstack.Collectible.DamageItem(sapi.World, player.Entity, saw, SawOff.SawWear);
            saw.MarkDirty();
            gunSlot.MarkDirty();
            inventory.PlayBenchSound("game:sounds/tool/groundcrafting/saw1");
            Api.World.BlockAccessor.GetChunkAtBlockPos(Pos)?.MarkModified();
        }

        // ------------------------------------------------------------------ restoration (rusted gun -> real gun)

        /// <summary>
        /// Validates and starts a restoration. Nothing is consumed here: the bench slots are locked while the timer runs (so nothing can
        /// be taken or swapped), and the finish step re-validates and then consumes and replaces everything in one go on the server.
        /// </summary>
        private void TryStartRestore(IPlayer player)
        {
            if (!(Api is ICoreServerAPI sapi) || !(player is IServerPlayer splayer)) return;
            if (restoring) return;

            if (!player.InventoryManager.HasInventory(inventory)) return;
            if (player.Entity == null || player.Entity.Pos.XYZ.DistanceTo(new Vintagestory.API.MathTools.Vec3d(Pos.X + 0.5, Pos.Y + 0.5, Pos.Z + 0.5)) > 8.0) return;
            if (sapi.World.Claims.TestAccess(player, Pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return;

            string lang = splayer.LanguageCode;
            ItemStack gun = inventory.RustedStack;
            string err = RestoreRules.Validate(gun, inventory[InventoryGunsmith.KitSlotId].Itemstack, inventory[InventoryGunsmith.PartMechSlotId].Itemstack,
                inventory[InventoryGunsmith.PartBarrelSlotId].Itemstack, inventory[InventoryGunsmith.PartFatSlotId].Itemstack);
            if (err != null) { Fail(splayer, err, lang); return; }

            RustedProps props = RustedProps.FromStack(gun);
            if (sapi.World.GetItem(new AssetLocation(props.GunCode)) == null) { Fail(splayer, "bench-err-restore-gun-missing", lang); return; }

            restoring = true;
            restoreDurationMs = (int)(props.Seconds * 1000f);
            restoreStartMs = sapi.World.ElapsedMilliseconds;
            lastSoundMs = 0;
            restorerUid = splayer.PlayerUID;
            inventory.PutLocked = inventory.TakeLocked = true;
            StopRestoreTimer();
            tickListenerId = RegisterGameTickListener(OnRestoreTick, 250);
            inventory.PlayBenchSound("modernarsenal:sounds/block/bench-attach");
            MarkDirty(true);
        }

        private void OnRestoreTick(float dt)
        {
            if (!restoring || !(Api is ICoreServerAPI sapi)) { StopRestoreTimer(); return; }
            long now = sapi.World.ElapsedMilliseconds;
            if (now - restoreStartMs >= restoreDurationMs) { FinishRestore(sapi); return; }
            if (now - lastSoundMs > 1400)
            {
                lastSoundMs = now;
                inventory.PlayBenchSound("modernarsenal:sounds/block/bench-attach");
            }
        }

        private void StopRestoreTimer()
        {
            if (tickListenerId != 0) { UnregisterGameTickListener(tickListenerId); tickListenerId = 0; }
        }

        private void EndRestore()
        {
            restoring = false;
            restoreDurationMs = 0;
            StopRestoreTimer();
            inventory.PutLocked = inventory.TakeLocked = false;
        }

        private void FinishRestore(ICoreServerAPI sapi)
        {
            EndRestore();
            IServerPlayer who = sapi.World.PlayerByUid(restorerUid) as IServerPlayer;
            restorerUid = null;
            try
            {
                ItemSlot gunSlot = inventory[InventoryGunsmith.GunSlotId];
                ItemSlot kitSlot = inventory[InventoryGunsmith.KitSlotId];
                ItemSlot mechSlot = inventory[InventoryGunsmith.PartMechSlotId];
                ItemSlot barrelSlot = inventory[InventoryGunsmith.PartBarrelSlotId];
                ItemSlot fatSlot = inventory[InventoryGunsmith.PartFatSlotId];

                string err = RestoreRules.Validate(gunSlot.Itemstack, kitSlot.Itemstack, mechSlot.Itemstack, barrelSlot.Itemstack, fatSlot.Itemstack);
                RustedProps props = err == null ? RustedProps.FromStack(gunSlot.Itemstack) : null;
                Item gunItem = props == null ? null : sapi.World.GetItem(new AssetLocation(props.GunCode));
                if (err != null || gunItem == null)
                {
                    if (who != null) Fail(who, err ?? "bench-err-restore-gun-missing", who.LanguageCode);
                    MarkDirty(true);
                    return;
                }

                var restored = new ItemStack(gunItem, 1);
                int max = gunItem.GetMaxDurability(restored);
                if (max > 0)
                {
                    float frac = props.DurMin + (float)sapi.World.Rand.NextDouble() * Math.Max(0f, props.DurMax - props.DurMin);
                    gunItem.SetDurability(restored, Math.Clamp((int)Math.Round(max * frac), 1, max));
                }
                restored.Attributes.SetBool(ArsenalAttr.Worn, true);
                // v053-meteoric: new mechanism AND barrel both smithed from meteoric iron (a rusted part is never meteoric); look only
                MeteoricRules.Mark(restored, MeteoricRules.BuiltFromMeteoric(new[] { mechSlot.Itemstack, barrelSlot.Itemstack }));

                // consume + replace in one step (server authoritative, the slots were locked the whole time)
                // v06r-dataqol: the restoration takes RestoreKitUses of the kit's 4 uses, not the whole kit
                ItemStack kitStack = kitSlot.Itemstack;
                int kitLeft = RestoreRules.KitUsesAfter(kitStack.Collectible.GetRemainingDurability(kitStack), RestoreRules.RestoreKitUses);
                if (kitLeft <= 0) kitSlot.Itemstack = null;
                else kitStack.Collectible.SetDurability(kitStack, kitLeft);
                mechSlot.Itemstack = null;
                barrelSlot.Itemstack = null;
                fatSlot.Itemstack.StackSize -= props.Fat;
                if (fatSlot.Itemstack.StackSize <= 0) fatSlot.Itemstack = null;
                gunSlot.Itemstack = restored;

                gunSlot.MarkDirty();
                kitSlot.MarkDirty();
                mechSlot.MarkDirty();
                barrelSlot.MarkDirty();
                fatSlot.MarkDirty();
                inventory.PlayBenchSound("modernarsenal:sounds/block/bench-repair");
                if (who != null)
                {
                    int pct = max > 0 ? (int)Math.Round(restored.Collectible.GetRemainingDurability(restored) * 100.0 / max) : 100;
                    Tell(who, UsesMessage(who.LanguageCode, "bench-restore-result", pct.ToString(), kitLeft));   // v06r-dataqol
                }
                Api.World.BlockAccessor.GetChunkAtBlockPos(Pos)?.MarkModified();
            }
            catch (Exception e)
            {
                sapi.Logger.Warning("[ModernArsenal] Restoration failed: {0}", e.Message);
            }
            MarkDirty(true);
        }

        private static void Fail(IServerPlayer player, string key, string lang)
        {
            player.SendIngameError("bench-repair-fail", Lang.GetL(lang, "modernarsenal:" + key));
        }
    }
}
