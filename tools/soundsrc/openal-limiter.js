// v052-gunfire: a sample-accurate model of OpenAL Soft 1.23.0's output limiter (the "device limiter"), used by loudness.js to bake the
// sound test's 300 % (three identical voices at volume 1, +9.54 dB) into the gunfire files, and by gunfire-report.js to compare.
//
// Source: OpenAL Soft 1.23.0, alc/alc.cpp CreateDeviceLimiter() and core/mastering.cpp (Compressor::Create / process):
//   AutoKnee, AutoAttack, AutoRelease, AutoPostGain, AutoDeclip all true; LookAheadTime 1 ms; HoldTime 2 ms; PreGain 0 dB; PostGain 0 dB;
//   Ratio infinity; Knee 0 dB; AttackTime 20 ms; ReleaseTime 200 ms; threshold = the output format's full scale (0 dBFS for float and
//   32-bit, 20 log10(32767/32768) = -0.0003 dB for 16-bit). The detector is linked across channels (max |x|), a 2 ms sliding-window peak
//   hold in the log domain read 1 ms ahead of the delayed signal, a gain computer with infinite ratio (AutoKnee forces slope -1, knee
//   2.5 x (deviation + estimate), which stays 0 at a 0 dBFS threshold), attack / release times scaled by the squared crest factor
//   (200 ms peak and RMS detectors: t_att = 2 x 20 ms / crest^2, t_rel = 2 x 200 ms / crest^2 - t_att, so a gunshot after quiet is
//   caught within a sample and released within a few ms), a 2 s gain-deviation average for the automatic post gain, and declipping
//   (the post gain is lowered whenever the delayed sample would still exceed the threshold).
// The model processes one channel (our files are mono; OpenAL links the channels, so a centred mono source behaves alike) at the file
// rate, sample by sample (OpenAL processes 1024-sample blocks with the same per-sample recursion, so block size does not matter).
// It starts from the state after 100 ms of silence, as in a quiet scene.
'use strict';

const LN10_20 = Math.log(10) / 20;

/**
 * @param {Float32Array|number[]} input mono samples, full scale 1.0
 * @param {number} sr sample rate
 * @param {object} [o] { thresholdDb: 0, lookAhead: 0.001, hold: 0.002, attack: 0.02, release: 0.2 }
 * @returns {{ out: Float32Array, gainDb: Float32Array, maxGrDb: number }} out is aligned with the input (the look-ahead delay removed)
 */
function limit(input, sr, o = {}) {
  const thresholdDb = o.thresholdDb ?? 0, lookAheadT = o.lookAhead ?? 0.001, holdT = o.hold ?? 0.002;
  const attackT = o.attack ?? 0.02, releaseT = o.release ?? 0.2;
  const L = Math.round(lookAheadT * sr), H = Math.round(holdT * sr);
  const threshold = thresholdDb * LN10_20;
  const slope = -1;                                  // AutoKnee: the compressor acts as a limiter
  const attack = Math.max(1, attackT * sr), release = Math.max(1, releaseT * sr);
  const aCrest = Math.exp(-1 / (0.2 * sr)), aAdp = Math.exp(-1 / (2 * sr));
  const cEst = threshold * -0.5 * slope;             // mGainEstimate
  const pre = Math.round(0.1 * sr);                   // warm-up: 100 ms of silence
  const n = input.length, total = pre + n + L;
  const x = new Float32Array(total);
  for (let i = 0; i < n; i++) x[pre + i] = input[i];

  // detector state
  let y2Peak = 0, y2Rms = 0;                         // mLastPeakSq, mLastRmsSq
  let y1 = 0, yL = 0, cDev = 0, postGain = 0, knee = 0;
  // sliding-window maximum of the log level over the last H samples (deque of indices)
  const raw = new Float32Array(total);               // log level per input index
  const held = new Float32Array(total);              // held (sliding maximum) log level per input index
  const dq = new Int32Array(total); let qh = 0, qt = 0;
  const logAbs = (v) => Math.log(Math.max(0.000001, Math.abs(v)));
  const out = new Float32Array(n), gainDb = new Float32Array(n);
  let maxGr = 0;
  // The compressor reads the level of the newest sample (index t) while the output is the sample delayed by L (index t - L).
  for (let t = 0; t < total; t++) {
    const xa = Math.abs(x[t]);
    const x2 = Math.min(1000000, Math.max(0.000001, xa * xa));
    y2Peak = Math.max(x2, x2 + aCrest * (y2Peak - x2));   // lerpf(x2, y2_peak, a) = x2 + a (y2_peak - x2)
    y2Rms = x2 + aCrest * (y2Rms - x2);
    const crest = y2Peak / y2Rms;
    let h;
    if (H > 1) {
      const lv = logAbs(x[t]);
      raw[t] = lv;
      while (qt > qh && raw[dq[qt - 1]] <= lv) qt--;
      dq[qt++] = t;
      while (dq[qh] <= t - H) qh++;
      h = raw[dq[qh]];
    } else h = logAbs(x[t]);
    held[t] = h;                                     // from here on: the held value of sample t (what the side chain stores)

    if (t < L) continue;                             // the delay line is still filling (silence)
    const tD = t - L;                                // sample being output
    knee = Math.max(0, 2.5 * (cDev + cEst));
    const kneeH = 0.5 * knee;
    const xOver = h - threshold;
    const yG = xOver <= -kneeH ? 0 : Math.abs(xOver) < kneeH ? (xOver + kneeH) * (xOver + kneeH) / (2 * knee) : xOver;
    const tAtt = 2 * attack / crest, aAtt = Math.exp(-1 / tAtt);
    const tRel = 2 * release / crest - tAtt, aRel = Math.exp(-1 / tRel);
    const xL = -slope * yG;
    y1 = Math.max(xL, xL + aRel * (y1 - xL));
    yL = y1 + aAtt * (yL - y1);
    cDev = -(yL + cEst) + aAdp * (cDev - -(yL + cEst));
    cDev = Math.max(cDev, held[tD] - yL - threshold - cEst);   // AutoDeclip: the side chain at the delayed position
    postGain = -(cDev + cEst);
    const g = Math.exp(postGain - yL);
    const k = tD - pre;
    if (k >= 0 && k < n) {
      out[k] = x[tD] * g;
      const gdb = 20 * Math.log10(g);
      gainDb[k] = gdb;
      if (-gdb > maxGr) maxGr = -gdb;
    }
  }
  return { out, gainDb, maxGrDb: maxGr };
}

/** The three-voice sum of the sound test at 300 %: n coherent copies at volume v each (amplitude n x v), as one signal. */
function voices(input, n, v) {
  const out = new Float32Array(input.length), k = n * v;
  for (let i = 0; i < input.length; i++) out[i] = input[i] * k;
  return out;
}

/** Hard clip at full scale (what a float output without a limiter would get from a clipping sink): the other bracket. */
function clip(input, ceiling = 1) {
  const out = new Float32Array(input.length);
  for (let i = 0; i < input.length; i++) out[i] = Math.max(-ceiling, Math.min(ceiling, input[i]));
  return out;
}

module.exports = { limit, voices, clip };
