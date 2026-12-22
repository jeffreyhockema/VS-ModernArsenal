using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3. <c>/arsenal gore ...</c> server debug (privilege controlserver): <c>info</c>, <c>sever &lt;part|all&gt;</c> and <c>gib</c>
    /// on the looked-at entity, <c>clear [radius]</c>, <c>pose shadow|rest</c> (risk #1 switch) and <c>harvestsim &lt;code&gt; [runs]</c>
    /// (Monte-Carlo check that gib shares + the reduced carcass add up to a normal harvest).
    /// </summary>
    internal static class GoreBodyCommands
    {
        private static string L(string key, params object[] args) => Lang.Get("modernarsenal:" + key, args);

        public static void Register(ICoreServerAPI sapi, System.Func<BodyServer> body)
        {
            CommandArgumentParsers p = sapi.ChatCommands.Parsers;
            IChatCommand root = sapi.ChatCommands.GetOrCreate("arsenal");
            // The server refuses to run a command whose ROOT has no privilege ("Incomplete command"), even when every
            // subcommand sets its own: give the bare root the harmless chat privilege (subcommands keep their own).
            if (root.Incomplete) root.RequiresPrivilege(Privilege.chat);
            root.BeginSubCommand("gore")
                    .WithDescription(L("cmd-gore-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .BeginSubCommand("info")
                        .WithDescription(L("cmd-gore-info-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .RequiresPlayer()
                        .HandleWith(a => Run(a, e => body()?.DebugInfo(e) ?? "gore body system not running", sapi))
                    .EndSubCommand()
                    .BeginSubCommand("sever")
                        .WithDescription(L("cmd-gore-sever-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .RequiresPlayer()
                        .WithArgs(p.OptionalWord("part"))
                        .HandleWith(a => Run(a, e => body()?.DebugSever(e, (a[0] as string) ?? "all") ?? "gore body system not running", sapi))
                    .EndSubCommand()
                    .BeginSubCommand("gib")
                        .WithDescription(L("cmd-gore-gib-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .RequiresPlayer()
                        .HandleWith(a => Run(a, e => body()?.DebugGib(e) ?? "gore body system not running", sapi))
                    .EndSubCommand()
                    .BeginSubCommand("clear")
                        .WithDescription(L("cmd-gore-clear-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .RequiresPlayer()
                        .WithArgs(p.OptionalInt("radius", 32))
                        .HandleWith(a => Clear(sapi, a))
                    .EndSubCommand()
                    .BeginSubCommand("pose")
                        .WithDescription(L("cmd-gore-pose-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .WithArgs(p.OptionalWordRange("mode", "shadow", "rest"))
                        .HandleWith(a =>
                        {
                            string m = a[0] as string;
                            if (m != null) ServerPose.UseShadowAnimator = m == "shadow";
                            return TextCommandResult.Success("server pose for living creatures: " + (ServerPose.UseShadowAnimator ? "shadow animator" : "rest pose"));
                        })
                    .EndSubCommand()
                    .BeginSubCommand("harvesttest")
                        .WithDescription(L("cmd-gore-harvesttest-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .RequiresPlayer()
                        .WithArgs(p.OptionalInt("radius", 16))
                        .HandleWith(a => HarvestTest(sapi, a))
                    .EndSubCommand()
                    .BeginSubCommand("selftest")
                        .WithDescription(L("cmd-gore-selftest-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .RequiresPlayer()
                        .HandleWith(a => SelfTest(sapi, body(), a))
                    .EndSubCommand()
                    .BeginSubCommand("raygrid")
                        .WithDescription(L("cmd-gore-raygrid-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .RequiresPlayer()
                        .WithArgs(p.OptionalInt("grid", 12), p.OptionalWordRange("detail", "brief", "elements", "self"))
                        .HandleWith(a =>
                        {
                            // "self": the calling player's own body (players are a required target too)
                            if ((a[1] as string) == "self")
                            {
                                Entity me = (a.Caller.Player as IServerPlayer)?.Entity;
                                return me == null ? TextCommandResult.Error("no player") : TextCommandResult.Success(body()?.DebugRayGrid(me, (int)a[0], true) ?? "gore body system not running");
                            }
                            return Run(a, e => body()?.DebugRayGrid(e, (int)a[0], (a[1] as string) == "elements") ?? "gore body system not running", sapi);
                        })
                    .EndSubCommand()
                    .BeginSubCommand("harvestsim")
                        .WithDescription(L("cmd-gore-harvestsim-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .WithArgs(p.Word("entitycode"), p.OptionalInt("runs", 2000))
                        .HandleWith(a => HarvestSim(sapi, a[0] as string, (int)a[1]))
                    .EndSubCommand()
                .EndSubCommand();
        }

        private static TextCommandResult Run(TextCommandCallingArgs a, System.Func<Entity, string> f, ICoreServerAPI sapi)
        {
            Entity e = LookedAt(sapi, a.Caller.Player as IServerPlayer);
            if (e == null) return TextCommandResult.Error("look at a creature (within 16 blocks)");
            try { return TextCommandResult.Success(f(e)); }
            catch (Exception ex) { return TextCommandResult.Error("failed: " + ex.Message); }
        }

        internal static Entity LookedAt(ICoreServerAPI sapi, IServerPlayer plr)
        {
            if (plr?.Entity == null) return null;
            Entity sel = plr.CurrentEntitySelection?.Entity;
            if (sel != null && !(sel is MAEntityGib)) return sel;
            EntityPlayer pe = plr.Entity;
            Vec3d eye = pe.Pos.XYZ.Add(pe.LocalEyePos);
            Vec3d dir = Vec3d.Zero.AheadCopy(1.0, pe.Pos.Pitch, pe.Pos.Yaw);
            BlockSelection bsel = null;
            EntitySelection esel = null;
            sapi.World.RayTraceForSelection(eye, eye.AddCopy(dir.X * 16, dir.Y * 16, dir.Z * 16), ref bsel, ref esel, null,
                x => x.EntityId != pe.EntityId && !(x is MAEntityGib) && x.GetBehavior<EntityBehaviorGore>() != null);
            if (esel?.Entity != null) return esel.Entity;
            // nothing exactly under the crosshair (a corpse lies low): the gore-capable body closest to the look ray
            Entity best = null;
            double bestD = 1.5;
            foreach (Entity x in sapi.World.GetEntitiesAround(eye, 16, 16, x => x.EntityId != pe.EntityId && !(x is MAEntityGib) && x.GetBehavior<EntityBehaviorGore>() != null))
            {
                Cuboidf sb = x.SelectionBox;
                double cx = x.Pos.X - eye.X, cy = x.Pos.InternalY + (sb != null ? (sb.Y1 + sb.Y2) * 0.5 : 0.5) - eye.Y, cz = x.Pos.Z - eye.Z;
                double t = cx * dir.X + cy * dir.Y + cz * dir.Z;
                if (t < 0 || t > 16) continue;
                double px = cx - dir.X * t, py = cy - dir.Y * t, pz = cz - dir.Z * t;
                double d = Math.Sqrt(px * px + py * py + pz * pz);
                if (d < bestD) { bestD = d; best = x; }
            }
            if (best != null) return best;
            // last resort (the server's copy of the look direction can lag the client): the nearest body within 8 blocks
            double bestDist = 8;
            foreach (Entity x in sapi.World.GetEntitiesAround(pe.Pos.XYZ, 8, 8, x => x.EntityId != pe.EntityId && !(x is MAEntityGib) && !(x is EntityPlayer) && x.GetBehavior<EntityBehaviorGore>() != null))
            {
                double d = x.Pos.DistanceTo(pe.Pos);
                if (d < bestDist) { bestDist = d; best = x; }
            }
            return best;
        }

        private static TextCommandResult Clear(ICoreServerAPI sapi, TextCommandCallingArgs a)
        {
            EntityPlayer pe = (a.Caller.Player as IServerPlayer)?.Entity;
            if (pe == null) return TextCommandResult.Error("no player");
            int r = Math.Max(1, (int)a[0]);
            int gibs = 0, bodies = 0;
            Entity[] around = sapi.World.GetEntitiesAround(pe.Pos.XYZ, r, r, x => x is MAEntityGib || x.GetBehavior<EntityBehaviorGore>() != null);
            foreach (Entity x in around)
            {
                if (x is MAEntityGib) { sapi.World.DespawnEntity(x, new EntityDespawnData { Reason = EnumDespawnReason.Removed }); gibs++; continue; }
                bool any = x.WatchedAttributes.HasAttribute(GoreIds.AttrWounds) || x.WatchedAttributes.HasAttribute(GoreIds.AttrSevered);
                GoreAttr.ClearWounds(x);
                if (x.WatchedAttributes.HasAttribute(GoreIds.AttrSevered))
                {
                    x.WatchedAttributes.RemoveAttribute(GoreIds.AttrSevered);
                    x.WatchedAttributes.MarkPathDirty(GoreIds.AttrSevered);
                }
                if (any) bodies++;
            }
            return TextCommandResult.Success(string.Format("removed {0} gibs, cleared {1} bodies", gibs, bodies));
        }

        /// <summary>
        /// Rolls the type's harvestable drops <paramref name="runs"/> times the vanilla way (baseline) and the gore way (every part
        /// severed into a gib that yields share x roll with stochastic rounding, the carcass scaled by 1 - sum(shares)) and
        /// prints both averages per item. They match within sampling noise when the harvest is conserved.
        /// </summary>
        private static TextCommandResult HarvestSim(ICoreServerAPI sapi, string code, int runs)
        {
            if (string.IsNullOrEmpty(code)) return TextCommandResult.Error("entity code needed");
            EntityProperties type = sapi.World.GetEntityType(new AssetLocation(code));
            if (type == null) return TextCommandResult.Error("unknown entity " + code);
            BlockDropItemStack[] drops = MAEntityGib.DropsFor(sapi.World, type);
            if (drops == null || drops.Length == 0) return TextCommandResult.Error(code + " has no harvestable drops");
            runs = GameMath.Clamp(runs, 10, 200000);
            // shares from the part map of the type's shape (no entity needed: match by shape location)
            float[] shares = SharesFor(type);
            float sum = 0;
            foreach (float s in shares) sum += s;
            float carcass = Math.Max(0, 1 - sum);
            var rand = sapi.World.Rand;
            var vanilla = new Dictionary<string, double>();
            var gore = new Dictionary<string, double>();
            for (int i = 0; i < runs; i++)
            {
                foreach (BlockDropItemStack d in drops)
                {
                    if (d?.ResolvedItemstack == null || d.Tool.HasValue) continue;
                    string key = d.ResolvedItemstack.Collectible.Code.ToShortString();
                    ItemStack v = d.GetNextItemStack(1f);
                    if (v != null) vanilla[key] = (vanilla.TryGetValue(key, out double a) ? a : 0) + v.StackSize;
                    // carcass: one vanilla roll, scaled (HarvestAdjuster)
                    ItemStack c = d.GetNextItemStack(1f);
                    double total = c != null ? BodyMath.StochasticRound(c.StackSize * carcass, rand) : 0;
                    // gibs: one vanilla roll each, times the share (MAEntityGib.Harvest)
                    foreach (float s in shares)
                    {
                        ItemStack g = d.GetNextItemStack(1f);
                        if (g != null) total += BodyMath.StochasticRound(g.StackSize * s, rand);
                    }
                    gore[key] = (gore.TryGetValue(key, out double b) ? b : 0) + total;
                }
            }
            var sb = new StringBuilder();
            sb.AppendFormat("{0}: {1} runs, {2} parts (sum of shares {3:0.00}, carcass keeps {4:0.00})\n", code, runs, shares.Length, sum, carcass);
            foreach (var kv in vanilla)
            {
                double g = gore.TryGetValue(kv.Key, out double x) ? x : 0;
                sb.AppendFormat("  {0}: vanilla {1:0.000} / gore {2:0.000} per body ({3:+0.0;-0.0}%)\n", kv.Key, kv.Value / runs, g / runs, kv.Value > 0 ? (g - kv.Value) / kv.Value * 100 : 0);
            }
            sapi.Logger.Notification("[ModernArsenal] Gore harvestsim " + sb.ToString().Replace("\n", " | "));
            return TextCommandResult.Success(sb.ToString());
        }

        /// <summary>
        /// Harvests every carcass (vanilla SetHarvested: GenerateDrops + the magore listener) and every gib within the radius as
        /// the calling player and prints carcass + gib totals per item next to the vanilla average for that many bodies.
        /// </summary>
        private static TextCommandResult HarvestTest(ICoreServerAPI sapi, TextCommandCallingArgs a)
        {
            IServerPlayer plr = a.Caller.Player as IServerPlayer;
            EntityPlayer pe = plr?.Entity;
            if (pe == null) return TextCommandResult.Error("no player");
            int r = Math.Max(1, (int)a[0]);
            var corpse = new Dictionary<string, int>();
            var gibs = new Dictionary<string, int>();
            var bodies = new Dictionary<string, int>();
            int nGibs = 0, nCosmetic = 0, nOpened = 0;
            foreach (Entity x in sapi.World.GetEntitiesAround(pe.Pos.XYZ, r, r, x => x is MAEntityGib || (!x.Alive && x.GetBehavior<EntityBehaviorGore>() != null)))
            {
                if (x is MAEntityGib g)
                {
                    // review-2026-12: pieces cut off an opened carcass carry share 0 (BodyServer.CutShare) and must give nothing
                    if (!g.IsBurstBit && g.Attributes.GetFloat(GoreIds.AttrGibShare) <= 0) nCosmetic++;
                    foreach (ItemStack st in g.HarvestForTest(pe)) Add(gibs, st);
                    nGibs++;
                    continue;
                }
                var hv = x.GetBehavior<Vintagestory.GameContent.EntityBehaviorHarvestable>();
                if (hv == null) continue;
                if (hv.IsHarvested) { nOpened++; continue; }
                bodies[x.Code.ToString()] = (bodies.TryGetValue(x.Code.ToString(), out int c) ? c : 0) + 1;
                hv.SetHarvested(plr);
                for (int i = 0; i < hv.Inventory.Count; i++) if (hv.Inventory[i]?.Itemstack != null) Add(corpse, hv.Inventory[i].Itemstack);
            }
            var sb = new StringBuilder();
            sb.AppendFormat("harvested {0} carcass(es) and {1} gib(s)", Sum(bodies), nGibs).AppendLine();
            if (nCosmetic > 0 || nOpened > 0)
                sb.AppendFormat("  ({0} cosmetic gib(s) from opened carcasses, share 0; {1} carcass(es) already opened, skipped)", nCosmetic, nOpened).AppendLine();
            var keys = new HashSet<string>(corpse.Keys);
            keys.UnionWith(gibs.Keys);
            foreach (string k in keys)
            {
                int c = corpse.TryGetValue(k, out int cv) ? cv : 0, g = gibs.TryGetValue(k, out int gv) ? gv : 0;
                sb.AppendFormat("  {0}: carcass {1} + gibs {2} = {3}", k, c, g, c + g).AppendLine();
            }
            sapi.Logger.Notification("[ModernArsenal] Gore harvesttest " + sb.ToString().Replace(Environment.NewLine, " | "));
            return TextCommandResult.Success(sb.ToString());
        }

        private static void Add(Dictionary<string, int> into, ItemStack st)
        {
            string k = st.Collectible.Code.ToShortString();
            into[k] = (into.TryGetValue(k, out int v) ? v : 0) + st.StackSize;
        }

        private static int Sum(Dictionary<string, int> d) { int n = 0; foreach (int v in d.Values) n += v; return n; }

        /// <summary>
        /// Guard check on the calling player: a fake killing .50 BMG headshot and a direct rocket hit go through the real
        /// IGoreBodyServer code; the player must get wounds but never a severed part or a gib.
        /// </summary>
        private static TextCommandResult SelfTest(ICoreServerAPI sapi, BodyServer body, TextCommandCallingArgs a)
        {
            IServerPlayer plr = a.Caller.Player as IServerPlayer;
            EntityPlayer pe = plr?.Entity;
            if (pe == null || body == null) return TextCommandResult.Error("no player / body system");
            GoreMaterial mat = GoreMaterialTable.Current.Resolve(pe) ?? GoreMaterialTable.Current.Get("blood");
            CaliberProfile prof = CaliberProfileTable.Current.For("50bmg", "fmj");
            Vec3d fwd = Vec3d.Zero.AheadCopy(1.0, GameMath.PI, pe.BodyYaw + GameMath.PIHALF);
            var ctx = new GoreShotContext { Sapi = sapi, Shooter = plr, Origin = pe.Pos.XYZ.Add(fwd.X * 5, 1.6, fwd.Z * 5) };
            var hit = new GoreEntityHit { Entity = pe, Accepted = true, WasAlive = true, Killed = true, Damage = 45 };
            hit.Pellets.Add(new GorePelletHit { HitRel = new Vec3d(0, pe.LocalEyePos.Y - 0.05, 0), HitWorld = pe.Pos.XYZ.Add(0, pe.LocalEyePos.Y, 0), Dir = new Vec3d(-fwd.X, 0, -fwd.Z), Head = true, Distance = 5, Damage = 45 });
            hit.Pellets.Add(new GorePelletHit { HitRel = new Vec3d(0, 1.0, 0), HitWorld = pe.Pos.XYZ.Add(0, 1.0, 0), Dir = new Vec3d(-fwd.X, 0, -fwd.Z), Distance = 5, Damage = 45, Pellet = 1 });
            GoreBodyOutcome o1 = body.OnBulletHit(ctx, hit, prof, mat);
            var blast = new GoreExplosionContext { Sapi = sapi, Center = pe.Pos.XYZ.Add(fwd.X * 1.5, 1, fwd.Z * 1.5), InjureRadius = 5, CenterDamage = 30 };
            GoreBodyOutcome o2 = body.OnExplosionHit(blast, new GoreExplosionHit { Entity = pe, Damage = 40, Falloff = 1, Distance = 1.5, WasAlive = true, Killed = true, Direct = true }, mat);
            string sev = body.DebugSever(pe, "all");
            bool ok = (o1.Severed == null || o1.Severed.Length == 0) && !o1.Gibbed && (o2.Severed == null || o2.Severed.Length == 0) && !o2.Gibbed
                      && GoreAttr.GetSevered(pe).Length == 0 && !GoreAttr.IsGibbed(pe) && sev.Contains("cannot");
            var w = new List<WoundRecord>();
            GoreAttr.GetWounds(pe, w);
            string res = string.Format("player guard {0}: bullet wounds +{1}, blast wounds +{2}, severed [{3}], gibbed {4}, debug sever: {5}; player now has {6} wound(s)",
                ok ? "PASS" : "FAIL", o1.WoundsAdded, o2.WoundsAdded, string.Join(",", GoreAttr.GetSevered(pe)), GoreAttr.IsGibbed(pe), sev, w.Count);
            sapi.Logger.Notification("[ModernArsenal] Gore selftest " + res);
            return ok ? TextCommandResult.Success(res) : TextCommandResult.Error(res);
        }

        private static float[] SharesFor(EntityProperties type)
        {
            AssetLocation shape = type.Client?.Shape?.Base;
            foreach (GorePartMap m in GorePartMapTable.Current.Maps)
            {
                bool hit = false;
                if (m.Entities != null) foreach (string w in m.Entities) if (WildcardUtil.Match(new AssetLocation(w), type.Code)) hit = true;
                if (!hit && shape != null && m.Shapes != null) foreach (string w in m.Shapes) if (WildcardUtil.Match(new AssetLocation(w), shape)) hit = true;
                if (!hit) continue;
                var list = new List<float>();
                foreach (GorePart p in m.Parts) list.Add(Math.Max(0, p.HarvestShare));
                return list.ToArray();
            }
            return Array.Empty<float>();
        }
    }
}
