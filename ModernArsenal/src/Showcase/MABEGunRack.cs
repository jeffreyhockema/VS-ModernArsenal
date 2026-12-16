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
        private volatile MeshData[] slotMeshes = new MeshData[RackLayout.Slots + 1];
        private static readonly MeshData[] pegMesh = new MeshData[2];   // peg, pistol hook (shapes/block/gunrack-peg / -pistolhook.json), unposed, block atlas
        private volatile Cuboidf[] selBoxes;   // v060-fix2-rack: client, the arranged rack's selection boxes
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
                capi.World.BlockAccessor.MarkBlockDirty(Pos);   // v060-fix2-rack: the pegs are drawn by the block entity (an empty rack too)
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

        /// <summary>Builds the posed gun meshes and the pegs. Main thread only (texture atlas inserts, tesselator).
        /// v060-fix2-rack: the guns are arranged together (RackLayout.Arrange: each as near its row as its outline allows), each gets its
        /// own peg pair (long gun) or middle hook (pistol) drawn under it, and an empty row shows its nominal pegs unless a gun covers them.</summary>
        private void RebuildMeshes()
        {
            if (capi == null) return;
            float rotY = Block?.Shape?.rotateY ?? 0f;
            var baseMeshes = new MeshData[RackLayout.Slots];
            var fits = new RackLayout.Fit[RackLayout.Slots];
            for (int i = 0; i < RackLayout.Slots; i++)
            {
                ItemStack st = inventory[i].Itemstack;
                if (st == null) continue;
                try
                {
                    MeshData baseMesh = AttachmentRenderer.GetRackMesh(capi, st);
                    if (baseMesh == null || baseMesh.VerticesCount == 0) continue;
                    fits[i] = RackLayout.MeasureCached(baseMesh, RackLayout.IsPistol(capi.World, st));
                    baseMeshes[i] = baseMesh;
                }
                catch (System.Exception e)
                {
                    SafeRun.Warn(capi.Logger, "client.rack.mesh", "Gun rack mesh failed at " + Pos, e);
                }
            }
            var built = new MeshData[RackLayout.Slots + 1];   // v06r-gorebal UI-3: build aside, swap once (the tesselator thread reads slotMeshes); last = pegs
            MeshData pegs = null;
            Cuboidf[] boxes = null;
            try
            {
                float[] rest = RackLayout.Arrange(fits);
                var shown = new bool[RackLayout.Slots];
                int order = 0;   // front / back alternates between the hung guns (not the slot numbers), so two neighbours always differ
                for (int i = 0; i < RackLayout.Slots; i++)
                {
                    if (fits[i] == null) continue;
                    try
                    {
                        built[i] = RackLayout.Pose(baseMeshes[i], fits[i], rest[i], rotY, RackLayout.IsBackRow(order++, Pos));
                        for (int p = 0; p < fits[i].PegDx.Length; p++)
                            AddPeg(ref pegs, PegMesh(fits[i].Pistol), fits[i].PegDx[p], rest[i] + fits[i].PegRel[p] - RackLayout.PadHeight, rotY);
                    }
                    catch (System.Exception e)
                    {
                        SafeRun.Warn(capi.Logger, "client.rack.mesh", "Gun rack mesh failed at " + Pos, e);
                    }
                }
                for (int i = 0; i < RackLayout.Slots; i++)
                {
                    if (fits[i] != null || !RackLayout.EmptyPegsClear(fits, rest, i)) continue;
                    shown[i] = true;
                    AddPeg(ref pegs, PegMesh(false), -RackLayout.PegCentreDx, RackLayout.PegTop[i], rotY);
                    AddPeg(ref pegs, PegMesh(false), RackLayout.PegCentreDx, RackLayout.PegTop[i], rotY);
                }
                boxes = RackLayout.SelectionBoxes(rotY, RackLayout.Bands(fits, rest, shown));
                var log = new System.Text.StringBuilder("[gunrack] " + Pos + ":");
                for (int i = 0; i < RackLayout.Slots; i++)
                    log.Append(fits[i] == null ? (shown[i] ? " -" : " (hidden)")
                        : string.Format(System.Globalization.CultureInfo.InvariantCulture, " {0}@{1:0.00}[{2:0.00}..{3:0.00}] pegs {4}", inventory[i].Itemstack?.Collectible?.Code?.Path,
                            rest[i], rest[i] + fits[i].LoMin, rest[i] + fits[i].HiMax, string.Join("/", System.Array.ConvertAll(fits[i].PegDx, v => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))));
                capi.Logger.VerboseDebug(log.ToString());
            }
            catch (System.Exception e)
            {
                SafeRun.Warn(capi.Logger, "client.rack.mesh", "Gun rack layout failed at " + Pos, e);
            }
            built[RackLayout.Slots] = pegs;
            selBoxes = boxes;
            slotMeshes = built;   // v06r-gorebal UI-3
            meshGeneration = AttachmentRenderer.Generation;
        }

        /// <summary>v060-fix2-rack: client only, the selection boxes of the arranged rack (null = the nominal rows).</summary>
        internal Cuboidf[] SelectionBoxes => selBoxes;

        /// <summary>Adds one peg (top at y 0, centred on the block) moved <paramref name="dx"/> along the rack and up to <paramref name="top"/> (u).</summary>
        private static void AddPeg(ref MeshData into, MeshData peg, float dx, float top, float rotY)
        {
            if (peg == null) return;
            MeshData h = peg.Clone();
            h.Translate(dx / 16f, top / 16f, 0f);
            if (rotY != 0f) h.Rotate(new Vec3f(0.5f, 0f, 0.5f), 0f, rotY * GameMath.DEG2RAD, 0f);
            if (into == null) into = h;
            else into.AddMeshData(h);
        }

        /// <summary>One peg (shapes/block/gunrack-peg.json) or the longer pistol hook (gunrack-pistolhook.json): top at y 0, centred
        /// (main thread: atlas inserts). Null if the shape is missing. v060-fix2-rack: a long gun gets two pegs under its underside, a
        /// pistol one hook in the middle that holds it in front of the long guns, an empty row its nominal pair.</summary>
        private MeshData PegMesh(bool pistol)
        {
            int k = pistol ? 1 : 0;
            if (pegMesh[k] != null) return pegMesh[k];
            string name = pistol ? "gunrack-pistolhook" : "gunrack-peg";
            Shape sh = capi.Assets.TryGet(new AssetLocation("modernarsenal", "shapes/block/" + name + ".json"))?.ToObject<Shape>();
            if (sh == null) return null;
            capi.Tesselator.TesselateShape("ma-" + name, sh, out MeshData m, new ShapeTextureSource(capi, sh, name));
            m?.RenderPassesAndExtraBits?.Fill((short)0);
            return pegMesh[k] = m;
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
            pegMesh[0] = pegMesh[1] = null;
            foreach (MABEGunRack be in new List<MABEGunRack>(live))
            {
                be.RebuildMeshes();
                be.capi?.World.BlockAccessor.MarkBlockDirty(be.Pos);
            }
        }

        internal static void ForgetAll()
        {
            live.Clear();
            pegMesh[0] = pegMesh[1] = null;
        }
    }
}
