using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v060-fix-items: the first-person hold of the non-gun items (ammo, cases, primers, powder, dies, moulds, presses, attachments, parts).
    /// VS 1.22 draws an item in first AND third person with its tpHandTransform (fpHandTransform is obsolete). In the vanilla held-ready
    /// pose (the arm raised for ~2.3 s after a slot change or a use) the hand is just below the bottom-right corner of the screen, so a
    /// small item held in the palm was never seen; vanilla tools show only because they are long. tools/shapepreview/derive-transforms.js
    /// derives a separate first-person transform per item (bigger floor size, raised into the corner of the view) and
    /// tools/merge/merge-transforms.js writes it to attributes.maFpHand ({ "*": tf } or { "&lt;item code&gt;": tf }). This client system
    /// gives every such item a render behaviour that swaps the transform for the LOCAL player's own held stack in (non-immersive) first
    /// person; third person, other players, the GUI and the ground keep the item's own transforms.
    /// </summary>
    public class FpHeldItemsSystem : ModSystem
    {
        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Client;

        public override void StartClientSide(ICoreClientAPI api)
        {
            api.Event.LevelFinalize += () => SafeRun.Guard(api.Logger, "client.fpheld", () => Attach(api));
        }

        private static void Attach(ICoreClientAPI capi)
        {
            int n = 0;
            foreach (Item item in capi.World.Items)
            {
                if (item?.Code == null || item.Code.Domain != ArsenalIds.ModId) continue;
                if (item is MAItemFirearm || item is MAItemGrenade) continue;   // guns and grenades have their own first-person renderers
                JsonObject a = item.Attributes?["maFpHand"];
                if (a == null || !a.Exists) continue;
                ModelTransform tf = Pick(a.Token as JObject, item.Code.Path);
                if (tf == null) continue;
                if (item.CollectibleBehaviors.Any(b => b is FpHeldBehavior)) continue;
                item.CollectibleBehaviors = item.CollectibleBehaviors.Append(new FpHeldBehavior(item, tf)).ToArray();
                n++;
            }
            capi.Logger.Debug("[ModernArsenal] first-person hold for {0} items", n);
        }

        /// <summary>The item's own entry, else "*". Public for the unit tests.</summary>
        public static ModelTransform Pick(JObject map, string code)
        {
            if (map == null) return null;
            JToken t = map[code] ?? map["*"];
            if (!(t is JObject o)) return null;
            var tf = new ModelTransform();
            tf.EnsureDefaultValues();
            // FastVec3f is a struct: assign whole values (calling Set on the field's copy would change nothing)
            if (o["translation"] is JObject tr) tf.Translation = V(tr, 0f);
            if (o["rotation"] is JObject ro) tf.Rotation = V(ro, 0f);
            if (o["origin"] is JObject or) tf.Origin = V(or, 0.5f);
            if (o["scale"] != null) tf.ScaleXYZ = new FastVec3f((float)o["scale"], (float)o["scale"], (float)o["scale"]);
            return tf;
        }

        private static FastVec3f V(JObject o, float def) => new FastVec3f(F(o, "x", def), F(o, "y", def), F(o, "z", def));
        private static float F(JObject o, string k, float def) => o[k] == null ? def : (float)o[k];
    }

    /// <summary>Render-only behaviour: the first-person transform for the local player's own held stack (see <see cref="FpHeldItemsSystem"/>).</summary>
    public class FpHeldBehavior : CollectibleBehavior
    {
        private readonly ModelTransform fp;
        private static bool failed;

        public FpHeldBehavior(CollectibleObject collObj, ModelTransform fp) : base(collObj) { this.fp = fp; }

        public override void OnBeforeRender(ICoreClientAPI capi, ItemStack itemstack, EnumItemRenderTarget target, ref ItemRenderInfo renderinfo)
        {
            if (failed || target != EnumItemRenderTarget.HandTp || renderinfo == null) return;
            try
            {
                IClientPlayer plr = capi.World?.Player;
                if (plr == null || plr.CameraMode != EnumCameraMode.FirstPerson || capi.Settings.Bool["immersiveFpMode"]) return;
                ItemSlot active = plr.InventoryManager?.ActiveHotbarSlot;
                if (active == null || itemstack != active.Itemstack) return;   // only the own right-hand stack (other players' are other stacks)
                if (renderinfo.InSlot != null && renderinfo.InSlot != active) return;
                renderinfo.Transform = fp;
            }
            catch (Exception e)
            {
                failed = true;
                SafeRun.Warn(capi.Logger, "client.fpheld", "FpHeldBehavior.OnBeforeRender failed, first-person hold disabled", e);
            }
        }
    }
}
