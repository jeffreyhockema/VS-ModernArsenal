using System;
using System.Collections.Generic;
using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Explosives
{
    /// <summary>Server -> nearby clients: where the blast destroyed blocks, so each client throws block-coloured debris and dust.</summary>
    [ProtoContract]
    public class BlastFxPacket
    {
        [ProtoMember(1)] public double X;
        [ProtoMember(6)] public double Y;
        [ProtoMember(7)] public double Z;
        [ProtoMember(2)] public float Power;
        /// <summary>Block ids of the sampled blocks (destroyed ones and cosmetic chips).</summary>
        [ProtoMember(3)] public int[] Ids;
        /// <summary>3 ints per sample: x,y,z offset from the blast centre (whole blocks).</summary>
        [ProtoMember(4)] public int[] Offs;
        /// <summary>Per sample: 0 = destroyed block (flies as debris), 1 = cosmetic chip only (block survived).</summary>
        [ProtoMember(5)] public int[] Kinds;
    }

    /// <summary>
    /// SERVER: material-based crater for ExplosionBlockDamage = "material". One batched (bulk) block update per blast, hard-capped.
    /// A block is only touched when it is EXPOSED to the blast (a nearer neighbour is open air or already destroyed), so walls shield what is behind them.
    /// </summary>
    public static class BlockDestruction
    {
        public const int MaxFxSamples = 56;
        public const float FxRange = 128f;

        private static readonly BlockFacing[] Faces = BlockFacing.ALLFACES;

        public static int Apply(IServerWorldAccessor world, Vec3d center, float power, Entity shooter, string uid)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            if (!(world?.Api is ICoreServerAPI sapi)) return 0;
            float radius = BlastRules.CraterRadius(power);
            if (radius <= 0f) return 0;
            string mode = BlastRules.NormalizeMode(cfg.ExplosionBlockDamage);
            if (mode != BlastRules.ModeMaterial) return 0;

            var rand = new Random(unchecked((int)((long)(center.X * 73856093) ^ (long)(center.Y * 19349663) ^ (long)(center.Z * 83492791) ^ Environment.TickCount)));
            IBlockAccessor ba = world.BlockAccessor;
            BlockPos c = center.AsBlockPos;
            int r = (int)Math.Ceiling(radius);

            // claims that can matter (usually none): resolved once
            bool playerCaused = uid != null || shooter is EntityPlayer;
            IPlayer player = (shooter as EntityPlayer)?.Player ?? (uid != null ? world.PlayerByUid(uid) : null);
            var claims = new List<LandClaim>();
            try
            {
                var box = new Cuboidi(c.X - r - 1, c.Y - r - 1, c.Z - r - 1, c.X + r + 1, c.Y + r + 1, c.Z + r + 1);
                foreach (LandClaim claim in world.Claims.All.ToArray()) if (claim.Intersects(box)) claims.Add(claim);
            }
            catch (Exception e) { world.Logger.Warning("[ModernArsenal] Claim lookup failed, no blocks destroyed: {0}", e.Message); return 0; }

            ModSystemBlockReinforcement reinforcement = null;
            try { reinforcement = sapi.ModLoader.GetModSystem<ModSystemBlockReinforcement>(); } catch { }

            // candidate offsets sorted by distance (nearest first)
            var cand = new List<(int dx, int dy, int dz, float d)>();
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dz = -r; dz <= r; dz++)
                    {
                        float d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        if (d <= radius) cand.Add((dx, dy, dz, d));
                    }
            cand.Sort((a, b) => a.d.CompareTo(b.d));

            var open = new HashSet<long>();       // blocks the blast can pass through: air-like or destroyed
            var destroyed = new List<BlockPos>();
            var destroyedBlocks = new List<Block>();
            var chips = new List<(BlockPos pos, Block block)>();
            int cap = Math.Max(0, cfg.ExplosionMaxBlocks);
            bool protectContainers = cfg.ExplosionProtectContainers;

            foreach (var o in cand)
            {
                var pos = new BlockPos(c.X + o.dx, c.Y + o.dy, c.Z + o.dz, c.dimension);
                if (pos.Y <= 1 || pos.Y >= ba.MapSizeY - 1) continue;
                Block block = ba.GetBlock(pos);
                long key = Key(o.dx, o.dy, o.dz);
                bool passable = block.Id == 0 || block.BlockMaterial == EnumBlockMaterial.Air || block.IsLiquid()
                    || block.BlockMaterial == EnumBlockMaterial.Lava || block.BlockMaterial == EnumBlockMaterial.Fire;
                if (passable) { open.Add(key); continue; }

                // exposed? the centre block itself always counts (a rocket buried in a wall)
                bool exposed = o.d < 0.9f;
                if (!exposed)
                {
                    foreach (BlockFacing f in Faces)
                    {
                        int nx = o.dx + f.Normali.X, ny = o.dy + f.Normali.Y, nz = o.dz + f.Normali.Z;
                        if (nx * nx + ny * ny + nz * nz >= o.d * o.d) continue;   // only nearer neighbours
                        if (open.Contains(Key(nx, ny, nz))) { exposed = true; break; }
                    }
                }
                if (!exposed) continue;

                string mat = block.BlockMaterial.ToString();
                float chance = BlastRules.DestroyChance(mat, block.Resistance, o.d, power, mode);
                if (chance <= 0f)
                {
                    BlastRules.Tier tier = BlastRules.TierOf(mat);
                    if ((tier == BlastRules.Tier.Immune || tier == BlastRules.Tier.Hard) && o.d < radius * 0.75f && chips.Count < 24) chips.Add((pos, block));
                    continue;
                }
                if (destroyed.Count >= cap) continue;
                if (rand.NextDouble() > chance) continue;
                if (!CanDestroy(world, ba, reinforcement, pos, block, claims, playerCaused, player, protectContainers)) continue;

                destroyed.Add(pos);
                destroyedBlocks.Add(block);
                open.Add(key);
            }

            if (destroyed.Count > 0)
            {
                IBulkBlockAccessor bulk = world.GetBlockAccessorBulkUpdate(true, true);
                var withEntity = new List<BlockPos>();
                var hasEntity = new bool[destroyed.Count];   // v06r-security (SYS-1)
                for (int i = 0; i < destroyed.Count; i++)
                {
                    BlockPos p = destroyed[i];
                    if (ba.GetBlockEntity(p) != null) { withEntity.Add(p); hasEntity[i] = true; } else bulk.SetBlock(0, p);
                }
                bulk.Commit();
                // v06r-security (SYS-1): the vanilla break lets the entity clean up and drops the block itself (signs, torches, beds and chests
                // ignore the multiplier and always drop once), so these positions take the drop chance here and are skipped by SpawnDrops.
                float dropChance = BlastRules.DropChance(cfg.ExplosionBlockDropChance);
                foreach (BlockPos p in withEntity) ba.BreakBlock(p, null, BlastRules.EntityBreakMult(rand.NextDouble(), dropChance));
                SpawnDrops(world, center, destroyed, destroyedBlocks, cfg, rand, hasEntity);
                foreach (BlockPos p in destroyed) ba.TriggerNeighbourBlockUpdate(p);   // unsupported sand/gravel/plants fall, water flows
            }

            SendFx(sapi, center, power, c, destroyed, destroyedBlocks, chips, rand);
            return destroyed.Count;
        }

        /// <summary>
        /// "all" mode uses the vanilla rock blast, which cannot spare single blocks: when any reinforced block, protected container or other
        /// mod's block entity lies inside the blast cube (vanilla rays reach 1.2 x radius), the caller skips the destruction altogether.
        /// Same rules as <see cref="CanDestroy"/> (land claims are checked separately).
        /// </summary>
        public static bool BlastReachesProtected(IServerWorldAccessor world, Vec3d center, float radius, bool protectContainers)
        {
            try
            {
                IBlockAccessor ba = world.BlockAccessor;
                ModSystemBlockReinforcement reinforcement = null;
                try { reinforcement = (world.Api as ICoreServerAPI)?.ModLoader.GetModSystem<ModSystemBlockReinforcement>(); } catch { }
                int r = (int)Math.Ceiling(radius * 1.2f);
                BlockPos c = center.AsBlockPos;
                var empty = new List<LandClaim>();
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                        for (int dz = -r; dz <= r; dz++)
                        {
                            if (dx * dx + dy * dy + dz * dz > r * r) continue;
                            var pos = new BlockPos(c.X + dx, c.Y + dy, c.Z + dz, c.dimension);
                            if (pos.Y <= 0 || pos.Y >= ba.MapSizeY) continue;
                            Block block = ba.GetBlock(pos);
                            if (block.Id == 0) continue;
                            if (IsBlastProof(world, block, pos)) return true;   // v07-bridge: "all" mode skips the whole blast, like a reinforced block
                            bool reinforced = reinforcement != null && reinforcement.IsReinforced(pos);
                            if (!reinforced && block.EntityClass == null) continue;
                            if (!CanDestroy(world, ba, reinforcement, pos, block, empty, false, null, protectContainers)) return true;
                        }
            }
            catch (Exception e)
            {
                world.Logger.Warning("[ModernArsenal] Protected-block scan failed, the blast destroys nothing: {0}", e.Message);
                return true;
            }
            return false;
        }

        private static readonly Vec3f BlastDir = new Vec3f(0f, 1f, 0f);

        /// <summary>v07-bridge: the block's own rock-blast resistance says "never" (<see cref="BlastRules.IsBlastProof"/>).</summary>
        private static bool IsBlastProof(IWorldAccessor world, Block block, BlockPos pos)
            => BlastRules.IsBlastProof(block.GetBlastResistance(world, pos, BlastDir, EnumBlastType.RockBlast));

        /// <summary>v051: the same guard for bullets. Glass whose rock-blast resistance says "never" (Backrooms' protected glass,
        /// GetBlastResistance &gt;= 1000) is not shot out: the round stops on it like on any solid block. Never throws.</summary>
        public static bool IsBlastProofAt(IWorldAccessor world, BlockPos pos)
        {
            try { Block b = world?.BlockAccessor?.GetBlock(pos); return b != null && IsBlastProof(world, b, pos); }
            catch { return false; }
        }

        /// <summary>True when the block at <paramref name="pos"/> lies inside one of the claim's areas ([Min, Max) per axis, so the min faces count). review-2026-12: replaces a zero-size Cuboidi.Intersects test that missed them.</summary>
        internal static bool ClaimCovers(LandClaim claim, BlockPos pos) => claim != null && claim.PositionInside(pos);

        private static long Key(int x, int y, int z) => ((long)(x + 512) << 40) | ((long)(y + 512) << 20) | (long)(z + 512);

        private static bool CanDestroy(IServerWorldAccessor world, IBlockAccessor ba, ModSystemBlockReinforcement reinforcement, BlockPos pos, Block block,
            List<LandClaim> claims, bool playerCaused, IPlayer player, bool protectContainers)
        {
            try
            {
                if (claims.Count > 0)
                {
                    // review-2026-12: Cuboidi.Intersects is strict, so a point cuboid missed the blocks on a claim's min faces; test real membership
                    foreach (LandClaim claim in claims)
                    {
                        if (!ClaimCovers(claim, pos)) continue;
                        if (!playerCaused || player == null) return false;
                        if (claim.TestPlayerAccess(player, EnumBlockAccessFlags.BuildOrBreak) == EnumPlayerAccessResult.Denied) return false;
                    }
                }
                if (reinforcement != null && reinforcement.IsReinforced(pos)) return false;
                if (IsBlastProof(world, block, pos)) return false;   // v07-bridge
                BlockEntity be = ba.GetBlockEntity(pos);
                if (be != null)
                {
                    if (protectContainers && be is IBlockEntityContainer) return false;
                    // entities of other mods may hold state we know nothing about: leave them alone
                    if (block.Code?.Domain != "game") return false;
                }
                return true;
            }
            catch (Exception e)
            {
                world.Logger.Warning("[ModernArsenal] Block destruction check failed at {0}: {1}", pos, e.Message);
                return false;
            }
        }

        /// <summary>Normal drops with a configurable chance, merged into a few stacks so craters never flood the world with item entities.</summary>
        private static void SpawnDrops(IServerWorldAccessor world, Vec3d center, List<BlockPos> poss, List<Block> blocks, ArsenalConfig cfg, Random rand, bool[] hasEntity)
        {
            float chance = BlastRules.DropChance(cfg.ExplosionBlockDropChance);
            if (chance <= 0f) return;
            var merged = new Dictionary<string, ItemStack>();
            var loose = new List<ItemStack>();
            try
            {
                for (int i = 0; i < poss.Count; i++)
                {
                    if (!BlastRules.RollsMergedDrop(hasEntity[i])) continue;   // v06r-security (SYS-1): already dropped by BreakBlock
                    if (rand.NextDouble() > chance) continue;
                    ItemStack[] drops = blocks[i].GetDrops(world, poss[i], null, 1f);
                    if (drops == null) continue;
                    foreach (ItemStack s in drops)
                    {
                        if (s?.Collectible == null || s.StackSize <= 0) continue;
                        if (s.Attributes != null && s.Attributes.Count > 0) { loose.Add(s); continue; }
                        string k = s.Class + s.Collectible.Code;
                        if (merged.TryGetValue(k, out ItemStack have)) have.StackSize += s.StackSize; else merged[k] = s.Clone();
                    }
                }
            }
            catch (Exception e) { world.Logger.Warning("[ModernArsenal] Block drops failed: {0}", e.Message); }

            int spawned = 0;
            var all = new List<ItemStack>(merged.Values);
            all.AddRange(loose);
            foreach (ItemStack s in all)
            {
                ItemStack rest = s;
                while (rest.StackSize > 0 && spawned < 24)
                {
                    int take = Math.Min(rest.StackSize, Math.Max(1, rest.Collectible.MaxStackSize));
                    ItemStack one = rest.Clone(); one.StackSize = take;
                    rest.StackSize -= take;
                    double a = rand.NextDouble() * Math.PI * 2;
                    double sp = 0.05 + rand.NextDouble() * 0.12;
                    world.SpawnItemEntity(one, center.AddCopy(0, 0.6, 0), new Vec3d(Math.Cos(a) * sp, 0.12 + rand.NextDouble() * 0.15, Math.Sin(a) * sp));
                    spawned++;
                }
            }
        }

        private static void SendFx(ICoreServerAPI sapi, Vec3d center, float power, BlockPos c, List<BlockPos> destroyed, List<Block> destroyedBlocks,
            List<(BlockPos pos, Block block)> chips, Random rand)
        {
            if (destroyed.Count == 0 && chips.Count == 0) return;
            var ids = new List<int>(); var offs = new List<int>(); var kinds = new List<int>();
            int n = destroyed.Count;
            int step = Math.Max(1, (int)Math.Ceiling(n / (double)MaxFxSamples));
            int start = n > 0 ? rand.Next(step) : 0;
            for (int i = start; i < n && ids.Count < MaxFxSamples; i += step)
            {
                ids.Add(destroyedBlocks[i].Id); offs.Add(destroyed[i].X - c.X); offs.Add(destroyed[i].Y - c.Y); offs.Add(destroyed[i].Z - c.Z); kinds.Add(0);
            }
            for (int i = 0; i < chips.Count && ids.Count < MaxFxSamples + 12; i += Math.Max(1, chips.Count / 10))
            {
                ids.Add(chips[i].block.Id); offs.Add(chips[i].pos.X - c.X); offs.Add(chips[i].pos.Y - c.Y); offs.Add(chips[i].pos.Z - c.Z); kinds.Add(1);
            }
            var pkt = new BlastFxPacket { X = center.X, Y = center.Y, Z = center.Z, Power = power, Ids = ids.ToArray(), Offs = offs.ToArray(), Kinds = kinds.ToArray() };
            var targets = new List<IServerPlayer>();
            foreach (IPlayer p in sapi.World.AllOnlinePlayers)
            {
                if (p is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing && sp.Entity != null && sp.Entity.Pos.DistanceTo(center) < FxRange) targets.Add(sp);
            }
            if (targets.Count > 0) sapi.Network.GetChannel(ArsenalIds.ChannelExplosives).SendPacket(pkt, targets.ToArray());
        }
    }
}
