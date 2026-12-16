using System.Collections.Generic;
using ModernArsenal.Gunsmith;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace ModernArsenal.Showcase
{
    /// <summary>
    /// Gun rack block entity. The server owns the inventory (4 slots); every mutation happens server side in <see cref="OnInteract"/>
    /// and reaches clients through MarkDirty (so a gun cannot be duplicated by a client). Clients tesselate each gun, WITH its
    /// attachments and camo (AttachmentRenderer.GetRackMesh, block atlas), posed by <see cref="RackLayout.Pose"/>.
    /// Breaking the rack drops the contents (BlockEntityContainer.OnBlockBroken).
    /// </summary>
    public class MABEGunRack : BlockEntityContainer
    {
        private static readonly HashSet<MABEGunRack> live = new HashSet<MABEGunRack>();

        private readonly InventoryGeneric inventory;
        private ICoreClientAPI capi;
        private volatile MeshData[] slotMeshes = new MeshData[RackLayout.Slots];
        private static MeshData hookMesh;   // v060-fix-back: the pistol hook (shapes/block/gunrack-pistolhook.json), unposed, block atlas
        private int meshGeneration = -1;

        public MABEGunRack()
        {
            inventory = new InventoryGeneric(RackLayout.Slots, null, null);
        }

        public override InventoryBase Inventory => inventory;
        public override string InventoryClassName => "magunrack";

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            capi = api as ICoreClientAPI;
            if (capi != null)
            {
                live.Add(this);
                RebuildMeshes();
            }
        }

        public override void OnBlockRemoved()
        {
            live.Remove(this);
            base.OnBlockRemoved();
        }

        public override void OnBlockUnloaded()
        {
            live.Remove(this);
            base.OnBlockUnloaded();
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            if (capi != null && worldForResolving.Side == EnumAppSide.Client)
            {
                RebuildMeshes();
                capi.World.BlockAccessor.MarkBlockDirty(Pos);
            }
        }

        // ------------------------------------------------------------------ interaction (server authoritative)

        /// <param name="box">selection box index = slot (-1 / out of range when the ray hit nothing specific).</param>
        public bool OnInteract(IPlayer byPlayer, int box)
        {
            ItemSlot hand = byPlayer.InventoryManager.ActiveHotbarSlot;
            bool empty = hand == null || hand.Empty;
            if (!empty && !RackLayout.IsRackable(hand.Itemstack)) return false;
            if (Api.Side == EnumAppSide.Client) return true;   // the server answers; the BE update redraws

            if (!(Api is ICoreServerAPI sapi) || !(byPlayer is IServerPlayer splayer)) return true;
            if (sapi.World.Claims.TestAccess(byPlayer, Pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return true;

            if (empty) Take(byPlayer, box);
            else Put(splayer, hand, box);
            return true;
        }

        private void Put(IServerPlayer player, ItemSlot hand, int box)
        {
            ItemStack stack = hand.Itemstack;
            bool pistol = RackLayout.IsPistol(Api.World, stack);
            int longGuns = 0;
            for (int i = 0; i < RackLayout.Slots; i++)
                if (!inventory[i].Empty && !RackLayout.IsPistol(Api.World, inventory[i].Itemstack)) longGuns++;
            if (!pistol && longGuns >= RackLayout.MaxLong) { Notify(player, "rack-full-long"); return; }

            int target = box >= 0 && box < RackLayout.Slots && inventory[box].Empty ? box : -1;
            if (target < 0) for (int i = 0; i < RackLayout.Slots; i++) if (inventory[i].Empty) { target = i; break; }
            if (target < 0) { Notify(player, "rack-full"); return; }

            ItemStack one = hand.TakeOut(1);
            if (one == null) return;
            inventory[target].Itemstack = one;
            hand.MarkDirty();
            inventory[target].MarkDirty();
            ModernArsenal.Shared.SoundUtil.PlayTunedAt(Api.World, new AssetLocation("game:sounds/player/build"), Pos.X + 0.5, Pos.Y + 0.5, Pos.Z + 0.5, null, true, 16f, 0.6f);
            MarkDirty(true);
        }

        private void Take(IPlayer player, int box)
        {
            int slot = box >= 0 && box < RackLayout.Slots && !inventory[box].Empty ? box : -1;
            if (slot < 0) for (int i = 0; i < RackLayout.Slots; i++) if (!inventory[i].Empty) { slot = i; break; }
            if (slot < 0) return;

            ItemStack st = inventory[slot].TakeOutWhole();
            inventory[slot].MarkDirty();
            if (st != null && !player.InventoryManager.TryGiveItemstack(st, true))
                Api.World.SpawnItemEntity(st, Pos.ToVec3d().Add(0.5, 0.5, 0.5));
            ModernArsenal.Shared.SoundUtil.PlayTunedAt(Api.World, new AssetLocation("game:sounds/player/build"), Pos.X + 0.5, Pos.Y + 0.5, Pos.Z + 0.5, null, true, 16f, 0.5f);
            MarkDirty(true);
        }

        private static void Notify(IServerPlayer player, string key)
        {
            try { player.SendIngameError(key, Lang.GetL(player.LanguageCode, "modernarsenal:" + key)); } catch (System.Exception) { }
        }

        // ------------------------------------------------------------------ client meshes

        /// <summary>Builds the posed gun meshes. Main thread only (texture atlas inserts, tesselator).</summary>
        private void RebuildMeshes()
        {
            if (capi == null) return;
            float rotY = Block?.Shape?.rotateY ?? 0f;
            var built = new MeshData[RackLayout.Slots];   // v06r-gorebal UI-3: build aside, swap once (the tesselator thread reads slotMeshes)
            for (int i = 0; i < RackLayout.Slots; i++)
            {
                ItemStack st = inventory[i].Itemstack;
                if (st == null) continue;
                try
                {
                    MeshData baseMesh = AttachmentRenderer.GetRackMesh(capi, st);
                    if (baseMesh == null) continue;
                    bool pistol = RackLayout.IsPistol(capi.World, st);
                    MeshData m = RackLayout.Pose(baseMesh, i, pistol, rotY, RackLayout.IsBackRow(i, Pos));
                    MeshData hook = pistol ? HookMesh() : null;   // v060-fix-back: a pistol hangs on a middle hook drawn only in its row
                    if (hook != null)
                    {
                        MeshData h = hook.Clone();
                        h.Translate(0f, RackLayout.PegTop[i] / 16f, 0f);
                        if (rotY != 0f) h.Rotate(new Vec3f(0.5f, 0f, 0.5f), 0f, rotY * GameMath.DEG2RAD, 0f);
                        m.AddMeshData(h);
                    }
                    built[i] = m;
                }
                catch (System.Exception e)
                {
                    SafeRun.Warn(capi.Logger, "client.rack.mesh", "Gun rack mesh failed at " + Pos, e);
                }
            }
            slotMeshes = built;   // v06r-gorebal UI-3
            meshGeneration = AttachmentRenderer.Generation;
        }

        /// <summary>v060-fix-back: the pistol hook mesh (main thread: atlas inserts). Null if the shape is missing.</summary>
        private MeshData HookMesh()
        {
            if (hookMesh != null) return hookMesh;
            Shape sh = capi.Assets.TryGet(new AssetLocation("modernarsenal", "shapes/block/gunrack-pistolhook.json"))?.ToObject<Shape>();
            if (sh == null) return null;
            capi.Tesselator.TesselateShape("ma-gunrack-pistolhook", sh, out MeshData m, new ShapeTextureSource(capi, sh, "gunrack-pistolhook"));
            m?.RenderPassesAndExtraBits?.Fill((short)0);
            return hookMesh = m;
        }

        public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tessThreadTesselator)
        {
            MeshData[] meshes = slotMeshes;   // v06r-gorebal UI-3: one reference read; RebuildMeshes swaps whole arrays
            for (int i = 0; i < meshes.Length; i++)
            {
                MeshData m = meshes[i];
                if (m != null) mesher.AddMeshData(m);
            }
            return base.OnTesselation(mesher, tessThreadTesselator);
        }

        /// <summary>Texture reload: atlas positions changed, rebuild every loaded rack and redraw its chunk.</summary>
        internal static void RebuildAll()
        {
            hookMesh = null;
            foreach (MABEGunRack be in new List<MABEGunRack>(live))
            {
                be.RebuildMeshes();
                be.capi?.World.BlockAccessor.MarkBlockDirty(be.Pos);
            }
        }

        internal static void ForgetAll()
        {
            live.Clear();
            hookMesh = null;
        }
    }
}
