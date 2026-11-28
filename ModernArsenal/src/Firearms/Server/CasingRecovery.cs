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
    /// into the shooter's bags, then the hotbar, else it is dropped at the feet), "ground" (lands about 2 blocks right of the shooter, where
    /// the ejected brass flies, merged into a nearby stack of the same cases when there is one) or "off"; <c>CasingRecoveryChance</c> (default 0.8) is the chance per shot.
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
        private readonly Dictionary<string, double> yawOf = new Dictionary<string, double>(StringComparer.Ordinal);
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
            yawOf.Clear();
            modeOf.Clear();
        }

        private void Forget(string uid)
        {
            ledger.Drop(uid);
            yawOf.Remove(uid);
            modeOf.Remove(uid);
        }

        /// <summary>
        /// The once-fired spent-case item of a load (from its ammo item's <c>attributes.ammo.casing</c>), or null: rocket, unknown caliber, missing
        /// item, or a steel-cased Berdan-primed military load (no case to recover).
        /// </summary>
        public Item CasingFor(string caliber, string type = null)
        {
            if (string.IsNullOrEmpty(caliber)) return null;
            string key = caliber + "|" + AmmoTypes.Normalize(type);
            if (caseByCaliber.TryGetValue(key, out Item hit)) return hit;
            Item ammo = AmmoUtil.AmmoItem(sapi.World, caliber, type);
            string code = ammo?.Attributes?["ammo"]?["casing"]?.AsString(null);
            Item item = string.IsNullOrEmpty(code) ? null : sapi.World.GetItem(new AssetLocation(code));
            if (ammo != null) caseByCaliber[key] = item;   // items are loaded: cache the answer (also a null)
            return item;
        }

        /// <summary>
        /// Called by <see cref="FirearmServer"/> once per round actually fired (not with the test menu's infinite ammo). <paramref name="type"/> is the
        /// ammo type fired and <paramref name="roundTier"/> the wear tier of the case it was loaded in (0 = fresh): the recovered case is one step
        /// older (<see cref="CaseWear.NextTier"/>), or scrap.
        /// </summary>
        public void OnShot(IServerPlayer player, string caliber, double yaw, string type = null, int roundTier = 0)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            string mode = CasingRules.NormalizeMode(cfg.CasingRecovery);
            if (mode == CasingRules.ModeOff || player?.Entity == null) return;
            if (!CasingRules.Roll(cfg.CasingRecoveryChance, sapi.World.Rand.NextDouble())) return;
            Item item = CasingFor(caliber, type);
            if (item == null) return;
            int next = CaseWear.NextTierOrSingle(roundTier, AmmoProps.Get(sapi.World, caliber, type).Reloads, sapi.World.Rand.NextDouble());   // 0.510: .22 LR cases have one tier
            if (next == CaseWear.Scrap) return;   // worn out: the case is scrap
            string uid = player.PlayerUID;
            ledger.Add(uid, CaseWear.CaseCode(item.Code.ToString(), next), 1, sapi.World.ElapsedMilliseconds);
            modeOf[uid] = mode;
            yawOf[uid] = yaw;   // ground mode: the brass flies out to the right of the direction the shooter faced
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
                if (mode == CasingRules.ModeGround) DropMerged(item, b.Count, player.Entity.Pos.XYZ, yawOf.TryGetValue(b.Owner, out double yaw) ? yaw : player.Entity.Pos.Yaw);
                else
                {
                    int left = GiveToInventory(player, item, b.Count);
                    // a full inventory: the rest tops up the brass already on the ground (one item entity per batch would pile up)
                    if (left > 0) DropMerged(item, left, player.Entity.Pos.XYZ, yawOf.TryGetValue(b.Owner, out double y2) ? y2 : player.Entity.Pos.Yaw);
                }
            }
        }

        /// <summary>
        /// Puts the cases into existing stacks of the same cases (bags, then the 10 hotbar slots), then into empty BAG slots only: brass
        /// never fills the hotbar's empty slots (v0.500). Returns how many did not fit.
        /// </summary>
        private int GiveToInventory(IServerPlayer player, Item item, int count)
        {
            var src = new DummySlot(new ItemStack(item, count));
            for (int pass = 0; pass < 2 && !src.Empty; pass++)
            {
                foreach (string cls in new[] { GlobalConstants.backpackInvClassName, GlobalConstants.hotBarInvClassName })
                {
                    bool hotbar = cls == GlobalConstants.hotBarInvClassName;
                    if (pass == 1 && hotbar) continue;   // empty hotbar slots stay free for the player's tools
                    IInventory inv = player.InventoryManager.GetOwnInventory(cls);
                    if (inv == null) continue;
                    int n = hotbar ? Math.Min(10, inv.Count) : inv.Count;   // never the off-hand slot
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
            }
            return src.Empty ? 0 : src.StackSize;
        }

        /// <summary>
        /// Ground mode: brass lands where it would after flying out of the port, to the right of the shooter and a little behind
        /// (about 2 blocks away, outside the player's own pickup range). Tops up a dropped stack of the same cases there when one has
        /// room, else spawns one stack.
        /// </summary>
        private void DropMerged(Item item, int count, Vec3d feet, double yaw)
        {
            int max = Math.Max(1, item.MaxStackSize);
            Vec3d r = AimMath.Right(yaw);
            // (fx, fz) points BEHIND the shooter: measured in game, -sin / -cos of the entity yaw is the facing direction negated
            double fx = -Math.Sin(yaw), fz = -Math.Cos(yaw), dist = 1.8 + sapi.World.Rand.NextDouble() * 0.7;
            var at = new Vec3d(feet.X + r.X * dist + fx * 0.5, feet.Y + 0.5, feet.Z + r.Z * dist + fz * 0.5);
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
            var vel = new Vec3d(r.X * 0.03, 0.02, r.Z * 0.03);
            while (count > 0)
            {
                int n = Math.Min(count, max);
                count -= n;
                sapi.World.SpawnItemEntity(new ItemStack(item, n), at, vel);
            }
        }
    }
}
