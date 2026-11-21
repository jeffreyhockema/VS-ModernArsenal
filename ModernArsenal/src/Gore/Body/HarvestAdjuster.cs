using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (server). Cuts a corpse's harvest by the shares its severed pieces / gibs carry away (GORE_ARCHITECTURE Q4, §6.5),
    /// without Harmony: vanilla EntityBehaviorHarvestable.GenerateDrops ends with MarkPathDirty("harvestableInv"), which runs
    /// the magore listener synchronously (<see cref="EntityBehaviorGore"/>). Each slot of the generated inventory is scaled by
    /// ma:harvestMult with stochastic rounding (the expected total is preserved). A cut that happens after the drops were
    /// generated (shooting a carcass that was already opened) rescales the remainder by new / applied.
    /// </summary>
    internal static class HarvestAdjuster
    {
        /// <summary>Private (server Attributes): the multiplier already applied to the generated inventory.</summary>
        public const string AttrAppliedMult = "ma:harvestAppliedMult";

        [ThreadStatic] private static bool applying;

        /// <summary>Applies the pending part of ma:harvestMult to the generated harvest inventory (idempotent, never throws).</summary>
        public static void Apply(Entity e)
        {
            if (applying || e?.World == null || e.World.Side != EnumAppSide.Server) return;
            try
            {
                if (!e.WatchedAttributes.GetBool("dropsgenerated")) return;
                EntityBehaviorHarvestable hv = e.GetBehavior<EntityBehaviorHarvestable>();
                InventoryBase inv = hv?.Inventory;
                if (inv == null) return;
                float mult = GoreAttr.GetHarvestMult(e);
                bool applied = e.Attributes.GetBool(GoreIds.AttrHarvestApplied);
                float done = applied ? e.Attributes.GetFloat(AttrAppliedMult, 1f) : 1f;
                if (applied && Math.Abs(done - mult) < 1e-4f) return;
                // re-entrancy guard first (writing the inventory back fires this listener again)
                e.Attributes.SetBool(GoreIds.AttrHarvestApplied, true);
                e.Attributes.SetFloat(AttrAppliedMult, mult);
                if (done <= 1e-5f) return;
                double factor = GameMath.Clamp(mult / done, 0f, 1f);
                if (factor >= 0.9999) return;
                Random rand = e.World.Rand;
                bool changed = false;
                for (int i = 0; i < inv.Count; i++)
                {
                    ItemSlot slot = inv[i];
                    ItemStack st = slot?.Itemstack;
                    if (st == null || st.StackSize <= 0) continue;
                    int n = BodyMath.StochasticRound(st.StackSize * factor, rand);
                    if (n == st.StackSize) continue;
                    changed = true;
                    if (n <= 0) slot.Itemstack = null;
                    else st.StackSize = n;
                }
                if (!changed) return;
                applying = true;
                try
                {
                    var tree = new TreeAttribute();
                    inv.ToTreeAttributes(tree);
                    e.WatchedAttributes["harvestableInv"] = tree;
                    e.WatchedAttributes.MarkPathDirty("harvestableInv");
                }
                finally { applying = false; }
                e.World.BlockAccessor.GetChunkAtBlockPos(e.Pos.AsBlockPos)?.MarkModified();
            }
            catch (Exception ex)
            {
                applying = false;
                SafeRun.Warn(e.World.Logger, "server.gore-harvest", "Gore: adjusting a carcass harvest failed", ex);
            }
        }
    }
}
