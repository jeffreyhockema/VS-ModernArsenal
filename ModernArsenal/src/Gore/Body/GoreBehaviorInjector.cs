using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (server, at asset finalize). Appends <c>{ "code": "magore" }</c> to the client AND server behaviour lists of every
    /// entity type that has a <c>health</c> server behaviour and is not <c>ignore</c>d by config/gore/materials.json
    /// (GORE_ARCHITECTURE Q3). No JSON patches, no Harmony: clients receive the client list with the entity types
    /// (EntityTypeNet serialises Client.BehaviorsAsJsonObj; the server assets packet is built after the finalizers).
    /// Clients also add the behaviour at runtime when it is missing (risk #3: another mod rebuilt the arrays later).
    /// </summary>
    internal static class GoreBehaviorInjector
    {
        public static int Inject(ICoreServerAPI sapi)
        {
            // the material table is loaded again (with the same assets) by GoreModule.StartServerSide; the finalizer runs first
            GoreMaterialTable table = GoreMaterialTable.Load(sapi);
            int injected = 0, skipped = 0;
            foreach (EntityProperties type in sapi.World.EntityTypes)
            {
                try
                {
                    if (type?.Code == null || type.Server == null || type.Client == null) continue;
                    if (type.Code.ToString() == GoreIds.GibEntityCode) continue;
                    if (!Has(type.Server.BehaviorsAsJsonObj, "health")) continue;
                    GoreEntityRule rule = table.RuleFor(type.Code);
                    if (rule != null && rule.Ignore) { skipped++; continue; }
                    bool a = Append(ref type.Server.BehaviorsAsJsonObj);
                    bool b = Append(ref type.Client.BehaviorsAsJsonObj);
                    if (a || b) injected++;
                }
                catch (Exception e)
                {
                    sapi.Logger.Warning("[ModernArsenal] Gore: could not add the magore behaviour to {0}: {1}", type?.Code, e.Message);
                }
            }
            sapi.Logger.Notification("[ModernArsenal] Gore: magore behaviour added to {0} entity types ({1} ignored by materials.json).", injected, skipped);
            return injected;
        }

        private static bool Has(JsonObject[] list, string code)
        {
            if (list == null) return false;
            foreach (JsonObject j in list) if (j != null && j["code"].AsString() == code) return true;
            return false;
        }

        private static bool Append(ref JsonObject[] list)
        {
            if (Has(list, GoreIds.BehaviorCode)) return false;
            var obj = new JsonObject(new JObject { ["code"] = GoreIds.BehaviorCode });
            int n = list?.Length ?? 0;
            var next = new JsonObject[n + 1];
            if (n > 0) Array.Copy(list, next, n);
            next[n] = obj;
            list = next;
            return true;
        }
    }
}
