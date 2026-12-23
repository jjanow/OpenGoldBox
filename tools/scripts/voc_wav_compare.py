#!/usr/bin/env python3
"""Find a VOC file's digitized effects in a recording, by script (docs/re/sound.md section 16.4).

    python3 -I voc_wav_compare.py SFXDQ.VOC RECORDING.wav [RENDER_PREFIX]

Each effect behind a marker (8-bit PCM or Creative 4-bit ADPCM) is decoded twice, with the half step added to every
difference and without it, brought to the recording's rate by holding each sample, and slid over the recording: the best
normalised correlation (1 = the same wave), its time, the level (recording / effect) and how often it stands above 0.8.
RENDER_PREFIX: our own files PREFIX<marker+3>.wav (goldbox-tools dqk-sound, named by sound word) must equal the first
decoding. Needs numpy.
"""
import sys
import wave

import numpy as np


def adpcm4(b, half):
    v, step, out = b[0], 0, [b[0]]
    for x in b[1:]:
        for n in (x >> 4, x & 15):
            m = n & 7
            d = (m << step) + ((1 << step) >> 1 if half else 0)
            v = min(255, max(0, v - d if n & 8 else v + d))
            out.append(v)
            step = min(step + 1, 3) if m >= 5 else max(step - 1, 0) if m == 0 else step
    return np.array(out, float)


def effects(f):
    at, marker = f[0x14] | f[0x15] << 8, None
    while at + 4 <= len(f) and f[at]:
        size, d = int.from_bytes(f[at + 1:at + 4], 'little'), at + 4
        if f[at] == 4:
            marker = f[d] | f[d + 1] << 8
        elif f[at] == 1 and marker is not None:
            body, rate = f[d + 2:d + size], 1e6 / (256 - f[d])
            yield marker, rate, f[d + 1], body
            marker = None
        at = d + size


def correlate(rec, tpl):
    """Normalised correlation at every start: the mean is taken off both, over the effect's length."""
    n, size = len(tpl), 1 << int(np.ceil(np.log2(len(rec) + len(tpl))))
    t = tpl - tpl.mean()
    c = np.fft.irfft(np.fft.rfft(rec, size) * np.conj(np.fft.rfft(t, size)), size)[:len(rec) - n + 1]
    s, q = np.cumsum(np.r_[0, rec]), np.cumsum(np.r_[0, rec * rec])
    var = (q[n:] - q[:-n]) - (s[n:] - s[:-n]) ** 2 / n
    tt = t @ t
    loud = var > 0.01 * tt * np.median(np.abs(rec[rec != 0])) ** 2 / max(t.std(), 1) ** 2 if rec.any() else var > 0
    r = np.where(loud & (var > 1), c / np.sqrt(np.maximum(var, 1) * tt), 0)
    return r, c / tt


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    voc = open(argv[1], 'rb').read()
    w = wave.open(argv[2])
    rate = w.getframerate()
    rec = np.frombuffer(w.readframes(w.getnframes()), '<i2').reshape(-1, w.getnchannels()).mean(axis=1)
    print('word  with half step: r at s, level, times found | without: r at s')
    for marker, r, codec, body in effects(voc):
        line, first = [], None
        for half in (True, False):
            x = adpcm4(body, half) if codec == 1 else np.array(list(body), float)
            first = x if first is None else first
            tpl = x[(np.arange(int(len(x) * rate / r)) * r / rate).astype(int)] - 128
            c, gain = correlate(rec, tpl)
            at, found, left = int(c.argmax()), 0, c.copy()
            while half and left.max() > 0.8:
                p = int(left.argmax())
                found += 1
                left[max(0, p - len(tpl) // 2):p + len(tpl) // 2] = 0
            line.append(f'{c[at]:.3f} at {at / rate:6.2f}' + (f', level {gain[at]:5.1f}, {found:2d} x' if half else ''))
        same = ''
        if len(argv) == 4:
            o = wave.open(f'{argv[3]}{marker + 3}.wav')
            ours = np.frombuffer(o.readframes(o.getnframes()), '<i2') / 256 + 128
            same = ' | render the same' if np.array_equal(ours, first) else ' | RENDER DIFFERS'
        print(f'{marker + 3:4d}  ' + ' | '.join(line) + same)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
