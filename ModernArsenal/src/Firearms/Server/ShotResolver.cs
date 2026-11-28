using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>Outcome of one hitscan shot (all pellets).</summary>
    public class ShotOutcome
    {
        public Vec3d[] Ends;
        public ShotHitType[] Types;
        public bool AnyHit;
        public bool AnyHeadshot;
        public bool AnyKill;
    }

    /// <summary>
    /// SERVER hitscan: blocks (with plant pass-through and optional glass breaking), then entities up to the block hit, with
    /// Barrett-style penetration. Pellet damage is summed per entity into ONE ReceiveDamage call with IgnoreInvFrames
    /// (VS gives 500 ms invulnerability after a hit). Damage goes through ReceiveDamage with CauseEntity = shooter so the
    /// server's PvP rules and the attackcreatures/attackplayers privileges apply.
    /// </summary>
    public static class ShotResolver
    {
        internal sealed class Accum
        {
            public Entity Entity;
            public float Damage;
            public bool Head;
            public Vec3d HitRel;
        }

        public const float PenetrationFalloff = 0.7f;

        /// <summary>
        /// True when the target wears armour: a player with a worn armour piece in the head / body / leg armour slots, or a creature that
        /// declares <c>attributes.armoured: true</c> in its entity JSON (no vanilla creature does; the hook is for other mods).
        /// </summary>
        public static bool IsArmoured(Entity e)
        {
            if (e is EntityPlayer ep)
            {
                IInventory inv = ep.Player?.InventoryManager?.GetOwnInventory("character");
                if (inv == null) return false;
                for (int i = (int)EnumCharacterDressType.ArmorHead; i <= (int)EnumCharacterDressType.ArmorLegs; i++)
                {
                    ItemSlot s = inv[i];
                    ItemStack st = s?.Itemstack;
                    var sup = st?.Collectible?.GetCollectibleInterface<IWearableStatsSupplier>();
                    if (sup != null && sup.IsArmorType(s) && st.Collectible.GetRemainingDurability(st) > 0) return true;
                }
                return false;
            }
            return e?.Properties?.Attributes?["armoured"].AsBool(false) ?? false;
        }

        /// <summary>Headshot multiplier for this target: players get the extra PlayerHeadshotMult (never below 1, so a headshot is never worse than a body shot).</summary>
        internal static float HeadshotFactor(float mult, Entity target, ArsenalConfig cfg)
            => target is EntityPlayer ? System.Math.Max(1f, mult * cfg.PlayerHeadshotMult) : mult;

        public static ShotOutcome Resolve(ICoreServerAPI sapi, IServerPlayer player, FirearmStats stats, Vec3d origin, Vec3d[] dirs)
        {
            IWorldAccessor world = sapi.World;
            EntityPlayer shooter = player.Entity;
            ArsenalConfig cfg = ArsenalConfig.Current;
            FirearmProps props = stats.Base;

            var outcome = new ShotOutcome { Ends = new Vec3d[dirs.Length], Types = new ShotHitType[dirs.Length] };
            var acc = new Dictionary<long, Accum>();
            HashSet<BlockPos> glassToBreak = null;

            System.Func<BlockPos, bool> glassRule = null;
            if (cfg.BulletsBreakGlass)
            {
                // Respect land claims: glass in a claim the shooter may not build in stays solid.
                glassRule = pos => (world.Claims == null
                    || world.Claims.TestAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak) == EnumWorldAccessResponse.Granted)
                    && !Explosives.BlockDestruction.IsBlastProofAt(world, pos);   // v051: blast-proof glass (Backrooms) stays solid
            }

            var exclude = new HashSet<long>();
            // gore system (damage visuals): null (no work, no allocation) when nobody listens
            Gore.Shared.GoreShotContext gore = Gore.Fx.ShotGoreContext.Begin(sapi, player, stats, origin);

            // Block traces first; the entity candidates are then gathered ONCE for the whole shot (all pellets, all penetration steps).
            var traces = new BlockTraceResult[dirs.Length];
            double widest = 0;
            for (int i = 0; i < dirs.Length; i++)
            {
                traces[i] = ShotTracer.TraceBlocks(world, origin, dirs[i], stats.Range, glassRule);
                widest = Math.Max(widest, traces[i].Distance);
            }
            Vec3d mean = new Vec3d();
            foreach (Vec3d d in dirs) mean.Add(d);
            double ml = mean.Length();
            if (ml > 1e-6) { mean.X /= ml; mean.Y /= ml; mean.Z /= ml; } else mean = dirs[0];
            // The midpoint cylinder must cover every pellet's segment: widen by the pellets' angular spread.
            double spread = 0;
            foreach (Vec3d d in dirs) spread = Math.Max(spread, (d.SubCopy(mean.X, mean.Y, mean.Z)).Length());
            Entity[] candidates = ShotTracer.Candidates(world, origin, mean, widest + spread * widest + 1.0, shooter.EntityId);

            for (int i = 0; i < dirs.Length; i++)
            {
                Vec3d dir = dirs[i];
                BlockTraceResult bt = traces[i];
                double maxDist = bt.Distance;

                exclude.Clear();
                EntitySelection first = null;
                double firstDist = maxDist;
                int hits = 1 + Math.Max(0, stats.Penetration);   // hollow points never penetrate (stats.Penetration is 0 for them)
                int entHits = 0;
                for (int k = 0; k < hits; k++)
                {
                    EntitySelection esel = ShotTracer.TraceEntity(world, origin, dir, maxDist, shooter.EntityId, exclude, candidates);
                    if (esel?.Entity == null) break;
                    Entity target = esel.Entity;
                    exclude.Add(target.EntityId);

                    Vec3d hit = ShotTracer.HitPoint(esel);
                    double dist = origin.DistanceTo(hit);
                    if (k == 0) { first = esel; firstDist = dist; }

                    bool head = cfg.EnableHeadshots && ShotTracer.IsHeadshot(esel);
                    float dmg = stats.Damage
                                * ShotTracer.Falloff(dist, stats.FalloffStart, stats.Range, stats.MinDamageMult)
                                * (float)Math.Pow(PenetrationFalloff, k)
                                * (head ? HeadshotFactor(stats.HeadshotMult, target, cfg) : 1f);

                    if (!acc.TryGetValue(target.EntityId, out Accum a))
                    {
                        a = new Accum { Entity = target, HitRel = esel.HitPosition.Clone() };
                        acc[target.EntityId] = a;
                    }
                    a.Damage += dmg;
                    a.Head |= head;
                    entHits++;
                    if (gore != null) Gore.Fx.ShotGoreContext.Pellet(gore, target, esel, hit, dir, head, k, dist, i, dmg);
                }

                if (first != null)
                {
                    outcome.Ends[i] = ShotTracer.HitPoint(first);
                    outcome.Types[i] = ShotHitType.Entity;
                }
                else
                {
                    outcome.Ends[i] = bt.End;
                    outcome.Types[i] = bt.BlockSel != null ? ShotHitType.Block : ShotHitType.None;
                }

                if (gore != null && bt.BlockSel != null && entHits < hits) Gore.Fx.ShotGoreContext.Block(gore, bt, dir, i);

                if (bt.Glass != null)
                {
                    // Glass behind the first entity hit is shielded by it.
                    foreach (BlockPos gp in bt.Glass)
                    {
                        if (origin.DistanceTo(new Vec3d(gp.X + 0.5, gp.InternalY + 0.5, gp.Z + 0.5)) <= firstDist + 0.9)
                            (glassToBreak ??= new HashSet<BlockPos>()).Add(gp);
                    }
                }
            }

            // --- apply damage, one call per entity
            ApplyDamage(sapi, player, stats, acc.Values, gore, outcome);

            // v06-smallwins: near-miss startle along each pellet's path, on the candidates gathered above (bodies that were hit are skipped)
            if (cfg.NearMissStartles && (cfg.NoiseScaresAnimals || cfg.NoiseAttractsMobs))
            {
                try
                {
                    var startled = new HashSet<long>();
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        Vec3d end = outcome.Ends[i];
                        if (end == null) continue;
                        NoiseScare.CheckChord(world, shooter, candidates, acc.Keys, startled, origin.X, origin.Y, origin.Z, end.X, end.Y, end.Z, cfg.NoiseAttractsMobs, cfg.NoiseScaresAnimals);
                    }
                }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.nearmiss", "Near-miss check failed", e); }
            }

            // --- gore: corpse pass (dead bodies on the rays, they never stop the round), then one hand-off to the gore system
            if (gore != null)
            {
                try { Gore.Fx.ShotGoreContext.CorpsePass(world, gore, origin, dirs, outcome, shooter.EntityId); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gore-corpses", "Gore corpse pass failed", e); }
                Gore.Shared.GoreServerHooks.Shot(gore);
            }

            // --- glass
            BreakGlass(sapi, player, glassToBreak);

            return outcome;
        }

        /// <summary>v06r-gorebal: damage below this (HP, after every multiplier) is dropped: no marker, sound or reaction.</summary>
        public const float NegligibleDamage = 0.05f;
        public static bool IsNegligible(float dmg) => dmg < NegligibleDamage;

        /// <summary>Applies the summed damage of one shot (or one arrival batch of a simulated shot): one ReceiveDamage per entity.</summary>
        internal static void ApplyDamage(ICoreServerAPI sapi, IServerPlayer player, FirearmStats stats, IEnumerable<Accum> accs, Gore.Shared.GoreShotContext gore, ShotOutcome outcome)
        {
            EntityPlayer shooter = player.Entity;
            ArsenalConfig cfg = ArsenalConfig.Current;
            // ReceiveDamage runs every entity behavior of every installed mod: isolate each
            // call so one misbehaving creature cannot abort the shot (on a dedicated server a throw here disconnects the shooter).
            foreach (Accum a in accs)
            {
                Entity target = a.Entity;
                try
                {
                    float dmg = a.Damage;
                    if (target is EntityPlayer) dmg *= cfg.PlayerDamageMult;
                    dmg *= BossRules.Mult(target);   // v06-smallwins: BossDamageMult
                    // AP gets through armour better, hollow points worse (on top of the DamageTier gap VS armour applies itself)
                    if (stats.Ammo.ArmouredMult != 1f && IsArmoured(target)) dmg *= stats.Ammo.ArmouredMult;
                    if (dmg <= 0f) continue;
                    // v06r-gorebal (birdshot clarity, BAL-6): negligible damage (a lone pellet that barely scratches) gives no hit marker, no kill,
                    // no hurt reaction or hit sound and no wound: the target is not struck at all (gore treats it as a rejected hit)
                    if (IsNegligible(dmg)) { if (gore != null) Gore.Fx.ShotGoreContext.Result(gore, target, dmg, false, target.Alive); continue; }

                    var src = new DamageSource
                    {
                        Source = EnumDamageSource.Player,
                        SourceEntity = shooter,
                        CauseEntity = shooter,
                        Type = EnumDamageType.PiercingAttack,
                        HitPosition = a.HitRel,
                        DamageTier = Math.Max(0, stats.DamageTier),
                        KnockbackStrength = GameMath.Clamp(dmg / 25f, 0.1f, 1f),
                        IgnoreInvFrames = true,
                    };

                    bool wasAlive = target.Alive;
                    bool accepted = target.ReceiveDamage(src, dmg);
                    if (gore != null) Gore.Fx.ShotGoreContext.Result(gore, target, dmg, accepted, wasAlive);
                    if (accepted)
                    {
                        outcome.AnyHit = true;
                        outcome.AnyHeadshot |= a.Head;
                        if (wasAlive && !target.Alive) outcome.AnyKill = true;
                        if (stats.Ammo.Incendiary && cfg.IncendiaryIgnites && target.Alive) target.Ignite();   // vanilla burning state (12 s, 0.5 dmg/s)
                    }
                }
                catch (Exception e)
                {
                    SafeRun.Warn(sapi.Logger, "damage:" + target?.Code, "Damage to " + target?.Code + " failed (shot continues)", e);
                }
            }
        }

        /// <summary>Breaks the glass blocks a shot passed (they are re-checked: only glass is broken).</summary>
        internal static void BreakGlass(ICoreServerAPI sapi, IServerPlayer player, IEnumerable<BlockPos> glassToBreak)
        {
            IWorldAccessor world = sapi.World;
            if (glassToBreak != null)
            {
                foreach (BlockPos gp in glassToBreak)
                {
                    try
                    {
                        Block b = world.BlockAccessor.GetBlock(gp);
                        if (b?.BlockMaterial == EnumBlockMaterial.Glass) world.BlockAccessor.BreakBlock(gp, player, 0f);
                    }
                    catch (Exception e)
                    {
                        SafeRun.Warn(sapi.Logger, "glass", "Breaking glass at " + gp + " failed", e);
                    }
                }
            }
        }
    }
}
