using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Vintagestory.API.Common;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v06g-mech: the four actions of the 1915+ gun pack (lever, break-open, double-action revolver, en-bloc clip) and the staged
    /// reloads they share with the top-loaded bolt gun (Model 70). Pure rules used by both FirearmServer.Actions.cs and
    /// FirearmClient.Actions.cs, so the server's timeline and the client's prediction come from one definition.
    ///
    /// Keys: the lever is <c>action: "lever"</c>; the break-open is <c>action</c> or <c>reloadType</c> "break"; the revolver is
    /// <c>action</c> or <c>reloadType</c> "revolver" (its category stays "pistol" for the holster); the en-bloc clip is
    /// <c>reloadType</c> (or <c>action</c>) "enbloc" (the Garand's action stays "semi").
    /// </summary>
    public static class GunActions
    {
        public const string Lever = "lever", Break = "break", Revolver = "revolver", Enbloc = "enbloc";
        /// <summary>0.520 (v052-303): a bolt gun whose magazine is filled from the top with chargers (stripper clips) of <see cref="ReloadStages.PerInsert"/> rounds (the SMLE).</summary>
        public const string Charger = "charger";

        /// <summary>Stack attribute: spent cases still in the chambers of a break-open or a revolver, "type:tier" entries in firing order.</summary>
        public const string AttrSpent = "ma:spent";

        /// <summary>En-bloc: seconds the deliberate clip ejection adds to the reload (op rod back, clip out).</summary>
        public const float EnblocEjectSeconds = 0.5f;
        /// <summary>En-bloc: how long the reload key must be held with rounds left to eject the partial clip.</summary>
        public const int EnblocHoldMs = 450;
        /// <summary>En-bloc: the empty clip flying out after the last shot (view-model clip length, seconds).</summary>
        public const float EnblocPingSeconds = 0.6f;
        /// <summary>Lever guns: the case leaves the port this fraction into the lever cycle (lever fully down).</summary>
        public const float LeverCasingAt = 0.4f;
        /// <summary>The post-load rack (the lever / pump chambers the first round after loading an empty tube).</summary>
        public const int RackMs = GunTiming.PumpRackMs;

        public static bool IsLever(FirearmProps p) => p != null && p.Action == Lever;
        public static bool IsBreak(FirearmProps p) => p != null && (p.Action == Break || p.ReloadType == Break);
        public static bool IsRevolver(FirearmProps p) => p != null && (p.Action == Revolver || p.ReloadType == Revolver);
        public static bool IsEnbloc(FirearmProps p) => p != null && (p.Action == Enbloc || p.ReloadType == Enbloc);

        /// <summary>Reload types that load one round per reloadTime (in addition to "single").</summary>
        public static bool LoadsSinglyType(string reloadType) => reloadType == Break || reloadType == Revolver || reloadType == Charger;   // 0.520: one charger per reloadTime

        /// <summary>The fired cases stay in the chambers until the reload (no case flies at the shot; they are recovered at the open / eject).</summary>
        public static bool KeepsSpent(FirearmProps p) => IsBreak(p) || IsRevolver(p);

        /// <summary>Tube guns that chamber the first round with a rack after loading an empty tube (pump and lever).</summary>
        public static bool RacksAfterEmptyLoad(FirearmProps p) => p != null && (p.IsPump || IsLever(p));

        /// <summary>The staged reload of a gun (open, optional eject, one round at a time, close), or null for the plain magazine / tube reload.</summary>
        public static ReloadStages StagesOf(FirearmProps p)
        {
            if (p == null) return null;
            if (IsBreak(p)) return ReloadStages.BreakOpen;
            if (IsRevolver(p)) return ReloadStages.SwingOut;
            if (p.IsBolt && p.ReloadType == "single") return ReloadStages.BoltTop;
            if (p.IsBolt && p.ReloadType == Charger) return ReloadStages.BoltCharger;   // 0.520
            return null;
        }

        /// <summary>Lang key (without the domain) of the tooltip line that explains the action, or null.</summary>
        public static string TooltipKey(FirearmProps p)
        {
            if (IsLever(p)) return "tooltip-action-lever";
            if (IsBreak(p)) return "tooltip-action-break";
            if (IsRevolver(p)) return "tooltip-action-revolver";
            if (IsEnbloc(p)) return "tooltip-action-enbloc";
            if (p != null && p.IsBolt && p.ReloadType == "single") return "tooltip-action-bolttop";
            if (p != null && p.IsBolt && p.ReloadType == Charger) return "tooltip-action-charger";   // 0.520
            return null;
        }

        // ------------------------------------------------------------------ pure planning (unit-tested)

        /// <summary>
        /// What leaves the gun when the action opens. Break-open with ejectors: only the FIRED hulls come out (the unfired shells stay,
        /// unless the reload swaps the load type: then they are pulled out by hand). Revolver: the ejector rod throws out everything,
        /// fired cases and unfired rounds alike. Bolt (top-loaded): nothing.
        /// </summary>
        public static ChamberPlan PlanOpen(ReloadStages s, int loaded, int spent, bool swap, bool openOnly = false)
        {
            loaded = Math.Max(0, loaded); spent = Math.Max(0, spent);
            if (openOnly) return new ChamberPlan(spent, 0, loaded);   // v06r-dataqol: open to clear cases only, the unfired rounds stay
            if (s == null || s.Kind == StageKind.BoltTop) return new ChamberPlan(0, 0, loaded);
            if (s.Kind == StageKind.SwingOut) return new ChamberPlan(spent, loaded, 0);
            return swap ? new ChamberPlan(spent, loaded, 0) : new ChamberPlan(spent, 0, loaded);
        }

        /// <summary>
        /// v06r-dataqol: R on a break-open or revolver with fired cases in it and no ammunition of its caliber to load opens the action,
        /// throws the cases out and closes again (no insert). Unfired rounds stay. Creative players always get the normal reload.
        /// </summary>
        public static bool OpensToClear(FirearmProps p, int spentCount, int reserveAnyType, bool creative)
            => KeepsSpent(p) && spentCount > 0 && reserveAnyType <= 0 && !creative;

        /// <summary>Rounds a staged reload inserts: the free chambers, limited by the reserve (creative: unlimited).</summary>
        public static int RoundsToInsert(int magSize, int kept, int reserve, bool creative)
            => Math.Max(0, Math.Min(magSize - Math.Max(0, kept), creative ? int.MaxValue : Math.Max(0, reserve)));

        /// <summary>En-bloc rule: a clip can be loaded only into an empty rifle, or after a deliberate ejection of the partial clip.</summary>
        public static bool EnblocMayReload(int loaded, bool ejectRequested) => loaded <= 0 || ejectRequested;

        /// <summary>En-bloc: the empty clip pings out with the last round fired.</summary>
        public static bool EnblocPings(int ammoAfterShot) => ammoAfterShot == 0;

        /// <summary>The seconds between two shots the server enforces: the trigger's rpm, or the cycle for pump / bolt / lever guns.</summary>
        public static double ShotInterval(FirearmProps p, double secondsPerRound, double cycleTime)
            => p != null && p.NeedsCycle ? Math.Max(secondsPerRound, cycleTime) : secondsPerRound;

        // ------------------------------------------------------------------ spent cases in the chambers (stack attribute)

        public static List<(string type, int tier)> ParseSpent(string s)
        {
            var list = new List<(string, int)>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (string e in s.Split(';'))
            {
                if (e.Length == 0) continue;
                int c = e.LastIndexOf(':');
                string type = c > 0 ? e.Substring(0, c) : e;
                int tier = 0;
                if (c > 0) int.TryParse(e.Substring(c + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out tier);
                list.Add((AmmoTypes.Normalize(type), Math.Max(0, Math.Min(CaseWear.MaxTier, tier))));
            }
            return list;
        }

        public static string FormatSpent(List<(string type, int tier)> list)
        {
            if (list == null || list.Count == 0) return null;
            var sb = new StringBuilder();
            foreach (var (type, tier) in list)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(AmmoTypes.Normalize(type)).Append(':').Append(tier.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>The spent cases in the gun; never more than the empty chambers (magSize - loaded).</summary>
        public static List<(string type, int tier)> GetSpent(ItemStack stack, int magSize)
        {
            var list = ParseSpent(stack?.Attributes?.GetString(AttrSpent, null));
            int room = Math.Max(0, magSize - GunStackUtil.GetAmmo(stack));
            if (list.Count > room) list.RemoveRange(0, list.Count - room);
            return list;
        }

        public static int SpentCount(ItemStack stack, int magSize) => GetSpent(stack, magSize).Count;

        /// <summary>SERVER: a round was fired: its case stays in the chamber.</summary>
        public static void AddSpent(ItemStack stack, string type, int tier, int magSize)
        {
            if (stack?.Attributes == null) return;
            var list = GetSpent(stack, magSize);   // called after ConsumeRound: the fired chamber already counts as empty
            list.Add((type, tier));
            int room = Math.Max(0, magSize - GunStackUtil.GetAmmo(stack));
            if (list.Count > room) list.RemoveRange(0, list.Count - room);
            SetSpent(stack, list);
        }

        /// <summary>SERVER: the spent cases leave the gun (break-open / ejector rod); returns them and clears the attribute.</summary>
        public static List<(string type, int tier)> TakeSpent(ItemStack stack, int magSize)
        {
            var list = GetSpent(stack, magSize);
            SetSpent(stack, null);
            return list;
        }

        private static void SetSpent(ItemStack stack, List<(string type, int tier)> list)
        {
            string v = FormatSpent(list);
            if (v == null) stack.Attributes.RemoveAttribute(AttrSpent);
            else stack.Attributes.SetString(AttrSpent, v);
        }
    }

    public enum StageKind { BreakOpen, SwingOut, BoltTop }

    /// <summary>Stages of a reload in order; one of them is the round-by-round insert.</summary>
    public enum ReloadStage { None = 0, Open = 1, Eject = 2, Insert = 3, Close = 4 }

    /// <summary>Durations (seconds) and remote sounds of a staged reload: open, eject (revolver), one round per reloadTime, close.</summary>
    public sealed class ReloadStages
    {
        public StageKind Kind;
        public float Open, Eject, Close;
        /// <summary>Rounds one insert step loads (1; a charger: 5, or fewer when the magazine or the reserve has less room).</summary>
        public int PerInsert = 1;
        public string OpenSound, EjectSound, CloseSound;

        /// <summary>Winchester Model 21: top lever, barrels drop (the ejectors throw the fired hulls), shells in, snap shut.</summary>
        public static readonly ReloadStages BreakOpen = new ReloadStages { Kind = StageKind.BreakOpen, Open = 0.5f, Close = 0.4f, OpenSound = "break-open", EjectSound = "hull-eject", CloseSound = "break-close" };
        /// <summary>S&amp;W: thumb latch, cylinder swings out, ejector rod (all six come out), rounds in, cylinder closed.</summary>
        public static readonly ReloadStages SwingOut = new ReloadStages { Kind = StageKind.SwingOut, Open = 0.45f, Eject = 0.6f, Close = 0.4f, OpenSound = "revolver-open", EjectSound = "revolver-eject", CloseSound = "revolver-close" };
        /// <summary>Model 70: bolt up and back, rounds pressed down into the internal magazine, bolt forward (chambers the top round).</summary>
        public static readonly ReloadStages BoltTop = new ReloadStages { Kind = StageKind.BoltTop, Open = 0.35f, Close = 0.4f, OpenSound = "bolt-open", CloseSound = "bolt-close" };
        /// <summary>0.520 Lee-Enfield SMLE: bolt back, a 5-round charger in the charger guide, the rounds thumbed down into the magazine (one charger per
        /// reloadTime), bolt forward (it knocks the empty charger out and chambers the top round). The bolt is short and cocks on closing: quicker.</summary>
        public static readonly ReloadStages BoltCharger = new ReloadStages { Kind = StageKind.BoltTop, Open = 0.3f, Close = 0.35f, PerInsert = 5, OpenSound = "bolt-open", CloseSound = "bolt-close" };

        /// <summary>Time of the action being opened, before the first round goes in (open + eject).</summary>
        public float BeforeInsert => Open + Eject;

        /// <summary>Total reload time for <paramref name="rounds"/> rounds of <paramref name="perRound"/> seconds.</summary>
        public float Total(int rounds, float perRound) => Open + Eject + Inserts(rounds) * perRound + Close;

        /// <summary>Insert steps for <paramref name="rounds"/> rounds (one per round, or one per charger).</summary>
        public int Inserts(int rounds) => (Math.Max(0, rounds) + Math.Max(1, PerInsert) - 1) / Math.Max(1, PerInsert);
    }

    /// <summary>What leaves the chambers at the open: spent cases (recovered), unfired rounds (back to the inventory), rounds that stay.</summary>
    public readonly struct ChamberPlan
    {
        public readonly int SpentOut, UnfiredOut, Kept;
        public ChamberPlan(int spentOut, int unfiredOut, int kept) { SpentOut = spentOut; UnfiredOut = unfiredOut; Kept = kept; }
    }

    /// <summary>The stage that follows another one (Open, then Eject when the gun has one, Insert, then Close when it has one).</summary>
    public static class ReloadStageUtil
    {
        public static ReloadStage After(ReloadStage s, ReloadStages p)
        {
            switch (s)
            {
                case ReloadStage.Open: return p.Eject > 0f ? ReloadStage.Eject : ReloadStage.Insert;
                case ReloadStage.Eject: return ReloadStage.Insert;
                case ReloadStage.Insert: return p.Close > 0f ? ReloadStage.Close : ReloadStage.None;
                default: return ReloadStage.None;
            }
        }
    }
}
