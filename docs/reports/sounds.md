# Sounds report

- Generator: `tools/soundgen/gen.js` (pure Node DSP: biquad filters, pitch-dropping sine thumps, detuned-mode metallic pings, Freeverb-style reverb, tanh soft-clip). Seeded per file name, so output is deterministic.
- Output: 78 mono 44.1 kHz Ogg Vorbis files in `ModernArsenal/assets/modernarsenal/sounds/{weapon,explosive,block}/`. Verified with ffprobe: all mono, 44100 Hz, non-empty.
- Guns: crack + body thump + metallic click + reverb tail; 3 variants each with pitch +/-4% and tail variation. Durations scale from about 0.5 s (SMG) to 2.2 s (Barrett, with sub thump). RPG: swept-band whoosh + launch thump.
- Everything normalised to -1 dBFS except tinnitus (-12 dB), hitmarker (-8 dB), rocket-loop (-3 dB, crossfaded loop).
- Limitations: synthesized, so mechanical sounds are stylised; replace with recordings when available (see `docs/SOUNDS.md`). Not auditioned by ear, only measured (peak/duration).
- `tools/soundgen/manifest.json` holds per-file duration/peak/RMS.
