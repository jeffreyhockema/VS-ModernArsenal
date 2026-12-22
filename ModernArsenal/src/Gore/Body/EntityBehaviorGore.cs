using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3. The <c>magore</c> entity behaviour, injected into every gore-capable entity type on both sides
    /// (<see cref="GoreBehaviorInjector"/>).
    /// <list type="bullet">
    /// <item>Both sides: <see cref="OnTesselation"/> removes severed subtrees through <c>willDeleteElements</c>, the vanilla
    /// path wearables use. Every removed element name AND every key-frame element name that would then be missing is passed,
    /// so Shape.ResolveReferences never warns. A gibbed body is hidden on clients by an empty selective-element list on its
    /// renderer instead (its shape, animator and attachment points stay whole).</item>
    /// <item>Server: the harvestable-inventory listener (<see cref="HarvestAdjuster"/>); player wounds cleared on revive and
    /// when healed to full.</item>
    /// <item>Client: one <see cref="WoundAnchor"/> per wound record, registered with the W2 attached decals; pose snapshots of
    /// parts that were just cut off (the gib renderer builds its mesh from them).</item>
    /// </list>
    /// Players are never dismembered: guard 3 of 3 (<see cref="OnTesselation"/> does nothing for EntityPlayer).
    /// </summary>
    public sealed class EntityBehaviorGore : EntityBehavior
    {
        private ICoreClientAPI capi;
        private float healAccum;

        // ------------------------------------------------ client state
        private readonly List<WoundRecord> records = new List<WoundRecord>();
        private readonly List<WoundAnchor> anchors = new List<WoundAnchor>();
        private readonly List<int> handles = new List<int>();
        private byte[] appliedBlob;
        private bool anchorsOn;
        private string severedKey = "";
        private bool gibbedApplied;
        private bool dismemberShown;
        private float pollAccum;
        private bool disposed;

        /// <summary>Part code -> (element name -> model matrix copy) taken just before the part was removed from the mesh.</summary>
        internal readonly Dictionary<string, Dictionary<string, float[]>> PoseSnapshots = new Dictionary<string, Dictionary<string, float[]>>(StringComparer.OrdinalIgnoreCase);

        public EntityBehaviorGore(Entity entity) : base(entity) { }

        public override string PropertyName() => GoreIds.BehaviorCode;

        internal IReadOnlyList<WoundAnchor> Anchors => anchors;
        internal int WoundCount => records.Count;

        public override void Initialize(EntityProperties properties, JsonObject attributes)
        {
            base.Initialize(properties, attributes);
            if (entity.World.Side == EnumAppSide.Server)
            {
                entity.WatchedAttributes.RegisterModifiedListener("harvestableInv", OnHarvestInvModified);
                return;
            }
            capi = entity.Api as ICoreClientAPI;
            entity.WatchedAttributes.RegisterModifiedListener(GoreIds.AttrWounds, OnWoundsModified);
            entity.WatchedAttributes.RegisterModifiedListener(GoreIds.AttrSevered, OnShapeStateModified);
            entity.WatchedAttributes.RegisterModifiedListener(GoreIds.AttrGibbed, OnShapeStateModified);
            BodyClient.Instance?.Register(this);
            dismemberShown = GoreSettings.ShowDismemberment;
            severedKey = SeveredKey();
            gibbedApplied = GoreAttr.IsGibbed(entity);
        }

        // ================================================================== server

        private void OnHarvestInvModified()
        {
            // vanilla GenerateDrops -> MarkPathDirty("harvestableInv") lands here synchronously (also every slot change)
            HarvestAdjuster.Apply(entity);
        }

        public override void OnGameTick(float deltaTime)
        {
            if (entity.World.Side == EnumAppSide.Server)
            {
                if (!(entity is EntityPlayer)) return;
                healAccum += deltaTime;
                if (healAccum < 1f) return;
                healAccum = 0;
                if (!entity.WatchedAttributes.HasAttribute(GoreIds.AttrWounds)) return;
                ITreeAttribute h = entity.WatchedAttributes.GetTreeAttribute("health");
                if (h != null && entity.Alive && h.GetFloat("currenthealth") >= h.GetFloat("maxhealth") - 0.01f) GoreAttr.ClearWounds(entity);
                return;
            }
            ClientTick(deltaTime);
        }

        /// <summary>
        /// review-2026-12: a fully gibbed corpse is removed a second after the gib (BodyServer.FullGib callback). If the world
        /// stopped or the chunk unloaded within that second it was saved as an invisible, still selectable body: remove it on
        /// load. Deferred to a main-thread task: this runs inside the chunk's entity load loop.
        /// </summary>
        public override void OnEntityLoaded()
        {
            base.OnEntityLoaded();
            if (entity.World.Side != EnumAppSide.Server || entity.Alive || !GoreAttr.IsGibbed(entity)) return;
            if (!(entity.Api is Vintagestory.API.Server.ICoreServerAPI sapi)) return;
            long id = entity.EntityId;
            sapi.Event.EnqueueMainThreadTask(() =>
            {
                try
                {
                    Entity c = sapi.World.GetEntityById(id);
                    if (c != null && c.State != EnumEntityState.Despawned && !c.Alive && GoreAttr.IsGibbed(c))
                        sapi.World.DespawnEntity(c, new EntityDespawnData { Reason = EnumDespawnReason.Removed });
                }
                catch (Exception ex) { SafeRun.Warn(sapi.Logger, "server.gore-gibdespawn", "Gore: removing a gibbed corpse failed", ex); }
            }, "ma-gibbedcorpse");
        }

        public override void OnEntityRevive()
        {
            if (entity.World.Side == EnumAppSide.Server) GoreAttr.ClearWounds(entity);
        }

        public override void OnEntityDespawn(EntityDespawnData despawn)
        {
            if (entity.World.Side == EnumAppSide.Client) DisposeClient();
            else BodyServerHolder.Forget(entity.EntityId);
            base.OnEntityDespawn(despawn);
        }

        // ================================================================== shape (both sides)

        public override void OnTesselation(ref Shape entityShape, string shapePathForLogging, ref bool shapeIsCloned, ref string[] willDeleteElements)
        {
            if (entity is EntityPlayer || entityShape?.Elements == null) return;   // guard 3: players never come apart
            try
            {
                bool client = entity.World.Side == EnumAppSide.Client;
                if (client)
                {
                    dismemberShown = GoreSettings.ShowDismemberment;
                    severedKey = SeveredKey();
                    gibbedApplied = GoreAttr.IsGibbed(entity);
                    if (!dismemberShown) { SetHidden(false); return; }
                }
                string[] severed = GoreAttr.GetSevered(entity);
                bool gibbed = client && GoreAttr.IsGibbed(entity);
                if (client && !gibbed) SetHidden(false);
                if (severed.Length == 0 && !gibbed) return;

                if (client) SetHidden(gibbed);
                var remove = new HashSet<string>(StringComparer.Ordinal);
                if (gibbed)
                {
                    // the whole body flew apart: draw nothing, but keep the shape, animator and attachment points intact
                    // (removing every element would make FloatUpWhenStuck and friends complain about the missing Center point)
                    SnapshotAll(entityShape);
                    return;
                }
                else
                {
                    BodyShapeInfo info = BodyShapeInfo.For(entity, entityShape.Elements, entityShape.Animations, entity.World.Logger);
                    if (info == null) return;
                    foreach (string code in severed)
                    {
                        BodyPart part = info.Part(code);
                        if (part == null) continue;
                        if (client && !PoseSnapshots.ContainsKey(part.Code)) Snapshot(part.Code, part.Names);
                        foreach (string n in part.Names) if (n != null) remove.Add(n);
                    }
                }
                if (remove.Count == 0) return;

                // key-frame elements that will be missing must be listed too, or the animator rebuild warns once per element
                var remaining = new HashSet<string>(StringComparer.Ordinal);
                var remainingCi = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                CollectRemaining(entityShape.Elements, remove, remaining, remainingCi);
                if (entityShape.Animations != null)
                {
                    foreach (Animation a in entityShape.Animations)
                    {
                        if (a?.KeyFrames == null) continue;
                        foreach (AnimationKeyFrame kf in a.KeyFrames)
                        {
                            if (kf?.Elements == null) continue;
                            foreach (string key in kf.Elements.Keys)
                            {
                                // never list a name that (case-insensitively) still exists: removal is case-insensitive
                                if (key != null && !remaining.Contains(key) && !remainingCi.Contains(key)) remove.Add(key);
                            }
                        }
                    }
                }
                if (willDeleteElements != null) foreach (string w in willDeleteElements) if (w != null) remove.Add(w);
                var arr = new string[remove.Count];
                remove.CopyTo(arr);
                willDeleteElements = arr;
            }
            catch (Exception e)
            {
                SafeRun.Warn(entity.World.Logger, entity.World.Side == EnumAppSide.Client ? "client.gore-tess" : "server.gore-tess", "Gore: could not apply severed parts to " + entity.Code, e);
            }
        }

        private const string HiddenSelector = "ma-gibbed-hidden";
        private static readonly string[] HideAll = { HiddenSelector };

        /// <summary>Client: an empty selective-elements list makes the renderer tesselate nothing (read right after OnTesselation).</summary>
        private void SetHidden(bool hidden)
        {
            if (!(entity.Properties?.Client?.Renderer is EntityShapeRenderer esr)) return;
            if (hidden) esr.OverrideSelectiveElements = HideAll;
            else if (esr.OverrideSelectiveElements == HideAll) esr.OverrideSelectiveElements = null;
        }

        private static void CollectRemaining(ShapeElement[] els, HashSet<string> removed, HashSet<string> into, HashSet<string> intoCi)
        {
            if (els == null) return;
            foreach (ShapeElement e in els)
            {
                if (e?.Name == null) continue;
                if (removed.Contains(e.Name)) continue;   // the whole subtree goes with it
                into.Add(e.Name);
                intoCi.Add(e.Name);
                CollectRemaining(e.Children, removed, into, intoCi);
            }
        }

        private void Snapshot(string partCode, string[] names)
        {
            IAnimator anim = entity.AnimManager?.Animator;
            if (anim == null || !entity.IsRendered && entity.Alive) return;
            var d = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
            // v06p-gorefix: this entity's own pose (PoseMatrices); the shared AnimModelMatrix only where there is no joint array
            bool own = PoseMatrices.Joints(anim) != null;
            float[] bind = own ? new float[16] : null;
            foreach (string n in names)
            {
                ElementPose p = n != null ? anim.GetPosebyName(n) : null;
                if (p == null) continue;
                if (!own) { if (p.AnimModelMatrix != null) d[n] = (float[])p.AnimModelMatrix.Clone(); continue; }
                var m = new float[16];
                if (!PoseMatrices.TryElement(anim, p.ForElement, bind, m)) return;   // not animated yet: no snapshot (rest pose)
                d[n] = m;
            }
            // a freshly loaded entity has never been animated (identity matrices): no snapshot, the gib uses the rest pose
            if (d.Count == 0 || (names.Length > 0 && names[0] != null && d.TryGetValue(names[0], out float[] rm) && IsIdentity(rm))) return;
            PoseSnapshots[partCode] = d;
        }

        private static bool IsIdentity(float[] m)
        {
            for (int i = 0; i < 16; i++) if (Math.Abs(m[i] - ((i % 5 == 0) ? 1f : 0f)) > 1e-6f) return false;
            return true;
        }

        private void SnapshotAll(Shape shape)
        {
            BodyShapeInfo info = BodyShapeInfo.For(entity, shape.Elements, shape.Animations, entity.World.Logger);
            if (info == null) return;
            foreach (BodyPart p in info.Parts) if (!PoseSnapshots.ContainsKey(p.Code)) Snapshot(p.Code, p.Names);
        }

        // ================================================================== client

        private string SeveredKey() => string.Join("|", GoreAttr.GetSevered(entity));

        private void OnWoundsModified()
        {
            if (!disposed) RebuildAnchors();
        }

        private void OnShapeStateModified()
        {
            if (disposed) return;
            string key = SeveredKey();
            bool gib = GoreAttr.IsGibbed(entity);
            if (key != severedKey || gib != gibbedApplied)
            {
                severedKey = key;
                gibbedApplied = gib;
                entity.MarkShapeModified();
            }
        }

        private void ClientTick(float dt)
        {
            if (disposed) return;
            pollAccum += dt;
            if (pollAccum < 0.25f) return;
            pollAccum = 0;
            // listeners can be skipped by full attribute syncs: poll the cheap references too
            byte[] blob = entity.WatchedAttributes.GetBytes(GoreIds.AttrWounds);
            bool show = GoreSettings.ShowWoundsOn(entity is EntityPlayer);
            if (!ReferenceEquals(blob, appliedBlob) || show != anchorsOn) RebuildAnchors();
            bool dm = GoreSettings.ShowDismemberment;
            if (dm != dismemberShown) { dismemberShown = dm; entity.MarkShapeModified(); }
            else OnShapeStateModified();
        }

        private void RebuildAnchors()
        {
            byte[] blob = entity.WatchedAttributes.GetBytes(GoreIds.AttrWounds);
            appliedBlob = blob;
            ClearAnchors();
            WoundRecord.Unpack(blob, records);
            anchorsOn = GoreSettings.ShowWoundsOn(entity is EntityPlayer);
            BodyClient bc = BodyClient.Instance;
            if (bc == null || records.Count == 0) return;
            IGoreDecals decals = GoreClientServices.Decals;
            GoreMaterial mat = GoreMaterialTable.Current.Resolve(entity);
            for (int i = 0; i < records.Count; i++)
            {
                var a = new WoundAnchor(capi, entity, records[i], mat);
                anchors.Add(a);
                if (!anchorsOn || decals == null) continue;
                try
                {
                    AttachedDecalSpec spec = bc.SpecFor(records[i], mat, a);
                    if (spec.Set == null) continue;
                    int h = decals.AddAttached(a, spec);
                    if (h > 0) handles.Add(h);
                }
                catch (Exception e) { SafeRun.Warn(capi.Logger, GoreIds.CtxClientBody, "Gore: adding a wound decal failed", e); }
            }
        }

        private void ClearAnchors()
        {
            foreach (WoundAnchor a in anchors) a.Kill();
            anchors.Clear();
            IGoreDecals decals = GoreClientServices.Decals;
            if (decals != null)
            {
                foreach (int h in handles)
                {
                    try { decals.RemoveAttached(h); } catch (Exception) { }
                }
            }
            handles.Clear();
        }

        private void DisposeClient()
        {
            if (disposed) return;
            disposed = true;
            ClearAnchors();
            records.Clear();
            BodyClient.Instance?.Unregister(this);
            // pose snapshots stay readable for gibs that spawn in the same frame; they die with this object
        }

        /// <summary>Client: drops every anchor (world leave / gore disposed).</summary>
        internal void ShutdownClient() => DisposeClient();

        /// <summary>Client: re-creates the decals (e.g. after W2 was reset).</summary>
        internal void RefreshClient()
        {
            if (!disposed) RebuildAnchors();
        }
    }

    /// <summary>Server-side holder so the behaviour can tell the pose cache that an entity is gone.</summary>
    internal static class BodyServerHolder
    {
        public static Action<long> ForgetHandler;
        public static void Forget(long id) { try { ForgetHandler?.Invoke(id); } catch (Exception) { } }
    }
}
