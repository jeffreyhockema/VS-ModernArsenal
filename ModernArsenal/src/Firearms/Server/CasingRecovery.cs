using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// SERVER: recovers the spent case of every shot (handloading, 0.4). Config <c>CasingRecovery</c>: "inventory" (default: the case goes
    /// into the shooter's bags, then the hotbar, else it is dropped at the feet), "ground" (dropped next to the ejection port, merged into
    /// a nearby stack of the same cases when there is one) or "off"; <c>CasingRecoveryChance</c> (default 0.8) is the chance per shot.
    /// The case item comes from the ammo item (<c>attributes.ammo.casing</c>), so every type of a caliber gives the standard case and
    /// the rocket gives none. Cases are batched per player (<see cref="CasingLedger"/>, 0.5 s): full-auto fire costs at most two
    /// inventory updates (or one dropped stack) per second instead of one per shot.
    /// </summary>
    public sealed class CasingRecovery
    {
        private const string CtxTick = "server.casing-tick";
        private const double MergeRadius = 1.5;

        private readonly ICoreServerAPI sapi;
        private readonly CasingLedger ledger = new CasingLedger();
        private readonly Dictionary<string, Vec3d> ejectAt = new Dictionary<string, Vec3d>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> modeOf = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, Item> caseByCaliber = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
        private long tickId;

        public CasingRecovery(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            tickId = sapi.Event.RegisterGameTickListener(OnTick, SafeRun.ErrorHandler(sapi.Logger, CtxTick), 100);
            sapi.Event.PlayerDisconnect += p => { if (p != null) Forget(p.PlayerUID); };
        }

        public void Dispose()
        {
            if (tickId != 0) sapi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            ledger.Clear();
            ejectAt.Clear();
            modeOf.Clear();
        }

        private void Forget(string uid)
        {
            ledger.Drop(uid);
            ejectAt.Remove(uid);
            modeOf.Remove(uid);
        }

        /// <summary>The spent-case item of a caliber (from its standard ammo item), or null (rocket, unknown caliber, missing item).</summary>
        public Item CasingFor(string caliber)
        {
            if (string.IsNullOrEmpty(caliber)) return null;
            if (caseByCaliber.TryGetValue(caliber, out Item hit)) return hit;
            Item ammo = AmmoUtil.AmmoItem(sapi.World, caliber);
            string code = ammo?.Attributes?["ammo"]?["casing"]?.AsString(null);
            Item item = string.IsNullOrEmpty(code) ? null : sapi.World.GetItem(new AssetLocation(code));
            if (ammo != null) caseByCaliber[caliber] = item;   // items are loaded: cache the answer (also a null)
            return item;
        }

        /// <summary>Called by <see cref="FirearmServer"/> once per round actually fired (not with the test menu's infinite ammo).</summary>
        public void OnShot(IServerPlayer player, string caliber, Vec3d eye, double yaw)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            string mode = CasingRules.NormalizeMode(cfg.CasingRecovery);
            if (mode == CasingRules.ModeOff || player?.Entity == null) return;
            if (!CasingRules.Roll(cfg.CasingRecoveryChance, sapi.World.Rand.NextDouble())) return;
            Item item = CasingFor(caliber);
            if (item == null) return;
            string uid = player.PlayerUID;
            ledger.Add(uid, item.Code.ToString(), 1, sapi.World.ElapsedMilliseconds);
            modeOf[uid] = mode;
            // ejection port: right of the eye, a little forward and below (where the client's casing particle starts)
            Vec3d r = AimMath.Right(yaw);
            ejectAt[uid] = new Vec3d(eye.X + r.X * 0.3 - Math.Sin(yaw) * 0.25, eye.Y - 0.3, eye.Z + r.Z * 0.3 - Math.Cos(yaw) * 0.25);
        }

        private void OnTick(float dt)
        {
            if (ledger.Owners == 0) return;
            foreach (CasingBatch b in ledger.TakeDue(sapi.World.ElapsedMilliseconds))
            {
                var player = sapi.World.PlayerByUid(b.Owner) as IServerPlayer;
                Item item = sapi.World.GetItem(new AssetLocation(b.Code));
                if (player?.Entity == null || !player.Entity.Alive || player.ConnectionState != EnumClientState.Playing || item == null) continue;   // the brass is lost
                modeOf.TryGetValue(b.Owner, out string mode);
                ejectAt.TryGetValue(b.Owner, out Vec3d at);
                at ??= player.Entity.Pos.XYZ.Add(0, 1, 0);
                if (mode == CasingRules.ModeGround) DropMerged(item, b.Count, at, player.Entity.Pos.Yaw);
                else
                {
                    int left = GiveToInventory(player, item, b.Count);
                    if (left > 0) sapi.World.SpawnItemEntity(new ItemStack(item, left), player.Entity.Pos.XYZ.Add(0, 0.5, 0));
                }
            }
        }

        /// <summary>
        /// Puts the cases into the player's own bags first, then the 10 hotbar slots (merging into existing stacks before using empty
        /// slots). Returns how many did not fit.
        /// </summary>
        private int GiveToInventory(IServerPlayer player, Item item, int count)
        {
            var src = new DummySlot(new ItemStack(item, count));
            foreach (string cls in new[] { GlobalConstants.backpackInvClassName, GlobalConstants.hotBarInvClassName })
            {
                IInventory inv = player.InventoryManager.GetOwnInventory(cls);
                if (inv == null) continue;
                int n = cls == GlobalConstants.hotBarInvClassName ? Math.Min(10, inv.Count) : inv.Count;   // never the off-hand slot
                for (int pass = 0; pass < 2 && !src.Empty; pass++)
                {
                    for (int i = 0; i < n && !src.Empty; i++)
                    {
                        ItemSlot s = inv[i];
                        if (s == null || s is ItemSlotCreative) continue;
                        bool merge = !s.Empty && s.Itemstack.Collectible == item;
                        if (pass == 0 ? !merge : !s.Empty) continue;
                        if (!s.CanHold(src)) continue;
                        if (src.TryPutInto(sapi.World, s, src.StackSize) > 0) s.MarkDirty();
                    }
                }
                if (src.Empty) return 0;
            }
            return src.Empty ? 0 : src.StackSize;
        }

        /// <summary>Ground mode: adds the cases to a nearby dropped stack of the same item when one has room, else spawns one stack.</summary>
        private void DropMerged(Item item, int count, Vec3d at, double yaw)
        {
            int max = Math.Max(1, item.MaxStackSize);
            foreach (Entity e in sapi.World.GetEntitiesAround(at, (float)MergeRadius, 2.5f, x => x is EntityItem ei && ei.Alive && ei.Itemstack?.Collectible == item && ei.Itemstack.StackSize < max))
            {
                if (count <= 0) break;
                var ei = (EntityItem)e;
                int add = Math.Min(count, max - ei.Itemstack.StackSize);
                ei.Itemstack.StackSize += add;
                ei.WatchedAttributes.MarkPathDirty("itemstack");
                count -= add;
            }
            if (count <= 0) return;
            Vec3d r = AimMath.Right(yaw);
            var vel = new Vec3d(r.X * 0.12, 0.08, r.Z * 0.12);
            while (count > 0)
            {
                int n = Math.Min(count, max);
                count -= n;
                sapi.World.SpawnItemEntity(new ItemStack(item, n), at, vel);
            }
        }
    }
}
