using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v06r-security (SRV-1, BAL-7, SRV-2): the client side of <see cref="ShotSeq"/>. Seq numbers stay inside the server's window, the
    /// shot seed is predicted from the gun's server salt and shot index, and patterned shells send only their centre line.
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
        /// A patterned shell (<paramref name="centre"/> non-null): replaces the pellets in <paramref name="dirs"/> (optional) and
        /// <paramref name="raw"/> with the seeded ones the server will derive, and returns what the FirePacket carries: the centre line
        /// only, plus the pattern half angle. Anything else returns <paramref name="raw"/> unchanged and pattern 0.
        /// </summary>
        internal static float[] SeedPattern(Vec3d centre, double patternDeg, int seed, Vec3d[] dirs, float[] raw, out float pattern)
        {
            pattern = 0f;
            int n = raw.Length / 3;
            if (centre == null || patternDeg <= 0 || n < 2) return raw;
            var send = new[] { (float)centre.X, (float)centre.Y, (float)centre.Z };
            pattern = (float)patternDeg;
            // exactly what the server reads back: ParseDirs normalises the float triplet, ClampClaim keeps an honest float claim
            Vec3d cw = AimMath.Normalized(new Vec3d(send[0], send[1], send[2]));
            for (int i = 0; i < n; i++)
            {
                Vec3d d = ShotPattern.Seeded(cw, pattern, seed, i);
                if (dirs != null && i < dirs.Length) dirs[i] = d;
                raw[i * 3] = (float)d.X; raw[i * 3 + 1] = (float)d.Y; raw[i * 3 + 2] = (float)d.Z;
            }
            return send;
        }
    }
}
