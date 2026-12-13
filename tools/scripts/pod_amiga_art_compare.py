#!/usr/bin/env python3
"""Pools of Darkness: DOS (v1.10, VGA 256 colours) vs Amiga (v1.0, 32 colours) art by block id, per category
(docs/re/pod-amiga-art.md section 4).

Usage (run with ``python3 -I``; inputs are untrusted data):
    pod_amiga_art_compare.py DOSART ARTDIR [OUT.json] [--crops DIR]
DOSART is a PoD module's ``art/dos`` (``goldbox-import pod``); ARTDIR the output of ``goldbox-tools cotab-amiga-art``
on the Amiga disks (PNGs + inventory.json with each palette entry's ``rgb``).  Each Amiga picture is coloured the way
the program shows it: PIC, BIGPIC and SPRIT through the game palette with pens 1-3 and 19-31 from their own palette
entry (the dump's PNG palette), everything else through the game palette (``ALWAYS.TLB`` 0).  DOS animation frames are
composed (frame i = PNG i XOR the base frame); a sprite tile k is compared with DOS frame k at minus its offsets.

Per category: ``mad`` the mean absolute difference per channel (0-255) of the RGB colours over the Amiga's drawn
pixels; ``close`` the share within 12 per channel on average; ``purity`` the share of pixels whose Amiga pen is the
most common one for their DOS colour (1.0: the same drawing, recoloured); ``dcol`` / ``acol`` the mean count of
distinct colours per picture on each side.  With --crops, side-by-side PNGs (DOS left, Amiga right, 2x) of a few
pictures per category.  Needs Pillow and numpy.
"""
import collections
import json
import os
import sys

import numpy as np
from PIL import Image

OWN = ('PIC.TLB', 'BIGPIC.TLB', 'SPRIT.TLB')
CATS = [('8X8D.TLB', '8x8d', 1, 'wall'), ('8X8DA.TLB', '8x8d', 0, 'wall'), ('BACK.TLB', 'back', 1, 'wall'),
        ('SKYGRND.TLB', 'skygrnd', 0, 'wall'), ('PIC.TLB', 'pic', 1, 'picture'), ('BIGPIC.TLB', 'bigpic', 1, 'picture'),
        ('CPIC.TLB', 'cpic', 1, 'icon'), ('CHEAD.TLB', 'chead', 0, 'icon'), ('CBODY.TLB', 'cbody', 0, 'icon'),
        ('COMSPR.TLB', 'comspr', 0, 'icon'), ('SPRIT.TLB', 'sprit', 1, 'sprite'),
        ('DUNGCOM.TLB', 'dungcom', 0, 'combatGround'), ('WILDCOM.TLB', 'wildcom', 0, 'combatGround')]


def rgb_table(hexstr):
    return np.array([int(hexstr[i:i + 2], 16) for i in range(0, 192, 2)] + [255, 0, 255]).reshape(-1, 3)


def main(argv):
    crops = None
    if '--crops' in argv:
        k = argv.index('--crops')
        crops = argv[k + 1]
        argv = argv[:k] + argv[k + 2:]
    dosart, dump = argv[0], argv[1]
    out = argv[2] if len(argv) > 2 else None
    inv = json.load(open(os.path.join(dump, 'inventory.json')))
    game = rgb_table([e for e in inv if e['library'] == 'ALWAYS.TLB' and e['kind'] == 'Palette'][0]['rgb'])
    groups = collections.defaultdict(list)
    for e in inv:
        if e['kind'] != 'Palette' and e['png']:
            groups[(e['library'], e['ids'].split('/')[1])].append(e)

    def amiga(e):
        im = Image.open(os.path.join(dump, e['png']))
        pal = np.array(im.getpalette()[:99]).reshape(-1, 3)
        return np.array(im), (pal if e['library'] in OWN else game)

    def dos_frames(cont, bank, bid):
        j = os.path.join(dosart, cont, str(bank), f'{bid}.json')
        if not os.path.exists(j):
            return None
        d = json.load(open(j))
        if d.get('animation'):
            ims = [Image.open(os.path.join(dosart, cont, str(bank), str(bid), f'{k}.png')) for k in range(len(d['frames']))]
            b = d.get('baseFrame', 0)
            base = np.array(ims[b])
            return [((np.array(im) ^ base) if k != b else base, np.array(im.getpalette()).reshape(-1, 3)) for k, im in enumerate(ims)]
        im = Image.open(os.path.join(dosart, cont, str(bank), f'{bid}.png'))
        a, pal = np.array(im), np.array(im.getpalette()).reshape(-1, 3)
        h = d['frames'][0]['height']
        return [(a[i * h:(i + 1) * h], pal) for i in range(a.shape[0] // h)]

    summary = {}
    for lib, cont, bank, cat in CATS:
        ids = sorted({k[1] for k in groups if k[0] == lib}, key=lambda s: (len(s), s))
        stats, nodos, other, shown = [], [], [], 0
        for i in ids:
            tiles, df = groups[(lib, i)], dos_frames(cont, bank, i)
            if df is None:
                nodos.append(i)
                continue
            if len(df) != len(tiles):
                other.append(f'{i}: {len(tiles)} v {len(df)}')
                continue
            for t, (dix, dpal) in zip(tiles, df):
                aix, apal = amiga(t)
                if cat == 'sprite':  # the tile at minus its offsets in DOS's frame
                    full = np.full(dix.shape, 32, dtype=aix.dtype)
                    oy, ox = -t['rowOffset'], -t['columnOffset']
                    full[oy:oy + aix.shape[0], ox:ox + aix.shape[1]] = aix
                    aix = full
                if aix.shape != dix.shape:
                    other.append(f'{i}: {aix.shape} v {dix.shape}')
                    continue
                m = aix != 32
                if m.sum() == 0:
                    continue
                dist = np.abs(dpal[dix][m].astype(int) - apal[aix][m].astype(int)).sum(1)
                pairs = collections.Counter(zip(dix[m].tolist(), aix[m].tolist()))
                best = collections.defaultdict(int)
                for (dd, _), c in pairs.items():
                    best[dd] = max(best[dd], c)
                stats.append(dict(n=int(m.sum()), mad=dist.mean() / 3, close=(dist <= 36).mean(),
                                  purity=sum(best.values()) / m.sum(), dcol=len(set(dix[m].tolist())), acol=len(set(aix[m].tolist()))))
                if crops and shown < 2 and (dix.shape[0] >= 24 or lib.startswith('8X8D')):
                    os.makedirs(crops, exist_ok=True)
                    dimg = dpal[dix].astype('uint8')
                    aimg = apal[aix].astype('uint8')
                    if lib.startswith('8X8D'):
                        dimg, aimg = dimg[:8 * 16], aimg[:8 * 16]
                    pair = np.concatenate([dimg, np.zeros((dimg.shape[0], 4, 3), 'uint8'), aimg], 1)
                    Image.fromarray(pair).resize((pair.shape[1] * 2, pair.shape[0] * 2), Image.NEAREST).save(
                        os.path.join(crops, f'{cont}-{i}.png'))
                    shown += 1
        agg = {}
        if stats:
            n = sum(s['n'] for s in stats)
            agg = {k: round(sum(s[k] * s['n'] for s in stats) / n, 3) for k in ('mad', 'close', 'purity')}
            agg.update(dcol=round(float(np.mean([s['dcol'] for s in stats])), 1),
                       acol=round(float(np.mean([s['acol'] for s in stats])), 1), pictures=len(stats))
        summary[lib] = dict(category=cat, ids=len(ids), only_amiga=nodos, other_shape=other, **agg)
        print(f"{lib:12} {cat:12} {json.dumps(summary[lib])}")
    if out:
        json.dump(summary, open(out, 'w'), indent=1)


if __name__ == '__main__':
    main(sys.argv[1:])
