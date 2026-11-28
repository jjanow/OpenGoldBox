#!/usr/bin/env python3
"""After combat run by the program itself (v1.3, por_emu.py / unicorn), for GoldBox.Core's AfterCombatProgramTests
(docs/re/combat-format.md "After combat", start-menu.md "After combat").

Usage: python3 -I por_after_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Set-up as por_spell_oracle.py (its Oracle: creatures, GetMem / FreeMem from the emulator's arena, texts trapped).
Cases (fixed seed): the after-combat step 0x6AA5 whole on a list of 1-6 party members (combat record +0x13 = 0) and
0-6 monsters (+0x13 = 1, some hostile party members too) with statuses, in-play bytes, coins, experience and items
varied, the coin pool DS:67F4, the treasure list DS:6810, the duel flag DS:84D4, the VM cells $6DE3 (no combat
items), $6DE6 (mirror duel) and $6E3E (party size). Run for real: the results 0x5A47, the share 0x557E (1d10 item
rolls, START 0x0FE2 the item names), the award 0x58D3, the creature removal 0x1CC10, the monster removal 0x672A and the
NPC share 0x6866. Trapped: the summary 0x5E94 (its share argument logged), the loot menu 0x644B (logged), the windows
and texts (START 0x41F8, 0x77F8, 0x7C85, the NPC share's key wait through the menu routine 0x2CC8C, START 0x8AB2). Out: the list left (input indices), every
record, the pool, the treasure list (items), DS:5D92, DS:49FF / 443B / 84DA / 84D5 / 84D6, the VM cells, RandSeed.
Root (e.call): 0x6AA5. The records are made up here; the output belongs in tests/fixtures-private.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import por_spell_oracle as so  # noqa: E402
from por_emu import Emu  # noqa: E402

AFTER, SUMMARY, LOOT = 0x6AA5, 0x5E94, 0x644B
WINDOW, TEXT, PROMPT = 0x41F8, 0x77F8, 0x7C85
CELLS = {'6DC7': 0x58E, '6DC8': 0x590, '6DE3': 0x5C6, '6DE6': 0x5CC, '6E3E': 0x67C,
         '6E70': 0x6E0, '6E71': 0x6E2, '6E72': 0x6E4}


class AfterOracle(so.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.log = []
        e.trap_ovr(SUMMARY, self._summary)
        e.trap_ovr(LOOT, self._loot)
        e.trap_start(0, WINDOW, Emu.ret(16))
        e.trap_start(0, TEXT, Emu.ret(16))
        e.trap_start(0, PROMPT, Emu.ret(6))
        e.trap_start(0, 0x8AE0, Emu.ret(0))  # timing waits (they read the clock, INT 21h)
        e.trap_start(0, 0x7CCF, Emu.ret(0))
        e.trap_ovr(0x2CC8C, lambda em: (self.log.append(['npcMessage']), em.pop_ret(22, 13)))  # the NPC share's key wait
        e.trap_start(0, 0x8AB2, Emu.ret(0))

    def treasure(self):
        e = self.e
        tl = []
        p = e.dsptr(0x6810)
        while p != (0, 0) and len(tl) < 40:
            b = e.rb(self.lin(p), so.ITEM)
            tl.append(b.hex())
            o_, s_ = struct.unpack('<HH', b[0x2A:0x2E])
            p = (s_, o_)
        return tl

    def _loot(self, em):
        self.log.append(['loot', self.treasure()])
        em.pop_ret(0)

    def _summary(self, em):
        self.log.append(['summary', em.arg(0) | em.arg(2) << 16])
        em.pop_ret(4)


def item(rnd):
    b = bytearray(so.ITEM)
    b[0x2E] = rnd.randrange(1, 0x60)
    b[0x34] = rnd.choice([0, 1])
    b[0x35] = rnd.choice([0, 1])
    b[0x36] = rnd.choice([0, 0, 1, 2])
    struct.pack_into('<H', b, 0x37, rnd.choice([0, 0, 1, 10, 300]))
    struct.pack_into('<H', b, 0x3B, rnd.choice([0, 0, 0, 5, 200, 5000]))
    return b.hex()


def cases(o, rnd, n):
    e = o.e
    out = []
    for i in range(n):
        party = rnd.randint(1, 6)
        monsters = rnd.randint(0, 6)
        cs, notparty = [], []
        for j in range(party + monsters):
            r = so.creature(rnd)
            mon = j >= party
            r[0x10E] = (1 if rnd.random() < 0.9 else 0) if mon else (1 if rnd.random() < 0.08 else 0)
            r[0x10C] = rnd.choice([0, 0, 1, 3, 4, 5, 6, 7, 8] if not mon else [0, 1, 3, 4, 5, 6, 6, 6])
            r[0x10D] = 1 if r[0x10C] in (0, 1) and rnd.random() < 0.9 else rnd.choice([0, 0, 1, 2])
            r[0x84] = rnd.choice([0, 0, 0x80, 0xB3]) if not mon else rnd.choice([0, 0x80])
            r[0x85] = rnd.randrange(16)
            r[0x2F] = rnd.choice(list(range(8)) + [0x80])
            for k in range(7):
                struct.pack_into('<H', r, 0x88 + 2 * k, rnd.choice([0, 0, 0, 5, 100, 3000]))
            struct.pack_into('<I', r, 0xAC, rnd.choice([0, 15, 300, 7000]))
            items = [item(rnd) for _ in range(rnd.choice([0, 0, 1, 2, 4]))]
            cs.append({'record': bytes(r).hex(), 'effects': [], 'items': items})
            notparty.append(1 if mon else 0)
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p, np in zip(ptrs, notparty):
            e.wb(o.lin(p) + 0x108 - 0x108 + 0, b'')  # (records keep their own combat record from build)
            cb = struct.unpack('<HH', e.rb(o.lin(p) + 0x108, 4))
            e.wb(cb[1] * 16 + cb[0], bytes(0x13) + bytes([np]) + bytes(2))
        zone = e.alloc(0x800)
        e.set_dsptr(0x49D6, zone)
        cells = {'6DE3': rnd.choice([0, 0, 1]), '6DE6': rnd.choice([0, 0, 0, 1, 2])}
        duel = 1 if rnd.random() < 0.12 else 0
        out_of_play = sum(1 for c in cs[:party] if bytes.fromhex(c['record'])[0x10D] == 0
                          or bytes.fromhex(c['record'])[0x10C] == 1)
        size = party + rnd.choice([0, 0, 1])
        if size - out_of_play == 0:
            size += 1  # the share divides by $6E3E minus the members out of play (0: run-time error 200)
        cells['6E3E'] = size
        for k, v in cells.items():
            e.wb(o.lin(zone) + CELLS[k], struct.pack('<H', v))
        pool = [rnd.choice([0, 0, 0, 7, 1000]) for _ in range(7)]
        e.wb(e.ds(0x67F4), struct.pack('<7I', *pool))
        treasure = [item(rnd) for _ in range(rnd.choice([0, 0, 1, 3]))]
        prev = (0, 0)
        tptrs = []
        for t in reversed(treasure):
            p = e.alloc(so.ITEM)
            b = bytearray.fromhex(t)
            b[0x2A:0x2E] = struct.pack('<HH', prev[1], prev[0])
            e.wb(o.lin(p), bytes(b))
            prev = p
            tptrs.insert(0, p)
        e.set_dsptr(0x6810, prev)
        e.set_dsptr(0x5D9A, (0, 0))
        e.set_dsb(0x84D4, duel)
        cur0 = rnd.randrange(len(ptrs))
        e.set_dsptr(0x5D92, ptrs[cur0])
        e.set_dsb(0x49FF, 0)
        o.log = []
        seed = rnd.getrandbits(32)
        e.set_randseed(seed)
        e.call(AFTER)
        left = []
        p = e.dsptr(0x5D96)
        while p != (0, 0) and len(left) < 20:
            left.append(ptrs.index(p) if p in ptrs else -1)
            o_, s_ = struct.unpack('<HH', e.rb(o.lin(p) + 0x104, 4))
            p = (s_, o_)
        cur = e.dsptr(0x5D92)
        out.append({'creatures': cs, 'notParty': notparty, 'cells': cells, 'duel': duel, 'pool': pool, 'currentBefore': cur0,
                    'treasure': treasure, 'seed': seed, 'log': o.log, 'left': left,
                    'after': [o.read_creature(ptrs[j])['record'] for j in left if j >= 0],
                    'pool after': list(struct.unpack('<7I', e.rb(e.ds(0x67F4), 28))),
                    'treasureAfter': [], 'current': ptrs.index(cur) if cur in ptrs else -1,
                    'ds': {'49FF': e.dsb(0x49FF), '443B': e.dsb(0x443B), '84DA': e.dsb(0x84DA), '84D5': e.dsb(0x84D5),
                           '84D6': struct.unpack('<I', e.rb(e.ds(0x84D6), 4))[0], '4A00': e.dsb(0x4A00)},
                    'cellsAfter': {k: struct.unpack('<H', e.rb(o.lin(zone) + v, 2))[0] for k, v in CELLS.items()},
                    'seedAfter': e.randseed()})
        out[-1]['treasureAfter'] = o.treasure()
        out[-1]['poolAfter'] = out[-1].pop('pool after')
    return out


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    o = AfterOracle(argv[1])
    out = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_after_oracle.py)',
           'after': cases(o, random.Random(0x6AA5), int(os.environ.get('AFTER_N', 500)))}
    with open(argv[2], 'w') as f:
        json.dump(out, f, separators=(',', ':'))
    print('after %d' % len(out['after']))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
