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
        // v06r-security (SRV-3): the lockout belongs to the drawn stack only; another gun in the hand fires at once (as on the client)
        private static readonly ConcurrentDictionary<string, (long end, ItemStack stack)> drawEnd = new ConcurrentDictionary<string, (long, ItemStack)>();

        public static void SetServerDraw(string uid, long endMs, ItemStack drawn) { if (uid != null) drawEnd[uid] = (endMs, drawn); }

        public static void ClearServer(string uid) { if (uid != null) drawEnd.TryRemove(uid, out _); }

        /// <summary>FirearmServer.HandleFire: true while <paramref name="held"/> is the freshly drawn gun of the player and still coming up.</summary>
        public static bool ServerDrawing(string uid, long nowMs, ItemStack held)
            => uid != null && held != null && drawEnd.TryGetValue(uid, out var d) && ReferenceEquals(d.stack, held) && nowMs < d.end - ServerToleranceMs;

        // ---------------- client (the local player only; capi.ElapsedMilliseconds)
        private static float clientDrawSec;
        private static ItemStack clientBefore;
        private static long clientValidUntil;
        // v06r-security (SRV-3): the slot the draw lands in, and the drawn gun once equipped (slot + item id: client stacks are replaced by syncs)
        private static int clientSlot = -1;
        private static int drawnSlot = -1, drawnItemId;
        private static long drawnEndMs;

        /// <summary>The server confirmed a draw: the next stack that replaces <paramref name="before"/> in the active slot is the drawn gun.</summary>
        public static void SetClientDraw(float seconds, ItemStack before, long nowMs, int slot = -1)
        {
            clientDrawSec = seconds;
            clientBefore = before;
            clientValidUntil = nowMs + 2500;
            clientSlot = slot;
        }

        /// <summary>True when the active slot now holds the drawn gun (a new stack object) and its draw was not applied yet.</summary>
        public static bool ClientRedraw(ItemStack current, long nowMs, int slot = -1)
        {
            if (clientDrawSec <= 0f) return false;
            if (nowMs > clientValidUntil) { clientDrawSec = 0f; clientBefore = null; return false; }
            if (clientSlot >= 0 && slot >= 0 && slot != clientSlot) return false;   // v06r-security (SRV-3): another slot does not hold the drawn gun
            return current != null && !ReferenceEquals(current, clientBefore);
        }

        /// <summary>FirearmClient.Equip: the draw time for this stack (0 = a normal equip), consumed once. v06r-security (SRV-3): the drawn
        /// gun equipped again before its draw is over (scrolled away and back) gets the rest of it, like the per-stack lockout of the server.</summary>
        public static float TakeClientDraw(ItemStack current, long nowMs, int slot = -1)
        {
            if (!ClientRedraw(current, nowMs, slot))
            {
                if (current != null && slot >= 0 && slot == drawnSlot && current.Id == drawnItemId && nowMs < drawnEndMs) return (drawnEndMs - nowMs) / 1000f;
                return 0f;
            }
            float s = clientDrawSec;
            clientDrawSec = 0f;
            clientBefore = null;
            drawnSlot = current != null ? slot : -1;
            drawnItemId = current?.Id ?? 0;
            drawnEndMs = nowMs + (long)(s * 1000f);
            return s;
        }

        public static void ResetClient() { clientDrawSec = 0f; clientBefore = null; clientSlot = -1; drawnSlot = -1; }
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
