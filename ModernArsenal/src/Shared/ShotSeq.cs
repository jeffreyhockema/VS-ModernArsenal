using System;
using Vintagestory.API.Common;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v06r-security (SRV-1, BAL-7, SRV-2): the shot sequence window and the server-owned shot seed. Pure rules, unit tested.
    ///
    /// Sequence numbers (FirePacket.Seq, stack attribute ma:seq) live in [0, <see cref="Modulus"/>) and compare modulo that range, so no
    /// counter can ever overflow. The server accepts a packet only when its Seq is 1 .. <see cref="Window"/> ahead of the gun's last
    /// processed Seq, and stores nothing else: one forged packet can no longer push ma:seq to int.MaxValue and brick the gun. A value
    /// outside the range (a gun poisoned before this fix) reads as 0, so such a gun works again from its next shot.
    ///
    /// The shot seed (penetration, ricochet and deflection rolls, the shotgun pattern, the 40 mm arming distance) no longer comes from
    /// the client's Seq. It mixes a per-gun salt the server draws (ma:salt) with the gun's server-counted shot index (ma:shotn, +1 per
    /// accepted shot), so a modified client cannot pick a favourable seed. Both values travel with the stack, so the shooter's client
    /// predicts the index as "shots the server has counted + my shots it has not acknowledged yet" and stays exact through full-auto
    /// bursts and high ping.
    /// </summary>
    public static class ShotSeq
    {
        /// <summary>Size of the sequence and index space (2^30): far beyond any honest gun's lifetime, well inside int.</summary>
        public const int Modulus = 1 << 30;
        /// <summary>How far ahead of the gun's last processed Seq a packet may be. Honest gaps are the shots in flight plus the few
        /// packets the server drops before the Seq check (slot races); 1024 covers a minute of full auto with every packet lost.</summary>
        public const int Window = 1024;

        public const string AttrSalt = "ma:salt";
        public const string AttrShotIndex = "ma:shotn";

        /// <summary>A stored Seq or index outside [0, Modulus) is corrupt (or poisoned): it reads as 0.</summary>
        public static int Normalize(int v) => v < 0 || v >= Modulus ? 0 : v;

        /// <summary>How far <paramref name="seq"/> is ahead of <paramref name="from"/>, modulo the range (0 = equal; a value behind
        /// reads as almost Modulus).</summary>
        public static int Ahead(int seq, int from) => (int)(((long)Normalize(seq) - Normalize(from) + Modulus) % Modulus);

        /// <summary>SERVER: a packet with <paramref name="incoming"/> is processed (and may be stored) for a gun whose ma:seq is <paramref name="stored"/>.</summary>
        public static bool Accept(int stored, int incoming)
        {
            if (incoming < 0 || incoming >= Modulus) return false;
            int a = Ahead(incoming, stored);
            return a >= 1 && a <= Window;
        }

        /// <summary>The value after <paramref name="v"/> (wraps to 0 at the end of the range).</summary>
        public static int Next(int v) => (Normalize(v) + 1) % Modulus;

        /// <summary>
        /// CLIENT: the counter the next Seq counts up from. <paramref name="counter"/> is the client's own counter (or the last Seq it sent
        /// with this gun), <paramref name="stackSeq"/> the gun's ma:seq as last synced. The counter is kept while it is at most one window
        /// ahead (shots still in flight: never re-use a Seq the server may already have); a counter behind the gun or out of the
        /// window restarts from the gun.
        /// </summary>
        public static int ClientBase(int counter, int stackSeq)
        {
            int c = Normalize(counter), g = Normalize(stackSeq);
            return Ahead(c, g) < Window ? c : g;   // the next Seq (c + 1) must still be inside the window
        }

        /// <summary>The shot index the next shot will get on the server: the index it last synced plus our shots it has not acknowledged.</summary>
        public static int PredictIndex(int stackIndex, int unacknowledged) => (int)(((long)Normalize(stackIndex) + Math.Max(0, unacknowledged)) % Modulus);

        public static int GetSalt(ItemStack stack) => stack?.Attributes?.GetInt(AttrSalt, 0) ?? 0;
        public static int GetIndex(ItemStack stack) => Normalize(stack?.Attributes?.GetInt(AttrShotIndex, 0) ?? 0);

        /// <summary>SERVER: the seed of the shot about to be fired with this gun (salt and index as stored now; nothing is written).</summary>
        public static int PeekSeed(ItemStack stack, long shooterEntityId)
            => Firearms.Ballistics.BallisticRng.ShotSeed(shooterEntityId, GetSalt(stack), GetIndex(stack));

        /// <summary>SERVER: an accepted shot was fired: the index counts up; a gun without a salt gets one (from its second shot on).</summary>
        public static void CommitShot(ItemStack stack, Random rand)
        {
            if (stack?.Attributes == null) return;
            stack.Attributes.SetInt(AttrShotIndex, Next(GetIndex(stack)));
            if (GetSalt(stack) == 0) stack.Attributes.SetInt(AttrSalt, NewSalt(rand));
        }

        /// <summary>A non-zero salt (0 means "not drawn yet").</summary>
        public static int NewSalt(Random rand)
        {
            int s = 0;
            for (int i = 0; i < 4 && s == 0; i++) s = rand?.Next(1, int.MaxValue) ?? 1;
            return s == 0 ? 1 : s;
        }
    }
}
