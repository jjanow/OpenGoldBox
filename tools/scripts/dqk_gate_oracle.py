#!/usr/bin/env python3
"""The Dark Queen's script routines the other oracles left to reading, run by the program itself, for DqkGateProgramTests (s237).

usage: dqk_gate_oracle.py DQKFLAT.EXE ITEM.DAT OUT.json.gz

Kinds: read (0x40B57 on the special cells, $003D's 0x610E7 with them), write (0x40992), damage (0x4256C with 0x41810; saves, attack rolls, dice
and the blow 0x0B380 are answered here and written down), build (0x43042 with 0x42CBC, then the terrain's 0x419CE; the record loader 0x40415 is
answered), ahead (0x40483), treasure (0x423E7), clock (0x43B26 with the clock 0x061AD, the effects' countdown 0x05EFF left out),
kinds (0x5E2A7, an item put on or taken off, by its kind), slots (0x44EEB, the slot page), gems (0x49B6C, Appraise, every d100 roll).
"""
import gzip
import json
import random
import struct
import sys

from unicorn.x86_const import UC_X86_REG_DX

from dqk_emu import Dqk
from dqk_town_oracle import drawn, segments

SIZE, ITEM = 0x19E, 0x3D


def main(argv):
    em, r = Dqk(argv[0]), random.Random(2377)
    def rnd(n):
        given['below'], given['drawn'] = n, drawn(em, n)
        return given['drawn']

    em.random = rnd
    given = {}
    segments(em)
    nearest = em.seg
    em.seg = lambda at: 0x6400 if at == 0x44EEB else nearest(at)  # its jump table is read from here
    glob, area = em.alloc(0x410), em.alloc(0x1000)
    em.set(0xB20F, em.ptr(glob))
    em.set(0xCA08, em.ptr(area))
    table = b'\xff' * 17 + open(argv[1], 'rb').read()  # as in the program's memory: id 0 is no item
    items = em.alloc(len(table) + 16)
    em.wb(items, table)
    em.set(0xC6DE, em.ptr(items))
    mark, log, fx = em.at, [], set()
    recs = []
    out = {k: [] for k in ('read', 'write', 'damage', 'build', 'ahead', 'treasure', 'clock', 'kinds', 'slots', 'gems')}

    def who(k=0):
        p = em.farg(k)
        return recs.index(p) if p in recs else -1

    for at in (0x30ED0, 0x1339C, 0x103E7, 0x1F5EA, 0x10883, 0x056D4, 0x0D35F, 0x0CD31, 0x0D3C1, 0x3110B, 0x12F50, 0x108BA, 0x1299F, 0x312C8, 0x12636, 0x05EFF):
        em.trap(at, lambda e: None)
    def loaded(e):
        """0x31D33(count): the next operands, 0x31E32(k) then gives one."""
        given['now'] = given['queue'].pop(0)
        assert len(given['now']) == e.arg(0) & 0xFF, given

    em.trap(0x31D33, loaded)
    em.trap(0x31E32, lambda e: given['now'][(e.arg(0) & 0xFF) - 1])
    em.trap(0x0B314, lambda e: 1 if e.farg(0) in fx and e.arg(2) & 0xFF == 5 else 0)

    def people(n):
        em.at = mark
        recs.clear()
        for _ in range(n):
            recs.append(em.alloc(SIZE + 16))
        for a, b in zip(recs, recs[1:] + [0]):
            em.wb(a, em.ptr(b))
        em.set(0xC6E5, em.ptr(recs[0]) if recs else bytes(4))
        em.set(0xAD67, em.ptr(recs[0]) if recs else bytes(4))

    def newmap():
        h, w = r.randrange(10, 29), r.randrange(10, 29)
        planes = [bytes(r.choice((0, r.randrange(256))) for _ in range(w * h)) for _ in range(4)]
        em.wb(area, bytes((h, w)) + bytes(6))
        for p, a in zip(planes, (8, 0x318, 0x628, 0x938)):
            em.wb(area + a, p)
        return w, h, planes

    # ---- cells
    for _ in range(6):
        w, h, planes = newmap()
        rows, free, clock = [], [], []
        for _ in range(60):
            people(r.randrange(1, 5))
            fx.clear()
            if r.random() < .4:
                fx.add(r.choice(recs))
            x, y = r.randrange(-1, w + 1), r.randrange(-1, h + 1)
            pos = [x & 0xFF, y & 0xFF, r.randrange(8), r.randrange(16), r.randrange(256)]
            dungeon = r.randrange(2)
            em.wb(glob, bytes(0x401))
            em.wb(glob + 0x22, [dungeon])
            em.wb(glob + 0x3D, [r.randrange(4, 256)])  # what a plain read would give
            em.set(0xC9F0, pos)
            rows.append([dungeon, recs.index(next(iter(fx))) if fx else -1, len(recs)] + pos +
                        [em.call(0x40B57, a, r.choice((0, 1))) for a in (0x10, 0x11, 0x23, 0x2D, 0x32, 0x34, 0x35, 0x3D)])
        for _ in range(60):
            x, y, f, dungeon = r.randrange(w), r.randrange(h), r.choice((0, 2, 4, 6)), r.choice((0, 1, 1, 1))
            em.wb(glob, bytes(0x401))
            em.wb(glob + 0x22, [dungeon])
            em.wb(glob + 0x38, [9])
            free.append([dungeon, x, y, f, em.call(0x40483, x, y, f) & 0xFF, em.rb(glob + 0x38, 1)[0]])
        for _ in range(60):
            x, y, f = r.randrange(w), r.randrange(h), r.choice((0, 2, 4, 6))
            at = [r.randrange(10), r.choice((0, 9, r.randrange(10))), r.choice((5, r.randrange(6))), r.choice((23, r.randrange(24))), r.choice((29, r.randrange(30))),
                  r.choice((11, r.randrange(12))), r.randrange(99)]
            em.at = mark
            people(1)
            search = r.randrange(4)
            em.wb(glob, bytes(0x401))
            em.wb(glob + 5, at)
            em.wb(glob + 0x19, [search])
            em.set(0xAE57, struct.pack('<H', 4))
            em.set(0xC9F0, [x, y, f, 0, 0])
            em.call(0x43B26)
            clock.append([x, y, f, search] + at + list(em.rb(glob + 5, 7)))
        m = {'w': w, 'h': h, 'planes': b''.join(planes).hex()}
        out['read'].append(dict(m, cases=rows))
        out['ahead'].append(dict(m, cases=free))
        out['clock'].append(dict(m, cases=clock))
    for _ in range(300):
        a = r.choice((0x11, 0x1A, 0x22, 0x34, 0x35, 0x3A, 0x3D, 0x97))
        v, kind = r.choice((0, 0, 1, 2, 3, 5, 6, 7, 9, 0x1FF, 0x203)), r.choice((0, 1, 1, 3))
        cells = [r.randrange(2), r.randrange(2), r.randrange(7)]  # $001A's mark, $0022, $003A
        em.wb(glob, bytes(0x401))
        em.wb(glob + 0x22, [cells[1]])
        em.wb(glob + 0x3A, [cells[2]])
        em.set(0xC9F0, [3, 4, 0, 0, 0])
        em.set(0xCA07, [cells[0]])
        em.set(0xCA03, struct.pack('<H', 5))
        em.set(0xAE57, struct.pack('<H', 4 if cells[1] else 3))
        em.set(0xAE67, struct.pack('<H', 1))
        em.set(0xB7F8, [0])
        em.call(0x40992, a, v, kind)
        out['write'].append([a, v, kind] + cells + [em.word(glob + a), *em.rb(em.ds(0xC9F0), 3), em.word(em.ds(0xAE57)), em.word(em.ds(0xAE67)), em.get(0xCA07), em.get(0xB7F8),
                                                    em.word(em.ds(0xCA03))])

    # ---- damage
    def save(e):
        log.append(['save', who(), e.arg(2) & 0xFF, e.arg(3) & 0xFF, r.randrange(2)])
        return log[-1][4]

    def hit(e):
        log.append(['hit', who(), e.arg(2) & 0xFF, r.randrange(2)])
        return log[-1][3]

    def roll(e):
        if 'roll' in given:
            return given['roll']
        n, s = e.arg(0) & 0xFF, e.arg(1) & 0xFF
        log.append(['dice', n, s, sum(r.randrange(s) + 1 for _ in range(n))])
        return log[-1][3]

    em.trap(0x08576, save)
    em.trap(0x083D0, hit)
    em.trap(0x08658, roll)
    em.trap(0x0B380, lambda e: log.append(['blow', who(), e.arg(2)]))
    for _ in range(400):
        n = r.randrange(1, 8)
        people(n)
        party = []
        for p in recs:
            c = [r.choice((0, 0, 1, 5, 4)), r.choice((1, 1, 1, 0)), r.randrange(1, 60)]  # status, in play, hit points
            em.wb(p + 0x64, [c[0], 0])
            em.wb(p + 0x18B, [c[1]])
            em.wb(p + 0x198, [c[2]])
            party.append(c)
        k = r.randrange(n)
        em.set(0xAD67, em.ptr(recs[k]))
        em.wb(glob + 0x20, [n])
        em.set(0xAE57, struct.pack('<H', 4))
        f = r.choice((0x80, 0x90, 0xA0, 0xB0, 0xC0, 0xD0, 0xE0, 0xF4, 0x92, 0xD0, r.randrange(1, 7)))
        ops = [f, r.randrange(1, 9), r.choice((4, 6, 12)), r.choice((0, 2, 255)), r.choice((0, 1, 3, 4)) | (r.choice((0, 0x80)) if f & 0x80 else 0)]
        given['queue'] = [ops]
        log.clear()
        em.call(0x4256C)
        out['damage'].append({'party': party, 'who': k, 'ops': ops, 'log': [list(x) for x in log], 'status': [em.word(p + 0x64) for p in recs], 'gone': em.get(0xB7A7)})

    # ---- monsters
    made = {}

    def load(e):
        """0x40415(id, far record, far items, far effects)."""
        i = e.arg(0) & 0xFF
        m = made[i]
        rec = em.alloc(SIZE + 16)
        em.wb(rec, m['rec'])
        for size, count, link, head in ((ITEM, m['items'], 0, 8), (9, m['effects'], 5, 4)):
            ps = [em.alloc(size + 1) for _ in range(count)]
            for j, (a, b) in enumerate(zip(ps, ps[1:] + [0])):
                em.wb(a, bytes(size))
                em.wb(a + (0x28 if size == ITEM else 0), [j + 1])
                em.wb(a + link, em.ptr(b))
            em.wb(rec + head, em.ptr(ps[0]) if ps else bytes(4))
            em.wb(e.farg(3 if size == ITEM else 5), em.ptr(ps[0]) if ps else bytes(4))
        em.wb(e.farg(1), em.ptr(rec))
        log.append(i)
        return 0

    def chain(p, link):
        while p:
            yield p
            p = em.far(p + link)

    em.trap(0x40415, load)
    for _ in range(150):
        people(r.randrange(1, 7))
        made.clear()
        terrain, hard = r.randrange(7), r.randrange(0, 7)
        queue = [[k + 100, r.choice((0, 1, 2, 5, 12, 20)), k + 1] for k in range(r.randrange(1, 7))]
        for i in [q[0] for q in queue] + [20, 42, 17, 61, 21, 7]:
            c = bytearray(SIZE)
            c[0x64] = r.choice((0, 1))
            c[0x66] = r.choice((0, 1, 1))
            c[0x5C] = r.choice((0, 0, 3))
            c[0x9B] = r.choice((0x80, 0xB2, 0))
            c[0x89] = r.choice((1, 3, 40, 200, r.randrange(1, 256)))
            c[0x198] = r.choice((c[0x89], max(1, c[0x89] - 1), 1))
            c[0x68] = i
            made[i] = {'rec': bytes(c), 'items': r.randrange(3), 'effects': r.randrange(3)}
        em.wb(glob, bytes(0x401))
        em.wb(glob + 0x27, [hard])
        em.wb(glob + 0x3A, [terrain])
        em.set(0xC6F1, [0])
        em.set(0xC2ED, [0])
        em.set(0xAD6B, [8 + len(queue)])
        for k, q in enumerate(queue):
            for a, v in zip((0xC7C4, 0xC7CA, 0xC7BE), q):
                em.set(a + 8 + k, [v])
        log.clear()
        em.call(0x43042)
        first = [em.get(0xC6F1), em.get(0xC2ED)]
        em.call(0x419CE)
        got = []
        for p in list(chain(em.far(em.ds(0xC6E5)), 0))[len(recs):]:
            b = em.rb(p, SIZE)
            got.append([b[0x68], b[0x64], b[0x66], b[0x9B], b[0x89], b[0x198], b[0xC5], [em.rb(a + 0x28, 1)[0] for a in chain(em.far(p + 8), 0)],
                        [em.rb(a, 1)[0] for a in chain(em.far(p + 4), 5)]])
        out['build'].append({'party': len(recs), 'terrain': terrain, 'hard': hard, 'queue': queue, 'loaded': log[:], 'first': first,
                             'made': {str(i): [m['rec'].hex(), m['items'], m['effects']] for i, m in made.items()},
                             'got': got, 'count': em.get(0xC6F1), 'slot': em.get(0xAD6B), 'same': int(em.far(em.ds(0xAD67)) == recs[0])})

    # ---- treasure
    em.trap(0x41D43, lambda e: em.wb(e.farg(0), bytes((0x27, 0x66, 0x27)) + bytes(14)))
    for _ in range(100):
        em.at = mark
        em.set(0xB1DB, bytes(12))
        em.set(0xB1E7, bytes(4))
        calls = []
        for _ in range(r.randrange(1, 3)):
            ids = [r.choice((r.randrange(1, 255), 255, r.randrange(1, 40))) for _ in range(r.randrange(0, 6))]
            money = [r.choice((0, 7, 300, 60000)) for _ in range(3)]
            given['queue'] = [money + [len(ids)], ids]
            calls.append([money, ids])
            em.call(0x423E7)
        out['treasure'].append({'calls': calls, 'money': [struct.unpack('<I', em.rb(em.ds(a), 4))[0] for a in (0xB1DB, 0xB1DF, 0xB1E3)],
                                'items': [em.rb(a + 0x28, 17).hex() for a in chain(em.far(em.ds(0xB1E7)), 0)]})

    # ---- an item's kind; the slot page; Appraise
    em.at = mark
    page = []
    rec, item, flag = em.alloc(SIZE + 16), em.alloc(0x40), em.alloc(4)
    em.set(0xAD67, em.ptr(rec))
    em.set(0xC6E5, em.ptr(rec))
    em.trap(0x53775, lambda e: log.append(['effect', e.arg(0) & 0xFF, e.arg(5) & 0xFF]))
    em.trap(0x08AEC, lambda e: log.append(['strength', e.arg(2) & 0xFF]))
    em.trap(0x06E6D, lambda e: log.append(['end', e.arg(2) & 0xFF]))
    em.trap(0x5B73B, lambda e: log.append(['cast', e.arg(0) & 0xFF]))
    em.trap(0x0CA66, lambda e: page.append([e.arg(0) & 0xFF, (e.arg(1) & 0xFF) - 0x12, e.arg(6)]) if e.arg(0) & 0xFF > 13 else None)
    for at in (0x0D369, 0x0B11C, 0x0B277, 0x0E1B5, 0x0E51C, 0x0A7C2):
        em.trap(at, lambda e: None)

    def far(p):
        o = em.ptr(p)
        return o[0] | o[1] << 8, o[2] | o[3] << 8

    def person():
        c = bytearray(SIZE)
        for k in range(7):
            c[0xA5 + k] = r.choice((0, r.randrange(1, 41)))
        c[0x19B], c[0x19D], c[0x18B] = r.randrange(8), r.randrange(1, 4), 1
        for k in range(r.choice((0, 5, 30, 137))):
            c[0xCE + k] = r.choice((0, r.randrange(1, 141), r.randrange(1, 100), 0x80 | r.randrange(1, 120)))
        for k in range(36):
            c[0x167 + k - 9 * (k > 26)] = r.choice((0, r.randrange(8)))
        return c

    for i in range(300):
        c, kind, on = person(), (r.choice((1, r.randrange(16))) | r.choice((0, 0x80))), r.randrange(2)
        # a level 5 mage spell with bit 7 reads behind the table in the program: left out
        for k in range(0x89):
            if kind & 0x7F == 1:
                c[0xCE + k] &= 0x7F
        em.wb(rec, c)
        em.wb(item, bytes(0x40))
        em.wb(item + 0x37, [r.choice((5, 0x8C, 200)), kind])
        em.set(0xAE57, struct.pack('<H', 4))
        log.clear()
        em.call(0x5E2A7, *far(item), on)
        after = em.rb(rec, SIZE)
        out['kinds'].append({'rec': c.hex(), 'item': list(em.rb(item + 0x37, 2)), 'on': on, 'log': log[:], 'five': after[0x17D], 'spells': after[0xCE:0xCE + 0x89].hex()})

    em.trap(0x12ED7, lambda e: page.append(['moon', e.arg(0) & 0xFF]))
    for i in range(300):
        c, moons = person(), [r.randrange(4) for _ in range(3)]
        deity = [k for k in range(0xCE, 0xCE + 0x89) if 0x39 <= c[k] & 0x7F <= 0x40 and c[k] & 0x7F != 0x3A]
        for k in deity[0 if c[0x19B] == 6 or not c[0xA5] else 1:]:
            c[k] = 0  # nobody holds more of the deity's spells than he may: the program's cell would be blank
        em.wb(rec, c)
        em.wb(glob, bytes(0x401))
        em.wb(glob + 0x1FA, moons)
        page.clear()
        em.call(0x44EEB)
        out['slots'].append({'rec': c.hex(), 'moons': moons, 'page': page[:]})

    def fresh(e):
        """A new item: a far pointer in DX:AX."""
        o, g = far(item)
        e.uc.reg_write(UC_X86_REG_DX, g)
        return o

    em.trap(0x0FFD9, lambda e: given['menu'].pop(0))
    em.trap(0x491F0, lambda e: given['heavy'])
    em.trap(0x12E92, fresh)
    em.trap(0x4926A, lambda e: log.append(['sold', e.arg(0)]))
    for jewel, sell in ((0, 0), (1, 0), (1, 1)):  # the last pass sells every jewel: a kept one is lost with its value
        for d in range(1, 101):
            em.at = mark + 0x400
            c = bytearray(SIZE)
            c[0x4E + 2 * jewel] = 2
            c[0xC9] = r.choice((3, 15, 16))
            em.wb(rec, c)
            em.wb(item, bytes(0x40))
            keep, given['heavy'], given['roll'] = r.randrange(2), int(r.random() < .2), d
            keep = 0 if sell else keep
            given['menu'] = [jewel, keep, 2]
            log.clear()
            em.call(0x49B6C, *far(flag))
            left = em.word(rec + 0x4E + 2 * jewel)
            kept = [list(em.rb(a + 0x28, 17)) for a in chain(em.far(rec + 8), 0)]
            out['gems'].append([jewel, d, c[0xC9], given['heavy'], keep, given.get('below', 0), given.get('drawn', 0), left, [x[1] for x in log if x[0] == 'sold'], kept])
    with open(argv[2], 'wb') as f:
        f.write(gzip.compress(json.dumps(out, separators=(',', ':')).encode(), mtime=0))
    print({k: len(v) for k, v in out.items()})


main(sys.argv[1:])
