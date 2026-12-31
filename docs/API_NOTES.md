# API_NOTES — Vintage Story 1.22.7 (verified against the shipped DLLs)

Everything here was checked by decompiling `VintagestoryAPI.dll`, `VintagestoryLib.dll`, `VSEssentials.dll`, `VSSurvivalMod.dll`
(ilspycmd 11.2, with references so enums read correctly) and against the vanilla JSON under `G:\Games\Vintagestory\assets`.
The decompiled reference sources cited below (`docs/reference/*.cs`) are a local, git-ignored folder that is never published (the game code is not ours to share): regenerate them with a decompiler if you need them. This file holds only signatures, short usage sketches and notes. Items marked **(unverified in-game)** were derived from code only.

Conventions: `capi` = `ICoreClientAPI`, `sapi` = `ICoreServerAPI`, `world` = `IWorldAccessor`.
Many API members are nullable-annotated in 1.22; the project builds with `Nullable=disable`, so ignore the annotations.

---

## 0. Top gotchas (read this first)

1. **`EnumDamageType.Explosion` does not exist.** Values: `Gravity, Fire, BluntAttack, SlashingAttack, PiercingAttack, Suffocation, Heal, Poison, Hunger, Crushing, Frost, Electricity, Heat, Injury, Acid`.
   Explosions: `Source = EnumDamageSource.Explosion`, `Type = BluntAttack` (vanilla does the same).
2. **PvP is only enforced if `DamageSource.CauseEntity` is the shooting `EntityPlayer`** (`EntityPlayer.ShouldReceiveDamage` checks `CauseEntity is EntityPlayer` + `Server.Config.AllowPvP` + privilege `attackplayers`; `EntityAgent.ShouldReceiveDamage` checks privilege `attackcreatures`). Always set `CauseEntity`. Vanilla `CreateExplosion` damages with **no** CauseEntity, so it ignores PvP — do explosion damage yourself (see §7).
3. **500 ms invulnerability frames.** After a hit with `damage > 0.05` an entity gets activity `"invulnerable"` for 500 ms and further `ReceiveDamage` calls return false. Set `DamageSource.IgnoreInvFrames = true` for bullets/pellets/auto-fire, otherwise only the first pellet/round per 0.5 s lands. Also sum pellets per entity into one `ReceiveDamage` call.
4. **Entity motion units:** `Pos.Motion` is blocks per 1/60 s. 1.0 = 60 blocks/s. Gravity = `0.37/60` per tick² (`GlobalConstants.GravityPerSecond = 0.37f`). DESIGN §3 "1.6 blocks/tick ≈ 32 m/s" is wrong: 32 blocks/s ≈ **0.53** motion; 1.6 would be 96 blocks/s.
5. **`ServerPos`/`SidedPos` are `[Obsolete]`.** Use `entity.Pos` (same object on both sides). Eye position = `entity.Pos.XYZ.Add(entity.LocalEyePos)`. `Pos.Y` vs `Pos.InternalY`: use `InternalY` when building block positions/dimension-aware math.
6. **`fpHandTransform` is obsolete in 1.22** and `EntityControls.UsingHeldItemTransformBefore/After` have **no effect** ("add an animation to the seraph instead"). The first-person hand/gun is the same render path as third person (`EnumItemRenderTarget.HandTp`; `HandFp` is `[Obsolete]`), so `tpHandTransform` drives both. Procedural ADS/recoil view-model offsets must be done in `OnBeforeRender` (clone the transform, see §15).
7. **Hotkeys: R and B are FREE** (plain). Details in §12.
8. **FOV:** there is no public camera FOV API. Vanilla's only lever is the persisted setting `capi.Settings.Int["fieldOfView"]` (degrees, int; a watcher updates the camera immediately). It is written to clientsettings, so restore it on every exit path (§10).
9. **`ServerMain.CreateExplosion` always destroys blocks** (the "no block damage" mode = `EnumBlastType.EntityBlast`, whose resistance is 12x; see §7).
10. **Server-side `SpawnParticles` only accepts `SimpleParticleProperties` / `AdvancedParticleProperties`** (the engine looks the type up in `ClassRegistry.ParticleProviderTypeToClassnameMapping`; custom subclasses throw). Client-side accepts any provider.
11. **Client `PlaySoundAt(..., dualCallByPlayer)` ignores `dualCallByPlayer`** and always plays. Server `PlaySoundAt(..., dualCallByPlayer)` sends to everyone in range **except** that player. Pattern: shooter's client plays locally; server calls with `dualCallByPlayer = shooter`.
12. **Lang keys from a mod without domain are stored as `modernarsenal:key`.** `Lang.Get("tabname-modernarsenal")` resolves to `game:tabname-modernarsenal`, so the creative-tab title must be written as `"game:tabname-modernarsenal": "Modern Arsenal"` in `lang/en.json`. In code use `Lang.Get("modernarsenal:attach-err-slot")`. Item/block names (`item-gun-m4a1`) resolve automatically in the item's own domain.
13. **LMB (attack) base implementations deny continuation**: base `OnHeldAttackStep` returns false and base `OnHeldAttackCancel` returns false. A held-to-fire gun must override Start/Step/Cancel/Stop (Step returns true while the button is held, Cancel returns true).
14. **Server does tick `OnHeldInteractStep`/`OnHeldAttackStep` in real time** (every server tick for a player whose `Controls.HandUse != None`) and replays missed steps (client `UsingCount`) when the Stop/Cancel packet arrives. `OnHeldIdle` is only called while `HandUse == None`.
15. **Animations cannot be added by a mod from item JSON.** Only animation codes registered in `game:entities/humanoid/player.json` work (§17). A mod CAN add player animations with a JSON patch (verified in game, `patches/player-tppose.json`): `add` `/animations/-` on `game:shapes/entity/humanoid/seraph-faceless.json` (keyframes) plus `add` `/client/animations/-` on `game:entities/humanoid/player.json` (metadata, `side: Universal`; `StartAnimation(code)` needs the metadata). Give the `-fp` variant its own shape animation whose code equals the meta code: `PlayerAnimationManager.IsAnimationActive` looks up `code + "-fp"` as an animation key.
16. **GUI item icons are drawn Y-DOWN.** `RenderItemstackToGui` uses an ortho projection with y growing down the screen and only blocks get an extra `RotateX(180)`; an item shape authored with +Y up shows upside down unless its `guiTransform` rotates ~180 degrees about X (vanilla tools use x ≈ -90..-180 / 145..180). The model point `origin` lands at the slot centre; one block of mesh = 25.6 px in a 48 px slot (at GUI scale 1). Verified with the emulator (`tools/shapepreview/vsemu.js`, sources in `docs/reference/render-math/`).
17. **Held-item chain:** `ItemModelMat = PlayerModelMat * AnimModelMatrix(ItemAnchor) * T(origin) * S(scale) * T(ap.pos/16 + translation) * RotateXYZ(ap.rot + rotation) * T(-origin)`. The scale also scales the translation; the seraph RightHand attachment point has rotation (0,-180,0). In first person the player model is rotated so the seraph's front (model -X) faces the camera, pitched about the eye with `heldItemPitchFollow` (default 0.75), drawn with `fpHandsFoV` (75). The hand position therefore depends on the running held animation (default `heldRightReadyAnimation` = `helditemready`, whose FP hand is just off the bottom-right corner).
18. **Vanilla stops held-ready/held-idle animations while LMB or RMB is down** (`EntityPlayer.HandleHandAnimations`: `StartHeldHitAnim` / `StartHeldUseAnim` call `StopHeldReadyAnim` even when the hit/use animation is null). An item whose pose must stay put while clicking (guns) has to return null from `GetHeldReadyAnimation`/`GetHeldTpIdleAnimation` and keep its own animation running from code on both sides (`FirearmServer.SetHoldAnimation`, `FirearmClient.UpdateHoldAnimation`). Such a hold animation must persist: the shape animation's `onAnimationEnd` decides (`axeready`, `helditemready` are `EaseOut`: they fade out after one cycle; `holdinglanternrighthand`, `holdbothhands*`, `spearidle` are `Repeat`).

---

## 1. Mod project

`ModernArsenal/ModernArsenal.csproj` (already created; builds with 0 warnings): `net10.0`, `Nullable=disable`, references with `<Private>false</Private>`:

```xml
<Reference Include="VintagestoryAPI"><HintPath>$(VintageStoryPath)\VintagestoryAPI.dll</HintPath><Private>false</Private></Reference>
<Reference Include="VSSurvivalMod"><HintPath>$(VintageStoryPath)\Mods\VSSurvivalMod.dll</HintPath><Private>false</Private></Reference>
<Reference Include="VSEssentials"><HintPath>$(VintageStoryPath)\Mods\VSEssentials.dll</HintPath><Private>false</Private></Reference>
<!-- plus Lib\protobuf-net.dll, Lib\Newtonsoft.Json.dll, Lib\0Harmony.dll, Lib\cairo-sharp.dll, VintagestoryLib.dll -->
```
`cairo-sharp` is needed for `Cairo.Context` in GUI draw callbacks. `VintagestoryLib` is referenced only so internals can be inspected/used if unavoidable; prefer public APIs.
`EnableDefaultCompileItems=false` + `<Compile Include="src\**\*.cs" />` keeps stray `.cs` out of the build.

`modinfo.json` (zip root or mod folder root):
```json
{ "type": "code", "modid": "modernarsenal", "name": "Modern Arsenal", "version": "0.1.0",
  "authors": ["VS Arsenal"], "description": "...", "side": "Universal",
  "requiredOnClient": true, "requiredOnServer": true, "dependencies": { "game": "1.22.7" } }
```
(`ModInfo` fields: `Type`(Code/Content/Theme) `Name` `ModID` `Version` `NetworkVersion` `Description` `Website` `Authors` `Contributors` `Side` `RequiredOnClient` `RequiredOnServer` `Dependencies` `IconPath` `TextureSize`.) `modicon.png` next to modinfo.json is picked up as the icon.

Packaging: the zip **root is the mod root**: `modinfo.json`, `modicon.png`, `ModernArsenal.dll`, `ModernArsenal.pdb`, `assets/modernarsenal/...`. Assets are loaded from `assets/<domain>/...`. `build.ps1` does this (entry names with `/`). The game picks up `ModSystem` subclasses from any DLL in the zip automatically.
Dev shortcut (not used): an unpacked folder `%APPDATA%\VintagestoryData\Mods\modernarsenal\` with the same layout also loads.

ModSystem (all virtual): `ShouldLoad(EnumAppSide)`, `ExecuteOrder()`, `StartPre(ICoreAPI)`, `Start(ICoreAPI)` (both sides), `AssetsLoaded(api)`, `AssetsFinalize(api)`, `StartClientSide(ICoreClientAPI)`, `StartServerSide(ICoreServerAPI)`, `Dispose()`.
Registration (in `Start`): `api.RegisterItemClass(string, Type)`, `RegisterBlockClass`, `RegisterBlockEntityClass`, `RegisterEntity(string className, Type)`, `RegisterEntityBehaviorClass`, `RegisterCollectibleBehaviorClass`, `RegisterBlockBehaviorClass`, `RegisterBlockEntityBehaviorClass`.
Do **not** change item/block/entity properties from code in `StartServerSide`; use `sapi.Event.AssetsFinalizers` registered in `Start`.

---

## 2. Collectible/Item overrides (`CollectibleObject`)

Signatures (exact):
```csharp
void OnHeldAttackStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandHandling handling)
bool OnHeldAttackStep(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel)   // return true = keep going. Called every 20 ms
void OnHeldAttackStop(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel)
bool OnHeldAttackCancel(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel, EnumItemUseCancelReason cancelReason) // return true = allow cancel
void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, EnumItemUseCancelReason cancelReason)
void OnHeldIdle(ItemSlot slot, EntityAgent byEntity)                                   // per tick, both sides, only while HandUse == None
void OnBeforeRender(ICoreClientAPI capi, ItemStack itemstack, EnumItemRenderTarget target, ref ItemRenderInfo renderinfo)
void OnHeldRenderOrtho(ItemSlot inSlot, IClientPlayer byPlayer)                        // client, active hotbar item only: draw HUD/scope overlay
void OnHeldRenderOpaque / OnHeldRenderOit (same args)
void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)   // tooltip lines
string GetHeldItemName(ItemStack itemStack)
WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
float OnBlockBreaking(IPlayer player, BlockSelection blockSel, ItemSlot itemslot, float remainingResistance, float dt, int counter) // override: return remainingResistance => no mining progress
string GetHeldTpIdleAnimation(ItemSlot activeHotbarSlot, Entity forEntity, EnumHand hand)
string GetHeldReadyAnimation(ItemSlot activeHotbarSlot, Entity forEntity, EnumHand hand)
string GetHeldTpUseAnimation(ItemSlot activeHotbarSlot, Entity forEntity)             // bow returns null to avoid the default "interactstatic"
string GetHeldTpHitAnimation(ItemSlot slot, Entity byEntity)
void OnModifiedInInventorySlot(IWorldAccessor world, ItemSlot slot, ItemStack extractedStack = null)
void OnLoaded(ICoreAPI api) / OnUnloaded(ICoreAPI api)
```
`OnHeldUseStart(...)` is the dispatcher (Attack -> OnHeldAttackStart, Interact -> OnHeldInteractStart); override the specific ones.

**EnumHandHandling**: `NotHandled` (engine default: swing + break blocks/hit entities; Step/Stop NOT called; server not told), `Handled` (default anim, server notified, Step/Stop called), `PreventDefaultAnimation` (no FP anim but still breaks/hits), `PreventDefaultAction` (FP anim, no break/hit), `PreventDefault` (nothing default: no anim, no block break, no entity hit). **Guns use `PreventDefault`.** Start is sent to the server only if handling != NotHandled; the server then runs Start/Step/Stop/Cancel for that player too (so `OnHeld*` runs on BOTH sides — branch on `byEntity.World.Side`).

**Input lifecycle** (verified in `SystemMouseInWorldInteractions` / `ServerSystemInventory`):
- Release of the mouse: `...Cancel(reason = ReleasedMouse)`; if it returns true, `HandUse = None` and `...Stop` is called right after. Other reasons (`Dropped, ChangeSlot, MovedAway, Death, Destroyed, OpenedGui`) call **Cancel only** (no Stop). Do ADS/FOV/walkspeed cleanup idempotently in BOTH Cancel and Stop.
- Server: each server tick calls `Step` while `HandUse != None` and, on Stop/Cancel packet, replays missing steps up to the client's `UsingCount` (secondsPassed advances 0.02 per step).
- While `HandUse == Attack/Interact`, `OnHeldIdle` is not called; run recoil recovery / bloom decay from a `capi.Event.RegisterGameTickListener` instead.
- `EntityControls`: `LeftMouseDown`, `RightMouseDown`, `Sprint`, `Sneak`, `Jump`, `Forward/Backward/Left/Right`, `TriesToMove`, `HandUse`, `UsingBeginMS`, `UsingCount`.
- Server also calls `OnBlockBreaking` while `LeftMouseDown` and a block is selected — override it to return `remainingResistance` so guns never mine.

**Active slot change (client):** `capi.Event.BeforeActiveSlotChanged` (`Func<ActiveSlotChangeEventArgs, EnumHandling>`) / `capi.Event.AfterActiveSlotChanged` (`Action<ActiveSlotChangeEventArgs>`; fields `FromSlot`, `ToSlot`). Server: `sapi.Event.AfterActiveSlotChanged += (IServerPlayer p, ActiveSlotChangeEventArgs a) => ...`. Most robust: a 100 ms client tick listener that checks `capi.World.Player.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible is MAItemFirearm` and tears down ADS/FOV/walkspeed if not.

**Stack state sync:** server mutates `slot.Itemstack.Attributes`, then `slot.MarkDirty()` (active hotbar slot is broadcast to others). Client-only visual state goes into `stack.TempAttributes` (never synced; vanilla bow uses `renderVariant`). Client edits of `Attributes` are overwritten by the next server sync.

Other: `heldItemPitchFollow: 1` (item `attributes`) makes the held model follow camera pitch (used by bow/spear) — set it on guns. `CollectibleObject.Attributes` is a `JsonObject` (item JSON `attributes`); `ItemStack.ItemAttributes` is the same.

---

## 3. Networking (protobuf-net)

```csharp
// both sides, in ModSystem.Start / module Start:
api.Network.RegisterChannel("modernarsenal-fire").RegisterMessageType<FirePacket>().RegisterMessageType<ShotFxPacket>();
// server:
IServerNetworkChannel ch = sapi.Network.GetChannel("modernarsenal-fire");
ch.SetMessageHandler<FirePacket>((IServerPlayer from, FirePacket p) => { ... });   // delegate NetworkClientMessageHandler<T>(IServerPlayer fromPlayer, T packet)
ch.SendPacket(msg, player1, player2);                       // to specific players
ch.BroadcastPacket(msg, exceptPlayers /*params IServerPlayer[]*/);  // to everyone except
// client:
IClientNetworkChannel cch = capi.Network.GetChannel("modernarsenal-fire");
cch.SetMessageHandler<ShotFxPacket>(p => { ... });          // delegate NetworkServerMessageHandler<T>(T packet)
cch.SendPacket(new FirePacket{...});
```
- Message classes: `[ProtoContract] public class X { [ProtoMember(1)] public float A; ... }`, public parameterless ctor, fields or properties with explicit `ProtoMember` numbers (use `using ProtoBuf;` from `Lib\protobuf-net.dll`). `Vec3d` is not a proto type: send three doubles/floats. Nested classes need `[ProtoContract]` too. Arrays/Lists of primitives OK.
- Register the same message types on both sides (order irrelevant for typed handlers). `RegisterChannel`+`RegisterMessageType` belong in `Start` (both sides); `SetMessageHandler` in `StartServerSide/StartClientSide`.
- Channel send before join completes: send on `sapi.Event.PlayerNowPlaying` (used by ArsenalConfig). `IClientNetworkChannel.Connected` / `capi.Network.GetChannelState(name)` exist.
- Also available: `sapi.Network.SendBlockEntityPacket(IServerPlayer, BlockPos, int packetId, byte[] data = null)`, generic `SendBlockEntityPacket<T>(player, pos, id, T data)`, `BroadcastBlockEntityPacket(pos, id, data, params IServerPlayer[] skip)`; client `capi.Network.SendBlockEntityPacket(BlockPos pos, int packetId, byte[] data = null)` and `SendBlockEntityPacket<T>(BlockPos, int, T)`. BE side: `OnReceivedClientPacket(IPlayer, int packetId, byte[] data)`, `OnReceivedServerPacket(int packetId, byte[] data)`. Ids < 1000 are reserved for the inventory (`InvNetworkUtil`), 1000/1001 = open/close inventory, 5000/5001 = vanilla container; use >= 2000 for custom ones.
- Serialise payloads with `SerializerUtil.Serialize(obj)` / `Deserialize<T>(bytes)` (`Vintagestory.API.Util`).
- Timers: `api.Event.RegisterGameTickListener(Action<float> dt, int ms, int initialDelayOffsetMs = 0)` returns id (`UnregisterGameTickListener(id)`), `RegisterCallback(Action<float>, int ms)`, `EnqueueMainThreadTask(Action, string code)`.
- `world.ElapsedMilliseconds` = shared game clock (use for rate limits). `world.Rand` = shared `Random`.

---

## 4. Raytracing, eye position, look direction

```csharp
BlockSelection bsel = null; EntitySelection esel = null;
world.RayTraceForSelection(Vec3d fromPos, Vec3d toPos, ref bsel, ref esel, BlockFilter bfilter = null, EntityFilter efilter = null);
world.RayTraceForSelection(Vec3d fromPos, float pitch, float yaw, float range, ref bsel, ref esel, bfilter, efilter);
world.RayTraceForSelection(Ray ray, ref bsel, ref esel, bfilter, efilter);   // Ray.FromPositions(a,b) / Ray.FromAngles(origin,pitch,yaw,range)
world.RayTraceForSelection(IPlayer player, ref bsel, ref esel, bfilter, efilter);   // player eye + PickingRange
delegate bool BlockFilter(BlockPos pos, Block block);   // return TRUE to INCLUDE the block, false = ray passes through
delegate bool EntityFilter(Entity entity);              // true = include
```
Semantics verified in `GameMain.RayTraceForSelection`:
- At most **one** of `bsel`/`esel` is non-null: the nearer one (if an entity is nearer than the block hit, `bsel` is nulled; if the block is nearer, `esel` stays null).
- Blocks are tested against **selection boxes**, not collision boxes: grass/flowers/ladders etc. catch the ray unless filtered. Recommended filter: `(pos, block) => (block.GetCollisionBoxes(world.BlockAccessor, pos)?.Length ?? 0) > 0` (liquids/plants pass; `BulletsBreakGlass` logic can hook here).
- `bsel.HitPosition` is relative to the block (use `bsel.FullPosition` for world pos, `bsel.Position`, `bsel.Face`, `bsel.Block`). `esel.HitPosition` is **relative to `entity.Pos.XYZ`** (hit - entity position), `esel.Position` = entity pos, `esel.SelectionBoxIndex`, `esel.Entity`.
- The entity list is `GetEntitiesAround(origin, length, length)` (a cube of chunks) — expensive for `range` >= 150. For shotguns (8 pellets) / penetration, raytrace the **blocks once** (`efilter = e => false`) to get the max distance, then do entity tests against that shortened range; to find entities beyond a hit (penetration) re-trace from just past the hit with an `efilter` that excludes already-hit entity ids.
- Always pass `efilter = e => e.EntityId != shooter.EntityId` (and usually `e.IsInteractable`... only if wanted). Dead entities are still selectable; check `e.Alive`.
- Entity box test: `entity.IntersectsRay(Ray, AABBIntersectionTest, out double distSq, ref int boxIndex)` is public virtual if you need a custom test; entity boxes: `entity.SelectionBox` (Cuboidf relative to `entity.Pos`), `entity.CollisionBox`.

Eye & look (both sides identical): 
```csharp
Vec3d eye = byEntity.Pos.XYZ.Add(byEntity.LocalEyePos);          // LocalEyePos.Y = Properties.EyeHeight
Vec3d dir = Vec3d.Zero.AheadCopy(1.0, byEntity.Pos.Pitch, byEntity.Pos.Yaw); // = (-cos(p)*sin(y), sin(p), -cos(p)*cos(y)); pitch == PI looks level
// or: EntityPos.GetViewVector(float pitch, float yaw) (static)
```
Client: `capi.World.Player.Entity.Pos` is the camera orientation (`Pos.Yaw/Pitch` updated by mouse). Pitch convention: **level = PI (3.14159); smaller = looking UP; clamp [1.5858, 4.6974]**. Server: the player's `Pos` is updated from client position packets, so it can lag the client's aim by a tick or two → hence the client sends origin+direction and the server validates/clamps (DESIGN §4).
Sneaking/sitting lowers `LocalEyePos`; server and client agree because it is replicated.

Other helpers: `world.GetEntitiesAround(Vec3d, float hor, float vert, ActionConsumable<Entity> matches)`, `world.GetNearestEntity(...)`, `world.GetPlayersAround(...)`, `world.GetEntityById(long)`, `world.PlayerByUid(string)`, `world.AllOnlinePlayers`.

---

## 5. Damage

```csharp
public class DamageSource {
  EnumDamageSource Source;     // Block, Player, Fall, Drown, Revive, Void, Suicide, Internal, Entity, Explosion, Machine, Unknown, Weather, Bleed
  EnumDamageType Type;
  Vec3d HitPosition;           // optional, relative to target
  Entity SourceEntity;         // the thing dealing damage (projectile / shooter); used for knockback direction
  Entity CauseEntity;          // the responsible shooter (PvP + attackcreatures privilege + AI retaliation use this)
  Block SourceBlock; Vec3d SourcePos;   // knockback origin if SourceEntity == null
  int DamageTier;              // armor: tier above armor ProtectionTier loses protection (ModSystemWearableStats). Arrows ~0-2; bullets: use 3+
  float KnockbackStrength = 1f; float YDirKnockbackDiv = 1f;
  bool IgnoreInvFrames;        // see gotcha 3
  TimeSpan Duration; int TicksPerDuration; EnumDamageOverTimeEffectType ...  // DoT
}
bool Entity.ReceiveDamage(DamageSource src, float damage);   // returns true if damage applied
bool Entity.ShouldReceiveDamage(DamageSource src, float damage);   // public; filter candidates with this
```
Bullet recipe: `new DamageSource { Source = EnumDamageSource.Player, SourceEntity = shooter, CauseEntity = shooter, Type = EnumDamageType.PiercingAttack, DamageTier = 3, KnockbackStrength = 0.3f, IgnoreInvFrames = true }` (Source = Entity if the shooter is not a player).
`ReceiveDamage` chain: i-frame check -> `ShouldReceiveDamage` (creative/spectator immune, PvP, privilege) -> each `EntityBehavior.OnEntityReceiveDamage(src, ref damage)` (armor in `ModSystemWearableStats` subtracts/reduces here; `EntityBehaviorHealth` subtracts HP, calls `entity.Die(..., src)` at 0; `EntityBehaviorTaskAI` forwards to AI tasks so creatures **retaliate against `CauseEntity`**) -> knockback derived from `GetSourcePosition()`.
Health access: `entity.GetBehavior<EntityBehaviorHealth>()` -> `Health`, `MaxHealth`, `BaseMaxHealth` (watched attrs `health`). Death event `entity.Die(EnumDespawnReason, DamageSource)`.

**Headshot:** `entity.SelectionBox` is relative to `entity.Pos` (`Y1..Y2`, `YSize`). With `esel.HitPosition` (relative):
```csharp
float top = entity.SelectionBox.Y2, h = entity.SelectionBox.YSize;
bool head = esel.HitPosition.Y >= entity.SelectionBox.Y1 + 0.8f * h
         || Math.Abs(esel.HitPosition.Y - entity.LocalEyePos.Y) < 0.3;     // LocalEyePos.Y = EyeHeight (player 1.7; sneaking lowers it)
```
Quadrupeds' eye height is lower than their selection top; the 20 % rule is the fallback. `entity.Properties.EyeHeight` and `entity.Properties.CollisionBoxSize` are available.

---

## 6. Item durability

- `int collectible.GetMaxDurability(ItemStack)` (JSON `durability`), `int GetRemainingDurability(ItemStack)` (= `Attributes["durability"]`, default max), `collectible.SetDurability(ItemStack, int)`.
- `void DamageItem(IWorldAccessor world, Entity byEntity, ItemSlot slot, int amount = 1, bool destroyOnZeroDurability = true)`: subtracts, and at <= 0 either `DestroyItem` (plays break sound, removes stack, may refill hotbar slot) or, with **`destroyOnZeroDurability: false`, clamps to 0 and keeps the item**. Calls `slot.MarkDirty()`.
- Guns: `slot.Itemstack.Collectible.DamageItem(world, shooter, slot, 1, false)`; "broken" = `GetRemainingDurability(stack) <= 0`. `ArsenalConfig.DurabilityMult` -> apply as cost `max(1, round(1/mult))` or probabilistic.
- The tool-bar shows a durability bar automatically when the item JSON has `durability`.
- Repair: `collectible.SetDurability(stack, newValue)` then `slot.MarkDirty()`.

---

## 7. Explosions

```csharp
((IServerWorldAccessor)world).CreateExplosion(BlockPos pos, EnumBlastType blastType, double destructionRadius, double injureRadius, float blockDropChanceMultiplier = 1f, string ignitedByPlayerUid = null);
enum EnumBlastType { OreBlast, RockBlast, EntityBlast }
```
What it does (decompiled `ServerMain.CreateExplosion`): clamps `destructionRadius` to [1,16]; ray-marches cubic-shell vectors with energy `0.8..1.2 * destructionRadius` minus block blast resistance; removes blocks through `Block.OnBlockExploded` (drops by `ExplosionDropChance`); **also damages entities within `injureRadius`** with `Source = Explosion, Type = BluntAttack`, `SourcePos` only (**no CauseEntity -> bypasses PvP, ignores `ignitedByPlayerUid`**), damage = `max(injureRadius / max(0.5, injureRadius - residual), residual)` (not a configurable centre-damage); plays `sounds/effect/{small|medium|large}explosion`, spawns vanilla fire/smoke particles, fires event `onexplosion`.
Blast types: `OreBlast`/`RockBlast` use per-material resistances (rock ~2-3 per block, so radius 3 breaks soft stuff); **`EntityBlast` resistances are 12x** (stone 38.4, soil ~4.8) so with `destructionRadius = 1` (the clamp minimum; energy <= 1.2) it destroys essentially nothing but still runs the entity-damage and effects code.
Recommended for this mod (config `ExplosionsDestroyBlocks` default false):
1. Do the **damage yourself**: `GetEntitiesAround(center, R, R, e => e.ShouldReceiveDamage(src, dmg))`, line-of-sight check with `RayTraceForSelection`, linear falloff, `entity.ReceiveDamage(new DamageSource{ Source=EnumDamageSource.Explosion, Type=EnumDamageType.BluntAttack, SourceEntity=projectileEntity, CauseEntity=shooter, SourcePos=center, KnockbackStrength=... , IgnoreInvFrames=true }, dmg)`.
2. Call `CreateExplosion(pos, blocksAllowed ? EnumBlastType.RockBlast : EnumBlastType.EntityBlast, blocksAllowed ? destrRadius : 1, 0 /*injureRadius = 0 => the engine damages nobody*/, 1f, uid)` for effects/sound/(optional) block damage. With `injureRadius = 0` the engine's own entity damage loop does nothing (`num8 = injureRadius` starts at 0). `EntityBlast` still plays "smallexplosion" (range 24); for custom sound/particles use your own `PlaySoundAt` plus `ExplosionParticles.ExplosionFireParticles` / `ExplosionSmokeParticles` (public in `Vintagestory.API.Common`).
3. Vanilla bomb reference: `docs/reference/BlockEntityBomb.cs` (`CreateExplosion(Pos, BlastType, BlastRadius, InjureRadius, 1f, ignitedByPlayerUid)` after a land-claim check; `Block.Attributes {blastRadius, injureRadius, blastType}`). Block-protection: vanilla checks `world.Claims` / `LandClaim.TestPlayerAccess(player, EnumBlockAccessFlags.BuildOrBreak)` before blasting — do the same when destruction is enabled.
`Block.OnBlockExploded(world, pos, explosionCenter, blastType, ignitedByPlayerUid)` / `GetBlastResistance` are what blocks override.

---

## 8. Particles & muzzle flash

```csharp
var p = new SimpleParticleProperties(minQty, maxQty, int color /*ColorUtil.ToRgba(a,r,g,b)*/, Vec3d minPos, Vec3d maxPos, Vec3f minVel, Vec3f maxVel,
        float lifeLength = 1f, float gravityEffect = 1f, float minSize = 1f, float maxSize = 1f, EnumParticleModel model = Cube /*Quad|Cube*/);
p.VertexFlags = 255;                 // emissive/fullbright (vanilla BlockEntityBomb sparks); 0 = normally lit
p.LightEmission = ColorUtil.ToRgba(255, 255, 200, 100); // light colour of the particle (lightning uses int.MaxValue)
p.SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.05f); p.OpacityEvolve, RedEvolve..., p.WithTerrainCollision, p.ShouldDieInLiquid, p.Bounciness, p.AddPos, p.AddVelocity, p.ColorByBlock/ColorByItem
world.SpawnParticles(p, IPlayer dualCallByPlayer = null);
world.SpawnParticles(float quantity, int color, Vec3d minPos, Vec3d maxPos, Vec3f minVel, Vec3f maxVel, float life, float gravity, float scale = 1f, EnumParticleModel model = Quad, IPlayer dual = null);
world.SpawnCubeParticles(BlockPos blockPos, Vec3d pos, float radius, int quantity, float scale = 1f, IPlayer dual = null, Vec3f velocity = null);   // block-coloured debris
world.SpawnCubeParticles(Vec3d pos, ItemStack item, float radius, int quantity, float scale = 1f, IPlayer dual = null, Vec3f velocity = null);
```
- **Server `SpawnParticles`** serialises the provider and sends it to every playing client that has the chunk loaded (`dualCallByPlayer` is skipped) — no distance limit and only the two stock provider types. **Client `SpawnParticles`** spawns locally. For gunfire effects: shooter client spawns its own; server sends a compact `ShotFxPacket` and other clients spawn from it (cheaper than server particles).
- Tracer ("line"): spawn N small `Quad` particles along origin->hit with `MinVelocity = 0`, `LifeLength = 0.08..0.12`, `VertexFlags = 255`, `SizeEvolve` shrinking, positions via `AddPos` boxes of a few segments (e.g. one `SimpleParticleProperties` per ~2 blocks, `minPos=maxPos=segmentStart`). Alternative: an `IRenderer` at `EnumRenderStage.Opaque/OIT` drawing a `MeshData` quad (`capi.Render.UploadMesh`) — more work; particles are fine.
- Muzzle flash: 4-8 bright `Quad` particles (colour 255,220,120, size 0.3-0.6, life 0.05-0.1, `VertexFlags=255`). **Real dynamic light:** no point-light API exists. The only hook is `entity.LightHsv` (byte[3] hue,sat,val; `EntityPlayer.LightHsv` merges held-item light `Collectible.GetLightHsv` and a base value): set `capi.World.Player.Entity.LightHsv = new byte[]{h,s,v}` for ~60 ms **(unverified in-game, causes light recalculation; treat as optional)**. `LightEmission`/`VertexFlags` on the particles gives the visual glow without it.
- `world.SpawnCubeParticles(blockPos, hitPos, 0.4f, 8, 0.6f)` is the correct impact debris (auto colour from the block). Flesh: `SimpleParticleProperties` with red colour, `Cube`.
- Casings: small gold `Cube` particles with `GravityEffect=1`, `WithTerrainCollision=true`, `Bounciness=0.4`.

---

## 9. Sounds

```csharp
world.PlaySoundAt(AssetLocation location, double x, double y, double z, IPlayer dualCallByPlayer = null, bool randomizePitch = true, float range = 32f, float volume = 1f);
world.PlaySoundAt(AssetLocation location, Entity atEntity, IPlayer dualCallByPlayer = null, bool randomizePitch = true, float range = 32f, float volume = 1f);
world.PlaySoundAt(AssetLocation location, BlockPos pos, double yOffsetFromCenter, IPlayer dual = null, bool randomizePitch = true, float range = 32f, float volume = 1f);
world.PlaySoundAt(AssetLocation location, Entity atEntity, IPlayer dual, float pitch, float range = 32f, float volume = 1f);   // explicit pitch
world.PlaySoundAt(SoundAttributes sound, ...overloads)   // struct {Location, Pitch NatFloat, Volume NatFloat, Type, Range}; JSON-loadable (path, pitch, volume, range, soundType)
world.PlaySoundFor(AssetLocation, IPlayer forPlayer, bool randomizePitch = true, float range = 32f, float volume = 1f);  // only that player
```
- Path: `new AssetLocation("modernarsenal:sounds/weapon/m4a1-fire")` — **with `sounds/` prefix, without `.ogg`**. Files are `assets/modernarsenal/sounds/weapon/*.ogg`, **mono** for positional audio (a stereo file loaded positionally logs a warning).
- **Variants:** a trailing `*` picks a random file whose path starts with the prefix (`GetManyInCategory("sounds", pathBeginsWith)`): `"modernarsenal:sounds/weapon/m4a1-fire*"` plays one of `m4a1-fire1.ogg..3.ogg`. Beware prefix collisions (`reload-rifle*` also matches `reload-rifle-x`). `soundconfig.json` "soundsets" is the alternative. A path that resolves to nothing logs "Audio File not found" and plays nothing.
- `range`: the sound is skipped entirely if the listener is farther than `range` (client `PlaySoundAtInternal`); server fan-out is by `range` as well. Position (0,0,0) is treated as "relative to listener" (don't play at the world origin). `range` also sets the attenuation curve (below).
- **Distance model (v051-loud, decompiled `LoadedSoundNative` in VintagestoryLib 1.22.7):** `AL.DistanceModel(0xD006)` = AL_EXPONENT_DISTANCE_CLAMPED, rolloff = ln(100) / ln(range), reference distance = max(3, sqrt(range) - 2) (unless `SoundParams.ReferenceDistance` is set to something other than its default 3), max distance 9999. Gain = (max(d, ref) / ref)^-rolloff: full volume inside `ref`, then a power-law fall. A larger `range` is therefore louder at EVERY distance beyond `ref`, not only audible further: range 48 -> ref 4.9 blocks, -12 dB at 16, -23.5 dB at 48; range 96 -> ref 7.8, -12.4 dB at 32, -22 dB at 96; range 128 -> ref 9.3, -11.1 dB at 32; range 160 -> ref 10.6, -8.7 dB at 32. At `range` itself a sound is about -20 to -24 dB, then cut.
- **Volume above 1 is clamped:** the `SoundParams.Volume` setter clamps to 0..1 (VintagestoryAPI `SoundParams.cs`) and `ClientMain.PlaySoundAtInternal` does `sparams.Volume *= volume`, so `PlaySoundAt(..., volume: 2f)` plays at 1. AL_GAIN = Volume x category slider / 100 (`LoadedSoundNative.GlobalVolume`); AL_MAX_GAIN is never set, so OpenAL (OpenAL Soft 1.23.0, `Lib/OpenAL32.dll`) clamps the distance-attenuated gain to 1 again (OpenAL 1.1 spec). Loudness headroom can only come from the file itself.
- **Sliders:** `GlobalVolume` picks the slider by `SoundType`: Music -> musicLevel, Weather -> weatherSoundLevel (thunder), Ambient -> ambientSoundLevel, Entity -> entitySoundLevel, everything else -> soundLevel ("Sound level"; `EnumSoundType.Sound` is the default of every `PlaySoundAt` overload and of `SoundAttributes`, so gunshots, creature AI sounds, block and tool sounds all use it). The master slider is the OpenAL listener gain (`AudioOpenAl.MasterSoundLevel`, set by `ScreenManager`). All default to 100; `PlaySoundAt` returns at once when soundLevel is 0. There is no other global gain.
- Multi-channel files: OpenAL Soft does not spatialise stereo buffers (AL_SOURCE_SPATIALIZE_SOFT auto), so they get no distance attenuation; vanilla's `effect/smallexplosion` and `mediumexplosion` are stereo (full level anywhere inside their range). From OpenAL Soft's documented behaviour, not from the decompile. Keep our positional sounds mono.
- Dual-call pattern: the firing client plays its own sound locally (`world.PlaySoundAt(loc, shooter, null, ...)` — `dualCallByPlayer` is ignored client-side); the server plays with `dualCallByPlayer = shooterPlayer` so the shooter doesn't hear it twice.
- Max 250 concurrent client sounds (extras are dropped, with a log line once per second).
- **Looping/controllable sound** (client only, main thread only): 
```csharp
ILoadedSound s = ((IClientWorldAccessor)world).LoadSound(new SoundParams { Location = new AssetLocation("modernarsenal:sounds/explosive/rocket-loop"),
    ShouldLoop = true, Position = new Vec3f(x,y,z), DisposeOnFinish = false, Volume = 0.5f, Range = 32f });   // returns null if the file is missing
s?.Start(); s.SetPosition(x,y,z); s.SetVolume(v); s.FadeOutAndStop(0.3f); s.Stop(); s.Dispose();
```
`ILoadedSound` also has `SetPitch`, `SetLowPassfiltering(0..1)`, `FadeTo/FadeIn/FadeOut`, `IsPlaying`, `HasStopped`. There is no public "muffle all sounds" call (flashbang muffling: lower-pass only your own loaded sounds; skip vanilla ones).
- Entity-bound sounds: `entity.PlayEntitySound(code)`; vanilla `HeldSounds` (`item.heldSounds` JSON) exist but are not needed.

---

## 10. Client camera: FOV, recoil, sensitivity

**FOV zoom** (no other API exists):
```csharp
int baseFov = capi.Settings.Int["fieldOfView"];          // default 70, int degrees
capi.Settings.Int["fieldOfView"] = (int)Math.Round(baseFov / zoom);   // watcher OnFowChanged updates MainCamera.Fov + ZNear + projection immediately
// restore: capi.Settings.Int["fieldOfView"] = baseFov;
```
- It is an `ISettingsClass<int>`: **integer** (coarse at 8x: 70/8 = 9 degrees; use `tan`-based mapping `fov' = 2*atan(tan(fov/2)/zoom)` for correct magnification feel, then round).
- Persisted to `clientsettings.json` on the next settings save -> remember `baseFov` when ADS starts and restore it on **every** exit path (cancel/stop/slot change/death/dispose/`capi.Event.LeaveWorld`). A hard crash while zoomed would leave the shrunken value saved; if you want crash-safety, also write the original value to a small file (`capi.GetOrCreateDataPath("ModData/modernarsenal")`) and restore it at `StartClientSide`.
- First-person arms use a separate FOV (`capi.Settings.Int["fpHandsFoV"]`), so the gun model is not magnified by the zoom.
- `capi.Render.Set3DProjection(float zfar, float fov)` / `Reset3DProjection()` exist but the engine re-applies the setting; not recommended.

**Recoil:** the client owns the camera. In `ClientMain.UpdateCameraYawPitch`: `entity.Pos.Pitch += dy*rotationspeed; mousePitch = entity.Pos.Pitch` and `Pos.Yaw = mouseYaw`. So apply recoil by editing **the player entity pos and the input mirrors together**:
```csharp
var plr = capi.World.Player.Entity;
plr.Pos.Pitch = GameMath.Clamp(plr.Pos.Pitch - kickRad, 1.5857964f, 4.697389f);   // minus = look up
capi.Input.MousePitch = plr.Pos.Pitch;                                           // IInputAPI.MousePitch { get; set; }
capi.Input.MouseYaw  += yawKickRad;  plr.Pos.Yaw = capi.Input.MouseYaw;          // MouseYaw drives Pos.Yaw each frame (mouseYaw -= dx...)
```
`IInputAPI.MouseYaw/MousePitch` are the camera angles in radians (convert from degrees: `deg * GameMath.DEG2RAD`). Smooth the kick over a few frames from a game tick listener (e.g. 40-60 ms) and the recovery (60 % over 0.3 s) the same way. `((IClientWorldAccessor)capi.World).AddCameraShake(float strength)` exists (vanilla uses 0.3 on damage) for the explosion/RPG feel.
**Sensitivity while ADS:** mouse deltas are scaled when received: `MouseDeltaX += args.DeltaX * ClientSettings.MouseSensivity / 100`. The setting key is spelled `"mouseSensivity"`: `capi.Settings.Int["mouseSensivity"] = (int)(base / zoom)` while ADS (restore afterwards; persisted setting, same restore rules as FOV). Alternative without touching settings: handle `capi.Event.MouseMove` is not able to scale deltas. Use the settings approach.

---

## 11. Movement speed (stats)

`entity.Stats.Set(string category, string code, float value, bool persistent = false)` / `.Remove(category, code)` / `.GetBlended(category)`. `"walkspeed"` is **additive**: effective multiplier = `1 + sum(modifiers)` (`WeightedSum` blend) — vanilla snow-shovel uses `Set("walkspeed", "snowshovelingmod", -0.4f, persistent: true)`; armor uses `"wearablemod"`. So ADS multiplier 0.65 = `Set("walkspeed", "maads", -0.35f)`, held mult 0.85 = `-0.15f` with code `"maheld"`.
`EntityPlayer.walkSpeed` is refreshed from `Stats.GetBlended("walkspeed")` every game tick (both sides), so after `Stats.Set` you do not need to touch it (vanilla sets it manually only for immediacy). Player movement is client-authoritative: the **client must have the stat** — `Stats.Set` on the server replicates through `WatchedAttributes["stats"]`, but for instant response also call it client-side. Always `Remove` on stop/cancel/slot change/death. Use `persistent: false` (stats are not saved with the player).

---

## 12. Hotkeys

```csharp
capi.Input.RegisterHotKey(string code, string displayName, GlKeys key, HotkeyType type = HotkeyType.CharacterControls, bool altPressed = false, bool ctrlPressed = false, bool shiftPressed = false);
capi.Input.SetHotKeyHandler(string code, ActionConsumable<KeyCombination> handler);   // handler returns true if consumed
HotKey capi.Input.GetHotKeyByCode(code); bool capi.Input.IsHotKeyPressed(code);
```
`CharacterControls` hotkeys only fire when character control is allowed (no GUI/chat focused). Matching: exact key + exact modifier set first; then a **fallback pass** where a hotkey registered with *no* modifiers also fires when modifiers are held (so R works while sprinting with Ctrl held, unless something is bound to exactly Ctrl+R — nothing is). Display names are shown in Controls settings (`Lang.Get("modernarsenal:hotkey-reload")`). Users can rebind in-game.

**Vanilla default bindings (VintagestoryLib `HotkeyManager.RegisterDefaultHotKeys` + survival/essentials mods):**
primarymouse=LMB, secondarymouse=RMB, middlemouse=MMB(pickblock); walkforward W, walkbackward S, walkleft A, walkright D, sneak LShift, sprint LCtrl, shift LShift, ctrl LCtrl, jump Space, sitdown G; inventorydialog E, characterdialog C, dropitem Q, dropitems Ctrl+Q, toolmodeselect F, fliphandslots X; coordinateshud Ctrl+V, blockinfohud **Ctrl+B**, blockinteractionhelp Ctrl+N; escapemenudialog Esc; togglehud F4; cyclecamera F5; zoomout Minus; zoomin Plus; togglemousecontrol LAlt; beginchat T; beginclientcommand Period; beginservercommand Slash; chatdialog Tab; macroeditor Ctrl+M; fullscreen F11; screenshot F12 / mega Ctrl+F12; hotbarslot1..10 = 1..9,0; hotbarslot11..14 = Ctrl+1..4; creative/dev: decspeed F1, incspeed F2 (+Shift variants), cycleflymodes F3, fly (key 51), rendermetablocks Ctrl+F4, fpsgraph Alt+F3, debugscreen Ctrl+F3, reloadworld Ctrl+F1, reloadshaders Alt+F1, reloadtextures Alt+F2, compactheap Alt+F8, recomposeallguis Alt+F9, cycledialogoutlines Alt+F10, tickprofiler Ctrl+F10, creativesearch Ctrl+F; journal J; handbook H (+ selectionhandbook Ctrl+H), timeswitch Y, worldmaphud F6, minimapposition Ctrl+F6, worldmapdialog M.
**R is free. B (plain) is free** (only Ctrl+B is taken, and the exact-match pass gives Ctrl+B priority, so no conflict). Recommended: reload = `GlKeys.R`, fire mode = `GlKeys.B`. Other free plain keys if needed: V (only Ctrl+V used), N (only Ctrl+N), Z, U, I, O, P, K, L, `GlKeys.Number`s are taken, F7/F8. Punctuation: Period and Slash are the chat command keys; `[ ] \ ; '` and Comma are free (the sound test uses `[ ] \ ; '`, v052-soundtest; Comma was its A / B key until v052-gunfire removed set B, free again).
Hotkey codes (DESIGN): `modernarsenal-reload`, `modernarsenal-firemode`.

---

## 13. HUD / GUI

**HUD element** (see `docs/reference/HudElementCoordinates.cs`, `HudElement.cs`):
```csharp
public class HudAmmo : HudElement {   // HudElement : GuiDialog, DialogType = HUD, never grabs the mouse
  public HudAmmo(ICoreClientAPI capi) : base(capi) { Compose(); }
  void Compose() {
    ElementBounds text = ElementBounds.Fixed(0, 0, 220, 36);
    ElementBounds bg = text.ForkBoundingParent(6, 6, 6, 6);
    ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.RightBottom).WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, -GuiStyle.DialogToScreenPadding - 60);
    SingleComposer = capi.Gui.CreateCompo("maammohud", dlg).AddGameOverlay(bg)
        .AddDynamicText("", CairoFont.WhiteMediumText().WithOrientation(EnumTextOrientation.Right), text, "ammo").Compose();
  }
  public void Set(string s) => SingleComposer.GetDynamicText("ammo").SetNewText(s);   // cheap; only recomposes the text texture when it changed
  public override bool ShouldReceiveKeyboardEvents() => false;
}
// registration: capi.Event.LevelFinalize += () => { hud = new HudAmmo(capi); capi.Gui.RegisterDialog(hud); hud.TryOpen(); };
```
Set text from a 50-100 ms tick listener, not every frame. `GuiDialog.TryOpen()/TryClose()/IsOpened()`. `CairoFont.WhiteSmallText()/WhiteMediumText()/WhiteDetailText()`, `.WithColor(double[])` for red JAMMED. `capi.Gui.Icons`, `GuiStyle.*`.

**Full-screen texture overlay (scope, flash):** easiest = `CollectibleObject.OnHeldRenderOrtho(ItemSlot, IClientPlayer)` of the gun (only called while held), or `capi.Event.RegisterRenderer(IRenderer, EnumRenderStage.Ortho, "name")` (`IRenderer { double RenderOrder; int RenderRange; void OnRenderFrame(float dt, EnumRenderStage stage); IDisposable }`; `UnregisterRenderer`; stages `Before, Opaque, OIT, AfterOIT, ShadowFar.., AfterPostProcessing, AfterBlit, Ortho, AfterFinalComposition, Done`). Draw:
```csharp
LoadedTexture tex = new LoadedTexture(capi);
capi.Render.GetOrLoadTexture(new AssetLocation("modernarsenal:textures/gui/scope-overlay.png"), ref tex);   // path WITH textures/ and .png
int w = capi.Render.FrameWidth, h = capi.Render.FrameHeight;
capi.Render.Render2DTexturePremultipliedAlpha(tex.TextureId, (w - h) / 2f, 0, h, h, 50f);        // square, centred, alpha-blended
capi.Render.RenderRectangle(0, 0, 50, (w - h) / 2f, h, ColorUtil.ToRgba(255,0,0,0));           // black side bars (left); mirror for right
// full white flash: capi.Render.RenderRectangle(0, 0, 50, w, h, ColorUtil.ToRgba((int)(a*255), 255,255,255));
```
Other: `Render2DTexture(int texId, float x, float y, float w, float h, float z = 50f, Vec4f color = null)` (colour = tint/alpha), `Render2DLoadedTexture(LoadedTexture, x, y, z)`, `LoadTexture(IBitmap, ref LoadedTexture)`, `GetOrLoadTexture(name)` returns an int id. Dispose textures you create (`tex.Dispose()`). Pixel coordinates are in unscaled screen pixels (not GUI-scaled); multiply by `RuntimeEnv.GUIScale` for GUI-sized things.

**Block-entity dialog with item slots** (vanilla Quern pattern; see `docs/reference/BlockEntityQuern.cs`, `GuiDialogBlockEntityQuern.cs`, `InventoryQuern.cs`, `BlockEntityOpenableContainer.cs`):
- BE: `class MABEGunsmithBench : BlockEntityOpenableContainer { InventoryBase inventory; public override InventoryBase Inventory => inventory; public override string InventoryClassName => "magunsmith"; ... }`.
  - ctor: `inventory = new InventoryGunsmith(null, null);` ; `Initialize`: `base.Initialize(api); inventory.LateInitialize("magunsmith-" + Pos.X + "/" + Pos.Y + "/" + Pos.Z, api);` (and `inventory.SlotModified += ...`).
  - persist: `FromTreeAttributes(ITreeAttribute tree, IWorldAccessor w)`: `base...; Inventory.FromTreeAttributes(tree.GetTreeAttribute("inventory")); if (Api != null) Inventory.AfterBlocksLoaded(Api.World);` `ToTreeAttributes`: `var t = new TreeAttribute(); Inventory.ToTreeAttributes(t); tree["inventory"] = t;`
  - open: `public override bool OnPlayerRightClick(IPlayer byPlayer, BlockSelection blockSel)` -> on client `toggleInventoryDialogClient(byPlayer, () => dlg = new GuiDialogGunsmith(DialogTitle, Inventory, Pos, capi))` (this also sends packet 1000 so the server opens the inventory); block class calls `be.OnPlayerRightClick` from `OnBlockInteractStart` (return true on both sides).
  - break: `OnBlockBroken`/`DropContents(Vec3d)`: `Inventory.DropAll(pos)` (base `BlockEntityContainer` handles it in `OnBlockBroken`).
- Inventory: subclass `InventoryBase, ISlotProvider`: `Count`, indexer, `slots = GenEmptySlots(n)`, `FromTreeAttributes: slots = SlotsFromTreeAttributes(tree, slots)`, `ToTreeAttributes: SlotsToTreeAttributes(slots, tree)`, `NewSlot(int i)`. Two ctors `(string inventoryID, ICoreAPI api)` and `(string className, string instanceID, ICoreAPI api)`. Optionally `GetSuitability(...)` and `GetAutoPushIntoSlot(BlockFacing, ItemSlot)`.
- **Slot filters:** subclass `ItemSlot` and override `bool CanHold(ItemSlot sourceSlot)`; also override `CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = AutoMerge)` (shift-click/auto-merge uses this; vanilla `ItemSlotInput`, `ItemSlotWatertight`). Put `MaxSlotStackSize = 1` for gun/attachment slots. `slot.BackgroundIcon = "ma-optic"` (drawn faintly when empty), `slot.HexBackgroundColor`, `slot.DrawUnavailable = true` (draws a crossed-out overlay -> "disabled slot"), `slot.MarkDirty()`.
  Server authority: every slot change arrives via `OnReceivedClientPacket` -> `Inventory.InvNetworkUtil.HandleClientPacket` -> `CanHold/CanTake` checks run on the server too; do install/remove side effects in `InventoryBase.SlotModified`/`OnItemSlotModified` **server-side** (guard with `Api.Side == Server`).
  Custom icon for `BackgroundIcon`: `capi.Gui.Icons.CustomIcons["ma-optic"] = capi.Gui.Icons.SvgIconSource(new AssetLocation("modernarsenal:textures/icons/optic.svg"));` (delegate type `IconRendererDelegate(Context ctx, int x, int y, float w, float h, double[] rgba)`; you can also draw a PNG yourself in that delegate). PNG glyphs from the texture agent can be drawn there with Cairo (`ImageSurface`).
- Dialog: `class GuiDialogGunsmith : GuiDialogBlockEntity` (ctor `(string dialogTitle, InventoryBase inventory, BlockPos pos, ICoreClientAPI capi)`; guard `if (!IsDuplicate) { capi.World.Player.InventoryManager.OpenInventory(Inventory); SetupDialog(); }`). Compose:
```csharp
ElementBounds inner = ElementBounds.Fixed(0, 0, 400, 260);
ElementBounds bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding); bg.BothSizing = ElementSizing.FitToChildren; bg.WithChildren(inner);
ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.RightMiddle).WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, 0);
ElementBounds gunSlot = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 30, 1, 1);
SingleComposer = capi.Gui.CreateCompo("magunsmith" + BlockEntityPosition, dlg).AddShadedDialogBG(bg).AddDialogTitleBar(DialogTitle, () => TryClose())
   .BeginChildElements(bg)
     .AddItemSlotGrid(Inventory, DoSendPacket, 1, new[] { 0 }, gunSlot, "gunslot")          // (IInventory, Action<object> sendPacket, int cols, int[] selectiveSlots, ElementBounds, string key)
     .AddItemSlotGrid(Inventory, DoSendPacket, 1, new[] { 1,2,3,4 }, attachBounds, "attslots")
     .AddSmallButton(Lang.Get("modernarsenal:repair"), OnRepairClicked, ElementBounds.Fixed(250, 200, 100, 28), EnumButtonStyle.Normal, "repairbtn") // ActionConsumable: return true
     .AddDynamicText("", CairoFont.WhiteSmallText(), ElementBounds.Fixed(...), "stats")
     .AddDynamicCustomDraw(bounds, OnBgDraw, "draw")                                         // (Cairo.Context ctx, ImageSurface surface, ElementBounds b) for arrows/icons; GetCustomDraw("draw").Redraw()
   .EndChildElements().Compose();
```
  `SingleComposer.GetButton("repairbtn").Enabled = false` to grey a button; `GetDynamicText("stats").SetNewText(...)`; `GetSlotGrid("gunslot")`. Re-compose on `Inventory.SlotModified` via `capi.Event.EnqueueMainThreadTask(SetupDialog, "id")` (quern pattern; remember to `ClearComposers()` first, preserve hovered slot). `OnGuiOpened`: `Inventory.SlotModified += ...`; `OnGuiClosed`: unsubscribe + `SingleComposer.GetSlotGrid("x").OnGuiClosed(capi)`. `DoSendPacket(object p)` = `capi.Network.SendBlockEntityPacket(x,y,z,p)` (already in base). The dialog auto-closes when the player leaves interaction range.
- Button click -> server: `capi.Network.SendBlockEntityPacket(Pos, 2001 /*custom id*/, data)`; BE `OnReceivedClientPacket(IPlayer, int packetId, byte[] data)`: for ids >= 1000 vanilla handles 1000/1001 in `base`; handle your id **after calling `base.OnReceivedClientPacket`** and re-check access (`new CachedAccessPerms(Api.World, Pos, player).IsInteractingPlayerAllowedTo(EnumBlockAccessFlags.Use, true, "x")` is what vanilla uses).

---

## 14. Rendering a composite item mesh (gun + attachment shapes)

Hook: `MAItemFirearm.OnBeforeRender(capi, stack, target, ref renderinfo)` is called **every frame for every render of that stack** (GUI, ground, hand), so cache aggressively. `renderinfo` arrives pre-filled (`ModelRef` = vanilla mesh of the item's shape, `Transform` = the item's gui/ground/tp transform, `TextureSize`...).

```csharp
// cache: Dictionary<string, MultiTextureMeshRef> keyed by item.Code + "|" + AttachmentUtil.CacheKey(stack)
Item gunItem = stack.Item;
capi.Tesselator.TesselateItem(gunItem, out MeshData mesh);                 // gun's own shape + textures (item atlas)
foreach (slot) {
   ItemStack att = AttachmentUtil.GetAttachment(stack, slot, capi.World);  // resolved
   capi.Tesselator.TesselateItem(att.Item, out MeshData attMesh);           // attachment's own shape, its mount origin is (0,0,0)
   attMesh.Translate(mx / 16f, my / 16f, mz / 16f);                        // mount point from config/mountpoints/<gun>.json, SHAPE units / 16 (mesh coords are shape units / 16, origin = shape origin, NOT centred)
   mesh.AddMeshData(attMesh);
}
MultiTextureMeshRef mr = capi.Render.UploadMultiTextureMesh(mesh);
renderinfo.ModelRef = mr;
```
- Tesselator API (`capi.Tesselator`): `TesselateItem(Item, out MeshData)`, `TesselateItem(Item, CompositeShape, out MeshData)`, `TesselateItem(Item, out MeshData, ITexPositionSource)`, `TesselateShape(CollectibleObject textureSourceCollectible, Shape, out MeshData, Vec3f meshRotationDeg = null, int? quantityElements = null, string[] selectiveElements = null)`, `TesselateShape(string typeForLogging, Shape, out MeshData, ITexPositionSource texSource, Vec3f rotation = null, int generalGlowLevel = 0, byte climateColorMapId = 0, byte seasonColorMapId = 0, ...)`, `GetTextureSource(Item item, bool returnNullWhenMissing = false)`. Load a shape: `Shape.TryGet(capi, new AssetLocation("modernarsenal:shapes/item/attachment/reddot.json"))` (**needs `shapes/` prefix and `.json`**), or `capi.TesselatorManager.GetCachedShape(AssetLocation shapeBase)`.
- Texture source for a shape that belongs to a different item: `TesselateShape(attItem, shape, out mesh)` uses that item's `textures` dictionary; or build `new ShapeTextureSource(capi, shape, "name")` (falls back to the shape's own `textures` map; resolves through the **block** atlas `capi.BlockTextureAtlas`) — for items prefer `capi.Tesselator.GetTextureSource(item)` (item atlas). Keep the gun and all attachments in the same atlas (all are items).
- `MeshData`: `Translate(float x, float y, float z)`, `Scale(Vec3f origin, float x, float y, float z)`, `Rotate(Vec3f origin, float rx, float ry, float rz)`, `AddMeshData(MeshData)`, `Clone()`, `CompactBuffers()`. Always `Clone()` before modifying a mesh you didn't create.
- `MultiTextureMeshRef.Dispose()` all cached refs on unload (`OnUnloaded`) / `capi.Event.LeaveWorld`. Vanilla example: `BlockLantern.OnBeforeRender` (dictionary of `MultiTextureMeshRef` by key, built lazily, disposed in `OnUnloaded`), `BlockCrate`/`BlockEntityDisplay` (per-itemstack mesh from `TesselateItem(item, out mesh, this /*ITexPositionSource*/)`).
- Set `renderinfo.CullFaces = false` if faces vanish (shapes are not closed volumes).
- Shapes can exceed 16 units; mesh bounds are not clamped.
- Also available: `capi.Render.GetItemStackRenderInfo(ItemSlot, EnumItemRenderTarget, float dt)`.

---

## 15. View-model transforms (ADS pose, recoil kick)

`ModelTransform` (class): `FastVec3f Translation, Rotation (degrees), Origin (default 0.5,0.5,0.5), ScaleXYZ; bool Rotate; float Scale {set}`, `Clone()`, `EnsureDefaultValues()`, `AsMatrix`, `Clear()`, static `ItemDefaultFp/Tp/Gui/Ground()`. The "unset" sentinel is `-9.9E-05f`; call `EnsureDefaultValues()` before arithmetic. `FastVec3f` is a mutable struct held in public fields so `t.Translation.X += 0.1f` works.
`renderinfo.Transform` **is the item's shared object** for `Gui/Ground/HandTp/HandTpOff` (`GetItemStackRenderInfo` assigns `collectible.GroundTransform` etc. by reference) — mutating it changes every gun forever. Pattern:
```csharp
if (target == EnumItemRenderTarget.HandTp && IsLocalPlayersActiveSlot(renderinfo.InSlot)) {
    renderinfo.Transform = renderinfo.Transform.Clone();             // per-frame allocation is acceptable (tiny); or keep a per-gun scratch ModelTransform and CopyFrom
    renderinfo.Transform.EnsureDefaultValues();
    renderinfo.Transform.Translation.X += adsOffset.X * adsT; ... Rotation.Z += recoilKick;
}
```
- Order applied in the hand renderer: `translate(origin) -> scale -> translate(attachmentPoint/16 + Translation) -> rotate(attachmentRot + Rotation) -> translate(-origin)`; translation is in **block units in the attachment-point frame** (`0.1` = 1.6 shape px). Tuning: the in-game `.tfedit` client command opens the transform editor (`GuiDialogTransformEditor`; edits `Gui/Ground/TpHand/TpOffHand`).
- The hand-held pass is shared by FP (own player) and TP (others). Distinguish: `capi.World.Player.CameraMode == EnumCameraMode.FirstPerson && renderinfo.InSlot == capi.World.Player.InventoryManager.ActiveHotbarSlot` **(unverified in-game)**. Third-person observers see the un-offset transform.
- To hide the gun at full scope ADS: set `renderinfo.Transform.ScaleXYZ` to ~0 or move it out of view for that frame (OnBeforeRender cannot skip rendering; `renderinfo.ModelRef = null` is skipped by `RenderItem` — `if (renderInfo?.ModelRef == null) return;` in `EntityShapeRenderer.RenderItem` -> **setting `ModelRef = null` hides the held item** (verified in code; does not break other targets if guarded by `target == HandTp`)).
- `byEntity.Controls.UsingHeldItemTransformBefore/After` are obsolete/no-ops (gotcha 6). Skeletal FP animations use the seraph shape (§17); the `-fp` variant of each animation code is picked automatically in first person.
- `renderinfo.dt` carries the frame time; `renderinfo.DamageEffect`, `OverlayOpacity`, `AlphaTest`, `NormalShaded` are also writable.

---

## 16. AI: alerting and stunning creatures

Creature AI: behavior `taskai` (`EntityBehaviorTaskAI`) -> `TaskManager` (`AiTaskManager`):
```csharp
var tm = entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager;     // null for non-AI entities
IEnumerable<AiTaskSeekEntity> seeks = tm.GetTasks<AiTaskSeekEntity>();  // also AiTaskSeekEntityR ("seekentity-r"); both registered
tm.GetTask<T>() / GetTask(string id) / AllTasks / ActiveTasksBySlot / IsTaskActive<T>()
tm.ExecuteTask<T>() | ExecuteTask(string id) | ExecuteTask(IAiTask, int slot)   // start a task now
tm.StopTask<T>() | StopTask(string id) | StopTasks()                           // cancel running tasks
tm.OnShouldExecuteTask += (IAiTask t) => bool;     // veto new tasks starting (ActionBoolReturn<IAiTask>)
tm.OnExecuteTask += (IAiTask toExec, IAiTask active) => bool;   // veto ExecuteTask()
```
**Alert/aggro (vanilla's own herd-alarm mechanism):** `entity.Notify("seekEntity", targetEntity)` -> `EntityBehaviorTaskAI.Notify` -> `AiTaskManager.Notify` -> every task's `Notify(key, data)`; `AiTaskSeekEntity`/`AiTaskSeekEntityR` handle key `"seekEntity"` by setting `targetEntity` and, if no higher-priority task is running in that slot, **start executing immediately**. It bypasses `ShouldExecute` (so you must filter targets yourself). Eligibility test that matches the creature's own rules (target codes, tags, world `creatureHostility` setting, game mode, sneaking/`animalSeekingRange` stat) — public: 
```csharp
foreach (var seek in tm.GetTasks<AiTaskSeekEntity>())
   if (seek.IsTargetableEntity(shooter, noiseRadius)) { creature.Notify("seekEntity", shooter); break; }
```
(`AiTaskBaseTargetable.IsTargetableEntity(Entity e, float range)` is public; it does not require line of sight. All vanilla creature JSON uses `"seekentity"` = `AiTaskSeekEntity` (drifter, wolf, bear, ...); the `*-r` variants are registered but unused in vanilla assets and their `IsTargetableEntity` is protected, so ignore them unless another mod uses them.) Cheap sweep: `world.GetEntitiesAround(origin, r, r/2, e => e is EntityAgent && e.Alive)` once per gun per 0.5 s.
Also: damaging a creature with `CauseEntity = player` makes `OnEntityHurt` on its tasks retaliate/flee automatically.
**Stun N seconds:**
```csharp
tm.StopTasks(); agent.Controls.StopAllMovement(); agent.Stats.Set("walkspeed", "mastun", -1f, false);   // walkspeed 0
ActionBoolReturn<IAiTask> veto = t => false; tm.OnShouldExecuteTask += veto;
api.Event.RegisterCallback(dt => { tm.OnShouldExecuteTask -= veto; agent.Stats.Remove("walkspeed", "mastun"); }, 3000);
```
`Notify("seekEntity")` ignores the veto — also don't alert stunned entities (track a stun-until timestamp in `entity.Attributes`/a dictionary). `AiRuntimeConfig.RunAiTasks` (static) pauses all AI.

---

## 17. Held animations (third person) and JSON keys

Item JSON keys (root level, as vanilla): `heldTpIdleAnimation` (3rd-person idle while held), `heldRightReadyAnimation` (applied in FP and TP while held; right hand "ready" pose), `heldTpUseAnimation` (while RMB use/ADS; default `"interactstatic"`), `heldTpHitAnimation` (LMB; default `"breakhand"`), plus `heldLeftReadyAnimation`, `heldLeftTpIdleAnimation`, `heldRightTpIdleAnimation`. Attributes: `heldItemPitchFollow: 1`.
Override in code instead of JSON (like `ItemBow`): `GetHeldTpUseAnimation` -> null to suppress; start/stop your own with `byEntity.AnimManager.StartAnimation("bowaim")` / `StopAnimation("bowaim")` (bow stores aiming state in `byEntity.Attributes` ("aiming")).
**Only animations registered in `game:entities/humanoid/player.json` (`client.animations`) can be used**; each code has `-fp` siblings used automatically in first person. Registered held/aim candidates (with arm weights):
- `holdbothhands` (both arms 100: crate/pot carry pose; used by vanilla for heldRightReadyAnimation/heldTpIdleAnimation on small containers) — best "rifle at the chest" candidate for rifles/SMGs/LMG/shotguns.
- `holdbothhandslarge` (arms 20/12: big block carry; vanilla default `heldTpIdleAnimation` for 187 items) — loose, relaxed two-hand hold.
- `holdunderarm` (right arm 20) — carry under arm (relaxed); acceptable lowered-ready idle.
- `bowaim`, `bowaimlong`, `bowaimrecurve`, `bowaimcrude` (both arms 90 + ItemAnchor 90) — two-handed aim posture with left arm extended: closest to **aiming a long gun**; use while ADS (start in `OnHeldInteractStart`, stop in Cancel/Stop).
- `helditemready`, `helditemreadyslant` (right arm 20 + ItemAnchor 80 for slant), `helditemreadybucket` — light one-handed hold (pistol candidates: `helditemreadyslant` idle, `slingaimbalearic` or `bowaim` for ADS).
- `spearready`, `spearidle`, `spearhit`, `throw` (arm weights 20; `throw` has `easeInSpeed 999`) — for grenades use `throw`; `slingaimbalearic/greek`, `slingthrow*`; `axeready`, `shovelready`, `chiselready`, `scytheready`, `fluteready`.
- Visual quality of each pose with a rifle model cannot be judged from code; **verify in game** and tune `tpHandTransform` per gun. Custom poses need a JSON patch of `game:entities/humanoid/player.json` (`/client/animations/-`, referencing an existing shape animation with different `elementWeight`) — `assets/modernarsenal/patches/*.json` (patch-file format verified: an array of `{ "op":"add", "path":"/client/animations/-", "value":{...}, "file":"game:entities/humanoid/player.json", "side":"Universal" }`; whether the animation then works with the seraph shape is **unverified**).
- Hit/recoil animation ideas: `hit`, `knockbackhit` (not for guns).

---

## 18. Spawning projectile entities & entity JSON

Server-side spawn (vanilla `ItemBow` pattern, `docs/reference/ItemBow.cs`):
```csharp
EntityProperties type = world.GetEntityType(new AssetLocation("modernarsenal:rocket"));     // from assets/modernarsenal/entities/rocket.json (code "rocket")
Entity e = world.ClassRegistry.CreateEntity(type);                                          // instantiates the registered class (MAEntityRocket)
if (e is IProjectile pr) { pr.FiredBy = shooter; pr.Damage = 40; pr.DamageTier = 3; pr.IgnoreInvFrames = true; pr.PreInitialize(); }
e.Pos.SetPosWithDimension(origin);                  // Vec3d; do NOT use ServerPos (obsolete)
e.Pos.Motion.Set(dir.X * speed, dir.Y * speed, dir.Z * speed);   // blocks per 1/60 s tick (see gotcha 4)
e.World = world;
world.SpawnPriorityEntity(e);                       // sends spawn+motion to nearby clients immediately (SpawnEntity = lazy)
```
`IProjectile`: `FiredBy, Damage, DamageTier, DamageType, IgnoreInvFrames, ProjectileStack, WeaponStack, DropOnImpactChance, DamageStackOnImpact, Collectible, EntityHit, Weight, Stuck, PreInitialize(), SetFromConfig(IProjectileJsonConfig)`.
Base classes to extend: `EntityProjectile : EntityProjectileBase : Entity, IProjectile` (VSEssentials; arrow-like: sticks, `TryAttackEntity`, `ImpactOnEntity(Entity)`, `DealDamage`, `CanDealDamage` (PvP-correct), `OnCollided()`, `IsColliding(pos, impactSpeed)`, `ApplyGravity`, `Die()`), or plain `Entity` (like `EntityThrownBeenade`: `OnGameTick`, `Collided/CollidedHorizontally/CollidedVertically`, `OnImpact`, `ToBytes/FromBytes`). For explosions on collision override `OnCollided()` and, for entity hits, `ImpactOnEntity`; call `Die()`/`Pos.Motion.Set(0,0,0)` and run the blast server-side only (`World.Side == EnumAppSide.Server`). `entity.Die(EnumDespawnReason.Death)` removes it; `entity.Alive`, `ShouldDespawn`.
Collision/physics comes from the `passivephysics` behavior (client+server) + `interpolateposition` (client). Config keys (behavior or `behaviorConfigs`): `groundDragFactor`, `airDragFactor` (0 = no drag; 1 = vanilla air drag 0.983/tick^...), `gravityFactor` (1 = 0.37/s²), `waterDragFactor`, `boyancyMul`.
Minimal entity file `assets/modernarsenal/entities/rocket.json` (vanilla `arrow.json`/`thrownstone.json` are the templates):
```json
{ "code": "rocket", "class": "MAEntityRocket", "tags": ["inanimate", "projectile"],
  "hitboxSize": { "x": 0.2, "y": 0.2 },
  "attributes": { "isProjectile": true },
  "behaviorConfigs": { "passivephysics": { "groundDragFactor": 1, "airDragFactor": 0, "gravityFactor": 0.15 } },
  "client": { "renderer": "Shape", "shape": { "base": "modernarsenal:entity/rocket", "offsetX": 0 }, "size": 1,
              "textures": { "tex": { "base": "modernarsenal:item/gun/mat/rpg-olive" } },
              "behaviors": [ { "code": "passivephysics" }, { "code": "interpolateposition" } ] },
  "server": { "behaviors": [ { "code": "passivephysics" }, { "code": "despawn", "minSeconds": 30 }, { "code": "entitystatetags" } ] },
  "sounds": {} }
```
Shape path rule: `base: "item/stone"` = `shapes/item/stone.json` (domain from the entity file unless prefixed: `modernarsenal:entity/rocket` = `assets/modernarsenal/shapes/entity/rocket.json`). Texture refs under `textures` map shape texture codes to `{ base: "domain:path/under/textures" }` (no `textures/` prefix, no `.png`). Entity code resolves as `modernarsenal:rocket`. Register the class with `api.RegisterEntity("MAEntityRocket", typeof(MAEntityRocket))` before assets load (module `Start`).
Entity attributes sync: `WatchedAttributes` (synced) vs `Attributes` (server-only/persisted); `ToBytes/FromBytes(BinaryWriter/Reader, bool forClient/isSync)` for custom fields.

---

## 19. Creative tabs

Item JSON: `"creativeinventory": { "general": ["*"], "modernarsenal": ["*"] }`. Tab codes are created on demand from whatever codes items declare (`CreativeTabs`); no registration needed. The tab title comes from `Lang.Get("tabname-" + code)` **in the `game` domain**: add `"game:tabname-modernarsenal": "Modern Arsenal"` to `assets/modernarsenal/lang/en.json`. Tab order/padding comes from `game:config/creativetabs.json`; the client loads that path with the default (`game`) domain only, so a mod copy at `assets/modernarsenal/config/creativetabs.json` is **not read** (`Assets.TryGet("config/creativetabs.json")`; unverified in-game) (unknown tabs get `ListOrder = 1.0` = after the vanilla ones). To control the order, ship a JSON patch instead (`assets/modernarsenal/patches/creativetab.json`, loaded by `ModJsonPatchLoader` on both sides; ops `add, addEach, remove, replace, copy, move, addMerge`; fields `op, path, value, file, side, condition, dependsOn`):
```json
[ { "op": "add", "path": "/tabConfigs/-", "value": { "code": "modernarsenal", "listOrder": 0.65 }, "file": "game:config/creativetabs.json", "side": "Universal" } ]
```
Wildcards in the array select variants (`"*"` all; or `["gun-m4a1"]`).

---

## 20. Config

`api.LoadModConfig<T>(filename)` (returns `default` if the file is missing; throws on bad JSON) / `api.StoreModConfig<T>(obj, filename)` — files live in `%APPDATA%\VintagestoryData\ModConfig\`; Newtonsoft (public fields/properties, `Formatting.Indented`). Implemented in `ModernArsenal/src/Config/ArsenalConfig.cs` (loads on server start, writes defaults if missing, syncs to clients through channel `modernarsenal-config` on `PlayerNowPlaying`; `ArsenalConfig.Current` is never null). Per-gun overrides: `ArsenalConfig.Current.GunOverrides["m4a1"]["damage"]`; `FirearmStats.Compute` applies them.
Singleplayer/LAN host: client and server share one process, so the static `Current` is one object (the client packet handler just replaces it with an equal copy).

---

## 21. Other things that changed / surprised (1.22)

- `Entity.ServerPos`, `SidedPos` obsolete -> `Pos`. `EntityPos.SetPosWithDimension(Vec3d)`; positions are dimension-aware (`Pos.Dimension`, `BlockPos.dimension`, `InternalY`).
- `fpHandTransform`/`EnumItemRenderTarget.HandFp`/`UsingHeldItemTransform*` obsolete (see gotcha 6); FP hands are a full animated model (`ModSystemFpHands`, `EntityPlayerShapeRenderer`, settings `fpHandsFoV`, `fpHandsYOffset`, `hideFpHands`).
- New `SoundAttributes` struct API for sounds (JSON-loadable) next to the old `AssetLocation` overloads.
- AI was reworked: `AiTaskBaseTargetable`, `*R` task variants (`seekentity-r`, `meleeattack-r`...) configured through `*Config` classes; `AiTaskManager` is a sealed class with 8 slots (`ActiveTasksSlotsNumber`) and `OnShouldExecuteTask/OnExecuteTask/OnTaskStarted/OnTaskStopped` events.
- `ItemSlot` has `CanStoreTags`/`StorageType` (storage flags); `CanHold`/`CanTakeFrom` still the extension points.
- `EntityProjectile.TryAttackEntity` uses `EntityPartitioning`; projectiles are `IProjectile` with a JSON config (`ProjectileJsonConfig`).
- Many classes became nullable-annotated; `Vec3d`/`BlockPos` helpers: `BlockPos.AddCopy`, `Vec3d.AheadCopy(offset, pitch, yaw)`, `Vec3d.DistanceTo`, `SubCopy`, `Pos.AsBlockPos`, `GameMath.Clamp/Lerp/Mod/DEG2RAD`.
- Hit "invulnerable" 500 ms (activity), `IgnoreInvFrames` (gotcha 3).
- `world.Rand` (shared) vs `new Random()` on other threads (physics threads exist; entity ticks may run off the main thread for `Threadsafe` behaviors).
- Creature AI-target eligibility honours the world setting `creatureHostility` (`aggressive|passive|off`); in `off`/`passive` mode noise aggro will legitimately not trigger.
- `ICoreAPI.Network.RegisterChannel` returns `INetworkChannel`; typed `Get`+`SetMessageHandler` are on `IServerNetworkChannel`/`IClientNetworkChannel` obtained from `Server/Client Network.GetChannel`.

---

## 22. Vanilla item codes & recipe formats (for the DATA agent; verified in `assets/survival`)

- **Blasting powder exists**: item `blastingpowder` (grid recipe `saltpeter x4 + powder-sulfur x2 + ore-bituminouscoal` -> 6; `recipes/grid/blastingpowder.json`). Use it as gunpowder (no custom `gunpowder` item needed). Also: `saltpeter`, `powder-sulfur`, `powder-charcoal`, `charcoal`, `powder-flint`, `bomb` block recipe (`recipes/grid/bomb.json`, uses `flaxtwine`).
- Metals (`worldproperties/block/metal`): bismuth bismuthbronze blackbronze **brass** chromium **copper** cupronickel electrum gold **iron** meteoriciron **lead** molybdochalkos platinum nickel silver stainlesssteel **steel** tin tinbronze titanium uranium zinc. Items: `ingot-<metal>` (maxstack 16), `metalbit-<metal>`, `metalplate-<metal>`, `nugget-*`, `gear-*`.
- Materials: `plank-<wood>` (items; variants incl. aged/veryaged), `stick`, `leather-normal-plain` (and colours), `flaxtwine`, `rope`, `cloth` (item, many colours), `linen-*` (block code), `glass-plain` (BLOCK code, `type: "block"`), `clearquartz`/`quartz*` items (`itemtypes/resource/quartz`), `charcoal`, `firewood`, `fat`/`fat-rendered`, `bone`, `resin`.
- Tools in grid recipes use tags: `{ type: "item", tags: ["tool-hammer"], isTool: true, toolDurabilityCost: 20 }`, `tool-chisel`, `tool-knife`, `tool-saw`. Specific: `hammer-*`, `knife-generic-*`, `saw-*` exist in `itemtypes/tool`.
- **Grid recipe JSON** (JSON5 allowed): 
```json5
{ ingredientPattern: "HRR,CXR,_FR",             // rows separated by comma, "_" = empty cell
  ingredients: { "H": { type: "item", code: "ingot-steel", quantity: 2 }, "P": { type: "item", code: "plank-*", name: "wood" } },
  width: 3, height: 3, shapeless: false,       // shapeless: true => ingredientPattern is just the list of letters
  name: "recipename", output: { type: "item", code: "modernarsenal:gun-m4a1", quantity: 1, attributes: { /* optional */ } } }
```
  Recipes may be an array of such objects. Wildcard + `name` binds `{material}` placeholders usable in `output.code`. Mod codes need the domain prefix (`modernarsenal:`) unless the file lives in the mod and the engine defaults it to the file's domain for outputs; always prefix to be safe. File location: `assets/modernarsenal/recipes/grid/*.json`.
- **Smithing recipe JSON** (`recipes/smithing/*.json`; voxel patterns 16 wide x 6 high x layers; `#` = metal voxel, `_` = empty; `recipes/smithing/chisel.json`):
```json5
{ ingredient: { type: "item", code: "ingot-*", name: "metal", allowedVariants: ["iron", "steel"] },
  pattern: [[ "________###____", "_##########____", "________###____" ]],     // array of layers, each an array of row strings (rows are the Y/Z slices as in vanilla files)
  name: "Barrel (short)", code: "gunpart-barrelshort-{metal}",
  output: { type: "item", code: "modernarsenal:gunpart-barrelshort-{metal}" } }
```
  The recipe is valid if the `#` voxel count matches what the workpiece can hold (a single ingot gives roughly 42 voxels, **unverified**); `ingredient.quantity` consumes more ingots. Read two or three vanilla files in `recipes/smithing` (axe, hammer, chisel) for layer conventions before authoring.
- Item JSON tool-category hint for ammo/grenades: `maxstacksize`, `creativeinventory`, `attributes` as in DESIGN §3. Item class names: `"class": "MAItemFirearm"`.

## v0.6 smallwins findings
- Flee AI: `AiTaskFleeEntity` (and `AiTaskFleeEntityR`) expose a public `InstaFleeFrom(Entity)`: it sets `instafleenow` + the target, and the next `ShouldExecute` returns true BEFORE the execution-chance, daylight, `whenInEmotionState` and target-code checks (`TryInstaFlee`), which is what vanilla uses for `instafleeOnDamageChance`. If the target is farther than `seekingRange` the creature runs in its current facing. Creatures with a flee task in vanilla 1.22.7: chicken, fox, hare, deer, gazelle, goat, moose, pig, sheep, raccoon, hyena, wolf, bear (flee-when-hurt), traders, villagers, fish, drifters (daylight flee, priority 3). Drifters and wolves also have a seek task, so they take the hostile branch.
- `AiTaskBaseTargetable.IsTargetableEntity(e, range)` is the eligibility test; `AiTaskSeekEntity` instances come from `AiTaskManager.GetTasks<T>()` (exact type; the `R` variants are separate classes).
- Bosses in vanilla 1.22.7: entity JSON tag `boss` on `eidolon-immobilized` (500 HP, behavior `boss`) and `erel-pristine/corrupted` (200 HP, behavior `bossErel`); `config/mobextraspawns.json` rareSpawns group `boss`: `drifter-double-headed` (54 HP), `shiver-deepsplit` (60 HP). Entity tags are `TagSetFast Entity.Tags` (indexes assigned at game start), so the mod matches code patterns instead.
- Camera shake: `((IClientWorldAccessor)capi.World).AddCameraShake(float)`; vanilla uses ~0.06 for translocators and 0.3 on damage.
- Vanilla entity JSON health: `behaviors: [{ code: "health", maxhealthByType: {"*-male": 15, ...} }]`, first matching wildcard wins; polar bear 66, brown 64, black 44, wolf 14/15, drifter 12/16/22/30/40/54 (normal/deep/tainted/corrupt/nightmare/double-headed).

## Hearing and sound (v06-audio)
- **No public "muffle all sounds" call.** Vanilla muffles everything only for "eyes under water", inside `SystemSoundEngine.OnGameTick100ms` (internal): it walks `ClientMain.ActiveSounds` (an internal `Queue<ILoadedSound>`, max 250) and calls `ILoadedSound.SetLowPassfiltering(0.06f)` / `(1f)`. The same field is reachable by reflection (`capi.World.GetType().GetField("ActiveSounds", Instance|NonPublic)`), main thread only. `SoundParams.LowPassFilter` holds the last value per sound; a newly started sound gets 1 (or 0.06 when the eyes are in water).
- **Caveat:** `SetLowPassfiltering(v)` with v < 1 attaches ONE shared OpenAL filter object (`AudioOpenAl.EchoFilterId`) to the source; the filter's strength is only set when that object is first created (by whoever calls first with v < 1), later values merely switch it on (v < 1) or off (1). So the strength cannot be chosen per call; the muffle is on/off for a short time.
- `PlaySoundAt` (client) returns immediately when the listener is farther than `range` from the position, so a distant shot needs `range` = its distant range (we pass up to 320). The engine does not otherwise cap the range.
- `IBlockAccessor.GetBlock(int,int,int)` is obsolete (use a reused `BlockPos`); `GetRainMapHeightAt(x,z)` is a cheap "open sky above" test. `Block.CollisionBoxes` non-empty is the solidity test used for the enclosure rays.
- Speed of sound: 343 m/s, one block = one metre; delayed client sounds use `capi.Event.RegisterCallback(ms)`.

## v06-bayonet findings
- `G:\Games\Vintagestory\assets\survival\itemtypes\tool\spear.json` (1.22.7): `attackRange: 3.5`, `attackpowerbytype`: copper 2.75, tin bronze 3.75, black bronze 4, iron 4.2, steel 4.4. Melee damage in vanilla is scaled by the player stat `meleeWeaponsDamage` (`entity.Stats.GetBlended`). There is no melee cooldown in vanilla; the held-item hit animation (`spearhit`) paces it.
- V is free as a plain hotkey (only Ctrl+V is bound); Z is the fallback.
- The mod's shared scratch folder may be used by parallel agents: keep scripts in your own subfolder.
- Server melee hit recipe that matches the gun code: `ShotTracer.TraceBlocks` (reach), `Candidates` + `TraceEntity` (precise hit test), `HitPoint(esel)`, `target.ReceiveDamage(new DamageSource{ Source = Player, SourceEntity = CauseEntity = shooter, Type = PiercingAttack, HitPosition = esel.HitPosition, DamageTier }, dmg)`; gore hand-off through `ShotGoreContext.Begin/Pellet/Result` + `GoreServerHooks.Shot` with a synthetic `FirearmStats` whose `Base.Caliber` names a profile of config/gore/calibers.json.
- An attachment stack stored in the gun's `ma:attach` tree keeps its own attributes: the bayonet's wear is the vanilla `durability` int on that stack (`Collectible.GetRemainingDurability`); rewriting it needs `AttachmentUtil.SetAttachment` with a clone plus `slot.MarkDirty()`.

## v06 feedback (shot hit / miss cues, soft smoke)
- **There is no round particle in VS 1.22.** `EnumParticleModel.Quad` is a camera-facing square; `particlesquad.fsh` samples no texture (the `particleTex` sampler is unused) and only feathers the outer 10 % of each edge (alpha `1 - length(uvdist)*10`), so vanilla smoke is a soft-edged square too. `EnumParticleModel.Cube` is the only other model. Soft round smoke therefore needs our own renderer: `Feedback/SoftSmoke.cs` (billboard mesh, `AfterOIT`, shader `shaders/masmoke.vsh/fsh`, the same include set and uniforms as `madecal`). The round shape is made in the fragment shader (radial falloff with a lumpy outline), no texture.
- Particle colours: `ColorUtil.ToRgba(a,r,g,b)` is `a<<24|r<<16|g<<8|b` (ARGB); mesh vertex colours use `ColorFromRgba` (r low byte).
- Wind: `capi.World.BlockAccessor.GetWindSpeedAt(Vec3d)` (about 0..1 per axis, more in storms); `SimpleParticleProperties.WindAffected` exists but SoftSmoke samples it twice a second and relaxes puff velocity toward it.
- Light for custom meshes: `GetLightRGBsAsInt(x,y,z)` = block light rgb (low three bytes) + sun level (top byte). The post pass brightens custom-drawn output: grey 0xB9 looked near white against the sky, so SoftSmoke darkens by 0.72.
- Dev: `MA_FEEDBACK_TRACE=1` logs impact puffs and the pool; `=2`/`3`/`4`/`5` draw puffs as flat magenta / uv / rgb / alpha.

---

## 23. Bags with per-slot rules, player attachment points, other players' bags (v06-holster)

Verified against the decompiled 1.22.7 DLLs (VSEssentials `CollectibleBehaviorHeldBag`, API `BagInventory`, `ItemSlotBagContent`, Lib `InventoryPlayerBackpacks`, `ServerSystemInventory`, `ServerWorldPlayerData`, `SystemRenderEntities`, `HotkeyManager`, `SystemPlayerControl`). Code: `src/Holster/`.

- **Bags**: an item becomes a bag with the `HeldBag` behavior (`CollectibleBehaviorHeldBag`) + `attributes.backpack.{quantitySlots, slotBgColor, storageFlags}` and `storageFlags: 2` (only the 4 bag slots; an EMPTY bag also gets `General` from `CollectibleObject.GetStorageFlags`, so it fits the hotbar too). The player's `InventoryPlayerBackpacks` = 4 `ItemSlotBackpack` + a `BagInventory` whose slots come from `stack.Collectible.GetCollectibleInterface<IHeldBag>().GetOrCreateSlots(bagstack, inv, bagIndex, world)` (one `ItemSlotBagContent` per slot, `StorageType` = the bag's storage flags). Contents live in the bag stack: `Attributes["backpack"]["slots"]["slot-N"]` (`ItemstackAttribute`); `OnItemSlotModified` of a content slot saves it back (`BagInventory.SaveSlotIntoBag`). Death: `DropAll` drops the BAG stacks (contents inside). `InventoryBase` enumerates `this[0..Count)`, so `foreach (slot in backpackInv)` covers bag slots AND contents.
- **Per-slot rules**: `GetOrCreateSlots` is NOT virtual in `CollectibleBehaviorHeldBag`, but every caller goes through the `IHeldBag` interface: subclass it and re-declare the interface (`class X : CollectibleBehaviorHeldBag, IHeldBag { public new List<ItemSlotBagContent> GetOrCreateSlots(...) }`) and return your own `ItemSlotBagContent` subclass (override `CanHold`, `CanTakeFrom`, `MaxSlotStackSize`). Interface re-implementation routes the interface call to the `new` method; it runs on both sides (client prediction + server enforcement). Register with `api.RegisterCollectibleBehaviorClass`.
- **Block inventories and other players** (1.22.8): a slot change goes only to players who have the inventory open, and opening it with `toggleInventoryDialogClient` sends no contents (only the generic container's own open packet carries them). A block entity with its own dialog must call `MarkDirty()` on every `SlotModified` (server), like the quern, or a second player opens it with old contents.
- **Bag contents of other players**: dirty inventory slots are sent to the OWNER only (`ServerSystemInventory.SendDirtySlots`). Other clients get hotbar + character + backpack (bag stacks with their content attributes) only from `IServerPlayer.BroadcastPlayerData()` (`ToPacketForOtherPlayers`), which vanilla calls when a BAG slot changes, not when bag contents change. Call it yourself (throttled) when others must see contents. A client can read any player's bag contents from `player.InventoryManager.GetOwnInventory("backpack")[0..3].Itemstack.Attributes` (resolve the `ItemstackAttribute` stacks with `ResolveBlockOrItem`).
- **Rendering on an animated player**: per frame, `SystemRenderEntities` runs `BeforeRender` + `AnimManager.OnClientFrame` (Before stage, order 0.4), then `DoRender3DOpaque` (Opaque, 0.4) which computes `EntityShapeRenderer.ModelMat` (public) and draws held items as `ModelMat * apap.AnimModelMatrix * T(origin) S T(ap.pos/16 + t) R(ap.rot + r) T(-origin)` with the standard shader (`viewMatrix` = `CameraMatrixOriginf`). An `IRenderer` at `EnumRenderStage.Opaque` with `RenderOrder` > 0.4 can use the same `ModelMat` for the current frame. Use **attachment points** (`Animator.GetAttachmentPointPose(code).AnimModelMatrix`, copied per entity after `calculateMatrices`), not `GetPosebyName(...).AnimModelMatrix`: element poses can be shared between entities that use `LoadAnimatorCached` (same shape), so their matrices hold whatever entity was animated last. The seraph has `Back` (UpperTorso, pos 5,3,3), `RightHand`, `LeftHand`, `Eyes`; more can be added with a JSON patch (`add` `/elements/0/children/0/attachmentpoints` = LowerTorso; vanilla has none there). The aim-follow torso bend (`TpAimFollow`, `degOffZ`) is inside the animated matrices, so things on `Back` follow it. Skip the own player in first person (`CameraMode == FirstPerson`) and entities with the `lie` animation (vanilla skips held items then).
- **Hotkeys G and X are taken**: G = `sitdown` (registered, but `SystemPlayerControl.OnKeyDown` reads the raw key code: floor sitting toggles even when another handler consumes G), X = `fliphandslots` (handler in `HudHotbar`). Plain Z, K, L, O, P, U are unbound in 1.22.7 (V is the bayonet stream's key).
- A hotkey handler of type `CharacterControls` only fires without a GUI open; return false to pass the key through to other handlers of the same key.

## v06-launchers (40 mm grenade launchers)

- A projectile can fly WITHOUT `passivephysics`: `MAEntityGrenade40` has only `interpolateposition` (client) and integrates its own flight on the server (SI units, fixed 1/60 s steps), writing `Pos.SetPos(...)` and `Pos.Motion` (blocks per 1/60 s, used by the client interpolation) every tick. The server's normal entity position sync carries it to clients. `Entity.ApplyGravity` and `Entity.StoreWithChunk` are overridable properties (the grenade returns false for both: no engine gravity, never saved with a chunk). Not yet verified in the real client: the interpolated drawing of such an entity (boot test only).
- `GunEventPacket.Type` (a free string, used for ammo-type notices) doubles as a tag for the M203's own reload events (`"gl"`), so no new `GunEvent` values or packets were needed. Packet ordering on one TCP stream means a `FireMode` action is applied before a following `Reload` / `Zero` / `CycleAmmo` from the same client, so the server can route those by the mode stored on the stack.
- Extra ballistic loads can be merged into the shared `LoadTable` after `Shared.Ballistics.Load` (`Table.Loads` is a mutable dictionary); in singleplayer the client's `Load` replaces the shared table, so the merge has to run on both sides (`LaunchersModule.MergeLoads`). A load without a `calibers` entry is not the caliber's standard load, which keeps `ShotBallistics.For` returning null for the non-ballistic HE round.
- `ConditionalWeakTable<CollectibleObject, T>` caches of attachment fields (`GlAttachmentProps`) work like the existing `AttachmentProps` cache; an attachment JSON may carry extra fields (`guns`, `grenadeLauncher`, `swayMult`, `reloadTime`, `muzzle`) without touching `AttachmentProps`.

---

## 23. Mount seats on a block entity (v06-tripod, verified in the 1.22.7 DLLs; the in-game result is in `docs/reports/v06-tripod.md`)

- **Vanilla template: `BlockEntityBed : BlockEntity, IMountableSeat, IMountable`** (VSSurvivalMod). A block entity can be its own one-seat mountable. `IMountable`: `Seats`, `Position`, `StepPitch`, `Controller`, `OnEntity` (null for blocks), `ControllingControls`, `AnyMounted()`. `IMountableSeat`: `Config`, `SeatId`, `PassengerEntityIdForInit`, `DoTeleportOnUnmount`, `Entity` (null), `Passenger`, `MountSupplier`, `CanControl`, `AngleMode`, `SuggestedAnimation` (`AnimationMetaData`, may be null), `SkipIdleAnimation`, `FpHandPitchFollow`, `LocalEyePos` (the camera height relative to the feet: `EntityPlayer.updateEyeHeight` copies it, both sides), `SeatPosition` (`EntityPos`), `RenderTransform` (null ok), `Controls`, `MountableToTreeAttributes(tree)` (must set `className`), `DidMount/DidUnmount(EntityAgent)`, `CanMount/CanUnmount(EntityAgent)`.
- **Register the instancer** in `Start` (both sides): `api.RegisterMountable("<className>", (IWorldAccessor world, TreeAttribute tree) => seat)`. `EntityAgent.TryMount(seat)` stores `MountableToTreeAttributes` in the watched attribute `"mountedOn"`; every client rebuilds the seat through the instancer (`updateMountedState` -> `doMount`, which does NOT call `CanMount`), and `EntityAgent.Initialize` (entity load / an observer seeing the player) calls the instancer and then `TryMount` (which does). **`Initialize` assigns `MountedOn` before `TryMount`**: if `CanMount` refuses there, `MountedOn` stays set. To refuse a stale mount (login after a crash), return **null from the instancer** on the server instead.
- `TryMount`: `CanMount` -> `onmount.Controls.FromInt(Controls.ToInt())` -> `doMount` (stops all animations and starts `SuggestedAnimation` when it is not null) -> `DidMount` -> watched attribute. `TryUnmount`: `CanUnmount`, stops the mount animation, `DidUnmount`, removes the attribute. `EntityAgent.OnGameTick` swaps the mount animation whenever `SuggestedAnimation.Code` changes, and stops the idle animation while mounted.
- **Input while mounted**: client `SystemPlayerControl.OnGameTick` and server `HandleMoveKeyChange` write the movement keys (and LMB/RMB flags) into `MountedOn.Controls` instead of the entity's own controls, so the seat's `controls.OnAction` callback sees Forward/Backward/Left/Right/Jump/Sneak toggles on both sides (the bed unmounts on Sneak there). The raw in-world mouse state is unaffected (the gun controller reads it).
- **Position**: `EntityBehaviorPlayerPhysics` sets the own player's position to `SeatPosition` every physics tick (client) and remote players' too; the server only applies terrain collision. `SeatPosition.Yaw` matters: in first person `ClientMain` pushes the mouse yaw by the CHANGE of the seat yaw (keep it constant unless the mount really turns, or the camera spins).
- **Camera limits**: `EntityPlayer.HeadYawLimits` / `BodyYawLimits` (`AngleConstraint(centerRad, rangeRad)`) clamp the mouse yaw and the body yaw (vanilla uses them for sitting on a ledge). There is no pitch limit: clamp `entity.Pos.Pitch` and `capi.Input.MousePitch` yourself each frame (pitch convention: PI = level, smaller = up; the engine clamps 1.586..4.697).
- `EntityPlayer.HeadYawLimits` is a plain field: only clear it when it is still your own instance.
- Disconnect order: `EventManager.TriggerPlayerDisconnect` runs before the server systems save the player, so unmounting in `PlayerDisconnect` keeps "mountedOn" out of the save.

## v06-integration: leaving a world from code, and asset patches across sessions
- JSON patches (`patches/*.json`, e.g. our `add /animations/-` on `game:shapes/entity/humanoid/seraph-faceless.json`) are applied by `ModJsonPatchLoader.AssetsLoaded` (VSEssentials, ExecuteOrder 0.05) to the in-memory `IAsset.Data` of the session's asset manager. They are not idempotent by themselves: applied twice to the same asset object, an `add .../-` appends twice ("Shape ...: Two or more animations use the same code").
- The client keeps ONE `AssetManager` per process. `ClientMain.Dispose` resets it (`UnloadExternalAssets` -> `InitAndLoadBaseAssets`: a fresh `Assets` dictionary, so the next session loads and patches clean copies) and clears `CustomModOrigins`, the in-game hotkey handlers and `MeshData.Recycler`.
- `ClientMain.DestroyGameSession(gotDisconnected, exitMode)` is what calls `Dispose`, and it **returns at once when `exitToMainMenu` (or `exitToDisconnectScreen`) is already true**. The escape menu's "leave world" (`GuiDialogEscapeMenu.OnLeaveWorld`: `SendLeave(0)`, `exitReason`, `DestroyGameSession(false, SoftExit)`) and every vanilla exit path call it first; `GuiScreenRunningGame` then sees `exitToMainMenu` and returns to the menu. Code that sets `exitToMainMenu = true` itself skips `Dispose`: the next session in the same process then gets doubled patches, doubled mod origins, the vanilla "duplicate hotkey selectionhandbook" failure and a `MeshDataRecycler` race on the tesselation thread. Leave a world from code exactly like the escape menu (on the main thread).

## v06p-gorefix: element poses are shared between entities of one type (verified in the 1.22.7 DLLs)

- `Entity.OnTesselation` loads the animator with `AnimManager.LoadAnimatorCached(...)` unless a behaviour cloned the shape (`shapeIsCloned`, e.g. wearables, a severed part); then it uses `LoadAnimator`. `AnimationCache.InitManager` keys the cache by `entity.Code + "-" + ShapeForEntity.Base` and gives every later entity of that key `ClientAnimator.CreateForEntity(entity, cached.RootPoses, ...)` (server: `ServerAnimator.CreateForEntity`): **one `ElementPose` tree for all of them**.
- `ClientAnimator.calculateMatrices` writes `ElementPose.AnimModelMatrix` into that shared tree, then copies the joint matrices `AnimModelMatrix(joint element) × inverseModelTransform` into the animator's OWN `TransformationMatrices` and the attachment-point matrices into its own `AttachmentPointAndPose.AnimModelMatrix`. `SystemRenderEntities.OnBeforeRender` animates every entity in turn (`AnimationManager.OnClientFrame` runs `Animator.OnFrame` when `IsRendered || IsShadowRendered || !Alive`: corpses always, living creatures only when in view or in the shadow pass), so after it the shared `AnimModelMatrix` holds the pose of the type's LAST animated entity.
- Per entity, and what the GPU skins with: `IAnimator.Matrices` (`TransformationMatrices`, or `TransformationMatricesDefaultPose` = identity while no animation is active; `EntityShapeRenderer` uploads it to the `Animation` UBO). Every element is skinned with `Matrices[16 × ShapeElement.JointId]` (`SetJointId` gives a joint's whole subtree its id; 0 = no animated ancestor = identity), so the drawn model matrix of element `e` is `Matrices[e.JointId] × inverse(e.inverseModelTransform)`. `TransformationMatrices` is allocated zeroed and only filled by the first `calculateMatrices`. `ServerAnimator` never calls `initMatrices`: on the server the array is null.
- Use attachment points or the joint array for anything per entity; read only static data (`ForElement`) from `GetPosebyName`. Code: `src/Gore/Body/PoseMatrices.cs`; test: `tests/ModernArsenal.Tests/SharedPoseTreeTests.cs`.

## v06r-security: held-item use on the server (verified in the 1.22.7 decompile)
- `ServerSystemInventory.HandleHandInteraction` resolves the slot from the packet's `SlotId` (the hotbar slot the client had active), so `OnHeldInteractCancel` / `Stop` get the slot of the item that was in use even when a slot-change packet follows; the client always sends the cancel before the slot change (`HudHotbar` calls `TryStopHandAction` first).
- `GuiDialogInventory.OnGuiOpened` cancels the hand use on the client only (no packet). The server keeps `HandUse` and keeps calling `OnHeldInteractStep` on whatever is in the active slot (`OnUsingTick`), and sets `HandUse = None` only when that slot is empty. An item moved out of the hand in the GUI therefore never gets a server cancel; another item put in its place gets the old use's steps.
- `EntityPlayer` death calls `TryStopHandAction(true, Death)` on the server itself, before the inventory is dropped.
- `ItemSlot.TryFlipWith` into the off hand requires `CanHold` (storage flags); an item without `storageFlags` (the grenades) cannot be flipped there with X.
- Server-side `ItemStack` objects in a slot keep their identity through use steps and `MarkDirty`; whole-stack inventory moves move the same object, splits create a new one.

## Modern Arsenal bridge for other mods (v07)

A public, versioned contract (`bridge` = 1) between Modern Arsenal and other server-side mods (first user: the Backrooms mod). **No assembly references in either direction; server side only.** Both events use the vanilla event bus (`api.Event.PushEvent(name, data)` / `api.Event.RegisterEventBusListener(listener, priority, name)`), which is **synchronous**: a listener runs inside the push, on the pusher's thread. Code: `ModernArsenal/src/Bridge/` (`BridgeRules` pure rules, `BridgeModule` the listener, `BridgeNoise` the noise push, `BridgeTestCommand` the harness).

### 1. Query `modernarsenal:bridge`
The sender pushes the event with a **fresh `TreeAttribute`** (once at RunGame and again before every loot roll). Modern Arsenal's listener fills THAT tree in place and returns `EnumHandling.PassThrough`. It is cheap: the arrays are cached and rebuilt only when the config changes. **The string arrays are read-only**: `disabledGuns`, `calibers` and `ammoCalibers` are Modern Arsenal's cached `StringArrayAttribute` instances, handed to every query of every mod; copy them before changing anything (`(string[])arr.value.Clone()`), or the change shows in every later answer until a restart.

| field | type | meaning |
|---|---|---|
| `bridge` | int | contract version, 1. **Absent after the push = Modern Arsenal is not installed (or too old): give no Modern Arsenal loot.** |
| `version` | string | mod version from modinfo, e.g. `0.510.0-pre.1` |
| `rustedLoot` | bool | `ArsenalConfig.RustedGunLoot` |
| `lootMult` | float | `RustedGunLootMult` |
| `disabledGuns` | string[] (`StringArrayAttribute`) | `DisabledGuns`, normalised to the id of `gun-<id>` (`m1911`, `barrett`; lower case, `gun-` and domain stripped, no blanks or duplicates) |
| `guns` | int | the number of firearms: 23 up to 0.510, 24 in 0.520.0-pre.1 / pre.2 (Lewis gun), 25 since 0.520.0-pre.3 (Lee-Enfield SMLE), 30 since 0.600.0-pre.1 (PPSh-41, MP40, Mosin-Nagant M91/30, SVD, Kar98k) |
| `calibers` | string[] | the calibers whose `ammocorroded-<caliber>` item is registered (contract order: 9mm, 45acp, 22lr, 12ga, 357, 3030, 3006, 556, 762x39, 762x51, 50ae, 50bmg, and since 0.520.0-pre.3 303 appended at the end, then since 0.600.0-pre.1 762x25, 762x54r and 792x57 appended after it, in that order) |
| `corrodedAmmo` | bool | true only when every one of the variants is registered (12; 13 since 0.520.0-pre.3; 16 since 0.600.0-pre.1) |
| `ammoLootMult` | float | **added in 0.510.0-pre.1.** `RuinAmmoLootMult`: the extra multiplier MA applies on top of `lootMult` to loose ruin ammunition, cases and primers (0 = no loose ammunition; guns and parts still drop). Absent from older versions: read it with a default of 1 |
| `simpleAmmo` | bool | **added in v053 (Simple Ammo).** The world uses ammunition classes: the guns take `ammo-pistol*` / `ammo-rifle*` for the mapped calibers (`config/simpleammo.json`) and refuse the per-caliber rounds. Absent from older versions: read it with a default of false |
| `ammoCalibers` | string[] | **added in v053 (Simple Ammo).** The keys to build `ammocorroded-<key>` (and `ammo-<key>`, `casing-<key>`) loot from in THIS world: equal to `calibers` in a classic world; in a Simple Ammo world every caliber mapped to its class key in first-appearance order, only keys whose `ammocorroded-<key>` is registered (today `pistol`, `22lr`, `12ga`, `rifle`, `50bmg`; `hull-12ga` stays). Absent from older versions: use `calibers` |
| `ammoTypes` | bool | **added in 0.510.0-pre.1.** Special ammunition is on: `EnableAmmoTypes` and, since 0.700, the world setting `maSpecialAmmo`. When false the corroded rounds (type `old`) are inert in the guns, and MA's own loot gives the plain `ammo-<caliber>` instead; a loot giver should do the same. Absent from older versions: read it with a default of true |

The 0.510 fields are additive: no field was renamed or removed and `bridge` stays 1, so a reader written for 0.500.0-pre.3 keeps working. The calibers are unchanged in 0.510 (still the 12 above; the new black powder rounds `ammo-<caliber>-bp` are an ammo type of the same calibers, not a caliber, and have no corroded variant). 0.520.0-pre.3 adds the .303 British caliber: `303` is APPENDED to `calibers` (the first 12 keep their positions, so index-based readers keep working; `ammocorroded-303`, `ammo-303`, `casing-303` and `casedie-303` are new items), and the Lewis gun fires .303 instead of .30-06 (same item code). 0.600.0-pre.1 (v053) also adds the 7.92x57mm Mauser caliber the same way: `792x57` is APPENDED after `303` (the first 13 keep their positions; `ammocorroded-792x57`, `ammo-792x57`, `casing-792x57` and `casedie-792x57` are new items).

v053 (Simple Ammo) is additive too: `calibers` keeps its meaning (the per-caliber corroded items, which stay registered in every world), `simpleAmmo` and `ammoCalibers` are new. **In a Simple Ammo world `corrodedAmmo` is false**, so a reader written before v053 gives no corroded rounds there instead of rounds the guns refuse; a v053-aware reader builds its loot from `ammoCalibers` (`ammocorroded-pistol`, `ammocorroded-rifle`, `casing-pistol`, `casing-rifle`, ...). The class items are registered in every world, but in a classic world nothing makes or accepts them. **Since 0.700.0-pre.1 Simple Ammo is the default of a new world**, so a reader without `ammoCalibers` gives no corroded rounds in most new worlds. The world config bool `maSimpleAmmoActive` (written at every server start, synced to clients) holds the mode in effect, server option included; `maSimpleAmmo` is only what was chosen at creation.

### 2. Broadcast `modernarsenal:noise`
Modern Arsenal pushes it **always**, regardless of `NoiseAttractsMobs` / `NoiseScaresAnimals`: once per shot sweep with the same 500 ms per-shooter throttle as the creature alert (`FirearmServer.cs`, `FirearmServer.Launchers.cs`), and once per grenade, flashbang, rocket and 40 mm HE explosion. A dud 40 mm and the bayonet push nothing. The payload is a new `TreeAttribute` per push:

| field | type | meaning |
|---|---|---|
| `x`, `y`, `z` | double | origin (the muzzle origin for shots, the blast centre for explosions) |
| `radius` | float | AI noise radius in blocks, **after** attachments, the subsonic / suppressor cap, `NoiseRadiusMult` and `GunOverrides`, **before** `EnclosedNoiseMult` |
| `suppressed` | bool | the shot was suppressed (false for explosions) |
| `kind` | string | `shot` (also the tripod M249), `launch` (M79 / M203), `explosion` (frag, 40 mm HE, rocket), `flash` |
| `entityId` | long | the shooter's or thrower's entity id, 0 if unknown (offline thrower, console test) |
| `item` | string | full item code: `modernarsenal:gun-m4a1`, `modernarsenal:grenade-frag`, `modernarsenal:grenade-flash`, `modernarsenal:ammo-40mm`, the rocket entity code |
| `selftest` | bool | **added in 0.600.0-pre.3 (additive, `bridge` stays 1).** true only on the two boot self-test pushes (below); absent on every real event. Absent from older versions: read it with a default of false |

**Two self-test events at every server start.** At `GameReady` Modern Arsenal pushes one `shot` (`modernarsenal:gun-m4a1`, suppressed) and one `explosion` (`modernarsenal:grenade-frag`) at 0, 100, 0 with `entityId` 0, through the real push functions, to prove the path works (the log lines `bridge self-test OK` / `noise self-test OK`). Both carry `selftest` = true: a listener that reacts to noise should ignore them (an older Modern Arsenal sends them without the field, at exactly 0, 100, 0 with `entityId` 0).

Explosion radii, each times `NoiseRadiusMult`: frag 64, flash 48, 40 mm HE 72, rocket 90. A throwing listener is caught and logged (one warning per 10 s), it never breaks the shot.

**Wildlife mods** (since v052-trim the mod draws no birds of its own): a bird or wildlife mod can flush animals from the server event `modernarsenal:noise`, for example scatter the birds within `radius` of `x, y, z` when `kind` is `shot` and `suppressed` is false.

**One code path.** The shot / launch radius and push are `BridgeNoise.PushShot` and every explosion goes through `BridgeNoise.PushExplosion`; `/arsenal noisetest` calls the same two functions, so it exercises the real path, not a copy.

### 3. Blast protection
`BlockDestruction` never destroys a block whose `block.GetBlastResistance(world, pos, dir, EnumBlastType.RockBlast)` is >= 1000 (`BlastRules.IsBlastProof`), in `material` mode (per block, in `CanDestroy`) and in `all` mode (the vanilla rock blast cannot spare single blocks, so, like a reinforced block, a blast-proof block inside the blast cube makes `BlastReachesProtected` skip the whole destruction; the blast stays cosmetic). Backrooms Harmony-postfixes `GetBlastResistance` to 1,000,000 for its protected blocks. Verified: `GetBlastResistance` returns a **double**. Since 0.510 bullets respect the same guard: glass that is blast-proof is never shot out (the round stops on it like on a solid block; server rule in `ServerBallistics.Fire` / `ShotResolver`, client prediction in `ClientBallistics` / `FirearmClient`, helper `BlockDestruction.IsBlastProofAt`).

### 4. Stable item codes (do not rename)
`rustedgun-<id>` (32: every gun but the sawn-off), `rustedpart-mechanism`, `rustedpart-barrel`, `casing-<cal>` (since 0.510 also `casing-22lr`: the spent rimfire case, never reloadable, melts down to brass), `hull-12ga`, `grenade-frag`, `grenade-flash`, `gunkit`, `gunpart-lens`, `ammocorroded-<caliber>`. New in 0.510 and also kept stable: `ammo-<caliber>-bp` (black powder rounds), `primer`, `primer-largepistol`, `primer-smallrifle`, `primer-largerifle`, `primer-shotshell`, `primer-50bmg`, `blackpowder`, `casedie-<caliber>`, `crudepress`. Since 0.510 no grid recipe makes a finished cartridge, so loose rounds are only found, bought or handloaded: a loot giver that hands out `ammo-<caliber>` is giving something the player cannot craft.

### 5. Corroded rounds, for implementers
- A separate ammo TYPE `old` (tag OLD), appended to `AmmoTypes.Order` (after the 0.510 black powder type `bp`); `AmmoUtil.AmmoItem` maps it to `ammocorroded-<caliber>`, `Ballistics.AmmoCode` to the caliber's standard load (same flight), damage 0.9 comes from `attributes.ammo.damageMult`. `TypesFor` counts `ammocorroded-*` items so N cycles to them. Inert while `EnableAmmoTypes` is false (the loot then substitutes plain rounds, `CorrodedRounds.LootCode`).
- **Misfire** = `BallisticRng.Next(shotSeed, 0, -11, 11) < CorrodedMisfireChance` with the server-owned shot seed of `ShotSeq.PeekSeed` (salt + server-counted shot index, see `docs/reports/v06r-security.md`). Server: `FirearmServer.MisfireNow` (after the round is consumed: sequence and shot index counted, gun jammed, `GunEvent.Jammed`, jam sound, no shot, no casing). Client: `FirearmClient.PredictMisfire` (same roll after the packet is sent: jam cue only). The test menu's infinite ammo does not skip the roll, so both sides still agree.
- **Pull-down** is a grid recipe (`recipes/grid/pulldown/<cal>.json`, generated), not a Gunsmith Bench job: every small material job of the mod (handloading) is a grid recipe with a tool, the bench is a gun GUI. A recipe has one output, so the lead is the output and the worn case is the round's `returnedStack` (vanilla uses this for hides). Verified in vanilla `clothes/*.json`; the 1.22.7 `CollectibleObject.OnConsumedByCrafting` gives the returned stack once per craft with its `quantity` (alias of `JsonItemStack.StackSize`). Since 0.510 it gives components only, never a cartridge: lead bits and the worn case (12 gauge: worn hull; 7.62x39: an iron scrap bit, the steel case is not reusable); the .22 LR takes 4 rounds and gives 1 lead bit plus its **4 spent `casing-22lr`** (not reloadable, they melt to brass). Powder and primer are spoiled and not returned.
- **Loot (0.510)**: every loose round in MA's ruin loot is a corroded round: the vessels' corroded ammo roll, the rounds bundled with a rusted gun or part (`companions` in `config/rustedloot.json`) and the round entries MA adds to the vanilla chest stack randomizers (`config/ruinloot.json`). `CorrodedRounds.LootCode` turns them into plain rounds when `EnableAmmoTypes` is off, in all three paths.
- Harness: `/arsenal bridgetest` (fills a scratch tree exactly as another mod does and prints it), `/arsenal bridgetest noise` (logs every noise event), `/arsenal noisetest <x> <y> <z> [gun id|gun|frag|flash|rocket|40mm] [suppressed]`. All `controlserver`, none needs a player. At `GameReady` the mod runs both pushes itself and logs `bridge self-test OK` and `noise self-test OK` (the boot test requires them).

## Ruin loot for Real World

The Real World mod (mod id `realworld`) places other mods' loot in its ruined buildings. Each mod ships `assets/<domain>/config/realworld-ruinloot.json`; the format is Real World's contract, version 1 (`docs/RUINLOOT-CONTRACT.md` in that project; built 2026-12-20, in the first release after 0.920.0-pre.1). No assembly references in either direction. Real World's loot vessels are the vanilla blocks, so `MARustedLoot` works on them without this file; its chests do not read our `config/ruinloot.json`.

**The file** is generated by `tools/datagen/gen-rusted.js` (`RW_PLACES`). An entry is rolled once per building of its `kinds`; of one `group` (`gun`, `part`, `rounds`, `cases`, `primers`) a building gets at most one. Chance per building:

| kinds | rusted gun (a rusted part is as likely) | rounds | cases | primers |
|---|---|---|---|---|
| `home`, `industrial` | 0.002 | 0.006 | 0.0024 | 0.0016 |
| `commercial`, `big` | 0.003 | 0.009 | 0.0036 | - |
| `farm` | 0.004 | 0.012 | 0.0048 | 0.0032 |
| `civic` | 0.001 | 0.003 | 0.0012 | - |
| `outdoor` | 0.05 | 0.15 | 0.06 | 0.04 |
| `police`, `military` | 0.1 | 0.25 | 0.12 | - |
| `gunshop` | 0.15 | 0.25 | 0.18 | 0.12 |

The guns are weighted by what was common on the US West Coast, and the ammunition of a place fits its guns. `civic` (schools, churches, hospitals) has civilian guns only. Every gun but the launchers names its own rounds (always) and spent cases (25 %) in `with`, in the amounts of the vessels' `companions`; they replace a loose find of the same group in that building. `outdoor`, `police`, `military` and `gunshop` come beside the broader kinds: a police station is also `civic`, and rolls both, still with at most one of each group.

**The server options** travel as world config floats named in `scaleBy` (they multiply the chance; a missing key counts as 1). `Restoration/RealWorldLoot.cs` writes them in `StartServerSide` and after every config reload, only when Real World is installed:

| key | value |
|---|---|
| `modernarsenal:ruinGunMult` | `RustedGunLoot ? RustedGunLootMult : 0` (guns and parts) |
| `modernarsenal:ruinAmmoMult` | the same times `RuinAmmoLootMult` (rounds, cases, primers) |
| `modernarsenal:ruinGunAmmoMult` | `RuinAmmoLootMult` alone, for the rounds and cases beside a gun (the gun's own roll has already counted the rest) |
| `modernarsenal:loot-<item path>` | 0 when this world does not give the item: the gun is in `DisabledGuns`, the item is past the gun era, it belongs to the other ammo mode (Simple Ammo), or it is a corroded round while special ammunition is off (`EnableAmmoTypes` or the world setting `maSpecialAmmo`) (a plain round while it is on). Removed otherwise, because the world config is saved with the world |

The file therefore lists every round four ways (corroded and plain, per caliber and per class), and each world uses one of them at the same rates. Unlike the loot vessels, a blocked gun's share is not passed on to the other guns: with a gun era of 1918 rusted guns are much rarer. Real World reads the keys once, in `InitWorldGenerator` (after every mod's `StartServerSide`), so a config reload counts there from the next server start.
