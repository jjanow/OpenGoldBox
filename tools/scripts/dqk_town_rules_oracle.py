#!/usr/bin/env python3
"""The Dark Queen's own FIX, temple, paladin, money, shop, item and script routines under emulation, for DqkTownRulesProgramTests (s236).

usage: dqk_town_rules_oracle.py DQKFLAT.EXE ITEMS.DAT OUT.json.gz

A case is its kind, the party before (record, effects, items as the files' 17 bytes), the arguments, and what the program made of it:
the answer, the calls it made out of itself (questions, lines, spells, recalculations) and the party after (changed bytes only). The effect
list is this script's (0x0B314, 0x06E6D, 0x086B2), spells and recalculations are only written down. Needs dqk_emu.py and dqk_town_oracle.py beside it.
"""
import gzip
import json
import random
import struct
import sys

from dqk_emu import Dqk
from dqk_town_oracle import drawn, segments

SIZE, ITEM = 0x19E, 0x3D
FX = (0x21, 0x24, 0x37, 0x44, 0x16, 0x0F, 0x22, 0x2B, 0xAC, 0xD7, 0xB9, 0x2C, 0x03, 0x8C, 0x6E)
NEEDS = [(0x21, .3), (0x24, .3), (0x37, .3), (0x44, .3), (0x16, .1), (0x0F, .1), (0xB9, .15), (0xD7, .1), (0x2C, .1)]


def main(argv):
    em, r = Dqk(argv[0]), random.Random(2361)
    em.random = lambda n: drawn(em, n)
    segments(em)
    table = em.alloc(0x1000)
    em.wb(table, open(argv[1], 'rb').read()[:0x800])
    em.set(0xAE3E, em.ptr(table))
    glob, area = em.alloc(0x400), em.alloc(0x1000)
    em.set(0xB20F, em.ptr(glob))
    em.set(0xCA08, em.ptr(area))
    words = [em.alloc(4) for _ in range(20)]
    mark = em.at
    fx, calls, answer, recs, given, steps = {}, [], [1], [], {}, {}
    out = []

    def text(k):
        p = em.farg(k)
        return em.rb(p, 60).split(b'\0')[0].decode('latin-1') if p else ''

    def who(k=0):
        p = em.farg(k)
        return recs.index(p) if p in recs else -1

    def target():
        p = em.far(em.ds(0xC5E3))
        return recs.index(p) if p in recs else -1

    def has(e):
        got = (e.arg(2) & 0xFF) in fx.get(e.farg(0), ())
        return 1 if got else 0

    def drop(e):
        one = e.arg(2) & 0xFF
        lst = fx.get(e.farg(0), [])
        calls.append(['remove', who(), one, em.get(0xB184)])
        if one in lst:
            lst.remove(one)

    def add(e):
        fx.setdefault(e.farg(0), []).append(e.arg(2) & 0xFF)
        calls.append(['add', who(), e.arg(2) & 0xFF, e.arg(3), e.arg(4) & 0xFF, e.arg(5) & 0xFF])

    def ask(e):
        calls.append(['ask', text(0)])
        return answer[0]

    def spell(e):
        n, t = e.arg(0) & 0xFF, target()
        calls.append(['spell', t, n])
        if n == 0x66:  # a level back, as the routine gives one
            for k in range(7):
                if em.get2(recs[t] + 0xA5 + k) < em.get2(recs[t] + 0x9E + k):
                    em.wb(recs[t] + 0xA5 + k, [em.get2(recs[t] + 0xA5 + k) + 1])
                    break

    em.get2 = lambda a: em.rb(a, 1)[0]
    em.trap(0x0B314, has)
    em.trap(0x06E6D, drop)
    em.trap(0x086B2, add)
    em.trap(0x5C495, spell)
    em.trap(0x56AAF, lambda e: calls.append(['curse', target()]))
    em.trap(0x08AEC, lambda e: calls.append(['recalc', who(), e.arg(2) & 0xFF]))
    em.trap(0x4C8B1, ask)
    em.trap(0x0E5D4, lambda e: (calls.append(['yes', text(0)]), answer[0])[1])
    em.trap(0x0B14E, lambda e: calls.append(['say', who(), text(2)]))
    em.trap(0x0B11C, lambda e: calls.append(['line', text(0)]))
    for at in (0x0B245, 0x0B277, 0x0D369, 0x0CA66, 0x0CD31, 0x0D3C1, 0x12F50, 0x12E60, 0x0B6B1, 0x5CBB0, 0x0E51C, 0x09FDC, 0x3110B, 0x312C8, 0x12636, 0x108BA, 0x061AD, 0x44282, 0x44221):
        em.trap(at, lambda e: None)
    em.trap(0x31D33, lambda e: None)
    em.trap(0x31E32, lambda e: given[e.arg(0) & 0xFF])
    em.trap(0x40992, lambda e: calls.append(['write', e.arg(1)]))
    em.trap(0x5E515, lambda e: em.wb(e.farg(0) + 0x32, [0]))
    em.trap(0x0BBC5, lambda e: 1)

    def person(hurt=True):
        c = bytearray(SIZE)
        c[0x64] = r.choice((0, 0, 0, 0, 1, 4, 5, 6, 6, 7, 8))
        c[0x18B] = 1 if c[0x64] in (0, 1) else 0
        c[0x89] = r.randrange(5, 250)
        c[0x198] = r.randrange(0, c[0x89] + 1) if hurt else c[0x89]
        c[0xC0] = r.randrange(1, c[0x89] + 1)
        c[0x58], c[0x5A] = r.randrange(7), r.randrange(8)
        for k in range(7):
            v = r.randrange(3, 19)
            c[0x78 + 2 * k], c[0x79 + 2 * k] = v, v
            c[0xA5 + k] = r.choice((0, 0, r.randrange(1, 20)))
            c[0x9E + k] = c[0xA5 + k] + (r.randrange(0, 3) if c[0xA5 + k] and r.random() < .3 else 0)
        for k in range(16):
            c[0x157 + k] = r.randrange(256) | r.randrange(256)
        for k in range(27):
            c[0x167 + k] = r.choice((0, 0, r.randrange(5)))
        c[0x9B] = r.choice((0, 0, 0, 0xB3, 0x80 | r.randrange(100)))
        for k in range(3):
            struct.pack_into('<H', c, 0x4C + 2 * k, r.choice((0, r.randrange(30), r.randrange(900))))
        c[0x88] = r.randrange(4)
        c[0x17C], c[0x16D] = c[0x17B], c[0x16C]  # the first count takes two spells from the wrong level's places (mended): the same number in both
        for k in range(r.choice((0, 9, 137))):
            c[0xCE + k] = r.randrange(0, 141)
        struct.pack_into('<I', c, 0x44, r.randrange(2000000))
        return c

    def item(kind=None):
        i = bytearray(17)
        i[0] = kind if kind is not None else r.choice((1, 5, 0x0C, 0x1E, 0x27, 0x2F))
        i[1:4] = bytes((r.randrange(3), r.randrange(3), r.randrange(3)))
        struct.pack_into('<HH', i, 4, r.choice((1, 5, 30, 120, 300)), r.choice((0, 1, 7, r.randrange(3000))))
        i[8] = r.choice((0, 0, 1, 2))
        i[10] = r.choice((0, 0, 0, 1))
        i[11] = r.choice((0, 0, 1, 7, 0x12))
        i[12] = 1 if r.random() < .12 else 0
        i[13] = r.choice((0, 0, 0, 1, 2, 9, 40, 200)) if i[0] != 0x49 else 0
        i[15] = 0x8C if r.random() < .15 else 0
        return i

    def build(n, items=2, hurt=True, few=None, bundles=False):
        em.at = mark
        recs.clear(), fx.clear(), calls.clear(), steps.clear()
        party = []
        for _ in range(n):
            c = person(hurt)
            p = em.alloc(SIZE + 16)
            recs.append(p)
            fx[p] = [e for e, q in NEEDS if r.random() < q]
            mine = [few() if few else item() for _ in range(r.randrange(items + 1))]
            weight = 0
            for i in mine:
                weight += struct.unpack_from('<H', i, 4)[0] * (i[13] or 1)
            for k in range(3):
                weight += struct.unpack_from('<H', c, 0x4C + 2 * k)[0]
            struct.pack_into('<H', c, 0x56, weight & 0xFFFF)
            c[0xC9] = len(mine)
            hang(p, c, mine)
            party.append({'rec': c.hex(), 'fx': fx[p][:], 'items': [i.hex() for i in mine]})
        for k in range(n):
            em.wb(recs[k], em.ptr(recs[k + 1]) if k + 1 < n else bytes(4))
        em.set(0xC6E5, em.ptr(recs[0]))
        em.set(0xAD67, em.ptr(recs[0]))
        em.set(0xAE57, bytes((2, 0)))
        em.set(0xB184, bytes(1))
        return party

    def put(i):
        a = em.alloc(ITEM)
        em.wb(a + 0x28, i)
        steps[a] = len(steps) + 1  # the program's memory copy (0x058E6) looks at the offsets only: no two items may share one, as in its own pool
        return a

    def fp(a):
        k = steps.get(a, 0)
        return struct.pack('<2H', 16 * k, (a >> 4) - k) if a else bytes(4)

    def hang(p, c, mine):
        at = [put(i) for i in mine]
        em.wb(p, c)
        em.wb(p + 8, fp(at[0]) if at else bytes(4))
        for a, b in zip(at, at[1:] + [0]):
            em.wb(a, fp(b))
        return at

    def chain(p, link=0):
        while p:
            yield p
            p = em.far(p + link)

    def after(party):
        res = []
        for k, m in enumerate(party):
            old, new = bytes.fromhex(m['rec']), em.rb(recs[k], SIZE)
            skip = set(range(12)) | set(range(0x0C, 0x40))
            res.append({'rec': {str(i): new[i] for i in range(SIZE) if new[i] != old[i] and i not in skip},
                        'fx': fx[recs[k]][:], 'items': [em.rb(a + 0x28, 17).hex() for a in chain(em.far(recs[k] + 8))]})
        return res

    def case(kind, party, ret=None, **more):
        out.append(dict(kind=kind, party=party, after=after(party), calls=json.loads(json.dumps(calls)), ret=ret, **more))

    def far(*ps):
        return [w for p in ps for w in (struct.unpack('<2H', fp(p)) if p in steps else (p & 15, p >> 4))]

    def vals(ps):
        return [em.word(p) for p in ps]

    def fill(ps, top=6):
        v = [r.choice((0, r.randrange(top))) for _ in ps]
        for p, x in zip(ps, v):
            em.wb(p, struct.pack('<H', x))
        return v

    # ---- FIX (0x47280's parts)
    for _ in range(100):
        party, w = build(r.randrange(1, 7)), words[:8]
        given_ = fill(w, 3)
        em.call(0x46731, *far(*w))
        case('capacity', party, vals(w), arg=given_)
        party = build(r.randrange(1, 7))
        if any(m for m in party if bytes.fromhex(m['rec'])[0x89] > bytes.fromhex(m['rec'])[0x198]):
            given_ = fill(w[:4])
            pool = r.randrange(1, 2000)
            em.wb(words[4], struct.pack('<H', pool))
            em.call(0x469B2, *far(*words[:5]))
            case('time', party, vals(words[:4]) + [em.word(em.ds(x)) for x in (0xB1D2, 0xB1D0, 0xB1CE)], pool=pool)
        party = build(1)
        given_ = fill(words[1:5])
        pool, seed = r.randrange(500), r.randrange(1 << 32)
        em.wb(words[0], struct.pack('<H', pool))
        em.seed = seed
        em.call(0x468B3, *far(*words[:5]))
        case('dice', party, vals(words[:1]), arg=given_, pool=pool, seed=seed)
        party = build(r.randrange(1, 7))
        em.uc.mem_write(words[0], bytes(4))
        for x in words[:7]:
            em.wb(x, bytes(2))
        em.call(0x465E1, *far(*words[:7]))
        case('needs', party, vals(words[:7]))
        party = build(r.randrange(1, 7))
        need, have = fill(words[8:15], 5), fill(words[:8], 3)
        em.call(0x46B4C, *far(*words[8:15], *words[:8]))
        case('second', party, vals(words[:8]) + [em.word(em.ds(x)) for x in (0xB1D2, 0xB1D0, 0xB1CE)], need=need, have=have)
        party = build(r.randrange(1, 7))
        have = fill(words[:8], 4)
        if any(b < a for m in party for a, b in zip(bytes.fromhex(m['rec'])[0x9E:0xA5], bytes.fromhex(m['rec'])[0xA5:0xAC])):
            have[6] = 0  # the program moves the count's pointer instead of the count: ours counts (original-bugs.md)
            em.wb(words[6], bytes(2))
        em.call(0x46DE8, *far(*words[:8]))
        case('cures', party, vals(words[:8]), have=have)
        party = build(r.randrange(1, 7))
        pool = r.choice((0, r.randrange(60), r.randrange(600)))
        em.wb(words[0], struct.pack('<H', pool))
        em.call(0x46D4D, *far(words[0]))
        case('hand', party, vals(words[:1]), pool=pool)

    # ---- the temple
    for row, at in enumerate((0x4C8F5, 0x4C968, 0x4CA43, 0x4CA43, 0x4CA43, 0x4CA43, 0x4CC44, 0x4CB70, 0x4CD29, 0x4CDD4, 0x4CE4E)):
        for _ in range(40):
            party = build(1)
            if row == 9 and r.random() < .7:
                c = bytearray.fromhex(party[0]['rec'])
                c[0x64], c[0x18B] = 7, 0
                mine = [item() for _ in range(2)]
                mine[1][15], mine[1][12] = 0x8C, r.randrange(2)
                hang(recs[0], c, mine)
                party[0].update(rec=c.hex(), items=[i.hex() for i in mine])
            answer[0], em.seed = r.randrange(2), r.randrange(1 << 32)
            seed = em.seed
            em.call(at, *([row - 1] if at == 0x4CA43 else []))
            case('temple', party, row=row, answer=answer[0], seed=seed)
    for _ in range(80):
        party = build(r.randrange(1, 7))
        em.call(0x4D1AA)
        case('repair', party)

    # ---- the paladin
    em.trap(0x60695, lambda e: em.wb(e.farg(4), em.ptr(recs[-1])))
    for at, kind in ((0x5FDB0, 'lay'), (0x5FEC9, 'cure')):
        for _ in range(40):
            party = build(2)
            answer[0] = r.randrange(2)
            em.call(at, *far(recs[0]))
            case(kind, party, answer=answer[0])
    for at, kind in ((0x5FCFE, 'canlay'), (0x5FD5F, 'cancure')):
        for _ in range(150):
            party = build(1)
            c = bytearray.fromhex(party[0]['rec'])
            c[0x5A], c[0x64] = r.choice((3, 3, 0, 5)), r.choice((0, 0, 0, 4))
            c[0xAF] = r.choice((0, 5))
            em.wb(recs[0] + 0x0C, c[0x0C:])
            fx[recs[0]] = [0x8C] if r.random() < .3 else []
            party[0].update(rec=c.hex(), fx=fx[recs[0]][:])
            case(kind, party, em.call(at, *far(recs[0])) & 0xFF)

    # ---- money
    def pools(v):
        em.set(0xB1DB, struct.pack('<3I', *v))

    def pool3():
        return list(struct.unpack('<3I', em.rb(em.ds(0xB1DB), 12)))

    for _ in range(80):
        few = (lambda: item(1)) if r.random() < .5 else (lambda: bytearray(item(1)[:4]) + struct.pack('<H', r.randrange(300, 1500)) + item(1)[6:13] + bytes(4))
        start = [r.choice((0, r.randrange(50), r.randrange(9000))) for _ in range(3)]
        n, kind = r.choice((r.randrange(40), r.randrange(4000))), r.randrange(3)
        party = build(r.randrange(1, 7), 2, few=few)
        pools(start)
        em.call(0x4926A, n)
        case('add', party, pool3(), pool=start, n=n)
        party = build(r.randrange(1, 7), 2, few=few)
        pools(start)
        em.call(0x492E6)
        case('pool', party, pool3(), pool=start)
        party = build(r.randrange(1, 7), 2, few=few)
        if any(bytes.fromhex(m['rec'])[0x9B] in (0, 0xB3) for m in party):
            pools(start)
            em.call(0x493DE)
            case('share', party, pool3() + [em.get(0xAE5A)], pool=start)
        party = build(r.randrange(1, 7), 2, few=few)
        pools(start)
        em.call(0x497B0, *far(recs[0]), n, 0, kind)
        case('take', party, pool3(), pool=start, n=n, coin=kind)
        party = build(2, 2, few=few)
        for k in (0, 1):
            em.wb(words[k], em.ptr(recs[k]))
        em.call(0x5F35C, *far(words[0], words[1]), n, 0, kind)
        case('trade', party, None, n=n, coin=kind)

    # ---- the shop and the items page
    stock = [None]

    def buys(e):
        stock[1] += 1
        em.wb(e.farg(0), [0 if stock[1] == 1 else 1])
        em.wb(e.farg(2), fp(stock[0]))
    em.trap(0x4BC1E, lambda e: None)
    em.trap(0x4B855, buys)
    for _ in range(300):
        party = build(1, r.choice((3, 17)), few=lambda: item(r.choice((5, 0x1E))))
        i, cls, start = item(r.choice((5, 0x1E))), r.choice((1, 2, 4, 8, 16, 32, 64, 128)), [r.choice((0, r.randrange(3000))), 0, 0]
        if r.random() < .4 and party[0]['items']:
            i = bytearray.fromhex(r.choice(party[0]['items']))
        i[12] = 0
        stock[:] = [put(i), 0]
        em.wb(glob + 0x28, [cls])
        pools(start)
        em.call(0x4BCE0)
        case('buy', party, pool3(), pool=start, item=i.hex(), cls=cls)
    for _ in range(200):
        party = build(1, 5)
        if not party[0]['items']:
            continue
        at, start, answer[0] = r.randrange(len(party[0]['items'])), [r.randrange(100), 0, 0], r.choice((1, 1, 1, 0))
        a = list(chain(em.far(recs[0] + 8)))[at]
        pools(start)
        em.call(0x4C434, 0, 0, *far(a))
        case('sell', party, pool3(), pool=start, at=at, answer=answer[0])
        party = build(1, 5)
        if not party[0]['items']:
            continue
        at, start = r.randrange(len(party[0]['items'])), [r.choice((0, 5, 19, 20, 700)), 0, 0]
        a = list(chain(em.far(recs[0] + 8)))[at]
        pools(start)
        em.call(0x4C6B1, 0, 0, *far(a, words[0]))
        case('identify', party, pool3(), pool=start, at=at, answer=answer[0])
        party = build(1, 5)
        if not party[0]['items']:
            continue
        at = r.randrange(len(party[0]['items']))
        em.call(0x5E8C3, *far(list(chain(em.far(recs[0] + 8)))[at]))
        case('halve', party, at=at)
        one = item(0x1E)
        one[8:13], one[14:17] = bytes(5), bytes(3)

        def like():
            i = bytearray(one)
            i[13] = r.choice((0, 5, 90, 200))
            if r.random() < .25:
                i[r.choice((1, 4, 8, 10, 11))] ^= 1
            return i
        party = build(1, 6, few=like)
        if party[0]['items']:
            at = r.randrange(len(party[0]['items']))
            em.call(0x5EB8A, *far(list(chain(em.far(recs[0] + 8)))[at]))
            case('join', party, at=at)
    for _ in range(80):  # a bundle of 2-9 scrolls halved
        party = build(1, 0)
        n = r.randrange(2, 10)
        scrolls = [item(0x27) for _ in range(n)]
        b = item(0x49)
        b[2] = b[13] = n
        struct.pack_into('<HH', b, 4, n, sum(struct.unpack_from('<H', s, 6)[0] for s in scrolls) & 0xFFFF)
        top = hang(recs[0], bytes.fromhex(party[0]['rec']), [b])[0]
        at = [put(s) for s in scrolls]
        for x, y in zip([top] + at, at + [0]):
            em.wb(x + 0x39, fp(y))
        em.call(0x5E8C3, *far(top))
        got = [[em.rb(a + 0x28, 17).hex() for a in chain(t, 0x39)] for t in chain(em.far(recs[0] + 8))]
        out.append(dict(kind='bundle', party=party, items=[b.hex()] + [s.hex() for s in scrolls], ret=got))

    # ---- scripts
    for _ in range(70):
        party = build(r.randrange(1, 6), 5)
        given.update({1: r.randrange(2), 2: r.choice((0, 10, 50, 100, r.randrange(101))), 3: r.randrange(256)})
        seed = em.seed = r.randrange(1 << 32)
        em.call(0x42BB8)
        case('rob', party, arg=[given[1], given[2], given[3]], seed=seed)
        party = build(r.randrange(1, 6), 0)
        given[1] = r.randrange(1, 141)
        em.call(0x428CF)
        case('spell', party, arg=[given[1]])
        party = build(r.randrange(1, 6), 5)
        given[1] = r.choice((1, 5, 0x0C, 0x1E, 0x27)) | r.choice((0, 0x80))
        em.call(0x433AC)
        case('destroy', party, arg=[given[1]])
        party = build(r.randrange(1, 6), 0)
        given.update({1: r.randrange(2), 2: r.randrange(3000)})
        if all(any(bytes.fromhex(m['rec'])[0xA5:0xAC]) for m in party):
            em.call(0x429D9)
            case('award', party, arg=[given[1], given[2]])
        party = build(r.randrange(1, 6), 3)
        given[1] = r.choice((1, 5, 0x0C, 0x1E, 0x27))
        em.call(0x431FB)
        case('finditem', party, [em.get(0xB2F5), em.get(0xB2F6)], arg=[given[1]])
        party = build(1)
        given[1] = r.choice(FX[:12])
        em.call(0x329E5)
        case('findspecial', party, [em.get(0xB2F5), em.get(0xB2F6)], arg=[given[1]])

    # ---- the map
    maps = []
    for _ in range(12):
        h, w = r.randrange(2, 29), r.randrange(2, 29)
        planes = [bytes(r.choice((0, r.randrange(256))) for _ in range(w * h)) for _ in range(4)]
        em.wb(area, bytes((h, w)) + bytes(6))
        for p, a in zip(planes, (8, 0x318, 0x628, 0x938)):
            em.wb(area + a, p)
        got = []
        for _ in range(120):
            script = r.choice((0, 0x50, 7, 66))
            em.set(0xAE63, [script])
            x, y, f = r.randrange(w), r.randrange(h), r.choice((0, 2, 4, 6))
            if r.random() < .5:
                x, y = r.choice(((-1, y), (w, y), (x, -1), (x, h)))
            a = (x & 0xFFFF, y & 0xFFFF)
            row = [script, x, y, f, em.call(0x60D84, *a, f) & 0xFF, em.call(0x60F08, *a, f) & 0xFF, em.call(0x6103B, *a) & 0xFF]
            x, y = r.choice((0, w - 1, r.randrange(w))), r.choice((0, h - 1, r.randrange(h)))
            for at in (0x43A6A, 0x41446, 0x43B26):
                em.set(0xC9F0, bytes((x, y, f, 0, 0)))
                em.wb(glob + 0x19, [0])
                em.call(at)
                row += [x, y] + list(em.rb(em.ds(0xC9F0), 5)) + [em.get2(glob + 0x21)]
            got.append(row)
        maps.append({'w': w, 'h': h, 'planes': b''.join(planes).hex(), 'cases': got})
    over = []
    for _ in range(80):
        x, y, f = r.choice((0, 37, r.randrange(38))), r.choice((0, 14, r.randrange(15))), r.randrange(8)
        em.set(0xC9F2, [f])
        em.wb(glob + 0x25, [x, y])
        em.call(0x43C07)
        over.append([x, y, f] + list(em.rb(glob + 0x25, 2)) + list(em.rb(glob + 0x17, 2)))

    # ---- the rest for the spells, the party's order, FINDNPC (after the map: the cases before keep their numbers)
    # (0x447B1 is the ledger's 0x442C1, which counts on past the end of the overlay before it)
    em.trap(0x056D4, lambda e: em.wb(e.farg(0), em.rb(words[0], 16)))
    for _ in range(150):
        party = build(1)
        c = bytearray.fromhex(party[0]['rec'])
        c[0x18B] = r.choice((0, 1, 1, 1))
        for k in range(137):
            c[0xCE + k] = 0
        top = r.choice((3, 0x39, 126))
        for k in range(r.choice((0, 3, 20, 137))):
            c[0xCE + k] = r.choice((0, 0x80, 0x80)) | r.choice((r.randrange(1, top + 1), 0x39, 0x3B, 0x3D, 0x40))
        mine = []
        for _ in range(r.randrange(3)):
            i = item(r.choice((0x27, 0x28, 0x1E)))
            i[14:17] = bytes(r.choice((0, 0x80)) | r.randrange(1, 100) for _ in range(3))
            mine.append(i)
        hang(recs[0], c, mine)
        party[0].update(rec=c.hex(), items=[i.hex() for i in mine])
        if r.random() < .7:
            case('preptime', party, [em.call(0x447B1, *far(recs[0])) & 0xFFFF])
        else:
            em.call(0x44984, *far(recs[0]))
            em.call(0x449C8, *far(recs[0]))
            case('giveup', party)
    for _ in range(100):
        party = build(r.randrange(1, 9), 0)
        k, down = r.randrange(len(party)), r.randrange(2)
        em.set(0xAD67, em.ptr(recs[k]))
        em.call(0x46066 if down else 0x45F4B)
        case('order', party, [recs.index(p) for p in chain(em.far(em.ds(0xC6E5)))], who=k, down=down)
    for _ in range(100):
        party = build(r.randrange(1, 7), 0)
        names = [r.choice(('ALDA', 'BERN', 'CORI', 'DUNE', 'BER')) for _ in party]
        for k, m in enumerate(party):
            c = bytearray.fromhex(m['rec'])
            c[0x68:0x78] = names[k].encode().ljust(16, b'\0')
            c[0x9B] = r.choice((0, 0x80, 0xB3))
            em.wb(recs[k] + 0x40, c[0x40:])
            m['rec'] = c.hex()
        name = r.choice(('ALDA', 'BERN', 'CORI', 'BER'))
        em.wb(words[0], name.encode().ljust(16, b'\0'))
        em.call(0x434A8)
        case('findnpc', party, [c[1] & 0xFF for c in calls if c[0] == 'write'], name=name)
    with open(argv[2], 'wb') as f:
        f.write(gzip.compress(json.dumps({'cases': out, 'maps': maps, 'over': over}, separators=(',', ':')).encode(), mtime=0))
    kinds = {}
    for c in out:
        kinds[c['kind']] = kinds.get(c['kind'], 0) + 1
    print(kinds)


main(sys.argv[1:])
