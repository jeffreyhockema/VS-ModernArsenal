using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// v06r-security (SRV-2): helpers of the server-derived shotgun pattern (see Shared.ShotSeq and ShotPattern.Seeded);
    /// review-2026-12: and of the server-decided spread (ShotSpread): the claimed cone is clamped to what the shooter can honestly have.
    /// </summary>
    public partial class FirearmServer
    {
        /// <summary>After ADS ends the client's pattern opens over the ADS blend; the aimed claim is still accepted this long.</summary>
        public const long AdsPatternGraceMs = 500;

        /// <summary>review-2026-12: the client's bipod spread weight follows a fold this late at most (the attribute's trip to the client, its
        /// 0.2 s fold, the shot's trip back).</summary>
        public const long BipodSpreadGraceMs = 800;

        /// <summary>A shell whose pellets both sides derive from the shot seed: several pellets and a real pattern.</summary>
        internal static bool PatternSeeded(int pellets, double patternBaseDeg) => pellets >= 2 && patternBaseDeg > 0;

        internal static bool AimedForPattern(ShooterState st, long now) => st.Ads || now - st.AdsOffMs <= AdsPatternGraceMs;

        /// <summary>
        /// review-2026-12: the un-spread aim line and the cone a FirePacket claims. A packet without <see cref="FirePacket.Aim"/> (an older
        /// client) gives only its directions' mean as the aim line and claims no cone, so the server's floor spread applies to it.
        /// Null: no usable direction at all (the caller uses the server's look).
        /// </summary>
        internal static Vec3d ClaimedAim(FirePacket p, out float claim)
        {
            Vec3d aim = ShotSpread.ParseAim(p.Aim);
            if (aim != null) { claim = p.Cone; return aim; }
            claim = 0f;
            Vec3d[] d = ParseDirs(p.Dirs, 32);
            return d != null ? Mean(d) : null;
        }

        /// <summary>review-2026-12: what the server sees of a shooter's stance at the shot (EntityPlayer, or a test).</summary>
        internal struct StanceView
        {
            /// <summary>Move keys held / sneak held (EntityPlayer.Controls: they reach the server on the same ordered stream as the shot,
            /// so they are the client's keys at the moment it fired).</summary>
            public bool TriesToMove, Sneak;
            /// <summary>Manning a tripod / riding any other mount (a mount's keys go to the mount: the player's own controls are stale).</summary>
            public bool Manned, Mounted;
            /// <summary>The tripod's spread multiplier (1 off the tripod).</summary>
            public float TripodMult;

            public static StanceView Of(EntityPlayer ent)
            {
                bool manned = Tripod.TripodHooks.MannedTripod(ent) != null;
                return new StanceView
                {
                    TriesToMove = ent.Controls.TriesToMove, Sneak = ent.Controls.Sneak,
                    Manned = manned, Mounted = !manned && ent.MountedOn != null,
                    TripodMult = Tripod.TripodHooks.SpreadMult(ent),
                };
            }
        }

        /// <summary>
        /// review-2026-12: the honest range of the shooter's claimed cone, from the server's own view: the ADS blend bound
        /// (<see cref="ShotSpread.AdsBound"/>), the stance (<see cref="StanceView"/>), the bipod (with <see cref="BipodSpreadGraceMs"/> after a
        /// fold) and the server-counted bloom. Where the server cannot know the client's exact value (airborne, the blend mid-way, a
        /// mount's controls) the most favourable honest value is taken, so an honest claim is never raised.
        /// <paramref name="launcher"/>: the M203's own cone (FirearmClient.LobSpread: no crouch, bipod or tripod factor).
        /// <paramref name="patternBaseDeg"/> &gt; 0: the claim is a patterned shell's pointing error.
        /// </summary>
        internal static void SpreadLimits(StanceView v, ShooterState st, FirearmStats stats, FirearmProps props, long now, bool launcher,
                                          double patternBaseDeg, out double floor, out double cap, out float adsTMax)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            bool manned = !launcher && v.Manned;
            bool mounted = !manned && (v.Mounted || (launcher && v.Manned));
            bool moving = !manned && !mounted && v.TriesToMove;   // in the air the client counts as moving too; the server does not know it (lenient)
            float steady = launcher || manned ? 1f
                : mounted ? CrouchAim.Normalize(cfg.CrouchSpreadMult)
                : CrouchAim.Factor(v.Sneak, v.TriesToMove, true, cfg.CrouchSpreadMult);
            float bipod = launcher ? 1f : BipodRules.Blend(cfg.BipodSpreadMult, st.Bipod != BipodRest.None || now - st.BipodFoldMs <= BipodSpreadGraceMs ? 1f : 0f);
            float tripod = launcher ? 1f : v.TripodMult;
            // a full-screen scope comes back from the bolt cycle at the faster ScopeCycle rate (FirearmClient.RenderFrameInner)
            float adsTime = st.AdsBlend.On && props.NeedsCycle && ScopeCycle.Applies(props.CycleTime, stats.AdsTime) ? ScopeCycle.AdsTime(stats.AdsTime) : stats.AdsTime;
            adsTMax = st.AdsBlend.Max(now, adsTime);
            floor = ShotSpread.Floor(stats.HipSpread, stats.AdsSpread, props.MoveSpreadMult, moving, adsTMax, steady, bipod, st.Bloom.FloorAt(now), tripod, patternBaseDeg);
            cap = ShotSpread.Cap(stats.HipSpread, stats.AdsSpread, props.MoveSpreadMult, tripod);
        }
    }
}
