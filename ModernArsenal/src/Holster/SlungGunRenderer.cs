using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Firearms;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Gunsmith;
using ModernArsenal.Shared;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v06-holster CLIENT: draws the long gun on a player's sling diagonally across the back and the pistol in its holster on the right
    /// hip (with the worn holster itself), for every other player and for yourself in third person; nothing in first person.
    ///
    /// The gun uses its real composite mesh (attachments + finish, the gunsmith's cached mesh) and is posed on attachment points of
    /// the animated seraph, so it follows the walk / sneak / aim bend of the body: "Back" (vanilla, UpperTorso) and "MaHolster" (added to
    /// the LowerTorso by patches/holster-attachpoint.json). Attachment point matrices are copied per entity by the animator, unlike the
    /// element poses, which can be shared between entities. Another mod's player shape without these points: the holster falls back
    /// to "Back" with an offset; without "Back" nothing is drawn (logged once).
    ///
    /// v060-fix-back: the leather is drawn too: the sling's strap (over the right shoulder, across the chest to the left hip and back to
    /// the gun's swivels; straight up the back without a gun) on the UpperTorso, and the belt the holster hangs on round the LowerTorso
    /// (config holster.strap / holster.belt, geometry in <see cref="StrapMesh"/>), so they follow the body like the guns.
    ///
    /// Cost: the bag contents are read every 250 ms (also other players' bags: the client knows them from the player data broadcast);
    /// meshes and local matrices are cached per gun stack / item; the frame loop allocates nothing (the strap cache key is built in Refresh, not per frame).
    /// </summary>
    public sealed class SlungGunRenderer : IRenderer
    {
        private const string Ctx = "client.holster-render", CtxTick = "client.holster-scan";
        private const double MaxRange = 64;

        private sealed class GunVis
        {
            public ItemStack Stack;          // identity: a new stack object (server sync) rebuilds
            public int Generation = -1;      // AttachmentRenderer.Generation the mesh belongs to
            public MultiTextureMeshRef Mesh;
            public float[] Local, LocalFallback;
            public string StrapKey = "-";    // review-2026-12: strap cache key, computed once in Refresh ("-": no gun), so the frame loop builds no string
            public readonly ItemRenderInfo Info = new ItemRenderInfo();
        }

        private sealed class Carried
        {
            public string Uid;
            public EntityPlayer Entity;
            public GunVis Long = new GunVis(), Pistol = new GunVis();
            public bool HolsterWorn, SlingWorn;
            public bool Seen;
            public readonly Vec4f Light = new Vec4f(1, 1, 1, 1);
        }

        private readonly ICoreClientAPI capi;
        private readonly HolsterPlacement place;
        private readonly Dictionary<string, Carried> byUid = new Dictionary<string, Carried>();
        private readonly List<Carried> list = new List<Carried>();
        private readonly List<string> drop = new List<string>();
        private readonly Dictionary<string, double[]> boundsByItem = new Dictionary<string, double[]>();
        private readonly Dictionary<string, float[]> localByKey = new Dictionary<string, float[]>();
        private readonly HashSet<string> warned = new HashSet<string>();
        private readonly Matrixf mat = new Matrixf();
        private readonly Vec4f white = new Vec4f(1, 1, 1, 1), noGlow = new Vec4f(1, 1, 1, 0);
        private float[] holsterLocal, holsterLocalFallback;
        private Item holsterItem, slingItem;
        private readonly Dictionary<string, MultiTextureMeshRef> strapByKey = new Dictionary<string, MultiTextureMeshRef>();   // v060-fix-back
        private MultiTextureMeshRef beltMesh;
        private bool beltTried;
        private long tickId;

        public double RenderOrder => 0.41;   // right after the entities (0.4): their ModelMat for this frame is ready
        public int RenderRange => 0;

        public SlungGunRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
            place = HolsterPlacement.Load(capi);
            SafeRun.Reset(Ctx);
            capi.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "modernarsenal-holster");
            tickId = capi.Event.RegisterGameTickListener(Scan, SafeRun.ErrorHandler(capi.Logger, CtxTick), 250);
            capi.Event.ReloadShapes += ClearCaches;
            capi.Event.ReloadTextures += ClearCaches;
            capi.Event.LeaveWorld += ClearAll;
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
            if (tickId != 0) capi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            capi.Event.ReloadShapes -= ClearCaches;
            capi.Event.ReloadTextures -= ClearCaches;
            capi.Event.LeaveWorld -= ClearAll;
            ClearAll();
        }

        private void ClearCaches()
        {
            foreach (Carried c in list) { c.Long = new GunVis(); c.Pistol = new GunVis(); }
            foreach (MultiTextureMeshRef m in strapByKey.Values) m?.Dispose();
            strapByKey.Clear();
            beltMesh?.Dispose();
            beltMesh = null;
            beltTried = false;
            slingItem = null;
            boundsByItem.Clear();
            localByKey.Clear();
            holsterLocal = holsterLocalFallback = null;
            holsterItem = null;
        }

        private void ClearAll()
        {
            ClearCaches();
            byUid.Clear();
            list.Clear();
        }

        // ================================================================== scan (every 250 ms)

        private void Scan(float dt)
        {
            IClientPlayer self = capi.World?.Player;
            if (self?.Entity == null) return;
            foreach (Carried c in list) c.Seen = false;
            Vec3d at = self.Entity.Pos.XYZ;
            foreach (IPlayer p in capi.World.AllOnlinePlayers)
            {
                if (p?.Entity is not EntityPlayer e || p.PlayerUID == null) continue;
                if (p.WorldData?.CurrentGameMode == EnumGameMode.Spectator) continue;
                if (e.Pos.Dimension != self.Entity.Pos.Dimension || e.Pos.SquareDistanceTo(at) > MaxRange * MaxRange) continue;
                ReadGear(p, out ItemStack longGun, out ItemStack pistol, out bool holster, out bool sling);
                if (longGun == null && pistol == null && !holster && !sling) continue;
                if (!byUid.TryGetValue(p.PlayerUID, out Carried c))
                {
                    c = new Carried { Uid = p.PlayerUID };
                    byUid[p.PlayerUID] = c;
                    list.Add(c);
                }
                c.Seen = true;
                c.Entity = e;
                c.HolsterWorn = holster;
                c.SlingWorn = sling;
                Refresh(c.Long, longGun, false);
                Refresh(c.Pistol, pistol, true);
                ReadLight(e, c.Light);
            }
            drop.Clear();
            foreach (Carried c in list) if (!c.Seen) drop.Add(c.Uid);
            foreach (string uid in drop) { list.Remove(byUid[uid]); byUid.Remove(uid); }
        }

        /// <summary>The guns on the player's first sling / holster (from the bag stacks' attributes: works for every player on this client).</summary>
        private void ReadGear(IPlayer p, out ItemStack longGun, out ItemStack pistol, out bool holster, out bool sling)
        {
            longGun = pistol = null;
            holster = sling = false;
            IInventory inv = p.InventoryManager?.GetOwnInventory("backpack");
            if (inv == null) return;
            int n = Math.Min(4, inv.Count);
            bool slingSeen = false;
            for (int i = 0; i < n; i++)
            {
                ItemStack bag = inv[i]?.Itemstack;
                MABehaviorGunBag b = MABehaviorGunBag.Of(bag);
                if (b == null) continue;
                if (b.Kind == GunBagKind.Sling)
                {
                    if (slingSeen) continue;
                    slingSeen = sling = true;
                    longGun = GunBagRules.GunIn(bag, capi.World);
                }
                else if (!holster)
                {
                    holster = true;
                    pistol = GunBagRules.GunIn(bag, capi.World);
                }
            }
        }

        private void Refresh(GunVis v, ItemStack stack, bool pistol)
        {
            if (stack?.Item == null) { v.Stack = null; v.Mesh = null; v.StrapKey = "-"; return; }
            if (ReferenceEquals(v.Stack, stack) && v.Generation == AttachmentRenderer.Generation && v.Mesh != null && !v.Mesh.Disposed) return;
            v.Stack = stack;
            v.Generation = AttachmentRenderer.Generation;
            v.Mesh = MeshFor(stack, v.Info);
            v.Local = LocalFor(stack.Item, pistol, false);
            v.LocalFallback = pistol ? LocalFor(stack.Item, true, true) : null;
            v.StrapKey = v.Local == null ? "-" : stack.Item.Code.ToString();
        }

        /// <summary>The gun's real mesh: the vanilla item mesh, replaced by the gunsmith's composite (attachments + finish) when it has one.</summary>
        private MultiTextureMeshRef MeshFor(ItemStack stack, ItemRenderInfo info)
        {
            try
            {
                Item item = stack.Item;
                info.ModelRef = capi.TesselatorManager.GetDefaultItemMeshRef(item);
                AttachmentRenderer.ApplyToRender(capi, stack, EnumItemRenderTarget.HandTp, ref info);
                if (item is MAItemFirearm gun && gun.Props.HasProjectile && GunStackUtil.GetAmmo(stack) <= 0 && !AttachmentUtil.HasAnyAttachment(stack))
                {
                    MultiTextureMeshRef empty = EmptyLauncherMesh.Get(capi, item);   // an unloaded launcher shows no warhead
                    if (empty != null) info.ModelRef = empty;
                }
                return info.ModelRef;
            }
            catch (Exception e)
            {
                WarnOnce("mesh:" + stack.Collectible?.Code, "Holster: no mesh for " + stack.Collectible?.Code + ": " + e.Message);
                return null;
            }
        }

        private float[] LocalFor(Item item, bool pistol, bool fallback)
        {
            string key = item.Code + (pistol ? "|p" : "|l") + (fallback ? "|f" : "");
            if (localByKey.TryGetValue(key, out float[] m)) return m;
            double[] b = BoundsOf(item);
            HolsterPlacement.Spot s = pistol ? place.Holster : place.Sling;
            float[] pos = fallback ? s.FallbackPos : s.Pos;
            if (!pistol && s.CategoryPos != null)
            {
                string cat = FirearmProps.FromCollectible(item).Category;
                if (cat != null && s.CategoryPos.TryGetValue(cat, out float[] add)) pos = HolsterPlacement.Add(pos, add);
            }
            m = HolsterPlacement.LocalMatrix(pos, s.Barrel, s.Up, ScaleOf(item), HolsterPlacement.RefPoint(b, pistol));
            localByKey[key] = m;
            return m;
        }

        /// <summary>The size the gun has in the hand (its tpHandTransform scale), so slung and held guns match.</summary>
        private static float ScaleOf(Item item)
        {
            ModelTransform t = item.TpHandTransform;
            float s = t == null ? 1f : t.ScaleXYZ.X;
            return s > 0.05f && s < 5f ? s : 1f;
        }

        private double[] BoundsOf(Item item)
        {
            string key = item.Code.ToString();
            if (boundsByItem.TryGetValue(key, out double[] b)) return b;
            try
            {
                capi.Tesselator.TesselateItem(item, out MeshData md);
                b = HolsterPlacement.Bounds(md?.xyz, md?.VerticesCount ?? 0);
            }
            catch (Exception e) { WarnOnce("bounds:" + key, "Holster: could not measure " + key + ": " + e.Message); b = null; }
            boundsByItem[key] = b;
            return b;
        }

        private void ReadLight(EntityPlayer e, Vec4f into)
        {
            // vanilla entity light rule: the brighter of the feet block and the one above
            BlockPos bp = e.Pos.AsBlockPos;
            Vec4f a = capi.World.BlockAccessor.GetLightRGBs(bp);
            Vec4f b = capi.World.BlockAccessor.GetLightRGBs(bp.Up());
            Vec4f l = a.A >= b.A ? a : b;
            into.Set(l.R, l.G, l.B, l.A);
        }

        // ================================================================== frame

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (list.Count == 0) return;
            SafeRun.Guard(capi.Logger, Ctx, RenderAll);
        }

        private void RenderAll()
        {
            IClientPlayer self = capi.World?.Player;
            if (self?.Entity == null) return;
            bool selfFp = self.CameraMode == EnumCameraMode.FirstPerson;
            IRenderAPI rapi = capi.Render;
            IShaderProgram prog = null;
            bool cullOff = false;
            try
            {
                foreach (Carried c in list)
                {
                    EntityPlayer e = c.Entity;
                    if (e == null || !e.Alive || !e.IsRendered) continue;
                    if (selfFp && e.EntityId == self.Entity.EntityId) continue;   // nothing extra in first person
                    if (e.Properties?.Client?.Renderer is not EntityShapeRenderer er || er.ModelMat == null) continue;
                    IAnimationManager am = e.AnimManager;
                    IAnimator anim = am?.Animator;
                    if (anim == null || (am.ActiveAnimationsByAnimCode != null && am.ActiveAnimationsByAnimCode.ContainsKey("lie"))) continue;
                    bool longOn = c.Long.Mesh != null && !c.Long.Mesh.Disposed && !BeingDrawn(e, am, c.Long.Stack);
                    bool pistolOn = c.Pistol.Mesh != null && !c.Pistol.Mesh.Disposed && !BeingDrawn(e, am, c.Pistol.Stack);
                    if (!longOn && !pistolOn && !c.HolsterWorn && !c.SlingWorn) continue;

                    if (prog == null)
                    {
                        prog = BeginShader(rapi);
                        rapi.GlDisableCullFace();
                        cullOff = true;
                    }
                    prog.Uniform("rgbaLightIn", c.Light);

                    if (longOn || c.SlingWorn)
                    {
                        AttachmentPointAndPose ap = anim.GetAttachmentPointPose(place.Sling.AttachPoint ?? "Back");
                        if (ap != null)
                        {
                            if (longOn) Draw(prog, er.ModelMat, ap, c.Long.Mesh, c.Long.Local);
                            if (c.SlingWorn) DrawElement(prog, er.ModelMat, ap, place.Strap?.Element, StrapFor(ap, longOn ? c.Long : null));
                        }
                        else WarnOnce("ap:" + e.Code, "Holster: player shape has no 'Back' attachment point (another mod's shape?), slung guns not drawn.");
                    }
                    if (pistolOn || c.HolsterWorn)
                    {
                        AttachmentPointAndPose ap = anim.GetAttachmentPointPose(place.Holster.AttachPoint ?? "MaHolster");
                        bool fb = false;
                        if (ap == null && place.Holster.FallbackAttachPoint != null)
                        {
                            ap = anim.GetAttachmentPointPose(place.Holster.FallbackAttachPoint);
                            fb = ap != null;
                        }
                        if (ap == null) continue;
                        if (pistolOn) Draw(prog, er.ModelMat, ap, c.Pistol.Mesh, fb ? c.Pistol.LocalFallback : c.Pistol.Local);
                        if (c.HolsterWorn)
                        {
                            MultiTextureMeshRef hm = HolsterMesh(fb, out float[] hl);
                            if (hm != null) Draw(prog, er.ModelMat, ap, hm, hl);
                            if (!fb) DrawElement(prog, er.ModelMat, ap, place.Belt?.Element, BeltMesh());   // v060-fix-back: the belt it hangs on
                        }
                    }
                }
            }
            finally
            {
                if (cullOff) rapi.GlEnableCullFace();
                prog?.Stop();
            }
        }

        private IShaderProgram BeginShader(IRenderAPI rapi)
        {
            IShaderProgram prog = rapi.StandardShader;
            prog.Use();
            prog.Uniform("dontWarpVertices", 0);
            prog.Uniform("addRenderFlags", 0);
            prog.Uniform("normalShaded", 1);
            prog.Uniform("tempGlowMode", 0);
            prog.Uniform("rgbaTint", white);
            prog.Uniform("alphaTest", 0.05f);
            prog.Uniform("damageEffect", 0f);
            prog.Uniform("overlayOpacity", 0f);
            prog.Uniform("averageColor", white);
            prog.Uniform("extraGlow", 0);
            prog.Uniform("extraZOffset", 0f);
            prog.Uniform("rgbaAmbientIn", rapi.AmbientColor);
            prog.Uniform("rgbaGlowIn", noGlow);
            prog.Uniform("rgbaFogIn", rapi.FogColor);
            prog.Uniform("fogMinIn", rapi.FogMin);
            prog.Uniform("fogDensityIn", rapi.FogDensity);
            prog.UniformMatrix("projectionMatrix", rapi.CurrentProjectionMatrix);
            prog.UniformMatrix("viewMatrix", rapi.CameraMatrixOriginf);
            return prog;
        }

        /// <summary>
        /// v052-gaps: the gun on the back / hip is the one this player is drawing (same item in the hand and its third-person draw animation
        /// running): the bag contents are read every 250 ms, so for a moment the gun would be both on the back and coming over the shoulder.
        /// A second gun of the same kind held normally (no draw animation) is still drawn on the sling.
        /// </summary>
        private static bool BeingDrawn(EntityPlayer e, IAnimationManager am, ItemStack slung)
        {
            ItemStack held = e.RightHandItemSlot?.Itemstack;
            if (held == null || slung == null || held.Collectible != slung.Collectible) return false;
            string draw = FirearmProps.FromCollectible(held.Collectible).DrawAnimation;
            return draw != null && am.ActiveAnimationsByAnimCode != null && am.ActiveAnimationsByAnimCode.ContainsKey(draw);
        }

        private void Draw(IShaderProgram prog, float[] modelMat, AttachmentPointAndPose ap, MultiTextureMeshRef mesh, float[] local)
        {
            if (mesh == null || local == null || ap.AnimModelMatrix == null) return;
            AttachmentPoint p = ap.AttachPoint;
            mat.Set(modelMat).Mul(ap.AnimModelMatrix);
            if (p != null)
            {
                mat.Translate((float)(p.PosX / 16.0), (float)(p.PosY / 16.0), (float)(p.PosZ / 16.0));
                if (p.RotationX != 0 || p.RotationY != 0 || p.RotationZ != 0)
                    mat.Rotate((float)(p.RotationX * GameMath.DEG2RAD), (float)(p.RotationY * GameMath.DEG2RAD), (float)(p.RotationZ * GameMath.DEG2RAD));
            }
            mat.Mul(local);
            prog.UniformMatrix("modelMatrix", mat.Values);
            capi.Render.RenderMultiTextureMesh(mesh, "tex");
        }

        /// <summary>v060-fix-back: a mesh authored in the frame of the element that owns the attachment point (only when that element is
        /// the expected one: another mod's player shape may hang the point elsewhere).</summary>
        private void DrawElement(IShaderProgram prog, float[] modelMat, AttachmentPointAndPose ap, string element, MultiTextureMeshRef mesh)
        {
            if (mesh == null || mesh.Disposed || ap.AnimModelMatrix == null) return;
            string owner = ap.AttachPoint?.ParentElement?.Name;
            if (element != null && owner != null && !string.Equals(owner, element, StringComparison.OrdinalIgnoreCase)) return;
            mat.Set(modelMat).Mul(ap.AnimModelMatrix);
            prog.UniformMatrix("modelMatrix", mat.Values);
            capi.Render.RenderMultiTextureMesh(mesh, "tex");
        }

        /// <summary>v060-fix-back: the sling strap, to the swivels of the slung gun (null: none, or being drawn). Built once per gun type.</summary>
        private MultiTextureMeshRef StrapFor(AttachmentPointAndPose ap, GunVis gun)
        {
            HolsterPlacement.StrapSpec s = place.Strap;
            if (s == null || place.Leather == null) return null;
            Item item = gun?.Stack?.Item;
            string key = item == null || gun.Local == null ? "-" : gun.StrapKey;
            if (strapByKey.TryGetValue(key, out MultiTextureMeshRef have)) return have;
            MultiTextureMeshRef made = null;
            try
            {
                Vec3d front = null, rear = null;
                if (key != "-")
                {
                    double[] b = BoundsOf(item);
                    AttachmentPoint p = ap.AttachPoint;
                    front = SwivelInElement(gun.Local, HolsterPlacement.SwivelPoint(b, s.FrontSwivel), p);
                    rear = SwivelInElement(gun.Local, HolsterPlacement.SwivelPoint(b, s.RearSwivel), p);
                }
                made = Upload(StrapMesh.SlingRuns(s, front, rear), SlingItem());
            }
            catch (Exception e) { WarnOnce("strap:" + key, "Holster: sling strap mesh failed: " + e.Message); }
            strapByKey[key] = made;
            return made;
        }

        private MultiTextureMeshRef BeltMesh()
        {
            if (beltTried) return beltMesh;
            beltTried = true;
            try { if (place.Belt != null && place.Leather != null) beltMesh = Upload(StrapMesh.BeltRuns(place.Belt), HolsterItem()); }
            catch (Exception e) { WarnOnce("belt", "Holster: belt mesh failed: " + e.Message); }
            return beltMesh;
        }

        private MultiTextureMeshRef Upload(List<StrapMesh.Run> runs, Item texItem)
        {
            if (texItem == null || runs.Count == 0) return null;
            ITexPositionSource itemSrc = capi.Tesselator.GetTextureSource(texItem);
            var src = new LeatherSource(itemSrc, place.Leather.Texture);
            MeshData md = StrapMesh.Build(capi, runs, src, place.Leather);
            return md == null ? null : capi.Render.UploadMultiTextureMesh(md);
        }

        /// <summary>A point of the slung gun's mesh (blocks) in the element frame of the attachment point, shape units.</summary>
        private static Vec3d SwivelInElement(float[] local, double[] q, AttachmentPoint p)
        {
            if (local == null || q == null) return null;
            Vec3d v = HolsterPlacement.Transform(local, q[0], q[1], q[2]);   // attachment point frame, blocks
            if (p != null && (p.RotationX != 0 || p.RotationY != 0 || p.RotationZ != 0))
            {
                float[] r = Mat4f.Create();
                Mat4f.RotateByXYZ(r, (float)(p.RotationX * GameMath.DEG2RAD), (float)(p.RotationY * GameMath.DEG2RAD), (float)(p.RotationZ * GameMath.DEG2RAD));
                v = HolsterPlacement.Transform(r, v.X, v.Y, v.Z);
            }
            double px = p?.PosX ?? 0, py = p?.PosY ?? 0, pz = p?.PosZ ?? 0;
            return new Vec3d(v.X * 16 + px, v.Y * 16 + py, v.Z * 16 + pz);
        }

        private Item SlingItem() => slingItem ??= capi.World.GetItem(new AssetLocation("modernarsenal", "gunsling"));
        private Item HolsterItem() => holsterItem ??= capi.World.GetItem(new AssetLocation("modernarsenal", "gunholster"));

        /// <summary>Resolves "leather" to the gear item's belt texture (by its code in the item, or its path).</summary>
        private sealed class LeatherSource : ITexPositionSource
        {
            private readonly ITexPositionSource inner;
            private readonly string code;
            public LeatherSource(ITexPositionSource inner, string code) { this.inner = inner; this.code = code; }
            public TextureAtlasPosition this[string textureCode] => inner["belt"] ?? inner[textureCode];
            public Size2i AtlasSize => inner.AtlasSize;
        }

        /// <summary>The worn holster: the holster item's own mesh, in the pistol frame (config holster.holsterRef / holsterScale).</summary>
        private MultiTextureMeshRef HolsterMesh(bool fallback, out float[] local)
        {
            local = null;
            if (HolsterItem() == null) return null;
            HolsterPlacement.Spot s = place.Holster;
            if (holsterLocal == null)
            {
                float[] r = s.HolsterRef ?? new[] { 2f, 6f, 8f };
                var refPt = new double[] { r[0] / 16.0, r[1] / 16.0, r[2] / 16.0 };
                holsterLocal = HolsterPlacement.LocalMatrix(s.Pos, s.Barrel, s.Up, s.HolsterScale, refPt);
                holsterLocalFallback = HolsterPlacement.LocalMatrix(s.FallbackPos, s.Barrel, s.Up, s.HolsterScale, refPt);
            }
            local = fallback ? holsterLocalFallback : holsterLocal;
            MultiTextureMeshRef m = capi.TesselatorManager.GetDefaultItemMeshRef(holsterItem);
            return m == null || m.Disposed ? null : m;
        }

        private void WarnOnce(string key, string msg)
        {
            if (warned.Add(key)) capi.Logger.Warning("[ModernArsenal] " + msg);
        }
    }
}
