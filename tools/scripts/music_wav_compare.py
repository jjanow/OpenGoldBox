#!/usr/bin/env python3
"""Compare two recordings of the same music by script (not by ear): docs/re/sound.md section 9.5 "AdLib check".

Usage: python3 -I music_wav_compare.py REFERENCE.wav RENDER.wav [OTHER_RENDER.wav]

16-bit WAVs, any rate, mono or stereo (averaged). Each is trimmed at its first sound (RMS over 10 ms above 5 % of its
peak); then, over the common length (at most 60 s):
- the music span of each (first to last 10 ms frame above RMS 50);
- the onset curves (positive log-RMS steps, 10 ms frames, the first 0.5 s skipped) cross-correlated over tempo ratios
  0.990..1.010 and lags of +-200 ms, and the onset peaks (above the 98th percentile) matched within 30 ms;
- the long-term spectrum in semitone bands A2..B7 (dB, each normalised to its total): correlation, the strongest bands
  and the mean band difference below / above 880 Hz.
With a third file, the ten bands where the two renders differ most, and which of them the reference is closer to.
"""
import sys
import wave

import numpy as np


def load(path):
    w = wave.open(path)
    r, n = w.getframerate(), w.getnchannels()
    x = np.frombuffer(w.readframes(w.getnframes()), dtype='<i2').astype(float).reshape(-1, n).mean(1)
    return x / 32768, r


def frames(x, r, hop=0.01):
    h = int(r * hop)
    n = len(x) // h
    return np.sqrt((x[:n * h].reshape(n, h) ** 2).mean(1))


def start(e):
    return int(np.argmax(e > e.max() * 0.05))


def onsets(e):
    d = np.diff(np.log(e + 1e-4))
    d[d < 0] = 0
    d[:50] = 0
    return d


def bands(x, r, s, secs):
    seg = x[int(s * r): int((s + secs) * r)]
    nfft = 1 << 15
    spec = np.zeros(nfft // 2 + 1)
    for i in range(0, len(seg) - nfft, nfft // 2):
        spec += np.abs(np.fft.rfft(seg[i:i + nfft] * np.hanning(nfft))) ** 2
    f = np.fft.rfftfreq(nfft, 1 / r)
    edges = 110 * 2 ** ((np.arange(64) - 0.5) / 12)
    out = np.array([spec[(f >= edges[k]) & (f < edges[k + 1])].sum() for k in range(63)])
    return 10 * np.log10(out / out.sum() + 1e-12)


def hz(k):
    return 110 * 2 ** (k / 12)


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    a, ra = load(argv[1])
    b, rb = load(argv[2])
    ea, eb = frames(a, ra), frames(b, rb)
    for name, e in (('reference', ea), ('render', eb)):
        on = np.nonzero(e > 50 / 32768)[0]
        print('%s: music from %.2f s to %.2f s (%.2f s)' % (name, on[0] / 100, on[-1] / 100, (on[-1] - on[0]) / 100))
    sa, sb = start(ea), start(eb)
    n = min(len(ea) - sa, len(eb) - sb, 6000)
    oa, ob = onsets(ea[sa:sa + n]), onsets(eb[sb:sb + n])
    best = None
    for ratio in np.arange(0.990, 1.01001, 0.0005):
        idx = np.arange(len(ob)) * ratio
        idx = idx[idx < len(ob) - 1]
        obr = np.interp(idx, np.arange(len(ob)), ob)
        for lag in range(-20, 21):
            s1 = oa[max(0, lag):]
            s2 = obr[max(0, -lag):]
            m = min(len(s1), len(s2))
            c = np.corrcoef(s1[:m], s2[:m])[0, 1]
            if best is None or c > best[0]:
                best = (c, ratio, lag)
    print('onset curves: correlation %.3f at tempo ratio render/reference %.4f, lag %+d ms' %
          (best[0], best[1], best[2] * 10))

    def peaks(o):
        thr = np.percentile(o, 98)
        return np.array([i for i in range(1, len(o) - 1) if o[i] > thr and o[i] >= o[i - 1] and o[i] > o[i + 1]])
    pa, pb = peaks(oa), peaks(ob) / best[1] + best[2]
    hit = sum(1 for p in pa if len(pb) and np.min(np.abs(pb - p)) <= 3)
    print('onset peaks: reference %d, render %d; reference peaks with a render peak within 30 ms: %d (%.0f%%)' %
          (len(pa), len(pb), hit, 100 * hit / max(1, len(pa))))
    secs = n / 100 - 1
    ba, bb = bands(a, ra, sa / 100, secs), bands(b, rb, sb / 100, secs)
    print('semitone bands A2..B7: correlation %.3f; mean |difference| below / above 880 Hz %.1f / %.1f dB' %
          (np.corrcoef(ba, bb)[0, 1], np.abs(bb - ba)[:36].mean(), np.abs(bb - ba)[36:].mean()))
    print('strongest bands, reference:', ' '.join('%.0f' % hz(k) for k in np.argsort(ba)[-5:][::-1]))
    print('strongest bands, render:   ', ' '.join('%.0f' % hz(k) for k in np.argsort(bb)[-5:][::-1]))
    if len(argv) == 4:
        c, rc = load(argv[3])
        bc = bands(c, rc, start(frames(c, rc)) / 100, secs)
        k = np.argsort(np.abs(bb - bc))[-10:]
        print('the 10 bands where the renders differ most (Hz: render / other render / reference, dB):')
        for i in sorted(k):
            print('  %6.0f: %6.1f %6.1f %6.1f' % (hz(i), bb[i], bc[i], ba[i]))
        print('mean |reference - render| %.1f dB, |reference - other render| %.1f dB over those bands' %
              (np.abs(ba - bb)[k].mean(), np.abs(ba - bc)[k].mean()))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
