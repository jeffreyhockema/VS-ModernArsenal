using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using ModernArsenal.Firearms;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug
{
    /// <summary>
    /// SERVER side of the test menu. Every action arrives as a <see cref="TestMenuActionPacket"/>; the handler re-checks the
    /// <c>gamemode</c> privilege (same as <c>/arsenal kit</c> and vanilla <c>/giveitem</c>), clamps every parameter and only accepts
    /// item codes and creature codes from server-side whitelists. The reply carries the player's toggle state and one feedback line.
    /// All state is per server instance.
    /// </summary>
    public sealed class TestMenuServer : IDisposable
    {
        private const int MaxItemStacks = 16;
        private const int MaxCreatures = 10;
        private const double MinDistance = 2, MaxDistance = 60;
        private const int MaxMaxAmmoStacks = 16;
        private const int ClearRadiusMax = 512;
        private const int MaxSpawnedTotal = 200;

        private readonly ICoreServerAPI sapi;
        private readonly IServerNetworkChannel channel;
        private readonly CreatureModes modes;
        private HashSet<string> creatureWhitelist;
        /// <summary>God mode: the health-behaviour damage hook installed per player entity.</summary>
        private readonly Dictionary<string, GodHook> godHooks = new Dictionary<string, GodHook>();

        private sealed class GodHook
        {
            public EntityBehaviorHealth Health;
            public OnDamagedDelegate Delegate;
        }

        public TestMenuServer(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            channel = sapi.Network.GetChannel(TestMenuIds.Channel);
            channel.SetMessageHandler<TestMenuActionPacket>(OnAction);
            modes = new CreatureModes(sapi);
            sapi.Event.PlayerNowPlaying += OnPlayerJoin;
            sapi.Event.PlayerDisconnect += OnPlayerLeave;
            sapi.Event.PlayerRespawn += OnPlayerRespawn;
            sapi.Event.PlayerSwitchGameMode += OnGameModeSwitch;
        }

        private static string LFor(IServerPlayer p, string key, params object[] args) =>
            Lang.GetL(p.LanguageCode ?? Lang.CurrentLocale, ArsenalIds.ModId + ":" + key, args);

        // ---------------------------------------------------------------- packet

        private void OnAction(IServerPlayer from, TestMenuActionPacket p)
        {
            if (from?.Entity == null || p == null) return;
            string why = TestMenuGate.Check(from, Config.ArsenalConfig.Current);   // gamemode privilege + TestMenuMode, for every action
            if (why != null)
            {
                DropFlags(from);   // a cheat flag must not outlive the permission to set it
                Reply(from, LFor(from, why));
                return;
            }

            string msg = null;
            try
            {
                switch (p.Op)
                {
                    case TestOp.StateRequest: break;
                    case TestOp.GiveGun: msg = GiveGun(from, p.Code); break;
                    case TestOp.GiveAllGuns: msg = GiveAllGuns(from); break;
                    case TestOp.RefillHeld: msg = TestKit.RefillHeld(sapi.World, from) ? LFor(from, "testmenu-refilled") : LFor(from, "testmenu-nogun"); break;
                    case TestOp.MaxAmmoHeld: msg = MaxAmmo(from, p.A); break;
                    case TestOp.GiveItem: msg = GiveItem(from, p.Code, p.A); break;
                    case TestOp.EquipBags: msg = LFor(from, "cmd-kit-bags", TestKit.EquipBags(sapi.World, from)); break;
                    case TestOp.FullKit: msg = FullKit(from); break;
                    case TestOp.SpawnDummy: msg = SpawnDummy(from, p.B); break;
                    case TestOp.SpawnCreature: msg = SpawnCreatures(from, p.Code, p.A, p.B, p.C); break;
                    case TestOp.ClearSpawned: msg = ClearSpawned(from, p.A, p.B != 0); break;
                    case TestOp.SetToggle: msg = SetToggle(from, p.A, p.B != 0); break;
                    case TestOp.SetTime:
                        // same privilege as vanilla /time, checked per action
                        msg = !from.HasPrivilege(Privilege.time) ? LFor(from, "testmenu-noperm-time")
                            : RunCommand(from, p.A == 0 ? "/time set day" : "/time set night", p.A == 0 ? "testmenu-time-day" : "testmenu-time-night");
                        break;
                    case TestOp.ClearWeather:
                        // same privilege as vanilla /weather
                        msg = !from.HasPrivilege(Privilege.controlserver) ? LFor(from, "testmenu-noperm-weather") : ClearWeather(from);
                        break;
                    case TestOp.SoundTestEquip: msg = SoundTestEquip(from, p.Code); break;
                    case TestOp.SoundTestSetup: msg = SoundTestSetup(from, p.Code); break;
                    default: return; // unknown op: ignore (never throw on client input)
                }
            }
            catch (Exception e)
            {
                sapi.Logger.Warning("[ModernArsenal] Test menu action {0} failed: {1}", p.Op, e.Message);
                msg = LFor(from, "testmenu-failed");
            }
            Reply(from, msg);
        }

        private void Reply(IServerPlayer to, string message)
        {
            int f = ArsenalTestHooks.Get(to.PlayerUID);
            channel.SendPacket(new TestMenuReplyPacket
            {
                InfiniteAmmo = (f & ArsenalTestHooks.FlagInfiniteAmmo) != 0,
                NoDurability = (f & ArsenalTestHooks.FlagNoDurability) != 0,
                God = (f & ArsenalTestHooks.FlagGod) != 0,
                Message = message,
            }, to);
        }

        // ---------------------------------------------------------------- giving

        private string GiveGun(IServerPlayer pl, string path)
        {
            if (!TestCatalog.IsGiveable(new AssetLocation(ArsenalIds.ModId, path ?? "")) || !path.StartsWith(ArsenalIds.GunCodePrefix)) return LFor(pl, "testmenu-badcode");
            Item gun = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, path));
            if (gun == null) return LFor(pl, "testmenu-badcode");

            var stacks = new List<ItemStack> { TestKit.LoadedGun(gun) };
            Item ammo = AmmoUtil.AmmoItem(sapi.World, FirearmProps.FromStack(stacks[0]).Caliber);
            if (ammo != null)
            {
                for (int i = 0; i < 2; i++) stacks.Add(new ItemStack(ammo, Math.Max(1, ammo.MaxStackSize)));
            }
            int dropped = TestKit.Give(sapi.World, pl.Entity, stacks);
            return LFor(pl, "testmenu-gave-gun", gun.GetHeldItemName(new ItemStack(gun)), dropped);
        }

        private string GiveAllGuns(IServerPlayer pl)
        {
            var stacks = new List<ItemStack>();
            foreach (Item gun in TestCatalog.Guns(sapi.World)) stacks.Add(TestKit.LoadedGun(gun));
            int dropped = TestKit.Give(sapi.World, pl.Entity, stacks);
            return LFor(pl, "testmenu-gave-n", stacks.Count, dropped);
        }

        private string MaxAmmo(IServerPlayer pl, int stacks)
        {
            int given = TestKit.MaxAmmoHeld(sapi.World, pl, GameMath.Clamp(stacks, 1, MaxMaxAmmoStacks));
            return given < 0 ? LFor(pl, "testmenu-nogun") : LFor(pl, "testmenu-maxammo", given);
        }

        private string GiveItem(IServerPlayer pl, string code, int stacks)
        {
            var loc = code == null ? null : new AssetLocation(code.IndexOf(':') >= 0 ? code : ArsenalIds.ModId + ":" + code);
            if (!TestCatalog.IsGiveable(loc)) return LFor(pl, "testmenu-badcode");
            stacks = GameMath.Clamp(stacks, 1, MaxItemStacks);

            ItemStack template = null;
            Item item = sapi.World.GetItem(loc);
            if (item != null) template = new ItemStack(item);
            else
            {
                Block block = sapi.World.GetBlock(loc);
                if (block != null) template = new ItemStack(block);
            }
            if (template == null) return LFor(pl, "testmenu-badcode");

            // Guns come loaded, everything else as a full stack.
            var list = new List<ItemStack>();
            for (int i = 0; i < stacks; i++)
            {
                if (item != null && loc.Path.StartsWith(ArsenalIds.GunCodePrefix)) { list.Add(TestKit.LoadedGun(item)); continue; }
                int size = Math.Max(1, template.Collectible.MaxStackSize);
                var s = template.Clone();
                s.StackSize = size;
                list.Add(s);
            }
            int dropped = TestKit.Give(sapi.World, pl.Entity, list);
            return LFor(pl, "testmenu-gave-n", list.Count, dropped);
        }

        private string FullKit(IServerPlayer pl)
        {
            int bags = TestKit.EquipBags(sapi.World, pl);
            List<ItemStack> stacks = TestKit.KitStacks(sapi.World, "all");
            int dropped = TestKit.Give(sapi.World, pl.Entity, stacks);
            return LFor(pl, "cmd-kit-done", "all", stacks.Count, dropped) + " " + LFor(pl, "cmd-kit-bags", bags);
        }

        // ---------------------------------------------------------------- sound test (v052-soundtest)

        /// <summary>
        /// Puts the loadout of a sound test into hotbar slots 1..N and selects slot 1. review-2026-12: nothing of the player's is destroyed: a
        /// stack in one of those slots that an earlier sound-test equip did not write moves to the backpack (or the feet, see TestKit.Give).
        /// </summary>
        private string SoundTestEquip(IServerPlayer pl, string id)
        {
            SoundTest test = SoundTestCatalog.Find(id);
            if (test == null) return LFor(pl, "testmenu-badcode");
            IInventory hot = pl.InventoryManager.GetOwnInventory(GlobalConstants.hotBarInvClassName);
            if (hot == null) return LFor(pl, "testmenu-failed");

            // build the whole loadout first, so the player's own stacks are moved out only when there is something to put there
            var loadout = new List<ItemStack>();
            ItemStack lastGun = null;
            foreach (LoadoutEntry e in test.Loadout)
            {
                if (loadout.Count >= Math.Min(hot.Count, 10)) break;
                ItemStack stack = null;
                switch (e.Kind)
                {
                    case LoadoutKind.Gun:
                        stack = SoundTestGun(e);
                        if (stack != null) lastGun = stack;
                        break;
                    case LoadoutKind.AmmoForGun:
                        if (lastGun != null)
                        {
                            Item ammo = AmmoUtil.AmmoItem(sapi.World, FirearmProps.FromStack(lastGun).Caliber);
                            if (ammo != null) stack = new ItemStack(ammo, Math.Max(1, ammo.MaxStackSize));
                        }
                        break;
                    default:
                        stack = SoundTestItem(e);
                        break;
                }
                if (stack == null) { sapi.Logger.Warning("[ModernArsenal] Sound test {0}: could not build {1}", id, e.Code ?? e.Kind.ToString()); continue; }
                loadout.Add(stack);
            }

            soundTestSlots.TryGetValue(pl.PlayerUID, out List<(int slot, ItemStack stack)> prev);
            var displaced = new List<ItemStack>();
            int slot = 0;
            for (; slot < loadout.Count; slot++)
            {
                ItemSlot s = hot[slot];
                if (!s.Empty && !SoundTestWrote(prev, slot, s.Itemstack)) displaced.Add(s.TakeOutWhole());   // the player's own stack: keep it
                s.Itemstack = loadout[slot];
                s.MarkDirty();
            }
            // clear slots an earlier sound-test equip wrote that this loadout does not use, only while they hold the very stack written there
            // (a real item of the same code the player put back is theirs)
            if (prev != null)
            {
                foreach ((int ps, ItemStack was) in prev)
                {
                    if (ps < slot || ps >= hot.Count || !ReferenceEquals(hot[ps].Itemstack, was)) continue;
                    hot[ps].Itemstack = null;
                    hot[ps].MarkDirty();
                }
            }
            var written = new List<(int, ItemStack)>();
            for (int i = 0; i < slot; i++) written.Add((i, hot[i].Itemstack));
            soundTestSlots[pl.PlayerUID] = written;
            if (displaced.Count > 0)
            {
                int dropped = TestKit.Give(sapi.World, pl.Entity, displaced);   // hotbar slots after the loadout, the backpack, else the feet
                sapi.Logger.Notification("[ModernArsenal] Sound test {0}: moved {1} of {2}'s own stack(s) out of the hotbar ({3} dropped at the feet)", id, displaced.Count, pl.PlayerName, dropped);
            }
            pl.InventoryManager.ActiveHotbarSlotNumber = 0;
            sapi.Logger.Notification("[ModernArsenal] Sound test {0}: equipped {1} hotbar slot(s) for {2}", id, slot, pl.PlayerName);
            return LFor(pl, "soundtest-msg-equipped", slot);
        }

        private ItemStack SoundTestGun(LoadoutEntry e)
        {
            Item gun = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, e.Code ?? ""));
            if (gun == null || !TestCatalog.IsGiveable(gun.Code)) return null;
            ItemStack stack = TestKit.LoadedGun(gun);
            foreach (string code in e.Attach)
            {
                Item att = sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, code));
                if (att == null || !TestCatalog.IsGiveable(att.Code)) continue;
                var a = new ItemStack(att);
                if (AttachmentUtil.CanAttach(stack, a, out _, sapi.World)) AttachmentUtil.SetAttachment(stack, AttachmentProps.FromStack(a).Slot, a);
            }
            FirearmStats stats = FirearmStats.Compute(stack, sapi.World);
            GunStackUtil.SetAmmo(stack, Math.Max(stats.MagSize, stats.Base.MagSize));   // the extended magazine counts
            if (e.Durability >= 0f)
            {
                int max = stack.Collectible.GetMaxDurability(stack);
                if (max > 0) stack.Collectible.SetDurability(stack, Math.Max(1, (int)(max * Math.Min(1f, e.Durability))));
            }
            return stack;
        }

        private ItemStack SoundTestItem(LoadoutEntry e)
        {
            var loc = new AssetLocation(e.Code != null && e.Code.IndexOf(':') >= 0 ? e.Code : ArsenalIds.ModId + ":" + e.Code);
            if (!TestCatalog.IsGiveable(loc)) return null;
            Item item = sapi.World.GetItem(loc);
            if (item != null) return new ItemStack(item, Math.Max(1, Math.Min(e.Qty, Math.Max(1, item.MaxStackSize))));
            Block block = sapi.World.GetBlock(loc);
            return block != null ? new ItemStack(block, Math.Max(1, Math.Min(e.Qty, 16))) : null;
        }

        /// <summary>Per player: the hotbar slots (and the very stack put there) the last sound-test equip wrote. review-2026-12: stack references, not codes.</summary>
        private readonly Dictionary<string, List<(int slot, ItemStack stack)>> soundTestSlots = new Dictionary<string, List<(int slot, ItemStack stack)>>();

        /// <summary>True when <paramref name="held"/> is the very stack an earlier sound-test equip wrote into <paramref name="slot"/> (server stacks keep their identity).</summary>
        internal static bool SoundTestWrote(List<(int slot, ItemStack stack)> prev, int slot, ItemStack held)
        {
            if (prev == null || held == null) return false;
            foreach ((int ps, ItemStack was) in prev) if (ps == slot && ReferenceEquals(was, held)) return true;
            return false;
        }

        private static readonly HashSet<string> SoundTestBlocks = new HashSet<string> { "steeltarget-north", "geltarget", "melontarget" };

        /// <summary>Removes the player's own earlier test entities (within 80 blocks) and builds the test's setup ahead of the player.</summary>
        private string SoundTestSetup(IServerPlayer pl, string id)
        {
            SoundTest test = SoundTestCatalog.Find(id);
            if (test == null) return LFor(pl, "testmenu-badcode");
            ClearSpawned(pl, 80, false);
            int built = 0;
            foreach (SetupStep s in test.Setup)
            {
                switch (s.Kind)
                {
                    case SetupKind.Dummy:
                        if (SpawnDummy(pl, s.Distance, s.Lateral) == LFor(pl, "testmenu-spawned-dummy")) built++;
                        break;
                    case SetupKind.Creature:
                        SpawnCreatures(pl, s.Code, s.Count, s.Distance, CreatureMode.Inert, out int spawned);
                        built += spawned;   // review-2026-12: only what really spawned (no free spot or the entity cap: fewer)
                        break;
                    case SetupKind.Block:
                        if (PlaceTestBlock(pl, s)) built++;
                        break;
                }
            }
            sapi.Logger.Notification("[ModernArsenal] Sound test {0}: setup built {1} of {2} step(s)", id, built, test.Setup.Length);
            return test.Setup.Length == 0 ? LFor(pl, "soundtest-msg-nosetup") : LFor(pl, "soundtest-msg-setup", built);
        }

        /// <summary>Removes the sound test's own target blocks from one column (a few blocks around <paramref name="aroundY"/>); returns how many.</summary>
        private int ClearTestBlocksInColumn(IServerPlayer pl, int bx, int bz, int aroundY, int dim)
        {
            IBlockAccessor ba = sapi.World.BlockAccessor;
            var pos = new BlockPos(bx, 0, bz, dim);
            int n = 0;
            for (int y = aroundY - 12; y <= aroundY + 16; y++)
            {
                pos.Y = y;
                Block b = ba.GetBlock(pos);
                if (b?.Code == null || b.Code.Domain != ArsenalIds.ModId) continue;
                string p = b.Code.Path;
                if (!p.StartsWith("steeltarget-") && p != "geltarget" && p != "melontarget") continue;
                if (!MayBuild(pl, pos)) continue;   // review-2026-12: never inside a claim the player may not build in
                ba.SetBlock(0, pos);
                n++;
            }
            return n;
        }

        private bool PlaceTestBlock(IServerPlayer pl, SetupStep s)
        {
            if (s.Code == null || !SoundTestBlocks.Contains(s.Code)) return false;
            Block block = sapi.World.GetBlock(new AssetLocation(ArsenalIds.ModId, s.Code));
            if (block == null) return false;
            double dist = Math.Clamp(s.Distance, MinDistance, MaxDistance);
            Vec3d at = GroundAhead(pl.Entity, dist, s.Lateral);
            if (at == null) return false;
            // targets of an earlier setup in this column would raise the ground: remove them first, then find the real ground
            if (ClearTestBlocksInColumn(pl, (int)Math.Floor(at.X), (int)Math.Floor(at.Z), (int)Math.Floor(at.Y), pl.Entity.Pos.Dimension) > 0) at = GroundAhead(pl.Entity, dist, s.Lateral);
            if (at == null) return false;
            var pos = new BlockPos((int)Math.Floor(at.X), (int)Math.Floor(at.Y), (int)Math.Floor(at.Z), pl.Entity.Pos.Dimension);
            if (sapi.World.BlockAccessor.GetBlock(pos).Id != 0) return false;
            if (!MayBuild(pl, pos)) return false;   // review-2026-12
            sapi.World.BlockAccessor.SetBlock(block.Id, pos);
            return true;
        }

        /// <summary>review-2026-12: the land-claim (and build privilege) check of a vanilla block place / break, without the per-block error message.</summary>
        private bool MayBuild(IServerPlayer pl, BlockPos pos)
            => sapi.World.Claims.TestAccess(pl, pos, EnumBlockAccessFlags.BuildOrBreak) == EnumWorldAccessResponse.Granted;

        // ---------------------------------------------------------------- spawning

        private string SpawnDummy(IServerPlayer pl, int distance, double lateral = 0)
        {
            EntityProperties type = sapi.World.GetEntityType(new AssetLocation(TestCatalog.DummyCode));
            if (type == null) return LFor(pl, "testmenu-badcode");
            double dist = Math.Clamp(distance <= 0 ? 4 : distance, MinDistance, MaxDistance);
            if (CountSpawned() >= MaxSpawnedTotal) return LFor(pl, "testmenu-toomany");

            Vec3d at = GroundAhead(pl.Entity, dist, lateral);
            if (at == null) return LFor(pl, "testmenu-nospot", 1);
            Entity e = sapi.World.ClassRegistry.CreateEntity(type);
            Place(e, pl.Entity, at);
            e.Attributes.SetBool(TestMenuIds.AttrSpawned, true);
            e.Attributes.SetString(TestMenuIds.AttrOwner, pl.PlayerUID);
            sapi.World.SpawnEntity(e);
            return LFor(pl, "testmenu-spawned-dummy");
        }

        private string SpawnCreatures(IServerPlayer pl, string code, int count, int distance, int mode) => SpawnCreatures(pl, code, count, distance, mode, out _);

        private string SpawnCreatures(IServerPlayer pl, string code, int count, int distance, int mode, out int spawned)
        {
            spawned = 0;
            if (code == null || !CreatureWhitelist().Contains(code)) return LFor(pl, "testmenu-badcode");
            EntityProperties type = sapi.World.GetEntityType(new AssetLocation(code));
            if (type == null) return LFor(pl, "testmenu-badcode");

            count = GameMath.Clamp(count, 1, MaxCreatures);
            double dist = Math.Clamp(distance <= 0 ? 10 : distance, MinDistance, MaxDistance);
            mode = GameMath.Clamp(mode, 0, CreatureMode.Count - 1);
            if (CountSpawned() + count > MaxSpawnedTotal) return LFor(pl, "testmenu-toomany");

            int engaged = 0, skipped = 0;
            for (int i = 0; i < count; i++)
            {
                // A small grid, 4 wide, centred on the line of sight; rows get farther from the player.
                double lateral = ((i % 4) - 1.5) * 1.6;
                double depth = (i / 4) * 1.6;
                Vec3d at = GroundAhead(pl.Entity, dist + depth, lateral);
                if (at == null) { skipped++; continue; }

                Entity e = sapi.World.ClassRegistry.CreateEntity(type);
                Place(e, pl.Entity, at);
                CreatureModes.Mark(e, mode, pl.PlayerUID);
                sapi.World.SpawnEntity(e);
                modes.Track(e);
                spawned++;
                if (mode == CreatureMode.Aggressive && modes.EngageNow(e)) engaged++;
            }

            string name = Lang.GetL(pl.LanguageCode ?? Lang.CurrentLocale, TestCatalog.CreatureLangKey(code));
            string modeName = LFor(pl, "testmenu-mode-" + CreatureModes.ModeName(mode));
            string msg = LFor(pl, "testmenu-spawned", spawned, name, modeName);
            if (skipped > 0) msg += " " + LFor(pl, "testmenu-nospot", skipped);
            if (mode == CreatureMode.Aggressive && spawned > 0 && engaged == 0) msg += " " + LFor(pl, "testmenu-noaggro");
            return spawned == 0 ? LFor(pl, "testmenu-nospot", skipped) : msg;
        }

        private HashSet<string> CreatureWhitelist()
        {
            if (creatureWhitelist != null) return creatureWhitelist;
            creatureWhitelist = new HashSet<string>();
            foreach (string code in TestCatalog.Creatures)
            {
                if (sapi.World.GetEntityType(new AssetLocation(code)) != null) creatureWhitelist.Add(code);
                else sapi.Logger.Debug("[ModernArsenal] Test menu: creature '{0}' does not exist in this game version, hidden.", code);
            }
            return creatureWhitelist;
        }

        private int CountSpawned()
        {
            int n = 0;
            foreach (Entity e in sapi.World.LoadedEntities.Values)
            {
                if (e.Attributes != null && e.Attributes.GetBool(TestMenuIds.AttrSpawned)) n++;
            }
            return n;
        }

        /// <summary>
        /// Default: only the caller's own test entities (and legacy ones without an owner) within <paramref name="radius"/> blocks.
        /// <paramref name="everyone"/> (shift-click) also removes other players' entities. Only LOADED entities can be removed.
        /// </summary>
        private string ClearSpawned(IServerPlayer pl, int radius, bool everyone)
        {
            radius = Math.Clamp(radius, 0, ClearRadiusMax);
            Vec3d origin = pl.Entity.Pos.XYZ;
            var victims = new List<Entity>();
            int kept = 0;
            foreach (Entity e in sapi.World.LoadedEntities.Values)
            {
                if (e.Attributes == null || !e.Attributes.GetBool(TestMenuIds.AttrSpawned)) continue;
                if (radius > 0 && e.Pos.XYZ.DistanceTo(origin) > radius) continue;
                string owner = e.Attributes.GetString(TestMenuIds.AttrOwner, null);
                if (!everyone && owner != null && owner != pl.PlayerUID) { kept++; continue; }
                victims.Add(e);
            }
            foreach (Entity e in victims) sapi.World.DespawnEntity(e, new EntityDespawnData { Reason = EnumDespawnReason.Removed });
            return kept > 0 ? LFor(pl, "testmenu-cleared-kept", victims.Count, kept) : LFor(pl, "testmenu-cleared", victims.Count);
        }

        private static void Place(Entity e, Entity player, Vec3d at)
        {
            e.Pos.Dimension = player.Pos.Dimension;
            e.Pos.SetPos(at.X, at.Y, at.Z);
            // face the player
            e.Pos.Yaw = (float)Math.Atan2(player.Pos.X - at.X, player.Pos.Z - at.Z);
        }

        /// <summary>
        /// A standing spot <paramref name="distance"/> blocks ahead of the player (horizontal look direction) and
        /// <paramref name="lateral"/> blocks to the side: the first solid block under free headroom, searched 24 blocks up and down,
        /// nearest to the player's height first. Null when no free spot exists.
        /// </summary>
        private Vec3d GroundAhead(Entity player, double distance, double lateral)
        {
            double yaw = player.Pos.Yaw;
            // horizontal forward and right (see AimMath: level look vector is (sin yaw, 0, cos yaw))
            double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            double x = player.Pos.X + fx * distance - fz * lateral;
            double z = player.Pos.Z + fz * distance + fx * lateral;
            int bx = (int)Math.Floor(x), bz = (int)Math.Floor(z);
            int py = (int)Math.Floor(player.Pos.Y);
            int dim = player.Pos.Dimension;

            IBlockAccessor ba = sapi.World.BlockAccessor;
            var pos = new BlockPos(bx, py, bz, dim);
            // closest standable spot to the player's height, scanning 24 blocks up and down
            for (int d = 0; d <= 24; d++)
            {
                for (int sign = 0; sign < (d == 0 ? 1 : 2); sign++)
                {
                    int y = sign == 0 ? py - 1 + d : py - 1 - d;   // y = the floor block
                    pos.Y = y;
                    if (!Solid(ba, pos) || IsLiquid(ba, pos)) continue;
                    pos.Y = y + 1;
                    if (Solid(ba, pos) || IsLiquid(ba, pos)) continue;
                    pos.Y = y + 2;
                    if (Solid(ba, pos) || IsLiquid(ba, pos)) continue;
                    return new Vec3d(x, y + 1.0, z);
                }
            }
            return null;   // no free spot (inside a hill, over a ravine, ...): the caller skips instead of spawning in rock or mid-air
        }

        private static bool Solid(IBlockAccessor ba, BlockPos pos)
        {
            Block b = ba.GetBlock(pos);
            if (b == null || b.Id == 0) return false;
            Cuboidf[] boxes = b.GetCollisionBoxes(ba, pos);
            return boxes != null && boxes.Length > 0;
        }

        private static bool IsLiquid(IBlockAccessor ba, BlockPos pos)
        {
            Block b = ba.GetBlock(pos, BlockLayersAccess.Fluid);
            return b != null && b.Id != 0;
        }

        // ---------------------------------------------------------------- toggles, time, weather

        private string SetToggle(IServerPlayer pl, int toggle, bool on)
        {
            string key;
            switch (toggle)
            {
                case TestToggle.InfiniteAmmo: ArsenalTestHooks.Set(pl.PlayerUID, ArsenalTestHooks.FlagInfiniteAmmo, on); key = "testmenu-toggle-ammo"; break;
                case TestToggle.NoDurability: ArsenalTestHooks.Set(pl.PlayerUID, ArsenalTestHooks.FlagNoDurability, on); key = "testmenu-toggle-durability"; break;
                case TestToggle.God:
                    ArsenalTestHooks.Set(pl.PlayerUID, ArsenalTestHooks.FlagGod, on);
                    ApplyGod(pl, on);
                    key = "testmenu-toggle-god";
                    break;
                default: return null;
            }
            return LFor(pl, key) + ": " + LFor(pl, on ? "testmenu-on" : "testmenu-off");
        }

        /// <summary>
        /// God mode: vanilla only has creative/spectator immunity, so the damage is zeroed through the health behaviour's own
        /// <c>onDamaged</c> hook (the same one armour uses; healing is left alone). The hook is bound to the current player entity.
        /// </summary>
        private void ApplyGod(IServerPlayer pl, bool on)
        {
            string uid = pl.PlayerUID;
            if (godHooks.TryGetValue(uid, out GodHook old))
            {
                if (old.Health != null) old.Health.onDamaged -= old.Delegate;
                godHooks.Remove(uid);
            }
            if (!on) return;

            EntityBehaviorHealth health = pl.Entity?.GetBehavior<EntityBehaviorHealth>();
            if (health == null) return;
            var hook = new GodHook
            {
                Health = health,
                Delegate = (float dmg, DamageSource src) => src != null && src.Type == EnumDamageType.Heal ? dmg : (ArsenalTestHooks.StillAllowed(pl) ? 0f : dmg),   // re-checks the gate: Off / revoked privilege ends god mode
            };
            health.onDamaged += hook.Delegate;
            godHooks[uid] = hook;
        }

        private void OnPlayerJoin(IServerPlayer pl)
        {
            // the player entity is new after a reconnect: re-bind the flag the session still remembers
            RestoreFlags(pl);
        }

        private void OnPlayerRespawn(IServerPlayer pl) => RestoreFlags(pl);

        /// <summary>Re-applies a remembered session's cheat flags, but only while the player still has the gamemode privilege.</summary>
        private void RestoreFlags(IServerPlayer pl)
        {
            if (TestMenuGate.Check(pl, Config.ArsenalConfig.Current) != null)
            {
                DropFlags(pl);
                return;
            }
            if (ArsenalTestHooks.Has(pl.PlayerUID, ArsenalTestHooks.FlagGod)) ApplyGod(pl, true);
        }

        private void DropFlags(IServerPlayer pl)
        {
            if (ArsenalTestHooks.Get(pl.PlayerUID) == 0 && !godHooks.ContainsKey(pl.PlayerUID)) return;
            ArsenalTestHooks.Set(pl.PlayerUID, ArsenalTestHooks.FlagInfiniteAmmo | ArsenalTestHooks.FlagNoDurability | ArsenalTestHooks.FlagGod, false);
            ApplyGod(pl, false);
        }

        /// <summary>Leaving creative mode under TestMenuMode "Creative" switches the cheats off again.</summary>
        private void OnGameModeSwitch(IServerPlayer pl) => RestoreFlags(pl);

        private void OnPlayerLeave(IServerPlayer pl)
        {
            if (godHooks.TryGetValue(pl.PlayerUID, out GodHook h))
            {
                if (h.Health != null) h.Health.onDamaged -= h.Delegate;
                godHooks.Remove(pl.PlayerUID);
            }
            soundTestSlots.Remove(pl.PlayerUID);   // review-2026-12: the stacks of a player who left are not kept
        }

        /// <summary>Runs a vanilla server command with the player's OWN privileges (the caller checks the specific privilege first).</summary>
        private string RunCommand(IServerPlayer pl, string command, string successKey)
        {
            string result = null;
            var args = new TextCommandCallingArgs
            {
                Caller = new Caller { Player = pl, CallerPrivileges = pl.Privileges, CallerRole = pl.Role?.Code },
                LanguageCode = pl.LanguageCode,
            };
            sapi.ChatCommands.ExecuteUnparsed(command, args, r =>
            {
                if (r.Status == EnumCommandStatus.Error) result = r.StatusMessage;
            });
            return result ?? LFor(pl, successKey);
        }

        private string ClearWeather(IServerPlayer pl)
        {
            string err = null;
            foreach (string cmd in new[] { "/weather setprecip 0", "/weather set clearsky", "/weather stoprain" })
            {
                var args = new TextCommandCallingArgs
                {
                    Caller = new Caller { Player = pl, CallerPrivileges = pl.Privileges, CallerRole = pl.Role?.Code },
                    LanguageCode = pl.LanguageCode,
                };
                sapi.ChatCommands.ExecuteUnparsed(cmd, args, r =>
                {
                    if (r.Status == EnumCommandStatus.Error && err == null) err = r.StatusMessage;
                });
            }
            return err ?? LFor(pl, "testmenu-weather-clear");
        }

        public void Dispose()
        {
            sapi.Event.PlayerNowPlaying -= OnPlayerJoin;
            sapi.Event.PlayerDisconnect -= OnPlayerLeave;
            sapi.Event.PlayerRespawn -= OnPlayerRespawn;
            sapi.Event.PlayerSwitchGameMode -= OnGameModeSwitch;
            foreach (GodHook h in godHooks.Values)
            {
                if (h.Health != null) h.Health.onDamaged -= h.Delegate;
            }
            godHooks.Clear();
            soundTestSlots.Clear();
            ArsenalTestHooks.Clear();
            modes.Dispose();
        }
    }
}
