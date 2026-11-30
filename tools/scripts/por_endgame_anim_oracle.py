#!/usr/bin/env python3
"""The end-game animation GAME.OVR 0x206A3 run by the program itself (unicorn, EGA model: por_draw_emu.py), for
GoldBox.Client's EndGameAnimationProgramTests (training.md "End game").

Usage: python3 -I por_endgame_anim_oracle.py GAMEDIR OUT.json.gz        (needs unicorn 2.x)

0x206A3(column, row, block, loops) loads FINAL<disk> block `block` (the loader 0x2E170, kind 2; DS:5376 = 5, the end
game's disk), draws frame 1 opaque (START 0x53B1, flags 0) and shows it (START 0x6192), then on every pass draws the
current frame with the frame draw 0x2E0CE (flag 1) and reads the time (START 0x7CCF); once more than (speed + 3) x the
frame's delay hundredths have passed (speed DS:49E2) the next frame comes, after the last frame frame 1 and a loop
counted; it ends when the count reaches `loops`.

The clock: the Dos unit's GetTime (0A32:00A2, under START 0x7CCF) is trapped and answered from a BIOS tick count that
moves half a tick per call, converted as DOSBox-X's INT 21h 2Ch does (hundredths = 5 x ticks x 65536 / 59659). Each
0x2E0CE call is logged (frame entry, tick). Out: the frame changes with the tick of each, the tick of the last time
read (the end), the number of passes, and the
88 x 88 screen region at the animation's cell after the end (the last frame shown).

Nothing from the game is stored by this script; the fixture (private) holds pixels from the player's files.
"""
import gzip
import json
import random
import struct
import sys

from por_draw_oracle import Oracle, bg, hx

ANIM = 0x206A3
FRAME = 0x2E0CE
GETTIME = (0xA32, 0x0A2)
BASE = 20000   # the BIOS tick count at the start (about 18 minutes past midnight: no hour change in a case)
SPEED = 0x49E2
DISK = 0x5376
TRAPS = ['S:B1BF GetMem 0AF8:023F (arena)', 'S:B1D4 FreeMem 0AF8:0254 (no-op)', 'S:A32B Dos.Intr 0A32:000B (INT 10h logged)',
         'S:8736 DAX block read 0802:0716 (served from the game files)', 'S:8A94 key flush 0899:0104 (no-op)',
         'S:B238 MaxAvail 0AF8:02B8 (arena free bytes)', 'S:A3C2 Dos.GetTime 0A32:00A2 (a BIOS tick clock, half a tick a call)',
         'O:2E0CE logged at entry (runs)']


class Clock:
    def __init__(self):
        self.half = 0
        self.last = 0

    def ticks(self):
        return self.half // 2

    def gettime(self, e):
        self.last = self.ticks()
        t = self.last + BASE
        h = 5 * t * 65536 // 59659
        hund, sec = h % 100, h // 100
        vals = [hund, sec % 60, (sec // 60) % 60, sec // 3600]   # Sec100, Second, Minute, Hour
        for k, v in enumerate(vals):
            off, seg = e.arg(4 * k), e.arg(4 * k + 2)
            e.wb(seg * 16 + off, struct.pack('<H', v))
        self.half += 1
        e.pop_ret(16)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    o = Oracle(gamedir)
    e = o.e
    clock = Clock()
    e.trap_start(*GETTIME, clock.gettime)
    log = []

    def frame(em):
        off, seg = em.arg(0), em.arg(2)
        log.append((seg * 16 + off, clock.last))  # the tick of the time read that chose this frame
    e.trap_ovr(FRAME, frame)
    rng = random.Random(206)
    cases = []
    plan = [(b, s, l) for b in (2, 7, 8) for s in (0, 1, 4, 9) for l in (1, 2)]
    plan += [(2, 4, 15), (7, 4, 15), (8, 4, 1)]   # as the end game calls them (speed 4)
    for block, speed, loops in plan:
        buf = o.fresh()
        e.set_dsb(DISK, 5)
        e.set_dsb(SPEED, speed)
        e.wb(e.ds(0x6ABE), bytes(0x42))
        col, row = (3, 5) if block == 2 else (3, 1)
        seed = rng.randrange(1000)
        screen = bg(320, 200, seed)
        e.ega.set_screen(screen, 0)
        e.ega.set_screen(screen, 0x2000)
        e.write_pixels(buf, 0, bytes(screen[(y + 8) * 320 + 8 + x] for y in range(168) for x in range(168)))
        log.clear()
        clock.half = 0
        clock.last = 0
        e.call(ANIM, [col, row, block, loops])
        # entries -> frame numbers, in the order first drawn
        order = []
        for p, _ in log:
            if p not in order:
                order.append(p)
        changes = []
        last = None
        for p, t in log:
            f = order.index(p)
            if f != last:
                changes.append([f, t])
                last = f
        scr = e.ega.screen(0)
        x0, y0 = col * 8, row * 8
        region = bytes(scr[(y0 + y) * 320 + x0 + x] if y0 + y < 200 and x0 + x < 320 else 0
                       for y in range(88) for x in range(88))
        cases.append(dict(block=block, speed=speed, loops=loops, column=col, row=row, seed=seed, frames=len(order),
                          passes=len(log), changes=changes, end_tick=clock.last, last=hx(region)))
    with gzip.open(out, 'wt') as f:
        json.dump(dict(traps=TRAPS, cases=cases), f, separators=(',', ':'))
    print('%d cases' % len(cases), [(c['block'], c['speed'], c['loops'], c['frames'], len(c['changes'])) for c in cases[:4]])


if __name__ == '__main__':
    main()
