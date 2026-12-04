using ProtoBuf;

namespace ModernArsenal.Explosives
{
    /// <summary>Server -> single client: "you were flashed". All values are final (the server did LOS/facing math).</summary>
    [ProtoContract]
    public class FlashPacket
    {
        /// <summary>0..1 peak whiteness of the overlay.</summary>
        [ProtoMember(1)] public float Intensity;
        /// <summary>Seconds until the overlay has fully faded (up to ~4).</summary>
        [ProtoMember(2)] public float Duration;
    }

    /// <summary>
    /// v052-underfire, server -> a nearby client: "a blast went off near you". Amount (0..1) is final: the server worked it out from the distance to
    /// the blast, its injure radius and line of sight (<c>Suppression.BlastAmount</c>). The client builds suppression (visual only) from it.
    /// </summary>
    [ProtoContract]
    public class SuppressPacket
    {
        [ProtoMember(1)] public float Amount;
    }
}
