using System.Collections.Concurrent;
using ProtoBuf;
using Vintagestory.API.Common;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v06-holster: the only points where the firearm code learns about a draw (kept here so the hooks in FirearmClient / FirearmServer
    /// are one line each). Server: the drawn gun cannot fire until the draw time is over. Client: the next Equip of the drawn gun uses
    /// the draw time for its first-person raise and its local fire lockout.
    /// </summary>
    public static class HolsterHooks
    {
        /// <summary>Server tolerance: the client starts its lockout when the slot update arrives, i.e. later than the server's.</summary>
        public const long ServerToleranceMs = 100;

        // ---------------- server (per player uid; the server's ElapsedMilliseconds)
        private static readonly ConcurrentDictionary<string, long> drawEnd = new ConcurrentDictionary<string, long>();

        public static void SetServerDraw(string uid, long endMs) { if (uid != null) drawEnd[uid] = endMs; }

        public static void ClearServer(string uid) { if (uid != null) drawEnd.TryRemove(uid, out _); }

        /// <summary>FirearmServer.HandleFire: true while the player's freshly drawn gun is still coming up.</summary>
        public static bool ServerDrawing(string uid, long nowMs)
            => uid != null && drawEnd.TryGetValue(uid, out long end) && nowMs < end - ServerToleranceMs;

        // ---------------- client (the local player only; capi.ElapsedMilliseconds)
        private static float clientDrawSec;
        private static ItemStack clientBefore;
        private static long clientValidUntil;

        /// <summary>The server confirmed a draw: the next stack that replaces <paramref name="before"/> in the active slot is the drawn gun.</summary>
        public static void SetClientDraw(float seconds, ItemStack before, long nowMs)
        {
            clientDrawSec = seconds;
            clientBefore = before;
            clientValidUntil = nowMs + 2500;
        }

        /// <summary>True when the active slot now holds the drawn gun (a new stack object) and its draw was not applied yet.</summary>
        public static bool ClientRedraw(ItemStack current, long nowMs)
        {
            if (clientDrawSec <= 0f) return false;
            if (nowMs > clientValidUntil) { clientDrawSec = 0f; clientBefore = null; return false; }
            return current != null && !ReferenceEquals(current, clientBefore);
        }

        /// <summary>FirearmClient.Equip: the draw time for this stack (0 = a normal equip), consumed once.</summary>
        public static float TakeClientDraw(ItemStack current, long nowMs)
        {
            if (!ClientRedraw(current, nowMs)) return 0f;
            float s = clientDrawSec;
            clientDrawSec = 0f;
            clientBefore = null;
            return s;
        }

        public static void ResetClient() { clientDrawSec = 0f; clientBefore = null; }
    }

    /// <summary>Client -> server: the holster key was pressed (the hotbar slot the client saw as active).</summary>
    [ProtoContract]
    public class HolsterRequestPacket
    {
        [ProtoMember(1)] public int HotbarSlot;
    }

    /// <summary>Server -> client: what happened (fail sound + message, or the draw time of the gun that came into the hand).</summary>
    [ProtoContract]
    public class HolsterResultPacket
    {
        [ProtoMember(1)] public bool Ok;
        /// <summary>HolsterFail as int.</summary>
        [ProtoMember(2)] public int Reason;
        /// <summary>Milliseconds until the drawn gun may fire (0 = nothing was drawn).</summary>
        [ProtoMember(3)] public int DrawMs;
    }
}
