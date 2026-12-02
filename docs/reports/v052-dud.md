# v052-dud: 40 mm dud feedback

## Finding
A ModDB player reported M79 grenades that sometimes do not explode. By design: the M406 fuze arms after a per-round 14-27 m of flight (`Arming`, `LauncherConfig.ArmingMinM/MaxM`). An unarmed impact in `MAEntityGrenade40.Finish` already played a sound and spawned particles, but the sound (`explosive/grenade40-dud`) was a quiet thunk at -32 LUFS (range 24) and the particles were 6 small dark cubes, easy to miss. The RPG-7 rocket has no arming distance (nothing to change). M79 and M203 share the round, so both are covered.

## Changes
- `MAEntityGrenade40.Finish` (server): dud now plays the new clink (range 32, via `ExplosiveSounds.PlayAt`, which sends each client in range its own copy) and `SpawnDudPuff` (14 grey quads rising for 1.6 s plus 8 dark chips). Behaviour unchanged: the round breaks, no item, no blast, no bridge noise. Contact damage unchanged.
- `HintShooter`: the first dud per player per server session sends a chat notification (`grenade40-dud-hint`, uses the configured arming range). `DudHint.ShouldShow` (LauncherRules.cs) holds the once-per-uid rule.
- Sound: `explosive/grenade40-dud1..2` are now synthesized (`tools/ballistics/gen-bayonet-sounds.js`: dull thunk, tick, five inharmonic steel partials, smaller second tink; CC0, no third-party material). The old sourced file and its recipe are removed; the path `grenade40-dud` still resolves to the variants, so the sound test catalog entries (M79 and M203 rows in K panel) and SoundTuning keys keep working. Loudness class `dud impact` -32 -> -26 LUFS (`loudness.js`; `--check` OK). SOUNDS.md and CREDITS-SOUNDS.md updated by hand (running `process.js --docs` without the downloads rewrites unrelated sections, so it was not used; `docs.js` was updated to match).
- Lang: `docs/lang-keys-v052-dud.json` plus machine-drafted translations in de, fr, es-419, es-es, pl, pt-br, ru, zh-cn.
- Test: `Dud_hint_is_shown_once_per_player` (751 tests pass).

## Evidence
Checks: loudness --check OK, check-guide-links 0 broken, test-ballistics OK, build OK, boot test errors=0, validate-json/refs/completeness PASS. `lang-coverage` fails only for 221 keys that also fail on the base (my key is not among them).
In-game capture: not done. The AutoShot harness does not fire launchers, and sound is muted there, so the puff and clink are verified by code and boot only. The sound has not been auditioned by ear.

## Remaining
- Listen to the clink in the K sound test and adjust gain (SoundTuning) if needed.
- The hint set lives in memory per server run (resets on restart); fine for "once per session".
