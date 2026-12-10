#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the scroll lists, the scroll spend and the pick outside a fight of the spell
unit tpov_0113, run by the program itself under unicorn (sotsb_cast_oracle.py's set-up) on made-up characters and
items, for GoldBox.Core's SotsbScrollProgramTests (docs/re/sotsb-spells.md §4, §5).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_scroll_oracle.py GAMEDIR OUT.json [N]

N scales the number of cases per kind (default 1). Kinds:
- readable: tpov_0113:6440(item): 1 for type +0x2E 0x27, 0x28 or 0x49.
- scroll: tpov_0113:0b3e(mode) for modes 2 (:08dd on DS:8A8A), 7 (:09f5, the chain of DS:8A8A at +0x3F), 3 and 6
  (:0a62(0 / 1), every item of DS:7D38): the answer, the ids DS:60E9, the node list DS:5CFC (text, heading flag
  +0x29), the row items DS:64D2 + 4·k (k < DS:64D6) as (item, piece) indexes and the items after (identification
  writes +0x35). Items: 67-byte records at +0x161 linked at +0x2A, a bundle (type 0x49) with its pieces chained at
  +0x3F; the item table's class byte DS:7524 + 16·type poked per case (the emulation's table is zero).
- spend: tpov_0113:647f(creature, item, spell): the creature's items after.
- pick: tpov_0113:1253(spell, ai, var done) outside a fight (DS:8A8E entry 0) on a party list DS:7D3C, DS:7D38 the
  caster, DS:8D87 remembered or nil, the member pick tpov_0151:36a2 answered from the case: done, DS:8D87, the
  target list DS:8C66 / DS:8C67 + 4·k.
Output holds only the program's answers and the made-up records (no game text).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sotsb_cast_oracle as co  # noqa: E402
from sotsb_cast_oracle import Oracle, find, lin, ptrb, creature, effect, pack  # noqa: E402,F401

READABLE, SPEND, PICK = co.U113 + 0x6440, co.U113 + 0x647F, co.U113 + 0x1253
ITEM_TABLE, ROWPTRS, ROWCOUNT, CURITEM = 0x7524, 0x64D2, 0x64D6, 0x8A8A
ITEM = co.ITEM


class ScrollOracle(Oracle):
    def build_items(self, ptr, items):
        """Each item a list of 67-byte records (hex): the first the item, the rest its pieces chained at +0x3F."""
        e = self.e
        self.item_ptrs = []
        prev = None
        for recs in items:
            ps = []
            for r in recs:
                n = e.alloc(ITEM)
                b = bytearray(bytes.fromhex(r))
                b[0x2A:0x2E] = bytes(4)
                b[0x3F:0x43] = bytes(4)
                e.wb(lin(n), b)
                ps.append(n)
            for a, b in zip(ps, ps[1:]):
                e.wb(lin(a) + 0x3F, ptrb(b))
            e.wb(lin(prev) + 0x2A if prev else lin(ptr) + 0x161, ptrb(ps[0]))
            prev = ps[0]
            self.item_ptrs.append(ps)

    def read_items(self, ptr):
        e = self.e
        out = []
        o, s = struct.unpack('<HH', e.rb(lin(ptr) + 0x161, 4))
        while (o, s) != (0, 0) and len(out) < 64:
            recs = []
            po, ps = o, s
            while (po, ps) != (0, 0) and len(recs) < 64:
                b = e.rb(ps * 16 + po, ITEM)
                recs.append(b.hex())
                po, ps = struct.unpack('<HH', b[0x3F:0x43])
            out.append(recs)
            o, s = struct.unpack('<HH', e.rb(s * 16 + o + 0x2A, 4))
        return out

    def where(self, seg, off):
        for i, ps in enumerate(self.item_ptrs):
            for j, p in enumerate(ps):
                if p == (seg, off):
                    return [i, j]
        return [-1, -1]

    def setup(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        e.set_dsptr(co.CURRENT, ptrs[0])
        self.build_items(ptrs[0], case['items'])
        for t, cls in case['classes']:
            e.set_dsb(ITEM_TABLE + 16 * t, cls)
        return ptrs[0]

    def readable(self, case):
        e = self.e
        n = e.alloc(ITEM)
        e.wb(lin(n), bytes.fromhex(case['item']))
        return {'answer': e.call(READABLE, [n[0], n[1]])[0] & 0xFF}

    def scroll(self, case):
        e = self.e
        p = self.setup(case)
        at = case.get('at', -1)
        e.set_dsptr(CURITEM, self.item_ptrs[at][0] if 0 <= at < len(self.item_ptrs) else (0, 0))
        res = {'ok': e.call(co.LIST, [case['mode']])[0] & 0xFF}
        nodes = []
        o, s = e.dsw(co.NODES), e.dsw(co.NODES + 2)
        while (o, s) != (0, 0) and len(nodes) < 200:
            b = e.rb(s * 16 + o, 0x2E)
            nodes.append([bytes(b[1:1 + b[0]]).decode('latin-1'), b[0x29]])
            o, s = struct.unpack('<HH', b[0x2A:0x2E])
        res['nodes'] = nodes
        res['ids'] = list(e.rb(e.ds(co.IDS), 126))
        n = e.dsw(ROWCOUNT)
        base = e.dsw(ROWPTRS + 2) * 16 + e.dsw(ROWPTRS)
        rows = []
        for k in range(min(n, 200)):
            ro, rs = struct.unpack('<HH', e.rb(base + 4 * k, 4))
            rows.append(self.where(rs, ro))
        res['rows'] = rows
        res['items'] = self.read_items(p)
        return res

    def spend(self, case):
        e = self.e
        p = self.setup(case)
        it = self.item_ptrs[case['at']][0]
        e.call(SPEND, [p[0], p[1], it[0], it[1], case['spell']])
        return {'items': self.read_items(p)}

    def pick(self, case):
        e = self.e
        ptrs = self.build(case['creatures'])
        e.set_dsptr(co.CURRENT, ptrs[case['current']])
        if case.get('remembered', -1) >= 0:
            e.set_dsptr(co.REMEMBERED, ptrs[case['remembered']])
        e.set_dsb(co.TCOUNT, 0)
        self.members = list(case.get('members', []))
        done = e.alloc(2)
        e.wb(lin(done), b'\x55')
        e.call(PICK, [case['spell'], case.get('ai', 0), done[0], done[1]])
        o, s = struct.unpack('<HH', e.rb(e.ds(co.REMEMBERED), 4))
        n = e.dsb(co.TCOUNT)
        return {'done': e.rb(lin(done), 1)[0], 'remembered': self.index_of(s, o),
                'targets': [self.index_of(*reversed(struct.unpack('<HH', e.rb(e.ds(co.TLIST + 4 * k), 4))))
                            for k in range(n)],
                'log': list(self.log)}


def item(rng, pool, typ=None):
    b = bytearray(rng.randrange(256) for _ in range(ITEM))
    b[0x2E] = typ if typ is not None else rng.choice([0x27, 0x27, 0x28, 0x28, 0x49, rng.randrange(0x80)])
    b[0x35] = rng.choice([0, 0, 0, 0, 0, 0x08, rng.randrange(1, 8), rng.randrange(256)])
    for k in range(3):
        # a spell byte is 0 or an id 1..117, bit 7 set while scribing; 0x80 and ids 118..127 would read past the
        # spell table DS:449D (its entry 0 and the bytes after it), which no scroll holds
        b[0x3C + k] = rng.choice([0, rng.choice(pool), rng.choice(pool), rng.choice(pool) | 0x80])
    b[0x2F] = rng.choice([100, 101, 102, 103, 99, rng.randrange(256)])
    b[0x39] = rng.choice([1, 1, 2, rng.randrange(256)])
    return b


def items(rng, pool):
    out = []
    for _ in range(rng.randrange(0, 6)):
        top = item(rng, pool)
        recs = [top]
        if top[0x2E] == 0x49:
            n = rng.randrange(1, 5)
            top[0x39] = rng.choice([n, n, n, rng.randrange(1, 6)])
            recs += [item(rng, pool, rng.choice([0x27, 0x28, 0x27, rng.randrange(0x80)])) for _ in range(n)]
        out.append([bytes(r).hex() for r in recs])
    return out


def classes(rng, its):
    types = sorted({bytes.fromhex(r)[0x2E] for recs in its for r in recs})
    return [[t, rng.choice([0x0C, 0x0C, 0x0B, 0x0D, 0])] for t in types]


def caster(rng):
    c = creature(rng)
    if rng.random() < 0.7:  # mostly a reader who can cast: Wisdom / Intelligence above 8, a cleric or magic-user level
        c[0x13], c[0x15] = rng.randrange(9, 19), rng.randrange(9, 19)
        c[rng.choice([0x111, 0x116, 0x115, 0x114])] = rng.randrange(1, 19)
    ef = []
    if rng.random() < 0.25:
        ef.append(effect(0x10))
    return pack(c, ef)


def make_cases(rng, scale, table):
    spells = bytes.fromhex(table['spells'])
    pool = list(range(1, 118))
    cases = []
    for _ in range(100 * scale):
        cases.append({'kind': 'readable', 'item': bytes(item(rng, pool)).hex()})
    for mode in (2, 7, 3, 6):
        for _ in range(100 * scale):
            its = items(rng, pool)
            if mode in (2, 7) and not its:
                its = [[bytes(item(rng, pool, 0x49 if mode == 7 else None)).hex()]]
            at = rng.randrange(len(its)) if its else -1
            if mode == 7:
                bundles = [i for i, r in enumerate(its) if len(r) > 1]
                if bundles and rng.random() < 0.85:
                    at = rng.choice(bundles)
            cases.append({'kind': 'scroll', 'mode': mode, 'at': at, 'creatures': [caster(rng)], 'items': its,
                          'classes': classes(rng, its)})
    for _ in range(200 * scale):
        its = items(rng, pool)
        if not its:
            its = [[bytes(item(rng, pool)).hex()]]
        at = rng.randrange(len(its))
        bundles = [i for i, r in enumerate(its) if len(r) > 1]
        if bundles and rng.random() < 0.5:
            at = rng.choice(bundles)
        present = [b & 0x7F for r in its[at] for b in bytes.fromhex(r)[0x3C:0x3F] if b & 0x7F]
        spell = rng.choice(present + [rng.randrange(1, 118)])
        cases.append({'kind': 'spend', 'at': at, 'spell': spell, 'creatures': [caster(rng)], 'items': its,
                      'classes': []})
    for _ in range(3 * scale):
        for spell in range(1, 118):
            n = rng.randrange(1, 7)
            cases.append({'kind': 'pick', 'spell': spell, 'current': rng.randrange(n),
                          'creatures': [pack(creature(rng)) for _ in range(n)],
                          'remembered': rng.choice([-1, rng.randrange(n)]),
                          'members': [rng.choice([-1, rng.randrange(n), rng.randrange(n)])]})
    _ = spells
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = ScrollOracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261220)
    table = o.table()
    out = []
    errors = 0
    for i, c in enumerate(make_cases(rng, scale, table)):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = getattr(o, c['kind'])(c)
        except Exception as x:  # a case the emulation cannot finish is reported, not kept
            o.restore()
            errors += 1
            print('case %d %s: %s' % (i, c['kind'], x), file=sys.stderr)
            continue
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.30 run under unicorn (tools/scripts/sotsb_scroll_oracle.py)',
                   'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
