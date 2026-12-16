using ModernArsenal.Gunsmith;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace ModernArsenal.Showcase
{
    /// <summary>
    /// v052-wallgun: a long gun leaning against a wall. It is the vanilla ground storage entity (so putting a second gun in, picking
    /// guns up, drops and the wall check on neighbour changes are all vanilla behavior) with the 'WallHalves' layout forced on it by
    /// <see cref="MABehaviorLeanable"/>, and it reads the gun's <c>groundLeanTransform</c> instead of <c>groundStorageTransform</c>
    /// (the flat-on-the-floor pose, which stays as it was). Guns lying on the floor are still plain vanilla ground storage.
    /// v060-fix-back: the gun is drawn with its finish and attachments (MAItemFirearm is an IContainedMeshSource, see ContainedGunMesh);
    /// the meshes are built here on the main thread whenever the contents arrive, so the first tesselation already has them.
    /// </summary>
    public class MABELeanedGun : BlockEntityGroundStorage
    {
        public override string AttributeTransformCode => "groundLeanTransform";

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            Prebuild();
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            Prebuild();
        }

        private void Prebuild()
        {
            if (!(Api is ICoreClientAPI capi) || Inventory == null || System.Environment.CurrentManagedThreadId != Vintagestory.API.Config.RuntimeEnv.MainThreadId) return;
            foreach (ItemSlot s in Inventory)
                if (s?.Itemstack?.Collectible is Firearms.MAItemFirearm) AttachmentRenderer.GetRackMesh(capi, s.Itemstack);
        }

        /// <summary>The empty place a gun put here goes to: the one under the click if free, else the other; null when both are taken.</summary>
        public ItemSlot FreeSlotFor(BlockSelection bs)
        {
            ItemSlot at = GetSlotAt(bs);
            if (at != null && at.Empty) return at;
            for (int i = 0; i < 2; i++) if (Inventory[i].Empty) return Inventory[i];
            return null;
        }

        /// <summary>Moves one gun from the hand into the place.</summary>
        public bool PutGun(ItemSlot from, ItemSlot to)
        {
            if (from.TryPutInto(Api.World, to, 1) <= 0) return false;
            Api.World.PlaySoundAt(StorageProps.PlaceRemoveSound, Pos.X + 0.5, Pos.InternalY, Pos.Z + 0.5, null, 0.88f + (float)Api.World.Rand.NextDouble() * 0.24f, 16f, 1f);
            from.MarkDirty();
            return true;
        }
    }
}
