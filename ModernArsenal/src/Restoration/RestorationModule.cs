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

        public void StartServerSide(ICoreServerAPI sapi) { }

        public void StartClientSide(ICoreClientAPI capi) { }

        public void Dispose() { }
    }
}
