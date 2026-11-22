# Modern Arsenal — Design Spec (source of truth)

Vintage Story mod adding modern firearms, explosives, attachments and a gunsmith bench.
**Every agent reads this file first.** If something here conflicts with the VS API, follow the API and note the deviation in your final report.

- Mod name: **Modern Arsenal** — modid / asset domain: **`modernarsenal`**
- Target game: **Vintage Story 1.22.7 (Stable)**, runtime **net10.0**
- Game install: `G:\Games\Vintagestory` (DLLs: `VintagestoryAPI.dll`, `VintagestoryLib.dll`, `Mods\VSSurvivalMod.dll`, `Mods\VSEssentials.dll`, `Lib\*`). API XML docs: `G:\Games\Vintagestory\VintagestoryAPI.xml`. Vanilla assets: `G:\Games\Vintagestory\assets\{game,survival,creative}`.
- User data / mod install dir: `%APPDATA%\VintagestoryData\Mods`. Logs: `%APPDATA%\VintagestoryData\Logs`.
- Use `"C:\Program Files\dotnet\dotnet.exe"` explicitly (the `dotnet` on PATH is an old x86 install). .NET 10 SDK is required.
- No Python on this machine. **Node.js** (`node`) and **ffmpeg** are available for asset-generation scripts. Put generator scripts in `tools/`, never inside `ModernArsenal/assets`.
- API research notes: **`docs/API_NOTES.md`** (verified API signatures, vanilla item codes, JSON formats). Decompiled vanilla reference code: `docs/reference/`.

## 1. Feature summary (decided with the user — do not change scope)

| Area | Decision |
|---|---|
| Roster | 14 guns (table in §3) + M67 frag + M84 flashbang |
| Progression | Late-game crafting: iron-tier (pistols, SMGs, shotguns) and steel-tier (rifles, snipers, LMG, RPG). Parts are smithed on the anvil, then assembled in the crafting grid. Ammo is crafted from metal + powder. |
| Ammo | Real calibers. A gun holds a loaded-round count in its stack attributes. Reloading takes cartridges from the player's inventory over a timed reload. Magazine guns reload all at once; pump shotguns load shell by shell. |
| Ballistics | **Hitscan** with a tracer, impact particles and a muzzle flash. RPG rockets and grenades are real projectile entities. |
| Feel | ADS (RMB: FOV zoom, tighter spread, slower movement, scope overlay on snipers), recoil + spread bloom, fire modes (auto/burst/semi), headshots |
| Balance | Strong but costly. 9mm kills a drifter in 2–3 hits; .50 BMG one-shots a bear. Balanced by ammo cost, durability, and gunfire noise that attracts hostile mobs. |
| Extras | Durability + jamming, attachments via **Gunsmith Bench GUI** (optics, suppressor, extended mag, foregrip/laser), grenades, server config file |
| Explosions | Block damage **off by default** (config toggle) |
| PvP | Follow the server's normal PvP rules (go through `ReceiveDamage` / `ShouldReceiveDamage`; do not bypass) |
| Art | Agent-built cuboid shape JSON models + procedural textures (Node), editable later in VS Model Creator / Blockbench |
| Sound | Originally synthesized placeholders; since 0.2.0 edited real recordings (CC0 / CC BY, see `ModernArsenal/CREDITS-SOUNDS.md`; the gore and tinnitus sounds are synthesized). Filenames are stable so files can be swapped. |

## 2. Repository layout & file ownership

```
VS Arsenal/
  docs/DESIGN.md, docs/API_NOTES.md, docs/reference/*.cs (decompiled vanilla, read-only)
  docs/lang-keys-<module>.json        # code agents put their UI lang keys here; integration merges them into en.json
  docs/reports/<agent>.md             # every agent writes a short report: what was done, deviations, TODOs
  tools/texgen/   (Node)              # texture generator
  tools/soundgen/ (Node)              # sound generator
  tools/merge/    (Node)              # integration helper scripts
  build.ps1                           # build + package zip (+ -Install copies to %APPDATA%\VintagestoryData\Mods)
  ModernArsenal/
    ModernArsenal.csproj
    modinfo.json
    modicon.png
    src/
      ModernArsenalSystem.cs          # entry ModSystem; calls the modules (scaffold)
      Config/ArsenalConfig.cs         # (scaffold, then core) config class + load/sync
      Shared/                         # (scaffold, then core) contracts used by every module: attribute keys, FirearmProps, FirearmStats, AttachmentProps
      Firearms/                       # CORE agent: ItemFirearm, fire logic, networking, HUD, ADS, recoil, reload, jam, noise
      Explosives/                     # EXPLOSIVES agent: rocket entity, grenade item+entities, explosions, flashbang effect
      Gunsmith/                       # GUNSMITH agent: bench block + BE + GUI, attachment install/remove, repair, composite attachment rendering
    assets/modernarsenal/
      itemtypes/  blocktypes/  entities/  recipes/grid/  recipes/smithing/  lang/en.json   # DATA agent
      config/mountpoints/<gunid>.json                                                   # MODEL agents
      shapes/...                                                                        # MODEL agents
      textures/...                                                                      # TEXTURE agent
      sounds/...                                                                        # SOUND agent
```

**Ownership rules:** only edit files inside your owned area. If you need something from another area, code against the contract in this spec and record the need in your report (`docs/reports/<you>.md`). Never edit `Shared/` or `Config/` unless you are the scaffold or core agent. Never edit `ModernArsenalSystem.cs` unless you are the scaffold or integration agent.

### Module wiring (written by scaffold)
```csharp
public interface IArsenalModule {
    void Start(ICoreAPI api);                 // register classes (items, blocks, entities, BEs, behaviors)
    void StartServerSide(ICoreServerAPI sapi);
    void StartClientSide(ICoreClientAPI capi);
    void Dispose();
}
// ModernArsenalSystem holds: new FirearmsModule(), new ExplosivesModule(), new GunsmithModule()
// Namespaces: ModernArsenal, ModernArsenal.Shared, ModernArsenal.Config, ModernArsenal.Firearms, ModernArsenal.Explosives, ModernArsenal.Gunsmith
```
Each module registers its own network channel: `modernarsenal-fire` (core), `modernarsenal-explosives`, `modernarsenal-gunsmith` (if needed beyond BE packets), `modernarsenal-config` (config sync, scaffold/core).

### Registered class names (the JSON uses these exact strings)
| Kind | Name | Owner |
|---|---|---|
| Item class | `MAItemFirearm` | core |
| Item class | `MAItemAmmo` (may be a trivial subclass for tooltips) | core |
| Item class | `MAItemGrenade` | explosives |
| Item class | `MAItemAttachment` (tooltip shows its modifiers) | gunsmith |
| Item class | `MAItemGunKit` (repair kit) | gunsmith |
| Block class | `MABlockGunsmithBench` | gunsmith |
| BlockEntity class | `MABEGunsmithBench` | gunsmith |
| Entity class | `MAEntityRocket` | explosives |
| Entity class | `MAEntityGrenade` | explosives |

## 3. Roster & base stats

All guns use item class `MAItemFirearm`, item code `gun-<id>`, file `itemtypes/gun/<id>.json`, shape `modernarsenal:item/gun/<id>`.

Balance pass 0.2.0 (see `docs/reports/review2-data.md` and `docs/reports/data-fixes.md`): Barrett retuned below the M40A3's niche, SPAS-12 moved to steel, AK-47 moved to iron (the jam-prone rifle), Deagle made a hand cannon, M249 slower and less accurate, M9 and M40A3 tuned. The SCAR-H has category `battle` ("Battle Rifle"; fits every attachment a rifle does). `tier` is the metal of the parts in its recipe; iron-tier recipes also accept steel parts.

Units: damage = VS HP; rpm = rounds/min; reload in seconds; spread in degrees (cone half-angle); recoil in degrees of camera pitch per shot; range in blocks (no hit beyond range); durability = shots.

| id | Name | cat | caliber | dmg | pellets | rpm | modes | action | mag | reload (type) | hipSpread | adsSpread | recoil P/Y | falloffStart/range | adsZoom | dur | hsMult | reliab | tier |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| m1911 | M1911 | pistol | 45acp | 6.0 | 1 | 400 | semi | semi | 7 | 1.6 mag | 2.5 | 0.6 | 1.6/0.5 | 20/50 | 1.25 | 800 | 1.6 | 1.0 | iron |
| m9 | M9 Beretta | pistol | 9mm | 5.0 | 1 | 450 | semi | semi | 15 | 1.5 mag | 2.2 | 0.5 | 1.2/0.4 | 20/50 | 1.25 | 900 | 1.6 | 1.0 | iron |
| deagle | Desert Eagle | pistol | 50ae | 14.0 | 1 | 170 | semi | semi | 7 | 1.9 mag | 3.0 | 0.6 | 4.4/1.0 | 30/70 | 1.3 | 600 | 1.7 | 0.8 | steel |
| mp5 | MP5 | smg | 9mm | 4.5 | 1 | 800 | auto,burst,semi | auto | 30 | 2.3 mag | 3.0 | 0.8 | 0.8/0.35 | 25/55 | 1.35 | 1500 | 1.5 | 1.0 | iron |
| ump45 | UMP45 | smg | 45acp | 5.8 | 1 | 600 | auto,burst,semi | auto | 25 | 2.4 mag | 3.2 | 0.9 | 1.1/0.4 | 25/55 | 1.35 | 1500 | 1.5 | 1.0 | iron |
| m4a1 | M4A1 | rifle | 556 | 6.5 | 1 | 800 | auto,burst,semi | auto | 30 | 2.4 mag | 3.5 | 0.3 | 1.1/0.4 | 50/110 | 1.5 | 2000 | 1.6 | 1.0 | steel |
| ak47 | AK-47 | rifle | 762x39 | 8.5 | 1 | 600 | auto,semi | auto | 30 | 2.6 mag | 4.0 | 0.4 | 1.6/0.6 | 45/100 | 1.5 | 2400 | 1.6 | 0.5 | iron |
| scarh | SCAR-H | battle | 762x51 | 9.5 | 1 | 550 | auto,semi | auto | 20 | 2.6 mag | 3.8 | 0.3 | 1.9/0.6 | 60/130 | 1.5 | 2000 | 1.6 | 1.0 | steel |
| r870 | Remington 870 | shotgun | 12ga | 3.5 | 8 | 70 | semi | pump (cycle 0.75) | 6 | 0.55/shell single | 6.0 | 4.5 | 4.0/1.0 | 8/25 | 1.15 | 1200 | 1.3 | 1.0 | iron |
| spas12 | SPAS-12 | shotgun | 12ga | 3.2 | 8 | 140 | semi | semi | 8 | 0.5/shell single | 6.5 | 5.0 | 3.5/1.0 | 8/25 | 1.15 | 1200 | 1.3 | 0.8 | steel |
| m40a3 | M40A3 | sniper | 762x51 | 28.0 | 1 | 40 | semi | bolt (cycle 1.2) | 5 | 2.6 mag | 8.0 | 0.0 | 5.0/0.8 | 150/220 | 6.0 (integral scope) | 1200 | 2.5 | 1.0 | steel |
| barrett | Barrett M82 | sniper | 50bmg | 45.0 | 1 | 60 | semi | semi | 5 | 4.2 mag | 12.0 | 0.05 | 9.0/1.5 | 200/280 | 8.0 (integral scope) | 800 | 2.0 | 0.8 | steel |
| m249 | M249 SAW | lmg | 556 | 6.0 | 1 | 700 | auto | auto | 100 | 6.0 mag | 6.0 | 0.9 | 1.0/0.5 | 55/120 | 1.4 | 3000 | 1.4 | 0.9 | steel |
| rpg7 | RPG-7 | launcher | rocket | 40 direct + blast | 1 | 30 | semi | semi | 1 | 3.5 mag | 2.0 | 1.0 | 6.0/1.0 | –/– (projectile) | 1.4 | 200 | 1.0 | 1.0 | steel |

Additional per-category properties:
- `heldMoveSpeedMult` (applies while held): lmg 0.85, launcher 0.85, sniper 0.92, everything else 1.0.
- `adsMoveSpeedMult`: pistol 0.8, smg 0.75, rifle 0.65, shotgun 0.7, sniper 0.5, lmg 0.45, launcher 0.55.
- `adsTime` (seconds to reach full ADS): pistol 0.15, smg 0.18, rifle 0.25, shotgun 0.22, sniper 0.4, lmg 0.45, launcher 0.4.
- `moveSpreadMult` 1.8 (hip only), `sprintCannotFire`: true (no firing while sprinting).
- `recoilRecovery`: 60% of the accumulated pitch kick returns over 0.3s after you stop firing.
- `spreadBloomPerShot`: 0.25° hip / 0.05° ADS, capped at 2× hipSpread, decays 4°/s.
- `minDamageMult` at max range: 0.5 (shotguns 0.2).
- `noiseRadius` (blocks; hostile mobs inside it are alerted to the shooter): pistol 32, smg 40, rifle 40, battle rifle 40, shotgun 48, sniper 60, lmg 64, launcher 64; per gun: Desert Eagle 44, SPAS-12 52, Barrett 90. Suppressor ×0.3.
- Barrett `penetration`: 2 (the bullet continues through up to 2 additional entities with ×0.7 damage each). Everything else: 0.
- Snipers have `integralScope: true` (zoom as listed, `scopeOverlay: true`, no `optic` slot).
- RPG-7: `projectile: "modernarsenal:rocket"`, launch speed 1.6 blocks/tick (≈ 32 m/s, adjust if VS units differ), gravity 0.01/tick, blast injure radius 5, destruction radius 3 (only if config allows), blast damage 30 at the centre with linear falloff, plus 40 direct-hit damage.
- Burst: 3 rounds at the gun's rpm, then a 0.25s lockout.
- Bolt/pump: after each shot the gun can't fire again until `cycleTime` has passed, and plays the cycle sound. Pump shotguns load shell by shell: each shell takes `reloadTime`, the reload can be interrupted by firing, and the gun stops when it's full or you run out of shells.
- Magazine reload: the gun is unusable for `reloadTime`. When it finishes, the server moves `min(magSize - loaded, available)` rounds from the player's inventory. A tactical reload keeps the current rounds. (No +1 in chamber, for simplicity.)
- Ammo display per gun = loaded / total matching rounds in the player's inventory.

### Ammo types and armour penetration (0.2.1)
Items: the standard round stays `ammo-<caliber>`; special rounds are `ammo-<caliber>-<type>` (`ap`, `hp`, `inc`, `slug`). They are variants of the single `ammo` item (variant state `"<caliber>-<type>"`); the real caliber and type are in `attributes.ammo` (`caliber, type, tag, tier, damageMult, armouredMult, rangeMult, spreadMult, minDamageMult, pellets, penetrates, incendiary`), read by `Shared/AmmoTypes.cs` (`AmmoProps`). `tier` is the final `DamageSource.DamageTier` of a shot (base tier of the caliber plus the type's bonus).

VS armour (`ModSystemWearableStats.handleDamaged`, players only, for blunt / piercing / slashing damage): for every tier `1..DamageTier` the armour loses `perTier*Loss[0]` (tier within its `protectionTier`) or `[1]` (tier above it) of its flat reduction and relative protection, and the item wears faster by the gap. Vanilla armour has `protectionTier` 0 to 4 and loses only a few percent (typically 1.5 to 7.5 % relative protection and 0.05 to 0.2 flat) per tier above its own, so the tier gap alone is a modest effect; `armouredMult` adds the explicit AP / HP difference against any worn armour piece (head, body or legs slot) or a creature with `attributes.armoured: true`. Creatures have no armour tiers in vanilla.

| Caliber (guns) | Standard (FMJ) tier | AP | HP | Incendiary | Other |
|---|---|---|---|---|---|
| 9mm (M9, MP5) | 2 | 3 | 1 | - | |
| .45 ACP (M1911, UMP45) | 2 | - | 1 | - | |
| .50 AE (Desert Eagle) | 3 | 4 | 2 | - | |
| 5.56 (M4A1, M249) | 3 | 4 | 2 | 3 | |
| 7.62x39 (AK-47) | 3 | 4 | 2 | 3 | |
| 7.62x51 (SCAR-H, M40A3) | 4 | 6 | 3 | 4 | |
| .50 BMG (Barrett) | 5 | 6 | - | 5 | |
| 12 gauge (R870, SPAS-12) | 1 (buckshot) | - | - | 1 (dragon's breath) | Slug: tier 3 |
| Rocket (RPG-7) | - | - | - | - | single HEAT type |

**Type multipliers** (data in `tools/datagen/ammo-types.js`, read from `attributes.ammo` of the ammo item): AP = x0.85 flesh damage, x1.15 against armoured targets, tier +1 (+2 for 7.62x51); HP = x1.25 flesh damage, x0.75 against armoured targets, tier -1, never penetrates a second target; Incendiary = x1.1 damage and `Entity.Ignite()` on a hit (config `IncendiaryIgnites`); Slug = one projectile, x7 per-pellet damage, x2.2 range, x0.4 spread, min damage 0.5 at max range, tier 3.

Server flow: `FirearmStats.Compute` applies the type of the loaded rounds (the selected type while the gun is empty) last: damage, range, falloff, spread, minimum damage, pellet count (slug = 1), penetration (0 for HP) and `DamageTier`. `ShotResolver` uses those numbers, scales by `armouredMult` against armoured targets, sets `DamageTier` and ignites on a hit for incendiary rounds. The loaded type (`ma:ltype`) and the selected type (`ma:stype`) are stack attributes written only by the server (absent = fmj). Reload (`FirearmServer.StartReload/TickReload`): the target type is the selected one; an empty gun falls back to the next type in the inventory; a different type than the loaded one is a swap (full reload time, the old rounds go back to the inventory as their type when the first new round is loaded). `GunAction.CycleAmmo` (hotkey N, `modernarsenal-ammotype`) selects the next available type. Config: `EnableAmmoTypes`, `IncendiaryIgnites`.

### Item JSON attribute schema (DATA writes it, CORE parses it in `Shared/FirearmProps`)
```json
"attributes": {
  "firearm": {
    "category": "rifle", "caliber": "556",
    "damage": 6.5, "pellets": 1, "headshotMult": 1.6, "penetration": 0,
    "rpm": 800, "fireModes": ["auto","burst","semi"], "burstCount": 3, "action": "auto", "cycleTime": 0,
    "magSize": 30, "reloadTime": 2.4, "reloadType": "mag",
    "hipSpread": 3.5, "adsSpread": 0.3, "moveSpreadMult": 1.8,
    "recoilPitch": 1.1, "recoilYaw": 0.4,
    "falloffStart": 50, "range": 110, "minDamageMult": 0.5,
    "adsZoom": 1.5, "adsTime": 0.25, "adsMoveSpeedMult": 0.65, "heldMoveSpeedMult": 1.0,
    "integralScope": false, "scopeOverlay": false,
    "noiseRadius": 56, "reliability": 1.0,
    "attachmentSlots": ["optic","muzzle","magazine","underbarrel"],
    "projectile": null,
    "sounds": {
      "fire": "modernarsenal:sounds/weapon/m4a1-fire",
      "fireSuppressed": "modernarsenal:sounds/weapon/suppressed-rifle",
      "reload": "modernarsenal:sounds/weapon/reload-rifle",
      "cycle": null,
      "dry": "modernarsenal:sounds/weapon/dryfire"
    }
  }
}
```
Guns also set standard VS `durability`, `maxstacksize: 1`, `tool`? (no), `damagedby: ["attacking"]`?? (no — firing damages the gun via code), creative tab `modernarsenal`, plus `fpHandTransform`, `tpHandTransform`, `guiTransform`, `groundTransform` (the model agents supply these; integration merges them).

Ammo (`itemtypes/ammo.json`, code `ammo` with variant `caliber`: `9mm, 45acp, 50ae, 556, 762x39, 762x51, 12ga, 50bmg, rocket`, class `MAItemAmmo`): `attributes.ammo: { "caliber": "<caliber>" }`, maxstacksize 64 (12ga 32, 50bmg 32, rocket 4).

### Attachments (`itemtypes/attachment/*.json`, class `MAItemAttachment`)
```json
"attributes": { "attachment": {
   "slot": "optic|muzzle|magazine|underbarrel",
   "compatible": ["smg","rifle","lmg","shotgun"],
   "adsZoom": 2.0,           // optic: overrides gun adsZoom when present (multiplicative otherwise unset)
   "scopeOverlay": false,
   "hipSpreadMult": 1.0, "adsSpreadMult": 1.0, "recoilMult": 1.0,
   "magMult": 1.0, "noiseMult": 1.0, "damageMult": 1.0, "rangeMult": 1.0,
   "adsTimeMult": 1.0, "suppressed": false, "laser": false
}}
```
| code | slot | compatible | effects |
|---|---|---|---|
| attachment-reddot | optic | smg, rifle, battle, lmg, shotgun | adsZoom 1.6, adsSpreadMult 0.85 |
| attachment-acog | optic | smg, rifle, battle, lmg | adsZoom 4.0, adsTimeMult 1.25, adsSpreadMult 0.7 |
| attachment-scope | optic | rifle, battle | adsZoom 8.0, scopeOverlay true, adsTimeMult 1.5, adsSpreadMult 0.5 |
| attachment-suppressor | muzzle | pistol, smg, rifle, battle, sniper | suppressed, noiseMult 0.3, damageMult 0.92, rangeMult 0.85, no muzzle flash |
| attachment-extmag | magazine | pistol, smg, rifle, battle, sniper | magMult 1.5 (rounded down) |
| attachment-foregrip | underbarrel | smg, rifle, battle, lmg, shotgun | recoilMult 0.75, hipSpreadMult 0.9 |
| attachment-laser | underbarrel | pistol, smg, rifle, battle, shotgun | hipSpreadMult 0.6, renders a thin red beam |

A gun only accepts an attachment if the attachment's `slot` is in the gun's `attachmentSlots` **and** the gun's `category` is in the attachment's `compatible`. Snipers: slots `muzzle, magazine` (integral scope). Shotguns: `optic, underbarrel`. Pistols: `muzzle, magazine, underbarrel`. LMG: `optic, magazine, underbarrel`. RPG: none.

### ItemStack runtime attributes (`Shared/ArsenalAttr` constants)
| key | type | meaning |
|---|---|---|
| `ma:ammo` | int | loaded rounds |
| `ma:mode` | int | index into fireModes |
| `ma:jammed` | bool | gun is jammed |
| `ma:ltype` | string | ammo type of the loaded rounds (absent = fmj), server-written |
| `ma:stype` | string | ammo type the next reload loads (absent = fmj), server-written |
| `ma:attach` | tree | slot name → ItemStack (`tree.SetItemstack(slot, stack)` / `GetItemstack` + `ResolveBlockOrItem`) |

### `Shared/` contracts (scaffold implements, core may extend without breaking)
```csharp
public static class ArsenalAttr { const string Ammo="ma:ammo", Mode="ma:mode", Jammed="ma:jammed", Attach="ma:attach"; }
public class FirearmProps   { /* every field of attributes.firearm; static FirearmProps FromCollectible(CollectibleObject) cached per item */ }
public class AttachmentProps{ /* every field of attributes.attachment; static AttachmentProps FromCollectible(CollectibleObject) */ }
public class FirearmStats   { /* effective numbers after attachments + config multipliers */
    public static FirearmStats Compute(ItemStack gun, IWorldAccessor world);
    public float Damage, HipSpread, AdsSpread, RecoilPitch, RecoilYaw, Range, FalloffStart, AdsZoom, AdsTime, NoiseRadius;
    public int MagSize; public bool Suppressed, Laser, ScopeOverlay; public FirearmProps Base;
}
public static class AttachmentUtil {
    public static ItemStack GetAttachment(ItemStack gun, string slot, IWorldAccessor world);
    public static void SetAttachment(ItemStack gun, string slot, ItemStack att);   // null removes
    public static bool CanAttach(ItemStack gun, ItemStack att, out string reasonLangKey);
    public static string CacheKey(ItemStack gun); // e.g. "acog|suppressor||foregrip" for mesh caching
}
```
`FirearmStats.Compute` order: base → attachment multipliers → `ArsenalConfig` global multipliers and per-gun overrides. Removing an extended mag clamps `ma:ammo` to the new magSize and returns the extra rounds to the player (gunsmith handles that).

## 4. Mechanics detail (CORE agent)

**Input:** LMB = fire, RMB (hold) = ADS. Hotkeys registered via `capi.Input.RegisterHotKey` (rebindable): `modernarsenal-reload` default **R** (reload, or clear a jam), `modernarsenal-firemode` default **B**. Check API_NOTES for conflicts with default VS bindings; if a key is taken, pick a free one and document it. Suppress vanilla attack/interact while a gun is held (`handling = EnumHandHandling.PreventDefault*`). Guns must not break blocks or melee.

**Authority:** the client handles input timing, recoil camera, ADS FOV/view model and its own effects (so firing feels instant). For each shot the client sends `FirePacket { origin, direction(s) after spread, clientShotIndex, timestamp }` to the server. The server validates: holding the gun, not jammed, has ammo, fire-rate limit (allow ~15% tolerance), origin within ~1.5 blocks of the player's eye position. It then raytraces (blocks + entities, ignoring the shooter), applies damage via `entity.ReceiveDamage(new DamageSource{ Source=EnumDamageSource.Player/Entity, SourceEntity=player, CauseEntity=player, Type=EnumDamageType.PiercingAttack }, dmg)` so PvP rules apply, decrements ammo, damages durability by 1, rolls a jam, triggers noise aggro, and broadcasts `ShotFxPacket { shooterId, origin, hitPos, hitType(entity/block/none), suppressed }` to the other clients in range. Shot direction spread is computed on the client and sent; the server clamps it to within the gun's max cone.

**Headshots:** a hit counts as a headshot if the hit point is in the top ~20% of the entity's selection box height, or within 0.3 blocks of `entity.Pos.Y + EyeHeight`. Damage × `headshotMult` (config toggle). The client shows a distinct hitmarker, sent back via `HitConfirmPacket`.

**Jamming:** `chance = 0.002 * (1/reliability) + 0.06 * (1 - dur/maxDur)^2`. A jam blocks firing and plays the jam sound. Pressing R clears it (1.0s, unjam sound). A gun at 0 durability is not destroyed: it becomes "broken" and can't fire until repaired at the bench.

**Noise:** after a shot, the server finds hostile creature entities within the effective `noiseRadius` and makes them target and pursue the shooter, using the best available AI API (see API_NOTES). Make it cheap: no more than one aggro sweep per gun per 0.5s.

**Effects:** muzzle flash (a short-lived bright particle burst plus a dynamic light if the API allows), a tracer (a fast thin line of particles or a quad renderer from muzzle to hit, every shot), impact particles tinted by block colour, flesh hits with red particles, shell casings ejected as small particles. Sounds: fire sound at the muzzle (range by category: pistol 48, rifle 96, sniper 128, launcher 96; suppressed 16), dry-fire when empty, reload sound at reload start, cycle sound for pump/bolt. VS supports random variants via the numbered files (see API_NOTES for the wildcard convention).

**ADS:** RMB held → lerp over `adsTime`. The FOV goes from the player's setting to `fov / adsZoom`, and the original FOV is always restored on release, slot change, death and dispose. Spread uses adsSpread. Walk speed × `adsMoveSpeedMult` (through entity stats, applied on both sides; the client tells the server its ADS state). The view model lerps to a centred "sight" pose (adjust renderinfo transform in `OnBeforeRender`). Scope overlay: draw a fullscreen texture `modernarsenal:textures/gui/scope-overlay.png` and hide the gun model while ADS is above 90%. The mouse sensitivity drops in proportion to the zoom while ADS, if feasible.

**Recoil:** per shot, add camera pitch up `recoilPitch` and random yaw ±`recoilYaw`. Recover 60% over 0.3s after you stop firing. The view model kicks back procedurally.

**Reload/unjam/cycle visuals:** procedural view-model offsets (dip and tilt), no skeletal animation needed. Third person uses vanilla held animations (pick suitable ones from API_NOTES; two-handed long guns should look aimed).

**HUD (client):** bottom-right ammo panel `24 / 90  AUTO` (shows `JAMMED`/`BROKEN` in red), a hitmarker flash at the crosshair (white normal, red headshot, 0.15s) and the scope overlay. Lang keys in `docs/lang-keys-firearms.json`.

**Tooltip (`GetHeldItemInfo`):** caliber, damage, rpm, mag, modes, effective stats with attachments, installed attachments, durability.

## 5. Explosives (EXPLOSIVES agent)

- `MAEntityRocket`: launched by the RPG (the core calls `ExplosivesApi.LaunchRocket(IServerPlayer/EntityAgent shooter, Vec3d origin, Vec3d dir, float speed)`, a static the explosives agent implements in `Explosives/ExplosivesApi.cs`; the scaffold creates a stub with this signature). It flies with a smoke trail and a slight drop, and explodes on any block or entity collision or after 6s. Direct hit 40 dmg to the struck entity, then the blast.
- `MAItemGrenade` (`grenade-frag`, `grenade-flash`): hold RMB to pull the pin and cook (the fuse starts at pin pull: frag 3.5s, flash 1.8s, and it explodes in hand if cooked too long), release to throw (power scales with hold time, up to 0.5s). Pin and throw sounds. `MAEntityGrenade` bounces with friction, makes a bounce sound, and rests. Frag: blast injure radius 5, 30 dmg at the centre with falloff, needs line of sight per entity, destruction radius 2 only if the config allows. Flash: no damage. Players within 14 blocks with line of sight get a white overlay; intensity depends on distance and how directly they face it (dot product), lasting up to 4s and fading, with a ringing sound and muffled other sounds if feasible. Mobs within 8 blocks are stunned (AI paused / movement stopped) for 3s if feasible.
- Shared `Explosion.Do(world, pos, injureRadius, centerDamage, destructionRadius, sourceEntity)`. Use the vanilla explosion API for particles/sound/block damage where possible (EntityBlast type when block damage is off). Damage goes through `ReceiveDamage` with `EnumDamageType.Explosion` and the source player (PvP rules apply).
- Explosion sound `modernarsenal:sounds/explosive/explosion*` (variants), flashbang `modernarsenal:sounds/explosive/flashbang`, ringing `modernarsenal:sounds/explosive/tinnitus`.

## 6. Gunsmith (GUNSMITH agent)

- `MABlockGunsmithBench` + `MABEGunsmithBench`: a horizontally oriented block (variants north/east/south/west). Right-click opens the GUI (`GuiDialogBlockEntity`). The inventory has a **gun slot** plus 4 attachment slots (optic, muzzle, magazine, underbarrel) and a **repair kit slot**.
- The GUI shows the gun's name, effective stats (FirearmStats; base → current, with arrows for better/worse), slot icons (`modernarsenal:textures/gui/slot-<slot>.png`), and disables slots the gun doesn't have.
- Putting an attachment into a slot installs it on the gun stack (`AttachmentUtil.SetAttachment`). Taking it out removes it. The attachment slots mirror the gun's `ma:attach` tree, and when the gun is removed the gun keeps its attachments. Only compatible attachments are accepted (the slot's CanHold checks `CanAttach`).
- Repair: with a gun and a `gunkit` present, a "Repair" button restores 50% max durability per use, consumes one gunkit durability use (gunkit durability 4), clears jammed/broken, and plays a sound.
- The inventory syncs and persists via the BE's ToTreeAttributes/FromTreeAttributes. When the block breaks it drops its contents.
- **Composite rendering:** `Gunsmith/AttachmentRenderer.cs` exposes `static void ApplyToRender(ICoreClientAPI capi, ItemStack gun, EnumItemRenderTarget target, ref ItemRenderInfo renderinfo)`. The core's `MAItemFirearm.OnBeforeRender` calls it first. When the gun has attachments, it builds (and caches by `item.Code + AttachmentUtil.CacheKey`) a mesh made of the gun shape plus each attachment shape translated to the mount point from `config/mountpoints/<gunid>.json`, uploads it, and sets `renderinfo.ModelRef`. Dispose the cache on shutdown. If a mount point is missing, skip that attachment visual. The laser beam is drawn by the core (it's a dynamic line), not the mesh.
- `MAItemGunKit`, `MAItemAttachment`: tooltips.

## 7. Assets

### Models (MODEL agents) — VS shape JSON (`textureWidth/Height`, `elements` with `from/to/rotationOrigin/faces`), cuboids only
- Scale: **model at 32 units = 1 m** (2× VS's 16 units/block) for detail, then shrink in transforms. An M4A1 (≈0.84 m) is ≈27 units long. Keep proportions true to the real gun. Axis convention (all models): **muzzle toward +X**, up +Y, the gun's centreline at z=8. Grip/handle around x≈8–12 from the stock end so it sits in the hand.
- Each gun is recognisable by silhouette: magazine shape (curved AK mag vs straight STANAG), carry handles, rails, stock shape, shrouds, etc. Aim for **30–80 elements** per gun. Name elements meaningfully (`barrel`, `mag`, `stock`, `rail`...).
- Materials come from the shared texture palette (§7 Textures) as shape texture keys, e.g. `"textures": { "gunmetal": "modernarsenal:item/gun/mat/gunmetal", "polymer": "modernarsenal:item/gun/mat/polymer-black" }`. All palette textures are 32×32 seamless tiles, so any UV sub-rect is fine. Set `textureWidth/Height` 32 and use UVs within 0–32 sized to each face (keeping texel density consistent).
- Per gun write `assets/modernarsenal/config/mountpoints/<gunid>.json`:
```json
{ "muzzle": [x,y,z], "eject": [x,y,z],
  "optic": [x,y,z], "muzzleAttach": [x,y,z], "underbarrel": [x,y,z], "magazine": [x,y,z],
  "transforms": { "fpHandTransform": {...}, "tpHandTransform": {...}, "guiTransform": {...}, "groundTransform": {...} } }
```
  Coordinates are in shape units in the gun's model space. Attachment models are authored so their own **mount origin is (0,0,0)**: optic bottom-centre, muzzle attachment rear-centre, underbarrel top-centre. Transforms use the VS ModelTransform JSON format (`translation`, `rotation`, `origin`, `scale`). Base the values on vanilla items in API_NOTES (e.g. the crossbow/bow/spear) and note that the in-game `.tfedit` command can tune them.
- Shape paths: `shapes/item/gun/<id>.json`, `shapes/item/attachment/<name>.json` (reddot, acog, scope, suppressor, extmag(*generic box mag addon*), foregrip, laser), `shapes/item/ammo/<caliber>.json` (a small cartridge cluster or box), `shapes/item/grenade/frag.json`, `shapes/item/grenade/flash.json`, `shapes/entity/rocket.json`, `shapes/item/gunpart/<part>.json`, `shapes/item/gunkit.json`, `shapes/block/gunsmithbench.json` (at 16 units = 1 block, a workbench with a vise and tools), `shapes/item/casing/<caliber>.json` (a loose pile of spent cases; `12ga` = fired hulls) and `shapes/item/handloading/{primer,primingcompound,reloadingpress,bulletmould}.json` (handloading, 0.4). For the RPG, the rocket warhead is visible in the launcher model as a separate element group named `warhead` (it's hidden when empty if feasible).

### Textures (TEXTURE agent) — Node script `tools/texgen/` writes PNGs (pure Node, using zlib for PNG encoding; no npm deps unless unavoidable)
Palette `textures/item/gun/mat/*.png` 32×32 seamless, subtle noise/wear (no hard seams), VS-style (slightly painterly, not photoreal):
`gunmetal, blued-steel, steel-worn, parkerized, chrome, polymer-black, polymer-tan, polymer-olive, wood-walnut, wood-light, brass, copper, lead, rubber-grip (stippled), glass-lens (blue-tinted, semi-transparent alpha), glass-red (reddot emitter), rpg-olive, warhead-olive, shell-red (12ga hull), cardboard, leather, aluminum, rail (picatinny ridges pattern), knurled (checkered), black-paint, orange-tip`.
Plus: `textures/gui/scope-overlay.png` (1024×1024: black with a transparent circle about 85% of the height, a thin black crosshair with mil-dots, soft vignette edge), `textures/gui/hitmarker.png` (64×64 white X with alpha), `textures/gui/slot-{optic,muzzle,magazine,underbarrel,gun,kit}.png` (32×32 faint white glyph silhouettes on transparent), `textures/block/gunsmithbench/*.png` (bench top wood, metal vise, side), the item ammo/box textures if needed, `ModernArsenal/modicon.png` (128×128 stylised rifle silhouette).

### Sounds (SOUND agent) — Node DSP → 44.1 kHz mono 16-bit WAV → `ffmpeg -c:a libvorbis -q:a 5` → `.ogg`. **Mono** (VS positional audio). Normalise to about -1 dBFS peak, with short fades so nothing clicks.
`sounds/weapon/`: `<id>-fire1..3` for each of the 14 guns (pistol: sharp crack; smg: fast tight pop; rifles: crack + boom body; AK lower/heavier; shotgun: big boom; sniper: very loud long tail; Barrett: huge; M249 like a rifle; rpg7-fire: whoosh + thump), `suppressed-pistol1..2`, `suppressed-rifle1..2`, `dryfire`, `reload-pistol`, `reload-smg`, `reload-rifle`, `reload-lmg` (box mag + belt rattle), `reload-sniper`, `reload-rpg`, `shell-insert1..2`, `pump`, `bolt-cycle`, `firemode`, `jam`, `unjam`, `casing1..3` (brass tinkle), `hitmarker`, `impact-flesh1..2`.
`sounds/explosive/`: `explosion1..3`, `flashbang`, `tinnitus` (3s high sine ringing with fade), `pin`, `bounce1..2`, `rocket-loop` (looping hiss), `grenade-throw`.
`sounds/block/`: `bench-attach`, `bench-repair`.
Write `docs/SOUNDS.md` listing every file, its purpose, and how to replace it.

## 8. Crafting (DATA agent; vanilla item codes verified in API_NOTES)
- Gunpowder: use vanilla blasting powder if it exists (check API_NOTES), otherwise add `gunpowder` (grid: saltpeter + sulfur + charcoal → 4).
- Parts (`itemtypes/gunpart.json`, variants): `gunpart-{barrelshort,barrellong,barrelheavy,receiversmall,receiverlarge,mechanism}-{iron,steel}` from **smithing recipes** on the anvil (design sensible voxel patterns, using vanilla smithing recipe format from API_NOTES; bits/ingots per vanilla convention). barrelheavy is steel only. Plus `gunpart-stock` (grid: planks + knife/saw tool per vanilla convention), `gunpart-grip` (wood + leather), `gunpart-launchtube` (steel smithing), `gunpart-lens` (glass + quartz grid).
- Guns: grid recipes assembling parts. Iron tier: M1911, M9, MP5, UMP45, R870, AK-47. Steel tier: Desert Eagle, SPAS-12, M4A1, SCAR-H, snipers, LMG, RPG. Iron-tier recipes take `gunpart-<part>-*` with `allowedVariants [iron, steel]`, so steel parts also work there. The Barrett needs two large receivers (`HHS,NRG,RM_`). The grip is `PL,PT` (planks, leather, flax twine). Every recipe must be unique (no two guns with identical ingredient patterns). Use shaped recipes that roughly resemble the gun's layout.
- Ammo (grid, shapeless): brass or copper ingot + lead + powder → batch. Yields (0.2.0): 9mm 30, 45acp 24, 50ae 12, 556 24, 762x39 20, 762x51 16, 12ga 12 (with flax twine), 50bmg 5, rocket 1 (steel ingot + 4 powder + iron). Casings: copper or brass for 9mm, .45, .50 AE, 7.62x39 and 12ga; brass only for 5.56, 7.62x51 and .50 BMG. Frag grenades (x2) cost 2 blasting powder. There's a config `ammoYieldMult`, but recipes are static JSON, so the yield multiplier is applied in code (core: `GridRecipe` output scaling isn't needed; just document it as unused if impractical).
- Attachments: grid recipes (optics need `gunpart-lens`, suppressor steel, extmag iron + spring/mechanism, foregrip wood, laser lens + redstone-equivalent? → use copper + glass). Gunsmith bench: planks + iron ingots + vanilla anvil? (no, too expensive) → planks + iron + hammer per vanilla tool-in-recipe convention. Gunkit: linen/cloth + fat/oil? + iron (check codes), durability 4.
- Handloading (0.4, `tools/datagen/gen-handloading.js`): spent cases `casing-<caliber>` / `hull-12ga` come from shots (server casing recovery, see section 9) and ruin loot. Reload recipes (grid, `recipes/grid/handloading/reload-*`): N cases + one primer per round + blasting powder + lead ingot(s) (+ flax fibres for 12 ga) with the `reloadingpress` and `bulletmould` as tools (1 durability each) give 90 % of N rounds; powder and lead per round stay at 85 % or more of the fresh recipe, so only the casing metal is saved. Primers: copper or brass metal bit + priming compound -> 16; priming compound: cinnabar ore + saltpeter + sulfur powder -> 4 (fallback 2 saltpeter + 2 sulfur + charcoal -> 2). Standard rounds and slugs only.
- Creative tab: all items in a `modernarsenal` creative tab (`creativeinventory: { "general": ["*"], "modernarsenal": ["*"] }`).
- Lang `lang/en.json`: names/descriptions for everything (item-<code>, block-<code>, creative tab `tabname-modernarsenal`), plus the merged keys from `docs/lang-keys-*.json` (integration does the merge if they don't exist yet when you finish).

## 9. Config (`ModConfig/modernarsenal.json`, server-authoritative, synced to clients)
```csharp
public class ArsenalConfig {
  public float GlobalDamageMult = 1f, PlayerDamageMult = 1f /*vs players*/, HeadshotMult = 1f;
  public float PlayerHeadshotMult = 1f;       // extra headshot multiplier vs players (final mult never below 1)
  public List<string> DisabledGuns = new();   // ["barrett","rpg7"]: cannot fire; recipes disabled server side
  public bool EnableHeadshots = true, EnableJamming = true, EnableDurability = true;
  public float DurabilityMult = 1f;          // multiplies max shots before wear-out (applied in damage per shot math)
  public bool NoiseAttractsMobs = true; public float NoiseRadiusMult = 1f;
  public float RecoilMult = 1f, SpreadMult = 1f, ReloadTimeMult = 1f;
  public bool ExplosionsDestroyBlocks = false; public float ExplosionDamageMult = 1f;
  public bool BulletsBreakGlass = true;
  public bool EnableAmmoTypes = true;         // AP / HP / incendiary / slug ammo
  public bool IncendiaryIgnites = true;       // incendiary rounds set the target on fire
  public bool FlashbangAffectsMobs = true;
  public string CasingRecovery = "inventory"; // handloading: "inventory" (bags, then hotbar, else dropped), "ground" (dropped beside the shooter), "off"
  public float CasingRecoveryChance = 0.8f;   // chance per shot that the spent case is recovered (0..1)
  public Dictionary<string, Dictionary<string, float>> GunOverrides = new(); // "m4a1": { "damage": 7, "rpm": 750 }; damage is still scaled by GlobalDamageMult
  public static ArsenalConfig Current;
}
```
Load with `api.LoadModConfig`/`StoreModConfig` on the server (create it if missing), then send it to clients on join via the `modernarsenal-config` channel. The file is re-saved after every successful load, so options added by newer versions appear in existing files with the user's values kept (a file that fails to parse is never overwritten). `/arsenal reloadconfig` (privilege `controlserver`) re-reads it, re-applies the disabled-gun recipes and re-syncs every online player. `GlobalDamageMult` also scales explosion damage (grenade/rocket blast and rocket direct hit); `ExplosionDamageMult` stacks on top for blasts. Rocket numbers (`directDamage`, `blastDamage`, `blastInjureRadius`, `blastDestructionRadius`) live in `entities/rocket.json` attributes.

## 9b. Corrections after API research (these override earlier sections)
- There is no `EnumDamageType.Explosion`. Explosions use `Source = EnumDamageSource.Explosion`, `Type = EnumDamageType.BluntAttack`, `CauseEntity = shooter`.
- Vanilla `CreateExplosion` bypasses PvP (no CauseEntity). We apply all explosion entity damage ourselves and use vanilla only for visuals/sound/block damage (block damage when config allows; otherwise `EntityBlast` with destruction radius 1, injure radius 0, or particles only).
- 500 ms invulnerability frames: bullets set `IgnoreInvFrames = true`. Shotgun pellets are summed into ONE ReceiveDamage per entity per shot.
- Motion units are blocks per 1/60 s. The RPG rocket speed is ≈ **0.53** (32 m/s), and gravity is ~0.37/60 per tick² scaled down ×0.3 for rockets. The data JSON's `launchSpeed: 1.6` must be read as m/s ÷ 60 or fixed. Core passes `speed` in blocks/s to `LaunchRocket`, which converts.
- `fpHandTransform` is obsolete. First and third person both use `tpHandTransform`. View-model ADS/recoil offsets go in `OnBeforeRender` on a **cloned** transform (never mutate the shared item's).
- FOV is `capi.Settings.Int["fieldOfView"]` (persisted!) and sensitivity is `capi.Settings.Int["mouseSensivity"]`. Always restore them (Stop/Cancel/slot change/death/leave world/dispose), and also persist the original value somewhere safe so a crash mid-ADS can be fixed on the next start.
- Walk speed stat is additive: multiplier m → `Stats.Set("walkspeed", code, m - 1f, false)` on BOTH sides.
- Hotkeys R (reload) and B (fire mode) are free; N (cycle ammo type, plain N is free, only Ctrl+N is bound).
- Sounds: a trailing `*` selects a random numbered variant. Item JSON currently lists base names without `*`. Core's sound helper must resolve: if `<path>.ogg` exists use it, else use `<path>*`.
- Creative tab lang key must be `game:tabname-modernarsenal`. The mod-domain `config/creativetabs.json` is ignored (integration fixes it).
- Noise aggro: `entity.Notify("seekEntity", shooter)` after the `AiTaskSeekEntity.IsTargetableEntity` check.
- Item transforms (fix after the first in-game test): GUI icons need a ~180 degree X rotation (VS draws items Y-down), and every transform is now derived from the VS render math by `tools/shapepreview/derive-transforms.js` (emulator: `tools/shapepreview/vsemu.js`), see `docs/reports/transforms-fix.md`. Guns are posed by a code-driven hold animation (`attributes.firearm.holdAnimation`), not by `heldRightReadyAnimation`/`heldTpIdleAnimation`.
- First-person view model (CoD style, after the second in-game test): the local first-person gun is drawn by `Firearms/Client/ViewModel/ViewModelRenderer` (own projection with a fixed view-model FOV, vanilla `fpModeItemShader`), posed and animated by `ViewModelAnimator` from `config/viewmodel.json` (poses, motion, part element lists, keyframed clips with sound events). The vanilla held item is hidden in first person (`ModelRef = null`) and the FP hands through the `hideFpHands` setting (restored on every exit path). Third person and immersive first person are unchanged. Tactical magazine reloads take `tacticalReloadMult` (0.8) x reloadTime on both sides. See `docs/reports/viewmodel.md`.
- Full details: `docs/API_NOTES.md` (read its "top gotchas" first).

## 10. Quality bar
- Compiles with zero errors; warnings minimised. No reflection hacks unless they're unavoidable and documented.
- Multiplayer-safe: never trust the client for damage or ammo, no client-only state that changes gameplay, and protobuf packets.
- Must not spam the logs. Must not crash when an asset is missing (log a warning and fall back).
- Every JSON file must be valid JSON (VS tolerates JSON5 comments but keep it strict).
- Each agent finishes by writing `docs/reports/<agent>.md` (done / deviations / open TODOs / anything other agents need).
