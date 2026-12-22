#!/usr/bin/env python3
"""DKoK v1.10's cast tpov_00a3:1298 and its spell lists from the program itself (por_emu.py), for DkkSpellProgramTests (Cast).

    python3 -P -E dkk_cast_oracle.py GAMEDIR OUT.json.gz [SPELL...]

Kinds:
- list: tpov_00a3:0a4e(mode) for modes 0, 5, 1 (memorised, to memorise, book), 2, 3, 6 (scrolls), 4 (to learn): the rows' ids, counts, stars,
  headings and items, and the items' hidden bits; with it :0000, :0078, :0380, :054c, :08a5, :097e and :547c.
- scroll: tpov_00a3:54b1(user, item, spell): the item's bytes and whether it leaves the list (tpov_00cf:1824, trapped).
- camp: the cast :1298 outside a fight, whole, with the program's own pick :1182; the member pick tpov_00cf:33c9 and the yes / no
  tpov_00e9:2048 are answered from the case.
- fight: the cast :1298 in a fight, whole, with the fight's own pick tpov_0089:1ff7 on random ground: by the computer with the program's aim
  (:1eeb, :1da5, :44f8, the search :3cac), by the player with the aim screen :3888 answered from the case.
- special: the unit's monster specials (handlers 78, 81, 85, 90, 100, 104) called as the effect dispatch does, their pick the
  program's own by the computer.
- stone: Stone to Flesh (66) in a fight on a stoned creature whose body lies on the ground (the body list DS:BD3A + 7k, count DS:BD79),
  sometimes under another creature. Out also: the bodies.
Out of a cast: the done byte, the records, the effects, the seed, the aim, and in a fight the ground, the slots and the facing.
Nothing from the game is stored: records are random bytes, the output is the program's answers.
"""
import gzip
import json
import multiprocessing
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import dkk_spells_oracle as so  # noqa: E402
from dkk_spells_oracle import Dkk, REC, EFFECTS, ITEMS, COMBAT, PART, TILES, SEEN  # noqa: E402

ITEM_SIZE, NODES, IDS, COUNTS, CURITEM, ROWS, ROWITEMS, CLASSES = 0x3F, 0x87F6, 0x8844, 0x87FA, 0xC14C, 0x8952, 0x888E, 0x9AA6
YES, AREAS = 0x57C0, 0x4558
SPELLS = 0x6A80
BODIES, BODYCOUNT = 0xBD3A, 0xBD79
# Spells on the cone :175d. Aimed at the caster's own square its line has no step and it walks on by stack bytes it never set: left out.
CONES = (84, 92)


class Cast(Dkk):
    def __init__(self, game, fight):
        super().__init__(game, fight)
        self.fight = fight
        self.log = []
        self.trap_ovr(self.at(0xCF, 0x33C9), Cast.member)
        self.trap_ovr(self.at(0xCF, 0x2DB0), Emu.ret(0))
        self.trap_ovr(self.at(0xE9, 0x2048), Cast.yesno)
        self.trap_ovr(self.at(0xE9, 0x0F1B), Dkk.menu)
        self.trap_ovr(self.at(0xCF, 0x1824), Cast.leaves)
        self.trap_start(0, 0x1674, Emu.ret(self.startbytes(0x1674)))
        self.trap_start(0, 0x51AA, Emu.ret(self.startbytes(0x51AA)))
        self.trap_ovr(self.at(0xA3, 0x552A), lambda e: (e.log.append('said'), e.pop_ret(e.argbytes(0xA3, 0x552A)))[1])
        if fight:
            del self.traps[self.unit_linear(self.at(0xA3, 0x1182))[0]]
            self.trap_ovr(self.at(0x89, 0x3888), Cast.aim)
            self.trap_ovr(self.at(0x102, 0x0C6F), Cast.face)
            self.trap_ovr(self.at(0x102, 0x04E8), Emu.ret(self.argbytes(0x102, 0x04E8)))
            stub = 0x89
            base = stub * 16
            hits = [o for o in range(0x20, 0x200, 5) if self.rb(base + o, 2) == b'\xcd\x3f' and struct.unpack('<H', self.rb(base + o + 2, 2))[0] == 0x1FF7]
            assert hits == [0x5C], hits  # tpov_004b:00ec sets DS:C150 to 0089:005C at a fight's start
            self.pick_ptr = (stub, hits[0])

    def face(self):
        """0c6f(creature, dir, redraw, mode): only the facing kept (+9 of the combat record), nothing drawn."""
        rec = self.ptr(self.arg(8) * 16 + self.arg(6) + COMBAT)
        self.wb(self.lin(rec) + 9, [self.arg(4) & 0xFF])
        self.pop_ret(10)

    def yesno(self):
        y = self.dsb(YES)
        self.log.append('asked')
        self.pop_ret(self.argbytes(0xE9, 0x2048), y if self.answers['yes'] else y ^ 1)

    def leaves(self):
        self.log.append('leaves')
        self.pop_ret(8)

    def member(self):
        """33c9(prompt, 1, 1, var member), the var pushed last: the member picked, or nil."""
        k = self.answers['member']
        lin = self.arg(2) * 16 + self.arg(0)
        self.log.append('remembered %d' % self.index(self.ptr(lin)))
        self.put(lin, self.ptrs[k] if k >= 0 else None)
        self.pop_ret(self.argbytes(0xCF, 0x33C9))

    def index(self, p):
        return self.ptrs.index(p) if p in self.ptrs else -1

    def aim(self):
        """3888(current, range, 0, area, creature, var done, var result)."""
        res, done = self.arg(2) * 16 + self.arg(0), self.arg(6) * 16 + self.arg(4)
        self.log.append('aim %d %d %d' % (self.arg(14) & 0xFF, self.arg(10) & 0xFF, self.arg(8) & 0xFF))
        a = self.answers['aims'].pop(0) if self.answers['aims'] else None
        self.wb(res, bytes(7))
        self.wb(done, [int(a is not None)])
        if a is not None:
            k, x, y = a
            self.put(res, self.ptrs[k] if k >= 0 else None)
            self.wb(res + 4, [x, y])
        self.pop_ret(self.argbytes(0x89, 0x3888))


def sparse(r):
    return [[i, b] for i, b in enumerate(r) if b]


def reader(rng):
    r = so.record(rng)
    for k in range(74):
        r[REC + k] = rng.choice([0, 0, 0, rng.randint(1, 114), rng.randint(1, 114) | 0x80, rng.randint(101, 107)])
    for k in range(1, 115):
        r[REC + 0x49 + k] = rng.choice([0, 0, 0, 1])
    for k in range(0xD4, 0xDC):
        r[REC + k] = rng.choice([0, 1, 2])
    for k in range(4):
        r[0x89 + k] = rng.choice([0, 0, 0, 7])
    r[0x24] = rng.choice([1, 2, 1, 2, 0, 3])
    for k in range(8):
        r[0x45 + k] = rng.choice([0, 0, rng.randint(1, 18), 0xFF])
    return r


def scrolls(rng, least):
    out = []
    for _ in range(max(least, rng.choice([0, 1, 1, 2, 3, 4, 6]))):
        it = bytearray(rng.randrange(256) for _ in range(ITEM_SIZE))
        it[0x2E] = rng.choice([0x27, 0x28, 0x27, 0x28, rng.randrange(0x50)])
        it[0x2F] = rng.choice([100, 101, 102, 103, 0, rng.randrange(256)])
        it[0x35] = rng.choice([0, 0x20, 0x10, 0x30, 0x21, 0x14, 0x28, rng.randrange(256)])
        for k in range(3):
            it[0x3C + k] = rng.choice([0, 0, rng.randint(1, 114), rng.randint(1, 114), rng.randint(1, 114) | 0x80, 0x80])
        out.append(bytes(it))
    return out


def nodes(e):
    out, p = [], e.ptr(e.ds(NODES))
    while p != (0, 0) and len(out) < 300:
        b = e.rb(e.lin(p), 0x2E)
        t = b[1:1 + b[0]].decode('latin-1')
        out.append('H' if b[0x29] else ('*' if '*' in t[:2] else '') + 'x%d' % (int(t[t.rindex('(') + 1:-1]) if t.endswith(')') else 1))
        o, s = struct.unpack('<HH', b[0x2A:0x2E])
        p = s, o
    return out


def list_case(e, rng, mode):
    rec, items = reader(rng), scrolls(rng, 1 if mode == 2 else 0) if mode in (2, 3, 6) else []
    if mode in (0, 5) and rng.random() < 0.05:
        rec[REC:] = bytes(len(rec) - REC)
    chain = [[rng.choice([0x10, rng.randint(1, 60)]), 0, 0, 0] for _ in range(rng.choice([0, 0, 1, 2]))]
    classes = {t: rng.choice([12, 12, rng.randrange(20)]) for t in sorted({i[0x2E] for i in items})}
    fight = rng.choice([2, 2, 5])
    e.place([rec], [chain], fight)
    ptrs = [e.alloc(ITEM_SIZE) for _ in items]
    for i, it in enumerate(items):
        e.wb(e.lin(ptrs[i]), it)
        e.put(e.lin(ptrs[i]) + 0x2A, ptrs[i + 1] if i + 1 < len(items) else None)
    e.put(e.lin(e.ptrs[0]) + ITEMS, ptrs[0] if ptrs else None)
    for t, v in classes.items():
        e.set_dsb(CLASSES + 16 * t, v)
    e.set_dsptr(CURITEM, ptrs[0] if ptrs else (0, 0))
    e.wb(e.ds(COUNTS), bytes(0x4A))
    e.set_dsb(ROWS, 0)
    ok = e.call(e.at(0xA3, 0x0A4E), [mode])[0] & 0xFF
    rows = [e.ptr(e.ds(ROWITEMS + 4 * k)) for k in range(e.dsb(ROWS))] if mode in (3, 6) else []
    return dict(mode=mode, fight=fight, rec=sparse(rec), chain=chain, items=[i.hex() for i in items], classes=list(classes.items()), ok=ok,
                nodes=nodes(e), ids=list(e.rb(e.ds(IDS), 0x4A)), rowitems=[ptrs.index(p) if p in ptrs else -1 for p in rows],
                hidden=[e.rb(e.lin(p) + 0x35)[0] for p in ptrs])


def scroll_case(e, rng):
    it = scrolls(rng, 1)[0]
    spell = rng.choice([it[0x3C] & 0x7F, it[0x3D] & 0x7F, it[0x3E] & 0x7F, rng.randint(1, 114)])
    e.place([so.record(rng)])
    p, e.log = e.alloc(ITEM_SIZE), []
    e.wb(e.lin(p), it)
    e.call(e.at(0xA3, 0x54B1), [*e.ptrs[0], *p, spell])
    return dict(item=it.hex(), spell=spell, after=e.rb(e.lin(p), ITEM_SIZE).hex(), leaves=e.log == ['leaves'])


def party(rng, n, spell):
    recs = [so.record(rng) for _ in range(n + 1)]
    recs[0][0xC7], recs[0][0xC8] = 0, 1
    if rng.random() < 0.8:
        recs[0][0x45 + rng.choice([0, 5])] = rng.randint(1, 18)
    for k in rng.sample(range(74), rng.choice([0, 1, 1, 2])):
        recs[0][REC + k] = spell | rng.choice([0, 0, 0, 0x80])
    chains = [[[rng.choice(SEEN + [0x19]), rng.choice([0, 10, 300]), rng.choice([0, 1, 8, 12]), 0]
               for _ in range(rng.choice([0, 0, 0, 1, 2]))] for _ in recs]
    if rng.random() < 0.4:
        chains[0].append([0x19, 0, 0, 0])
    return recs, chains


def camp_case(e, rng, spell):
    n = rng.choice([1, 2, 3])
    recs, chains = party(rng, n, spell)
    if spell in (7, 66, 75):
        for r in recs[1:]:
            r[0xC7] = rng.choice([1, 6, 6, 6, 7, 8, 0])
            r[0xC8] = int(r[0xC7] == 0)
            r[0xD6] = r[0xD6] if r[0xC8] else 0
    for r in recs:
        if not any(0 < v < 0x80 for k, v in enumerate(r[0x45:0x4D]) if k != 1):  # see dkk_spells_oracle.py: no class, an unset byte
            r[0x47] = r[0x4F] = 5
    e.place(recs, chains, 2)
    e.set_dsptr(so.TABLE, e.dsptr(so.TABLE))
    remembered = rng.choice([-1, -1, *range(n + 1)])
    e.set_dsptr(0xC43D, e.ptrs[remembered] if remembered >= 0 else (0, 0))
    e.answers = dict(member=rng.choice([-1, *range(n + 1), *range(n + 1)]), yes=rng.random() < 0.6, menu=rng.randrange(2))
    item = int(rng.random() < 0.3)
    e.set_dsb(so.ITEM, item)
    seed, e.log = rng.randrange(1 << 32), []
    e.seed(seed)
    announce, cell = rng.randrange(2), e.alloc(2)
    out = dict(spell=spell, recs=[sparse(r) for r in recs], chains=chains, item=item, remembered=remembered, announce=announce, seed=seed, **e.answers)
    try:
        e.call(e.at(0xA3, 0x1298), [spell, 0, announce, *cell], limit=5_000_000)
    except Exception as x:  # noqa: BLE001
        return dict(out, error=str(x)[:100])
    return dict(out, done=e.rb(e.lin(cell))[0], log=e.log, out=e.back(recs), after=[e.chain(i) for i in range(n + 1)], end=e.seed(),
                left=e.index(e.dsptr(0xC43D)))


def fight_case(e, rng, spell, ai, special=0, stone=0):
    n = rng.randint(2, 6)
    recs, chains = party(rng, n, spell)
    side = rng.randrange(2)
    recs[0][0xC9] = side
    if special:
        chains[0].append([special, 0, rng.choice([0, 1, 2, 3]), 0])
    for r in recs[1:]:
        r[0xC9] = 1 - side if rng.random() < 0.65 else side
        if spell in (35, 7, 66, 75) and not any(0 < v < 0x80 for k, v in enumerate(r[0x45:0x4D]) if k != 1):
            r[0x47] = r[0x4F] = 5
    if not any(0 < v < 0x80 for k, v in enumerate(recs[0][0x45:0x4D]) if k != 1):
        recs[0][0x47] = recs[0][0x4F] = 5
    if stone:
        recs[1][0xC7], recs[1][0xC8], recs[1][0xD6] = 7, 0, 0
        recs[2][0xC7], recs[2][0xC8] = 0, 1
    arena = so.ground(e, rng)
    cx, cy = rng.choice([(rng.randint(5, 44), rng.randint(4, 20)), (rng.randint(8, 41), rng.randint(6, 18))])
    taken, slots = set(), []
    for r in recs:
        while True:
            x, y = cx + rng.randint(-5, 5), cy + rng.randint(-4, 4)
            sq = so.squares(e, x, y, r[0x29])
            if all(0 <= a < 50 and 0 <= b < 25 and (a, b) not in taken for a, b in sq):
                break
        if r[0xC8]:
            taken.update(sq)
            for a, b in sq:
                if e.dsb(TILES + 4 * arena[b * 50 + a]) == 0xFF:
                    arena[b * 50 + a] = 0x17
        slots.append([x, y, r[0x29] if r[0xC8] else 0])
    bodies = []
    if stone:
        if rng.random() < 0.35:
            slots[1][:2] = slots[2][:2]
        for i in range(1, n + 1):
            x, y = slots[i][:2]
            if not recs[i][0xC8] and [x, y] not in [b[1:3] for b in bodies]:
                bodies.append([i, x, y, arena[y * 50 + x]])
                arena[y * 50 + x] = 0x1F
        rng.shuffle(bodies)
    e.place(recs, chains)
    e.set_dsb(BODYCOUNT, len(bodies))
    for j, (i, x, y, under) in enumerate(bodies):
        e.put(e.ds(BODIES + 7 * (j + 1)), e.ptrs[i])
        e.wb(e.ds(BODIES + 7 * (j + 1) + 4), [x, y, under])
    e.set_dsptr(so.TABLE, e.pick_ptr)
    a = e.alloc(7 + 1250)
    e.wb(e.lin(a) + 2, bytes([max(0, cx - 3), max(0, cy - 3), 0, 1, 0]))
    e.wb(e.lin(a) + 7, arena)
    e.set_dsptr(so.ARENA, a)
    for i, (x, y, size) in enumerate(slots):
        e.wb(e.ds(so.SLOTS + 4 * (i + 1)), [x, y])
        e.set_dsb(so.SLOTS + 3 + 4 * (i + 1), size)
        e.set_dsptr(so.WHO + 4 * (i + 1), e.ptrs[i])
    e.set_dsb(so.SLOTS + 3, n + 1)
    e.call(e.at(0x102, 0x05B2))
    outdoor, rnd = rng.randrange(2), rng.randrange(3)
    e.wb(e.lin(e.area) + so.OUTDOOR, [outdoor])
    e.set_dsb(so.ROUND, rnd)
    item = int(rng.random() < 0.25 and not special)
    e.set_dsb(so.ITEM, item)
    up = [i for i in range(n + 1) if recs[i][0xC8]]
    aims, area = [], e.dsb(SPELLS + 16 * spell + 6) & 15
    if not ai:
        for _ in range(rng.choice([1, 2, 3, 5, 5])):
            if 8 <= area <= 14 and rng.random() < 0.5:
                aims.append([-1, min(49, max(0, cx + rng.randint(-5, 5))), min(24, max(0, cy + rng.randint(-4, 4)))])
            else:
                k = rng.choice(up)
                aims.append([k, *slots[k][:2]])
        if stone:
            aims = [[1, *slots[1][:2]]]
        if spell in CONES:
            aims = [x for x in aims if x[1:] != slots[0][:2]]
    e.answers = dict(yes=True, menu=rng.randrange(2), aims=[list(x) for x in aims])
    seed, e.log = rng.randrange(1 << 32), []
    e.seed(seed)
    cell = e.alloc(4)
    out = dict(spell=spell, ai=ai, special=special, recs=[sparse(r) for r in recs], chains=chains, arena=arena.hex(), slots=slots, outdoor=outdoor, round=rnd,
               item=item, menu=e.answers['menu'], aims=aims, seed=seed, bodies=bodies)
    try:
        if special:
            e.put(e.lin(cell), e.ptrs[0])
            node = e.ptr(e.lin(e.ptrs[0]) + EFFECTS)
            while e.rb(e.lin(node), 1)[0] != special:
                node = e.ptr(e.lin(node) + 5)
            e.call(e.dsptr(0xBE7E + 4 * special), [*cell, *node, 0], limit=12_000_000)
        else:
            e.call(e.at(0xA3, 0x1298), [spell, ai, 1, *cell], limit=12_000_000)
    except Exception as x:  # noqa: BLE001
        return dict(out, error=str(x)[:100])
    ends = [list(e.rb(e.ds(so.SLOTS + 4 * (i + 1)), 4)) for i in range(n + 1)]
    new = e.rb(e.lin(a) + 7, 1250)
    left = [[e.index(e.ptr(e.ds(BODIES + 7 * (j + 1)))), *e.rb(e.ds(BODIES + 7 * (j + 1) + 4), 3)] for j in range(e.dsb(BODYCOUNT))]
    return dict(out, done=e.rb(e.lin(cell))[0], log=e.log, out=e.back(recs), after=[e.chain(i) for i in range(n + 1)], end=e.seed(), left=left,
                ground=[[i, new[i]] for i in range(1250) if new[i] != arena[i]], ends=[[v[0], v[1], v[3]] for v in ends],
                aim=list(e.rb(e.ds(0xC441), 2)), facing=e.rb(e.lin(e.fights[0]) + 9)[0])


def work(job):
    game, kind, args, count = job
    rng = random.Random('%s %s 232' % (kind, args))
    global EMU
    try:
        EMU
    except NameError:
        EMU = {}
    fight = kind in ('fight', 'special', 'stone')
    if fight not in EMU:
        EMU[fight] = Cast(game, fight)
    fn = dict(list=list_case, scroll=scroll_case, camp=camp_case, fight=fight_case, special=fight_case, stone=fight_case)[kind]
    return kind, [fn(EMU[fight], rng, *args) for _ in range(count)]


def main():
    game, path = sys.argv[1:3]
    only = [int(x) for x in sys.argv[3:]] or range(1, 115)
    jobs = [(game, 'list', (m,), 80) for m in (0, 5, 1, 2, 3, 6, 4)] + [(game, 'scroll', (), 150)]
    for s in only:
        jobs += [(game, 'camp', (s,), 8), (game, 'fight', (s, 1), 16), (game, 'fight', (s, 0), 8)]
    if len(sys.argv) == 3:
        jobs += [(game, 'special', (0, 1, k), 60) for k in so.SPECIALS]
        jobs += [(game, 'stone', (66, 0, 0, 1), 80)]
    out = dict(source='dkk_cast_oracle.py', list=[], scroll=[], camp=[], fight=[], special=[], stone=[])
    with multiprocessing.Pool(min(6, os.cpu_count() or 1)) as pool:
        for kind, cases in pool.imap(work, jobs, 4):
            out[kind] += cases
    bad = {}
    for kind in ('camp', 'fight', 'special', 'stone'):
        for t in out[kind]:
            if 'error' in t:
                bad.setdefault((kind, t.get('ai'), t['error']), set()).add(t['spell'] or t['special'])
    print({k: len(v) for k, v in out.items() if k != 'source'}, 'errors', bad)
    with open(path, 'wb') as f, gzip.GzipFile('', 'wb', 9, f, 0) as z:
        z.write(json.dumps(out, separators=(',', ':')).encode())


if __name__ == '__main__':
    main()
