using System;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>Visual gore level. The effective level is the LOWER of the server cap and the client choice (GoreSettings).</summary>
    public enum GoreLevel : byte
    {
        /// <summary>No blood, no wounds, no severed parts (bodies stay whole, gibs draw as wrapped carcass bundles). Hits show a neutral dust puff. Bullet holes on blocks stay (not gore).</summary>
        Off = 0,
        /// <summary>Small dark sprays, few short-lived splats, small wound marks; no exit sprays, no headshot burst, no dismemberment visuals, no blood on the gun.</summary>
        Reduced = 1,
        /// <summary>Everything (the default).</summary>
        Full = 2,
    }

    /// <summary>Ballistic class of a round: drives spray size, exit chance and dismemberment (config/gore/calibers.json).</summary>
    public enum CaliberClass : byte
    {
        None = 0,
        Pistol = 1,        // 9mm, .45 ACP
        Magnum = 2,        // .50 AE
        Intermediate = 3,  // 5.56, 7.62x39
        FullPower = 4,     // 7.62x51
        AntiMateriel = 5,  // .50 BMG
        Buckshot = 6,      // 12 ga buck (per pellet)
        Slug = 7,          // 12 ga slug
        Explosive = 8,     // rockets, grenades
        Melee = 9,         // reserved
    }

    /// <summary>What caused a gore event.</summary>
    public enum GoreCause : byte
    {
        Bullet = 0,
        Explosion = 1,
        Fall = 2,      // reserved
        Other = 3,
    }

    /// <summary>Kind of a wound / mark stored in <see cref="WoundRecord"/>.</summary>
    public enum WoundKind : byte
    {
        Entry = 0,     // bullet entry wound (flesh) / ichor puncture / dent
        Exit = 1,      // larger exit wound
        Graze = 2,     // elongated, along the shot direction
        Burn = 3,      // explosion scorch on the body
        Stump = 4,     // severed limb cap on the parent element
        Hole = 5,      // non-flesh bullet hole (wood dummy, mechanical plating)
    }

    /// <summary>Kind of a block decal (W2).</summary>
    public enum DecalKind : byte
    {
        Splat = 0,       // projected fluid splatter (blood/ichor/oil/juice)
        Drip = 1,        // small round drop / trail spot
        Smear = 2,       // elongated (gravity run-down on walls, drag)
        Pool = 3,        // growing pool under a corpse
        BulletHole = 4,  // per block material
        Scorch = 5,      // explosion
        Chip = 6,        // small impact chip without a hole (soft blocks, leaves)
    }

    /// <summary>Per-pellet flags in <see cref="GoreHitFx.PelletFlags"/>.</summary>
    [Flags]
    public enum GorePelletFlags : byte
    {
        None = 0,
        Head = 1,
        /// <summary>The round went through: an exit spray at the matching <see cref="GoreHitFx.Exits"/> triplet.</summary>
        Exit = 2,
        /// <summary>The shooter's client already predicted the entry spray for this pellet (it skips it).</summary>
        Predicted = 4,
        /// <summary>Point-blank (&lt; GoreServerConfig.PointBlankDistance): blood on the shooter's gun if the shot kills.</summary>
        PointBlank = 8,
    }

    /// <summary>Per-entity flags in <see cref="GoreHitFx.Flags"/>.</summary>
    [Flags]
    public enum GoreHitFlags : byte
    {
        None = 0,
        Killed = 1,
        Headshot = 2,
        Gibbed = 4,
        /// <summary>The target was already dead (corpse shot: no damage, gore only).</summary>
        Corpse = 8,
        /// <summary>The target is a player: never severed/gibbed, wounds only when allowed.</summary>
        Player = 16,
        /// <summary>v0.4: the head burst (hidden like a sever, bits instead of an intact piece): clients draw the big burst spray.</summary>
        HeadBurst = 32,
    }
}
