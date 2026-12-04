using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using ModernArsenal.Gunsmith;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v052-heavy: third-person bipod legs. MAItemFirearm.OnBeforeRender asks for the mesh stage of the gun in a player's hand
    /// (Gunsmith/AttachmentRenderer builds and caches the 4 unfold stages per gun look). This client's own player uses the predicted
    /// leg weight of FirearmClient.Heavy.cs; every other player the server's watched attribute <c>ma:bipod</c>, eased here per entity.
    /// </summary>
    public static class BipodVisuals
    {
        /// <summary>Leg weight of this client's own player (set per frame by FirearmClient).</summary>
        public static float LocalWeight;

        private struct Other { public float W; public long Ms; }
        private static readonly Dictionary<long, Other> others = new Dictionary<long, Other>();

        /// <summary>0 = folded (the plain gun mesh), 1..<see cref="AttachmentRenderer.BipodStages"/> = unfolding / deployed.</summary>
        public static int StageFor(ICoreClientAPI capi, Entity holder, FirearmProps props)
        {
            if (holder == null || props?.Bipod == null || props.Bipod.Legs.Length == 0 || capi?.World == null) return 0;
            float w;
            if (holder == capi.World.Player?.Entity) w = LocalWeight;
            else
            {
                bool deployed = holder.WatchedAttributes.GetInt(BipodRules.AttrKey, 0) != 0;
                long now = capi.ElapsedMilliseconds;
                if (!others.TryGetValue(holder.EntityId, out Other o)) o = new Other { W = deployed ? 1f : 0f, Ms = now };
                float dt = (now - o.Ms) / 1000f;
                if (dt > 0f) o.W = BipodRules.StepWeight(o.W, deployed, dt > 0.5f ? 0.5f : dt);
                o.Ms = now;
                if (others.Count > 256) others.Clear();   // players come and go: never grows without bound
                others[holder.EntityId] = o;
                w = o.W;
            }
            int stage = (int)System.Math.Round(w * AttachmentRenderer.BipodStages);
            return stage < 0 ? 0 : stage > AttachmentRenderer.BipodStages ? AttachmentRenderer.BipodStages : stage;
        }

        public static void Clear() { others.Clear(); LocalWeight = 0f; }
    }
}
