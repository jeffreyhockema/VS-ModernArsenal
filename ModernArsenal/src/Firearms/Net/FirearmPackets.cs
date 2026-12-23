using ProtoBuf;

namespace ModernArsenal.Firearms.Net
{
    // All packets travel on channel "modernarsenal-fire" (ArsenalIds.ChannelFire). Vec3d is not a proto type, so positions are
    // flattened into doubles / float arrays. Every packet has an explicit public parameterless constructor (protobuf-net).

    /// <summary>
    /// Client -> server: one trigger pull (one round). review-2026-12: the shot carries its un-spread aim line (<see cref="Aim"/>) and the
    /// cones the client used; the server clamps those to what it can verify and places every direction from the server-owned shot seed
    /// (Firearms/Ballistics/ShotSpread.cs), exactly as the shooter's client predicts them.
    /// </summary>
    [ProtoContract]
    public class FirePacket
    {
        /// <summary>Client shot sequence number; the server echoes the last processed one in the stack attribute ma:seq.</summary>
        [ProtoMember(1)] public int Seq;
        /// <summary>Ray origin (the client's eye position).</summary>
        [ProtoMember(2)] public double OriginX;
        [ProtoMember(3)] public double OriginY;
        [ProtoMember(4)] public double OriginZ;
        /// <summary>LEGACY (clients before review-2026-12): directions after spread, xyz triplets. Current clients leave it empty and send
        /// <see cref="Aim"/>; the server reads it only when Aim is missing, and then only as an aim line with no cone claimed.</summary>
        [ProtoMember(5)] public float[] Dirs;
        /// <summary>Unused by the server (ADS comes from GunActionPacket), kept for wire compatibility.</summary>
        [ProtoMember(6)] public bool Ads;
        /// <summary>Active hotbar slot number when the shot was fired (guards against slot races).</summary>
        [ProtoMember(7)] public int HotbarSlot;
        /// <summary>v06r-security (SRV-2): a patterned shotgun shell: the pattern half angle (degrees) the client used; both sides place the
        /// pellets from the server-owned shot seed (ShotPattern.Seeded). 0 = no pattern.</summary>
        [ProtoMember(8)] public float Pattern;
        /// <summary>review-2026-12: the aim line BEFORE spread (xyz floats; for realistic ballistics the bore line, for a lobbed grenade the
        /// leaf-tilted line).</summary>
        [ProtoMember(9)] public float[] Aim;
        /// <summary>review-2026-12: the cone half angle (degrees) the client spread the shot over: a bullet's spread, or a patterned shell's
        /// pointing error. The server raises it to what the shooter can honestly have (ShotSpread.Floor) and caps it.</summary>
        [ProtoMember(10)] public float Cone;

        public FirePacket() { }
    }

    public enum GunAction
    {
        Reload = 1,
        Unjam = 2,
        FireMode = 3,
        Ads = 4,
        CancelReload = 5,
        /// <summary>Select the next ammo type available in the inventory for the held gun (takes effect on the next reload).</summary>
        CycleAmmo = 6,
        /// <summary>Set the zero of the held gun's adjustable optic (Value = metres; the server keeps it in the stack, validated against the optic).</summary>
        Zero = 7,
        /// <summary>v06-bayonet: thrust with the held gun's fitted bayonet (the server aims from the player's own look direction).</summary>
        Bayonet = 8,
    }

    /// <summary>Client -> server: non-firing gun actions.</summary>
    [ProtoContract]
    public class GunActionPacket
    {
        [ProtoMember(1)] public int Action;
        /// <summary>FireMode: requested mode index. Ads: 1 = aiming, 0 = not. Reload: 1 = eject the partial en-bloc clip first (v06g-mech: the key was held).</summary>
        [ProtoMember(2)] public int Value;
        [ProtoMember(3)] public int HotbarSlot;

        public GunActionPacket() { }
    }

    public enum GunEvent
    {
        ReloadStart = 1,
        ReloadDone = 2,
        ReloadCancel = 3,
        ShellLoaded = 4,
        Jammed = 5,
        UnjamStart = 6,
        UnjamDone = 7,
        /// <summary>A shot was refused (no ammo / jammed / broken / rate). Lets the client resync its prediction.</summary>
        ShotRejected = 8,
        Broken = 9,
        /// <summary>An unjam request was refused (busy / not jammed / slot race). Lets the client leave "CLEARING JAM".</summary>
        UnjamCancel = 10,
        /// <summary>Notices the client words (full text mode) or turns into a click (minimal): out of the selected type / auto-switched to another type / no other type to cycle to. <see cref="GunEventPacket.Type"/> carries the type.</summary>
        NoneLeft = 11,
        Fallback = 12,
        NoOtherType = 13,
        /// <summary>v06g-mech: a staged reload (break-open, revolver, top-loaded bolt) stops inserting and closes the action (Duration = close seconds).</summary>
        ReloadClosing = 14,
    }

    /// <summary>Server -> shooter: authoritative state transitions the client mirrors for visuals/HUD.</summary>
    [ProtoContract]
    public class GunEventPacket
    {
        [ProtoMember(1)] public int Event;
        /// <summary>Seconds (ReloadStart: per magazine or per shell; UnjamStart: unjam time).</summary>
        [ProtoMember(2)] public float Duration;
        [ProtoMember(3)] public int HotbarSlot;
        /// <summary>ShotRejected / Broken: the fire sequence number this reply acknowledges (0 = none). Replaces a full stack resync.</summary>
        [ProtoMember(4)] public int AckSeq;
        /// <summary>Authoritative loaded rounds at the time of the event (-1 = not sent). Arrives before the stack sync does.</summary>
        [ProtoMember(5)] public int Ammo = -1;
        /// <summary>NoneLeft / Fallback: the ammo type concerned.</summary>
        [ProtoMember(6)] public string Type;

        public GunEventPacket() { }
    }

    /// <summary>Server -> shooter: one of the shooter's rounds damaged something.</summary>
    [ProtoContract]
    public class HitConfirmPacket
    {
        [ProtoMember(1)] public bool Headshot;
        [ProtoMember(2)] public bool Kill;

        public HitConfirmPacket() { }
    }

    public enum ShotHitType : byte
    {
        None = 0,
        Block = 1,
        Entity = 2,
    }

    /// <summary>Server -> nearby clients: play a gun sound locally (so the client's WeaponVolume option applies).</summary>
    [ProtoContract]
    public class GunSoundPacket
    {
        /// <summary>"modernarsenal:sounds/weapon/m4a1-fire" (resolved on the client: base name or numbered variants).</summary>
        [ProtoMember(1)] public string Path;
        [ProtoMember(2)] public double X;
        [ProtoMember(3)] public double Y;
        [ProtoMember(4)] public double Z;
        [ProtoMember(5)] public float Range;
        [ProtoMember(6)] public float Volume;
        /// <summary>true: no random pitch variation (flashbang bang).</summary>
        [ProtoMember(7)] public bool FixedPitch;
        // --- v06-audio (all optional: an old sender leaves them at 0 / null and the sound plays as before)
        /// <summary>Beyond this distance (blocks) the listener hears <see cref="DistantPath"/> instead of <see cref="Path"/>; 0 = no distant variant.</summary>
        [ProtoMember(8)] public float NearRange;
        [ProtoMember(9)] public string DistantPath;
        /// <summary>Audible range of the distant variant (blocks).</summary>
        [ProtoMember(10)] public float DistantRange;
        /// <summary>Ear-ring loudness 0..1 of an unsuppressed gun report (0 = never rings); the client checks distance and enclosure.</summary>
        [ProtoMember(11)] public float Ring;
        /// <summary>Speed of sound (m/s) for the distant delay; 0 = no delay.</summary>
        [ProtoMember(12)] public float SoundSpeed;

        public GunSoundPacket() { }
    }

    /// <summary>Server -> other nearby clients: draw another player's shot (muzzle flash, tracer, impacts, casing).</summary>
    [ProtoContract]
    public class ShotFxPacket
    {
        [ProtoMember(1)] public long ShooterId;
        /// <summary>Item id of the gun (mount points, casing type).</summary>
        [ProtoMember(2)] public int ItemId;
        [ProtoMember(3)] public double OriginX;
        [ProtoMember(4)] public double OriginY;
        [ProtoMember(5)] public double OriginZ;
        /// <summary>Hit / end positions, xyz triplets per pellet (relative to the origin, to keep floats precise).</summary>
        [ProtoMember(6)] public float[] Ends;
        /// <summary>ShotHitType per pellet.</summary>
        [ProtoMember(7)] public byte[] HitTypes;
        [ProtoMember(8)] public bool Suppressed;
        /// <summary>True for launchers (no tracer/casing; muzzle smoke instead).</summary>
        [ProtoMember(9)] public bool Projectile;

        // ---- realistic ballistics (BallisticsMode "realistic"): the observer simulates the flight itself; Ends / HitTypes stay empty
        /// <summary>True: simulate from Dirs / V0 / Load / Seed / wind (same deterministic engine as the server).</summary>
        [ProtoMember(10)] public bool Ballistic;
        /// <summary>The shooter's fire sequence number (pairs this packet with its ShotResultPacket).</summary>
        [ProtoMember(11)] public int ShotId;
        /// <summary>Unit launch directions, xyz per pellet (zero and spread already applied).</summary>
        [ProtoMember(12)] public float[] Dirs;
        /// <summary>Muzzle velocity, m/s.</summary>
        [ProtoMember(13)] public float V0;
        /// <summary>Load code ("ammo-556"), see config/ballistics/loads.json.</summary>
        [ProtoMember(14)] public string Load;
        [ProtoMember(15)] public int Seed;
        /// <summary>Wind the server used (m/s, horizontal).</summary>
        [ProtoMember(16)] public float WindX;
        [ProtoMember(17)] public float WindZ;
        /// <summary>The ammo never over-penetrates bodies (hollow points).</summary>
        [ProtoMember(18)] public bool NoOverPen;
        /// <summary>v052-gapfix: the shot came from an M203 under the barrel (the flash, smoke and tracer start at the launcher, not the rifle muzzle).</summary>
        [ProtoMember(19)] public bool Gl;

        public ShotFxPacket() { }
    }

    /// <summary>
    /// Server -> shooter and observers: where each pellet of a simulated shot really ended (sent when the last pellet stops). Clients
    /// compare it with their own simulation and redraw the impact at the server's point when they differ noticeably.
    /// </summary>
    [ProtoContract]
    public class ShotResultPacket
    {
        [ProtoMember(1)] public long ShooterId;
        [ProtoMember(2)] public int ShotId;
        [ProtoMember(3)] public double OriginX;
        [ProtoMember(4)] public double OriginY;
        [ProtoMember(5)] public double OriginZ;
        /// <summary>End points relative to the origin, xyz per pellet.</summary>
        [ProtoMember(6)] public float[] Ends;
        /// <summary>ShotHitType per pellet (Block / Entity / None).</summary>
        [ProtoMember(7)] public byte[] Types;

        public ShotResultPacket() { }
    }

    /// <summary>
    /// v052-gaps: server -> nearby clients (the thruster included): a bayonet thrust struck a block (it never breaks it). Each client plays
    /// the material sound and throws a few chips of the block (sparks on stone and metal) if its BayonetImpactFx setting is on.
    /// </summary>
    [ProtoContract]
    public class BayonetImpactPacket
    {
        /// <summary>Hit point on the block face.</summary>
        [ProtoMember(1)] public double X;
        [ProtoMember(2)] public double Y;
        [ProtoMember(3)] public double Z;
        /// <summary>The struck block.</summary>
        [ProtoMember(4)] public int BlockX;
        [ProtoMember(5)] public int BlockY;
        [ProtoMember(6)] public int BlockZ;
        /// <summary>BlockFacing index of the struck face (chips fly out of it).</summary>
        [ProtoMember(7)] public int Face;
        /// <summary>(int)BayonetImpact.</summary>
        [ProtoMember(8)] public int Kind;
    }
}
