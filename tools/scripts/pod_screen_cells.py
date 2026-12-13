#!/usr/bin/env python3
"""Pools of Darkness v1.10: the text cells of a DOSBox-X EGA screen (s176 lane M2, PodStartMenuScreenTests).

    python3 -I pod_screen_cells.py SHOT.bin > SHOT.txt      (SHOT.bin from ega_screen.py; GOLDBOX_POD_DIR set)

Each 8 x 8 cell of the 320 x 200 picture is matched (any one colour of the cell as the background, the rest as ink)
with the glyphs of the font 8X8D0 block 201; the font folds case (glyph = letter code & 0x1F for letters, codes
0x20-0x3F as they are), so letters come out upper case. Output: "NN|" + 40 cells for each row that is not blank;
'?' an unmatched cell (pictures, frames), ' ' a single-colour cell.

    python3 -I pod_screen_cells.py --colours SHOT.bin > SHOT.txt     (s176 lane M3, PodMenuScreenTests)

adds after each row a line "NN:" + 40 cells of two hex digits, ink then paper (EGA colour indexes; ".." for an
unmatched cell; a single-colour cell gives its colour as paper and 0 as ink).
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dax import DaxFile  # noqa

def font():
    d = DaxFile(os.path.join(os.environ['GOLDBOX_POD_DIR'], '8X8D0.DAX'))
    b = dict(d.blocks())[201]
    return [b[i:i + 8] for i in range(0, len(b), 8)]

def masks(glyphs):
    out = {}
    for gi, g in enumerate(glyphs):
        bits = tuple((g[r] >> (7 - c)) & 1 for r in range(8) for c in range(8))
        out.setdefault(bits, gi)
    return out

def read(path, mapping, colours=None):
    px = open(path, 'rb').read()
    assert len(px) == 320 * 200
    lines = []
    for row in range(25):
        s = ''
        c = ''
        for col in range(40):
            cell = [px[(row * 8 + y) * 320 + col * 8 + x] for y in range(8) for x in range(8)]
            cols = set(cell)
            if len(cols) == 1:
                s += ' '
                c += '0%x' % cell[0]
                continue
            best = None
            for bg in cols:
                bits = tuple(0 if p == bg else 1 for p in cell)
                if bits in mapping:
                    best = mapping[bits]
                    ink = [p for p in cell if p != bg]
                    c += '%x%x' % (ink[0], bg) if len(set(ink)) == 1 else '..'
                    break
            if best is None:
                c += '..'
            s += '?' if best is None else (chr(0x40 + best) if best < 32 else chr(best) if best < 64 else '#')
        lines.append(s)
        if colours is not None:
            colours.append(c)
    return lines

if __name__ == '__main__':
    g = font()
    m = masks(g)
    want = sys.argv[1] == '--colours'
    cs = [] if want else None
    for i, l in enumerate(read(sys.argv[-1], m, cs)):
        if l.strip():
            print('%2d|%s' % (i, l))
            if want:
                print('%2d:%s' % (i, cs[i]))
