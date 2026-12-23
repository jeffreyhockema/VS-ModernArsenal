using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v06r-security (SRV-1, BAL-7, SRV-2): the client side of <see cref="ShotSeq"/>. Seq numbers stay inside the server's window, the
    /// shot seed is predicted from the gun's server salt and shot index, and (review-2026-12) every shot sends only its un-spread aim line
    /// and cones: spread and pellets come from the seed on both sides.
    /// </summary>
    public partial class FirearmClient
    {
        /// <summary>Last Seq sent per gun (by its server salt): a gun drawn again before its stack sync arrived never re-uses a Seq.</summary>
        private readonly Dictionary<int, int> seqBySalt = new Dictionary<int, int>();
        private const int SeqMemory = 64;

        /// <summary>Equip: count on from this gun's last Seq (or ours, while it is less than a window ahead of the gun).</summary>
        private void SeqOnEquip()
        {
            int salt = ShotSeq.GetSalt(stack);
            int start = salt != 0 && seqBySalt.TryGetValue(salt, out int last) ? last : seqCounter;
            seqCounter = ShotSeq.ClientBase(start, GunStackUtil.GetSeq(stack));
        }

        /// <summary>The Seq of the shot about to be sent with the held gun.</summary>
        private int NextSeq()
        {
            seqCounter = ShotSeq.Next(ShotSeq.ClientBase(seqCounter, GunStackUtil.GetSeq(stack)));
            int salt = ShotSeq.GetSalt(stack);
            if (salt != 0)
            {
                if (seqBySalt.Count >= SeqMemory && !seqBySalt.ContainsKey(salt)) seqBySalt.Clear();
                seqBySalt[salt] = seqCounter;
            }
            return seqCounter;
        }

        /// <summary>The seed the server will use for the shot about to be sent: call before the shot joins <c>pending</c>.</summary>
        private int PredictShotSeed(EntityPlayer ent)
        {
            PredictedAmmo(capi.ElapsedMilliseconds);   // drops the acknowledged (and timed-out) shots from pending
            return BallisticRng.ShotSeed(ent.EntityId, ShotSeq.GetSalt(stack), ShotSeq.PredictIndex(ShotSeq.GetIndex(stack), pending.Count));
        }

        /// <summary>
        /// review-2026-12 (server-decided spread): the directions the server will derive for this shot, and the aim triplet the FirePacket
        /// carries. Exactly what the server reads back: <see cref="ShotSpread.ParseAim"/> of the float triplet, the float cone and pattern
        /// claims (ShotSpread.ClampCone / ShotPattern.ClampClaim keep an honest float claim unchanged), the same seed.
        /// </summary>
        internal static Vec3d[] PredictDirs(Vec3d aim, float cone, float pattern, int seed, int pellets, out float[] aimWire)
        {
            aimWire = ShotSpread.AimWire(aim);
            Vec3d a = ShotSpread.ParseAim(aimWire) ?? aim;
            return ShotSpread.ShotDirs(a, cone, pattern, seed, pellets);
        }
    }
}
