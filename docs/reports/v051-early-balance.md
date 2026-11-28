# 0.510.0-pre.1: early-game balance research (starting kit)

> The kit was first an M1911A1 with 64 rounds (§1). On 2026-11-27 the user switched it to the **Marlin 39A with 19 + 100 rounds of .22 LR** (§1b). Decisions are in §4.

Sources:
- Mod data: `v051-research-mod.md`, with file:line citations.
- Vanilla 1.22.7 asset data: `v051-research-vanilla.md` (paths under `G:\Games\Vintagestory\assets\survival\`).
- Estimates are marked **est.** Community figures are marked **CE**.

## 1. What 64 rounds buy

The kit is the M1911A1 with .45 ACP FMJ: 6 damage to the body and 9.6 to the head (x1.6), at tier 2, from a 7-round magazine. The 64 rounds split as 7 loaded and 57 loose. The gun starts at 50% durability, which means 400 shots of life, about a 1.7% jam chance per shot, and roughly one jam across the whole kit. Durability is not the limit; ammo is.

Vanilla creatures have no armour or damage reduction in their JSON.

The table assumes a 70% hit rate (**est.**: moving targets and pistol sights).

| Target | HP | Body hits | Rounds per kill at 70% | Kills from 64 rounds |
|---|---|---|---|---|
| Hare, chicken, fox, raccoon | 2.5-5 | 1 | ~1.5 | ~45 |
| Drifter (surface) / hyena | 12 | 2 | ~3 | ~21 |
| Wolf (pack of 3-5) / pig | 15 | 3 (wolves flee at 30% HP, so 2 hits drive one off) | ~4 | ~15 wolves = 3-5 packs |
| Deep drifter | 16 | 3 (2 to the head) | ~4 | ~15 |
| Whitetail-class deer | 21 | 4 | ~6 | ~11 |
| Tainted drifter | 22 | 4 | ~6 | ~11 |
| Corrupt drifter | 30 | 5 | ~7 | ~9 |
| Nightmare drifter | 40 | 7 | ~10 | ~6 |
| Black bear / brown bear | 44 / 64 | 8 / 11 | ~11 / ~16 | ~5 / ~4 |
| Double-headed drifter (storm boss) | 54 | 9 | ~13 | ~5 |

### Effect on early play
- **Danger stops being a problem for the first week or two.** Wolves, the occasional bear, hyenas and cave drifters go down in 2-4 hits at range. A typical first week might cost one wolf pack (~12 rounds), one bear (~16) and a few cave drifters (~10). That leaves about half the kit.
- **The first temporal storm drains the kit.** It comes around day 10-20 (**CE**). A medium storm that throws 10-15 drifters, shivers and bowtorn spends 40-60 rounds. Fighting one storm with the pistol is the realistic way to run dry.
- **Noise costs extra rounds.** Each shot alerts hostiles within 32 blocks, or about 45 blocks in caves. Shooting in a cave pulls in more drifters than the one you were shooting at, while prey flees.
- **Hunting with it doesn't pay.** About 6 rounds per deer, and the shot scatters the herd. A spear or bow stays the food tool.
- **It doesn't speed up progression.** Tools, metal, food and the base still follow the vanilla schedule. The pistol buys safety, not resources.

## 1b. The .22 kit (current default): Marlin 39A, 19 in the tube + 100 loose = 119 rounds

The Marlin 39A fires .22 LR, which does 3.6 damage to the body and 7.2 to the head (x2). It is a lever action at 130 rpm. The tube holds 19 rounds and loads one round at a time, at 0.4 s per round, so a full tube takes about 7.6 s. Each shot alerts hostiles within 24 blocks (the pistol is 32). Durability is 3000 shots new; the kit's gun starts at 50%, or 1500 shots. That gives the same 1.7% jam chance per shot as before, about 2 jams over the whole kit.

The table assumes a 70% hit rate on body shots.

| Target | HP | Body hits (head) | Rounds per kill at 70% | Kills from 119 rounds |
|---|---|---|---|---|
| Hare, chicken | 2.5-3 | 1 | ~1.5 | ~85 |
| Fox, raccoon | 5 | 2 (1) | ~3 | ~40 |
| Drifter (surface) / hyena | 12 | 4 (2) | ~6 | ~21 (about 40 with headshots) |
| Wolf / pig | 15 | 5 (3); a wolf flees after 3 body hits | ~7 to kill, ~4 to drive off | ~17 |
| Deep drifter | 16 | 5 (3) | ~7 | ~17 |
| Whitetail-class deer | 21 | 6 (3) | ~9 | ~14 |
| Tainted drifter | 22 | 7 (4) | ~10 | ~12 |
| Corrupt drifter | 30 | 9 (5) | ~13 | ~9 |
| Nightmare drifter | 40 | 12 (6) | ~17 | ~7 |
| Black bear / brown bear | 44 / 64 | 13 / 18 (7 / 9) | ~19 / ~26 | ~6 / ~4-5 |
| Double-headed drifter | 54 | 15 (8) | ~21 | ~5 |

**Compared with the M1911A1 kit:**
- **Kills:** about the same number on body shots, and about twice as many for a player who aims for the head, since the headshot multiplier is x2.
- **Noise:** quieter, so each fight pulls in fewer extra hostiles.
- **Weak spots:** it struggles against groups and big targets. The slow lever and slow reload hurt against a wolf pack or a storm, and a bear takes most of a tube.
- **Effect:** it plays more like a hunting rifle, a strong small-game and varmint gun with a careful-shot style. That suits "be cautious".
- **Refill:** .22 LR is rimfire, so it can never be reloaded. The decision in §4 is that new .22 rounds need the iron-age rimfire die, and the traders that already sell .22 LR stay as they are.

## 2. Ways to get more ammo, earliest first (current 0.500 data)

| Route | What it needs | Earliest | Yield |
|---|---|---|---|
| **Trader** (survivalgoods) | Gears. The M1911A1 sells for ~30 gears; .45 FMJ is 4 gears per 12 (stock ~36), +P 6 gears per 6. The traders also sell the M9, Marlin 39A, Win 21, 9mm, 12 ga, .22 and more. | Day 1, if a nearby trader rolled the item (each survivalgoods trader shows 14 random entries) | Effectively unlimited with gears |
| **Factory grid recipe** | 1 copper or brass ingot + 1 lead ingot + 1 blasting powder (no case, primer or tool) | Copper age (~day 3-10) if bituminous coal turns up in an ore vessel or blasting powder from the commodities trader or a mining chest; otherwise bronze age (bronze pick for coal, ~day 10-20 **CE**) | 24 rounds. One blasting powder batch (4 saltpeter + 2 sulfur powder + 1 coal = 6) makes 144 rounds. |
| **Handloading recovered brass** | Reloading press (3 iron ingots + iron mechanism from the anvil), bullet mould, primers (copper bits + priming compound), powder, lead bits | Iron age (~day 20-40 **CE**) | ~51 cases come back from the 64 starter rounds (80% recovery), and each case reloads about 10 times |
| **Ruin loot** | Exploring clay vessels | Any time, but rare (see §3) | A handful of rounds |

**Main finding:** fresh ammo currently comes earlier and cheaper than reloading. Once a player has copper, lead and one batch of blasting powder, .45 ammo is close to free. That's around the bronze age, or sooner with a trader. Saving brass gives no early benefit, because reloading arrives one tier after the factory recipe. As things stand, the "no easy way to get more ammo" goal holds only until about day 10-20.

## 3. How often mod loot turns up

**Where it can appear.** Mod loot rolls only in vanilla clay loot vessels of the tool and ore types. Underground-ruin chests and crates, translocator crates, buried treasure and trader camps get nothing from the mod.

**Vessel types.** I assumed vessels are evenly spread over the 7 types. That puts about 1 in 7 of them in each of the tool and ore types.

**Exploration rate (est.).** Taking `structures.json` chances as per-chunk rates gives about 13 small ruined houses and 2 larger ruins per km² on the surface. That works out to about 9 vessels per km². At 1-2 km² searched per hour, plus caves, I used **10 vessels per hour, with a range of 5-20**. The structure-chance unit isn't documented, so treat every figure below as accurate only to within about 3x.

| Find | Per vessel (all types) | Per 10 h of exploring (~100 vessels) | About one every |
|---|---|---|---|
| Any rusted gun | 0.64% | 0.64 | ~16 h (8-30) |
| Rusted M1911 | 0.09% | 0.09 | ~110 h |
| Corroded ammo stack (random caliber, 3-7 rounds) | 1.3% | 1.3 | ~8 h |
| .45 ACP rounds | ~0.01 rounds | ~1 round | — |
| Spent case stack (random caliber, 4-12) | 1.3% | 1.3 | ~8 h |
| .45 cases | ~0.02 cases | ~2 cases | — |
| Rusted gun part (mechanism or barrel) | 1.3% | 1.3 | ~8 h |

**Restoring a rusted gun is late-game work.** It needs the Gunsmith Bench, a gun kit (made with an iron ingot), the matching parts and fat. That puts it in the iron age.

**Vanilla chests already feed the factory recipe.** Underground-ruin and translocator chests roll vanilla lists that hold blasting powder (8.8% of mining rolls, about 6 each), saltpeter (9.2%, about 13), lead ingots (29% of ingot rolls) and flax twine.

**Bottom line:** in early play, the mod's own loot is close to invisible. The ammo supply is really set by the traders and the factory recipe.

### 0.510 loot (rare but meaningful)

Implemented in `docs/reports/v051-loot.md`; the old table above is the 0.500 state. Same exposure assumptions (10 vessels/h over 7 variants, so 1.43/h each of tool and ore). Chests: an estimated 2 underground sites, 0.1 translocator sites and 6 ruined houses with chests per hour, giving about 3.9 `resource`, 6.2 `gear`, 0.9 `materials-mining` and 1.4 weapon-list stack-randomizer rolls per hour (upper bound; accurate to about 3x).

| Find | Vessels /h | Chests /h | Total /h | About one every |
|---|---|---|---|---|
| Small .22 find (rounds or spent cases) standing alone | 0.134 | 0.376 | 0.51 | ~2 h |
| Primers (any type) | 0.064 | 0.254 | 0.32 | ~3 h |
| Rounds or cases of other calibers (includes 0.09 from gun and part bundles) | 0.223 | 0.114 | 0.43 | ~2.3 h |
| Rusted part | 0.129 | 0.055 | 0.18 | ~5 h |
| Rusted gun (unchanged) | 0.064 | 0 | 0.064 | ~16 h |

A rusted gun now arrives with about half to one magazine of its caliber (80%) and sometimes spent cases (25%); a rusted part with a few rounds (45%). These bundles add about 0.1 ammunition stacks per hour, so they make a find feel complete without raising the totals.

## 4. Decisions (user, 2026-11-27)

| Topic | Decision |
|---|---|
| Kit | Marlin 39A at 50% durability (no worn flag), 19 rounds loaded + 100 loose .22 LR. Given once per player UID on their first survival join, server-configurable (`StartingKit`, `StartingKitItems`). Implemented on `v051-startkit` (`docs/reports/v051-startkit.md`). |
| Traders | Keep as they are. |
| New ammo | Remove the grid factory recipes for **all** calibers. An iron-age **case die** draws new cases from **brass only**; steel-cased 7.62x39 gets a steel die. Every new round is made as case + primer + powder + bullet. Rockets, 40 mm and grenades keep their recipes. |
| .22 LR | Rimfire, never reloadable. New rounds come from an iron-age rimfire die. Spent .22 cases are now recovered and can be **melted down to brass** (asked by the user mid-session). |
| Reloading | A new **crude copper-age press**: 5 rounds per craft, about a 10% chance per case of crushing it, and about 25 crafts of life. The iron press stays as the full-size upgrade. |
| Powder gap | A new **black powder** (saltpeter + sulfur + charcoal). It works in handloads at reduced power (about -15% velocity, more smoke). Blasting powder stays the full-power powder. |
| Loot | Rare but meaningful. Weight the starter caliber (.22 rounds and cases), primers and a few corroded rounds more heavily in vessels. Add small chances to underground-ruin chests and crates. Rusted guns stay rare. |
| Not yet discussed | Storm balance with guns; early-game noise radius. |
