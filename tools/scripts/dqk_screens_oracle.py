#!/usr/bin/env python3
"""The Dark Queen's lists and menus under emulation, for DqkScreensProgramTests (s237): the spell and scroll lists, the items page, the shop's and
the temple's list, the treasure menu, the step after a fight, Cast in camp, and an item through a saved game.

usage: dqk_screens_oracle.py DQKFLAT.EXE ITEMS.DAT OUT.json.gz

A list or menu routine draws its rows and asks 0x100D5 or 0x0FBCB; those two are answered from the case and what the menu was given (the words'
numbers at DS:AF15) is written down. The routines a menu calls are only named in "calls". Needs dqk_emu.py and dqk_town_oracle.py beside it.
"""
import gzip
import json
import random
import struct
import sys

from dqk_emu import Dqk
from dqk_town_oracle import segments

SIZE, ITEM = 0x19E, 0x3D


def main(argv):
    em, r = Dqk(argv[0]), random.Random(2371)
    segments(em)
    table = em.alloc(0x1000)
    kinds = open(argv[1], 'rb').read()[:0x800]
    em.wb(table, kinds)
    em.set(0xAE3E, em.ptr(table))
    glob = em.alloc(0x400)
    em.set(0xB20F, em.ptr(glob))
    mark = em.at
    calls, fx, answers, menus, out, items_at = [], [], [], [], [], {}
    yes = [0]

    def b(a):
        return em.rb(a, 1)[0]

    def text(p):
        return em.rb(p, 60).split(b'\0')[0].decode('latin-1') if p else ''

    def log(name, *args):
        return lambda e: calls.append([name] + [f(e) for f in args])

    def quiet(*ats):
        for at in ats:
            em.trap(at, lambda e: None)

    def words(e):
        return [em.word(em.ds(0xAF15) + 2 * k) & 0xFF for k in range(count[0])]
    count = [0]

    def add(e):
        k = e.farg(1)
        n = b(k)
        em.wb(em.ds(0xAF15) + 2 * n, [e.arg(0) & 0xFF])
        em.wb(k, [n + 1])
        count[0] = n + 1

    def nth(k):
        return lambda e: items_at.get(e.farg(k), -1)

    # ---- drawing, waiting, texts
    quiet(0x0B277, 0x0D369, 0x0CA66, 0x0CD31, 0x0D3C1, 0x12F50, 0x0E51C, 0x09FDC, 0x3110B, 0x12636, 0x132D5, 0x0E7AB, 0x131F3, 0x0F5CE, 0x0B245, 0x12EB8,
          0x0E499, 0x30F35, 0x0B6B1, 0x0D35F)
    prices = []
    em.trap(0x1F5EA, lambda e: prices.append([e.arg(k) for k in range(12)]))
    em.trap(0x0E1B5, add)
    em.watch(0x0E1F7, lambda e: count.__setitem__(0, (e.arg(0) & 0xFF) + 1))
    em.trap(0x0B314, lambda e: 1 if (e.arg(2) & 0xFF) in fx else 0)
    em.trap(0x0E5D4, lambda e: (calls.append(['yes']), yes[0])[1])
    em.trap(0x0B11C, lambda e: calls.append(['line', text(e.farg(0))]))
    em.trap(0x0B14E, lambda e: calls.append(['say', text(e.farg(2))]))
    em.trap(0x0A7C2, lambda e: calls.append(['stat']))

    def page(e):
        """0x100D5: the list page; the answer's word, row and item come from the case."""
        menus.append(words(e))
        em.set(0xC2F5, [0])
        if not answers:
            calls.append(['end'])
            em.set(0xC2F5, [1])
            return 0x1B
        word, row = answers.pop(0)
        em.wb(e.farg(14), struct.pack('<H', row))
        p = e.farg(8)
        for _ in range(row):
            p = em.far(p) or p
        em.wb(e.farg(16), em.ptr(p))
        return word

    def line(e):
        """0x0FBCB: the menu line."""
        menus.append(words(e))
        em.set(0xC2F5, [0])
        if not answers:
            em.set(0xC2F5, [1])
            return 0x1B
        return answers.pop(0)
    em.trap(0x0FBCB, line)

    # ---- the member and his items
    def person():
        c = bytearray(SIZE)
        c[0x68:0x6C] = b'Ari\0'
        c[0x64] = r.choice((0, 0, 0, 0, 1, 1, 4, 7))
        c[0x18B] = 1 if c[0x64] in (0, 1) else 0
        c[0x58], c[0x5A] = r.choice((6, r.randrange(7))), r.randrange(8)
        for k in range(7):
            v = r.choice((r.randrange(3, 19), 18))
            c[0x78 + 2 * k], c[0x79 + 2 * k] = v, v
            c[0xA5 + k] = r.choice((0, 0, 0, r.randrange(1, 20)))
        for k in range(16):
            c[0x157 + k] = r.randrange(256) & r.randrange(256)
        for k in range(27):
            c[0x167 + k] = r.choice((0, r.randrange(5)))
        c[0x19D] = r.randrange(4)
        c[0x9B] = r.choice((0, 0, 0, 0xB3, 0x80 | r.randrange(100)))
        few = [r.randrange(1, 127) for _ in range(8)]
        for k in range(r.choice((0, 9, 40, 137))):
            c[0xCE + k] = r.choice((0, r.choice(few), r.choice(few) | 0x80, r.randrange(1, 127), r.randrange(1, 127) | 0x80))
        return c

    def scroll(kind=None):
        i = bytearray(17)
        i[0] = kind if kind is not None else r.choice((0x27, 0x27, 0x28))
        i[1:4] = bytes((r.randrange(1, 4), 5, 6))
        struct.pack_into('<HH', i, 4, 1, r.randrange(3000))
        i[11] = r.choice((0, 0, 1, 7)) | r.choice((0x20, 0x10, 0x30, 0))
        for k in range(3):
            i[14 + k] = r.choice((0, r.randrange(1, 127), r.randrange(1, 127), r.randrange(1, 127) | 0x80))
        return i

    def item():
        i = bytearray(17)
        i[0] = r.choice((1, 5, 0x0C, 0x1E, 0x26, 0x2F, 0x2F))
        i[1:4] = bytes((1, 2, 3))
        struct.pack_into('<HH', i, 4, r.choice((1, 5, 30)), r.choice((0, 1, 7, r.randrange(3000))))
        i[8] = r.choice((0, 0, 1, 2))
        i[10] = r.choice((0, 1))
        i[13] = r.choice((0, 0, 2, 9, 40))
        i[15], i[16] = r.choice((0, 0x8C, 60, 7)), r.choice((0, 0x80, 0x81, 3))
        return i

    def bundle():
        i = scroll(0x49)
        i[14:17] = bytes(3)
        inside = [scroll() for _ in range(r.randrange(2, 5))]
        i[13] = len(inside)
        return [i] + inside

    def put(raw):
        a = em.alloc(ITEM)
        em.wb(a + 0x28, raw)
        items_at[a] = len(items_at)
        return a

    def hang(flat):
        """The items as the program hangs them: a bundle's scrolls off its +0x39. flat has them behind it. Returns the list's head."""
        head = last = 0
        k = 0
        while k < len(flat):
            a = put(flat[k])
            k += 1
            if flat[k - 1][0] == 0x49:
                at, link = a, 0x39
                for _ in range(flat[k - 1][13]):
                    s = put(flat[k])
                    k += 1
                    em.wb(at + link, em.ptr(s))
                    at = s
            if last:
                em.wb(last, em.ptr(a))
            else:
                head = a
            last = a
        return head

    def build(flat, mode=2):
        em.at = mark
        calls.clear(), menus.clear(), answers.clear(), fx.clear(), items_at.clear()
        em.wb(glob, bytes(0x400))
        em.set(0xB1E7, bytes(4))
        em.set(0xB1DB, bytes(12))
        em.set(0xC7E3, bytes(8))
        em.set(0xC7EA, bytes(0xCC))
        c = person()
        p = em.alloc(SIZE + 32)
        em.wb(p, c)
        em.wb(p, bytes(4))
        fight = em.alloc(0x40)
        em.wb(p + 0x40, em.ptr(fight))
        head = hang(flat)
        em.wb(p + 8, em.ptr(head))
        em.wb(p + 0xC9, [len(items_at)])
        for x in (0xAD67, 0xC6E5):
            em.set(x, em.ptr(p))
        em.set(0xAE57, bytes((mode, 0)))
        em.set(0xAE59, bytes(1))
        c = bytearray(em.rb(p, SIZE))
        return p, c, fight, head

    def clean(c):
        c = bytearray(c)
        for a in (0, 4, 8, 0x40):
            c[a:a + 4] = bytes(4)
        return c.hex()

    def case(kind, **more):
        out.append(dict(kind=kind, calls=json.loads(json.dumps(calls)), menus=json.loads(json.dumps(menus)), **more))

    def pack(n):
        flat = []
        for _ in range(n):
            flat += r.choice((lambda: [scroll()], lambda: [scroll()], lambda: [item()], bundle))()
        return flat

    # ---- 0x5AE19 with 0x5ABAB, 0x5ACDC, 0x5AD2A and 0x5C2EF: the eight lists
    for n in range(640):
        mode = n % 8
        flat = pack(r.randrange(1, 6)) if mode != 7 else pack(1) + bundle()
        p, c, _, head = build(flat, r.choice((2, 2, 5)))
        if r.random() < .5:
            c[0xA5 + r.choice((0, 5))] = r.randrange(1, 19)
        if mode in (3, 6):
            c[0x19D] = r.choice((1, 2, 1, 2, 0, 3))
        armour = r.random() < .4
        c[0x14:0x18] = em.ptr(head) if armour else bytes(4)
        em.wb(p, c)
        if r.random() < .3:
            fx.append(0x10)
        order = sorted(items_at, key=items_at.get)
        tops = [a for a in order if b(a + 0x28) in (0x27, 0x28)] if mode != 7 else [a for a in order if b(a + 0x28) == 0x49]
        one = r.choice(tops) if tops else 0
        if mode in (2, 7):
            if not one:
                continue
            em.set(0xB3D0, em.ptr(one))
        ret = em.call(0x5AE19, mode) & 0xFF
        rows, k, node, heading = [], 0, em.far(em.ds(0xC7E6)), None
        while node:
            t = text(node + 5)
            if b(node + 4):
                heading = t
            else:
                at = em.far(em.ds(0xC7EA) + 4 * k)
                rows.append([em.get(0xC8B6 + k), em.get(0xC94D + k) if mode in (0, 1, 4, 5) else 1, 1 if '*' in t[:3] else 0,
                             1 if heading else 0, items_at.get(at, -1) if mode in (2, 3, 6, 7) else -1])
                heading, k = None, k + 1
            node = em.far(node)
        em.wb(p + 0x14, bytes(4))
        case('list', mode=mode, rec=clean(c), armour=armour, game=em.get(0xAE57), read=bool(fx), one=items_at.get(one, -1), items=[i.hex() for i in flat],
             ret=ret, rows=rows, hidden=[b(a + 0x33) for a in order])

    # ---- 0x5DAF1 with 0x5D950: the items page
    em.trap(0x100D5, page)
    for at, name in ((0x5E515, 'ready'), (0x5E808, 'trade'), (0x5E8C3, 'halve'), (0x5EB8A, 'join')):
        em.trap(at, log(name, nth(0)))
    done = [0]
    em.trap(0x5ED25, lambda e: (calls.append(['use', nth(0)(e)]), em.wb(e.farg(2), [done[0]]))[0])
    em.trap(0x4C434, log('sell', nth(2)))
    em.trap(0x4C6B1, log('id', nth(2)))
    em.trap(0x0AFB2, log('remove', nth(2)))
    stored = [0]
    em.trap(0x36C6B, lambda e: stored[0])
    em.trap(0x36C60, lambda e: calls.append(['stored', e.arg(0)]))
    em.trap(0x05CD9, lambda e: None)
    for n in range(900):
        flat = pack(r.randrange(1, 4))
        mode = r.choice((1, 1, 2, 3, 4, 5, 5, 6, 10, 10))
        p, c, fight, head = build(flat, mode)
        order = sorted(items_at, key=items_at.get)
        em.wb(p + 0xC9, [r.choice((len(order), len(order), 15, 16, 17))])
        c = em.rb(p, SIZE)
        g2, g14, use = r.choice((0, 0, 0, 1)), r.choice((0, 0, 0, 1)), r.randrange(2)
        em.wb(glob + 2, [g2])
        em.wb(glob + 0x14, [g14])
        em.wb(fight + 2, [use])
        yes[0], done[0], stored[0] = r.randrange(2), r.randrange(2), r.choice((0, 20, 45, 46, 47, 48, 49, 50))
        tops, a = [], head
        while a:
            tops.append(a)
            a = em.far(a)
        word, row = n % 9, r.randrange(len(tops))
        answers.append((word, row))
        flag = em.alloc(16)
        em.call(0x5DAF1, *struct.unpack('<2H', em.ptr(flag)))
        case('items', rec=clean(c), game=mode, g2=g2, g14=g14, use=use, items=[i.hex() for i in flat], word=word, item=items_at[tops[row]], yes=yes[0],
             done=done[0], stored=stored[0], ret=b(flag))

    # ---- 0x4B855: the shop's list
    for cls in (0, 1, 2, 4, 8, 16, 32, 64, 128, 3):
        flat = [item() for _ in range(30)]
        for i in flat[:6]:
            i[6:8], i[13] = struct.pack('<H', r.randrange(20)), r.choice((0, 1, 5))
        build([])
        em.wb(glob + 0x28, [cls])
        em.set(0xB1E7, em.ptr(hang(flat)))
        prices.clear()
        w = [em.alloc(16) for _ in range(4)]
        em.call(0x4B855, *[x for q in w for x in struct.unpack('<2H', em.ptr(q))])
        case('price', cls=cls, items=[i.hex() for i in flat], prices=[x[4] for x in prices], raw=prices[0])

    # ---- 0x4CEC5 and 0x4C8B1: the temple's list and its question
    for at in (0x4C8F5, 0x4C968, 0x4CC44, 0x4CB70, 0x4CD29, 0x4CDD4, 0x4CE4E):
        em.trap(at, log('%05X' % at))
    em.trap(0x4CA43, log('4CA43', lambda e: e.arg(0) & 0xFF))
    for row in range(12):
        build([])
        answers.append((0, row))
        em.call(0x4CEC5)
        case('temple', row=row)
    line_ = em.alloc(32)
    em.wb(line_, b'is not blind')
    for y in (0, 1):
        yes[0] = y
        calls.clear()
        ret = em.call(0x4C8B1, *struct.unpack('<2H', em.ptr(line_))) & 0xFF
        case('anyway', yes=y, ret=ret)

    # ---- 0x4B1B3 and 0x4B021: the treasure menu and Take
    em.trap(0x5D6BC, log('view'))
    em.trap(0x492E6, log('pool'))
    em.trap(0x493DE, log('share'))
    em.trap(0x5B73B, lambda e: calls.append(['cast', e.arg(0) & 0xFF]))
    em.trap(0x3154C, log('member'))

    def gone(what):
        def f(e):
            calls.append([what])
            if r_[0]:
                em.set(0xB1DB if what == 'money' else 0xB1E7, bytes(12 if what == 'money' else 4))
        return f
    r_ = [0]
    em.trap(0x49873, gone('money'))
    em.trap(0x4AEDE, gone('list'))
    for n in range(400):
        p, c, _, _ = build([])
        for k in range(137):
            if c[0xCE + k] & 0x7F in (5, 0x0B, 0x3C, 0x4D) and r.random() < .7:
                c[0xCE + k] = 0
        for _ in range(r.randrange(3)):
            c[0xCE + r.choice((0, 136, r.randrange(137)))] = r.choice((5, 0x0B, 0x3C, 0x4D)) | r.choice((0, 0, 0x80))
        em.wb(p + 0x44, c[0x44:])
        money, pile = r.choice((0, 1)), r.choice((0, 1, 1))
        em.set(0xB1DB, struct.pack('<3I', *([r.choice((0, 7)), r.choice((0, 7)), 7] if money else [0, 0, 0])))
        em.set(0xB1E7, em.ptr(hang([item()])) if pile else bytes(4))
        yes[0], r_[0] = 0, r.randrange(2)
        word = r.choice((0, 1, 1, 2, 3, 4, 4, 5))
        if word == 1:
            answers[:] = [1, r.choice((0, 1, 2)), 2, 5]
        else:
            answers[:] = [word, 5]
        given = list(answers)
        em.call(0x4B1B3)
        case('treasure', rec=clean(c), money=money, pile=pile, word=word, gone=r_[0], answers=given)

    # ---- 0x4B67C: the step after a fight
    em.trap(0x4B5B7, log('handback'))
    state = {}

    def results(e):
        calls.append(['results'])
        em.set(0xB7A7, [state['gone']])
        em.set(0xC7DE, [state['fled']])
    em.trap(0x4A8B3, results)
    em.trap(0x4B4D0, log('leave'))
    em.trap(0x4AC3F, lambda e: (calls.append(['summary', 1 if em.far(em.ds(0xB1E7)) else 0]), em.set(0xC3E9, [state['money']]), em.set(0xC7E0, [state['pile']]))[0])
    em.trap(0x4B1B3, log('menu'))
    em.trap(0x36B92, log('empty'))
    em.trap(0x4B83B, log('end'))
    for n in range(60):
        build([])
        state = dict(gone=1 if r.random() < .25 else 0, fled=r.randrange(2), money=r.randrange(2), pile=r.randrange(2))
        em.set(0xB1E7, em.ptr(hang([item()])))
        before = bytes(1 if r.random() < .5 else 0 for _ in range(0x40))
        em.wb(glob, before)
        em.call(0x4B67C)
        after = em.rb(glob, 0x40)
        case('after', **state, flags=[em.get(0xB2F5 + k) for k in range(4)], mode=em.get(0xAE57), cleared=[k for k in range(0x40) if before[k] and not after[k]],
             kept=[k for k in range(0x40) if after[k]], party=1)

    # ---- 0x44E38 with 0x44D61: Cast in camp
    picks = []

    def pick(e):
        calls.append(['pick', e.arg(0) & 0xFF, e.arg(1) & 0xFF])
        spell, more = picks.pop(0) if picks else (0, 0)
        em.wb(e.farg(4), [more])
        return spell
    em.trap(0x5C360, pick)
    for n in range(80):
        p, c, _, _ = build([])
        magic = r.choice((0, 0, 1))
        em.wb(glob + 2, [magic])
        picks[:] = [(r.randrange(1, 127), 1) for _ in range(r.randrange(3))] + [(0, r.randrange(2))]
        case_picks = [list(x) for x in picks]
        # after "none" the loop of the program asks again while the check's answer stays: end it by the check
        em.call(0x44E38)
        case('camp', rec=clean(c), magic=magic, picks=case_picks)

    # ---- an item through a saved game: 0x35360 writes a member, 0x3375D reads him; then what his armour is (0x09E4E over his readied items)
    em.trap(0x0D324, lambda e: calls.append(['lost', text(e.farg(0))]))
    tape, at = bytearray(), [0]

    def dos(e):
        n = e.arg(4)
        if e.arg(0) == 0x4000:
            tape.extend(em.rb(e.farg(1), n))
        else:
            em.wb(e.farg(1), tape[at[0]:at[0] + n])
            at[0] += n
        return n
    em.trap(0x0585F, dos)
    em.trap(0x5EB25, lambda e: 0)

    def armour(head):
        rec, sums, flag = em.alloc(SIZE + 32), em.alloc(16), em.alloc(16)
        a = head
        while a:
            if b(a + 0x32):
                em.call(0x09E4E, *[x for q in (rec, a, sums, flag) for x in struct.unpack('<2H', em.ptr(q))])
            a = em.far(a)
        return list(em.rb(sums, 8)) + [b(rec + 0xCB), b(flag)]
    own = bytes.fromhex('263931271900e204000100060000015f00')  # Protection from Dragon Breath, ITEM.DAT id 249
    came = bytearray(own)
    came[4], came[8], came[9], came[15] = 1, 5, 0, 135          # as the transfer from Death Knights makes it
    for n in range(60):
        worn = [bytearray(own), bytearray(came)]
        real = bytes((r.choice((0x1F, 0x23, 0x25, 0x29, 0x2C, 0x3B)), 1, 2, 3, 9, 0, 5, 0, r.randrange(4), 1, 0, 0, 0, 0, 0, 0, 0))
        for i in worn:
            i[10] = r.randrange(2)
        flat = worn + [bytearray(real[:10] + bytes((n & 1,)) + real[11:])] + [i for _ in range(r.randrange(3)) for i in r.choice((lambda: [item()], bundle))()]
        p, c, _, head = build(flat)
        em.wb(p + 4, bytes(4))
        em.set(0xACC8, em.ptr(p))
        tape.clear()
        before = armour(head)
        w = em.call(0x35360, 1)
        q = em.alloc(SIZE + 32)
        em.set(0xACC8, em.ptr(q))
        at[0] = 0
        g = em.call(0x3375D, 1)
        got, a = [], em.far(q + 8)
        while a:
            got.append(em.rb(a + 0x28, 17).hex())
            s = em.far(a + 0x39)
            while s:
                got.append(em.rb(s + 0x28, 17).hex())
                s = em.far(s + 0x39)
            a = em.far(a)
        case('saved', rec=clean(c), items=[i.hex() for i in flat], after=got, ok=[w & 0xFF, g & 0xFF], tape=bytes(tape[SIZE:]).hex(),
             armour=[before, armour(em.far(q + 8))])

    with gzip.GzipFile(argv[2], 'wb', mtime=0) as z:
        z.write(json.dumps({'cases': out}, separators=(',', ':')).encode())
    kinds_ = {}
    for c in out:
        kinds_[c['kind']] = kinds_.get(c['kind'], 0) + 1
    print(kinds_)


if __name__ == '__main__':
    main(sys.argv[1:])
