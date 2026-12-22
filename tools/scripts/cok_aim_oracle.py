#!/usr/bin/env python3
"""Champions of Krynn v1.2: the fight's Aim and the AI's target search run by the program itself (por_emu.py, unicorn)
on made-up records and combat maps, for GoldBox.Core's CokAimProgramTests (s227 lane I).

Usage: python3 -P -E cok_aim_oracle.py GAMEDIR OUT.json [COUNT]   (needs unicorn 2.x; inputs are untrusted data)

The scene (records, combat records, arena, slots, grid) is cok_c4_moves_oracle.py's. Creature 0 aims; it carries made-up
items (weapon +0x147, arrows +0x173, bolts +0x177, the list +0x143) of types from the game's ITEMS table, so the weapon
tests tpov_00e6:3043 / :3111 / :30bd run as they are. Kinds:
- aim: tpov_0088:3b80(creature, range, attack mode, squares, creatures, var done, var result) whole: the candidate list
  :38d2, the step :39ad, the menu :3026, the walk :33ce, Target :3219 with the ally check :2f12, the sweep :0fce, the
  target test :11d4 and the end of the actions tpov_00e6:2964. Some scenes have bodies (ground 0x1F or not, slot size
  0, the list DS:69EE).
- target: tpov_0088:3219(creature, target, attack mode, var done, var result) alone, on any other creature.
- search: tpov_0088:3f9f(creature, range, relaxed, force new), the AI's search: DS:71A7 (the kender who yelled) on any
  record or nil. Out: the answer, the combat records, RandSeed, the arena's byte +6.
- altx: tpov_0088:41e2, the debugging switch: ParamStr(2) (START 0A46:1675, trapped) is the program's word, which its
  own start-up routine (linear 0x9600: DS:16ED -> DS:896A) copied, or a variant. Out: the answer, the slot sizes.
Scripted: the menu routine tpov_00fd:03e2 answers what it can answer (a hotkey of the line it was given, Return as the
walk's one word, space, Escape, an extended key); the question tpov_00fd:177f Y or N; the trigger dispatcher
tpov_00db:057c sets DS:6B37 for the case's "blocks" ([trigger, creature]); the attack tpov_0088:1a45 sets its done byte to
the case's attackDone. Logged: ["range", n], ["panel", creature], ["aim", Target shown], ["walk", Target shown, x, y],
["key", name], ["fly", x, y, x, y], ["trig", trigger, creature], ["ask", answer], ["sweep"], ["note", a, d],
["attack", a, d, ammunition: the item's index or -1, a's +0x18F].
Not sent: Down (0x50 = 'P') on a menu with no creature (it reads the square of a nil creature), and T on an attack
menu with no creature (the program then attacks a nil pointer: docs/re/original-bugs.md): Escape instead, logged "nil".
The seed is fixed. Nothing from the game is stored but the ITEMS rows of the types used.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import cok_c4_moves_oracle as c4  # noqa: E402
from cok_c4_moves_oracle import lin, U0088, U0116, U00E6, ITEM, ITEMS, SLOTS  # noqa: E402

U00FD, U00DB = 0x3AE3F, 0x33FAB
TARGET, WALK, LIST, AIM, SEARCH, ALTX = (U0088 + x for x in (0x3219, 0x33CE, 0x38D2, 0x3B80, 0x3F9F, 0x41E2))
MENU_READ, YESNO, DISPATCH = U00FD + 0x03E2, U00FD + 0x177F, U00DB + 0x057C
FLY, MESSAGE = U00E6 + 0x1BA6, U00E6 + 0x1883
PRINT, CLEAR = (0x521, 0x353), (0x128, 0x7E6)
EXTENDED, BLOCKED, BODIES, BODY_LIST, WALK_X, WALK_Y, RANDSEED = 0x6E10, 0x6B37, 0x6A2D, 0x69EE, 0x71A3, 0x71A4, 0x43AE
AREA, ALLIES, HEAD = 0x4B2C, 0x666, 0x609A
ARROW, BOLT = 0x1E, 0x0C
DIRS = ['Up', 'PgUp', 'Right', 'PgDn', 'Down', 'End', 'Left', 'Home']
SCANS = dict(zip(DIRS, [0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47]))
STEP = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)]
MAX_MENUS = 24


class Oracle(c4.Oracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.rng, self.menus, self.keys, self.items, self.blocks = None, 0, [], [], set()
        self.attack_done, self.squares, self.attack_mode, self.goals, self.goal = 0, 0, 0, [], None
        for off, fn in ((c4.NOTE, self._note), (c4.ATTACK, self._hit), (MENU_READ, self._menu), (YESNO, self._yesno),
                        (DISPATCH, self._dispatch), (FLY, self._fly), (MESSAGE, self._message),
                        (U00E6 + 0x1A26, Emu.ret(8)), (U0116 + 0x02AA, Emu.ret(4)),
                        (U0116 + 0x12EF, Emu.ret(8))):
            e.trap_ovr(off, fn)
        e.trap_start(*PRINT, self._print)
        e.trap_start(*CLEAR, Emu.ret(8))
        e.trap_start(0x614, 0x45C, Emu.ret(0))
        self.flags = {t: self.table[16 * t + 14] for t in self.weapon_types}
        self.reach = {t: self.table[16 * t + 12] for t in self.weapon_types}

    # ---- traps ----
    def _hit(self, em):
        e = self.e
        i = self.who(em.arg(16), em.arg(14))
        ammo = (em.arg(6), em.arg(4))
        k = -1 if ammo == (0, 0) else self.items.index(ammo) if ammo in self.items else -2
        self.log.append(['attack', i, self.who(em.arg(12), em.arg(10)), k, e.rb(lin(self.ptrs[i][0]) + 0x18F)[0]])
        e.wb(em.arg(2) * 16 + em.arg(0), [self.attack_done])
        em.pop_ret(18)

    def _message(self, em):
        self.log.append(['sweep'])
        em.pop_ret(12)

    def _yesno(self, em):
        a = self.rng.choice('YYN')
        self.log.append(['ask', a])
        em.pop_ret(10, ord(a))

    def _dispatch(self, em):
        o, s = struct.unpack('<HH', em.rb(em.arg(2) * 16 + em.arg(0), 4))
        t, w = em.arg(4) & 0xFF, self.who(s, o)
        self.log.append(['trig', t, w])
        if (t, w) in self.blocks:
            em.set_dsb(BLOCKED, 1)
        em.pop_ret(6)

    def _fly(self, em):
        self.log.append(['fly'] + [em.arg(k) & 0xFF for k in (10, 8, 6, 4)])
        em.pop_ret(12)

    def _print(self, em):
        for k in (0, 4, 8):
            at = em.arg(k + 2) * 16 + em.arg(k)
            if at + 256 < 0x100000:
                s = em.rb(at + 1, em.rb(at)[0])
                if s.startswith(b'Range = '):
                    self.log.append(['range', int(s[8:].split()[0])])
                    break
        em.pop_ret(12)

    def _menu(self, em):
        at = em.arg(16) * 16 + em.arg(14)
        line = em.rb(at + 1, em.rb(at)[0]).decode('latin-1')
        ip = struct.unpack('<H', em.rb(em.stack(), 2))[0]
        offered = 'Target' in line
        self.menus += 1
        if 0x33CE <= ip < 0x38D2:
            x, y = em.dsb(WALK_X), em.dsb(WALK_Y)
            self.log.append(['walk', int(offered), x, y])
            name, key, ext = self.walk_key(offered, x, y)
        else:
            nobody = not self.log or self.log[-1][0] != 'panel'
            self.log.append(['aim', int(offered)])
            name, key, ext = self.aim_key(offered, nobody)
        self.log.append(['key', name])
        em.wb(em.arg(2) * 16 + em.arg(0), [ext])
        em.set_dsb(EXTENDED, ext)
        em.pop_ret(22, key)

    # ---- the scripted keys: (name, AL, extended) ----
    def aim_key(self, offered, nobody):
        r = self.rng
        if self.menus >= MAX_MENUS:
            return 'E', 0x45, 0
        x = r.random()
        if offered and x < 0.42:
            if nobody and self.attack_mode:
                return 'nil', 0, 0
            return 'T', 0x54, 0
        if x < 0.5:
            return 'N', 0x4E, 0
        if x < 0.62:
            return 'P', 0x50, 0
        if x < 0.84:
            return 'M', 0x4D, 0
        if x < 0.92:
            d = r.choice([d for d in DIRS if not (nobody and d == 'Down')])
            return d, SCANS[d], 1
        if x < 0.95:
            return r.choice([('C', 0x43, 0), ('Space', 0x20, 0)])
        return r.choice([('E', 0x45, 0), ('Esc', 0, 0)])

    def walk_key(self, offered, x, y):
        r = self.rng
        if self.menus >= MAX_MENUS:
            return 'Esc', 0, 0
        v = r.random()
        if v < 0.28:
            if offered:
                return 'T', 0x54, 0
            if v < 0.04:
                return 'E', 0x45, 0
        if v < 0.33:
            return 'Space', 0x20, 0
        if v < 0.40:
            return 'Esc', 0, 0
        if self.goal == (x, y):
            self.goal = r.choice(self.goals)
        gx, gy = self.goal
        want = (gx > x) - (gx < x), (gy > y) - (gy < y)
        d = STEP.index(want) if want != (0, 0) and r.random() < 0.8 else r.randrange(8)
        return DIRS[d], SCANS[DIRS[d]], 1

    # ---- the set-up ----
    def arm(self, rng, case):
        """Creature 0's items; the hit dice and attack counts the sweep reads; the trigger's blocks."""
        e, n = self.e, len(case['records'])
        self.items, items = [], []
        kind = rng.choice(['none', 'any', 'any', 'arrows', 'arrows', 'bolts', 'thrown', 'thrown', 'ranged'])
        pick = {'any': lambda t: True, 'arrows': lambda t: self.flags[t] & 9 == 9,
                'bolts': lambda t: self.flags[t] & 0x88 == 0x88, 'thrown': lambda t: self.flags[t] & 0x10 != 0,
                'ranged': lambda t: self.reach[t] > 1}
        slots = {}
        if kind != 'none':
            slots[0x147] = rng.choice([t for t in self.weapon_types if pick[kind](t)] or self.weapon_types)
            for at, t in ((0x173, ARROW), (0x177, BOLT)):
                if rng.random() < 0.65:
                    slots[at] = t
        r = bytearray(e.rb(lin(self.ptrs[0][0]), c4.REC))
        r[0x143:0x147] = bytes(4)
        r[0x147:0x147 + 13 * 4] = bytes(13 * 4)
        ps = [e.alloc(ITEM) for _ in slots]
        for k, (at, t) in enumerate(slots.items()):
            it = bytearray(rng.randrange(256) for _ in range(ITEM))
            it[0x2E], it[0x34] = t, 1
            nxt = ps[k + 1] if k + 1 < len(ps) else (0, 0)
            it[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(lin(ps[k]), it)
            r[at:at + 4] = struct.pack('<HH', ps[k][1], ps[k][0])
            it[0x2A:0x2E] = bytes(4)
            items.append(bytes(it).hex())
        if ps:
            r[0x143:0x147] = struct.pack('<HH', ps[0][1], ps[0][0])
        self.items = ps
        r[0x18F] = rng.choice([0, 1, 1, 2, 3])
        r[0x18B] = rng.choice([0, 0, 0, 1])
        e.wb(lin(self.ptrs[0][0]), r)
        case['records'][0] = bytes(r).hex()
        weak = rng.random() < 0.5
        c = bytearray(self.combat(0))
        c[0x05] = rng.choice([0, 1, 2, 4, 8])
        e.wb(lin(self.ptrs[0][1]), c)
        case['combats'][0] = bytes(c).hex()
        for i in range(1, n):
            q = bytearray(self.rec(i))
            q[0xD6] = 0 if weak and rng.random() < 0.8 else rng.choice([1, 2, 5])
            q[0x189] = 1
            q[0x188] = rng.choice([0, 0, 1])
            q[0xE7] = rng.choice([0, 0, 0x80, 0xB3])
            e.wb(lin(self.ptrs[i][0]), q)
            case['records'][i] = bytes(q).hex()
        self.blocks = {(t, w) for t in (0, 1) for w in range(n) if rng.random() < 0.12} if rng.random() < 0.6 else set()
        case['blocks'] = sorted(list(b) for b in self.blocks)
        case['items'] = items
        case['types'] = {str(t): e.rb(e.ds(ITEMS + 16 * t), 16).hex() for t in sorted(set(slots.values()))}
        e.set_dsptr(HEAD, self.ptrs[0][0])          # the record list the ally check turns
        self.rng, self.menus = rng, 0
        self.attack_done = case['attackDone'] = rng.choice([0, 1, 1])
        a = e.dsptr(AREA)
        e.wb(lin(a) + ALLIES, [0, 0])
        e.set_dsb(EXTENDED, 0)
        self.log = []

    def lay_bodies(self, rng, case):
        e, n, bodies = self.e, len(case['records']), []
        cells = bytearray.fromhex(case['cells'])
        if n > 2 and rng.random() < 0.35:
            for i in rng.sample(range(1, n), rng.choice([1, 1, 2]) if n > 3 else 1):
                x, y, _s = case['places'][i]
                if bodies and rng.random() < 0.5:
                    x, y = bodies[0][1:]        # two bodies on one square: the last listed counts
                case['places'][i] = [x, y, 0]
                e.wb(e.ds(SLOTS + 4 * (i + 1)), [x, y, i + 1, 0])
                q = bytearray(self.rec(i))
                q[0x189], q[0x188] = 0, 5
                e.wb(lin(self.ptrs[i][0]), q)
                case['records'][i] = bytes(q).hex()
                cells[y * 50 + x] = rng.choice([0x1F, 0x1F, 0x1F, 0x1E, 0x1C])
                bodies.append([i, x, y])
        for k, (i, x, y) in enumerate(bodies, 1):
            p = self.ptrs[i][0]
            e.wb(e.ds(BODY_LIST + 7 * k), struct.pack('<HH', p[1], p[0]) + bytes([x, y, 5]))
        e.set_dsb(BODIES, len(bodies))
        e.wb(lin(e.dsptr(c4.ARENA_PTR)) + 7, cells)
        case['cells'], case['bodies'] = bytes(cells).hex(), bodies
        e.call(U0116 + 0x0375)
        self.goals = [(p[0], p[1]) for p in case['places']]
        self.goal = rng.choice(self.goals)

    def outs(self):
        done, result = self.e.alloc(2), self.e.alloc(8)
        self.e.wb(lin(done), [0xEE])
        self.e.wb(lin(result), [0xEE] * 7)
        return done, result

    def finish(self, case, done=None, result=None):
        e, n = self.e, len(case['records'])
        if done:
            r = e.rb(lin(result), 7)
            off, seg = struct.unpack('<HH', r[:4])
            case['done'] = e.rb(lin(done))[0]
            case['result'] = [-1 if (off, seg) == (0, 0) else self.who(seg, off), r[4], r[5]]
            case['allies'] = struct.unpack('<H', e.rb(lin(e.dsptr(AREA)) + ALLIES, 2))[0]
        case['recordsAfter'] = {str(i): self.rec(i).hex() for i in range(n) if self.rec(i).hex() != case['records'][i]}
        case['combatsAfter'] = {str(i): self.combat(i).hex() for i in range(n)
                                if self.combat(i).hex() != case['combats'][i]}
        case['log'] = self.log
        return case


def aim_case(o, rng):
    case = o.scene(rng, rng.randint(2, 8))
    # the aimer is in play, as on its turn
    o.arm(rng, case)
    r = bytearray(o.rec(0))
    r[0x189] = 1
    o.e.wb(lin(o.ptrs[0][0]), r)
    case['records'][0] = bytes(r).hex()
    # floor under the aimer: a wall there (never in play) blocks every line and leaves the list empty
    cx, cy, _s = case['places'][0]
    cells = bytearray.fromhex(case['cells'])
    cells[cy * 50 + cx] = 5
    o.e.wb(lin(o.e.dsptr(c4.ARENA_PTR)) + 7, cells)
    case['cells'] = bytes(cells).hex()
    o.lay_bodies(rng, case)
    x = rng.random()
    if x < 0.55:                                # the turn menu's
        mode = (rng.choice([0xFF, 0xFF, 1, 2, 3, 0x7F]), 1, 0, 1)
    else:                                       # a cast's
        mode = (rng.choice([0, 1, 2, 3, 12, 0xFF]), 0, rng.choice([0, 0, 1]), rng.choice([1, 1, 1, 0]))
    o.attack_mode, o.squares = mode[1], mode[2]
    done, result = o.outs()
    p = o.ptrs[0][0]
    o.e.call(AIM, [p[0], p[1], *mode, *done, *result])
    case.update(range=mode[0], attack=mode[1], squares=mode[2], takes=mode[3])
    return o.finish(case, done, result)


def target_case(o, rng):
    case = o.scene(rng, rng.randint(2, 8))
    o.arm(rng, case)
    n = len(case['records'])
    t = 1 if rng.random() < 0.4 else rng.randrange(1, n)
    done, result = o.outs()
    a, d = o.ptrs[0][0], o.ptrs[t][0]
    o.e.call(TARGET, [*a, *d, 1, *done, *result])
    case['target'] = t
    return o.finish(case, done, result)


def search_case(o, rng):
    n = rng.randint(1, 8)
    case = o.scene(rng, n)
    o.arm(rng, case)
    e = o.e
    if rng.random() < 0.5:                      # a wall row or two: lines blocked, the second pass matters
        cells = bytearray.fromhex(case['cells'])
        used = {(p[0], p[1]) for p in case['places']}
        cx, cy, _s = case['places'][0]
        for _ in range(rng.randint(3, 14)):
            x, y = cx + rng.randint(-2, 2), cy + rng.randint(-2, 2)
            if (x, y) not in used and 0 <= x < 50 and 0 <= y < 25:
                cells[y * 50 + x] = rng.choice([0, 1, 2, 0x1C])
        e.wb(lin(e.dsptr(c4.ARENA_PTR)) + 7, cells)
        case['cells'] = bytes(cells).hex()
    if rng.random() < 0.4:                      # most targets refused: struck out, maybe none left
        o.blocks = {(1, w) for w in range(n) if rng.random() < 0.6}
        case['blocks'] = sorted(list(b) for b in o.blocks)
    side = o.rec(0)[0x18A]
    foes = [w for w in range(1, n) if o.rec(w)[0x18A] != side] or list(range(1, n))
    if n > 1 and case['effects'][0] and rng.random() < 0.8:     # the searcher under the kender's yell
        node = struct.unpack('<HH', o.rec(0)[0xE3:0xE7])
        e.wb(node[1] * 16 + node[0], [0x5B])
        case['effects'][0][0][0] = 0x5B
        case['yeller'] = y = rng.choice(foes)
        e.set_dsptr(c4.YELLER, o.ptrs[y][0])
    elif n > 1 and rng.random() < 0.6:          # a kender yelled, but the searcher did not heed (no 0x5B): no first try
        case['yeller'] = y = rng.choice(foes)
        e.set_dsptr(c4.YELLER, o.ptrs[y][0])
    other = rng.choice([-1, -1] + list(range(n)))
    c = bytearray(o.combat(0))
    p = o.ptrs[other][0] if other >= 0 else (0, 0)
    c[0x0A:0x0E] = struct.pack('<HH', p[1], p[0])
    e.wb(lin(o.ptrs[0][1]), c)
    case['combats'][0] = bytes(c).hex()
    rg, relaxed, force = rng.choice([1, 0xFF, 0xFF, 0xFF] if case.get('yeller', -1) >= 0 else [1, 1, 2, 3, 0xFF, 0xFF]), rng.choice([0, 1]), rng.choice([0, 0, 1])
    seed = rng.getrandbits(32)
    e.set_dsw(RANDSEED, seed & 0xFFFF)
    e.set_dsw(RANDSEED + 2, seed >> 16)
    a = o.ptrs[0][0]
    al = e.call(SEARCH, [*a, rg, relaxed, force])[0] & 0xFF
    off, seg = struct.unpack('<HH', o.combat(0)[0x0A:0x0E])
    case.update(range=rg, relaxed=relaxed, force=force, seed=seed, other=other, found=al,
                otherAfter=-1 if (off, seg) == (0, 0) else o.who(seg, off),
                seedAfter=e.dsw(RANDSEED) | e.dsw(RANDSEED + 2) << 16, lineMode=e.rb(lin(e.dsptr(c4.ARENA_PTR)) + 6)[0])
    return o.finish(case)


def altx_case(o, rng, word):
    e = o.e
    case = o.scene(rng, rng.randint(1, 8))
    case['items'], case['blocks'], case['attackDone'] = [], [], 0
    e.set_dsptr(HEAD, o.ptrs[0][0])
    kind = rng.choice(['word', 'word', 'word', 'case', 'empty', 'longer', 'first'])
    text = {'word': word, 'case': word.upper(), 'empty': b'', 'longer': word + b'x', 'first': word[:1]}[kind]

    def param_str(em):
        if em.arg(0) != 2:
            raise ValueError('ParamStr(%d)' % em.arg(0))
        em.wb(em.arg(4) * 16 + em.arg(2), bytes([len(text)]) + text)
        em.pop_ret(2)  # the result's address stays on the stack

    def message(em):
        o.log.append(['gods'])
        em.pop_ret(4)
    e.trap_start(0xA46, 0x1675, param_str)
    e.trap_ovr(U00E6 + 0x1827, message)
    al = e.call(ALTX, [])[0] & 0xFF
    n = len(case['records'])
    case.update(param=text.decode('latin-1'), kind=kind, found=al,
                sizes=[e.rb(e.ds(SLOTS + 4 * k + 3))[0] for k in range(n + 1)])
    return o.finish(case)


def main():
    gamedir, outp = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 500
    o = Oracle(gamedir)
    out = {'program': 'CoK v1.2 GAME.OVR tpov_0088:3b80 (3026, 33ce, 38d2, 39ad), tpov_0088:3219, tpov_0088:3f9f, tpov_0088:41e2'}
    for kind, fn, seed in (('aim', aim_case, 0xC0A1), ('target', target_case, 0xC0A2), ('search', search_case, 0xC0A3)):
        rng = random.Random(seed)
        out[kind] = [fn(o, rng) for _ in range(count if kind == "search" else count * 2)]
    o.e.wb(o.e.ds(0x896A), bytes(21))
    o.e.call((0x960, 0), [])  # the start-up copy of the word
    word = o.e.rb(o.e.ds(0x896A), 21)
    word = word[1:1 + word[0]]
    rng = random.Random(0xC0A4)
    out['altx'] = [altx_case(o, rng, word) for _ in range(300)]
    with open(outp, 'w') as f:
        json.dump(out, f, separators=(',', ':'))

    def has(cs, *what):
        return sum(1 for c in cs if any(x[:len(what)] == list(what) for x in c['log']))
    print('aim %d: walks %d, attacks %d, sweeps %d, asked %d, nil %d, bodies %d, done %d' % (
        len(out['aim']), has(out['aim'], 'walk'), has(out['aim'], 'attack'), has(out['aim'], 'sweep'),
        has(out['aim'], 'ask'), has(out['aim'], 'key', 'nil'), sum(1 for c in out['aim'] if c['bodies']),
        sum(1 for c in out['aim'] if c['done'] == 1)))
    t = out['target']
    print('target %d: attacks %d, with ammunition %d, sweeps %d, asked %d, refused %d' % (
        len(t), has(t, 'attack'), sum(1 for c in t for x in c['log'] if x[0] == 'attack' and x[3] >= 0),
        has(t, 'sweep'), has(t, 'ask'), sum(1 for c in t if not has([c], 'attack'))))
    print('altx %d: worked %d' % (len(out['altx']), sum(c['found'] for c in out['altx'])))
    s = out['search']
    print('search %d: found %d, on the yeller with 0x5B %d' % (len(s), sum(c['found'] for c in s), sum(
        1 for c in s if c['found'] and c['otherAfter'] == c['yeller'] and c['other'] != c['yeller']
        and any(x[0] == 0x5B for x in c['effects'][0]))))


if __name__ == '__main__':
    main()
