using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Launchers
{
    /// <summary>
    /// v06-launchers: registers the 40 mm grenade entity and merges the M576 pellet load (config/ballistics/loads-40mm.json) into the
    /// shared load table after FirearmsModule has loaded loads.json (this module runs after it, see ModernArsenalSystem).
    /// The firing itself lives in the firearm authority: Firearms/Server/FirearmServer.Launchers.cs and Firearms/Client/FirearmClient.Launchers.cs.
    /// </summary>
    public class LaunchersModule : IArsenalModule
    {
        public const string LoadsAsset = "config/ballistics/loads-40mm.json";

        public void Start(ICoreAPI api)
        {
            api.RegisterEntity("MAEntityGrenade40", typeof(MAEntityGrenade40));
        }

        public void StartServerSide(ICoreServerAPI sapi) => MergeLoads(sapi);

        public void StartClientSide(ICoreClientAPI capi) => MergeLoads(capi);

        public void Dispose() { lock (MAEntityGrenade40.dudHinted) MAEntityGrenade40.dudHinted.Clear(); }   // review-2026-12: the hint shows once per world session

        /// <summary>Adds the extra loads to the table (both sides; idempotent, singleplayer shares the table). Never throws.</summary>
        public static void MergeLoads(ICoreAPI api)
        {
            try
            {
                IAsset a = api.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, LoadsAsset));
                if (a == null) { api.Logger.Warning("[ModernArsenal] {0} missing: no 40mm buckshot load.", LoadsAsset); return; }
                LoadTable extra = LoadTable.Parse(a.ToText());
                foreach (string p in extra.Problems) api.Logger.Warning("[ModernArsenal] {0}: {1}", LoadsAsset, p);
                LoadTable table = Shared.Ballistics.Table;
                if (ReferenceEquals(table, LoadTable.Empty)) { api.Logger.Warning("[ModernArsenal] Load table not loaded yet; 40mm loads skipped."); return; }
                foreach (var kv in extra.Loads) table.Loads[kv.Key] = kv.Value;
            }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] Merging {0} failed: {1}", LoadsAsset, e.Message); }
        }

        /// <summary>
        /// SERVER: spawns an M406 in flight. <paramref name="dir"/> is the launch direction (normalised here), <paramref name="speedMs"/> the
        /// muzzle velocity in m/s; <paramref name="seed"/> picks the round's arming distance.
        /// </summary>
        public static void LaunchGrenade(EntityAgent shooter, Vec3d origin, Vec3d dir, double speedMs, long seed)
        {
            IWorldAccessor world = shooter?.World;
            if (world == null || world.Side != EnumAppSide.Server || origin == null || dir == null) return;
            EntityProperties type = world.GetEntityType(new AssetLocation(LauncherIds.EntityCode));
            if (type == null) { world.Logger.Warning("[ModernArsenal] Entity {0} not found; grenade not launched.", LauncherIds.EntityCode); return; }
            if (!(world.ClassRegistry.CreateEntity(type) is MAEntityGrenade40 g)) { world.Logger.Warning("[ModernArsenal] {0} is not an MAEntityGrenade40.", LauncherIds.EntityCode); return; }
            double len = dir.Length();
            if (len < 1e-6) return;
            double v = GameMath.Clamp(speedMs, 20, 150);
            LauncherConfig lc = ArsenalConfig.Current.Launchers;
            double arm = Arming.ArmDistance(seed, lc.ArmingMinM, lc.ArmingMaxM);
            g.Launch(shooter, origin, new Vec3d(dir.X / len * v, dir.Y / len * v, dir.Z / len * v), arm);
            g.World = world;
            world.SpawnPriorityEntity(g);
        }
    }
}
