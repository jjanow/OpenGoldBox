#!/usr/bin/env python3
"""Champions of Krynn v1.2 oracle kit, shared by the CoK lanes (s219): run one of the program's own routines under
unicorn (por_emu.py) on records and DS cells the caller sets up, and read back what it changed.

Usage (as a module, from a script in tools/scripts; run with ``python3 -P -E``, unicorn 2.x is in the user site):

    from cok_oracle import CokEmu
    e = CokEmu()                          # START.EXE + GAME.OVR from $GOLDBOX_COK_DIR (or CokEmu(game_dir))
    e.set_randseed(1234)                  # TP RandSeed, CoK's DS:43AE (PoR's por_emu default is DS:4428)
    ptrs = e.place([rec1, rec2], current=0)   # 0x199-byte records, linked by +0x17F; head DS:609A, current DS:6096
    r = e.run(0x15B5D, args=[...], ds=[(0x7197, 1)])   # far call of a GAME.OVR file offset (or (seg, off) in START)
    r['ax'], r['dx'], r['recs'] (per record [[offset, new byte], ...]), r['ds'] ([[DS offset, new byte], ...]),
    r['seed'] (RandSeed after the call)

    e.trap_ovr(OFF, CokEmu.ret(nargs_bytes, ax))   # routines that draw, wait or play: trap them (por_emu)

The record link bytes (+0x17F..+0x182) are rewritten by ``place`` and left out of ``recs``. ``Emu.arg`` /
``pop_ret`` / ``alloc`` / ``dsb`` / ``set_dsb`` and the rest of por_emu stay available.

As a script: the example oracle, the end-of-round enemy hit-point percentage ``tpov_0088:2df3`` (GAME.OVR 0x17B5D,
DS:7197; Curse's tpov_008d partner, PoR 0x15074 ``FightRules.UpdateHostileHpPercent``) on random lists:

    python3 -P -E cok_oracle.py [GAMEDIR] OUT.json

Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x199          # a CoK record (docs/re/cok-records.md)
NEXT = 0x17F         # far pointer to the next record (offset, segment)
HEAD = 0x609A        # DS: the party / combat list head
CUR = 0x6096         # DS: the current record
RANDSEED = 0x43AE    # DS: TP RandSeed (START.EXE's Random: mov ax,[43AE] / mov bx,[43B0] / mul cs:8405h)


class CokEmu(Emu):
    def __init__(self, game=None):
        game = game or os.environ.get('GOLDBOX_COK_DIR')
        if not game:
            raise SystemExit('no CoK folder: pass GAMEDIR or set GOLDBOX_COK_DIR')
        with open(os.path.join(game, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(os.path.join(game, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        super().__init__(start, ovr)
        self.ptrs = []
        self.placed = []

    def randseed(self):
        return self.dsw(RANDSEED) | self.dsw(RANDSEED + 2) << 16

    def set_randseed(self, v):
        self.set_dsw(RANDSEED, v & 0xFFFF)
        self.set_dsw(RANDSEED + 2, (v >> 16) & 0xFFFF)

    def rec_lin(self, i):
        seg, off = self.ptrs[i]
        return seg * 16 + off

    def place(self, recs, current=0, reset=True):
        """Copy the records into fresh memory, link them in order, set the list head and the current record.
        Returns their (seg, off) pointers. reset: start the private heap over (earlier allocations are lost)."""
        if reset:
            self.reset_heap()
        self.ptrs = [self.alloc(REC) for _ in recs]
        for i, r in enumerate(recs):
            if len(r) != REC:
                raise ValueError('record %d is %d bytes, not 0x199' % (i, len(r)))
            nxt = self.ptrs[i + 1] if i + 1 < len(recs) else (0, 0)
            self.wb(self.rec_lin(i), r)
            self.wb(self.rec_lin(i) + NEXT, struct.pack('<HH', nxt[1], nxt[0]))
        self.set_dsptr(HEAD, self.ptrs[0] if recs else (0, 0))
        self.set_dsptr(CUR, self.ptrs[current] if recs else (0, 0))
        self.placed = [self.rb(self.rec_lin(i), REC) for i in range(len(recs))]
        return self.ptrs

    def ptr_args(self, i):
        """A record's far pointer as Pascal pushes it (segment first, then offset)."""
        seg, off = self.ptrs[i]
        return [seg, off]

    def run(self, where, args=(), ds=(), **kw):
        """Far call; returns ax, dx, the RandSeed after, the changed record bytes (link bytes left out) and the
        changed bytes of the DS ranges [(offset, length), ...]."""
        before = {off: self.rb(self.ds(off), n) for off, n in ds}
        ax, dx = self.call(where, args, **kw)
        recs = []
        for i, old in enumerate(self.placed):
            new = self.rb(self.rec_lin(i), REC)
            recs.append([[k, new[k]] for k in range(REC) if new[k] != old[k] and not NEXT <= k < NEXT + 4])
        dsch = []
        for off, n in ds:
            new = self.rb(self.ds(off), n)
            dsch += [[off + k, new[k]] for k in range(n) if new[k] != before[off][k]]
        return dict(ax=ax, dx=dx, seed=self.randseed(), recs=recs, ds=dsch)


# ---- the example oracle: tpov_0088:2df3, the enemy side's hit points in 5 % steps ----
HOSTILE_HP = 0x17B5D       # GAME.OVR file offset of tpov_0088:2df3 (unit at 0x14D6A + 0x2DF3)
PERCENT = 0x7197           # DS: the result (Curse's DS:6E2F role)
IN_PLAY, HOSTILE, HP, HP_MAX = 0x189, 0x18A, 0x197, 0x062


def example(out, game=None, trials=60):
    e = CokEmu(game)
    rng = random.Random(219)
    rows = []
    for t in range(trials):
        n = rng.randint(1, 8)
        recs = []
        for _ in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            r[HOSTILE] = rng.choice([0, 1, 1, 2, 0xFF])
            r[IN_PLAY] = rng.choice([0, 1, 1, 0x80])
            if t % 4 == 0:
                r[HP_MAX] = 0      # max 0 keeps the cell
            r[NEXT:NEXT + 4] = bytes(4)
            recs.append(bytes(r))
        e.place(recs)
        e.set_dsb(PERCENT, 0xEE)
        res = e.run(HOSTILE_HP, ds=[(PERCENT, 1)])
        if any(res['recs']):
            raise RuntimeError('the routine wrote a record')
        rows.append(dict(recs=[r.hex() for r in recs], percent=e.dsb(PERCENT)))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routine='tpov_0088:2df3', offset=HOSTILE_HP, ds=PERCENT,
                       trials=rows), f)
    print(trials, 'trials')


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) == 1:
        example(a[0])
    elif len(a) == 2:
        example(a[1], a[0])
    else:
        raise SystemExit(__doc__)
