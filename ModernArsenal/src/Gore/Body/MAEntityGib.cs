using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3. A severed part or meat chunk (<c>modernarsenal:gib</c>): a plain physics entity (passivephysics, no AI) drawn by
    /// <see cref="MAGibRenderer"/>. Right-click harvests it: the source creature's harvestable drops, rolled like vanilla and
    /// scaled by the piece's share of the body (the carcass lost the same share, so the totals match a normal harvest).
    /// It rots away (sinks and shrinks) after GibLifetimeSeconds. Persistent: survives save / load like any entity.
    /// </summary>
    public class MAEntityGib : Entity
    {
        // private keys (GoreIds holds the shared ones)
        internal const string AttrQuat = "ma:gibQ";
        internal const string AttrCenter = "ma:gibC";
        internal const string AttrScale = "ma:gibScale";
        internal const string AttrBox = "ma:gibBox";
        internal const string AttrFade = "ma:gibFade";
        /// <summary>Legacy (gibs saved before review-2026-12): age in loaded-tick seconds; read once to derive <see cref="AttrBorn"/>.</summary>
        internal const string AttrAge = "ma:gibAge";
        /// <summary>Spawn time, world calendar TotalHours (server Attributes).</summary>
        internal const string AttrBorn = "ma:gibBorn";
        internal const string AttrDropMult = "ma:gibDropMult";
        internal const string AttrHarvested = "ma:gibHarvested";
        /// <summary>Lifetime override in seconds (server Attributes; burst bits).</summary>
        internal const string AttrLife = "ma:gibLife";
        internal const float FadeSeconds = 2.5f;

        private bool registered;

        public override bool IsInteractable => !IsBurstBit;

        private int burstState;   // 0 unknown, 1 burst bit, 2 normal gib
        /// <summary>A small head-burst bit (part "burst:k"): cosmetic, short-lived, nothing to harvest.</summary>
        internal bool IsBurstBit
        {
            get
            {
                if (burstState == 0)
                {
                    string part = WatchedAttributes?.GetString(GoreIds.AttrGibPart);
                    if (part == null) return false;
                    burstState = part.StartsWith("burst", StringComparison.OrdinalIgnoreCase) ? 1 : 2;
                }
                return burstState == 1;
            }
        }
        public override bool ApplyGravity => true;

        public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
        {
            base.Initialize(properties, api, InChunkIndex3d);
            ApplyBox();
            if (api.Side == EnumAppSide.Server && !registered)
            {
                registered = true;
                GibRegistry.Current?.Add(this, IsBurstBit);
            }
        }

        private void ApplyBox()
        {
            float[] box = (WatchedAttributes[AttrBox] as FloatArrayAttribute)?.value;
            if (box == null || box.Length < 2) return;
            float len = GameMath.Clamp(box[0], 0.12f, 1.2f), h = GameMath.Clamp(box[1], 0.08f, 0.8f);
            SetCollisionBox(len, h);
            SetSelectionBox(Math.Max(len, 0.3f), Math.Max(h, 0.2f));
        }

        public override bool ShouldReceiveDamage(DamageSource damageSource, float damage) => false;

        public override void OnGameTick(float dt)
        {
            base.OnGameTick(dt);
            if (World.Side != EnumAppSide.Server || State == EnumEntityState.Despawned) return;
            float age = Age(dt);
            float own = Attributes.GetFloat(AttrLife);
            float life = own > 0 ? Math.Min(own, GoreSettings.Server.GibLifetimeSeconds) : GoreSettings.Server.GibLifetimeSeconds;
            if (age >= life - FadeSeconds && !WatchedAttributes.GetBool(AttrFade))
            {
                WatchedAttributes.SetBool(AttrFade, true);
                WatchedAttributes.MarkPathDirty(AttrFade);
            }
            if (age >= life || Pos.InternalY < -10) (World as IServerWorldAccessor)?.DespawnEntity(this, new EntityDespawnData { Reason = EnumDespawnReason.Expire });
        }

        /// <summary>
        /// review-2026-12: the age in real seconds, measured on the world calendar from the spawn time (<see cref="AttrBorn"/>), so
        /// a gib that spent its life in an unloaded chunk expires on its first tick after the reload instead of starting over.
        /// A gib saved before this has only the loaded-tick age (<see cref="AttrAge"/>): its spawn time is derived from that once.
        /// </summary>
        private float Age(float dt)
        {
            IGameCalendar cal = World.Calendar;
            if (cal == null)
            {
                float a = Attributes.GetFloat(AttrAge) + dt;
                Attributes.SetFloat(AttrAge, a);
                return a;
            }
            double now = cal.TotalHours;
            float speed = cal.SpeedOfTime, mul = cal.CalendarSpeedMul;
            if (!Attributes.HasAttribute(AttrBorn)) Attributes.SetDouble(AttrBorn, BornHours(now, Attributes.GetFloat(AttrAge), speed, mul));
            float age = AgeSeconds(now, Attributes.GetDouble(AttrBorn), speed, mul);
            if (age < 0) { Attributes.SetDouble(AttrBorn, now); age = 0; }   // the calendar was set back
            return age;
        }

        /// <summary>In-game seconds per real second (vanilla default 60 x 0.5 = 30), never below a tiny positive value.</summary>
        internal static double GameSecondsPerRealSecond(float speedOfTime, float calendarSpeedMul) => Math.Max(1e-3, (double)speedOfTime * calendarSpeedMul);

        /// <summary>Real seconds since <paramref name="bornHours"/> (calendar TotalHours) at <paramref name="nowHours"/>.</summary>
        internal static float AgeSeconds(double nowHours, double bornHours, float speedOfTime, float calendarSpeedMul)
            => (float)((nowHours - bornHours) * 3600.0 / GameSecondsPerRealSecond(speedOfTime, calendarSpeedMul));

        /// <summary>The calendar spawn time of a piece that is <paramref name="ageSeconds"/> real seconds old now.</summary>
        internal static double BornHours(double nowHours, float ageSeconds, float speedOfTime, float calendarSpeedMul)
            => nowHours - Math.Max(0f, ageSeconds) * GameSecondsPerRealSecond(speedOfTime, calendarSpeedMul) / 3600.0;

        public override void OnEntityDespawn(EntityDespawnData despawn)
        {
            if (World?.Side == EnumAppSide.Server) GibRegistry.Current?.Remove(EntityId);
            registered = false;
            base.OnEntityDespawn(despawn);
        }

        public override void OnInteract(EntityAgent byEntity, ItemSlot itemslot, Vec3d hitPosition, EnumInteractMode mode)
        {
            base.OnInteract(byEntity, itemslot, hitPosition, mode);
            if (mode != EnumInteractMode.Interact || World.Side != EnumAppSide.Server || !(byEntity is EntityPlayer ep)) return;
            if (byEntity.Pos.DistanceTo(Pos) > 6) return;
            try { Harvest(ep); }
            catch (Exception e) { SafeRun.Warn(World.Logger, "server.gore-gibharvest", "Gore: harvesting a gib failed", e); }
        }

        public override WorldInteraction[] GetInteractionHelp(IClientWorldAccessor world, EntitySelection es, IClientPlayer player)
        {
            return new[]
            {
                new WorldInteraction { ActionLangCode = "modernarsenal:gore-gib-harvest", MouseButton = EnumMouseButton.Right },
            };
        }

        public override string GetName()
        {
            string part = WatchedAttributes.GetString(GoreIds.AttrGibPart) ?? "";
            string src = WatchedAttributes.GetString(GoreIds.AttrGibSourceCode);
            string creature = "";
            if (src != null)
            {
                var loc = new AssetLocation(src);
                creature = Lang.GetMatching(loc.Domain + ":item-creature-" + loc.Path);
                if (creature == loc.Domain + ":item-creature-" + loc.Path) creature = loc.Path;
            }
            string kind = PartKind(part);
            return T("gore-gib-name", "{0} ({1})", creature, T("gore-gib-part-" + kind, kind));
        }

        public override string GetInfoText()
        {
            var sb = new StringBuilder();
            sb.AppendLine(T("gore-gib-info", "Right-click to harvest this piece."));
            if (WatchedAttributes.GetBool(AttrFade)) sb.AppendLine(T("gore-gib-rotting", "It is rotting away."));
            return sb.ToString();
        }

        /// <summary>
        /// Translated text with an English fallback (the gore-gib-* keys are in lang/en.json; the fallback only guards against a
        /// missing or broken lang file, the piece must never show a raw key).
        /// </summary>
        internal static string T(string key, string fallback, params object[] args)
        {
            string s = Lang.GetIfExists("modernarsenal:" + key, args);
            if (s != null) return s;
            try { return args == null || args.Length == 0 ? fallback : string.Format(fallback, args); }
            catch (FormatException) { return fallback; }
        }

        /// <summary>Lang key suffix for a part code: head, leg, arm, tail, wing, chunk, part.</summary>
        internal static string PartKind(string part)
        {
            if (string.IsNullOrEmpty(part)) return "part";
            string p = part.ToLowerInvariant();
            if (p.StartsWith("chunk")) return "chunk";
            if (p.StartsWith("head")) return "head";
            if (p.StartsWith("leg")) return "leg";
            if (p.StartsWith("arm")) return "arm";
            if (p.StartsWith("wing")) return "wing";
            if (p.StartsWith("tail")) return "tail";
            if (p.StartsWith("limb")) return "leg";
            return "part";
        }

        // ================================================================== harvest (server)

        private static readonly Dictionary<string, BlockDropItemStack[]> dropCache = new Dictionary<string, BlockDropItemStack[]>();

        private void Harvest(EntityPlayer byEntity)
        {
            if (Attributes.GetBool(AttrHarvested) || State == EnumEntityState.Despawned) return;
            Attributes.SetBool(AttrHarvested, true);
            IPlayer player = World.PlayerByUid(byEntity.PlayerUID);
            List<ItemStack> stacks = RollHarvest(byEntity, player);
            int given = 0;
            foreach (ItemStack st in stacks) { given += st.StackSize; Give(player, st); }
            ModernArsenal.Shared.SoundUtil.PlayTunedAt(World, new AssetLocation("game:sounds/effect/squish1"), this, null, true, 12f, 0.8f);
            World.Logger.Audit("[ModernArsenal] Gore: {0} harvested gib {1} of {2} (share {3:0.000}): {4} item(s)", byEntity.GetName(),
                WatchedAttributes.GetString(GoreIds.AttrGibPart), WatchedAttributes.GetString(GoreIds.AttrGibSourceCode), Attributes.GetFloat(GoreIds.AttrGibShare), given);
            (World as IServerWorldAccessor)?.DespawnEntity(this, new EntityDespawnData { Reason = EnumDespawnReason.PickedUp });
        }

        /// <summary>
        /// What this piece yields: the source's harvestable drops rolled the vanilla way (dropQuantityMultiplier of the carcass x the
        /// player's animalLootDropRate x animal weight for food, Tool restrictions), each scaled by share x GibHarvestMult with
        /// stochastic rounding. Server only; nothing is given or removed.
        /// </summary>
        internal List<ItemStack> RollHarvest(EntityPlayer byEntity, IPlayer player)
        {
            var result = new List<ItemStack>();
            string code = WatchedAttributes.GetString(GoreIds.AttrGibSourceCode);
            EntityProperties type = code != null ? World.GetEntityType(new AssetLocation(code)) : null;
            BlockDropItemStack[] drops = type != null ? DropsFor(World, type) : null;
            float share = Attributes.GetFloat(GoreIds.AttrGibShare);
            float yield = share * GameMath.Clamp(GoreSettings.Server.GibHarvestMult, 0f, 1f);
            if (drops == null || yield <= 0) return result;
            bool mech = type.Attributes?["isMechanical"].AsBool() ?? false;
            float mult = Attributes.GetFloat(AttrDropMult, 1f) * (mech || byEntity == null ? 1f : byEntity.Stats.GetBlended("animalLootDropRate"));
            float weight = Attributes.GetFloat(GoreIds.AttrGibAnimalWeight, 1f);
            foreach (BlockDropItemStack d in drops)
            {
                if (d?.ResolvedItemstack == null) continue;
                if (d.Tool.HasValue && (player == null || d.Tool != player.InventoryManager.ActiveTool)) continue;
                float m = mult;
                if (d.DropModbyStat != null && byEntity != null) m *= byEntity.Stats.GetBlended(d.DropModbyStat);
                if (IsFood(d.ResolvedItemstack, byEntity)) m *= weight;
                // vanilla roll for the whole body, then this piece's share of it (stochastic rounding keeps the expected total)
                ItemStack st = d.GetNextItemStack(m);
                if (st == null || st.StackSize <= 0) continue;
                int n = BodyMath.StochasticRound(st.StackSize * yield, World.Rand);
                if (n > 0)
                {
                    if (st.Collectible is IResolvableCollectible rc)
                    {
                        var dummy = new DummySlot(st);
                        rc.Resolve(dummy, World);
                        st = dummy.Itemstack ?? st;
                    }
                    st.StackSize = n;
                    result.Add(st);
                }
                if (d.LastDrop) break;
            }
            return result;
        }

        /// <summary>Gib cap eviction: the piece's harvest is rolled for nobody in particular and dropped where it lies, so the carcass's share is not lost.</summary>
        internal void DropHarvestOnGround()
        {
            if (World?.Side != EnumAppSide.Server || Attributes.GetBool(AttrHarvested) || State == EnumEntityState.Despawned) return;
            Attributes.SetBool(AttrHarvested, true);
            try { foreach (ItemStack st in RollHarvest(null, null)) Give(null, st); }
            catch (Exception ex) { SafeRun.Warn(World.Logger, "server.gore-gibcap-drop", "Gore: dropping an evicted gib's harvest failed", ex); }
        }

        /// <summary>Debug (/arsenal gore harvesttest): harvests the piece as the player (items given) and returns what it gave.</summary>
        internal List<ItemStack> HarvestForTest(EntityPlayer byEntity)
        {
            if (Attributes.GetBool(AttrHarvested) || State == EnumEntityState.Despawned) return new List<ItemStack>();
            Attributes.SetBool(AttrHarvested, true);
            IPlayer player = World.PlayerByUid(byEntity.PlayerUID);
            List<ItemStack> stacks = RollHarvest(byEntity, player);
            foreach (ItemStack st in stacks) Give(player, st.Clone());
            (World as IServerWorldAccessor)?.DespawnEntity(this, new EntityDespawnData { Reason = EnumDespawnReason.PickedUp });
            return stacks;
        }

        private void Give(IPlayer player, ItemStack st)
        {
            while (st.StackSize > 0)
            {
                ItemStack part = st.Clone();
                part.StackSize = Math.Min(st.StackSize, Math.Max(1, st.Collectible.MaxStackSize));
                st.StackSize -= part.StackSize;
                bool all = player?.InventoryManager != null && player.InventoryManager.TryGiveItemstack(part, true) && part.StackSize <= 0;
                if (!all && part.StackSize > 0) World.SpawnItemEntity(part, Pos.XYZ.Add(0, 0.2, 0));
            }
        }

        private bool IsFood(ItemStack st, EntityAgent forEntity)
        {
            try
            {
                if (st.Collectible.GetNutritionProperties(World, st, forEntity) != null) return true;
                CombustibleProperties cp = st.Collectible.GetCombustibleProperties(World, st, null);
                ItemStack smelted = cp?.SmeltedStack?.ResolvedItemstack;
                return smelted != null && smelted.Collectible.GetNutritionProperties(World, smelted, forEntity) != null;
            }
            catch (Exception) { return false; }
        }

        /// <summary>The source type's harvestable drops (server JSON), resolved once per entity code.</summary>
        internal static BlockDropItemStack[] DropsFor(IWorldAccessor world, EntityProperties type)
        {
            string key = type.Code.ToString();
            lock (dropCache)
            {
                if (dropCache.TryGetValue(key, out BlockDropItemStack[] hit)) return hit;
                BlockDropItemStack[] drops = null;
                JsonObject[] beh = type.Server?.BehaviorsAsJsonObj;
                if (beh != null)
                {
                    foreach (JsonObject b in beh)
                    {
                        if (b?["code"].AsString() != "harvestable") continue;
                        try { drops = b["drops"].AsObject<BlockDropItemStack[]>(); }
                        catch (Exception) { drops = null; }
                        break;
                    }
                }
                if (drops != null)
                {
                    var ok = new List<BlockDropItemStack>(drops.Length);
                    foreach (BlockDropItemStack d in drops)
                    {
                        if (d == null) continue;
                        try { if (d.Resolve(world, "gore gib", type.Code)) ok.Add(d); }
                        catch (Exception) { }
                    }
                    drops = ok.ToArray();
                }
                dropCache[key] = drops;
                return drops;
            }
        }

        internal static void ClearCaches() { lock (dropCache) dropCache.Clear(); }

        // ================================================================== spawning (server)

        internal static MAEntityGib Spawn(ICoreServerAPI sapi, GibSpawn s)
        {
            EntityProperties type = sapi.World.GetEntityType(new AssetLocation(GoreIds.GibEntityCode));
            if (type == null || s?.Source == null) return null;
            if (!(sapi.World.ClassRegistry.CreateEntity(type) is MAEntityGib gib)) return null;
            Entity src = s.Source;
            ITreeAttribute wa = gib.WatchedAttributes;
            wa.SetLong(GoreIds.AttrGibSourceId, src.EntityId);
            wa.SetString(GoreIds.AttrGibSourceCode, src.Code.ToString());
            wa.SetInt(GoreIds.AttrGibTexIndex, src.WatchedAttributes.GetInt("textureIndex"));
            wa.SetString(GoreIds.AttrGibPart, s.Part);
            wa.SetString(GoreIds.AttrGibRootPath, s.RootPath ?? "");
            wa.SetString(GoreIds.AttrGibMaterial, GoreMaterialTable.Current.Resolve(src)?.Code ?? "blood");
            wa.SetInt(GoreIds.AttrGibSeed, s.Seed);
            wa[AttrQuat] = new FloatArrayAttribute(s.Quat ?? new[] { 0f, 0f, 0f, 1f });
            wa[AttrCenter] = new FloatArrayAttribute(s.Center ?? new float[3]);
            wa.SetFloat(AttrScale, s.Scale);
            // collision box: the piece lying flat (longest horizontal extent, smallest extent as height)
            float[] ext = s.Extent ?? new[] { 0.3f, 0.2f, 0.3f };
            float mx = Math.Max(ext[0], Math.Max(ext[1], ext[2])), mn = Math.Min(ext[0], Math.Min(ext[1], ext[2]));
            float boxLen = GameMath.Clamp(mx * 0.6f, 0.14f, 0.9f), boxH = GameMath.Clamp(mn * 0.9f, 0.08f, 0.45f);
            wa[AttrBox] = new FloatArrayAttribute(new[] { boxLen, boxH });

            gib.Attributes.SetFloat(GoreIds.AttrGibShare, s.Share);
            if (s.Life > 0) gib.Attributes.SetFloat(AttrLife, s.Life);
            if (sapi.World.Calendar != null) gib.Attributes.SetDouble(AttrBorn, sapi.World.Calendar.TotalHours);
            gib.Attributes.SetFloat(GoreIds.AttrGibAnimalWeight, src.WatchedAttributes.GetFloat("animalWeight", 1f));
            gib.Attributes.SetFloat(AttrDropMult, DeathDropMult(src));

            double y = s.World.Y - boxH * 0.5;
            y = Math.Max(y, src.Pos.InternalY + 0.1);
            gib.Pos.SetPosWithDimension(new Vec3d(s.World.X, y, s.World.Z));
            if (s.Motion != null) gib.Pos.Motion.Set(s.Motion);
            gib.Pos.Yaw = 0;
            sapi.World.SpawnPriorityEntity(gib);
            return gib;
        }

        /// <summary>The vanilla dropQuantityMultiplier of a carcass (crushed 0.5, acid 0.25, killed by a creature: its deathByMultiplier).</summary>
        private static float DeathDropMult(Entity src)
        {
            ITreeAttribute wa = src.WatchedAttributes;
            if ((wa.HasAttribute("deathReason") && wa.GetInt("deathReason") == 2) || (wa.HasAttribute("deathDamageType") && wa.GetInt("deathDamageType") == 9)) return 0.5f;
            if (wa.HasAttribute("deathDamageType") && wa.GetInt("deathDamageType") == 14) return 0.25f;
            string by = wa.GetString("deathByEntity");
            if (by != null && !wa.HasAttribute("deathByPlayer"))
                return src.World.GetEntityType(new AssetLocation(by))?.Attributes?["deathByMultiplier"]?.AsFloat(0.4f) ?? 0.4f;
            return 1f;
        }
    }
}
