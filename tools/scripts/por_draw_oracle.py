#!/usr/bin/env python3
"""START's picture primitives (segment 0464) run by the program itself under unicorn with an EGA card model
(por_draw_emu.py), for GoldBox.Client's DrawProgramTests (por-art-formats.md "DOS drawing primitives").

Usage: python3 -I por_draw_oracle.py GAMEDIR OUT.json[.gz]       (needs unicorn 2.x)

Every case runs in EGA mode (DS:4A1E = 1) with DS:5370 = 1 (the start-up 0xEA01 sets it once; clipping on) unless the
section says otherwise. Pictures are built by the program's own block read START 0x4751 (→ 0x6ACE allocate, 0x48E5
decode, 0x4640 mask) from generated DaxBlocks; the off-screen buffer DS:4A20 (168 x 168) and the scratch record DS:4A24
(24 x 24) are allocated by 0x6ACE with the start-up's arguments (0x0E68F / 0x0E6A7). Backgrounds are the pattern
`bg(x, y, seed) = (7x + 13y + 5 seed + (x·y mod 11)) & 15`, which the test computes too. Sections:

- palette: START 0x704D (register, colour) for 0..15 x 0..15 and GAME.OVR 0x3083F / 0x3081D in video modes 0, 1, 2:
  the INT 10h calls (Dos.Intr trapped: AX, BX).
- fill: START 0x6C72 (column, row, columns, rows, colour, CGA map, buffer) on the buffer.
- block: START 0x53B1 (column, cell row, item, flags, picture, buffer): flags bit 0 masked, bit 2 the background under
  the picture saved into DS:4A24 first; the buffer rows the picture covers, whether any other row changed, and the
  scratch bytes.
- mirror: START 0x5C07 (source, destination) on a record of the same size (0x6ACE): pixels and mask (EGA: 0x5AC4).
- piece: START 0x4F14 (column, row, item, flag, picture, buffer) with 8 x 8 items read as 0x32270 reads 8X8D
  (see-through colour 13, mask on).
- cell: START 0x5F91 (column, cell row, picture) to EGA page 0 (A000).
- flush: pictures drawn into the buffer (0x53B1) or rectangles filled (0x6C72), then START 0x6192: EGA page 0, the
  dirty-row table after.

Nothing from the game is stored: the output holds only generated inputs and what the routines computed.
"""
import gzip
import json
import random
import struct
import sys

from por_draw_emu import DrawEmu, encode_block, BUFFER, DIRTY

SCRATCH = 0x4A24
ALLOC = (0x464, 0x248E)       # START 0x6ACE
FILL = (0x464, 0x2632)        # START 0x6C72
BLOCK = (0x464, 0x0D71)       # START 0x53B1
MIRROR = (0x464, 0x15C7)      # START 0x5C07
PIECE = (0x464, 0x08D4)       # START 0x4F14
CELL = (0x464, 0x1951)        # START 0x5F91
FLUSH = (0x464, 0x1B52)       # START 0x6192
FLASH = (0x464, 0x2A0D)       # START 0x704D
W = 168


def bg(w, h, seed):
    return bytes((7 * x + 13 * y + 5 * seed + (x * y) % 11) & 15 for y in range(h) for x in range(w))


def hx(px):
    return ''.join('%x' % p for p in px)


def rnd_items(rng, w8, h, n, zero=0.3):
    out = []
    for _ in range(n):
        out.append(bytes(0 if rng.random() < zero else rng.randrange(16) for _ in range(w8 * 8 * h)))
    return out


class Oracle:
    def __init__(self, gamedir):
        self.e = DrawEmu(gamedir)

    def fresh(self):
        e = self.e
        e.reset_heap()
        e.set_dsb(0x4A1E, 1)
        e.set_dsb(0x5370, 1)
        e.call(ALLOC, [0xA8, 0x15, 1, 0, e.dseg, BUFFER])
        e.call(ALLOC, [0x18, 0x03, 1, 0, e.dseg, SCRATCH])
        # the start-up's table set-up (0x0E6C4–0x0E6FE): no dirty rows, spans reset
        e.wb(e.ds(DIRTY), bytes(0xA8))
        e.wb(e.ds(0x4AD0), bytes(0x150))
        e.wb(e.ds(0x4C20), b'\xff' * 0x150)
        e.wb(e.ds(0x4D70), bytes(0x150))
        for y in range(200):
            e.set_dsw(0x5050 + 2 * y, y * 40)
        return e.ptr_at(e.ds(BUFFER))

    def headers(self):
        e = self.e
        return e.rb(e.ptr_at(e.ds(BUFFER)), 0x17) + e.rb(e.ptr_at(e.ds(SCRATCH)), 0x17)

    def dirty(self):
        return [i for i in range(W) if self.e.dsb(DIRTY + i)]

    # ---- palette ----
    def palette(self):
        e = self.e
        out = []
        for reg in range(16):
            for col in range(16):
                e.int10.clear()
                e.call(FLASH, [reg, col])
                out.append(dict(routine='704D', reg=reg, colour=col, int10=[list(c) for c in e.int10]))
        for mode in (0, 1, 2):
            for name, off in (('3081D', 0x3081D), ('3083F', 0x3083F)):
                e.set_dsb(0x4A1E, mode)
                e.int10.clear()
                e.call(off)
                out.append(dict(routine=name, mode=mode, int10=[list(c) for c in e.int10]))
        return out

    # ---- fill ----
    def fill(self, rng, n):
        e = self.e
        out = []
        for i in range(n):
            buf = self.fresh()
            seed = rng.randrange(1000)
            e.write_pixels(buf, 0, bg(W, W, seed))
            c = rng.randrange(-5, 23)
            r = rng.randrange(0, 168)  # rows are not clipped above 0 (no caller passes one); below 168 they are
            w = rng.randrange(1, 14)
            h = rng.randrange(1, 60)
            col = rng.randrange(16)
            hd = self.headers()
            e.call(FILL, [c, r, w, h, col, e.dseg, 0x260A, buf >> 4, 0])
            if self.headers() != hd:
                raise RuntimeError('fill wrote outside the buffer: %r' % ((c, r, w, h),))
            out.append(dict(seed=seed, col=c, row=r, w=w, h=h, colour=col, after=hx(e.record(buf)['pics'][0]),
                            dirty=self.dirty()))
        return out

    # ---- block ----
    def block(self, rng, n):
        e = self.e
        out = []
        for i in range(n):
            buf = self.fresh()
            small = rng.random() < 0.3
            w8 = rng.randrange(1, 4) if small else rng.randrange(1, 12)
            h = rng.randrange(1, 25) if small else rng.randrange(1, 90)
            items = rnd_items(rng, w8, h, rng.randrange(1, 4))
            maskload = rng.random() < 0.8
            rec, _ = e.load_block(encode_block(w8, h, rng.randrange(-3, 4), rng.randrange(-3, 4), items),
                                  colour=0, mask=1 if maskload else 0)
            seed = rng.randrange(1000)
            before = bg(W, W, seed)
            e.write_pixels(buf, 0, before)
            x = rng.randrange(-w8 - 2, 23)
            y = rng.randrange(-(h // 8) - 3, 23)
            item = rng.randrange(len(items))
            flags = rng.choice([0, 1, 1, 4, 5, 5]) if small else rng.choice([0, 1])
            e.wb(e.ptr_at(e.ds(SCRATCH)) + 0x17, bytes(24 * 3 * 4))
            hd = self.headers()
            e.call(BLOCK, [x, y, item, flags, rec >> 4, 0, buf >> 4, 0])
            if self.headers() != hd:
                raise RuntimeError('block wrote outside the buffer: %r' % ((x, y, w8, h),))
            after = e.record(buf)['pics'][0]
            r0, r1 = max(0, y * 8), min(W, y * 8 + h)
            other = any(after[k] != before[k] for k in range(W * W) if not (r0 <= k // W < r1))
            case = dict(w8=w8, h=h, items=[hx(p) for p in items], maskload=maskload, seed=seed, x=x, y=y, item=item,
                        flags=flags, r0=r0, r1=r1, rows=hx(after[r0 * W:r1 * W]) if r1 > r0 else '',
                        other_rows_changed=other, dirty=self.dirty())
            if flags & 4:
                sc = e.ptr_at(e.ds(SCRATCH))
                case['scratch'] = e.rb(sc + 0x17, 24 * 3 * 4).hex()
            out.append(case)
        return out

    # ---- mirror ----
    def mirror(self, rng, n):
        e = self.e
        out = []
        for i in range(n):
            self.fresh()
            w8 = rng.randrange(1, 6)
            h = rng.randrange(1, 40)
            items = rnd_items(rng, w8, h, 1)
            maskload = rng.random() < 0.7
            src, _ = e.load_block(encode_block(w8, h, 0, 0, items), colour=0, mask=1 if maskload else 0)
            slot = e.alloc_big(4)
            e.call(ALLOC, [h, w8, 1, 1 if maskload else 0, slot >> 4, 0])
            dst = e.ptr_at(slot)
            e.call(MIRROR, [src >> 4, 0, dst >> 4, 0])  # Pascal order (source, destination)
            r = e.record(dst)
            out.append(dict(w8=w8, h=h, pixels=hx(items[0]), maskload=maskload, after=hx(r['pics'][0]),
                            mask=''.join(str(b) for b in r['masks'][0]) if r['masks'] else ''))
        return out

    # ---- piece ----
    def piece(self, rng, n):
        e = self.e
        out = []
        for i in range(n):
            buf = self.fresh()
            nitems = rng.randrange(1, 6)
            items = []
            for _ in range(nitems):
                items.append(bytes(13 if rng.random() < 0.35 else rng.randrange(16) for _ in range(64)))
            maskload = True  # the only loader of 8X8D, 0x32270, reads with colour 13 and the mask (flag 1)
            rec, _ = e.load_block(encode_block(1, 8, 0, 0, items), colour=13, mask=1)
            seed = rng.randrange(1000)
            before = bg(W, W, seed)
            e.write_pixels(buf, 0, before)
            col = rng.randrange(0, 21)
            row = rng.randrange(0, 21)
            item = rng.randrange(nitems)
            flag = rng.choice([0, 1, 1])
            e.call(PIECE, [col, row, item, flag, rec >> 4, 0, buf >> 4, 0])
            after = e.record(buf)['pics'][0]
            out.append(dict(items=[hx(p) for p in items], maskload=maskload, seed=seed, col=col, row=row, item=item,
                            flag=flag, after=hx(after), dirty=self.dirty()))
        return out

    # ---- cell ----
    def cell(self, rng, n):
        e = self.e
        out = []
        for i in range(n):
            self.fresh()
            w8 = rng.randrange(1, 12)
            h = rng.randrange(1, 80)
            items = rnd_items(rng, w8, h, rng.randrange(1, 3))
            rec, _ = e.load_block(encode_block(w8, h, 0, 0, items), colour=0, mask=rng.choice([0, 1]))
            seed = rng.randrange(1000)
            e.ega.set_screen(bg(320, 200, seed))
            x = rng.randrange(0, 41 - w8)
            y = rng.randrange(0, (200 - h) // 8 + 1)
            e.call(CELL, [x, y, rec >> 4, 0])
            out.append(dict(w8=w8, h=h, items=[hx(p) for p in items], seed=seed, x=x, y=y,
                            screen=hx(e.ega.screen(0))))
        return out

    # ---- flush ----
    def flush(self, rng, n):
        e = self.e
        out = []
        for i in range(n):
            buf = self.fresh()
            seed = rng.randrange(1000)
            screen = bg(320, 200, seed)
            e.ega.set_screen(screen, 0)
            e.ega.set_screen(screen, 0x2000)
            window = bytes(screen[(y + 8) * 320 + 8 + x] for y in range(W) for x in range(W))
            e.write_pixels(buf, 0, window)
            draws = []
            for _ in range(rng.randrange(0, 5)):
                if rng.random() < 0.4:
                    d = dict(kind='fill', col=rng.randrange(-2, 21), row=rng.randrange(0, 168),
                             w=rng.randrange(1, 10), h=rng.randrange(1, 40), colour=rng.randrange(16))
                    d['w'] = max(d['w'], 1 - d['col'])  # reaching into the buffer, as the pictures below
                    e.call(FILL, [d['col'], d['row'], d['w'], d['h'], d['colour'], e.dseg, 0x260A, buf >> 4, 0])
                else:
                    w8 = rng.randrange(1, 8)
                    h = rng.randrange(1, 60)
                    items = rnd_items(rng, w8, h, 1)
                    rec, _ = e.load_block(encode_block(w8, h, 0, 0, items), colour=0, mask=1)
                    # a picture wholly outside the buffer (above it, or x = 21) leaves span entries that make the
                    # next flush copy wrong ranges (por-art-formats.md "DOS drawing primitives"); only pictures that reach into the buffer here
                    y = rng.randrange(-2, 21)
                    while y * 8 + h <= 0:
                        y = rng.randrange(-2, 21)
                    d = dict(kind='block', w8=w8, h=h, pixels=hx(items[0]), x=rng.randrange(-2, 21), y=y,
                             flags=rng.choice([0, 1]))
                    e.call(BLOCK, [d['x'], d['y'], 0, d['flags'], rec >> 4, 0, buf >> 4, 0])
                draws.append(d)
            dirty_before = self.dirty()
            e.call(FLUSH)
            out.append(dict(seed=seed, draws=draws, dirty_before=dirty_before, dirty_after=self.dirty(),
                            screen=hx(e.ega.screen(0)), back=hx(e.ega.screen(0x2000))))
        return out


TRAPS = ['S:B1BF GetMem 0AF8:023F (arena)', 'S:B1D4 FreeMem 0AF8:0254 (no-op)', 'S:A32B Dos.Intr 0A32:000B (INT 10h logged)',
         'S:8736 DAX block read 0802:0716 (served from generated blocks)', 'S:8A94 key flush 0899:0104 (no-op)', 'S:B238 MaxAvail 0AF8:02B8 (arena free bytes)']


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    o = Oracle(gamedir)
    rng = random.Random(64)
    res = dict(traps=TRAPS, planes=o.e.planes_table())
    res['palette'] = o.palette()
    res['fill'] = o.fill(rng, 300)
    res['block'] = o.block(rng, 400)
    res['mirror'] = o.mirror(rng, 200)
    res['piece'] = o.piece(rng, 300)
    res['cell'] = o.cell(rng, 60)
    res['flush'] = o.flush(rng, 60)
    res['ega_registers'] = sorted(o.e.ega.regs_used)
    with (gzip.open(out, 'wt') if out.endswith('.gz') else open(out, 'w')) as f:
        json.dump(res, f, separators=(',', ':'))
    print({k: len(v) for k, v in res.items() if isinstance(v, list)})


if __name__ == '__main__':
    main()
