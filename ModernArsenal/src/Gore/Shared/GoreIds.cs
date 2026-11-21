namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// FROZEN CONTRACT (docs/GORE_ARCHITECTURE.md): every id, attribute key, asset path and render order of the gore system.
    /// Workstreams never invent their own keys for shared state; add new private keys in your own folder with the "ma:" prefix.
    /// </summary>
    public static class GoreIds
    {
        public const string Channel = "modernarsenal-gore";

        /// <summary>Entity behaviour class + code injected into every gore-capable entity type (both sides), see GoreBehaviorInjector (W3).</summary>
        public const string BehaviorCode = "magore";

        // ------------------------------------------------------------ entity WatchedAttributes (synced, persisted)
        /// <summary>byte[]: <see cref="WoundRecord.Pack"/> list (ring, newest last, capped by GoreServerConfig.MaxWoundsPerEntity).</summary>
        public const string AttrWounds = "ma:wounds";
        /// <summary>string[] (StringArrayAttribute): severed part codes of this entity (part map codes, e.g. "head", "legFL").</summary>
        public const string AttrSevered = "ma:severed";
        /// <summary>bool: the whole body was gibbed. Clients hide the corpse mesh; the server despawns it shortly after.</summary>
        public const string AttrGibbed = "ma:gibbed";
        /// <summary>string: material override (wins over config/gore/materials.json), e.g. set by other mods.</summary>
        public const string AttrMaterial = "ma:goremat";

        // ------------------------------------------------------------ entity Attributes (server only, persisted, NOT synced)
        /// <summary>float 0..1: share of the normal harvest that is still on the corpse (1 - sum of gib shares). Default 1.</summary>
        public const string AttrHarvestMult = "ma:harvestMult";
        /// <summary>bool: the harvest multiplier was applied to the generated harvestable inventory.</summary>
        public const string AttrHarvestApplied = "ma:harvestApplied";
        /// <summary>int: how many sever events this corpse has had (caps corpse-shooting).</summary>
        public const string AttrSeverCount = "ma:severCount";

        // ------------------------------------------------------------ gib entity (modernarsenal:gib)
        public const string GibEntityCode = "modernarsenal:gib";
        public const string GibEntityClass = "MAEntityGib";
        public const string GibRendererClass = "MAGibRenderer";
        /// <summary>long: entity id of the creature the piece came from (clients use its live pose when it is loaded).</summary>
        public const string AttrGibSourceId = "ma:gibSrcId";
        /// <summary>string: entity code of the source creature (shape + textures when the source is not loaded).</summary>
        public const string AttrGibSourceCode = "ma:gibSrcCode";
        /// <summary>int: the source's "textureIndex" WatchedAttribute (alternate textures).</summary>
        public const string AttrGibTexIndex = "ma:gibTexIdx";
        /// <summary>string: part code ("head", "legFL") or "chunk:&lt;n&gt;" for a generic meat chunk.</summary>
        public const string AttrGibPart = "ma:gibPart";
        /// <summary>string: element path of the part root in the source shape ("Origin/Rear/Midsection/Chest/Neck").</summary>
        public const string AttrGibRootPath = "ma:gibRoot";
        /// <summary>string: gore material code (blood, ichor, oil...).</summary>
        public const string AttrGibMaterial = "ma:gibMat";
        /// <summary>int: seed for the tumble / chunk variant.</summary>
        public const string AttrGibSeed = "ma:gibSeed";
        /// <summary>float (server only Attributes): share of the source creature's harvest this piece yields.</summary>
        public const string AttrGibShare = "ma:gibShare";
        /// <summary>float (server only Attributes): the source's animalWeight at death (food drops scale with it).</summary>
        public const string AttrGibAnimalWeight = "ma:gibWeight";

        // ------------------------------------------------------------ assets (domain modernarsenal unless noted)
        /// <summary>Loaded from EVERY domain (other mods add entries): assets/&lt;domain&gt;/config/gore/materials.json.</summary>
        public const string MaterialsAsset = "config/gore/materials.json";
        public const string CalibersAsset = "config/gore/calibers.json";
        /// <summary>Folder (every domain): one part map per creature family.</summary>
        public const string PartMapsFolder = "config/gore/parts/";
        /// <summary>The pre-packed decal atlas (W4 generates, W2 renders): texture + its index.</summary>
        public const string DecalAtlasTexture = "textures/gore/decalatlas.png";
        public const string DecalAtlasIndex = "config/gore/decalatlas.json";
        /// <summary>Blood flecks on the first-person gun / scope lens (W4 generates, W1 renders).</summary>
        public const string GunFleckTexture = "textures/gore/gunflecks.png";
        public const string LensFleckTexture = "textures/gore/lensflecks.png";
        /// <summary>Custom decal shader: assets/modernarsenal/shaders/madecal.vsh/.fsh (W2).</summary>
        public const string DecalShaderName = "madecal";

        // ------------------------------------------------------------ sounds (W4 generates; everyone references these paths)
        public const string SndFleshHit = "modernarsenal:sounds/gore/flesh-hit";        // 4 variants: flesh-hit1..4
        public const string SndFleshHeavy = "modernarsenal:sounds/gore/flesh-heavy";    // large calibre / exit
        public const string SndHeadshot = "modernarsenal:sounds/gore/headshot-burst";
        public const string SndSever = "modernarsenal:sounds/gore/sever";
        public const string SndGib = "modernarsenal:sounds/gore/gib-splat";
        public const string SndGibLand = "modernarsenal:sounds/gore/gib-land";
        public const string SndIchorHit = "modernarsenal:sounds/gore/ichor-hit";
        public const string SndMetalHit = "modernarsenal:sounds/gore/metal-hit";        // locust / mechanical
        public const string SndWoodHit = "modernarsenal:sounds/gore/wood-hit";          // dummy
        public const string SndSteelDing = "modernarsenal:sounds/gore/steel-ding";      // steel plate, 3 variants
        public const string SndSteelTopple = "modernarsenal:sounds/gore/steel-topple";
        public const string SndGelBurst = "modernarsenal:sounds/gore/gel-burst";
        public const string SndMelonBurst = "modernarsenal:sounds/gore/melon-burst";
        public const string SndDrip = "modernarsenal:sounds/gore/drip";

        // ------------------------------------------------------------ render orders (EnumRenderStage + order)
        /// <summary>W2 block + attached decals: AfterOIT (blended over the finished opaque + OIT scene, like vanilla block-break decals at 0.5).</summary>
        public const double RenderOrderDecals = 0.45;
        /// <summary>W1 blood on the first-person gun: AfterOIT, after the view-model flash (0.5).</summary>
        public const double RenderOrderGunFlecks = 0.52;
        /// <summary>W3 gib meshes: Opaque.</summary>
        public const double RenderOrderGibs = 0.4;
        /// <summary>W4 steel plate / target BE renderers: Opaque.</summary>
        public const double RenderOrderTargets = 0.41;

        // ------------------------------------------------------------ block entity packet ids (>= 2000, see API_NOTES §3)
        public const int BePacketTargetReset = 2101;

        // ------------------------------------------------------------ SafeRun contexts (unique per side)
        public const string CtxServerShot = "server.gore-shot";
        public const string CtxServerExplosion = "server.gore-explosion";
        public const string CtxClientFx = "client.gore-fx";
        public const string CtxClientDecals = "client.gore-decals";
        public const string CtxClientBody = "client.gore-body";
        public const string CtxClientGunFlecks = "client.gore-gunflecks";
        public const string CtxClientTargets = "client.gore-targets";
    }
}
