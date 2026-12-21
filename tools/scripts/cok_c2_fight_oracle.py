#!/usr/bin/env python3
"""Champions of Krynn v1.2: three of the fight's routines run by the program itself (por_emu.py, unicorn) on made-up
records, for GoldBox.Core's CokFightProgramTests (s222 lane C2).

Usage: python3 -P -E cok_c2_fight_oracle.py GAMEDIR OUT.json [COUNT]   (needs unicorn 2.x; inputs are untrusted data)

Kinds:
- order: the fight loop's turn order tpov_0058:02a0 (GAME.OVR 0xAFF7; SotSB tpov_0089:0741): the list from DS:609A
  (next +0x17F), each creature's initiative at its combat record (+0x183) + 3; the order DS:71AE + 4(k - 1), k =
  1..0x48, cleared first (garbage written before); the dice tpov_00db:1216 run (RandSeed DS:43AE compared). Out: the
  creature in each slot (-1 empty) and the seed after.
- worth: the AI's weapon worth tpov_005b:14ca (GAME.OVR 0xD9F1; Curse tpov_005a:1535)(creature, item): the base item
  table DS:5886 (16-byte rows) is random per run and stored; the item's bytes 0x2E, 0x32, 0x36, 0x3D, 0x3E, the
  creature's hands used +0x17B, its combat record's target +0x0A (nil or a record with a random +0xDA). Out: the worth.
- area: the AI's spell area test tpov_005b:02b7 (GAME.OVR 0xC7DE; Curse tpov_005a:02af)(x, y, spell, link): the target
  list tpov_0111:08d8 is trapped to give the case's slots (count DS:6A32, slot bytes DS:6A30 + 3k), the record
  pointers DS:68D1 + 4k; the current creature DS:6096; the saving throw tpov_00db:113a runs (no effect lists) with the
  dice. The spell table DS:31BB (16-byte rows) is the program's. Out: the answer and the seed after.
Nothing from the game is stored but the run's random item table: records are random bytes, the output is the
program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, COMBAT = 0x199, 0x20
ORDER, WORTH, AREA = 0xAFF7, 0xD9F1, 0xC7DE
TARGET_LIST = 0x3F031                   # tpov_0111:08d8
SEED, HEAD, CUR, PTRS = 0x43AE, 0x609A, 0x6096, 0x68D1
ORDER_SLOTS, ITEMS = 0x71AE, 0x5886


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def lin(p):
    return p[0] * 16 + p[1]


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else b'\0\0\0\0'


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        self.state = {}

        def target_list(em):
            sl = self.state['list']
            e.set_dsb(0x6A32, len(sl))
            for k, s in enumerate(sl, 1):
                e.set_dsb(0x6A30 + 3 * k, s)
            em.pop_ret(14)
        e.trap_ovr(TARGET_LIST, target_list)

    def set_seed(self, v):
        self.e.set_dsw(SEED, v & 0xFFFF)
        self.e.set_dsw(SEED + 2, v >> 16)

    def seed(self):
        return self.e.dsw(SEED) | self.e.dsw(SEED + 2) << 16

    def records(self, recs, combats):
        """Fresh heap; records linked from DS:609A with their combat records; returns the record pointers."""
        e = self.e
        e.reset_heap()
        ptrs = [(e.alloc(REC), e.alloc(COMBAT)) for _ in recs]
        for i, (r, c) in enumerate(zip(recs, combats)):
            r[0x17F:0x183] = ptrb(ptrs[i + 1][0] if i + 1 < len(ptrs) else None)
            r[0x183:0x187] = ptrb(ptrs[i][1])
            r[0xE3:0xE7] = b'\0\0\0\0'   # no effect list
            e.wb(lin(ptrs[i][0]), r)
            e.wb(lin(ptrs[i][1]), c)
        e.set_dsptr(HEAD, ptrs[0][0] if ptrs else (0, 0))
        return [p[0] for p in ptrs], [p[1] for p in ptrs]


def order_case(o, rng):
    e = o.e
    count = rng.choice([1, 2, 3, rng.randint(4, 12), rng.randint(10, 40), rng.randint(60, 80)])
    pool = rng.sample(range(-3, 21), rng.choice([1, 2, 3, 6]))
    inits = [rng.choice(pool) for _ in range(count)]
    recs = [bytearray(REC) for _ in inits]
    combats = [bytearray(COMBAT) for _ in inits]
    for c, v in zip(combats, inits):
        c[3] = v & 0xFF
    rp, _cp = o.records(recs, combats)
    for k in range(0x48):
        e.set_dsw(ORDER_SLOTS + 4 * k, 0x1234)
        e.set_dsw(ORDER_SLOTS + 4 * k + 2, 0x5678)
    seed = rng.getrandbits(32)
    o.set_seed(seed)
    e.call(ORDER)
    index = {p: i for i, p in enumerate(rp)}
    slots = []
    for k in range(0x48):
        off, seg = e.dsw(ORDER_SLOTS + 4 * k), e.dsw(ORDER_SLOTS + 4 * k + 2)
        slots.append(-1 if (off, seg) == (0, 0) else index.get((seg, off), -2))
    return {'seed': seed, 'initiatives': inits, 'slots': slots, 'seedAfter': o.seed()}


def worth_case(o, rng):
    e = o.e
    recs = [bytearray(rng.randrange(256) for _ in range(REC)) for _ in range(2)]
    combats = [bytearray(COMBAT) for _ in range(2)]
    me, tg = recs
    me[0x17B] = rng.choice([0, 0, 0, 1, 1, 2, 3, rng.randrange(256)])
    tg[0xDA] = rng.choice([0, 0, 1, 5, 0x80, rng.randrange(256)])
    target = rng.random() < 0.6
    rp, cp = o.records(recs, combats)
    if target:
        e.wb(lin(cp[0]) + 0x0A, ptrb(rp[1]))
    item = bytearray(rng.randrange(256) for _ in range(0x40))
    item[0x2E] = rng.choice([0x36, 0x36, 0x55, rng.randrange(128), rng.randrange(128)])
    item[0x32] = rng.choice([0, 0, 1, 2, 3, 0xFF, rng.randrange(256)])
    item[0x36] = rng.choice([0, 0, 0, 1])
    item[0x3D] = rng.choice([0, 0x53, rng.randrange(16), rng.randrange(256)])
    item[0x3E] = rng.choice([0, 0, 0x84, rng.randrange(256)])
    ip = e.alloc(0x40)
    e.wb(lin(ip), item)
    w = e.call(WORTH, [rp[0][0], rp[0][1], ip[0], ip[1]])[0] & 0xFF
    return {'records': [bytes(r).hex() for r in recs], 'target': target, 'item': bytes(item).hex(), 'worth': w}


def area_case(o, rng):
    e = o.e
    n = rng.randint(2, 8)
    recs = [bytearray(rng.randrange(256) for _ in range(REC)) for _ in range(n)]
    for r in recs:
        r[0x18A] = rng.choice([0, 1, 1, 2])
    combats = [bytearray(COMBAT) for _ in range(n)]
    rp, _cp = o.records(recs, combats)
    for k, p in enumerate(rp, 1):
        e.wb(e.ds(PTRS + 4 * k), ptrb(p))
    sl = [rng.randrange(1, n + 1) for _ in range(rng.randint(0, 6))]
    o.state['list'] = sl
    cur = rng.randrange(n)
    e.set_dsptr(CUR, rp[cur])
    spell = rng.randrange(1, 0x3A)
    seed = rng.getrandbits(32)
    o.set_seed(seed)
    al = e.call(AREA, [rng.randrange(50), rng.randrange(25), spell, 0xFFEE])[0] & 0xFF
    return {'records': [bytes(r).hex() for r in recs], 'list': sl, 'current': cur, 'spell': spell, 'seed': seed,
            'result': al, 'seedAfter': o.seed()}


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    o = Oracle(gamedir)
    rng = random.Random(0xC2C2)
    items = bytearray(rng.randrange(256) for _ in range(16 * 128))
    for t in range(128):  # hands 0..2 mostly, so the worth is not always zeroed by the hands test
        items[16 * t + 1] = rng.choice([0, 1, 1, 2, 2, 3, rng.randrange(256)])
        items[16 * t + 9] = rng.choice([1, 1, 2, rng.randrange(256)])
        items[16 * t + 10] = rng.choice([4, 6, 8, rng.randrange(256)])
        items[16 * t + 11] = rng.choice([0, 1, 2, 0xFE, rng.randrange(256)])
    items = bytes(items)
    o.e.wb(o.e.ds(ITEMS), items)
    orders = [order_case(o, rng) for _ in range(count)]
    worths = [worth_case(o, rng) for _ in range(count)]
    areas = [area_case(o, rng) for _ in range(count)]
    with open(outp, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR tpov_0058:02a0, tpov_005b:14ca, tpov_005b:02b7',
                   'items': items.hex(), 'order': orders, 'worth': worths, 'area': areas}, f, indent=0)
    print('order %d (ties %d), worth %d (non-zero %d), area %d (blocked %d)' % (
        len(orders), sum(1 for c in orders if c['seed'] != c['seedAfter']), len(worths),
        sum(1 for c in worths if c['worth']), len(areas), sum(1 for c in areas if c['result'])))


if __name__ == '__main__':
    main()
