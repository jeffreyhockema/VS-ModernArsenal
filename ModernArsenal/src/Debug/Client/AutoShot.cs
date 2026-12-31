using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Client;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// DEV ONLY: automated in-game screenshot harness. Completely inert unless the environment variable <c>MA_AUTOSHOT</c> is set to
    /// the path of a shot list JSON (see docs/DEVELOPMENT.md and tools/shapepreview/autoshot.js). Players never set it, so for them
    /// this mod system does not load at all (ShouldLoad returns false on both sides).
    ///
    /// Server half (singleplayer, same process): the <c>/mashot</c> command builds the test scenes, teleports the player, puts a
    /// configured gun into the active hotbar slot, fills the hotbar and drops a gun on the ground. Client half:
    /// <see cref="AutoShotRunner"/> runs the shot list (camera pose, state overrides through VmDebug, captures) and quits the game.
    /// </summary>
    public class AutoShotSystem : ModSystem
    {
        public const string EnvVar = "MA_AUTOSHOT";
        // review-2026-12: read once per process (the variable cannot change while the game runs; Active is checked per shot on both sides)
        public static readonly string ShotListPath = Environment.GetEnvironmentVariable(EnvVar);
        public static readonly bool Active = !string.IsNullOrEmpty(ShotListPath);

        private AutoShotRunner runner;

        public override bool ShouldLoad(EnumAppSide forSide) => Active;
        public override double ExecuteOrder() => 1.0;

        public override void StartServerSide(ICoreServerAPI sapi)
        {
            sapi.Logger.Notification("[ModernArsenal] AutoShot harness active (MA_AUTOSHOT set): registering /mashot (dev only).");
            new AutoShotServer(sapi).Register();
        }

        public override void StartClientSide(ICoreClientAPI capi)
        {
            capi.Logger.Notification("[ModernArsenal] AutoShot harness active, shot list: {0}", ShotListPath);
            runner = new AutoShotRunner(capi, ShotListPath);
        }

        public override void Dispose()
        {
            runner?.Dispose();
            runner = null;
        }
    }

    /// <summary>Server side of the harness: scenes, gun giving, hotbar, ground drops. Only registered when MA_AUTOSHOT is set.</summary>
    internal class AutoShotServer
    {
        private readonly ICoreServerAPI sapi;
        private readonly HashSet<string> built = new HashSet<string>();
        private readonly Dictionary<string, int> builtY = new Dictionary<string, int>();   // v053-54r

        /// <summary>Commands from the client runner (same process). Executed on the server thread by a tick listener, no chat involved
        /// (so nothing shows up in the HUD). Lines starting with /mashot go to this class, anything else (e.g. /time, /weather) is run
        /// as the player through the normal command API.</summary>
        public static readonly ConcurrentQueue<string> Queue = new ConcurrentQueue<string>();
        private static int done;
        public static int Done => Volatile.Read(ref done);
        public static volatile string LastResult = "";
        /// <summary>World position marked by the last placeground / groundspawn (the runner's "aimMark" looks at it).</summary>
        public static Vec3d LastMark;

        public AutoShotServer(ICoreServerAPI sapi) { this.sapi = sapi; }

        private void Pump(float dt)
        {
            while (Queue.TryDequeue(out string line))
            {
                string res;
                try
                {
                    IServerPlayer plr = sapi.World.AllOnlinePlayers.Length > 0 ? sapi.World.AllOnlinePlayers[0] as IServerPlayer : null;
                    if (plr == null) res = "no player";
                    else if (line.StartsWith("/mashot ", StringComparison.Ordinal)) res = Handle(plr, line.Substring(8).Trim()).StatusMessage;
                    else
                    {
                        string r = "(async)";
                        sapi.ChatCommands.ExecuteUnparsed(line, new TextCommandCallingArgs
                        {
                            Caller = new Caller { Player = plr, FromChatGroupId = Vintagestory.API.Config.GlobalConstants.GeneralChatGroup },
                        }, tr => r = tr?.Status + ": " + tr?.StatusMessage);
                        res = r;
                    }
                }
                catch (Exception e) { res = "error: " + e.Message; }
                LastResult = line + " -> " + res;
                Interlocked.Increment(ref done);
            }
        }

        public void Register()
        {
            sapi.Event.RegisterGameTickListener(Pump, 50);
            sapi.ChatCommands.Create("mashot")
                .WithDescription("Modern Arsenal dev screenshot harness (only with MA_AUTOSHOT)")
                .RequiresPrivilege(Privilege.gamemode)
                .RequiresPlayer()
                .WithArgs(sapi.ChatCommands.Parsers.OptionalAll("args"))
                .HandleWith(args =>
                {
                    try { return Handle(args.Caller.Player as IServerPlayer, (args[0] as string ?? "").Trim()); }
                    catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] /mashot failed: {0}", e); return TextCommandResult.Error(e.Message); }
                });
        }

        private TextCommandResult Handle(IServerPlayer plr, string line)
        {
            string[] w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (plr == null || w.Length == 0) return TextCommandResult.Error("usage: /mashot scene|give|hotbar|drop|clear ...");
            switch (w[0])
            {
                case "scene": return Scene(plr, w.Length > 1 ? w[1] : "day");
                case "give":
                    // give <gunid> <ammo|-1> [att,att] [slot] [camo]
                    {
                        string id = w.Length > 1 ? w[1] : "m4a1";
                        int ammo = w.Length > 2 && int.TryParse(w[2], out int a) ? a : -1;
                        string atts = w.Length > 3 && w[3] != "-" ? w[3] : "";
                        int slot = w.Length > 4 && int.TryParse(w[4], out int s) ? s : plr.InventoryManager.ActiveHotbarSlotNumber;
                        ItemStack st = MakeGun(id, ammo, atts);
                        if (st == null) return TextCommandResult.Error("unknown gun " + id);
                        if (w.Length > 5 && w[5] != "-")   // camo finish (showcase); v053-meteoric: "meteoric" marks the gun as built from meteoric parts, "meteoric,<finish>" both
                            foreach (string fin in w[5].Split(','))
                                if (fin == "meteoric") MeteoricRules.Mark(st, true); else st.Attributes.SetString(ArsenalAttr.Camo, fin);
                        if (w.Length > 6 && w[6] != "-") GunStackUtil.SetLoadedType(st, w[6]);   // ammo type in the chamber (W4: slug tests), shot list key "ammoType"
                        if (w.Length > 7 && float.TryParse(w[7], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float durFrac))   // v06r-config: remaining durability 0..1 (worn-gun HUD glyph shots)
                            st.Attributes.SetInt("durability", Math.Max(1, (int)(st.Collectible.GetMaxDurability(st) * durFrac)));
                        ItemSlot hs = plr.InventoryManager.GetHotbarInventory()[slot];
                        hs.Itemstack = st;
                        hs.MarkDirty();
                        return TextCommandResult.Success("given " + id);
                    }
                case "item":
                    // item <code> [slot]: any item/block (reference shots with vanilla items, e.g. game:axe-felling-iron)
                    {
                        var loc = new AssetLocation(w.Length > 1 ? w[1] : "game:axe-felling-iron");
                        CollectibleObject co = (CollectibleObject)sapi.World.GetItem(loc) ?? sapi.World.GetBlock(loc);
                        if (co == null || co.Id == 0) return TextCommandResult.Error("unknown item " + loc);
                        int slot = w.Length > 2 && int.TryParse(w[2], out int s2) ? s2 : plr.InventoryManager.ActiveHotbarSlotNumber;
                        ItemSlot hs = plr.InventoryManager.GetHotbarInventory()[slot];
                        hs.Itemstack = new ItemStack(co);
                        hs.MarkDirty();
                        return TextCommandResult.Success("given " + loc);
                    }
                case "wear":
                    // wear <dressTypeIndex> <code|none>: puts clothing into the character inventory (first-person arms outfit shots)
                    {
                        IInventory cinv = plr.InventoryManager.GetOwnInventory(Vintagestory.API.Config.GlobalConstants.characterInvClassName);
                        // the slot is an index or a dress type name (UpperBody, UpperBodyOver, Hand, LowerBody, Foot, ...)
                        int ci = -1;
                        if (w.Length >= 3 && !int.TryParse(w[1], out ci) && Enum.TryParse(w[1], true, out EnumCharacterDressType dt)) ci = (int)dt;
                        if (cinv == null || w.Length < 3 || ci < 0 || ci >= cinv.Count) return TextCommandResult.Error("usage: wear <slot|DressType> <code|none>");
                        Item wi = w[2] == "none" ? null : sapi.World.GetItem(new AssetLocation(w[2]));
                        if (w[2] != "none" && wi == null) return TextCommandResult.Error("unknown item " + w[2]);
                        cinv[ci].Itemstack = wi == null ? null : new ItemStack(wi);
                        cinv[ci].MarkDirty();
                        return TextCommandResult.Success("wearing " + w[2]);
                    }
                case "skin":
                    // skin <skinN>: the character's base skin colour (vanilla character customisation)
                    {
                        var tree = plr.Entity.WatchedAttributes.GetTreeAttribute("skinConfig")?.GetTreeAttribute("appliedParts");
                        if (tree == null || w.Length < 2) return TextCommandResult.Error("no skin config");
                        tree.SetString("baseskin", w[1]);
                        plr.Entity.WatchedAttributes.MarkPathDirty("skinConfig");
                        return TextCommandResult.Success("skin " + w[1]);
                    }
                case "jam":
                    // jam [0|1]: jams (default) or clears the held gun (HUD jam cue screenshots)
                    {
                        ItemSlot js = plr.InventoryManager.ActiveHotbarSlot;
                        if (js?.Itemstack == null) return TextCommandResult.Error("no held item");
                        GunStackUtil.SetJammed(js.Itemstack, !(w.Length > 1 && w[1] == "0"));
                        js.MarkDirty();
                        return TextCommandResult.Success("jam set");
                    }
                case "hotbar":
                    {
                        var inv = plr.InventoryManager.GetHotbarInventory();
                        for (int i = 0; i < 10 && i < inv.Count; i++)
                        {
                            ItemStack st = i + 1 < w.Length ? (MakeGun(w[i + 1], -1, "") ?? MakeItem(w[i + 1])) : null;   // a gun id, or any item/block code (gun parts etc.)
                            inv[i].Itemstack = st;
                            inv[i].MarkDirty();
                        }
                        return TextCommandResult.Success("hotbar filled");
                    }
                case "drop":
                    {
                        ItemStack st = MakeGun(w.Length > 1 ? w[1] : "m4a1", -1, w.Length > 2 ? w[2] : "") ?? MakeItem(w.Length > 1 ? w[1] : "");
                        if (st == null) return TextCommandResult.Error("unknown gun");
                        EntityPos p = plr.Entity.Pos;
                        double yaw = p.Yaw;
                        double dist = w.Length > 3 && double.TryParse(w[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : 1.6;
                        var at = new Vec3d(p.X + Math.Sin(yaw) * dist, p.Y + 0.3, p.Z + Math.Cos(yaw) * dist);
                        sapi.World.SpawnItemEntity(st, at, new Vec3d(0, 0, 0));
                        return TextCommandResult.Success("dropped");
                    }
                case "stack":
                    // stack <code> <count> [slot] [casetier]: a stack with a count and the reloaded-round case tier (0.5 handloading screenshots)
                    {
                        // v0.700: Simple Ammo is the default, so a per-caliber round, case or primer becomes the one this world uses; "=code" gives exactly that item
                        string code = w.Length > 1 ? w[1] : "modernarsenal:ammo-556";
                        bool exact = code.StartsWith("=", StringComparison.Ordinal);
                        if (exact) code = code.Substring(1);
                        else if (Shared.SimpleAmmoRules.Current?.Enabled == true) code = Shared.SimpleAmmoRules.Current.ConvertCode(code);
                        var loc = new AssetLocation(code);
                        CollectibleObject co = (CollectibleObject)sapi.World.GetItem(loc) ?? sapi.World.GetBlock(loc);
                        if (co == null || co.Id == 0) return TextCommandResult.Error("unknown item " + loc);
                        int n = w.Length > 2 && int.TryParse(w[2], out int cnt) ? cnt : 1;
                        int slot = w.Length > 3 && int.TryParse(w[3], out int s3) ? s3 : plr.InventoryManager.ActiveHotbarSlotNumber;
                        int tier = w.Length > 4 && int.TryParse(w[4], out int t4) ? t4 : 0;
                        var st = new ItemStack(co, n);
                        if (tier > 0) st.Attributes.SetInt(ArsenalAttr.CaseTier, tier);
                        ItemSlot hs = plr.InventoryManager.GetHotbarInventory()[slot];
                        hs.Itemstack = st;
                        hs.MarkDirty();
                        return TextCommandResult.Success("stack " + loc + " x" + n);
                    }
                case "tier":
                    // tier <n>: sets the case wear tier of the rounds in the held gun
                    {
                        ItemSlot hs = plr.InventoryManager.ActiveHotbarSlot;
                        if (hs?.Itemstack == null) return TextCommandResult.Error("no held item");
                        GunStackUtil.SetLoadedTier(hs.Itemstack, w.Length > 1 && int.TryParse(w[1], out int t) ? t : 0);
                        hs.MarkDirty();
                        return TextCommandResult.Success("loaded tier " + GunStackUtil.GetLoadedTier(hs.Itemstack));
                    }
                case "clear":
                    {
                        int n = 0;
                        foreach (Entity e in sapi.World.GetEntitiesAround(plr.Entity.Pos.XYZ, 12, 6, e => e is EntityItem))
                        {
                            e.Die(EnumDespawnReason.Removed);
                            n++;
                        }
                        return TextCommandResult.Success("cleared " + n);
                    }
                case "count":
                    // count <code prefix>: items in the player's own hotbar + bags (handloading: recovered cases), e.g. count modernarsenal:casing-
                    {
                        string pre = w.Length > 1 ? w[1] : "modernarsenal:casing-";
                        var per = new System.Collections.Generic.SortedDictionary<string, int>();
                        var parts = new System.Collections.Generic.List<string>();
                        foreach (string cls in new[] { Vintagestory.API.Config.GlobalConstants.hotBarInvClassName, Vintagestory.API.Config.GlobalConstants.backpackInvClassName })
                        {
                            IInventory inv = plr.InventoryManager.GetOwnInventory(cls);
                            if (inv == null) continue;
                            foreach (ItemSlot sl in inv)
                            {
                                string c = sl?.Itemstack?.Collectible?.Code?.ToString();
                                if (c == null || !c.StartsWith(pre, StringComparison.Ordinal)) continue;
                                per.TryGetValue(cls + ":" + c, out int had);
                                per[cls + ":" + c] = had + sl.Itemstack.StackSize;
                            }
                        }
                        int ground = 0, stacks = 0;
                        double sx = 0, sz = 0;
                        foreach (Entity e in sapi.World.GetEntitiesAround(plr.Entity.Pos.XYZ, 8, 4, e => e is EntityItem ei && (ei.Itemstack?.Collectible?.Code?.ToString() ?? "").StartsWith(pre, StringComparison.Ordinal)))
                        {
                            ground += ((EntityItem)e).Itemstack.StackSize;
                            stacks++; sx += e.Pos.X - plr.Entity.Pos.X; sz += e.Pos.Z - plr.Entity.Pos.Z;
                        }
                        if (stacks > 0) parts.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "ground stacks {0}, mean offset dx {1:0.0} dz {2:0.0}, player yaw {3:0}", stacks, sx / stacks, sz / stacks, plr.Entity.Pos.Yaw * 180 / Math.PI));

                        foreach (var kv in per) parts.Add(kv.Key + "=" + kv.Value);
                        return TextCommandResult.Success("count " + pre + ": " + (parts.Count > 0 ? string.Join(", ", parts) : "none") + "; on the ground " + ground);
                    }
                case "spawn": return Spawn(plr, w);
                case "throw": return ThrowCmd(plr, w);
                case "setblock": return SetBlockCmd(plr, w);
                case "fill": return FillCmd(plr, w);
                case "blast": return BlastCmd(plr, w);
                case "kill": return KillCmd(plr, w);
                case "peace":
                    // peace [radius=90]: removes every living creature near the player (moddb survival shots: wolves and bears killed the camera)
                    {
                        double rad = w.Length > 1 ? F(w[1], 90f) : 90.0;
                        int np = 0;
                        foreach (Entity e in sapi.World.GetEntitiesAround(plr.Entity.Pos.XYZ, (float)rad, (float)rad, e => e is EntityAgent && !(e is EntityPlayer)))
                        { e.Die(EnumDespawnReason.Removed); np++; }
                        return TextCommandResult.Success("peace: removed " + np);
                    }
                case "turn": return TurnCmd(plr, w);
                case "place": return PlaceCmd(plr, w);
                case "range": case "rangeview": case "zero": case "trail": return AutoShotBallistics.Handle(sapi, plr, w);   // v0.5 ballistics scenes
                case "goto": case "groundfill": case "invset": case "placeground": case "groundspawn": case "placeblock": case "lean": case "floorgun": case "rack": case "bench": case "grid": case "dropat": case "fly": return AutoShotStaging.Handle(sapi, plr, w);
                case "underfire": return AutoShotUnderFire.Handle(sapi, plr, w);   // v052-underfire: a scripted shooter's bullet striking a block near the player
                case "gl": return AutoShotVisual.Handle(sapi, plr, w);   // v06-visual: M203 GL mode + loaded round
                case "gore":
                    if (w.Length > 1 && w[1] == "clear") return GoreClear(plr);
                    return TextCommandResult.Error("usage: /mashot gore clear");
            }
            return TextCommandResult.Error("unknown /mashot subcommand " + w[0]);
        }

        // ------------------------------------------------------------------ gore / target test helpers (milestone 0)
        private readonly List<long> spawnedIds = new List<long>();
        private static float F(string s, float d) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : d;

        /// <summary>/mashot spawn &lt;entityCode&gt; [dist=6] [inert|passive|normal] [lateral=0] [adult|...ignored]: the creature stands dist blocks ahead
        /// of the player (horizontal look direction), at the player's feet level, facing the player. Default mode inert (stands still).</summary>
        private TextCommandResult Spawn(IServerPlayer plr, string[] w)
        {
            if (w.Length < 2) return TextCommandResult.Error("usage: /mashot spawn <entityCode> [dist] [inert|passive|normal] [lateral]");
            EntityProperties type = sapi.World.GetEntityType(new AssetLocation(w[1]));
            if (type == null) return TextCommandResult.Error("unknown entity " + w[1]);
            double dist = w.Length > 2 ? F(w[2], 6f) : 6.0;
            string mode = w.Length > 3 ? w[3] : "inert";
            double lateral = w.Length > 4 ? F(w[4], 0f) : 0.0;
            Entity player = plr.Entity;
            double yaw = player.Pos.Yaw;
            double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            double x = player.Pos.X + fx * dist - fz * lateral;
            double z = player.Pos.Z + fz * dist + fx * lateral;
            Entity e = sapi.World.ClassRegistry.CreateEntity(type);
            e.Pos.Dimension = player.Pos.Dimension;
            e.Pos.SetPos(x, player.Pos.Y, z);
            e.Pos.Yaw = (float)Math.Atan2(player.Pos.X - x, player.Pos.Z - z);
            int m = mode == "passive" ? CreatureMode.Passive : mode == "normal" ? CreatureMode.Normal : CreatureMode.Inert;
            // the test menu's CreatureModes picks marked entities up when they spawn (inert = every AI task vetoed)
            CreatureModes.Mark(e, m, plr.PlayerUID);
            PrepareForeignDirector(e, plr.Entity);
            sapi.World.SpawnEntity(e);
            spawnedIds.Add(e.EntityId);
            return TextCommandResult.Success("spawned " + e.Code + " #" + e.EntityId + " at " + x.ToString("0.0") + "," + player.Pos.Y.ToString("0.0") + "," + z.ToString("0.0") + " mode " + CreatureModes.ModeName(m));
        }

        /// <summary>
        /// v0.600 fix pass (dev only): /mashot throw &lt;grenadeEntity&gt; [speed=0.25] [upDeg=20] [fuse=6] [dist=1] [height=1.4] [lateral=0]: a thrown grenade
        /// as MAItemGrenade.Throw launches it (motion in blocks per 1/60 s), from a point ahead of the player, with a fuse long enough to
        /// capture it in flight, rolling and at rest. Throws along the player's yaw (lateral shifts the start sideways).
        /// </summary>
        private TextCommandResult ThrowCmd(IServerPlayer plr, string[] w)
        {
            if (w.Length < 2) return TextCommandResult.Error("usage: /mashot throw <entityCode> [speed] [upDeg] [fuse] [dist] [height] [lateral]");
            EntityProperties type = sapi.World.GetEntityType(new AssetLocation(w[1]));
            if (type == null) return TextCommandResult.Error("unknown entity " + w[1]);
            double speed = w.Length > 2 ? F(w[2], 0.25f) : 0.25, up = (w.Length > 3 ? F(w[3], 20f) : 20f) * Math.PI / 180;
            float fuse = w.Length > 4 ? F(w[4], 6f) : 6f;
            double dist = w.Length > 5 ? F(w[5], 1f) : 1, height = w.Length > 6 ? F(w[6], 1.4f) : 1.4, lateral = w.Length > 7 ? F(w[7], 0f) : 0;
            Entity player = plr.Entity;
            double yaw = player.Pos.Yaw, fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            Entity e = sapi.World.ClassRegistry.CreateEntity(type);
            if (e is ModernArsenal.Explosives.MAEntityGrenade g) g.Fuse = fuse;
            e.Pos.SetPosWithDimension(new Vec3d(player.Pos.X + fx * dist - fz * lateral, player.Pos.InternalY + height, player.Pos.Z + fz * dist + fx * lateral));
            e.Pos.Motion.Set(fx * speed * Math.Cos(up), speed * Math.Sin(up), fz * speed * Math.Cos(up));
            e.Pos.Yaw = (float)yaw;
            e.World = sapi.World;
            sapi.World.SpawnPriorityEntity(e);
            spawnedIds.Add(e.EntityId);
            return TextCommandResult.Success("thrown " + e.Code + " #" + e.EntityId);
        }

        /// <summary>
        /// v0.5 hitbox (dev only): the Backrooms mod despawns its creatures at once unless its entity director prepared them
        /// (EntityBehaviorMenace.Prepare, as its own harvesttest command does). Called by reflection, only for backrooms: codes.
        /// </summary>
        private void PrepareForeignDirector(Entity e, Entity target)
        {
            if (e?.Code?.Domain != "backrooms") return;
            try
            {
                Type t = null;
                foreach (System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    if ((t = a.GetType("Backrooms.Entities.EntityBehaviorMenace", false)) != null) break;
                System.Reflection.MethodInfo prep = t?.GetMethod("Prepare", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (prep == null) return;
                System.Reflection.ParameterInfo[] ps = prep.GetParameters();
                var args = new object[ps.Length];
                args[0] = e; args[1] = target;
                args[2] = Enum.Parse(ps[2].ParameterType, "Ambient");
                args[3] = true;
                args[4] = sapi.World.ElapsedMilliseconds;
                for (int i = 5; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
                prep.Invoke(null, args);
            }
            catch (Exception ex) { sapi.Logger.Notification("[ModernArsenal] AutoShot: Backrooms director prepare failed: " + ex.Message); }
        }

        /// <summary>/mashot setblock &lt;code|air&gt; dx dy dz: relative to the player's block position (world axes, not the look direction).</summary>
        private TextCommandResult SetBlockCmd(IServerPlayer plr, string[] w)
        {
            if (w.Length < 5) return TextCommandResult.Error("usage: /mashot setblock <code> <dx> <dy> <dz>");
            Block b = w[1] == "air" ? sapi.World.GetBlock(0) : sapi.World.GetBlock(new AssetLocation(w[1]));
            if (b == null || (b.Id == 0 && w[1] != "air")) return TextCommandResult.Error("unknown block " + w[1]);
            var p = new BlockPos((int)Math.Floor(plr.Entity.Pos.X) + (int)F(w[2], 0), (int)Math.Floor(plr.Entity.Pos.Y) + (int)F(w[3], 0), (int)Math.Floor(plr.Entity.Pos.Z) + (int)F(w[4], 0), plr.Entity.Pos.Dimension);
            sapi.World.BlockAccessor.SetBlock(b.Id, p);
            sapi.World.BlockAccessor.MarkBlockModified(p);
            return TextCommandResult.Success("set " + w[1] + " at " + p);
        }

        /// <summary>/mashot fill &lt;code|air&gt; dx1 dy1 dz1 dx2 dy2 dz2 (offsets from the player's block, world axes).</summary>
        private TextCommandResult FillCmd(IServerPlayer plr, string[] w)
        {
            if (w.Length < 8) return TextCommandResult.Error("usage: /mashot fill <code> dx1 dy1 dz1 dx2 dy2 dz2");
            Block b = w[1] == "air" ? sapi.World.GetBlock(0) : sapi.World.GetBlock(new AssetLocation(w[1]));
            if (b == null || (b.Id == 0 && w[1] != "air")) return TextCommandResult.Error("unknown block " + w[1]);
            int px = (int)Math.Floor(plr.Entity.Pos.X), py = (int)Math.Floor(plr.Entity.Pos.Y), pz = (int)Math.Floor(plr.Entity.Pos.Z);
            int x1 = (int)F(w[2], 0), y1 = (int)F(w[3], 0), z1 = (int)F(w[4], 0), x2 = (int)F(w[5], 0), y2 = (int)F(w[6], 0), z2 = (int)F(w[7], 0);
            var p = new BlockPos(0, 0, 0, plr.Entity.Pos.Dimension);
            int n = 0;
            for (int x = Math.Min(x1, x2); x <= Math.Max(x1, x2); x++)
                for (int y = Math.Min(y1, y2); y <= Math.Max(y1, y2); y++)
                    for (int z = Math.Min(z1, z2); z <= Math.Max(z1, z2); z++)
                    { p.Set(px + x, py + y, pz + z); sapi.World.BlockAccessor.SetBlock(b.Id, p); n++; }
            sapi.World.BlockAccessor.Commit();
            return TextCommandResult.Success("filled " + n);
        }

        /// <summary>/mashot blast &lt;destructionRadius&gt; dx dy dz: an explosion (no entity damage) at an offset from the player, caused by the player.</summary>
        private TextCommandResult BlastCmd(IServerPlayer plr, string[] w)
        {
            if (w.Length < 5) return TextCommandResult.Error("usage: /mashot blast <power> dx dy dz");
            var at = new Vec3d(plr.Entity.Pos.X + F(w[2], 0), plr.Entity.Pos.Y + F(w[3], 0), plr.Entity.Pos.Z + F(w[4], 0));
            Explosives.Explosion.Do(sapi.World, at, 0f, 0f, F(w[1], 2f), plr.Entity);
            return TextCommandResult.Success("blast at " + at);
        }

        private Entity LastSpawned()
        {
            for (int i = spawnedIds.Count - 1; i >= 0; i--)
                if (sapi.World.LoadedEntities.TryGetValue(spawnedIds[i], out Entity e) && e.State != EnumEntityState.Despawned) return e;
            return null;
        }

        /// <summary>/mashot turn &lt;deg&gt;: turns the last spawned creature by deg degrees (gore v0.4: shoot / view it from every side).</summary>
        private TextCommandResult TurnCmd(IServerPlayer plr, string[] w)
        {
            Entity e = LastSpawned();
            if (e == null) return TextCommandResult.Error("nothing spawned");
            // "turn abs <deg>": absolute yaw (v0.5 hitbox shots; inert creatures still drift after spawning)
            bool abs = w.Length > 2 && w[1] == "abs";
            float deg = abs ? F(w[2], 0f) : w.Length > 1 ? F(w[1], 90f) : 90f;
            e.Pos.Yaw = GameMath.Mod((abs ? 0f : e.Pos.Yaw) + deg * GameMath.DEG2RAD, GameMath.TWOPI);
            if (e is EntityAgent ag) ag.BodyYaw = e.Pos.Yaw;
            return TextCommandResult.Success("turned " + e.Code + " to yaw " + e.Pos.Yaw.ToString("0.00"));
        }

        /// <summary>/mashot place &lt;dist&gt; [lateral]: moves the last spawned creature dist blocks ahead of the player (keeps its yaw).</summary>
        private TextCommandResult PlaceCmd(IServerPlayer plr, string[] w)
        {
            Entity e = LastSpawned();
            if (e == null) return TextCommandResult.Error("nothing spawned");
            double dist = w.Length > 1 ? F(w[1], 2f) : 2.0, lateral = w.Length > 2 ? F(w[2], 0f) : 0.0;
            Entity player = plr.Entity;
            double fx = Math.Sin(player.Pos.Yaw), fz = Math.Cos(player.Pos.Yaw);
            e.TeleportToDouble(player.Pos.X + fx * dist - fz * lateral, e.Pos.Y, player.Pos.Z + fz * dist + fx * lateral);
            return TextCommandResult.Success("placed " + e.Code + " " + dist.ToString("0.0") + " ahead");
        }

        /// <summary>/mashot kill [dist=6]: kills the creature nearest to the point dist blocks ahead (corpse tests).</summary>
        private TextCommandResult KillCmd(IServerPlayer plr, string[] w)
        {
            double dist = w.Length > 1 ? F(w[1], 6f) : 6.0;
            Entity player = plr.Entity;
            var at = new Vec3d(player.Pos.X + Math.Sin(player.Pos.Yaw) * dist, player.Pos.Y + 0.5, player.Pos.Z + Math.Cos(player.Pos.Yaw) * dist);
            Entity best = null;
            double bd = double.MaxValue;
            foreach (Entity e in sapi.World.GetEntitiesAround(at, 4, 4, e => e is EntityAgent && !(e is EntityPlayer) && e.Alive))
            {
                double d = e.Pos.DistanceTo(at);
                if (d < bd) { bd = d; best = e; }
            }
            if (best == null) return TextCommandResult.Error("nothing to kill");
            best.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Unknown, Type = EnumDamageType.Injury }, 99999f);
            return TextCommandResult.Success("killed " + best.Code + " alive=" + best.Alive);
        }

        /// <summary>/mashot gore clear: despawns the creatures this harness spawned, every gib entity and gore-wounded entity near the
        /// player and clears the wounds. (The client runner also clears the client decals when it sees this command.)</summary>
        private TextCommandResult GoreClear(IServerPlayer plr)
        {
            int n = 0;
            foreach (long id in spawnedIds)
                if (sapi.World.LoadedEntities.TryGetValue(id, out Entity e)) { e.Die(EnumDespawnReason.Removed); n++; }
            spawnedIds.Clear();
            foreach (Entity e in sapi.World.GetEntitiesAround(plr.Entity.Pos.XYZ, 120, 60, e => !(e is EntityPlayer)))
            {
                if (e.Attributes != null && e.Attributes.GetBool(TestMenuIds.AttrSpawned)) { e.Die(EnumDespawnReason.Removed); n++; }   // creatures of earlier runs persist in the world
                else if (e.Code != null && e.Code.Path == "gib") { e.Die(EnumDespawnReason.Removed); n++; }
                else if (e.WatchedAttributes.HasAttribute(Gore.Shared.GoreIds.AttrWounds)) { e.WatchedAttributes.RemoveAttribute(Gore.Shared.GoreIds.AttrWounds); e.WatchedAttributes.MarkPathDirty(Gore.Shared.GoreIds.AttrWounds); }
            }
            return TextCommandResult.Success("gore cleared (" + n + " entities removed)");
        }

        /// <summary>Any item or block by code (a bare code means this mod's domain); null when unknown.</summary>
        private ItemStack MakeItem(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            var loc = new AssetLocation(code.IndexOf(':') >= 0 ? code : ArsenalIds.ModId + ":" + code);
            CollectibleObject co = (CollectibleObject)sapi.World.GetItem(loc) ?? sapi.World.GetBlock(loc);
            return co == null || co.Id == 0 ? null : new ItemStack(co);
        }

        private ItemStack MakeGun(string id, int ammo, string atts)
        {
            Item gun = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + id));
            if (gun == null) return null;
            var st = new ItemStack(gun);
            FirearmProps props = FirearmProps.FromStack(st);
            foreach (string a in atts.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Item att = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.AttachmentCodePrefix + a));
                AttachmentProps ap = AttachmentProps.FromCollectible(att);
                if (att == null || !ap.Valid) continue;
                AttachmentUtil.SetAttachment(st, ap.Slot, new ItemStack(att));
            }
            if (props.Valid)
            {
                int mag = FirearmStats.Compute(st, sapi.World).MagSize;
                GunStackUtil.SetAmmo(st, ammo < 0 ? mag : Math.Min(ammo, mag));
            }
            return st;
        }

        // ------------------------------------------------------------------ scenes
        // Anchor = world spawn at the surface. Each scene sits at its own offset so they never overlap; every scene is built once.
        //   day / dusk / night : open field at the anchor (time is set by the client with /time).
        //   wall               : a light chalk wall 19 x 9 blocks, 12 blocks north of the camera (neutral backdrop, out of reach).
        //   cave               : a closed 11 x 6 x 13 granite room, lit by one torch on the far wall (+ a lantern behind the player off).
        //   shade              : the wall scene with a roof over the player (sky light blocked, ambient only).
        private TextCommandResult Scene(IServerPlayer plr, string name)
        {
            BlockPos sp = sapi.World.DefaultSpawnPosition.AsBlockPos;
            int ax = sp.X, az = sp.Z;
            int ay = sapi.World.BlockAccessor.GetRainMapHeightAt(ax, az) + 1;
            int ox = 0, oz = 0;
            switch (name)
            {
                case "wall": oz = 40; break;
                case "shade": oz = 80; break;
                case "cave": ox = 40; break;
            }
            int x = ax + ox, z = az + oz;
            int y = sapi.World.BlockAccessor.GetRainMapHeightAt(x, z) + 1;
            // v053-54r: a scene's floor height is kept from its first build (the cave's roof raised the rain map height, so a second
            // "scene cave" in one run put the player on top of the cave)
            if (builtY.TryGetValue(name, out int y0)) y = y0;
            if (built.Add(name)) { Build(name, x, y, z); builtY[name] = y; }
            // Never show the player's account name in screenshots (third-person shots, gallery).
            var tag = plr.Entity.GetBehavior<Vintagestory.GameContent.EntityBehaviorNameTag>();
            if (tag != null)
            {
                tag.ShowOnlyWhenTargeted = true;
                tag.RenderRange = 0;
                plr.Entity.WatchedAttributes.MarkPathDirty("nametag");
            }
            plr.Entity.TeleportToDouble(x + 0.5, y, z + 0.5);
            return TextCommandResult.Success("scene " + name + " at " + x + "," + y + "," + z);
        }

        private Block First(params string[] codes)
        {
            foreach (string c in codes)
            {
                Block b = sapi.World.GetBlock(new AssetLocation(c));
                if (b != null && b.Id != 0) return b;
            }
            return null;
        }

        private void Build(string name, int x, int y, int z)
        {
            IBlockAccessor ba = sapi.World.BlockAccessor;
            Block air = sapi.World.GetBlock(0);
            Block chalk = First("game:rock-chalk", "game:rock-limestone", "game:rock-andesite");
            Block granite = First("game:rock-granite", "game:rock-andesite");
            Block floor = First("game:rock-granite", "game:rock-andesite");
            Block torch = First("game:torch-basic-lit-up");
            Block lantern = First("game:paperlantern-on");
            var pos = new BlockPos(0, 0, 0, 0);
            void Set(Block b, int bx, int by, int bz) { if (b == null) return; pos.Set(bx, by, bz); ba.SetBlock(b.Id, pos); }

            if (name == "wall" || name == "shade")
            {
                // backdrop: 13 wide, 8 tall, 5 blocks north (-Z) of the camera block
                for (int dx = -9; dx <= 9; dx++)
                    for (int dy = 0; dy < 9; dy++)
                        Set(chalk, x + dx, y + dy, z - 12);
                if (name == "shade")
                {
                    for (int dx = -9; dx <= 9; dx++)
                        for (int dz = -12; dz <= 4; dz++)
                            Set(granite, x + dx, y + 5, z + dz);
                }
            }
            else if (name == "cave")
            {
                // closed room: inside x-5..5, y 0..4, z-8..4 (camera at 0,0,0 facing -Z)
                for (int dx = -6; dx <= 6; dx++)
                    for (int dy = -1; dy <= 5; dy++)
                        for (int dz = -9; dz <= 5; dz++)
                        {
                            bool shell = dx == -6 || dx == 6 || dy == -1 || dy == 5 || dz == -9 || dz == 5;
                            Set(shell ? (dy == -1 ? floor : granite) : air, x + dx, y + dy, z + dz);
                        }
                Set(torch, x + 2, y, z - 6);   // a torch standing on the floor ahead and to the right
                Set(lantern, x - 5, y + 4, z + 4);
            }
            ba.Commit();
        }
    }
}
