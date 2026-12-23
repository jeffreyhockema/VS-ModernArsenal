using ProtoBuf;

namespace ModernArsenal.Gore.Shared
{
    // FROZEN CONTRACT. All gore packets travel server -> client on channel GoreIds.Channel (registered by GoreModule.Start on both
    // sides). Transient FX only: anything that must survive (wounds, severed parts, gib entities) lives in WatchedAttributes /
    // real entities and reaches late joiners through the normal entity sync. Positions are relative to the entity (or to
    // Origin*) so floats stay precise. Every array may be null (protobuf-net drops empty arrays).

    /// <summary>One gore event: a shot (all pellets) or one explosion. Built by W1 (GoreServer), consumed by W1 (GoreFxClient).</summary>
    [ProtoContract]
    public class GoreFxPacket
    {
        /// <summary>Shooter entity id (0 = none / unknown, e.g. an offline thrower).</summary>
        [ProtoMember(1)] public long ShooterId;
        /// <summary><see cref="GoreCause"/>.</summary>
        [ProtoMember(2)] public byte Cause;
        /// <summary>Seed for every random choice the clients make (droplet directions, splat variants). Same seed = same visuals.</summary>
        [ProtoMember(3)] public int Seed;
        /// <summary>Shot origin (bullets) or blast centre (explosions), world coordinates (InternalY).</summary>
        [ProtoMember(4)] public double OriginX;
        [ProtoMember(5)] public double OriginY;
        [ProtoMember(6)] public double OriginZ;
        /// <summary><see cref="CaliberClass"/> of the round (bullets) or Explosive.</summary>
        [ProtoMember(7)] public byte Caliber;
        /// <summary>One entry per entity that was hit.</summary>
        [ProtoMember(8)] public GoreHitFx[] Hits;
        /// <summary>Explosions: injure radius (scorch size, splat radius).</summary>
        [ProtoMember(9)] public float Radius;

        public GoreFxPacket() { }
    }

    /// <summary>Everything that happened to one entity in one event.</summary>
    [ProtoContract]
    public class GoreHitFx
    {
        [ProtoMember(1)] public long EntityId;
        /// <summary>Material code from config/gore/materials.json ("blood", "ichor", "oil", "wood"...), resolved by the server.</summary>
        [ProtoMember(2)] public string Material;
        /// <summary>Per pellet 6 floats: hit point relative to entity.Pos (X, InternalY, Z) and the normalized shot direction.</summary>
        [ProtoMember(3)] public float[] Pellets;
        /// <summary>Per pellet <see cref="GorePelletFlags"/>.</summary>
        [ProtoMember(4)] public byte[] PelletFlags;
        /// <summary>Per pellet flagged Exit, in pellet order: 3 floats, exit point relative to entity.Pos.</summary>
        [ProtoMember(5)] public float[] Exits;
        /// <summary>Damage actually applied (after multipliers); scales the spray.</summary>
        [ProtoMember(6)] public float Damage;
        /// <summary><see cref="GoreHitFlags"/>.</summary>
        [ProtoMember(7)] public byte Flags;
        /// <summary>Part codes severed by THIS event (blood fountain at the stump, the piece itself is a gib entity).</summary>
        [ProtoMember(8)] public string[] Severed;
        /// <summary>Explosions: direction + strength of the push (blood thrown away from the blast). Bullets: unused.</summary>
        [ProtoMember(9)] public float ImpulseX;
        [ProtoMember(10)] public float ImpulseY;
        [ProtoMember(11)] public float ImpulseZ;
        /// <summary>Entity position at the time of the event (the entity may already be despawned / gibbed on arrival).</summary>
        [ProtoMember(12)] public double PosX;
        [ProtoMember(13)] public double PosY;
        [ProtoMember(14)] public double PosZ;

        public GoreHitFx() { }
    }

    /// <summary>
    /// Server -> nearby clients: a reactive target was hit (steel plate ding, gel / melon burst); one per target per shot. Built and consumed by W4.
    /// Persistent target state (plate down, block gone) is block-entity / block state; this only carries the transient FX.
    /// </summary>
    [ProtoContract]
    public class TargetFxPacket
    {
        [ProtoMember(1)] public int X;
        [ProtoMember(2)] public int Y;
        [ProtoMember(3)] public int Z;
        /// <summary>0 = steel hit, 1 = steel topple, 2 = gel hit, 3 = gel burst, 4 = melon hit, 5 = melon burst.</summary>
        [ProtoMember(4)] public byte Kind;
        /// <summary>Hit point relative to the block origin.</summary>
        [ProtoMember(5)] public float HitX;
        [ProtoMember(6)] public float HitY;
        [ProtoMember(7)] public float HitZ;
        [ProtoMember(8)] public float DirX;
        [ProtoMember(9)] public float DirY;
        [ProtoMember(10)] public float DirZ;
        /// <summary>Impulse in arbitrary units (swing amplitude / burst size).</summary>
        [ProtoMember(11)] public float Impulse;
        [ProtoMember(12)] public int Seed;
        [ProtoMember(13)] public byte Caliber;
        /// <summary>v06r-client GORE-8: dimension of the block (appended member; an old peer reads 0 = the normal world).</summary>
        [ProtoMember(14)] public int Dim;
        /// <summary>
        /// review-2026-12: pellets of this ONE shot on the target (the packet sums them: Impulse is the total). Appended member; an
        /// older peer reads 0, which means 1.
        /// </summary>
        [ProtoMember(15)] public int Hits;
        /// <summary>review-2026-12: steel: hit points (xyz triples, relative to the block origin) of the further pellets on the plate, for their lead marks; null = none.</summary>
        [ProtoMember(16)] public float[] Marks;

        public TargetFxPacket() { }
    }
}
