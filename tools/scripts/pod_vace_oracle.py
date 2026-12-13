#!/usr/bin/env python3
"""Pools of Darkness v1.10: VACE's frame decoder, the VGA driver's own routine run under unicorn (docs/re/pod-vace.md).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    pod_vace_oracle.py GAMEDIR > vace_frames.json
    pod_vace_oracle.py GAMEDIR --png OUTDIR      (every frame of INTRO and FINAL as decoded, for looking at)

The routine: VGA.DRV entry 53 (`vgadrv:6733`, VACE's DS:07E6), called far with (window, 0, row offset 0, flags 0,
sequence far pointer, frame) on window 0 = the 320 x 200 screen at A000:0000 (the driver's window tables
CS:00BD.. seeded as VACE's window open leaves them for mode 13h). Every frame of INTRO.BMA and FINAL.BMA is drawn
in file order onto the screen the earlier frames left (no fades or clears between: this checks the decoder, not the
script), by the driver and by this file's decoder; the screens must be equal byte for byte after each frame.

Output: JSON {"INTRO": [sha256 of the 64,000-byte screen after frame 0, 1, ...], "FINAL": [...]}: hashes only,
nothing from the game is stored.
"""
import hashlib
import json
import os
import struct
import sys
import zlib


def sequences(bma):
    """The BMA's sequences: [u32 size][u16 frames][u32 offset x frames] then the frames; offsets from the sequence's
    start. Returns a list of (sequence start, [frame start ...])."""
    o, out = 0, []
    while o < len(bma):
        size, cnt = struct.unpack_from('<IH', bma, o)
        offs = struct.unpack_from('<%dI' % cnt, bma, o + 6)
        out.append((o, [o + f for f in offs]))
        o += size
    if o != len(bma):
        raise ValueError('sequence sizes overrun the file')
    return out


def draw(bma, p, scr):
    """One frame onto the 320 x 200 byte screen (vgadrv:6850..69e9, the unclipped path): u16 width, u16 height
    (skipped), then rows: a row byte (FFh ends the frame), spans [u16 x, bit 15 = the row's last span][u8 width]
    [u8 data length][packets]; a packet byte c: odd = a run of (c >> 1) + 1 copies of the next byte, even = (c >> 1)
    + 1 literal bytes."""
    p += 4
    while True:
        y = bma[p]
        p += 1
        if y == 0xFF:
            return
        while True:
            xw, = struct.unpack_from('<H', bma, p)
            w, n = bma[p + 2], bma[p + 3]
            p += 4
            x, end = xw & 0x7FFF, p + n
            d = y * 320 + x
            while p < end:
                c = bma[p]
                p += 1
                k = (c >> 1) + 1
                if c & 1:
                    scr[d:d + k] = bytes([bma[p]]) * k
                    p += 1
                else:
                    scr[d:d + k] = bma[p:p + k]
                    p += k
                d += k
            if d != y * 320 + x + w:
                raise ValueError('span width mismatch at 0x%x' % p)
            if xw & 0x8000:
                break


def driver_check(game, name):
    from unicorn import Uc, UC_ARCH_X86, UC_MODE_16
    from unicorn.x86_const import UC_X86_REG_SS, UC_X86_REG_SP, UC_X86_REG_CS, UC_X86_REG_IP, UC_X86_REG_DS, UC_X86_REG_ES
    drv = open(os.path.join(game, 'VGA.DRV'), 'rb').read()
    bma = open(os.path.join(game, name + '.BMA'), 'rb').read()
    dseg, bseg, sseg, vseg = 0x1000, 0x3000, 0x9000, 0xA000
    mu = Uc(UC_ARCH_X86, UC_MODE_16)
    mu.mem_map(0, 0x100000)
    mu.mem_write(dseg * 16, drv)
    # Window 0: segment A000, x 0..319, y 0..199, flags 0 (the tables the window open fills; vgadrv:6740..677e).
    for base, v in ((0xBD, vseg), (0x2BD, 0), (0x4BD, 0), (0x6BD, 0), (0x8BD, 319), (0xABD, 199), (0xCBD, 0)):
        mu.mem_write(dseg * 16 + base, struct.pack('<H', v))
    mu.mem_write(0xFFFFF, b'\xf4')
    scr, hashes = bytearray(64000), []
    for start, frames in sequences(bma):
        size, = struct.unpack_from('<I', bma, start)
        mu.mem_write(bseg * 16, bma[start:start + size])
        for k, p in enumerate(frames):
            sp = 0xFF00
            args = [0, 0, 0, 0, 0, bseg, k]
            mu.mem_write(sseg * 16 + sp, struct.pack('<HH', 0xFFFF, 0xF000) + b''.join(struct.pack('<H', a) for a in args))
            for reg, v in ((UC_X86_REG_SS, sseg), (UC_X86_REG_SP, sp), (UC_X86_REG_CS, dseg), (UC_X86_REG_IP, 0x6733),
                           (UC_X86_REG_DS, 0), (UC_X86_REG_ES, 0)):
                mu.reg_write(reg, v)
            mu.emu_start(dseg * 16 + 0x6733, 0xFFFFF, count=5_000_000)
            draw(bma, p, scr)
            got = bytes(mu.mem_read(vseg * 16, 64000))
            if got != bytes(scr):
                raise SystemExit('%s frame %d: the driver and the decoder differ' % (name, len(hashes)))
            hashes.append(hashlib.sha256(got).hexdigest())
    return hashes


def png(path, pix, pal):
    raw = b''.join(b'\0' + bytes(c for i in pix[y * 320:(y + 1) * 320] for c in pal[i]) for y in range(200))

    def ch(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xFFFFFFFF)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + ch(b'IHDR', struct.pack('>IIBBBBB', 320, 200, 8, 2, 0, 0, 0))
                           + ch(b'IDAT', zlib.compress(raw)) + ch(b'IEND', b''))


def pngs(game, out):
    """Every frame as the script shows it (palette from op 2, the screen cleared at op 11), 6-bit levels as v << 2 | v >> 4."""
    for name in ('INTRO', 'FINAL'):
        acf = open(os.path.join(game, name + '.ACF'), 'rb').read()
        bma = open(os.path.join(game, name + '.BMA'), 'rb').read()
        flat = [p for _, fr in sequences(bma) for p in fr]
        pal, scr, fi, i = [(0, 0, 0)] * 256, bytearray(64000), 0, 0
        while i < len(acf):
            n, op = acf[i], acf[i + 1]
            w = [acf[i + 2 + k] | acf[i + 3 + k] << 8 for k in range(0, n - 2, 2)]
            i += n
            if op == 2:
                pal[w[0] >> 8] = (w[0] & 0xFF, w[1] >> 8, w[1] & 0xFF)
            elif op == 3:
                draw(bma, flat[fi], scr)
                png(os.path.join(out, '%s_%03d.png' % (name, fi)), scr,
                    [tuple(v << 2 | v >> 4 for v in e) for e in pal])
                fi += 1
            elif op == 11:
                scr = bytearray(64000)
            elif op == 1:
                break


if __name__ == '__main__':
    if len(sys.argv) > 3 and sys.argv[2] == '--png':
        pngs(sys.argv[1], sys.argv[3])
    else:
        json.dump({n: driver_check(sys.argv[1], n) for n in ('INTRO', 'FINAL')}, sys.stdout, indent=0)
        sys.stdout.write('\n')
