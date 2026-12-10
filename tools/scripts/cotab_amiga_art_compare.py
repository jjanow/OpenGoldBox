#!/usr/bin/env python3
"""Curse of the Azure Bonds: DOS (v1.3 DAX) vs Amiga (v1.0 TLB) art, by library (docs/re/cotab-amiga-art.md §5).

Usage (run with ``python3 -I``; inputs are untrusted data):
    cotab_amiga_art_compare.py DOSDIR ARTDIR [OUT.json]
DOSDIR is the unpacked Curse DOS folder (GOLDBOX_COTAB_DIR); ARTDIR the output of
``goldbox-tools cotab-amiga-art`` (PNGs + inventory.json).  For each Amiga library it lists the
block ids on each side (ids only on one side, DOS ids found in several numbered files) and, for
every pair of the same size, the share of the Amiga picture's drawn pixels whose colour, reduced
to the nearest EGA colour through the PNG's palette, equals the DOS pixel.  DOS animation frames
after the first are XOR deltas over the first (0 = unchanged); Amiga frames after the first are
masked overlays on it: both are compared as the composed frame.  Needs Pillow.
"""
import collections
import glob
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gbpic  # noqa: E402
from PIL import Image  # noqa: E402

# (Amiga disk folder, library, DOS file prefix; numbered files 1-6 when the prefix is followed by a digit)
LIBS = [("DISKB", "BODY.TLB", "BODY"), ("DISKB", "HEAD.TLB", "HEAD"), ("DISKB", "CBODY.TLB", "CBODY"),
        ("DISKB", "CHEAD.TLB", "CHEAD"), ("DISKB", "CPIC.TLB", "CPIC"), ("DISKB", "PIC.TLB", "PIC"),
        ("DISKB", "BIGPIC.TLB", "BIGPIC"), ("DISKB", "SPRIT.TLB", "SPRIT"), ("DISKB", "8X8D.TLB", "8X8D"),
        ("DISKA", "8X8D.TLB", "8X8D1"), ("DISKB", "TILES.TLB", "TILES"), ("DISKB", "DUNGCOM.TLB", "DUNGCOM"),
        ("DISKB", "WILDCOM.TLB", "WILDCOM"), ("DISKB", "RANDCOM.TLB", "RANDCOM"), ("DISKA", "COMSPR.TLB", "COMSPR"),
        ("DISKA", "SKY.TLB", "SKY"), ("DISKB", "TITLE.TLB", "TITLE")]


def dos_blocks(dosdir, prefix):
    """id -> [(file stem, [Image])] in file order."""
    res = collections.OrderedDict()
    for f in sorted(glob.glob(os.path.join(dosdir, prefix + "*.DAX"))):
        stem = os.path.basename(f)[:-4]
        rest = stem[len(prefix):]
        if rest and not rest.isdigit():
            continue
        for bid, _plat, imgs in gbpic.decode_file(f):
            res.setdefault(bid, []).append((stem, imgs))
    return res


def ega_map(png):
    """PNG palette index -> nearest EGA colour (16 = clear)."""
    pal = Image.open(png).getpalette()[:48]
    return [min(range(16), key=lambda e: sum((pal[i * 3 + c] - gbpic.EGA[e][c]) ** 2 for c in range(3)))
            for i in range(16)] + [16]


def amiga_frames(artdir, rows):
    """Composed frames (EGA indices, 16 = clear) for one id's Amiga tiles: overlays after the first go on the first."""
    out, base = [], None
    for r in rows:
        im = Image.open(os.path.join(artdir, r["png"]))
        m = ega_map(os.path.join(artdir, r["png"]))
        px = [m[v] for v in im.get_flattened_data()]
        if base is not None and r["kind"] == "Sparse" and (im.width, im.height) == base[0]:
            px = [b if v == 16 else v for b, v in zip(base[1], px)]
        else:
            base = ((im.width, im.height), px)
        out.append((im.width, im.height, px))
    return out


def dos_frames(imgs):
    out, base = [], None
    for i, im in enumerate(imgs):
        px = list(im.pix)
        if i > 0 and im.delay is not None and base is not None and (im.w, im.h) == base[0]:
            px = [b ^ v for b, v in zip(base[1], px)]
        elif i == 0:
            base = ((im.w, im.h), px)
        out.append((im.w, im.h, px))
    return out


def main(argv):
    if len(argv) < 3:
        print(__doc__.split("\n\n")[1])
        return 2
    dosdir, artdir = argv[1], argv[2]
    rows = json.load(open(os.path.join(artdir, "inventory.json")))
    report = {}
    for disk, lib, prefix in LIBS:
        rs = [r for r in rows if r["disk"] == disk and r["library"] == lib and r["png"]]
        dos = dos_blocks(dosdir, prefix)
        am = collections.OrderedDict()
        for r in rs:
            ids = [i for i in r["ids"].split("/")[1:] if i != "-"]
            am.setdefault(int(ids[0]) if ids else None, []).append(r)
        am_ids = [k for k in am if k is not None]
        if am_ids:
            pairs = [(i, am[i], dos[i][0][1]) for i in am_ids if i in dos]
        else:
            pairs = [(None, am[None], [im for v in dos.values() for im in v[0][1]])]
        scores = []
        for i, alist, dlist in pairs:
            for k, (a, d) in enumerate(zip(amiga_frames(artdir, alist), dos_frames(dlist))):
                if a[:2] != d[:2]:
                    continue
                drawn = [(p, q) for p, q in zip(a[2], d[2]) if p != 16]
                if drawn:
                    scores.append((i, k, round(sum(p == q for p, q in drawn) / len(drawn), 3)))
        line = {"amiga_tiles": len(rs), "amiga_ids": len(am_ids), "dos_ids": len(dos),
                "only_amiga": sorted(set(am_ids) - set(dos)) if am_ids else [],
                "only_dos": sorted(set(dos) - set(am_ids)) if am_ids else [],
                "dos_ids_in_several_files": {str(k): [s for s, _ in v] for k, v in dos.items() if len(v) > 1},
                "pairs_same_size": len(scores)}
        if scores:
            vals = sorted(s for *_, s in scores)
            line.update(match_median=vals[len(vals) // 2], match_min=vals[0],
                        exact=sum(v == 1.0 for v in vals), worst=sorted(scores, key=lambda t: t[2])[:3])
        report[f"{disk}/{lib}"] = line
        print(f"{disk}/{lib}: {line['amiga_tiles']} tiles, ids {line['amiga_ids']} vs DOS {line['dos_ids']}; "
              f"only Amiga {line['only_amiga']}, only DOS {line['only_dos']}; {line['pairs_same_size']} same-size pairs"
              + (f", match median {line['match_median']} min {line['match_min']}, exact {line['exact']}" if scores else ""))
    if len(argv) > 3:
        with open(argv[3], "w") as f:
            json.dump(report, f, indent=1)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
