#!/usr/bin/env python3
"""Fight-screen grabs and cell lookups for DOSBox-X / Client compares (SotSB s157; any Curse-engine game).

Run with ``python3 -I``; needs python3-xlib, numpy and Pillow. Only ever point it at a private Xvfb display.

    sotsb_frame_cells.py grab :N dosbox|client OUT.npz SECONDS   frames reduced to 320 x 200 EGA indices, kept when changed
    sotsb_frame_cells.py seq DOSBOX.npz CLIENT.npz               the distinct frames of two grabs in order, each DOSBox-X
                                                                  frame matched to its closest Client frame (pixels that
                                                                  differ; 0 = equal); Client frames with no twin listed
    sotsb_frame_cells.py lookup DOSBOX.npz CLIENT.npz            every 24 x 24 cell of the 7 x 7 map window of each
                                                                  DOSBox-X fight frame looked up among the Client's fight
                                                                  cells and their mirrors (facing); misses per frame

The DOSBox-X window is 640 x 400 under its menu bar (halved), the Client's 960 x 600 (divided by 3). A fight frame is
one whose map window is at least 30 % colour 8 (SotSB's ground). The randomness of the two runs differs, so a cell
missing in the lookup is looked at (a missile or a cursor box over it is expected), not counted as a difference.
"""
import sys
import time

import numpy as np

EGA = np.array([(0, 0, 0), (0, 0, 170), (0, 170, 0), (0, 170, 170), (170, 0, 0), (170, 0, 170), (170, 85, 0),
                (170, 170, 170), (85, 85, 85), (85, 85, 255), (85, 255, 85), (85, 255, 255), (255, 85, 85),
                (255, 85, 255), (255, 255, 85), (255, 255, 255)])


def reduce(im, side, height):
    im = im[height - 400::2, 0:640:2] if side == 'dosbox' else im[1:600:3, 1:960:3]
    return ((im[:, :, None, :] - EGA[None, None]) ** 2).sum(-1).argmin(-1).astype(np.uint8)


def grab(disp, side, out, secs):
    from Xlib import X, display
    d = display.Display(disp)
    name = 'DOSBox' if side == 'dosbox' else 'Gold Box'

    def find(w):
        for c in w.query_tree().children:
            n = c.get_wm_name() or ''
            n = n.decode('latin-1') if isinstance(n, bytes) else n
            if name in n and c.get_geometry().width >= 320:
                return c
            r = find(c)
            if r is not None:
                return r
        return None

    w = find(d.screen().root)
    g = w.get_geometry()
    frames, times, prev = [], [], None
    t0 = time.time()
    while time.time() - t0 < secs:
        raw = w.get_image(0, 0, g.width, g.height, X.ZPixmap, 0xFFFFFFFF)
        im = np.frombuffer(raw.data, np.uint8).reshape(g.height, g.width, 4)[:, :, 2::-1].astype(int)
        idx = reduce(im, side, g.height)
        if prev is None or (idx != prev).any():
            frames.append(idx)
            times.append(time.time() - t0)
            prev = idx
    np.savez_compressed(out, frames=np.array(frames), times=np.array(times))
    print(len(frames), 'frames')


def cells(a, ox=8, oy=8):
    return {(c, r): a[oy + 24 * r:oy + 24 * r + 24, ox + 24 * c:ox + 24 * c + 24] for r in range(7) for c in range(7)}


def fight(a):
    return (a[8:176, 8:176] == 8).mean() > 0.3


def lookup(dfile, cfile):
    seen = set()
    for a in np.load(cfile)['frames']:
        if fight(a):
            for v in cells(a).values():
                seen.add(v.tobytes())
                seen.add(np.ascontiguousarray(v[:, ::-1]).tobytes())
    n = 0
    for i, a in enumerate(np.load(dfile)['frames']):
        if not fight(a):
            continue
        n += 1
        miss = [k for k, v in sorted(cells(a).items()) if v.tobytes() not in seen]
        if miss:
            print(i, miss)
    print(n, 'DOSBox-X fight frames')


def seq(dfile, cfile):
    def distinct(path):
        z = np.load(path)
        out = []
        for f, t in zip(z['frames'], z['times']):
            if not out or (out[-1][0] != f).any():
                out.append((f, t))
        return out
    d, c = distinct(dfile), distinct(cfile)
    print('dosbox', len(d), 'client', len(c))
    for i, (f, t) in enumerate(d):
        j = min(range(len(c)), key=lambda k: int((c[k][0] != f).sum()))
        n = (c[j][0] != f)
        rows = f' rows {n.nonzero()[0].min()}-{n.nonzero()[0].max()}' if n.any() else ''
        print(f'd{i} t={t:.2f} -> c{j} t={c[j][1]:.2f} differ {int(n.sum())}{rows}')
    for j, (f, t) in enumerate(c):
        if all((f != g).any() for g, _ in d):
            print(f'c{j} t={t:.2f} has no DOSBox-X twin')


if __name__ == '__main__':
    if len(sys.argv) == 6 and sys.argv[1] == 'grab':
        grab(sys.argv[2], sys.argv[3], sys.argv[4], float(sys.argv[5]))
    elif len(sys.argv) == 4 and sys.argv[1] == 'seq':
        seq(sys.argv[2], sys.argv[3])
    elif len(sys.argv) == 4 and sys.argv[1] == 'lookup':
        lookup(sys.argv[2], sys.argv[3])
    else:
        print(__doc__)
        sys.exit(2)
