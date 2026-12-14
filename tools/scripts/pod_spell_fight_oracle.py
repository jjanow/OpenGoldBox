#!/usr/bin/env python3
"""Pools of Darkness v1.10: the spell routines of DS:AB3E (tpov_00bb, docs/re/pod-spells.md section 8) run in a fight by
the program itself under unicorn, for GoldBox.Core's PodSpellFightTests (s176, lane E3). Builds on
pod_spell_routines_oracle.py's Routines (the handler table, the routine table builder, the traps of the effect message,
the line, the wait, the panel redraw, the hold, the recalculation and heal calls) and the combat map of
pod_combat_map_oracle.py / pod_combat_ai_oracle.py.

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_spell_fight_oracle.py GAMEDIR OUT.json [SCALE]

Kind ``fight``: DS:880C = 5; creature k in slot k + 1 (DS:A583 + 4k the pointer, DS:9EF1 + 4k x, y, -, size 1, count
DS:9EF4), the cell map DS:A0A5 (50 x 25) holding the slots; every creature a zeroed 0x30-byte combat record at +0x1E7;
the arena behind DS:A6E0 (+7 + 50y + x) the case's ground and cells, mode +6 0; the cloud list DS:AE5D the case's
"clouds" (0x1F-byte nodes: +0 the caster, +4 next, +0x11 + i cell i used, +0x1A / +0x1B the square, +0x1C the rounds,
+0x1D the level; nil without), DS:8512 the case's "d8512" when given; the aim DS:AE5B /
AE5C the case's square; DS:9CEE the caster; the target list DS:AD3A / AD3B + 4k; the global area DS:87F8 (byte 0x21
outdoors by the case). Then the routine of the id. Trapped and logged besides Routines': the arena redraw
tpov_0135:0a4d(x, y, a, b), the creature redraw tpov_0135:0baf, the sound root:3d50, the picture tpov_00ec:3b46 /
:3e76, the flight tpov_00ec:1f07, the clouds' end tpov_00e2:237b(flag) (logged "e2:237b flag"; s185 lane B: Dispel
Magic's clouds tpov_00bb:3012 with its roll :2f81, the "cloud" cases).
The fight cases are the ids FIGHT_IDS, then (s186) 84 Fear's own, its cone aimed at another creature.
Kind ``clouds``: tpov_00e2:237b(flag) itself (the clouds ended, :22b0 the rest drawn again) on the case's cloud list
and body list DS:A6A0 + 7k (count DS:A6DF); its line tpov_00ec:1aac logged with its text.
Kind ``itemuse``: tpov_00aa:1e0a(var done, item) outside a fight on DS:9CEE with its item list: the scroll menu
tpov_00aa:30f3 answered from the case, the cast tpov_00bb:121c trapped (logged: done answered from the case), the
cast screen tpov_00ec:324c, the line root:047f:0354 / tpov_00ec:1aac and the end of actions tpov_00ec:2cf6 trapped.
Out: each creature's changed record bytes, effect list and items, RandSeed after, the arena cells changed, DS:AD3A /
the targets after, DS:A7DC, DS:8511 / 8512, the cloud nodes, the log.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import pod_spell_oracle as P  # noqa: E402
import pod_spell_routines_oracle as R  # noqa: E402

W, H = 50, 25
ARENA, SLOTS, SLOT_COUNT, SLOT_PTRS, GRID = 0xA6E0, 0x9EF1, 0x9EF4, 0xA583, 0xA0A5
AIM_X, AIM_Y, CLOUDS = 0xAE5B, 0xAE5C, 0xAE5D
COMBAT = 0x1E7
T0135, T0130 = 0x3E4F5, 0x3D945
FIGHT_TRAPS = {  # OVR offset: (name, argument bytes)
    T0135 + 0x0A4D: ('0135:0a4d', 8),  # the arena redraw around a square
    T0135 + 0x0BAF: ('0135:0baf', 10),  # a creature's icon drawn
    P.U_EC + 0x3B46: ('ec:3b46', 6),  # a picture
    P.U_EC + 0x3E76: ('ec:3e76', 4),  # an arrow picture turned
    P.U_EC + 0x1F07: ('ec:1f07', 12),  # the flight
}
ROOT_TRAPS = {0x3D50: 2}  # root:3d50(n): a sound
QUIET_TRAPS = {T0135 + 0x010A: 8, T0135 + 0x006A: 0}  # a tile drawn, the screen offsets (video; not logged)


def ptrb(p):
    return struct.pack('<HH', p[1], p[0]) if p else bytes(4)


class Fight(R.Routines):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        for off, (nm, n) in FIGHT_TRAPS.items():
            e.trap_ovr(off, self._args(nm, n))
        self.live = False  # kind "clouds": tpov_00e2:237b runs, its line tpov_00ec:1aac is logged
        e.trap_ovr(P.U_E2 + 0x237B, self._clouds_end)
        e.trap_ovr(P.U_EC + 0x1AAC, self._line)
        e.trap_ovr(P.U_BB + 0x3716, self._bolt_hit)  # the bolt's hit (logged, then run)
        e.trap_ovr(T0135 + 0x0F14, self._leave)  # a creature leaves the map (logged; the slots kept)
        for off, n in QUIET_TRAPS.items():
            e.trap_ovr(off, Emu.ret(n))
        for off, n in ROOT_TRAPS.items():
            e.trap_start(0, off, self._args('root:%04x' % off, n))
        pb = [p for p, (fo, _) in e.stubs.items() if fo == P.U_BB][0]
        self.u_aa = e.stubs[pb - 0xBB + 0xAA][0]

    def _clouds_end(self, em):
        """tpov_00e2:237b(flag): logged and returned from (s185), except in kind "clouds" where it runs."""
        if not self.live:
            self.log.append('e2:237b %d' % (em.arg(0) & 0xFF))
            em.pop_ret(2)

    def _line(self, em):
        """tpov_00ec:1aac(text): logged and returned from in kind "clouds"; else it runs."""
        if self.live:
            s, o = em.arg(2), em.arg(0)
            n = em.rb(s * 16 + o)[0]
            self.log.append('ec:1aac ' + em.rb(s * 16 + o + 1, n).decode('latin-1'))
            em.pop_ret(4)

    def _bolt_hit(self, em):
        self.log.append('hit %d %d %d' % (em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0)))

    def _leave(self, em):
        o, sg = em.arg(0), em.arg(2)
        self.log.append('leave %d' % self.cindex.get((sg, o), -2))
        em.pop_ret(4)

    def _args(self, name, n):
        def f(em):
            self.log.append(' '.join([name] + [str(em.arg(2 * i) & 0xFF) for i in range(n // 2)]))
            em.pop_ret(n)
        return f

    def setup(self, case):
        e = self.e
        self.log, self.calls = [], []
        ptrs = self.build(case['creatures'])
        for a, b in zip(ptrs, ptrs[1:] + [None]):
            e.wb(P.lin(a) + 0x1E3, ptrb(b))
        e.set_dsptr(P.HEAD, ptrs[0])
        self.cindex = {p: i for i, p in enumerate(ptrs)}
        for p in ptrs:
            cb = e.alloc(0x30)
            e.wb(P.lin(cb), bytes(0x30))
            e.wb(P.lin(p) + COMBAT, ptrb(cb))
        e.set_dsb(P.MODE, 5)
        arena = bytearray([case['ground']]) * (W * H)
        for x, y, t in case['cells']:
            arena[y * W + x] = t
        grid = bytearray(W * H)
        for k in range(1, 16):
            e.wb(e.ds(SLOTS + 4 * k), bytes(4))
            e.wb(e.ds(SLOT_PTRS + 4 * k), bytes(4))
        for k, (p, (x, y)) in enumerate(zip(ptrs, case['squares']), 1):
            e.wb(e.ds(SLOTS + 4 * k), bytes([x, y, 0, 1]))
            e.wb(e.ds(SLOT_PTRS + 4 * k), ptrb(p))
            grid[y * W + x] = k
        e.set_dsb(SLOT_COUNT, len(ptrs))
        e.wb(e.ds(GRID), bytes(grid))
        a = e.alloc(7 + W * H)
        e.wb(P.lin(a), bytes(6) + bytes([0]) + bytes(arena))
        e.set_dsptr(ARENA, a)
        e.wb(e.ds(CLOUDS), bytes(4))
        prev = None
        for cl in reversed(case.get('clouds', [])):  # built back to front: DS:AE5D the first
            node = bytearray(0x1F)
            node[0:4] = ptrb(ptrs[cl['caster']])
            node[4:8] = ptrb(prev)
            for i in range(1, 10):
                node[7 + i] = cl['under'][i - 1]
                node[0x10 + i] = cl['used'][i - 1]
            node[0x1A], node[0x1B], node[0x1C], node[0x1D] = cl['x'] & 0xFF, cl['y'] & 0xFF, cl['rounds'], cl['level']
            node[0x1E] = cl.get('kind', 0)
            prev = e.alloc(0x1F)
            e.wb(P.lin(prev), bytes(node))
        if prev:
            e.set_dsptr(CLOUDS, prev)
        if 'bodies' in case:  # DS:A6A0 + 7k (k = 1..DS:A6DF): the pointer, x, y, the ground
            for k, b in enumerate(case['bodies'], 1):
                cr = ptrs[b[0]] if b[0] >= 0 else None
                e.wb(e.ds(0xA6A0 + 7 * k), ptrb(cr) + bytes([b[1] & 0xFF, b[2] & 0xFF, b[3]]))
            e.set_dsb(0xA6DF, len(case['bodies']))
        if 'd8512' in case:
            e.set_dsb(0x8512, case['d8512'])
        e.set_dsb(AIM_X, case['aim'][0])
        e.set_dsb(AIM_Y, case['aim'][1])
        area = e.alloc(1024)
        e.wb(P.lin(area), bytes.fromhex(case['area']))
        e.set_dsptr(P.AREA, area)
        e.set_dsptr(P.CURRENT, ptrs[case['current']])
        e.set_dsb(P.ITEMUSE, case.get('item', 0))
        e.set_dsb(P.SPELL, case['spell'])
        e.set_dsb(0xA7DC, 0)
        tg = case['targets']
        e.set_dsb(P.TCOUNT, len(tg))
        for k, t in enumerate(tg):
            e.wb(e.ds(P.TLIST + 4 * k), ptrb(ptrs[t]))
        before = [e.rb(P.lin(p), P.REC) for p in ptrs]
        return ptrs, before, a, arena

    def result(self, ptrs, before, a, arena):
        e = self.e
        res = {'creatures': [], 'seedAfter': self.seed(), 'log': self.log, 'calls': self.calls, 'a7dc': e.dsb(0xA7DC),
               'd8511': e.dsb(0x8511), 'd8512': e.dsb(0x8512)}
        for p, b in zip(ptrs, before):
            rec = e.rb(P.lin(p), P.REC)
            res['creatures'].append({'changed': [[i, rec[i]] for i in range(P.REC) if rec[i] != b[i]
                                                 and not 0x143 <= i < 0x147 and not 0x1E3 <= i < 0x1EB],
                                     'effects': self.effects(p)})
        n = e.dsb(P.TCOUNT)
        res['targets'] = [self.cindex.get(struct.unpack('<HH', e.rb(e.ds(P.TLIST + 4 * k), 4))[::-1], -1)
                          for k in range(n)]
        after = e.rb(P.lin(a) + 7, W * H)
        res['arena'] = [[i % W, i // W, after[i]] for i in range(W * H) if after[i] != arena[i]]
        clouds, cp = [], e.dsptr(CLOUDS)
        while cp != (0, 0) and len(clouds) < 20:
            node = e.rb(P.lin(cp), 0x1F)
            cr = struct.unpack('<HH', node[0:4])[::-1]
            clouds.append([self.cindex.get(cr, -1)] + list(node[7:0x1F]))
            cp = struct.unpack('<HH', node[4:8])[::-1]
        res['clouds'] = clouds
        return res

    def _pick(self, em):
        """DS:AB3E entry 0 (the pick, var done, ai, spell) answered from the case: done, the list DS:AD3A / AD3B, the aim."""
        found, tg, aim = self.pick_case
        self.log.append('pick %d %d' % (em.arg(6) & 0xFF, em.arg(4) & 0xFF))
        em.wb(em.arg(2) * 16 + em.arg(0), bytes([found]))
        if found:
            em.set_dsb(P.TCOUNT, len(tg))
            for k, t in enumerate(tg):
                em.wb(em.ds(P.TLIST + 4 * k), ptrb(self.ptrs[t]))
            em.set_dsb(AIM_X, aim[0])
            em.set_dsb(AIM_Y, aim[1])
        em.pop_ret(8)

    def handler(self, case):
        """A spell-unit handler (DS:A7E6 + 4·id) through tpov_00e2:00bd(id, var carrier, node, removed 0) in a fight: the
        carrier DS:9CEE (passed by reference) with the effect record (its list's first of the id), DS:AE8D the case's round; the pick (DS:AB3E
        entry 0) answered from the case."""
        e = self.e
        ptrs, before, a, arena = self.setup(case)
        self.ptrs = ptrs
        self.pick_case = (case['found'], case['targets'], case['aim'])
        off, seg = struct.unpack('<HH', e.rb(e.ds(P.ROUTINES), 4))
        if not getattr(self, 'pick_trapped', False):
            e.trap_start(seg, off, self._pick)
            self.pick_trapped = True
        e.set_dsb(ROUND, case['round'])
        carrier = ptrs[case['current']]
        o, sg = struct.unpack('<HH', e.rb(P.lin(carrier) + 0x143, 4))
        while (o, sg) != (0, 0) and e.rb(sg * 16 + o, 1)[0] != case['id']:
            o, sg = struct.unpack('<HH', e.rb(sg * 16 + o + 5, 4))
        # the carrier goes by reference (var c: the callers tpov_00e2:017f / :03fd, tpov_00bb:33d3 pass the address of a
        # record pointer, and the handlers read it through that address: les di,[bp+0xc]; les di,es:[di])
        var = e.alloc(4)
        e.wb(P.lin(var), ptrb(carrier))
        e.call(P.CALL_HANDLER, [case['id'], var[0], var[1], sg, o, 0], limit=50_000_000)
        res = self.result(ptrs, before, a, arena)
        res['round'] = e.dsb(ROUND)
        return res

    def clouds(self, case):
        """tpov_00e2:237b(flag) itself on the case's clouds and bodies (s185 lane B)."""
        ptrs, before, a, arena = self.setup(case)
        self.live = True
        try:
            self.e.call(P.U_E2 + 0x237B, [case['flag']], limit=50_000_000)
        finally:
            self.live = False
        return self.result(ptrs, before, a, arena)

    def fight(self, case):
        ptrs, before, a, arena = self.setup(case)
        self.e.call(P.U_BB + self.routines[case['spell']], limit=50_000_000)
        return self.result(ptrs, before, a, arena)


FIGHT_IDS = [1, 2, 41, 46, 47, 51, 60, 64, 92, 115]
HANDLER_IDS = [0x53, 0x54, 0x55, 0x60, 0x5A, 0x5B, 0x7C]  # the handlers the spell unit's builder puts in DS:A7E6
ROUND = 0xAE8D  # DS:AE8D, the fight's round counter


def fight_cases(rng, table, ids, rounds):
    out = []
    for c in R.cases(rng, table, ids, rounds):
        n = len(c['creatures'])
        x0, y0 = rng.randrange(3, 47), rng.randrange(3, 22)
        cells = [(x0 + dx, y0 + dy) for dx in range(-3, 4) for dy in range(-3, 4) if (dx, dy) != (0, 0)]
        rng.shuffle(cells)
        sq = [(x0, y0)] + cells[:n - 1]
        c['current'] = rng.randrange(n)
        sq[0], sq[c['current']] = sq[c['current']], sq[0]
        c['kind'] = 'fight'
        c['targets'] = list(dict.fromkeys(c['targets']))[:4]
        c['squares'] = [list(q) for q in sq]
        # PoD's terrain table DS:3EBA: 5, 9, 11, 23 floors (cost 1, blocking 0), 26 cost 2, 1 a wall (cost 0xFF)
        c['ground'] = rng.choice([5, 9, 11, 23, 23, 26, rng.randrange(1, 40)])
        c['cells'] = [[x0 + rng.randint(-4, 4), y0 + rng.randint(-4, 4), rng.choice([0, 1, 2, 5, 26, rng.randrange(0, 40)])]
                      for _ in range(rng.randint(0, 8))]
        c['cells'] = [q for q in c['cells'] if 0 <= q[0] < W and 0 <= q[1] < H and tuple(q[:2]) not in sq]
        t = c['targets'][0] if c['targets'] else rng.randrange(n)
        c['aim'] = list(sq[t])
        others = [i for i in range(n) if i != c['current']]
        if c['spell'] in (84, 92) and others:  # a cone aimed at another creature (one on the main line)
            c['aim'] = list(sq[rng.choice(others)])
        if c['spell'] in (51, 60, 92) and (c['aim'] == list(sq[c['current']]) or (c['spell'] != 92 and rng.random() < 0.3)):
            c['aim'] = list(cells[n - 1 + rng.randrange(6)])  # a bolt aimed away from the caster's square
        area = bytearray.fromhex(c['area'])
        area[0x21] = rng.choice([0, 0, 1])
        c['area'] = area.hex()
        out.append(c)
    return out


def cloud_cases(rng, table, rounds):
    """Dispel Magic (41, 46) with clouds round the aim (s185 lane B): 1..4 nodes on squares within 2 of the aim, their
    used cells written into the arena as 0x1D (Stinking Cloud) or 0x1C (Cloudkill), levels below, equal to and above
    the caster's, DS:8512 set (the roll :2f81 reads it for a cloud above the caster)."""
    out = []
    for c in fight_cases(rng, table, [41, 46], rounds):
        ax, ay = c['aim']
        n = len(c['creatures'])
        clouds = []
        for _ in range(rng.randint(1, 4)):
            kind = rng.choice([0x1C, 0x1D])
            cx, cy = ax + rng.randint(-2, 2), ay + rng.randint(-2, 2)
            used = [1 if rng.random() < 0.85 else 0 for _ in range(9 if kind == 0x1C else 4)] + [0] * (5 if kind == 0x1D else 0)
            lvl = rng.choice([1, 3, 5, 8, 10, 12, 15, 20, rng.randrange(0, 40)])
            clouds.append({'caster': rng.randrange(n), 'x': cx, 'y': cy, 'kind': kind, 'used': used,
                           'under': [rng.choice([5, 9, 11, 23]) for _ in range(9)],
                           'rounds': rng.choice([0, 1, 2, 3, 5, 9, 0xFF]), 'level': lvl})
            for i in range(1, 10):
                d = (8, 2, 3, 4, 5, 6, 7, 0, 1)[i - 1]
                x, y = cx + (0, 1, 1, 1, 0, -1, -1, -1, 0)[d], cy + (-1, -1, 0, 1, 1, 1, 0, -1, 0)[d]
                if used[i - 1] and 0 <= x < W and 0 <= y < H:
                    c['cells'] = [q for q in c['cells'] if (q[0], q[1]) != (x, y)] + [[x, y, kind]]
        c['clouds'] = clouds
        c['d8512'] = rng.randrange(0, 32)
        c['cloud'] = 1
        out.append(c)
    return out


def edge_cone_cases(rng, table, rounds):
    """Cone of Cold (92) toward an arena edge (s185 lane B, for the cone's helpers tpov_00bb:15dd / :161e / :1669): the
    caster 1..6 squares from an edge, the aim a creature 1..3 squares toward it (on the main line), the others beside
    the line's end at the edge (the side lines; their end squares past the edge clamped by :161e)."""
    out = []
    for c in fight_cases(rng, table, [92], rounds):
        n = len(c['creatures'])
        if n < 2:
            continue
        dx, dy = rng.choice([(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)])
        def edge(v, d, hi):
            return rng.randint(1, 6) if d < 0 else hi - rng.randint(1, 6) if d > 0 else rng.randint(4, hi - 4)
        cx, cy = edge(0, dx, W - 1), edge(0, dy, H - 1)
        k = 1
        while 0 < cx + dx * (k + 1) < W - 1 and 0 < cy + dy * (k + 1) < H - 1:
            k += 1
        ex, ey = cx + dx * k, cy + dy * k
        a = rng.randint(1, min(3, k))
        taken = {(cx, cy), (cx + dx * a, cy + dy * a)}
        sq = [(cx, cy), (cx + dx * a, cy + dy * a)]
        for _ in range(n - 2):
            for _ in range(50):
                q = (min(W - 1, max(0, ex + rng.randint(-3, 3))), min(H - 1, max(0, ey + rng.randint(-3, 3))))
                if q not in taken:
                    break
            taken.add(q)
            sq.append(q)
        cur = c['current']
        order = list(range(n))
        order.remove(cur)
        squares = [None] * n
        squares[cur] = sq[0]
        for i, q in zip(order, sq[1:]):
            squares[i] = q
        c['squares'] = [list(q) for q in squares]
        c['aim'] = list(sq[1])
        c['cells'] = [q for q in c['cells'] if tuple(q[:2]) not in taken]
        c['edge'] = 1
        out.append(c)
    return out


def end_cases(rng, table, rounds):
    """tpov_00e2:237b(flag 0 / 1) on cloud lists round a square: rounds 0..3 and 0xFF, overlapping clouds, bodies (some
    nil) on cells, squares at the arena's edge (s185 lane B)."""
    out = []
    for c in cloud_cases(rng, table, rounds):
        c['kind'], c['flag'] = 'clouds', rng.choice([0, 1])
        for cl in c['clouds']:
            cl['rounds'] = rng.choice([0, 1, 2, 3, 0x7F, 0x80, 0xFE, 0xFF, 0xFF])
            if rng.random() < 0.2:
                cl['x'], cl['y'] = rng.choice([0, 1, 48, 49]), rng.choice([0, 1, 23, 24])
        n = len(c['creatures'])
        ax, ay = c['aim']
        c['bodies'] = [[rng.choice([-1] + list(range(n))), ax + rng.randint(-2, 2), ay + rng.randint(-2, 2),
                        rng.choice([5, 9, 23])] for _ in range(rng.choice([0, 0, 1, 2, 3]))]
        out.append(c)
    return out


def handler_cases(rng, table, rounds):
    out = []
    for c in fight_cases(rng, table, [1] * len(HANDLER_IDS), rounds):
        hid = HANDLER_IDS[len(out) % len(HANDLER_IDS)]
        c['kind'], c['spell'], c['id'] = 'handler', 0, hid
        cur = c['creatures'][c['current']]
        rec = bytearray.fromhex(cur['record'])
        rec[0xB2] = rng.choice([10, 30, 60, 120, rng.randrange(256)])
        cur['record'] = rec.hex()
        cur['effects'] = [bytes([hid, rng.randrange(256), 0, rng.choice([0, 1, 2, 3, 4, 7]), 0]).hex()] + cur.get('effects', [])
        n = len(c['creatures'])
        others = [i for i in range(n) if i != c['current']]
        c['found'] = 1 if rng.random() < 0.85 else 0
        c['targets'] = rng.sample(others, min(len(others), rng.randrange(1, 4))) if others else []
        c['aim'] = list(c['squares'][c['targets'][0]]) if c['targets'] else list(c['squares'][c['current']])
        c['round'] = rng.choice([0, 0, 1, 2])
        out.append(c)
    return out


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = Fight(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    table = o.table()
    o.routines = table['routines']
    ids = FIGHT_IDS
    if os.environ.get('POD_IDS'):
        ids = [int(x) for x in os.environ['POD_IDS'].split(',')]
    rng = random.Random(20261221)
    every = fight_cases(rng, table, [i for i in ids if i != 92], 20 * scale)
    if 92 in ids:  # the cone with another creature to aim at
        every += [c for c in fight_cases(rng, table, [92], 80 * scale) if len(c['creatures']) > 1][:30 * scale]
    if not os.environ.get('POD_IDS') or os.environ.get('POD_HANDLERS'):
        every += handler_cases(rng, table, 10 * scale)
    if 92 in ids:
        every += edge_cone_cases(random.Random(20261386), table, 60 * scale)
    if not os.environ.get('POD_IDS') or {41, 46} & set(ids):
        every += cloud_cases(random.Random(20261385), table, 40 * scale)
        every += end_cases(random.Random(20261387), table, 40 * scale)
    if not os.environ.get('POD_IDS') or os.environ.get('POD_HANDLERS'):
        # more handler cases (s185 lane G): 0x5B aimed at the thrower's own square (no other creature) is not compared
        # (the bolt's unset stack byte, a machine artifact), so a second set keeps 8 or more compared per id
        every += handler_cases(random.Random(20261387), table, 10 * scale)
    if not os.environ.get('POD_IDS') or 84 in ids:
        # s186 lane C: 84 Fear (tpov_00bb:4693: the cone :1736(6, 3) toward the aim, then each target's save and effect
        # 0x6F, the flee bytes); after the others so their cases and seeds stay as they were
        every += fight_cases(random.Random(20261388), table, [84], 30 * scale)
    out, errors = [], 0
    for c in every:
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = getattr(o, c['kind'])(c)
        except Exception as x:  # kept with its error: the test lists them
            errors += 1
            c['result'] = {'error': str(x)[:200], 'log': o.log}
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_spell_fight_oracle.py)',
                   'table': table, 'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
