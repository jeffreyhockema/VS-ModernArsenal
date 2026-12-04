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
}
