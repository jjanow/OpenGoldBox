#!/usr/bin/env python3
"""Champions of Krynn v1.2: the fight loop, the turn, its menu, Move, Done and the end of round (unit tpov_0058) run by
the program itself (cok_oracle.py, unicorn), for GoldBox.Core's CokMenuProgramTests (s227 lane F).

Usage (needs unicorn 2.x; inputs are untrusted data):
    python3 -P -E cok_menu_oracle.py GAMEDIR OUT.json [N]

Cases (fixed seeds) on 1-6 made-up creatures of 0x199 bytes (list DS:609A linked through +0x17F, combat records
through +0x183); weapons are made-up items on the program's ITEMS table (base types DS:5886):
- done: Done tpov_0058:121c with the speed menu :14cf, make-quick :1604, Guard tpov_00e6:29b3, end of actions :2964,
  bandage :31e9 and the weapon tests :3043 / :30bd run for real, on a turn order (DS:71AE, slot DS:72CE, up to the full
  0x48) for Delay. Scripted: the menu routine tpov_00fd:03e2; logged: the messages, the AI tpov_005b:004b (Auto).
- attack: the attack by moving :1117 with the weapon tests and the ally check tpov_0088:2f12 real (its question
  scripted); logged: the sweep :0fce (scripted answer), the note :19b6, the attack :1a45 (scripted done).
- move: Move :0d9c with its undo :0cad, key 0x20 as :0573 passes. Scripted: the menu routine, the probe tpov_0116:0c9d,
  the flee question and flee tpov_0088:0dc7, the put-back tpov_0116:10f3, the attack :1117, the free attacks
  tpov_0088:0986, the one-square move :077a; the terrain check tpov_00db:0dc3 logged; helpless tpov_00e6:0cdb real.
- menu: the turn menu :0573 with its read :08d5 (entries and key sets), make-quick, the end of actions, the second-class
  test tpov_00f7:0efb real; the routines behind the entries trapped with a scripted done.
- turn: :040b, every callee trapped and logged; effects and the recalculation apply the case's writes.
- end: the end of round :0b6d with the enemy HP percentage, the dying check and the team count real.
- loop: the whole loop :0172 with the turn order :02a0, :040b, :0573, :08d5, :121c, :0b6d and the team count real; the
  round start tpov_0088:0000 trapped to store scripted (distinct) initiatives; scripted: the menu keys, the AI (ends the
  actions), who drops at the end of a round, the continue question.
Out: the logs and the records, combat records and DS cells after. Nothing from the game's text or data is stored except
the menu lines' words, the terrain cost bytes and the weapon types used. tests/fixtures-private/cok only.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_SS  # noqa: E402

COMBAT = 0x16
U58, U5B, U5E, U88, UA8, UAF, UBA, UDB, UE6, UFD, U116 = (
    0xAD57, 0xC527, 0xE19A, 0x14D6A, 0x26D6B, 0x2A85E, 0x2DC0B, 0x33FAB, 0x365A6, 0x3AE3F, 0x3F310)
LOOP, TURN, MENU, MENU_KEY, END, MOVE, ATTACK_MOVE, DONE, CLEAN = (
    U58 + x for x in (0x172, 0x40B, 0x573, 0x5F5, 0xB6D, 0xD9C, 0x1117, 0x121C, 0x4B))
MENU_READ, MENU_CLEAR, YESNO = UFD + 0x3E2, UFD + 0xC7B, UFD + 0x177F
TRIGGER, TERRAIN, THROES, YELL = UDB + 0x57C, UDB + 0xDC3, UDB + 0x2375, UDB + 0x23
MESSAGE, BANDAGED = UE6 + 0x1827, UE6 + 0x1883
AI, RESET, CAST_BEGUN, CLOCK = U5B + 0x4B, U5E + 0x1C58, UBA + 0x1415, UAF + 0x549
HEAD, CUR, ORDER, SLOT_NOW, SPEED, EXTENDED = 0x609A, 0x6096, 0x71AA, 0x72CE, 0x4B38, 0x6E10
QUICK_MAGIC, ZONE, AREA, UNDEAD, YELLER, PENDING = 0x7198, 0x4B28, 0x4B2C, 0x8859, 0x71A7, 0x71AC
SLOTS, COSTS, ITEMS, ROUND, LIMIT, NO_QUESTION, HP_PERCENT, TEAMS = (
    0x68D1, 0x1EE4, 0x5886, 0x714B, 0x714C, 0x4B4B, 0x7197, 0x6B2C)
STATUS, INPLAY, SIDE, AUTO, NPC = 0x188, 0x189, 0x18A, 0x18B, 0xE7
TEXTS = {0x54E: 'magicOn', 0x557: 'magicOff', 0x561: 'doesNotWork', 0xD8D: 'blocked', 0x1102: 'notWithThatWeapon',
         0xB45: 'dying'}
SCANS = [0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47]


class Oracle:
    def __init__(self, gamedir):
        self.e = e = CokEmu(gamedir)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        with open(os.path.join(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.texts = {ovr[U58 + o + 1:U58 + o + 1 + ovr[U58 + o]]: n for o, n in TEXTS.items()}
        with open(os.path.join(gamedir, 'ITEMS'), 'rb') as f:
            self.items = f.read()[2:]
        e.wb(e.ds(ITEMS), self.items)
        rows = [self.items[i:i + 16] for i in range(0, len(self.items) - 15, 16)]
        self.weapons = [t for t, r in enumerate(rows) if r[0] == 0 and t]
        self.missiles = [t for t in self.weapons if rows[t][12] > 1]
        self.st = {}
        for a, n in ((MENU_CLEAR, 0), (U116 + 0x12EF, 8), (UE6 + 0xAF6, 4), (UE6 + 0x300F, 0), (U116 + 0x500, 6),
                     (U116 + 0x96B, 8), (U116 + 0x2AA, 4)):
            e.trap_ovr(a, CokEmu.ret(n))
        e.trap_start(0x962, 0x29C, CokEmu.ret(2))
        e.trap_start(0x614, 0x45C, CokEmu.ret(0))
        e.trap_start(0x128, 0x7E6, CokEmu.ret(8))
        e.trap_ovr(MESSAGE, self.message)

    @staticmethod
    def lin(p):
        return p[0] * 16 + p[1]

    def log(self, *x):
        self.st['log'].append(list(x))

    def index(self, seg, off):
        return self.e.ptrs.index((seg, off)) if (seg, off) in self.e.ptrs else -1

    def combat(self, i):
        o, s = struct.unpack('<HH', self.e.rb(self.e.rec_lin(i) + 0x183, 4))
        return s * 16 + o

    def build(self, recs, cbs, weapons=None):
        e = self.e
        e.place(recs)
        for i, cb in enumerate(cbs):
            seg, off = e.alloc(0x20)
            e.wb(seg * 16 + off, bytes(cb))
            e.wb(e.rec_lin(i) + 0x183, struct.pack('<HH', off, seg))
            e.wb(e.rec_lin(i) + 0x143, bytes(0x3C))
            if weapons and weapons[i] is not None:
                seg, off = e.alloc(0x40)
                it = bytearray(0x3F)
                it[0x2E], it[0x34] = weapons[i], 1
                e.wb(seg * 16 + off, bytes(it))
                for at in (0x143, 0x147):
                    e.wb(e.rec_lin(i) + at, struct.pack('<HH', off, seg))
        for cell in (ZONE, AREA):
            e.set_dsptr(cell, e.alloc(0x800))
        e.set_dsptr(0x6A2E, e.alloc(16))
        e.set_dsb(0x4B51, 0)

    def after(self):
        e, n = self.e, len(self.e.ptrs)
        return {'after': [e.rb(e.rec_lin(i), REC).hex() for i in range(n)],
                'afterCombat': [e.rb(self.combat(i), COMBAT).hex() for i in range(n)]}

    def targets(self):
        out = []
        for i in range(len(self.e.ptrs)):
            o, s = struct.unpack('<HH', self.e.rb(self.combat(i) + 0xA, 4))
            out.append(self.index(s, o) if (o, s) != (0, 0) else None)
        return out

    def random_targets(self, rnd):
        for i in range(len(self.e.ptrs)):
            t = rnd.choice([None] + list(range(len(self.e.ptrs))))
            if t is not None:
                p = self.e.ptrs[t]
                self.e.wb(self.combat(i) + 0xA, struct.pack('<HH', p[1], p[0]))
        return self.targets()

    # ---- traps ----
    def message(self, em):
        at = em.arg(2) * 16 + em.arg(0)
        self.log('msg', self.texts.get(bytes(em.rb(at + 1, em.rb(at)[0])), 'other'))
        em.pop_ret(4)

    def line(self, em):
        at = em.arg(16) * 16 + em.arg(14)
        return bytes(em.rb(at + 1, em.rb(at)[0])).decode('latin-1')

    def answer(self, em, key, ext):
        em.wb(em.arg(2) * 16 + em.arg(0), [ext])
        em.set_dsb(EXTENDED, ext)
        em.pop_ret(22, key)

    def end_actions(self, i):
        for b in (0, 3, 6, 7):
            self.e.wb(self.combat(i) + b, [0])


def words(line):
    return [w for w in line.split() if w[:1].isalpha()]


def random_record(rnd, actor):
    r = bytearray(REC)
    r[0] = 4
    r[1:5] = b'NAME'
    r[STATUS] = rnd.choice([0, 0, 0, 4, 5, 6])
    r[INPLAY] = 1 if rnd.random() < 0.9 else 0
    r[SIDE] = rnd.choice([0, 0, 1])
    r[AUTO] = rnd.choice([0, 1])
    r[NPC] = rnd.choice([0, 0x7F, 0x80, 0xB3, 0xFF, rnd.randrange(256)])
    if actor:
        r[0x142] = rnd.choice([0, 0, 1, 3])
        r[0xF9] = rnd.choice([0, 0, 0, 1, 5, 0x80])
        r[0x101] = rnd.choice([0, 0, 3, 0x80])
        r[0x5A] = rnd.choice([5, 5, 1, 7, rnd.randrange(9)])
        for j in range(1, 8):
            r[0xF9 + j] = rnd.choice([0, 0, 0, 2, 9])
        r[0xD7] = rnd.choice([0, 1, 4, 8, 12, 0x80])
        for j in range(0x3C):       # past the last slot (+0x57) too: the program must not look there
            if rnd.random() < 0.03:
                r[0x1E + j] = rnd.choice([1, 5, 0x85])
    return r


def random_combat(rnd):
    b = bytearray(COMBAT)
    b[1] = rnd.choice([0, 1])
    b[3] = rnd.choice([5, 10, 20])
    b[6] = rnd.choice([0, 1, 2, 3, 6, 12, 24])
    b[9] = rnd.randrange(8)
    b[0x11] = rnd.choice([0, 0, 1, 2])
    return b


def group(rnd, k):
    return [random_record(rnd, j == 0) for j in range(k)], [random_combat(rnd) for _ in range(k)]


def case_in(recs, cbs):
    return {'creatures': [bytes(r).hex() for r in recs], 'combat': [bytes(b).hex() for b in cbs]}


def done_cases(o, rnd, n):
    e, st = o.e, o.st

    def menu(em):
        line, r = o.line(em), st['rnd']
        key = ord('E') if st['reads'] >= 10 else 0 if r.random() < 0.1 else ord(r.choice(words(line))[0].upper())
        st['reads'] += 1
        o.log('menu', line, key)
        o.answer(em, key, 0)

    def ai(em):
        o.log('ai', o.index(em.arg(2), em.arg(0)))
        em.pop_ret(4)

    def bandaged(em):
        o.log('bandaged', o.index(em.arg(10), em.arg(8)))
        em.pop_ret(12)

    e.trap_ovr(MENU_READ, menu)
    e.trap_ovr(BANDAGED, bandaged)
    e.trap_ovr(AI, ai)
    out = []
    for c in range(n):
        k = rnd.randint(1, 5)
        recs, cbs = group(rnd, k)
        for cb in cbs:
            cb[0x13] = rnd.choice([0, 0, 1])
        cbs[0][0x10] = 1 if rnd.random() < 0.3 else 0
        weapons = [rnd.choice([None, rnd.choice(o.weapons), rnd.choice(o.missiles)]) for _ in range(k)]
        o.build(recs, cbs, weapons)
        targets = o.random_targets(rnd)
        speed = rnd.choice([0, 1, 4, 8, 9])
        e.set_dsb(SPEED, speed)
        # the turn order: the actor once, in the slot being played; other creatures around it (full now and then)
        size = 1 if k == 1 else 0x48 if c % 10 == 0 else rnd.randint(1, 12)
        slot = rnd.choice([1, size, rnd.randint(1, size)])
        order = [0 if s == slot else rnd.randint(1, k - 1) for s in range(1, size + 1)]
        e.wb(e.ds(ORDER + 4), bytes(4 * 0x48))
        for s, i in enumerate(order, 1):
            e.wb(e.ds(ORDER + 4 * s), struct.pack('<HH', e.ptrs[i][1], e.ptrs[i][0]))
        e.set_dsb(SLOT_NOW, slot)
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], reads=0)
        done = e.alloc(16)
        e.wb(o.lin(done), [0xEE])
        e.call(DONE, [*e.ptrs[0], *done])
        order_after = []
        for s in range(1, 0x49):
            off, seg = struct.unpack('<HH', e.rb(e.ds(ORDER + 4 * s), 4))
            if (off, seg) == (0, 0):
                break
            order_after.append(o.index(seg, off))
        out.append({**case_in(recs, cbs), 'weapons': weapons, 'targets': targets, 'speed': speed, 'order': order,
                    'slot': slot, 'log': list(st['log']), 'done': e.rb(o.lin(done))[0], 'speedAfter': e.dsb(SPEED),
                    'orderAfter': order_after, 'slotAfter': e.dsb(SLOT_NOW), **o.after()})
    return out


def attack_cases(o, rnd, n):
    e, st = o.e, o.st

    def yesno(em):
        o.log('ally?', st['ally'])
        em.pop_ret(10, st['ally'])

    def sweep(em):
        o.log('sweep', o.index(em.arg(6), em.arg(4)), o.index(em.arg(2), em.arg(0)), st['sweep'])
        em.pop_ret(8, st['sweep'])

    def note(em):
        o.log('note', o.index(em.arg(6), em.arg(4)), o.index(em.arg(2), em.arg(0)))
        em.pop_ret(8)

    def attack(em):
        o.log('attack', o.index(em.arg(16), em.arg(14)), o.index(em.arg(12), em.arg(10)), em.arg(8) & 0xFF,
              em.arg(4) | em.arg(6), st['over'])
        em.wb(em.arg(2) * 16 + em.arg(0), [st['over']])
        em.pop_ret(18)

    e.trap_ovr(YESNO, yesno)
    e.trap_ovr(U88 + 0xFCE, sweep)
    e.trap_ovr(U88 + 0x19B6, note)
    e.trap_ovr(U88 + 0x1A45, attack)
    out = []
    for _ in range(n):
        k = rnd.randint(2, 5)
        recs, cbs = group(rnd, k)
        weapons = [rnd.choice([None, rnd.choice(o.weapons), rnd.choice(o.missiles)]) for _ in range(k)]
        o.build(recs, cbs, weapons)
        targets = o.random_targets(rnd)
        st.update(log=[], ally=rnd.choice([ord('Y'), ord('N')]), sweep=rnd.choice([0, 0, 1]), over=rnd.choice([0, 1]))
        before = rnd.choice([0, 1])
        done = e.alloc(16)
        e.wb(o.lin(done), [before])
        e.call(ATTACK_MOVE, [*e.ptrs[0], *e.ptrs[1], *done])
        out.append({**case_in(recs, cbs), 'weapons': weapons, 'targets': targets, 'doneBefore': before,
                    'log': list(st['log']), 'done': e.rb(o.lin(done))[0], 'targetsAfter': o.targets(), **o.after()})
    return out


def move_cases(o, rnd, n):
    e, st = o.e, o.st

    def menu(em):
        r = st['rnd']
        x = r.random()
        if st['reads'] >= 14:
            key, ext = 0x0D, 0
        elif x < 0.75:
            key, ext = r.choice(SCANS), 1
        elif x < 0.82:
            key, ext = r.choice([0x0D, ord('D')]), 0
        elif x < 0.9:
            key, ext = 0, 0
        else:
            key, ext = r.choice([(0x20, 1), (0x37, 1), (0x20, 0), (ord('X'), 0)])
        st['reads'] += 1
        o.log('key', key, ext)
        o.answer(em, key, ext)

    def face(em):
        e.wb(o.combat(o.index(em.arg(8), em.arg(6))) + 9, [em.arg(4) & 0xFF])   # tpov_0116:0ad8's one store
        em.pop_ret(10)

    def probe(em):
        r = st['rnd']
        d, x = em.arg(16) & 0xFF, r.random()
        slot, ground = 0, r.choice(st['grounds'])
        if x < 0.15 and len(e.ptrs) > 1:
            t = r.randrange(1, len(e.ptrs))
            slot = 2 + t
            e.wb(e.ds(SLOTS + 4 * slot), struct.pack('<HH', e.ptrs[t][1], e.ptrs[t][0]))
        elif x < 0.25:
            ground = 0
        for at, v in ((0, 0), (4, 0), (8, ground), (12, slot)):
            e.wb(em.arg(at + 2) * 16 + em.arg(at), [v])
        o.log('look', d, ground, slot)
        em.pop_ret(22)

    def attack(em):
        r = st['rnd'].choice([None, 0, 1])
        o.log('attack', o.index(em.arg(6), em.arg(4)), r)
        if r is not None:
            e.wb(em.arg(2) * 16 + em.arg(0), [r])
        em.pop_ret(12)

    def yesno(em):
        a = st['rnd'].choice([ord('Y'), ord('N')])
        o.log('flee?', a)
        em.pop_ret(10, a)

    def flee(em):
        o.end_actions(o.index(em.arg(2), em.arg(0)))    # it ends the actions on every path and returns that 1
        o.log('flee')
        em.pop_ret(4, 1)

    def place(em):
        r = st['rnd'].choice([0, 1, 1])
        o.log('place', r)
        em.pop_ret(10, r)

    def free(em):
        i = o.index(em.arg(4), em.arg(2))
        if st['rnd'].random() < 0.1:
            e.wb(e.rec_lin(i) + INPLAY, [0])
        o.log('free', em.arg(0) & 0xFF, e.rb(e.rec_lin(i) + INPLAY)[0])
        em.pop_ret(6)

    def move_one(em):
        i = o.index(em.arg(4), em.arg(2))
        mv = max(0, e.rb(o.combat(i) + 6)[0] - (3 if em.arg(0) & 1 else 2))
        if st['rnd'].random() < 0.05:
            e.wb(e.rec_lin(i) + INPLAY, [0])
        e.wb(o.combat(i) + 6, [mv])
        o.log('moveOne', em.arg(0) & 0xFF, mv, e.rb(e.rec_lin(i) + INPLAY)[0])
        em.pop_ret(6)

    def terrain(em):
        o.log('terrain', em.arg(0) & 0xFF)
        em.pop_ret(6)

    for a, f in ((MENU_READ, menu), (U116 + 0xAD8, face), (U116 + 0xC9D, probe), (ATTACK_MOVE, attack), (YESNO, yesno),
                 (U88 + 0xDC7, flee), (U116 + 0x10F3, place), (U88 + 0x986, free), (U88 + 0x77A, move_one),
                 (TERRAIN, terrain), (U116 + 0xBCB, CokEmu.ret(4, 10)), (U116 + 0xBF3, CokEmu.ret(4, 7)),
                 (U116 + 0xC43, CokEmu.ret(4, 1))):
        e.trap_ovr(a, f)
    costs = [e.rb(e.ds(COSTS + 4 * g))[0] for g in range(0x42)]
    grounds = [g for g in range(1, 0x42) if costs[g]] + [g for g in range(1, 0x42) if costs[g] == 0xFF]
    out = []
    for _ in range(n):
        recs, cbs = group(rnd, rnd.randint(1, 4))
        recs[0][INPLAY] = 1
        cbs[0][6] = rnd.choice([0, 1, 2, 3, 4, 6, 9, 12, 18, 24])
        o.build(recs, cbs)
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], reads=0, grounds=grounds)
        done = e.alloc(16)
        e.wb(o.lin(done), [0xEE])
        e.call(MOVE, [*e.ptrs[0], 0x20, *done])
        out.append({**case_in(recs, cbs), 'log': list(st['log']), 'done': e.rb(o.lin(done))[0], **o.after()})
    return out, costs


def menu_cases(o, rnd, n):
    e, st = o.e, o.st

    def menu(em):
        line, r = o.line(em), st['rnd']
        x = r.random()
        if st['menus'] >= 12:
            key, ext = 0x10, 1
        elif x < 0.55:
            key, ext = ord(r.choice(words(line))[0].upper()), 0
        elif x < 0.68:
            key, ext = r.choice([(0x20, 0), (0, 0), (ord('Q'), 0)])
        elif x < 0.92:
            key, ext = r.choice([(0x32, 1), (0x10, 1), (0x1E, 1), (0x13, 1), (0x2D, 1), (0x20, 1), (0x3B, 1)])
        else:
            key, ext = r.choice(SCANS), 1
        st['menus'] += 1
        o.log('menu', line, key, ext)
        o.answer(em, key, ext)

    def key(em):
        at = em.uc.reg_read(UC_X86_REG_SS) * 16 + em.uc.reg_read(UC_X86_REG_BP) - 1
        o.log('key', em.rb(at)[0], em.dsb(EXTENDED))

    def sub(name, nbytes, at, with_key=False):
        def f(em):
            d = 1 if st['subs'] >= 5 else st['rnd'].choice([0, 0, 1])
            st['subs'] += 1
            st['log'].append(['sub', name, d] + ([em.arg(4) & 0xFF] if with_key else []))
            em.wb(em.arg(at + 2) * 16 + em.arg(at), [d])
            em.pop_ret(nbytes)
        return f

    def note(name, nbytes):
        def f(em):
            o.log('call', name)
            em.pop_ret(nbytes)
        return f

    def yell(em):
        o.log('call', 'yell')
        e.wb(e.ds(YELLER), struct.pack('<HH', em.arg(0), em.arg(2)))
        em.pop_ret(4)

    def begun(em):     # the spell, its own byte +0 at the call
        o.log('call', 'castBegun', em.arg(8) & 0xFF, em.rb(o.combat(0))[0])
        em.pop_ret(10)

    def altx(em):
        r = st['rnd'].choice([0, 1])
        o.log('call', 'altX', r)
        em.pop_ret(0, r)

    for a, f in ((MENU_READ, menu), (MENU_KEY, key), (MOVE, sub('move', 10, 0, True)), (UA8 + 0xD74, sub('view', 4, 0)),
                 (UA8 + 0x17F9, sub('use', 4, 0)), (U88 + 0x3B80, sub('aim', 20, 4)), (U88 + 0x28BD, sub('cast', 8, 0)),
                 (DONE, sub('done', 8, 0)), (U88 + 0x12B7, note('turn', 4)), (AI, note('ai', 4)),
                 (CAST_BEGUN, begun), (YELL, yell), (U88 + 0x41E2, altx)):
        e.trap_ovr(a, f)
    out = []
    for _ in range(n):
        k = rnd.randint(1, 5)
        recs, cbs = group(rnd, k)
        cbs[0][0] = rnd.choice([0] * 9 + [7])
        o.build(recs, cbs)
        targets = o.random_targets(rnd)
        nomagic, quick, undead = rnd.choice([0, 0, 0, 1, 0x100]), rnd.choice([0, 1]), rnd.choice([0, 1, 1, 2, 3])
        yeller = rnd.choice([None, None, rnd.randrange(k)])
        zone = e.dsptr(ZONE)
        e.wb(o.lin(zone) + 0x1CA, struct.pack('<H', nomagic))
        e.set_dsb(QUICK_MAGIC, quick)
        e.set_dsb(EXTENDED, 0)
        e.set_dsb(UNDEAD, undead)
        e.set_dsb(SLOT_NOW, 9)
        e.set_dsptr(YELLER, e.ptrs[yeller] if yeller is not None else (0, 0))
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], menus=0, subs=0)
        e.call(MENU, list(e.ptrs[0]))
        y = e.dsptr(YELLER)
        out.append({**case_in(recs, cbs), 'targets': targets, 'noMagic': nomagic, 'quickMagic': quick, 'undead': undead,
                    'yeller': yeller, 'log': list(st['log']), 'quickMagicAfter': e.dsb(QUICK_MAGIC),
                    'yellerAfter': o.index(*y) if y != (0, 0) else None, 'again': 9 - e.dsb(SLOT_NOW), **o.after()})
    return out


class Steps:
    """The turn's and the end of round's callees, logged; each applies the case's writes (an effect that ends the turn,
    a terrain check that kills), so the order of the steps shows."""

    def __init__(self, o):
        self.o, self.case = o, {}
        e = o.e

        def step(entry, nbytes, ax=None, writes=None):
            def f(em):
                o.log(*[x() if callable(x) else x for x in entry])
                self.apply(self.case.get(writes, []) if writes else [], 0)
                em.pop_ret(nbytes, self.case.get(ax) if ax else None)
            return f

        def combat():
            return e.rb(o.combat(0), COMBAT).hex()
        for a, f in ((TRIGGER, self.trigger), (TERRAIN, self.terrain), (U116 + 0x6EF, step(['visible'], 6, 'visible')),
                     (U116 + 0x12EF, step(['view'], 8)), (UE6 + 0xD20, step(['recalc'], 4, None, 'recalc')),
                     (UE6 + 0xAF6, step(['panel', lambda: e.dsb(PENDING)], 4)), (MENU, step(['menu', combat], 4)),
                     (AI, step(['ai', combat], 4)), (U116 + 0xBCB, CokEmu.ret(4, 0x11)),
                     (U116 + 0xBF3, CokEmu.ret(4, 7)), (U116 + 0x2AA, step(['cell'], 4)), (CLOCK, step(['clock'], 4)),
                     (MESSAGE, step(['print'], 4)), (U116 + 0x96B, step(['redraw'], 8)),
                     (YESNO, step(['ask'], 10, 'answer'))):
            e.trap_ovr(a, f)

    def apply(self, writes, i):
        for where, off, v in writes:
            self.o.e.wb((self.o.combat(i) if where == 'c' else self.o.e.rec_lin(i)) + off, [v])

    def trigger(self, em):
        off, seg = struct.unpack('<HH', em.rb(em.arg(2) * 16 + em.arg(0), 4))
        i, tid = self.o.index(seg, off), em.arg(4) & 0xFF
        self.o.log('trig', tid, i)
        self.apply(self.case.get('trig', {}).get('%d:%d' % (tid, i), []), i)
        em.pop_ret(6)

    def terrain(self, em):
        i = self.o.index(em.arg(4), em.arg(2))
        self.o.log('terrain', em.arg(0) & 0xFF, i)
        self.apply(self.case.get('terr', {}).get(str(i), []), i)
        em.pop_ret(6)


def turn_cases(o, rnd, n):
    e, st = o.e, o.st
    steps = Steps(o)
    out = []
    for _ in range(n):
        rec = random_record(rnd, True)
        cb = bytearray(rnd.getrandbits(8) for _ in range(COMBAT))
        cb[0xA:0xE] = bytes(4)
        cb[3] = rnd.choice([0, 0x80, 0xFF, 1, 2, 0x13, 0x14, 0x14, 0x15, rnd.randint(0, 0x30)])
        cb[0] = rnd.choice([0, 0, rnd.getrandbits(8)])
        trig = {}
        if rnd.random() < 0.25:
            trig['7:0'] = [['c', 3, rnd.choice([0, 0xFF, 0x14, 5])]]
        if rnd.random() < 0.3:
            trig['15:0'] = [['c', rnd.choice([0, 3]), rnd.choice([0, 1, 0x14])]]
        case = {**case_in([rec], [cb]), 'trig': trig, 'visible': rnd.choice([0, 1]),
                'recalc': [['c', 0, rnd.choice([0, 7])]] if rnd.random() < 0.25 else []}
        o.build([rec], [cb])
        steps.case = case
        st.update(log=[])
        e.set_dsptr(CUR, (0, 0))
        e.set_dsb(PENDING, 0x77)
        e.call(TURN, list(e.ptrs[0]))
        out.append({**case, 'log': list(st['log']), 'current': o.index(*e.dsptr(CUR)), **o.after()})
    return out


def end_cases(o, rnd, n):
    e, st = o.e, o.st
    steps = Steps(o)
    out = []
    for _ in range(n):
        recs, cbs, trig, terr = [], [], {}, {}
        gone = rnd.choice([None, None, None, 1, 1, 0])      # a side with nobody left in play
        for i in range(rnd.randint(1, 8)):
            rec = random_record(rnd, False)
            rec[STATUS] = rnd.choice([0, 0, 4, 5, 5, 5, 6, 7, 8])
            rec[SIDE] = rnd.choice([0, 1])
            rec[INPLAY] = 0 if rec[SIDE] == gone else rnd.choice([0, 1, 1])
            rec[0x197] = rnd.choice([0, rnd.getrandbits(8), rnd.getrandbits(8)])
            rec[0x62] = rnd.choice([rnd.getrandbits(8), 0, rec[0x197]])
            cb = random_combat(rnd)
            cb[0x13] = rnd.choice([0, 0, 1])
            cb[0xE] = rnd.choice([rnd.randint(0, 12), 9, 8, 0xFF])
            recs.append(rec)
            cbs.append(cb)
            if rnd.random() < 0.15:
                trig['19:%d' % i] = [['r', STATUS, rnd.choice([5, 0])]]
            if rnd.random() < 0.15:
                terr[str(i)] = [['r', INPLAY, 0], ['r', STATUS, rnd.choice([6, 5])]]
        r = rnd.getrandbits(8)
        case = {**case_in(recs, cbs), 'trig': trig, 'terr': terr, 'round': r, 'demo': rnd.choice([0, 0, 1]),
                'limit': rnd.choice([(r + 1) & 0xFF, (r + 2) & 0xFF, (r + 9) & 0xFF, rnd.getrandbits(8)]),
                'answer': rnd.choice([0x59, 0x4E])}
        o.build(recs, cbs)
        steps.case = case
        st.update(log=[])
        e.set_dsb(ROUND, case['round'])
        e.set_dsb(LIMIT, case['limit'])
        e.set_dsb(NO_QUESTION, case['demo'])
        e.set_dsb(HP_PERCENT, 0xEE)
        done = e.alloc(16)
        e.wb(o.lin(done), [0])
        e.call(END, list(done))
        out.append({**case, 'log': list(st['log']), 'done': e.rb(o.lin(done))[0], 'roundAfter': e.dsb(ROUND),
                    'hpPercent': e.dsb(HP_PERCENT), 'teams': [e.dsb(TEAMS), e.dsb(TEAMS + 1)], **o.after()})
    return out


def loop_cases(o, rnd, n):
    e, st = o.e, o.st

    def trigger(em):
        off, seg = struct.unpack('<HH', em.rb(em.arg(2) * 16 + em.arg(0), 4))
        i, tid = o.index(seg, off), em.arg(4) & 0xFF
        if tid in (0x18, 7, 0x13):
            o.log('trig', tid, i)
        if tid == 0x13 and i in st['drops'].get(st['round'], []):
            e.wb(e.rec_lin(i) + INPLAY, [0])
        em.pop_ret(6)

    def begin(em):
        i = o.index(em.arg(2), em.arg(0))
        if i == 0:
            st['round'] += 1
            st['surprise'].append(struct.unpack('<H', e.rb(o.lin(e.dsptr(AREA)) + 0x596, 2))[0])
        ini = st['inis'][min(st['round'], len(st['inis'])) - 1][i]
        o.log('begin', i)
        e.wb(o.combat(i), [0])
        e.wb(o.combat(i) + 3, [ini & 0xFF])
        em.pop_ret(4)

    def menu(em):
        line, r = o.line(em), st['rnd']
        st['reads'] += 1
        ws = [w.lower() for w in words(line)]
        if 'delay' in ws:       # the Done menu
            x = r.random()
            key = 'D' if x < 0.35 and st['delays'] < 6 else 'G' if x < 0.5 and 'guard' in ws else 'A' if x < 0.55 else 'Q'
            st['delays'] += key == 'D'
            key, ext = ord(key), 0
        else:
            x = r.random()
            key, ext = (r.choice([0x10, 0x1E]), 1) if x < 0.08 else (0x20, 0) if x < 0.16 else (ord('D'), 0)
        o.log('key', key, ext)
        o.answer(em, key, ext)

    def ai(em):
        i = o.index(em.arg(2), em.arg(0))
        o.log('ai', i)
        o.end_actions(i)
        if st['rnd'].random() < 0.3:        # the player's space bar during the AI's turn: the party by hand again
            o.log('space')
            for j in range(len(e.ptrs)):
                if e.rb(e.rec_lin(j) + NPC)[0] < 0x80:
                    e.wb(e.rec_lin(j) + AUTO, [0])
        em.pop_ret(4)

    def ask(em):
        a = st['rnd'].choice([ord('Y'), ord('N'), ord('N')])
        o.log('ask', a)
        em.pop_ret(10, a)

    def throes(em):
        o.log('throes')
        em.pop_ret(0)

    for a, f in ((TRIGGER, trigger), (U88, begin), (MENU_READ, menu), (AI, ai), (YESNO, ask), (THROES, throes),
                 (TERRAIN, CokEmu.ret(6)), (RESET, CokEmu.ret(0)), (CLEAN, CokEmu.ret(0)), (CLOCK, CokEmu.ret(4)),
                 (U116 + 0x6EF, CokEmu.ret(6, 1)), (UE6 + 0xD20, CokEmu.ret(4)), (U116 + 0xBCB, CokEmu.ret(4, 9)),
                 (U116 + 0xBF3, CokEmu.ret(4, 7))):
        e.trap_ovr(a, f)
    out = []
    for c in range(n):
        k = rnd.randint(2, 40) if c % 20 == 0 else rnd.randint(2, 6)
        recs, cbs = group(rnd, k)
        for i, r in enumerate(recs):
            r[INPLAY], r[STATUS], r[SIDE] = 1, 0, i % 2 if c % 25 else 0
            r[AUTO] = rnd.choice([0, 0, 1])
        o.build(recs, cbs)
        e.call(UE6 + 0x268A, [])
        rounds = rnd.randint(1, 4)
        # distinct initiatives (no tie dice); now and then 0 or below: no turn for that creature
        # (not -1: an empty slot counts -1, so :02a0 rolls 1d2 on it; the round start only gives 0..20,
        # and :02a0's own dice are cok_c2_fight_oracle.py's)
        inis = [[v if v <= 0x7F else v - 0x100 for v in rnd.sample([0xFD, 0xFE] + list(range(0, 0x32)), k)]
                for _ in range(rounds)]
        side = rnd.choice([0, 1])       # who leaves play as the last scripted round ends
        drops = {rounds: [i for i in range(k) if recs[i][SIDE] == side]}
        limit = rnd.choice([rounds + 1, 15, 15, max(1, rounds - 1)])
        e.set_dsb(ROUND, 0)
        e.set_dsb(LIMIT, limit)
        e.set_dsb(NO_QUESTION, 0)
        e.set_dsb(0x4B59, 0)
        e.wb(o.lin(e.dsptr(AREA)) + 0x596, b'\x05\x00')
        st.update(rnd=random.Random(rnd.getrandbits(32)), log=[], round=0, reads=0, delays=0, inis=inis, drops=drops,
                  surprise=[])
        e.call(LOOP, [], limit=60_000_000)
        out.append({**case_in(recs, cbs), 'inis': inis, 'drops': {str(a): b for a, b in drops.items()}, 'limit': limit,
                    'log': list(st['log']), 'rounds': st['round'], 'surprise': st['surprise'], 'over': e.dsb(0x4B59),
                    **o.after()})
    return out


def main():
    gamedir, path = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    move, costs = move_cases(Oracle(gamedir), random.Random(0x0D9C), count)
    res = {'program': 'CoK v1.2 GAME.OVR tpov_0058 (tools/scripts/cok_menu_oracle.py)', 'costs': costs, 'move': move}
    for name, f, seed in (('done', done_cases, 0x121C), ('attack', attack_cases, 0x1117), ('menu', menu_cases, 0x573),
                          ('turn', turn_cases, 0x40B), ('end', end_cases, 0xB6D), ('loop', loop_cases, 0x172)):
        res[name] = f(Oracle(gamedir), random.Random(seed), count if name != 'loop' else count // 2)
    for name in ('move', 'done', 'attack', 'menu', 'turn', 'end', 'loop'):     # the records after: the changed bytes
        for case in res[name]:
            case['after'] = [[[b, new[b]] for b in range(REC) if new[b] != old[b]] for old, new in
                             ((bytes.fromhex(x), bytes.fromhex(y)) for x, y in zip(case['creatures'], case['after']))]
    with open(path, 'w') as f:
        json.dump(res, f, separators=(',', ':'))
    print({k: len(v) for k, v in res.items() if isinstance(v, list)})


if __name__ == '__main__':
    main()
