using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (server, main thread). IGoreBodyServer: wound placement in bone space, exits, sever / gib decisions, gib spawning and
    /// harvest shares (GORE_ARCHITECTURE §3.3, §3.4, §6.4). Players are never severed or gibbed (guard 2 of 3, see
    /// <see cref="MayDismember"/>).
    /// </summary>
    internal sealed class BodyServer : IGoreBodyServer
    {
        private readonly ICoreServerAPI sapi;
        private readonly ServerPose pose;
        private readonly ElementRaycast ray = new ElementRaycast();
        private float[] mats = new float[16 * 64];
        private readonly float[] model = new float[16];
        private bool[] skip = new bool[64];
        private readonly List<WoundRecord> wounds = new List<WoundRecord>(32);
        private readonly float[] m1 = new float[16], m2 = new float[16], q = new float[4];
        private readonly List<BodyPart> partTmp = new List<BodyPart>();
        private ServerPose.Source lastPose = ServerPose.Source.Rest;
        public readonly GibRegistry Gibs;

        /// <summary>
        /// calibers.json WoundSize is the hole; the decal also shows the bruised, torn rim around it (W4 wound textures have a
        /// wide soft rim), so the decal is drawn this much larger.
        /// </summary>
        private const float WoundDecalScale = 2.4f;

        public BodyServer(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            pose = new ServerPose(sapi.Logger);
            Gibs = new GibRegistry(sapi);
        }

        public void Dispose()
        {
            pose.Clear();
        }

        public void Forget(long entityId) => pose.Forget(entityId);

        // ================================================================== IGoreBodyServer

        public GoreBodyOutcome OnBulletHit(GoreShotContext shot, GoreEntityHit hit, CaliberProfile profile, GoreMaterial material)
        {
            Entity e = hit?.Entity;
            if (e == null || material == null || hit.Pellets.Count == 0) return GoreBodyOutcome.None;
            if (e.GetBehavior<EntityBehaviorGore>() == null) return GoreBodyOutcome.None;   // not an injected type (gibs, items, ...)
            GoreServerConfig cfg = GoreSettings.Server;
            if (!cfg.GoreEnabled) return GoreBodyOutcome.None;
            profile ??= CaliberProfileTable.Neutral;
            if (!Prepare(e, hit.WasAlive, out BodyShapeInfo info)) return GoreBodyOutcome.None;   // W1 estimates the exits itself

            var outcome = new GoreBodyOutcome { Exits = new Vec3d[hit.Pellets.Count] };
            bool isPlayer = e is EntityPlayer;
            bool woundsOn = cfg.WoundsEnabled && cfg.MaxWoundsPerEntity > 0 && (!isPlayer || cfg.PlayerWounds);
            GoreAttr.GetWounds(e, wounds);
            int before = wounds.Count;
            bool hole = material.WoundSet != null && material.WoundSet.StartsWith("hole-", StringComparison.OrdinalIgnoreCase);
            double hours = sapi.World.Calendar?.TotalHours ?? 0;
            Random rand = sapi.World.Rand;

            int struckElement = -1;
            bool struckHead = false;
            float minDist = float.MaxValue;
            float pelletDamage = 0;
            // direct hits on a head part's elements (snapped marks do not count): the head burst rules (HeadBurst*)
            BodyPart headHit = null;
            int headPellets = 0;
            float headDist = float.MaxValue;
            for (int i = 0; i < hit.Pellets.Count; i++)
            {
                GorePelletHit p = hit.Pellets[i];
                if (p?.HitRel == null || p.Dir == null) continue;
                pelletDamage += p.Damage;
                minDist = Math.Min(minDist, (float)p.Distance);
                double dx = p.Dir.X, dy = p.Dir.Y, dz = p.Dir.Z;
                // the round crossed the hitbox at HitRel: find the drawn surface along it. A ray that passes the model (the
                // hitbox is an axis-aligned box, much bigger than the body in places) snaps to the closest side that faces the
                // shooter, so every hit leaves a mark (v0.4).
                // v0.5 precise hits: the bullet trace already found the exact surface (same pose, same shape): use it as is
                if (!(p.Model != null && p.Model.TryGetSurface(info, out ElementHit entry)) && !PlaceEntry(info, p.HitRel, dx, dy, dz, p.Model != null, out entry))
                {
                    if (Debug.Client.AutoShotSystem.Active)   // dev harness only: why a hit left no mark
                        sapi.Logger.Notification("[ModernArsenal] gore body: no surface for pellet {0} on {1} (model {2}, pen {3}, rel {4})", p.Pellet, e.Code, p.Model?.Kind.ToString() ?? "none", p.PenetrationIndex, p.HitRel);
                    continue;
                }
                // sprays, drips and the exit estimate start on the body, not in the air at the hitbox face
                p.HitRel = new Vec3d(entry.WX, entry.WY, entry.WZ);

                if (struckElement < 0 || (p.Head && !struckHead)) { struckElement = entry.Element; struckHead = p.Head; }
                if (!entry.Near)
                {
                    BodyPart hp = info.PartOfElement(entry.Element);
                    if (hp != null && hp.IsHead)
                    {
                        headHit ??= hp;
                        if (ReferenceEquals(hp, headHit)) { headPellets++; headDist = Math.Min(headDist, (float)p.Distance); }
                        struckElement = entry.Element;
                        struckHead = true;
                    }
                }
                if (woundsOn)
                {
                    WoundKind kind = hole ? WoundKind.Hole : WoundKind.Entry;
                    float cosInc = -(entry.DX * BodyMath.FaceN[entry.Face][0] + entry.DY * BodyMath.FaceN[entry.Face][1] + entry.DZ * BodyMath.FaceN[entry.Face][2]);
                    if (!hole && !entry.Near && cosInc < 0.342f) kind = WoundKind.Graze;
                    float size = profile.WoundSize * (0.8f + 0.4f * (float)rand.NextDouble());
                    if (kind == WoundKind.Graze) size *= 0.9f;
                    AddWound(MakeWound(info, e, entry.Element, entry.LX, entry.LY, entry.LZ, entry.Face, entry.DX, entry.DY, entry.DZ, size, kind, hours, rand), cfg);
                }

                // exit: from beyond the body back along the shot
                double ex = entry.WX + dx * 4, ey = entry.WY + dy * 4, ez = entry.WZ + dz * 4;
                if (ray.Cast(info, ex, ey, ez, -dx, -dy, -dz, 4.2, skip, 0f, out ElementHit back))
                {
                    double thickness = Math.Max(0, 4 - back.T);
                    bool through = Penetrated(shot, hit, p) || (profile.ExitThickness > 0 && thickness < profile.ExitThickness);
                    if (through && !hole)
                    {
                        outcome.Exits[i] = new Vec3d(back.WX, back.WY, back.WZ);
                        if (woundsOn)
                        {
                            float size = profile.WoundSize * profile.ExitWoundMult * (0.8f + 0.4f * (float)rand.NextDouble());
                            AddWound(MakeWound(info, e, back.Element, back.LX, back.LY, back.LZ, back.Face, -back.DX, -back.DY, -back.DZ, size, WoundKind.Exit, hours, rand), cfg);
                        }
                    }
                }
            }
            outcome.WoundsAdded = Math.Max(0, wounds.Count - before);

            // ------------------------------------------------ dismemberment (never players)
            var severed = new List<string>(2);
            if (MayDismember(e, info, cfg) && struckElement >= 0)
            {
                float mult = cfg.SeverChanceMult;
                bool inRange = profile.MaxSeverDistance <= 0 || minDist <= profile.MaxSeverDistance;
                BodyPart struck = info.PartOfElement(struckElement);
                // v0.4: a head never comes off as an intact piece. Only a direct, energetic head hit BURSTS it (HeadBurstRoll);
                // anything else that struck the head (or the hitbox's "headshot" band) leaves wounds only.
                bool headShot = headHit != null || struckHead || (struck != null && struck.IsHead);
                // (the head burst has its own energy rule per class / distance, so MinSeverDamage only gates limbs and gibs)
                bool strong = hit.Damage >= profile.MinSeverDamage;
                if (hit.Killed && hit.WasAlive)
                {
                    if (headHit != null && !IsSevered(e, headHit) && HeadBurstRoll(profile, headDist, headPellets, mult, rand))
                    {
                        BurstHead(e, info, headHit, AvgDir(hit), profile.Class, severed, material);
                        outcome.HeadBurst = true;
                    }
                    else if (strong && !headShot && inRange && struck != null && !IsSevered(e, struck) && Roll(rand, profile.SeverLimbOnKill * mult)) Sever(e, info, struck, AvgDir(hit), profile.Class, severed);
                    else if (strong && !headShot && inRange && struck == null && cfg.GibbingEnabled && Roll(rand, profile.GibOnKill * mult))
                    {
                        FullGib(e, info, AvgDir(hit), 0.6f, severed, material);
                        outcome.Gibbed = true;
                    }
                }
                else if (hit.Corpse && cfg.CorpseDismemberment && e.Attributes.GetInt(GoreIds.AttrSeverCount) < cfg.MaxSeversPerCorpse)
                {
                    bool strongCorpse = Math.Max(pelletDamage, shot?.Stats?.Damage ?? 0) >= profile.MinSeverDamage;
                    if (headHit != null && !IsSevered(e, headHit) && HeadBurstRoll(profile, headDist, headPellets, mult, rand))
                    {
                        BurstHead(e, info, headHit, AvgDir(hit), profile.Class, severed, material);
                        outcome.HeadBurst = true;
                    }
                    else if (strongCorpse && !headShot && inRange && struck != null && !IsSevered(e, struck) && Roll(rand, profile.SeverOnCorpse * mult)) Sever(e, info, struck, AvgDir(hit), profile.Class, severed);
                    else if (strongCorpse && !headShot && inRange && struck == null && cfg.GibbingEnabled && Roll(rand, profile.GibOnKill * 0.5f * mult))
                    {
                        FullGib(e, info, AvgDir(hit), 0.6f, severed, material);
                        outcome.Gibbed = true;
                    }
                }
            }
            if (severed.Count > 0) outcome.Severed = severed.ToArray();
            if (wounds.Count != before || severed.Count > 0 || outcome.Gibbed) GoreAttr.SetWounds(e, wounds);
            return outcome;
        }

        public GoreBodyOutcome OnExplosionHit(GoreExplosionContext blast, GoreExplosionHit hit, GoreMaterial material)
        {
            Entity e = hit?.Entity;
            if (e == null || material == null || blast?.Center == null) return GoreBodyOutcome.None;
            if (e.GetBehavior<EntityBehaviorGore>() == null) return GoreBodyOutcome.None;
            GoreServerConfig cfg = GoreSettings.Server;
            if (!cfg.GoreEnabled) return GoreBodyOutcome.None;
            if (!Prepare(e, hit.WasAlive, out BodyShapeInfo info)) return GoreBodyOutcome.None;
            var outcome = new GoreBodyOutcome();
            Random rand = sapi.World.Rand;
            ExplosionGoreProfile prof = CaliberProfileTable.Current.Explosive ?? new ExplosionGoreProfile();

            // direction from the blast to the body centre (entity-relative ray origin at the blast)
            Cuboidf sb = e.SelectionBox;
            float midY = sb != null ? (sb.Y1 + sb.Y2) * 0.5f : 0.5f;
            double bx = blast.Center.X - e.Pos.X, by = blast.Center.Y - e.Pos.InternalY, bz = blast.Center.Z - e.Pos.Z;
            double dx = -bx, dy = midY - by, dz = -bz;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-3) { dx = 0; dy = 1; dz = 0; len = 1; }
            dx /= len; dy /= len; dz /= len;

            bool isPlayer = e is EntityPlayer;
            bool woundsOn = cfg.WoundsEnabled && cfg.MaxWoundsPerEntity > 0 && (!isPlayer || cfg.PlayerWounds);
            GoreAttr.GetWounds(e, wounds);
            int before = wounds.Count;
            double hours = sapi.World.Calendar?.TotalHours ?? 0;
            if (woundsOn)
            {
                int burns = hit.Falloff > 0.5f ? 3 : hit.Falloff > 0.2f ? 2 : 1;
                for (int k = 0; k < burns; k++)
                {
                    double jx = dx + (rand.NextDouble() - 0.5) * 0.5, jy = dy + (rand.NextDouble() - 0.5) * 0.5, jz = dz + (rand.NextDouble() - 0.5) * 0.5;
                    double jl = Math.Sqrt(jx * jx + jy * jy + jz * jz);
                    jx /= jl; jy /= jl; jz /= jl;
                    if (!ray.Cast(info, bx, by, bz, jx, jy, jz, len + 3, skip, 0.3f, out ElementHit h)) continue;
                    float size = 0.12f + 0.16f * hit.Falloff;
                    AddWound(MakeWound(info, e, h.Element, h.LX, h.LY, h.LZ, h.Face, h.DX, h.DY, h.DZ, size, WoundKind.Burn, hours, rand), cfg);
                }
            }

            var severed = new List<string>(4);
            if (hit.Killed && MayDismember(e, info, cfg))
            {
                float chance = GameMath.Clamp(cfg.SeverChanceMult, 0f, 1f);
                var away = new Vec3d(dx, dy, dz);
                if ((hit.Direct || hit.Falloff >= prof.GibFalloff) && cfg.GibbingEnabled && Roll(rand, chance))
                {
                    FullGib(e, info, away, 0.6f + 0.8f * hit.Falloff, severed, material);
                    outcome.Gibbed = true;
                }
                else if (hit.Falloff >= prof.SeverFalloff && info.Parts.Length > 0 && Roll(rand, chance))
                {
                    // v0.4: a blast right at the head bursts it (never an intact head flying off)
                    foreach (BodyPart p in info.Parts)
                    {
                        if (!p.IsHead || IsSevered(e, p)) continue;
                        PartCentre(info, p, out double hx, out double hy, out double hz);
                        double hd = Math.Sqrt((hx - bx) * (hx - bx) + (hy - by) * (hy - by) + (hz - bz) * (hz - bz));
                        if (hd <= HeadBlastRadius * Math.Max(1f, e.Properties?.Client?.Size ?? 1f))
                        {
                            BurstHead(e, info, p, away, CaliberClass.Explosive, severed, material);
                            outcome.HeadBurst = true;
                        }
                    }
                    // 1..MaxSevered limbs on the side facing the blast (heads are never cut off whole)
                    partTmp.Clear();
                    foreach (BodyPart p in info.Parts)
                    {
                        if (!p.Def.Severable || p.IsHead || IsSevered(e, p)) continue;
                        ray.ToWorld(p.Root, info.SizeX[p.Root] * 0.5, info.SizeY[p.Root] * 0.5, info.SizeZ[p.Root] * 0.5, out double px, out double py, out double pz);
                        if ((px - bx) * dx + (py - by) * dy + (pz - bz) * dz <= len + 0.2) partTmp.Add(p);
                    }
                    int n = Math.Min(partTmp.Count, 1 + rand.Next(Math.Max(1, prof.MaxSevered)));
                    for (int k = 0; k < n; k++)
                    {
                        int j = rand.Next(partTmp.Count);
                        Sever(e, info, partTmp[j], away, CaliberClass.Explosive, severed);
                        partTmp.RemoveAt(j);
                    }
                }
            }
            if (severed.Count > 0) outcome.Severed = severed.ToArray();
            outcome.WoundsAdded = Math.Max(0, wounds.Count - before);
            if (wounds.Count != before || severed.Count > 0 || outcome.Gibbed) GoreAttr.SetWounds(e, wounds);
            return outcome;
        }

        // ================================================================== debug (/arsenal gore)

        public string DebugSever(Entity e, string partCode)
        {
            if (e == null) return "no entity";
            if (!Prepare(e, e.Alive, out BodyShapeInfo info)) return "no shape";
            if (!MayDismember(e, info, GoreSettings.Server, ignoreConfig: true)) return "this entity cannot be dismembered";
            var severed = new List<string>();
            GoreAttr.GetWounds(e, wounds);
            foreach (BodyPart p in info.Parts)
            {
                if (IsSevered(e, p)) continue;
                if (partCode == "all" || partCode == "*" || string.Equals(p.Code, partCode, StringComparison.OrdinalIgnoreCase))
                    Sever(e, info, p, new Vec3d(0, 0.3, 0), CaliberClass.AntiMateriel, severed);
            }
            GoreAttr.SetWounds(e, wounds);
            return severed.Count == 0 ? "nothing severed (parts: " + PartList(info) + ")" : "severed " + string.Join(", ", severed);
        }

        public string DebugGib(Entity e)
        {
            if (e == null) return "no entity";
            if (!Prepare(e, e.Alive, out BodyShapeInfo info)) return "no shape";
            if (!MayDismember(e, info, GoreSettings.Server, ignoreConfig: true)) return "this entity cannot be gibbed";
            var severed = new List<string>();
            GoreAttr.GetWounds(e, wounds);
            FullGib(e, info, new Vec3d(0, 1, 0), 0.8f, severed, GoreMaterialTable.Current.Resolve(e));
            GoreAttr.SetWounds(e, wounds);
            return "gibbed (" + severed.Count + " parts)";
        }

        /// <summary>
        /// /arsenal gore raygrid: the deterministic wound-placement check on a live body (its real server pose and face masks):
        /// an n x n grid of parallel rays from 7 directions, only those that cross the selection box (like bullets), each run
        /// through the v0.3 and the current raycast. Per direction: hitbox hits, marks, marks a player can see (drawn side,
        /// facing the shooter, not buried in another element); with <paramref name="verbose"/> also the struck elements and a few
        /// examples of invisible marks. Nothing is written to the entity.
        /// </summary>
        public string DebugRayGrid(Entity e, int n, bool verbose)
        {
            if (e == null) return "no entity";
            if (!Prepare(e, false, out BodyShapeInfo info)) return "no shape";
            Cuboidf sb = e.SelectionBox;
            if (sb == null) return "no selection box";
            float yaw = e is EntityPlayer ep ? ep.BodyYaw : e.Pos.Yaw;
            var grid = new RayGridDiagnostic();
            List<RayGridDiagnostic.DirStats> st = grid.Run(info, ray, skip, sb.X1, sb.Y1, sb.Z1, sb.X2, sb.Y2, sb.Z2, yaw, GameMath.Clamp(n, 4, 40));
            string label = string.Format("raygrid {0} #{1}: {2} elements, pose {3}, faces {4}, yaw {5:0.00}, box {6:0.00}x{7:0.00}x{8:0.00}, grid {9}",
                e.Code, e.EntityId, info.Count, lastPose, info.FaceSource, yaw, sb.XSize, sb.YSize, sb.ZSize, GameMath.Clamp(n, 4, 40));
            string res = RayGridDiagnostic.Format(label, st, verbose);
            sapi.Logger.Notification("[ModernArsenal] Gore " + res);
            return res;
        }

        public string DebugInfo(Entity e)
        {
            if (e == null) return "no entity";
            if (!Prepare(e, e.Alive, out BodyShapeInfo info)) return "no shape";
            GoreAttr.GetWounds(e, wounds);
            return string.Format("{0}: {1} elements, parts [{2}], map {3}, wounds {4}, severed [{5}], harvestMult {6:0.00}, gibbed {7}",
                e.Code, info.Count, PartList(info), info.Map != null ? "yes" : "heuristic", wounds.Count, string.Join(",", GoreAttr.GetSevered(e)),
                GoreAttr.GetHarvestMult(e), GoreAttr.IsGibbed(e));
        }

        private static string PartList(BodyShapeInfo info)
        {
            var names = new List<string>();
            foreach (BodyPart p in info.Parts) names.Add(p.Code + "=" + p.Def.Root);
            return string.Join(", ", names);
        }

        // ================================================================== core

        /// <summary>Pose + model + raycast buffers for one entity. <paramref name="justKilled"/>: the server poses are stale (use the shadow animator).</summary>
        private bool Prepare(Entity e, bool justKilled, out BodyShapeInfo info)
        {
            info = null;
            AnimatorBase anim = e.AnimManager?.Animator as AnimatorBase;
            Shape loaded = e.Properties?.Client?.LoadedShapeForEntity;
            ShapeElement[] roots = anim?.RootElements ?? loaded?.Elements;
            info = BodyShapeInfo.For(e, roots, loaded?.Animations, sapi.Logger);
            if (info == null) return false;
            if (mats.Length < info.Count * 16) mats = new float[info.Count * 16];
            if (skip.Length < info.Count) skip = new bool[info.Count];
            // v0.5: the bullet trace posed this entity a moment ago (same tick): reuse that pose instead of evaluating it again
            if (Firearms.Ballistics.EntityHitTest.TryCopyPose(e, info, mats, out ServerPose.Source reused)) lastPose = reused;
            else if (justKilled && !e.Alive) PoseAsLiving(e, info);
            else lastPose = pose.Evaluate(e, info, mats, sapi.World.ElapsedMilliseconds);
            BodyMath.EntityModelMatrix(e, model);
            CompositeShape cs = e.Properties.Client.Shape;
            ray.Prepare(info, mats, model, cs?.offsetX ?? 0, cs?.offsetY ?? 0, cs?.offsetZ ?? 0);
            info.SeveredMask(GoreAttr.GetSevered(e), skip);
            return true;
        }

        /// <summary>The entity died during this very event: its server matrices were never computed while it lived.</summary>
        private void PoseAsLiving(Entity e, BodyShapeInfo info)
        {
            // Evaluate treats !Alive as "fresh live poses"; route through the shadow animator instead (it only reads the live
            // running-animation state). Players keep their always-fresh server poses.
            if (e.requirePosesOnServer) lastPose = pose.Evaluate(e, info, mats, sapi.World.ElapsedMilliseconds);
            else lastPose = pose.EvaluateShadow(e, info, mats, sapi.World.ElapsedMilliseconds);
        }

        /// <summary>Guard 2 of 3: players and humanoid NPCs never come apart; config, material and part map must allow it.</summary>
        private static bool MayDismember(Entity e, BodyShapeInfo info, GoreServerConfig cfg, bool ignoreConfig = false)
        {
            if (e is EntityPlayer || info == null || info.NoDismember) return false;
            if (!ignoreConfig && !cfg.DismembermentEnabled) return false;
            // MaxGibs 0: every piece would be evicted the moment it spawns and take its harvest share with it, so leave the body whole
            if (!ignoreConfig && cfg.MaxGibs <= 0) return false;
            if (GoreAttr.IsGibbed(e)) return false;
            return GoreMaterialTable.Current.CanDismember(e);
        }

        private static bool IsSevered(Entity e, BodyPart p) => GoreAttr.IsSevered(e, p.Code);

        private static bool Roll(Random r, float chance) => chance > 0 && (chance >= 1f || r.NextDouble() < chance);

        /// <summary>
        /// Where a round that crossed the hitbox at <paramref name="hitRel"/> (entity-relative) marks the body: the first drawn
        /// side along the shot, else the closest drawn side facing the shooter (<see cref="ElementHit.Near"/>). The cast starts 3
        /// blocks before the hitbox point, because the model sticks out of the axis-aligned hitbox in places (heads, rumps).
        /// </summary>
        private bool PlaceEntry(BodyShapeInfo info, Vec3d hitRel, double dx, double dy, double dz, bool precise, out ElementHit entry)
        {
            // v0.5: a precise hit point is ON the model, so only a few centimetres of snap are needed (the pose changed / a margin
            // hit next to an undrawn side); the 3-block snap is only for box hits (PreciseHits off, creatures without a shape)
            if (precise)
            {
                double px = hitRel.X - dx * 0.3, py = hitRel.Y - dy * 0.3, pz = hitRel.Z - dz * 0.3;
                return ray.Cast(info, px, py, pz, dx, dy, dz, 0.8, skip, PreciseSnapDistance, out entry);
            }
            double ox = hitRel.X - dx * 3, oy = hitRel.Y - dy * 3, oz = hitRel.Z - dz * 3;
            return ray.Cast(info, ox, oy, oz, dx, dy, dz, 6, skip, RayGridDiagnostic.SnapDistance, out entry);
        }

        /// <summary>v0.5: snap of the wound of a precise hit whose surface could not be reused (blocks).</summary>
        internal const float PreciseSnapDistance = 0.25f;

        /// <summary>
        /// v0.4 head rules (calibers.json HeadBurst*), for a KILLING (or corpse) hit whose round(s) struck a head element directly:
        /// pistols and intermediate rifles never remove a head; otherwise a burst within HeadBurstPointBlank blocks is certain, and
        /// within HeadBurstRange (0 = any range) it happens with HeadBurstChance. Buckshot needs HeadBurstMinPellets in the head.
        /// Everything is scaled by SeverChanceMult (0 = never).
        /// </summary>
        internal static bool HeadBurstRoll(CaliberProfile profile, float dist, int headPellets, float mult, Random rand)
        {
            if (profile == null || mult <= 0 || headPellets <= 0) return false;
            if (profile.Class == CaliberClass.Pistol || profile.Class == CaliberClass.Intermediate || profile.Class == CaliberClass.None) return false;
            if (headPellets < Math.Max(1, profile.HeadBurstMinPellets)) return false;
            if (profile.HeadBurstPointBlank > 0 && dist <= profile.HeadBurstPointBlank) return true;
            if (profile.HeadBurstChance <= 0) return false;
            if (profile.HeadBurstRange > 0 && dist > profile.HeadBurstRange) return false;
            return Roll(rand, profile.HeadBurstChance * mult);
        }

        private static Vec3d AvgDir(GoreEntityHit hit)
        {
            double x = 0, y = 0, z = 0;
            foreach (GorePelletHit p in hit.Pellets) if (p?.Dir != null) { x += p.Dir.X; y += p.Dir.Y; z += p.Dir.Z; }
            double l = Math.Sqrt(x * x + y * y + z * z);
            return l < 1e-6 ? new Vec3d(0, 0, 1) : new Vec3d(x / l, y / l, z / l);
        }

        /// <summary>The round went on to hit something behind this body (the next pellet record in another entity).</summary>
        private static bool Penetrated(GoreShotContext shot, GoreEntityHit hit, GorePelletHit p)
        {
            if (shot?.Entities == null) return false;
            foreach (GoreEntityHit other in shot.Entities)
            {
                if (ReferenceEquals(other, hit)) continue;
                foreach (GorePelletHit op in other.Pellets)
                    if (op != null && op.Pellet == p.Pellet && op.PenetrationIndex > p.PenetrationIndex) return true;
            }
            return false;
        }

        private void AddWound(WoundRecord r, GoreServerConfig cfg)
        {
            if (r.Element == null) return;
            int cap = Math.Max(1, cfg.MaxWoundsPerEntity);
            // stumps are kept: drop the oldest non-stump first
            while (wounds.Count >= cap)
            {
                int k = 0;
                while (k < wounds.Count && wounds[k].Kind == WoundKind.Stump) k++;
                if (k >= wounds.Count) k = 0;
                wounds.RemoveAt(k);
            }
            wounds.Add(r);
        }

        /// <summary>A wound on one face of one element. <paramref name="worldSize"/> is the diameter in world blocks.</summary>
        private static WoundRecord MakeWound(BodyShapeInfo info, Entity e, int el, float lx, float ly, float lz, int face, float dx, float dy, float dz, float worldSize, WoundKind kind, double hours, Random rand)
        {
            float scale = Math.Max(0.05f, e.Properties?.Client?.Size ?? 1f);
            if (kind == WoundKind.Entry || kind == WoundKind.Exit || kind == WoundKind.Graze || kind == WoundKind.Hole) worldSize *= WoundDecalScale;
            float size = worldSize / scale;
            float sx = info.SizeX[el], sy = info.SizeY[el], sz = info.SizeZ[el];
            float fu, fv;   // face extents along the face's tangent axes
            int axis = face == 1 || face == 3 ? 0 : face == 4 || face == 5 ? 1 : 2;
            if (axis == 0) { fu = sz; fv = sy; } else if (axis == 1) { fu = sx; fv = sz; } else { fu = sx; fv = sy; }
            float minFace = Math.Max(0.01f, Math.Min(fu, fv));
            if (kind == WoundKind.Burn) size = Math.Min(size, Math.Max(minFace * 1.0f, 0.04f / scale));   // scorch must not stick out of the body
            else if (kind != WoundKind.Stump) size = Math.Min(size, Math.Max(minFace * 1.25f, 0.04f / scale));
            float r = size * 0.5f;
            // keep the mark on the face (the decal is not clipped to the element)
            if (axis != 0) lx = ClampOnFace(lx, sx, r);
            if (axis != 1) ly = ClampOnFace(ly, sy, r);
            if (axis != 2) lz = ClampOnFace(lz, sz, r);
            float rotDeg;
            if (kind == WoundKind.Graze)
            {
                float[] u = BodyMath.FaceU[face], v = BodyMath.FaceV[face];
                float du = dx * u[0] + dy * u[1] + dz * u[2], dv = dx * v[0] + dy * v[1] + dz * v[2];
                rotDeg = (float)(Math.Atan2(dv, du) * GameMath.RAD2DEG);
            }
            else rotDeg = (float)rand.NextDouble() * 360f;
            var w = new WoundRecord
            {
                Element = info.Elements[el].Name,
                X = lx, Y = ly, Z = lz,
                Face = (byte)face,
                Kind = kind,
                Variant = (byte)rand.Next(256),
                TotalHours = hours,
            };
            w.SizeBlocks = GameMath.Clamp(size, 0.01f, 0.99f);
            w.RotDeg = rotDeg;
            return w;
        }

        private static float ClampOnFace(float v, float extent, float r)
        {
            float m = r * 0.4f;
            if (extent <= 2 * m) return extent * 0.5f;
            return GameMath.Clamp(v, m, extent - m);
        }

        // ================================================================== sever / gib

        /// <summary>
        /// review-2026-12: the harvest share a cut takes from the carcass (and gives to the piece). Once the carcass was opened
        /// (vanilla "dropsgenerated": its items already sit in the harvest inventory), a piece would be a fresh roll on top of
        /// what the player already has, so it takes nothing: the piece is cosmetic (share 0) and the carcass keeps its items.
        /// </summary>
        internal static float CutShare(float partShare, float carcassMult, bool dropsGenerated)
            => dropsGenerated ? 0f : Math.Min(Math.Max(0f, partShare), Math.Max(0f, carcassMult));

        private static bool DropsGenerated(Entity e) => e.WatchedAttributes.GetBool("dropsgenerated");

        /// <summary>A fully gibbed opened carcass: the items left in its harvest inventory drop where it lay (vanilla DropAll).</summary>
        private void DropOpenedHarvest(Entity e)
        {
            try
            {
                var inv = e.GetBehavior<Vintagestory.GameContent.EntityBehaviorHarvestable>()?.Inventory;
                if (inv != null && !inv.Empty) inv.DropAll(e.Pos.XYZ.Add(0, 0.3, 0));
            }
            catch (Exception ex) { SafeRun.Warn(sapi.Logger, "server.gore-gibdrop", "Gore: dropping an opened carcass's harvest failed", ex); }
        }

        private void Sever(Entity e, BodyShapeInfo info, BodyPart part, Vec3d dir, CaliberClass cls, List<string> severed)
        {
            if (IsSevered(e, part)) return;
            GoreAttr.AddSevered(e, part.Code);
            e.Attributes.SetInt(GoreIds.AttrSeverCount, e.Attributes.GetInt(GoreIds.AttrSeverCount) + 1);
            float before = GoreAttr.GetHarvestMult(e);
            float take = CutShare(part.Def.HarvestShare, before, DropsGenerated(e));
            if (take > 0)
            {
                GoreAttr.SetHarvestMult(e, before - take);
                HarvestAdjuster.Apply(e);
            }
            severed.Add(part.Code);
            sapi.Logger.VerboseDebug("[ModernArsenal] Gore: severed {0} ({1}) of {2} #{3}, share {4:0.000}, carcass keeps {5:0.000}", part.Code, part.Def.Root, e.Code, e.EntityId, take, before - take);

            // wounds on the piece go with it; the stump gets a cap
            for (int i = wounds.Count - 1; i >= 0; i--)
                if (info.IndexByName.TryGetValue(wounds[i].Element ?? "", out int wi) && info.PartOf[wi] == part.Index) wounds.RemoveAt(i);
            AddStump(e, info, part);
            foreach (int el in part.Elements) skip[el] = true;

            float speed = cls switch
            {
                CaliberClass.AntiMateriel => 5f, CaliberClass.Explosive => 6f, CaliberClass.Slug => 4f, CaliberClass.FullPower => 3.5f,
                CaliberClass.Buckshot => 3f, CaliberClass.Magnum => 3f, _ => 2f,
            };
            SpawnPartGib(e, info, part, take, dir, speed);
        }

        /// <summary>A killing blast whose centre is within this many blocks (x creature size) of the head bursts it.</summary>
        internal const float HeadBlastRadius = 1.1f;
        /// <summary>Seconds a burst bit lies around (short: they are spray, not loot).</summary>
        internal const float BurstBitLifeSeconds = 7f;

        /// <summary>
        /// v0.4. The head comes apart instead of coming off: the head subtree is hidden exactly like a sever (AddSevered: the
        /// clients drop it through willDeleteElements), its harvest share is destroyed (no piece carries it), the neck gets a stump
        /// wound, and a few small, short-lived skull / skin / meat bits fly out (<see cref="SpawnBurstBits"/>). The clients add the
        /// strong spray (GoreHitFlags.HeadBurst) and the stump fountain (Severed).
        /// </summary>
        private void BurstHead(Entity e, BodyShapeInfo info, BodyPart part, Vec3d dir, CaliberClass cls, List<string> severed, GoreMaterial material)
        {
            if (IsSevered(e, part)) return;
            GoreAttr.AddSevered(e, part.Code);
            e.Attributes.SetInt(GoreIds.AttrSeverCount, e.Attributes.GetInt(GoreIds.AttrSeverCount) + 1);
            float before = GoreAttr.GetHarvestMult(e);
            float take = CutShare(part.Def.HarvestShare, before, DropsGenerated(e));
            if (take > 0)
            {
                GoreAttr.SetHarvestMult(e, before - take);
                HarvestAdjuster.Apply(e);
            }
            severed.Add(part.Code);
            for (int i = wounds.Count - 1; i >= 0; i--)
                if (info.IndexByName.TryGetValue(wounds[i].Element ?? "", out int wi) && info.PartOf[wi] == part.Index) wounds.RemoveAt(i);
            AddStump(e, info, part);
            SpawnBurstBits(e, info, part, dir, cls, material);
            foreach (int el in part.Elements) skip[el] = true;
            sapi.Logger.VerboseDebug("[ModernArsenal] Gore: head burst {0} ({1}) of {2} #{3} by {4}, share {5:0.000} destroyed", part.Code, part.Def.Root, e.Code, e.EntityId, cls, take);
        }

        /// <summary>Volume-weighted centre of a part's elements (entity-relative world), with the current pose.</summary>
        private void PartCentre(BodyShapeInfo info, BodyPart part, out double x, out double y, out double z)
        {
            double sx = 0, sy = 0, sz = 0, sw = 0;
            foreach (int el in part.Elements)
            {
                double w = Math.Max(1e-6, (double)info.SizeX[el] * info.SizeY[el] * info.SizeZ[el]);
                ray.ToWorld(el, info.SizeX[el] * 0.5, info.SizeY[el] * 0.5, info.SizeZ[el] * 0.5, out double px, out double py, out double pz);
                sx += px * w; sy += py * w; sz += pz * w; sw += w;
            }
            if (sw <= 0) { ray.ToWorld(part.Root, 0, 0, 0, out x, out y, out z); return; }
            x = sx / sw; y = sy / sw; z = sz / sw;
        }

        /// <summary>
        /// 4..8 small bits (part code "burst:k", RootPath = skin | bone | flesh: GibMeshBuilder makes a little cuboid in the
        /// creature's texture or the W4 chunk texture) from random points of the head's elements, flung outward and along the shot.
        /// They carry no harvest share, cannot be interacted with, live <see cref="BurstBitLifeSeconds"/> and are the first to go
        /// when the gib cap is reached (GibRegistry transient).
        /// </summary>
        private void SpawnBurstBits(Entity e, BodyShapeInfo info, BodyPart part, Vec3d dir, CaliberClass cls, GoreMaterial material)
        {
            GoreServerConfig cfg = GoreSettings.Server;
            if (cfg.MaxGibs <= 0 || part.Elements.Length == 0) return;
            Random r = sapi.World.Rand;
            PartCentre(info, part, out double cx, out double cy, out double cz);
            double vol = 0;
            foreach (int el in part.Elements) vol += (double)info.SizeX[el] * info.SizeY[el] * info.SizeZ[el];
            float size = e.Properties?.Client?.Size ?? 1f;
            vol *= size * size * size;
            int n = GameMath.Clamp((int)Math.Round(4 + 40 * vol), 4, 8);
            n = Math.Min(n, Math.Max(2, cfg.MaxGibs / 4));
            bool fluid = material?.Fluid != null;
            string meat = fluid ? (material.ChunkSet ?? "flesh") : (material?.ChunkSet ?? "scrap");
            float speed = cls == CaliberClass.AntiMateriel || cls == CaliberClass.Explosive ? 5.5f : 4f;
            for (int k = 0; k < n; k++)
            {
                // a random point of a random (volume-weighted) head element
                int el = part.Elements[0];
                double pick = r.NextDouble() * Math.Max(1e-9, vol / (size * size * size)), acc = 0;
                foreach (int c in part.Elements)
                {
                    acc += (double)info.SizeX[c] * info.SizeY[c] * info.SizeZ[c];
                    if (acc >= pick) { el = c; break; }
                }
                ray.ToWorld(el, info.SizeX[el] * r.NextDouble(), info.SizeY[el] * r.NextDouble(), info.SizeZ[el] * r.NextDouble(), out double wx, out double wy, out double wz);
                string set = !fluid ? meat : (k % 3 == 0 ? "skin" : k % 3 == 1 ? "bone" : meat);
                float[] quat = new float[4];
                BodyMath.QuatAxisAngle((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f, (float)(r.NextDouble() * Math.PI * 2), quat);
                var spec = new GibSpawn
                {
                    Source = e,
                    Part = "burst:" + k,
                    RootPath = set,
                    Share = 0f,
                    World = new Vec3d(e.Pos.X + wx, e.Pos.InternalY + wy, e.Pos.Z + wz),
                    Quat = quat,
                    Center = new float[3],
                    Scale = 1f,
                    Extent = new[] { 0.12f, 0.08f, 0.12f },
                    Life = BurstBitLifeSeconds * (0.8f + 0.4f * (float)r.NextDouble()),
                };
                double ox = wx - cx, oy = wy - cy, oz = wz - cz;
                double ol = Math.Sqrt(ox * ox + oy * oy + oz * oz);
                Vec3d d2 = ol > 1e-3 ? new Vec3d(dir.X * 0.8 + ox / ol, dir.Y * 0.8 + oy / ol + 0.3, dir.Z * 0.8 + oz / ol) : dir.Clone();
                Fling(spec, d2.Normalize(), speed * (0.6f + 0.8f * (float)r.NextDouble()));
                MAEntityGib.Spawn(sapi, spec);
            }
        }

        private void AddStump(Entity e, BodyShapeInfo info, BodyPart part)
        {
            int s = part.Stump;
            if (s < 0) return;
            int root = part.Root, parent = info.Parent[root];
            // root centre and stump centre in model space -> stump-local direction, exit point of the stump box along it
            if (Mat4f.Invert(m1, Slice(mats, s, m2)) == null) return;
            BodyMath.TransformPoint(Slice(mats, root, m2), info.SizeX[root] * 0.5, info.SizeY[root] * 0.5, info.SizeZ[root] * 0.5, out double rx, out double ry, out double rz);
            float px = 0, py = 0, pz = 0;
            if (parent >= 0) info.PivotInParent(root, out px, out py, out pz);
            BodyMath.TransformPoint(Slice(mats, parent >= 0 ? parent : s, m2), px, py, pz, out double pvx, out double pvy, out double pvz);
            BodyMath.TransformPoint(m1, rx, ry, rz, out double lrx, out double lry, out double lrz);
            BodyMath.TransformPoint(m1, pvx, pvy, pvz, out double lpx, out double lpy, out double lpz);
            double cx = info.SizeX[s] * 0.5, cy = info.SizeY[s] * 0.5, cz = info.SizeZ[s] * 0.5;
            // direction: from the stump centre towards the pivot (fallback: towards the root centre)
            double ddx = lpx - cx, ddy = lpy - cy, ddz = lpz - cz;
            if (ddx * ddx + ddy * ddy + ddz * ddz < 1e-6) { ddx = lrx - cx; ddy = lry - cy; ddz = lrz - cz; }
            if (ddx * ddx + ddy * ddy + ddz * ddz < 1e-6) { ddy = -1; }
            double tBest = double.MaxValue;
            int axis = 1; bool maxSide = false;
            double[] half = { cx, cy, cz }, dd = { ddx, ddy, ddz };
            for (int a = 0; a < 3; a++)
            {
                if (Math.Abs(dd[a]) < 1e-9) continue;
                double t = half[a] / Math.Abs(dd[a]);
                if (t < tBest) { tBest = t; axis = a; maxSide = dd[a] > 0; }
            }
            if (tBest == double.MaxValue) tBest = 0;
            float lx = (float)(cx + ddx * tBest), ly = (float)(cy + ddy * tBest), lz = (float)(cz + ddz * tBest);
            int face = BodyMath.FaceOf(axis, maxSide);
            // cap size: the root's cross-section (two smallest box dims), never wider than the stump face
            float a0 = info.SizeX[root], a1 = info.SizeY[root], a2 = info.SizeZ[root];
            float mx = Math.Max(a0, Math.Max(a1, a2));
            float cross = (a0 + a1 + a2 - mx) * 0.5f;
            float faceA = axis == 0 ? info.SizeZ[s] : info.SizeX[s], faceB = axis == 1 ? info.SizeZ[s] : info.SizeY[s];
            float size = Math.Min(cross * 1.25f, Math.Max(faceA, faceB) * 1.05f);
            size = Math.Max(size, 0.04f);
            var w = new WoundRecord
            {
                Element = info.Elements[s].Name,
                X = lx, Y = ly, Z = lz,
                Face = (byte)face,
                Kind = WoundKind.Stump,
                Variant = (byte)sapi.World.Rand.Next(256),
                TotalHours = sapi.World.Calendar?.TotalHours ?? 0,
            };
            w.SizeBlocks = GameMath.Clamp(size, 0.02f, 0.99f);
            w.RotDeg = (float)sapi.World.Rand.NextDouble() * 360f;
            AddWound(w, GoreSettings.Server);
        }

        private static float[] Slice(float[] src, int idx, float[] into)
        {
            Array.Copy(src, idx * 16, into, 0, 16);
            return into;
        }

        private void FullGib(Entity e, BodyShapeInfo info, Vec3d dir, float strength, List<string> severed, GoreMaterial material)
        {
            if (GoreAttr.IsGibbed(e)) return;
            // review-2026-12: an opened carcass (drops generated) gibs into cosmetic pieces (share 0, see CutShare); what its
            // harvest inventory still holds falls where it lay, since the carcass despawns a second later
            bool opened = DropsGenerated(e);
            float mult = opened ? 0f : GoreAttr.GetHarvestMult(e);
            float sumParts = 0;
            foreach (BodyPart p in info.Parts) if (!IsSevered(e, p) && !p.IsHead) sumParts += Math.Max(0, p.Def.HarvestShare);
            float partScale = opened ? 0f : sumParts > mult && sumParts > 0 ? mult / sumParts : 1f;
            float speedBase = 3f + 5f * strength;
            foreach (BodyPart p in info.Parts)
            {
                if (IsSevered(e, p)) continue;
                GoreAttr.AddSevered(e, p.Code);
                severed.Add(p.Code);
                // v0.4: the head bursts into bits (its meat goes to the generic chunks below), it never flies off whole
                if (p.IsHead) { SpawnBurstBits(e, info, p, dir, CaliberClass.Explosive, material); continue; }
                float share = Math.Max(0, p.Def.HarvestShare) * partScale;
                SpawnPartGib(e, info, p, share, dir, speedBase * (0.6f + 0.6f * (float)sapi.World.Rand.NextDouble()));
            }
            // generic chunks split what is left of the corpse
            Cuboidf sb = e.SelectionBox;
            double vol = sb != null ? Math.Max(0.01, sb.XSize * sb.YSize * sb.ZSize) : 0.5;
            int baseChunks = Math.Max(info.GibChunks, 1);
            int n = GameMath.Clamp((int)Math.Round(baseChunks * Math.Sqrt(vol / 0.6)), 1, 10);
            float left = Math.Max(0, mult - sumParts * partScale);
            string set = material?.ChunkSet ?? "flesh";
            for (int i = 0; i < n; i++) SpawnChunkGib(e, info, i, left / n, dir, speedBase, set);
            if (opened) DropOpenedHarvest(e);
            else
            {
                GoreAttr.SetHarvestMult(e, 0f);
                HarvestAdjuster.Apply(e);
            }
            GoreAttr.SetGibbed(e);
            sapi.Logger.VerboseDebug("[ModernArsenal] Gore: gibbed {0} #{1}: {2} part(s) + {3} chunk(s) sharing {4:0.000}", e.Code, e.EntityId, severed.Count, n, mult);
            wounds.Clear();
            long id = e.EntityId;
            sapi.Event.RegisterCallback(_ =>
            {
                try
                {
                    Entity c = sapi.World.GetEntityById(id);
                    if (c != null && c.State != EnumEntityState.Despawned) sapi.World.DespawnEntity(c, new EntityDespawnData { Reason = EnumDespawnReason.Removed });
                }
                catch (Exception ex) { SafeRun.Warn(sapi.Logger, "server.gore-gibdespawn", "Gore: removing a gibbed corpse failed", ex); }
            }, 1000);
        }

        private void SpawnPartGib(Entity e, BodyShapeInfo info, BodyPart part, float share, Vec3d dir, float speed)
        {
            int root = part.Root;
            // subtree bounding box in the root's element frame (pose-relative), then its world centre
            if (Mat4f.Invert(m1, Slice(mats, root, m2)) == null) return;
            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
            foreach (int el in part.Elements)
            {
                Mat4f.Mul(m2, m1, Slice(mats, el, m2));
                for (int c = 0; c < 8; c++)
                {
                    double x = (c & 1) != 0 ? info.SizeX[el] : 0, y = (c & 2) != 0 ? info.SizeY[el] : 0, z = (c & 4) != 0 ? info.SizeZ[el] : 0;
                    BodyMath.TransformPoint(m2, x, y, z, out double tx, out double ty, out double tz);
                    if (tx < minX) minX = tx; if (ty < minY) minY = ty; if (tz < minZ) minZ = tz;
                    if (tx > maxX) maxX = tx; if (ty > maxY) maxY = ty; if (tz > maxZ) maxZ = tz;
                }
            }
            if (minX == double.MaxValue) return;
            float cx = (float)((minX + maxX) * 0.5), cy = (float)((minY + maxY) * 0.5), cz = (float)((minZ + maxZ) * 0.5);
            ray.WorldMatrix(root, m2);
            BodyMath.TransformPoint(m2, cx, cy, cz, out double wx, out double wy, out double wz);
            BodyMath.RotationToQuat(m2, q);
            float size = e.Properties?.Client?.Size ?? 1f;
            float ex = (float)(maxX - minX) * size, ey = (float)(maxY - minY) * size, ez = (float)(maxZ - minZ) * size;
            var spec = new GibSpawn
            {
                Source = e,
                Part = part.Code,
                RootPath = RootPath(info, root),
                Share = share,
                World = new Vec3d(e.Pos.X + wx, e.Pos.InternalY + wy, e.Pos.Z + wz),
                Quat = new[] { q[0], q[1], q[2], q[3] },
                Center = new[] { cx, cy, cz },
                Scale = size,
                Extent = new[] { ex, ey, ez },
            };
            Fling(spec, dir, speed);
            MAEntityGib.Spawn(sapi, spec);
        }

        private void SpawnChunkGib(Entity e, BodyShapeInfo info, int i, float share, Vec3d dir, float speedBase, string set)
        {
            Random rand = sapi.World.Rand;
            // a random point inside a random torso (or any) element
            int el = -1;
            for (int tries = 0; tries < 8 && el < 0; tries++)
            {
                int k = rand.Next(info.Count);
                if (info.Hittable[k] && info.PartOf[k] < 0) el = k;
            }
            if (el < 0) el = 0;
            ray.ToWorld(el, info.SizeX[el] * rand.NextDouble(), info.SizeY[el] * rand.NextDouble(), info.SizeZ[el] * rand.NextDouble(), out double wx, out double wy, out double wz);
            float[] quat = new float[4];
            BodyMath.QuatAxisAngle((float)rand.NextDouble() - 0.5f, (float)rand.NextDouble() - 0.5f, (float)rand.NextDouble() - 0.5f, (float)(rand.NextDouble() * Math.PI * 2), quat);
            var spec = new GibSpawn
            {
                Source = e,
                Part = "chunk:" + i,
                RootPath = set,
                Share = share,
                World = new Vec3d(e.Pos.X + wx, e.Pos.InternalY + wy, e.Pos.Z + wz),
                Quat = quat,
                Center = new float[3],
                Scale = 1f,
                Extent = new[] { 0.25f, 0.2f, 0.25f },
            };
            // chunks fly outward from the body centre as well as along the push
            Cuboidf sb = e.SelectionBox;
            double ox = wx - 0, oy = wy - (sb != null ? (sb.Y1 + sb.Y2) * 0.5 : 0.5), oz = wz - 0;
            double ol = Math.Sqrt(ox * ox + oy * oy + oz * oz);
            Vec3d d2 = ol > 1e-3 ? new Vec3d(dir.X + ox / ol, dir.Y + oy / ol, dir.Z + oz / ol) : dir;
            Fling(spec, d2.Normalize(), speedBase * (0.5f + (float)rand.NextDouble()));
            MAEntityGib.Spawn(sapi, spec);
        }

        private void Fling(GibSpawn spec, Vec3d dir, float speed)
        {
            Random r = sapi.World.Rand;
            double vx = dir.X * speed + (r.NextDouble() - 0.5) * 1.6;
            double vy = Math.Max(0, dir.Y) * speed + 2.6 + r.NextDouble() * 1.8;
            double vz = dir.Z * speed + (r.NextDouble() - 0.5) * 1.6;
            spec.Motion = new Vec3d(vx / 60.0, vy / 60.0, vz / 60.0);
            spec.Seed = r.Next();
        }

        private static string RootPath(BodyShapeInfo info, int idx)
        {
            var names = new List<string>();
            for (int i = idx; i >= 0; i = info.Parent[i]) names.Add(info.Elements[i].Name);
            names.Reverse();
            return string.Join("/", names);
        }
    }

    /// <summary>Everything needed to spawn one gib entity (server).</summary>
    internal sealed class GibSpawn
    {
        public Entity Source;
        public string Part;
        /// <summary>Element path of the part root, or the chunk set for chunks.</summary>
        public string RootPath;
        public float Share;
        /// <summary>World position (InternalY) of the piece's centre.</summary>
        public Vec3d World;
        public Vec3d Motion;
        /// <summary>Initial world orientation of the root element frame (unit quaternion x, y, z, w).</summary>
        public float[] Quat;
        /// <summary>Piece centre in the root element frame (block units, unscaled).</summary>
        public float[] Center;
        public float Scale = 1f;
        /// <summary>Piece size in world blocks (bounding box in the root frame).</summary>
        public float[] Extent;
        public int Seed;
        /// <summary>Lifetime override in seconds (burst bits); 0 = GoreServerConfig.GibLifetimeSeconds.</summary>
        public float Life;
    }
}
