using System;
using System.Globalization;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// DEV ONLY (AutoShot harness): staging for the release screenshots (tools/moddb). Offsets are world axes from the player's block.
    /// <list type="bullet">
    /// <item><c>/mashot goto &lt;dx&gt; &lt;dz&gt; [dy=0] [abs]</c>: teleports onto the terrain surface dx/dz blocks from the world spawn (or absolute x z
    /// with "abs"), loading the chunk column first when needed.</item>
    /// <item><c>/mashot fly on|off</c>: free movement (hover at a vantage point without a platform).</item>
    /// <item><c>/mashot placeblock &lt;code|air&gt; dx dy dz</c>: a block with its block entity.</item>
    /// <item><c>/mashot rack dx dy dz &lt;side&gt; spec spec spec spec</c>: a gun rack holding guns; spec = gun | gun@camo | rusted:gun | -.</item>
    /// <item><c>/mashot bench dx dy dz &lt;side&gt; &lt;spec&gt; [slot5 [slot6 [slot7 [slot8]]]]</c>: a Gunsmith Bench with a gun in it;
    /// spec = gun[@camo][+att,att] | rusted:gun; slotN = item code[*count] or - (5 kit, 6..8 restoration parts).</item>
    /// <item><c>/mashot grid spec x9</c>: the player's crafting grid, row by row; spec = item code[*count[*casetier]] or -.</item>
    /// <item><c>/mashot floorgun dx dy dz spec</c>: the gun lying flat in vanilla ground storage in the cell at the offset.</item>
    /// <item><c>/mashot dropat &lt;code&gt; dx dy dz [count]</c>: an item entity at rest at the player's block centre + offset.</item>
    /// </list>
    /// </summary>
    internal static class AutoShotStaging
    {
        private static double D(string[] w, int i, double d = 0) => i < w.Length && double.TryParse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : d;

        public static TextCommandResult Handle(ICoreServerAPI sapi, IServerPlayer plr, string[] w)
        {
            switch (w[0])
            {
                case "goto": return Goto(sapi, plr, w);
                case "invset":
                    // invset <inventory class> <first slot> spec spec ...: the player's own inventory (backpack: slots 0-3 are the bags,
                    // their contents follow), spec as in grid
                    {
                        IInventory inv = w.Length > 2 ? plr.InventoryManager.GetOwnInventory(w[1]) : null;
                        if (inv == null || !int.TryParse(w[2], out int first)) return TextCommandResult.Error("usage: invset <class> <slot> spec...");
                        int n = 0;
                        for (int i = 3; i < w.Length && first + i - 3 < inv.Count; i++, n++)
                        {
                            inv[first + i - 3].Itemstack = StackSpec(sapi, w[i]);
                            inv[first + i - 3].MarkDirty();
                        }
                        return TextCommandResult.Success("set " + n + " slots of " + w[1] + " (" + inv.Count + " slots)");
                    }
                case "placeground":
                    // placeground <code> dx dz [dy]: a block on the terrain surface dx/dz blocks from the player (world axes); marks its centre
                    {
                        Block b = BlockOf(sapi, w.Length > 1 ? w[1] : "");
                        if (b == null) return TextCommandResult.Error("unknown block");
                        BlockPos p = Surface(sapi, plr, D(w, 2), D(w, 3));
                        p.Y += (int)D(w, 4);
                        Place(sapi, b, p);
                        AutoShotServer.LastMark = new Vec3d(p.X + 0.5, p.Y + 0.5, p.Z + 0.5);
                        return TextCommandResult.Success("placed " + w[1] + " at " + p);
                    }
                case "groundfill":
                    // groundfill <code> dx dz halfWidth height: a wall across the X axis on the terrain (each column from its own surface); marks its centre
                    {
                        Block b = BlockOf(sapi, w.Length > 1 ? w[1] : "");
                        if (b == null) return TextCommandResult.Error("unknown block");
                        int half = (int)D(w, 4, 2), h = (int)D(w, 5, 3), n = 0;
                        BlockPos c = Surface(sapi, plr, D(w, 2), D(w, 3));
                        for (int ox = -half; ox <= half; ox++)
                        {
                            BlockPos p = Surface(sapi, plr, D(w, 2) + ox, D(w, 3));
                            for (int oy = 0; oy < h; oy++) { Place(sapi, b, new BlockPos(p.X, p.Y + oy, p.Z, p.dimension)); n++; }
                        }
                        AutoShotServer.LastMark = new Vec3d(c.X + 0.5, c.Y + h / 2.0, c.Z + 0.5);
                        return TextCommandResult.Success("groundfill " + n + " at " + c);
                    }
                case "groundspawn":
                    // groundspawn <entity> dx dz [inert|passive|normal] [yawDeg]: a creature standing on the terrain surface; marks its chest
                    {
                        Vintagestory.API.Common.Entities.EntityProperties type = w.Length > 1 ? sapi.World.GetEntityType(new AssetLocation(w[1])) : null;
                        if (type == null) return TextCommandResult.Error("unknown entity");
                        BlockPos p = Surface(sapi, plr, D(w, 2), D(w, 3));
                        Vintagestory.API.Common.Entities.Entity e = sapi.World.ClassRegistry.CreateEntity(type);
                        e.Pos.SetPos(p.X + 0.5, p.Y, p.Z + 0.5);
                        e.Pos.Yaw = (float)(D(w, 5, 0) * Math.PI / 180);
                        string mode = w.Length > 4 ? w[4] : "inert";
                        CreatureModes.Mark(e, mode == "passive" ? CreatureMode.Passive : mode == "normal" ? CreatureMode.Normal : CreatureMode.Inert, plr.PlayerUID);
                        sapi.World.SpawnEntity(e);
                        AutoShotServer.LastMark = new Vec3d(p.X + 0.5, p.Y + (e.SelectionBox?.Y2 ?? 1f) * 0.6, p.Z + 0.5);
                        return TextCommandResult.Success("spawned " + e.Code + " at " + p);
                    }
                case "fly":
                    plr.WorldData.FreeMove = !(w.Length > 1 && w[1] == "off");
                    plr.WorldData.NoClip = false;
                    plr.BroadcastPlayerData();
                    return TextCommandResult.Success("fly " + plr.WorldData.FreeMove);
                case "placeblock":
                    {
                        Block b = BlockOf(sapi, w.Length > 1 ? w[1] : "");
                        if (b == null) return TextCommandResult.Error("unknown block");
                        BlockPos p = Rel(plr, w, 2);
                        Place(sapi, b, p);
                        return TextCommandResult.Success("placed " + w[1] + " at " + p);
                    }
                case "lean":
                    // lean dx dy dz face spec: puts the gun in the active slot and leans it against the (existing) block at the offset, clicked on its <face> side (ctrl + sneak held for the call)
                    {
                        if (w.Length < 6) return TextCommandResult.Error("usage: lean dx dy dz face spec");
                        BlockPos wp = Rel(plr, w, 1);
                        BlockFacing face = BlockFacing.FromCode(w[4]);
                        ItemSlot slot = plr.InventoryManager.ActiveHotbarSlot;
                        slot.Itemstack = GunSpec(sapi, w[5]);
                        if (slot.Itemstack == null || face == null) return TextCommandResult.Error("bad spec or face");
                        var sel = new BlockSelection { Position = wp, Face = face, HitPosition = new Vec3d(0.5, 0.5, 0.5).Add(face.Normald.X * 0.5, 0, face.Normald.Z * 0.5), Block = sapi.World.BlockAccessor.GetBlock(wp) };
                        plr.Entity.Controls.CtrlKey = true; plr.Entity.Controls.ShiftKey = true;
                        BlockPos cell0 = wp.AddCopy(face);
                        if (sapi.World.BlockAccessor.GetBlockEntity(cell0) is Showcase.MABELeanedGun be0)
                        {
                            // second gun into the same wall block (the real click lands on the block's selection box, whose hit x picks the side)
                            var sel2 = new BlockSelection { Position = cell0, Face = face, HitPosition = new Vec3d(face.Axis == EnumAxis.Z ? 0.85 : 0.5, 0.5, face.Axis == EnumAxis.Z ? 0.5 : 0.85), Block = be0.Block };
                            plr.Entity.Controls.CtrlKey = true; plr.Entity.Controls.ShiftKey = true;
                            ItemSlot free0 = be0.FreeSlotFor(sel2);
                            bool ok2 = free0 != null && be0.PutGun(slot, free0);
                            if (ok2) be0.MarkDirty(true);
                            plr.Entity.Controls.CtrlKey = false; plr.Entity.Controls.ShiftKey = false;
                            return ok2 ? TextCommandResult.Success("second gun") : TextCommandResult.Error("second gun refused");
                        }
                        bool ok = Showcase.MABehaviorLeanable.Valid(sapi.World, slot, sel, out Block lb, out BlockPos cell) && Showcase.MABehaviorLeanable.Place(sapi.World, plr, slot, sel, lb, cell);
                        plr.Entity.Controls.CtrlKey = false; plr.Entity.Controls.ShiftKey = false;
                        return ok ? TextCommandResult.Success("leaned at " + cell) : TextCommandResult.Error("not leaned");
                    }
                case "floorgun":
                    // floorgun dx dy dz spec: lays the gun flat on the floor in the cell at the offset (vanilla ground storage, ctrl + sneak held for the call)
                    {
                        if (w.Length < 5) return TextCommandResult.Error("usage: floorgun dx dy dz spec");
                        BlockPos cellF = Rel(plr, w, 1);
                        ItemSlot slotF = plr.InventoryManager.ActiveHotbarSlot;
                        slotF.Itemstack = GunSpec(sapi, w[4]);
                        if (slotF.Itemstack == null) return TextCommandResult.Error("bad spec");
                        if (!(sapi.World.GetBlock(new AssetLocation("groundstorage")) is Vintagestory.GameContent.BlockGroundStorage gs)) return TextCommandResult.Error("no groundstorage block");
                        var selF = new BlockSelection { Position = cellF.DownCopy(), Face = BlockFacing.UP, HitPosition = new Vec3d(0.5, 1, 0.5), Block = sapi.World.BlockAccessor.GetBlock(cellF.DownCopy()) };
                        plr.Entity.Controls.CtrlKey = true; plr.Entity.Controls.ShiftKey = true;
                        bool okF = gs.CreateStorage(sapi.World, selF, plr);
                        plr.Entity.Controls.CtrlKey = false; plr.Entity.Controls.ShiftKey = false;
                        return okF ? TextCommandResult.Success("floor gun at " + cellF) : TextCommandResult.Error("not stored");
                    }
                case "rack":
                    {
                        if (w.Length < 5) return TextCommandResult.Error("usage: rack dx dy dz side spec...");
                        BlockPos p = Rel(plr, w, 1);
                        Block b = BlockOf(sapi, Shared.ArsenalIds.ModId + ":gunrack-" + w[4]);
                        if (b == null) return TextCommandResult.Error("no rack block");
                        Place(sapi, b, p);
                        if (!(sapi.World.BlockAccessor.GetBlockEntity(p) is Vintagestory.GameContent.BlockEntityContainer be)) return TextCommandResult.Error("no rack entity");
                        for (int i = 0; i < be.Inventory.Count; i++)
                        {
                            be.Inventory[i].Itemstack = 5 + i < w.Length ? GunSpec(sapi, w[5 + i]) : null;
                            be.Inventory[i].MarkDirty();
                        }
                        be.MarkDirty(true);
                        return TextCommandResult.Success("rack at " + p);
                    }
                case "bench":
                    {
                        if (w.Length < 6) return TextCommandResult.Error("usage: bench dx dy dz side spec [slot5..8]");
                        BlockPos p = Rel(plr, w, 1);
                        Block b = BlockOf(sapi, Shared.ArsenalIds.ModId + ":gunsmithbench-" + w[4]);
                        if (b == null) return TextCommandResult.Error("no bench block");
                        Place(sapi, b, p);
                        if (!(sapi.World.BlockAccessor.GetBlockEntity(p) is Vintagestory.GameContent.BlockEntityOpenableContainer be)) return TextCommandResult.Error("no bench entity");
                        be.Inventory[0].Itemstack = GunSpec(sapi, w[5]);
                        be.Inventory[0].MarkDirty();
                        for (int i = 6; i < w.Length && i - 1 < be.Inventory.Count; i++)
                        {
                            be.Inventory[i - 1].Itemstack = StackSpec(sapi, w[i]);
                            be.Inventory[i - 1].MarkDirty();
                        }
                        be.MarkDirty(true);
                        return TextCommandResult.Success("bench at " + p);
                    }
                case "grid":
                    {
                        IInventory grid = plr.InventoryManager.GetOwnInventory(GlobalConstants.craftingInvClassName);
                        if (grid == null) return TextCommandResult.Error("no crafting grid");
                        for (int i = 0; i < 9 && i < grid.Count; i++)
                        {
                            grid[i].Itemstack = i + 1 < w.Length ? StackSpec(sapi, w[i + 1]) : null;
                            grid[i].MarkDirty();
                        }
                        return TextCommandResult.Success("grid filled, output " + (grid.Count > 9 ? grid[9].Itemstack?.Collectible?.Code?.ToString() ?? "none" : "?")
                            + (grid.Count > 9 && MeteoricRules.IsMeteoric(grid[9].Itemstack) ? " (meteoric)" : ""));   // v053-meteoric
                    }
                case "dropat":
                    {
                        ItemStack st = StackSpec(sapi, w.Length > 1 ? w[1] : "-");
                        if (st == null) return TextCommandResult.Error("unknown item");
                        if (w.Length > 5 && int.TryParse(w[5], out int n)) st.StackSize = n;
                        var e = plr.Entity.Pos;
                        var at = new Vec3d(Math.Floor(e.X) + 0.5 + D(w, 2), Math.Floor(e.Y) + D(w, 3), Math.Floor(e.Z) + 0.5 + D(w, 4));
                        sapi.World.SpawnItemEntity(st, at, new Vec3d(0, 0, 0));
                        return TextCommandResult.Success("dropped " + w[1]);
                    }
            }
            return TextCommandResult.Error("unknown staging command " + w[0]);
        }

        private static TextCommandResult Goto(ICoreServerAPI sapi, IServerPlayer plr, string[] w)
        {
            bool abs = w.Length > 4 && w[4] == "abs";
            BlockPos sp = sapi.World.DefaultSpawnPosition.AsBlockPos;
            int x = (int)Math.Floor(D(w, 1)) + (abs ? 0 : sp.X), z = (int)Math.Floor(D(w, 2)) + (abs ? 0 : sp.Z);
            double dy = D(w, 3);
            int cs = GlobalConstants.ChunkSize;
            void Go()
            {
                int y = sapi.World.BlockAccessor.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)) + 1;
                plr.Entity.TeleportToDouble(x + 0.5, y + dy, z + 0.5);
                sapi.Logger.Notification("[ModernArsenal] AutoShot goto {0} {1} {2}", x, y + dy, z);
            }
            if (sapi.World.BlockAccessor.GetChunk(x / cs, 1, z / cs) != null) { Go(); return TextCommandResult.Success("goto " + x + "," + z); }
            sapi.WorldManager.LoadChunkColumnPriority(x / cs, z / cs, new ChunkLoadOptions { OnLoaded = Go });
            return TextCommandResult.Success("goto " + x + "," + z + " (loading)");
        }

        private static BlockPos Surface(ICoreServerAPI sapi, IServerPlayer plr, double dx, double dz)
        {
            var e = plr.Entity.Pos;
            int x = (int)Math.Floor(e.X + dx), z = (int)Math.Floor(e.Z + dz);
            int y = sapi.World.BlockAccessor.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)) + 1;
            return new BlockPos(x, y, z, e.Dimension);
        }

        private static BlockPos Rel(IServerPlayer plr, string[] w, int i)
        {
            var e = plr.Entity.Pos;
            return new BlockPos((int)Math.Floor(e.X) + (int)D(w, i), (int)Math.Floor(e.Y) + (int)D(w, i + 1), (int)Math.Floor(e.Z) + (int)D(w, i + 2), e.Dimension);
        }

        private static Block BlockOf(ICoreServerAPI sapi, string code)
        {
            if (code == "air") return sapi.World.GetBlock(0);
            Block b = sapi.World.GetBlock(new AssetLocation(code));
            return b == null || b.Id == 0 ? null : b;
        }

        private static void Place(ICoreServerAPI sapi, Block b, BlockPos p)
        {
            IBlockAccessor ba = sapi.World.BlockAccessor;
            ba.SetBlock(b.Id, p);
            if (!string.IsNullOrEmpty(b.EntityClass) && ba.GetBlockEntity(p) == null) ba.SpawnBlockEntity(b.EntityClass, p);
            ba.MarkBlockModified(p);
        }

        /// <summary>code[!met][*count[*casetier]] (a bare code is this mod's domain; v053-meteoric: !met marks a part smithed from meteoric iron), or - for nothing.</summary>
        private static ItemStack StackSpec(ICoreServerAPI sapi, string spec)
        {
            if (string.IsNullOrEmpty(spec) || spec == "-") return null;
            string[] p = spec.Split('*');
            bool met = p[0].EndsWith("!met", StringComparison.Ordinal);
            if (met) p[0] = p[0].Substring(0, p[0].Length - 4);
            var loc = new AssetLocation(p[0].IndexOf(':') >= 0 ? p[0] : ArsenalIds.ModId + ":" + p[0]);
            CollectibleObject co = (CollectibleObject)sapi.World.GetItem(loc) ?? sapi.World.GetBlock(loc);
            if (co == null || co.Id == 0) return null;
            var st = new ItemStack(co, p.Length > 1 && int.TryParse(p[1], out int n) ? n : 1);
            if (p.Length > 2 && int.TryParse(p[2], out int tier) && tier > 0) st.Attributes.SetInt(ArsenalAttr.CaseTier, tier);
            if (met) MeteoricRules.Mark(st, true);
            return st;
        }

        /// <summary>gun[@camo][+att,att] | rusted:gun | - ; a full magazine.</summary>
        private static ItemStack GunSpec(ICoreServerAPI sapi, string spec)
        {
            if (string.IsNullOrEmpty(spec) || spec == "-") return null;
            if (spec.StartsWith("rusted:", StringComparison.Ordinal)) return StackSpec(sapi, "rustedgun-" + spec.Substring(7));
            string atts = "", camo = null;
            int plus = spec.IndexOf('+');
            if (plus >= 0) { atts = spec.Substring(plus + 1); spec = spec.Substring(0, plus); }
            int at = spec.IndexOf('@');
            if (at >= 0) { camo = spec.Substring(at + 1); spec = spec.Substring(0, at); }
            Item gun = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + spec));
            if (gun == null) return null;
            var st = new ItemStack(gun);
            foreach (string a in atts.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Item att = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.AttachmentCodePrefix + a));
                AttachmentProps ap = AttachmentProps.FromCollectible(att);
                if (att != null && ap.Valid) AttachmentUtil.SetAttachment(st, ap.Slot, new ItemStack(att));
            }
            if (camo == "meteoric") MeteoricRules.Mark(st, true);   // v053-meteoric: "gun@meteoric"
            else if (camo != null) st.Attributes.SetString(ArsenalAttr.Camo, camo);
            if (FirearmProps.FromStack(st).Valid) GunStackUtil.SetAmmo(st, FirearmStats.Compute(st, sapi.World).MagSize);
            return st;
        }
    }
}
