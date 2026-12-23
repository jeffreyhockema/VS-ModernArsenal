using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Restoration
{
    /// <summary>
    /// Rusted guns in ruins: item class, loot vessel class. The restoration itself runs in the Gunsmith bench
    /// (MABEGunsmithBench / InventoryGunsmith / GuiDialogGunsmith).
    /// </summary>
    public class RestorationModule : IArsenalModule
    {
        public void Start(ICoreAPI api)
        {
            api.RegisterItemClass("MAItemRustedGun", typeof(MAItemRustedGun));
            api.RegisterBlockBehaviorClass(MABlockBehaviorRustedLoot.BehaviorName, typeof(MABlockBehaviorRustedLoot));   // added to the vanilla loot vessel by patches/lootvessel.json
        }

        private TraderFilter traders;

        public void StartServerSide(ICoreServerAPI sapi) { traders = new TraderFilter(sapi); RuinChestLoot.Register(sapi); RealWorldLoot.Apply(sapi); }   // DisabledGuns also removes the guns from trader stock

        public void StartClientSide(ICoreClientAPI capi) { }

        public void Dispose()
        {
            // review-2026-12: statics that would keep the previous (singleplayer) world's server alive or stay failed across worlds
            if (traders != null) { RuinChestLoot.Reset(); LootCodes.Reset(); MABlockBehaviorRustedLoot.Reset(); }
            traders?.Dispose(); traders = null;
        }
    }
}
