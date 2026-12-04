<!-- Hand-maintained credit entries for sounds NOT produced by tools/soundsrc (synthesized UI/gore sounds etc.). docs.js appends this file to CREDITS-SOUNDS.md. -->

### weapon/headshot.ogg (0.32 s)
- Synthesized (decaying sine partials at 2637 / 3951 / 5274 Hz) by `tools/soundgen/gen-feedback.js`; no third-party material. Mono 44.1 kHz, peak -8 dBFS, Ogg Vorbis q5.

### weapon/killconfirm.ogg (0.22 s)
- Synthesized (two short decaying tone pairs, 880/1318 Hz then 660/990 Hz) by `tools/soundgen/gen-feedback.js`; no third-party material. Mono 44.1 kHz, peak -8 dBFS, Ogg Vorbis q5.

### gore/*.ogg (flesh-hit1-4, flesh-heavy1-3, headshot-burst1-2, sever1-2, gib-splat1-3, gib-land1-3, ichor-hit1-3, metal-hit1-3, wood-hit1-3, steel-ding1-3, steel-topple1-2, gel-burst1-2, melon-burst1-2, drip1-3)
- Synthesized (filtered noise, swept sines, modal partials) by `tools/gore/gen-sounds.js`; no third-party material. Mono 44.1 kHz, peaks -3..-10 dBFS, Ogg Vorbis q5.

### weapon/bullet-crack1-3, bullet-whiz1-2, ricochet1-3
- Synthesized (shock-wave N-wave with ground slap-back, Doppler-falling hiss, impact tick with a falling tumbling whine) by `tools/ballistics/gen-sounds.js`; no third-party material. Mono 44.1 kHz, Ogg Vorbis q5, levelled by `tools/soundsrc/loudness.js`.

### weapon/distant-pistol1-2, distant-rifle1-2, distant-heavy1-2 (v06 distant gunshots)
- Derived (no new third-party material) by `tools/soundgen/gen-hearing.js` from the mod's own gunshot masters: low-passed (about 0.4 to 1.5 kHz), pitched slightly down, a train of decaying echoes added, 12 ms attack, cosine fade-out, peak-normalized, then loudness-matched by `tools/soundsrc/loudness.js`. Mono 44.1 kHz, Ogg Vorbis q5.
- distant-pistol1 from m1911-fire1 and distant-pistol2 from m9-fire1: The Free Firearm Sound Library, 1911 and Walther PPQ recordings (Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney; uploaded to OpenGameArt by bart; CC0 1.0; https://opengameart.org/content/the-free-firearm-sound-library).
- distant-rifle1 from m4a1-fire1 (AR-15) and distant-rifle2 from ak47-fire2 (AK-47): the same library, CC0 1.0.
- distant-heavy1 from barrett-fire1 (Mosin Nagant and Springfield 1917 recordings of the same library, CC0 1.0). distant-heavy2 from rpg7-fire1: "cannon_01" of 25 CC0 bang / firework SFX (rubberduck, CC0 1.0, https://opengameart.org/node/92774), "Muffled Distant Explosion" (NenadSimic, CC0 1.0, https://opengameart.org/content/muffled-distant-explosion) and "swish-7" of the Swishes Sound Pack (artisticdude, CC0 1.0, https://opengameart.org/content/swishes-sound-pack).

### weapon/ear-ring.ogg (1.60 s)
- Synthesized (four sine partials at 3150 / 3190 / 4800 / 6200 Hz with a slow beat, soft attack, exponential tail) by `tools/soundgen/gen-hearing.js`; no third-party material. Mono 44.1 kHz, peak -14 dBFS, Ogg Vorbis q5.

### weapon/bayonet-swish1-2, bayonet-stab1-2, bayonet-break1 (v06 bayonet)
- Synthesized (band-limited noise whoosh with a slight pitch glide; a dull low thud plus a short wet noise burst; a bright inharmonic ring plus a click) by `tools/ballistics/gen-bayonet-sounds.js`; no third-party material. Mono 44.1 kHz, Ogg Vorbis q5 (+bitexact).

### world/bird-flush1-2, bird-alarm1-2 (v052 world reacts)
- Synthesized (overlapping trains of band-limited noise wing claps at 8 to 13 Hz over a leaf rustle; falling sawtooth caws through two formant filters; a run of rising chirps) by `tools/soundgen/gen-world.js`; no third-party material. Mono 44.1 kHz, Ogg Vorbis q5 (+bitexact), levelled by `tools/soundsrc/loudness.js`.
### world/echo-pistol, echo-rifle, echo-heavy (v052 terrain echoes)
- Derived (no new third-party material) by `tools/soundgen/gen-world.js` from the mod's own gunshot masters (m1911-fire1, m4a1-fire1, barrett-fire1: see the distant shots above for their sources, all CC0 1.0): pitched down, hard low-passed (about 0.4 to 0.85 kHz), a short train of echoes, 20 ms attack, cosine fade-out, loudness-matched by `tools/soundsrc/loudness.js`. Mono 44.1 kHz, Ogg Vorbis q5.

### weapon/brass-ring1-3, brass-tick1-3, brass-thud1-3, brass-plop1-2, hull-clack1-2, hull-tock1-2, hull-dull1-2, impact-snap1-3 (v052 underfire)
- Synthesized (inharmonic decaying partials of a struck brass case with bounces; a dry wooden knock; low-passed thumps; a rising bubble; two-resonance hollow plastic hull; a high-passed noise crack with a small pop) by `tools/ballistics/gen-underfire-sounds.js`; no third-party material (CC0 like the other generated sounds). Mono 44.1 kHz, Ogg Vorbis q5 (+bitexact), levelled by `tools/soundsrc/loudness.js`.

### weapon/bipod-deploy1-2, bipod-fold1-2 (v052 heavy weapons: bipods)
- Synthesized (a short band-limited spring scrape, a high-passed noise latch click with inharmonic steel partials, a low sine thunk of the yoke and feet settling; folded: the click first, a lighter scrape and a small tap) by `tools/ballistics/gen-heavy-sounds.js`; no third-party material. Mono 44.1 kHz, Ogg Vorbis q5 (+bitexact), levelled by `tools/soundsrc/loudness.js` (handling class).

### weapon/bayonet-wood1-3, bayonet-soil1-2, bayonet-stone1-3, bayonet-metal1-2 (v052-gaps: the bayonet striking a block)
- Synthesized (a high noise tick for the point; a band-passed hollow body with a low knock for wood; a low-passed thud with grit for soil; a granular band-noise skid with a faint blade ring for stone; inharmonic clank partials over a scrape for metal) by `tools/ballistics/gen-bayonet-sounds.js`; no third-party material. Mono 44.1 kHz, Ogg Vorbis q5 (+bitexact), levelled by `tools/soundsrc/loudness.js` (class 'bayonet block hit', -29 LUFS-M).
