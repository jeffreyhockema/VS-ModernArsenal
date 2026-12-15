namespace ModernArsenal.Shared
{
    /// <summary>ItemStack runtime attribute keys (stack.Attributes).</summary>
    public static class ArsenalAttr
    {
        /// <summary>int: loaded rounds</summary>
        public const string Ammo = "ma:ammo";
        /// <summary>int: index into FirearmProps.FireModes</summary>
        public const string Mode = "ma:mode";
        /// <summary>bool: gun is jammed</summary>
        public const string Jammed = "ma:jammed";
        /// <summary>tree: slot name -> ItemStack</summary>
        public const string Attach = "ma:attach";
        /// <summary>bool: freshly restored from rust; raises the jam chance until the gun has been fully repaired once at the bench.</summary>
        public const string Worn = "ma:worn";
        /// <summary>string: finish (camo) id from config/camo.json, absent = factory. Set at the gunsmith bench (CamoUtil).</summary>
        public const string Camo = "ma:camo";
        /// <summary>bool (v053-meteoric): on an iron gun part, smithed from meteoric iron; on a gun, every metal part it was built or
        /// restored with was one. Look only (a faint blue-grey on the metal, CamoUtil), never a stat. See MeteoricRules.</summary>
        public const string Meteoric = "ma:meteoric";
        /// <summary>int: last client shot sequence number the server processed for this gun (client ammo prediction).</summary>
        public const string Seq = "ma:seq";

        /// <summary>string: ammo type of the loaded rounds ("fmj" when absent). Written by the server only.</summary>
        public const string LoadedType = "ma:ltype";
        /// <summary>int: before v0.500, ONE case wear tier (0 fresh, 1..3) for all rounds in the gun. Read once as the legacy value of LoadedTiers, then removed.</summary>
        public const string LoadedTier = "ma:ltier";
        /// <summary>int[]: case wear of the rounds in the gun as (tier, count) runs in firing order (absent = all factory rounds; v0.500, replaces LoadedTier). Server only.</summary>
        public const string LoadedTiers = "ma:ltiers";
        /// <summary>ItemStack attribute of a reloaded ammo stack: wear tier (1 once-fired, 2 worn, 3 tired) of the case it was loaded in. Fresh ammo has none, so it keeps stacking.</summary>
        public const string CaseTier = "casetier";
        /// <summary>string: ammo type the next reload loads ("fmj" when absent). Written by the server only (cycle key).</summary>
        public const string SelectedType = "ma:stype";

        /// <summary>Attachment slots in canonical order (also used by AttachmentUtil.CacheKey).</summary>
        public static readonly string[] Slots = { "optic", "muzzle", "magazine", "underbarrel", "bayonet" /* v06-bayonet */ };

        public const string SlotOptic = "optic";
        public const string SlotMuzzle = "muzzle";
        public const string SlotMagazine = "magazine";
        public const string SlotUnderbarrel = "underbarrel";
        public const string SlotBayonet = "bayonet";   // v06-bayonet
    }

    /// <summary>Shared identifiers.</summary>
    public static class ArsenalIds
    {
        public const string ModId = "modernarsenal";

        public const string ChannelConfig = "modernarsenal-config";
        public const string ChannelFire = "modernarsenal-fire";
        public const string ChannelExplosives = "modernarsenal-explosives";
        public const string ChannelGunsmith = "modernarsenal-gunsmith";

        /// <summary>Item code prefix of guns: "gun-m4a1".</summary>
        public const string GunCodePrefix = "gun-";
        /// <summary>Item code prefix of attachments: "attachment-acog".</summary>
        public const string AttachmentCodePrefix = "attachment-";

        public const string LangAttachErrSlot = "modernarsenal:attach-err-slot";
        public const string LangAttachErrIncompatible = "modernarsenal:attach-err-incompatible";
        public const string LangAttachErrOccupied = "modernarsenal:attach-err-occupied";
        public const string LangAttachErrConflict = "modernarsenal:attach-err-conflict";   // v06-bayonet: a bayonet and a muzzle device exclude each other
    }
}
