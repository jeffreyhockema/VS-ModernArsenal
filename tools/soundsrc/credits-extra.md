<!-- Hand-maintained credit entries for sounds NOT produced by tools/soundsrc (synthesized UI/gore sounds etc.). docs.js appends this file to CREDITS-SOUNDS.md. -->

### weapon/headshot.ogg (0.32 s)
- Synthesized (decaying sine partials at 2637 / 3951 / 5274 Hz) by `tools/soundgen/gen-feedback.js`; no third-party material. Mono 44.1 kHz, peak -8 dBFS, Ogg Vorbis q5.

### weapon/killconfirm.ogg (0.22 s)
- Synthesized (two short decaying tone pairs, 880/1318 Hz then 660/990 Hz) by `tools/soundgen/gen-feedback.js`; no third-party material. Mono 44.1 kHz, peak -8 dBFS, Ogg Vorbis q5.

### gore/*.ogg (flesh-hit1-4, flesh-heavy1-3, headshot-burst1-2, sever1-2, gib-splat1-3, gib-land1-3, ichor-hit1-3, metal-hit1-3, wood-hit1-3, wood-splinter1-2, steel-ding1-3, steel-topple1-2, gel-burst1-2, melon-burst1-2, drip1-3)
- Synthesized (filtered noise, swept sines, modal partials) by `tools/gore/gen-sounds.js`; no third-party material. Mono 44.1 kHz, peaks -3..-10 dBFS, Ogg Vorbis q5.

### weapon/bullet-crack1-3, bullet-whiz1-2, ricochet1-3
- Synthesized (shock-wave N-wave with ground slap-back, Doppler-falling hiss, impact tick with a falling tumbling whine) by `tools/ballistics/gen-sounds.js`; no third-party material. Mono 44.1 kHz, Ogg Vorbis q5, levelled by `tools/soundsrc/loudness.js`.
