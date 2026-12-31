using System;
using System.Collections.Generic;
using System.Linq;

namespace ModernArsenal.Debug
{
    public enum SetupKind { Dummy, Creature, Block }

    /// <summary>One setup action of a sound test, run on the server in front of the player (a dummy, an inert creature, a placed target block).</summary>
    public sealed class SetupStep
    {
        public SetupKind Kind;
        /// <summary>Creature entity code (Creature) or block code (Block); unused for the dummy.</summary>
        public string Code;
        public int Distance = 6;
        /// <summary>Blocks to the right of the line of sight (negative = left).</summary>
        public double Lateral;
        public int Count = 1;
    }

    public enum LoadoutKind { Gun, Item, AmmoForGun }

    /// <summary>One hotbar slot of a test's loadout.</summary>
    public sealed class LoadoutEntry
    {
        public LoadoutKind Kind;
        /// <summary>Item or block path of this mod ("gun-m1911", "grenade-frag", "steeltarget-north") or a whitelisted "game:" code.</summary>
        public string Code;
        public int Qty = 1;
        /// <summary>Attachment item codes installed on a gun ("attachment-suppressor").</summary>
        public string[] Attach = Array.Empty<string>();
        /// <summary>Gun durability fraction (0..1) or -1 for as new (a worn gun jams often: the jam tests).</summary>
        public float Durability = -1f;
    }

    /// <summary>One test of the in-game sound test: what to equip, what to place and which sounds to listen to.</summary>
    public sealed class SoundTest
    {
        public string Id;
        /// <summary>Group name key suffix (lang "soundtest-group-*").</summary>
        public string Group;
        public LoadoutEntry[] Loadout = Array.Empty<LoadoutEntry>();
        public SetupStep[] Setup = Array.Empty<SetupStep>();
        /// <summary>Sound keys (see <see cref="ModernArsenal.Shared.SoundTuning.Key(string)"/>): "weapon/m1911-fire" or "game:effect/squish".</summary>
        public string[] Sounds = Array.Empty<string>();
        /// <summary>True when the sounds cannot be triggered alone in the world (distant shots, bullet flight): use the preview buttons.</summary>
        public bool PreviewOnly;
        public string TitleKey => "soundtest-t-" + Id;
        public string HelpKey => "soundtest-h-" + Id;
    }

    /// <summary>
    /// v052-soundtest: the data of the sound test, in one place (both sides: the server resolves a test id into its loadout and setup,
    /// the client shows the sounds). Every sound under <c>assets/modernarsenal/sounds/**</c> is listed by some test (unit test
    /// <c>SoundTestCatalogTests</c>) or in <see cref="Excluded"/> with a reason.
    /// </summary>
    public static class SoundTestCatalog
    {
        /// <summary>Most sound rows of one test (the panel has room for this many).</summary>
        public const int MaxSoundsPerTest = 8;

        /// <summary>Sounds (base keys) deliberately not part of any test, with the reason. Empty: every sound is tested.</summary>
        public static readonly Dictionary<string, string> Excluded = new Dictionary<string, string>();

        public static readonly SoundTest[] Tests = Build();

        public static SoundTest Find(string id) => Tests.FirstOrDefault(t => t.Id == id);

        public static int IndexOf(string id) { for (int i = 0; i < Tests.Length; i++) if (Tests[i].Id == id) return i; return -1; }

        // ---------------------------------------------------------------- vanilla comparison sounds (client, "game:" paths that exist in 1.22.7)

        /// <summary>Vanilla sounds for the comparison row: label lang suffix, asset path (survival / game domain, resolved on the client), range.</summary>
        public static readonly (string label, string path, float range)[] Vanilla =
        {
            ("anvil", "game:sounds/effect/anvilhit", 48f),
            ("smallexplosion", "game:sounds/effect/smallexplosion", 64f),
            ("mediumexplosion", "game:sounds/effect/mediumexplosion", 96f),
            ("largeexplosion", "game:sounds/effect/largeexplosion", 128f),
            ("toolbreak", "game:sounds/effect/toolbreak", 32f),
            ("treefell", "game:sounds/effect/treefell", 64f),
            ("bow", "game:sounds/bow-release", 32f),
            ("arrow", "game:sounds/arrow-impact", 32f),
            ("wolf", "game:sounds/creature/wolf/growl", 48f),
            ("thunder", "game:sounds/weather/lightning-near", 160f),
        };

        /// <summary>Approximate audible range of a sound for the positional preview (the real values come from the gun JSON and the call sites).</summary>
        public static float RangeOf(string key)
        {
            if (key == null) return 24f;
            string n = key.Substring(key.LastIndexOf('/') + 1);
            if (n.StartsWith("distant-", StringComparison.Ordinal)) return 320f;
            if (n.StartsWith("suppressed-", StringComparison.Ordinal)) return 28f;
            if (n.EndsWith("-fire", StringComparison.Ordinal))
            {
                if (n.StartsWith("barrett") || n.StartsWith("rpg7") || n.StartsWith("m79")) return 128f;
                if (n.StartsWith("m1911") || n.StartsWith("m9-") || n.StartsWith("tt33") || n.StartsWith("mp5") || n.StartsWith("ump45") || n.StartsWith("marlin39a") || n.StartsWith("thompson")) return 64f;
                return 96f;
            }
            if (n.StartsWith("explosion", StringComparison.Ordinal)) return 96f;
            if (n.StartsWith("flashbang", StringComparison.Ordinal)) return 64f;
            if (n.StartsWith("rocket-loop", StringComparison.Ordinal)) return 48f;
            if (n.StartsWith("ricochet", StringComparison.Ordinal)) return 40f;
            if (n.StartsWith("bullet-crack", StringComparison.Ordinal)) return 16f;
            if (n.StartsWith("bullet-whiz", StringComparison.Ordinal)) return 8f;
            if (n.StartsWith("brass-", StringComparison.Ordinal) || n.StartsWith("hull-", StringComparison.Ordinal)) return 14f;   // v052-underfire
            if (n.StartsWith("impact-snap", StringComparison.Ordinal)) return 12f;
            if (n.StartsWith("flesh-", StringComparison.Ordinal) || n.StartsWith("steel-", StringComparison.Ordinal) || n.StartsWith("gib-", StringComparison.Ordinal)) return 24f;
            return 16f;
        }

        /// <summary>True for sounds that are not positional in the game (UI ticks, ear ringing): the preview plays them relative to the listener.</summary>
        public static bool IsRelative(string key) =>
            key == "weapon/hitmarker" || key == "weapon/headshot" || key == "weapon/killconfirm" || key == "weapon/ear-ring" || key == "explosive/tinnitus";

        // ---------------------------------------------------------------- the tests

        private static SoundTest[] Build()
        {
            var list = new List<SoundTest>();

            LoadoutEntry G(string gun, params string[] att) => new LoadoutEntry { Kind = LoadoutKind.Gun, Code = "gun-" + gun, Attach = att };
            LoadoutEntry Ammo() => new LoadoutEntry { Kind = LoadoutKind.AmmoForGun };
            LoadoutEntry It(string code, int qty = 1) => new LoadoutEntry { Kind = LoadoutKind.Item, Code = code, Qty = qty };
            string[] S(params string[] k) => k;

            void Add(string id, string group, LoadoutEntry[] load, string[] sounds, SetupStep[] setup = null, bool previewOnly = false) =>
                list.Add(new SoundTest { Id = id, Group = group, Loadout = load, Sounds = sounds, Setup = setup ?? Array.Empty<SetupStep>(), PreviewOnly = previewOnly });
            void Gun(string id, string group, string[] sounds, params string[] att) => Add(id, group, new[] { G(id, att), Ammo() }, sounds);

            // pistols and revolver
            Gun("m1911", "pistol", S("weapon/m1911-fire", "weapon/reload-pistol", "weapon/magout-pistol", "weapon/magin-pistol", "weapon/slide-release", "weapon/casing"));
            Gun("m9", "pistol", S("weapon/m9-fire", "weapon/reload-pistol", "weapon/casing"));
            Gun("tt33", "pistol", S("weapon/tt33-fire", "weapon/reload-pistol", "weapon/casing"));   // v0.700
            Gun("deagle", "pistol", S("weapon/deagle-fire", "weapon/reload-pistol", "weapon/casing"));
            Add("sw27", "pistol", new[] { G("sw27"), Ammo() }, S("weapon/sw27-fire", "weapon/revolver-open", "weapon/revolver-eject", "weapon/revolver-close", "weapon/revolver-cock", "weapon/round-insert"));
            // submachine guns
            Gun("mp5", "smg", S("weapon/mp5-fire", "weapon/reload-smg", "weapon/magout-smg", "weapon/magin-smg", "weapon/charge-smg", "weapon/casing"));
            Gun("ump45", "smg", S("weapon/ump45-fire", "weapon/reload-smg", "weapon/casing"));
            Gun("thompson", "smg", S("weapon/thompson-fire", "weapon/thompson-magout", "weapon/thompson-magin", "weapon/casing"));
            Gun("ppsh", "smg", S("weapon/ppsh-fire", "weapon/ppsh-drumout", "weapon/ppsh-drumin", "weapon/charge-smg", "weapon/casing"));   // 0.600 pre.1 (v053-ppsh)
            Gun("mp40", "smg", S("weapon/mp40-fire", "weapon/reload-smg", "weapon/magout-smg", "weapon/magin-smg", "weapon/charge-smg", "weapon/casing"));   // 0.600 pre.1 (v053-mp40)
            // rifles
            Gun("m4a1", "rifle", S("weapon/m4a1-fire", "weapon/reload-rifle", "weapon/magout-rifle", "weapon/magin-rifle", "weapon/charge-rifle", "weapon/casing"));
            Gun("ak47", "rifle", S("weapon/ak47-fire", "weapon/casing"));
            Gun("scarh", "rifle", S("weapon/scarh-fire", "weapon/casing"));
            Add("garand", "rifle", new[] { G("garand"), Ammo() }, S("weapon/garand-fire", "weapon/enbloc-insert", "weapon/enbloc-ping", "weapon/casing"));
            Add("marlin39a", "rifle", new[] { G("marlin39a"), Ammo() }, S("weapon/marlin39a-fire", "weapon/round-insert", "weapon/lever-open", "weapon/lever-cycle", "weapon/lever-close", "weapon/casing"));
            Add("marlin336", "rifle", new[] { G("marlin336"), Ammo() }, S("weapon/marlin336-fire", "weapon/casing"));
            Add("model70", "rifle", new[] { G("model70"), Ammo() }, S("weapon/model70-fire", "weapon/bolt-open", "weapon/bolt-close", "weapon/casing"));
            Add("smle", "rifle", new[] { G("smle"), Ammo() }, S("weapon/smle-fire", "weapon/smle-charger", "weapon/bolt-open", "weapon/bolt-close", "weapon/casing"));   // 0.520 (v052-303)
            Add("mosin", "rifle", new[] { G("mosin"), Ammo() }, S("weapon/mosin-fire", "weapon/smle-charger", "weapon/bolt-open", "weapon/bolt-close", "weapon/casing"));   // 0.600 pre.1 (v053-54r)
            Add("svd", "sniper", new[] { G("svd"), Ammo() }, S("weapon/svd-fire", "weapon/magout-sniper", "weapon/magin-sniper", "weapon/charge-rifle", "weapon/casing"));   // 0.600 pre.1 (v053-54r)
            Add("kar98k", "rifle", new[] { G("kar98k"), Ammo() }, S("weapon/kar98k-fire", "weapon/smle-charger", "weapon/bolt-open", "weapon/bolt-close", "weapon/casing"));   // 0.600.0-pre.1 (v053-mauser)
            // machine guns
            Gun("m249", "lmg", S("weapon/m249-fire", "weapon/reload-lmg", "weapon/magout-lmg", "weapon/magin-lmg", "weapon/lmg-lid-open", "weapon/lmg-lid-close", "weapon/lmg-belt", "weapon/casing"));
            Gun("bar", "lmg", S("weapon/bar-fire", "weapon/reload-bar", "weapon/casing"));
            Gun("lewis", "lmg", S("weapon/lewis-fire", "weapon/reload-lewis", "weapon/lewis-panoff", "weapon/lewis-panon", "weapon/casing"));
            Gun("mg42", "lmg", S("weapon/mg42-fire", "weapon/reload-lmg", "weapon/casing"));   // v0.700
            // shotguns
            Gun("r870", "shotgun", S("weapon/r870-fire", "weapon/pump", "weapon/pump-back", "weapon/pump-forward", "weapon/shell-insert", "weapon/hull-eject"));
            Gun("spas12", "shotgun", S("weapon/spas12-fire", "weapon/hull-eject"));
            Gun("win21", "shotgun", S("weapon/win21-fire", "weapon/break-open", "weapon/break-close", "weapon/hull-eject"));
            Gun("sawnoff", "shotgun", S("weapon/sawnoff-fire", "weapon/break-open", "weapon/break-close", "weapon/hull-eject"));   // v0.700
            // snipers
            Gun("m40a3", "sniper", S("weapon/m40a3-fire", "weapon/reload-sniper", "weapon/magout-sniper", "weapon/magin-sniper", "weapon/bolt-cycle", "weapon/casing"));
            Gun("barrett", "sniper", S("weapon/barrett-fire", "weapon/reload-barrett", "weapon/ear-ring", "weapon/casing"));

            // launchers and explosives
            Add("m79", "launcher", new[] { G("m79"), Ammo() }, S("weapon/m79-fire", "weapon/m79-open", "weapon/m79-insert", "weapon/m79-close", "weapon/reload-m", "explosive/explosion", "explosive/grenade40-dud"),
                new[] { new SetupStep { Kind = SetupKind.Dummy, Distance = 25 } });
            Add("m203", "launcher", new[] { G("m4a1", "attachment-m203"), Ammo(), It("ammo-40mm", 8) }, S("weapon/m4a1-fire", "weapon/m203-open", "weapon/m203-close", "explosive/explosion", "explosive/grenade40-dud"),
                new[] { new SetupStep { Kind = SetupKind.Dummy, Distance = 25 } });
            Add("rpg7", "launcher", new[] { G("rpg7"), Ammo() }, S("weapon/rpg7-fire", "weapon/reload-rpg", "weapon/rpg-load", "explosive/rocket-loop", "explosive/explosion"),
                new[] { new SetupStep { Kind = SetupKind.Dummy, Distance = 40 } });
            Add("frag", "explosive", new[] { It("grenade-frag", 8) }, S("explosive/pin", "explosive/grenade-throw", "explosive/bounce", "explosive/explosion"));
            Add("flash", "explosive", new[] { It("grenade-flash", 8) }, S("explosive/pin", "explosive/grenade-throw", "explosive/flashbang", "explosive/tinnitus"));

            // suppressed
            Add("suppressed-pistol", "suppressed", new[] { G("m9", "attachment-suppressor"), Ammo() }, S("weapon/suppressed-pistol", "weapon/m9-fire", "weapon/casing"));
            Add("suppressed-rifle", "suppressed", new[] { G("m4a1", "attachment-suppressor"), Ammo() }, S("weapon/suppressed-rifle", "weapon/m4a1-fire", "weapon/casing"));

            // handling clicks and malfunctions
            Add("clicks", "handling", new[] { new LoadoutEntry { Kind = LoadoutKind.Gun, Code = "gun-m4a1", Durability = 0.06f }, Ammo() },
                S("weapon/dryfire", "weapon/firemode", "weapon/jam", "weapon/unjam", "weapon/slide-release"));

            // bayonet
            Add("bayonet", "melee", new[] { G("ak47", "attachment-bayonet-6kh2"), Ammo() }, S("weapon/bayonet-swish", "weapon/bayonet-stab", "weapon/bayonet-break"),
                new[] { new SetupStep { Kind = SetupKind.Creature, Code = "drifter-normal", Distance = 3 } });

            // impacts and gore
            Add("gore-flesh", "impact", new[] { G("m1911"), Ammo(), G("r870"), Ammo() },
                S("gore/flesh-hit", "gore/flesh-heavy", "gore/ichor-hit", "gore/sever", "gore/drip", "weapon/hitmarker"),
                new[] { new SetupStep { Kind = SetupKind.Creature, Code = "drifter-normal", Distance = 8, Count = 2 }, new SetupStep { Kind = SetupKind.Creature, Code = "wolf-eurasian-adult-male", Distance = 12 } });
            Add("gore-gib", "impact", new[] { G("barrett"), Ammo(), G("r870"), Ammo() },
                S("gore/headshot-burst", "gore/gib-splat", "gore/gib-land", "game:effect/squish", "weapon/headshot", "weapon/killconfirm"),
                new[] { new SetupStep { Kind = SetupKind.Creature, Code = "pig-eurasian-adult-male", Distance = 10, Count = 2 }, new SetupStep { Kind = SetupKind.Dummy, Distance = 14 } });
            Add("gore-targets", "impact", new[] { G("m4a1"), Ammo(), It("steeltarget-north", 2), It("geltarget", 2), It("melontarget", 2) },
                S("gore/steel-ding", "gore/steel-topple", "gore/gel-burst", "gore/melon-burst", "gore/metal-hit", "gore/wood-hit", "game:block/heavymetal-hit", "game:block/planks"),
                new[]
                {
                    new SetupStep { Kind = SetupKind.Block, Code = "steeltarget-north", Distance = 12, Lateral = -2.5 },
                    new SetupStep { Kind = SetupKind.Block, Code = "geltarget", Distance = 12, Lateral = 0 },
                    new SetupStep { Kind = SetupKind.Block, Code = "melontarget", Distance = 12, Lateral = 2.5 },
                    new SetupStep { Kind = SetupKind.Dummy, Distance = 8, Lateral = 0 },
                });

            // flight sounds and distant shots: nothing to shoot at, the preview buttons do it
            Add("flight", "ballistic", new[] { G("m40a3"), Ammo() }, S("weapon/bullet-crack", "weapon/bullet-whiz", "weapon/ricochet"),
                new[] { new SetupStep { Kind = SetupKind.Block, Code = "steeltarget-north", Distance = 30 } }, previewOnly: true);
            Add("distant", "ballistic", new[] { G("barrett"), Ammo() }, S("weapon/distant-pistol", "weapon/distant-rifle", "weapon/distant-heavy"), previewOnly: true);

            // world blocks and gear
            Add("bench", "world", new[] { It("gunsmithbench-north"), It("gunkit"), G("m1911"), It("attachment-suppressor"), It("attachment-reddot") }, S("block/bench-attach", "block/bench-repair"));
            Add("gear", "world", new[] { It("gunholster"), It("gunsling"), G("m9"), G("m4a1"), It("gunrack-north"), It("tripod-m192-north"), G("m249") },
                S("game:wearable/leather", "weapon/firemode", "game:player/build", "game:block/heavymetal-hit"));

            // v052-world: the terrain echoes (played in game by WorldFx; the Play buttons preview them at the chosen distance)
            Add("worldfx", "world", new[] { G("m4a1"), Ammo() }, S("world/echo-pistol", "world/echo-rifle", "world/echo-heavy"), previewOnly: true);
            // v052-underfire: brass landing by surface (case: ring / tick / thud / plop; hull: clack / tock / dull) and the close impact snap
            Add("underfire", "impact", new[] { G("m4a1"), Ammo(), G("r870"), Ammo() },
                S("weapon/brass-ring", "weapon/brass-tick", "weapon/brass-thud", "weapon/brass-plop", "weapon/hull-clack", "weapon/hull-tock", "weapon/hull-dull", "weapon/impact-snap"), previewOnly: true);
            // v052-heavy: bipods (crouch behind a one-block wall, or stand at a chest-high ledge, and aim)
            Add("bipods", "lmg", new[] { G("m249"), Ammo(), G("bar"), Ammo(), G("lewis"), Ammo(), G("mg42"), Ammo() }, S("weapon/bipod-deploy", "weapon/bipod-fold"));
            // v052-gaps: the bayonet striking blocks (the steel target is metal; the ground, a wall or a tree give the rest)
            Add("bayonet-blocks", "melee", new[] { G("ak47", "attachment-bayonet-6kh2"), Ammo() },
                S("weapon/bayonet-wood", "weapon/bayonet-soil", "weapon/bayonet-stone", "weapon/bayonet-metal"),
                new[] { new SetupStep { Kind = SetupKind.Block, Code = "steeltarget-north", Distance = 2 } });

            return list.ToArray();
        }
    }
}
