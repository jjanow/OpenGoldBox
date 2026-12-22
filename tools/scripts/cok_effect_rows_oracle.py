#!/usr/bin/env python3
"""CoK v1.2 effect routines of tpov_00db that had no oracle of their own (s225), under emulation (cok_oracle.py),
for CokEffectRowsProgramTests:

- dice    tpov_00db:1261(count, sides): DS:6B34 = count, then the dice tpov_00db:1216. Out: AL, DS:6B34, RandSeed after.
- cured   tpov_00db:14b7(record, id): find the effect (tpov_00e6:2447); when found the line tpov_00e6:1883 ("is Cured",
          trapped, logged: its two numbers and whose record) and the removal tpov_00db:01e9 (runs: the handler
          tpov_00db:01a8, the recalculation tpov_00db:1743 and System FreeMem are trapped and logged). Out: AL, the calls,
          the ids left on the list.
- trigger tpov_00db:0352(var record, id): the creature's own effect, else for the ids of the set at CS:0332 a walk of
          the list DS:609A; in a fight (DS:4B49 = 5) a carrier counts only when the area list tpov_0111:08d8 (trapped:
          writes the trial's list to DS:6A32 / DS:6A33 + 3k and logs its range) holds the creature's slot
          tpov_0116:0c43 (trapped: record index + 1). The handler tpov_00db:01a8 is trapped and logged (flag, whose
          node). Also every id 0..255 with one carrier out of a fight (the set's members).
- attack  tpov_00db:1062(attacker, defender, defense): invisibility off (tpov_00db:1408, trapped, logged), d20 into
          DS:6B3B (20 -> 100), the trigger classes 10 / 16 (tpov_00db:057c, trapped: logged, and some trials change
          DS:6B3B there), the side's modifier from the area block [DS:4B2C] + 0x6E2 (attacker +0x18A = 0) or + 0x6E0.
          Out: AL, DS:6B3B, RandSeed after, the calls.
- poison  tpov_0065:0725 (handler of effect 0x16, Slow Poison run out; s232): the poison 0x37 looked for, the status
          tpov_00db:00eb (6, "dies from poison") and the removals of 0x37 and of 0x0F under the lock run for real on a
          random list; the line, class 13, the redraws and the map's removal are trapped. Out: the calls, the status
          (+0x188), in play (+0x189), HP (+0x197), the ids left. Its own rng (Random(2232)), after the others.

    python3 -P -E cok_effect_rows_oracle.py [GAMEDIR] OUT.json

Nothing from the game is stored: records and lists are made up here, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402

UDB = 0x33FAB    # GAME.OVR file offset of tpov_00db
UE6 = 0x365A6    # tpov_00e6
U65 = 0x10BE8    # tpov_0065
U111 = 0x3E759   # tpov_0111
U116 = 0x3F310   # tpov_0116
EFFECTS = 0xE3   # record: far pointer to the first effect node (offset, segment)
NODE = 9         # id, minutes (2), param, "removal runs the handler", next (offset, segment)
AREA = 0x4B2C    # DS: far pointer to the area block ($7C00-$7FFF as words)


def retf_bytes(ovr, off):
    from capstone import Cs, CS_ARCH_X86, CS_MODE_16
    for ins in Cs(CS_ARCH_X86, CS_MODE_16).disasm(ovr[off:off + 0x1000], off):
        if ins.mnemonic == 'retf':
            return int(ins.op_str, 16) if ins.op_str else 0
    raise ValueError('no retf at %#x' % off)


class Rig:
    def __init__(self, game):
        self.e = CokEmu(game)
        game = game or os.environ.get('GOLDBOX_COK_DIR')
        with open(os.path.join(game, 'GAME.OVR'), 'rb') as f:
            self.ovr = f.read()
        self.log = []
        self.on = {}

    def trap(self, off, name):
        n = retf_bytes(self.ovr, off)

        def fn(em):
            a = [em.arg(k) for k in range(0, n, 2)]
            ax = self.on[name](a) if name in self.on else 0
            em.pop_ret(n, ax or 0)
        self.e.trap_ovr(off, fn)

    # ---- lists ----
    def link(self, rec_lin, nodes):
        """nodes: [(id, flag)]; returns their linear addresses."""
        e = self.e
        addrs = []
        for _ in nodes:
            seg, off = e.alloc(NODE)
            addrs.append(seg * 16 + off)
        for k, (i, flag) in enumerate(nodes):
            nxt = addrs[k + 1] if k + 1 < len(addrs) else 0
            e.wb(addrs[k], bytes([i, 1, 0, 0, flag]) + struct.pack('<HH', nxt & 0xF, nxt >> 4))
        head = addrs[0] if addrs else 0
        e.wb(rec_lin + EFFECTS, struct.pack('<HH', head & 0xF, head >> 4))
        return addrs

    def ids(self, rec_lin):
        e = self.e
        out = []
        off, seg = struct.unpack('<HH', e.rb(rec_lin + EFFECTS, 4))
        while (off or seg) and len(out) < 20:
            lin = seg * 16 + off
            out.append(e.rb(lin)[0])
            off, seg = struct.unpack('<HH', e.rb(lin + 5, 4))
        return out


def linear(seg, off):
    return seg * 16 + off


def main():
    args = sys.argv[1:]
    out = args.pop()
    game = args[0] if args else None
    rng = random.Random(225)
    r = Rig(game)
    e = r.e

    # ---- dice tpov_00db:1261 ----
    dice = []
    for _ in range(300):
        seed = rng.randrange(1 << 32)
        count = rng.choice([0, 1, 1, 2, 3, 4, 6, 10, 255])
        sides = rng.choice([1, 2, 3, 4, 6, 8, 10, 12, 20, 100, 255])
        e.set_randseed(seed)
        e.wb(e.ds(0x6B34), b'\xEE')
        res = e.run(UDB + 0x1261, args=[count, sides], limit=2_000_000)
        dice.append([seed, count, sides, res['ax'] & 0xFF, e.rb(e.ds(0x6B34))[0], res['seed']])

    # traps shared by cured / trigger / attack
    for off, name in [(UDB + 0x01A8, 'handler'), (UDB + 0x1743, 'recalc'), (UE6 + 0x1883, 'line')]:
        r.trap(off, name)
    e.trap_start(0, 0xA6B4, lambda em: (r.log.append(['free']), em.pop_ret(6)))
    recs_lin = []

    def who(seg, off):
        lin = linear(seg, off)
        for k, rl in enumerate(recs_lin):
            if rl == lin:
                return k
        return -1

    node_at = {}

    def handler(a):
        # (flag, node off, node seg, var off, var seg, id): the var holds the creature's record pointer
        voff, vseg = a[3], a[4]
        roff, rseg = struct.unpack('<HH', e.rb(linear(vseg, voff), 4))
        r.log.append(['handler', a[5] & 0xFF, who(rseg, roff), node_at.get(linear(a[2], a[1]), -1), a[0] & 0xFF])
        return 0
    r.on['handler'] = handler
    r.on['recalc'] = lambda a: r.log.append(['recalc', a[0] & 0xFF, who(a[2], a[1])])
    r.on['line'] = lambda a: r.log.append(['line', a[0] & 0xFF, a[1] & 0xFF, who(a[5], a[4])])

    # ---- cured tpov_00db:14b7 ----
    pool = [0x24, 0x0E, 0x0C, 0x26, 0x19, 0x05, 0x31]
    cured = []
    for _ in range(300):
        nodes = [(rng.choice(pool), rng.randrange(2)) for _ in range(rng.randrange(5))]
        target = rng.choice(pool)
        ptrs = e.place([bytes(0x199)], current=0)
        recs_lin[:] = [e.rec_lin(0)]
        addrs = r.link(recs_lin[0], nodes)
        node_at.clear()
        node_at.update({a: (0 << 8) | k for k, a in enumerate(addrs)})
        r.log = []
        res = e.run(UDB + 0x14B7, args=[ptrs[0][0], ptrs[0][1], target], limit=2_000_000)
        cured.append(dict(nodes=nodes, id=target, al=res['ax'] & 0xFF, log=r.log, after=r.ids(recs_lin[0])))

    # ---- trigger tpov_00db:0352 ----
    trial = {}

    def slot(a):
        return who(a[1], a[0]) + 1
    # tpov_0116 getters: x, y, the carrier's slot; tpov_0111:08d8 the area list
    u0116, u0111 = U116, U111
    r.trap(u0116 + 0x0BCB, 'x')
    r.trap(u0116 + 0x0BF3, 'y')
    r.trap(u0116 + 0x0C1B, 'cslot')
    r.trap(u0116 + 0x0C43, 'slot')
    r.trap(u0111 + 0x08D8, 'area')
    r.on['x'] = lambda a: 10 * slot(a) + 1
    r.on['y'] = lambda a: 10 * slot(a) + 2
    r.on['cslot'] = slot
    r.on['slot'] = slot

    def area(a):
        # (6a2e, 6a30, carrier slot, 0xff, range, y, x) as the program pushes them, read back to front
        carrier = (a[-5] & 0xFF) - 1 if len(a) >= 5 else -1
        rangeb = a[-3] & 0xFF if len(a) >= 3 else -1
        ins = trial['inrange'][carrier] if 0 <= carrier < len(trial['inrange']) else 0
        others = [k + 1 for k in range(len(recs_lin)) if k != trial['c']] + [0x77]
        lst = rng.sample(others, min(len(others), rng.randrange(0, 3)))
        if ins:
            lst.insert(rng.randrange(len(lst) + 1), trial['c'] + 1)
        e.wb(e.ds(0x6A32), bytes([len(lst)]))
        for k, s in enumerate(lst):
            e.wb(e.ds(0x6A30 + 3 * (k + 1)), bytes([s, 0, 0]))
        r.log.append(['area', carrier, rangeb, ins])
        return 0
    r.on['area'] = area

    tpool = [0x15, 0x2D, 0x2E, 0x31, 0x05, 0x24, 0x40]
    trig = []

    def run_trigger(recnodes, c, target, combat, inrange):
        recs = [bytes(0x199) for _ in recnodes]
        e.place(recs, current=c)
        recs_lin[:] = [e.rec_lin(k) for k in range(len(recs))]
        node_at.clear()
        for k, nodes in enumerate(recnodes):
            for j, a in enumerate(r.link(recs_lin[k], nodes)):
                node_at[a] = (k << 8) | j
        trial.update(c=c, inrange=inrange)
        e.wb(e.ds(0x4B49), bytes([5 if combat else rng.choice([0, 1, 4, 6])]))
        var = e.alloc(4)
        cseg, coff = e.ptrs[c]
        e.wb(linear(*var), struct.pack('<HH', coff, cseg))
        r.log = []
        e.run(UDB + 0x0352, args=[var[0], var[1], target], limit=2_000_000)
        return r.log

    for _ in range(800):
        n = rng.randrange(1, 5)
        recnodes = [[(rng.choice(tpool), 0) for _ in range(rng.randrange(3))] for _ in range(n)]
        c = rng.randrange(n)
        target = rng.choice(tpool + [0x15, 0x2D, 0x2E, 0x31] * 2)
        combat = rng.randrange(3) != 0
        inrange = [rng.randrange(2) for _ in range(n)]
        log = run_trigger(recnodes, c, target, combat, inrange)
        trig.append(dict(nodes=recnodes, c=c, id=target, combat=int(combat), inrange=inrange, log=log))
    sweep = []
    for i in range(256):
        log = run_trigger([[], [(i, 0)]], 0, i, False, [0, 0])
        sweep.append([i, int(any(x[0] == 'handler' for x in log))])

    # ---- attack tpov_00db:1062 ----
    r.trap(UDB + 0x1408, 'uninvis')
    r.trap(UDB + 0x057C, 'class')
    r.on['uninvis'] = lambda a: r.log.append(['uninvis', who(a[1], a[0])])
    act = {}

    def klass(a):
        # (var off, var seg, class) read from the top of the stack: the var holds the record pointer
        roff, rseg = struct.unpack('<HH', e.rb(linear(a[1], a[0]), 4))
        v = act['moves'].pop(0) if act['moves'] else None
        if v is not None:
            e.wb(e.ds(0x6B3B), bytes([v & 0xFF]))
        r.log.append(['class', who(rseg, roff), a[2] & 0xFF, -1 if v is None else v & 0xFF])
        return 0
    r.on['class'] = klass
    attack = []
    area_seg, area_off = e.alloc(0x800)
    e.set_dsptr(AREA, (area_seg, area_off))
    for k in range(600):
        a = bytearray(0x199)
        d = bytearray(0x199)
        a[0x18A] = rng.choice([0, 0, 1, 0x80])
        a[0x18C] = rng.choice([0, 1, 5, 10, 15, 20, 30, 0x7F, 0x80, 0xF0, 0xFF])
        defense = rng.choice([0, 1, 5, 10, 15, 20, 25, 30, 40, 0x7F, 0x80, 0xFF])
        w0 = rng.choice([0, 1, 2, 0xFF, 0xFE, 0xF9, 0x7F, 0x80, 0x1234, 0xFF05])
        w2 = rng.choice([0, 1, 3, 0xFF, 0xFA, 0x7F, 0x80, 0x55FB, 0x0102])
        e.wb(linear(area_seg, area_off) + 0x6E0, struct.pack('<HH', w0, w2))
        seed = rng.randrange(1 << 32)
        e.set_randseed(seed)
        moves = []
        if rng.randrange(3) == 0:
            moves = [rng.choice([None, 0, 1, 2, 19, 20, 0x64, 0x7F, 0x80, 0xFB, 0xFF, 0x70]) for _ in range(2)]
        act['moves'] = list(moves)
        ptrs = e.place([bytes(a), bytes(d)], current=0)
        recs_lin[:] = [e.rec_lin(0), e.rec_lin(1)]
        r.log = []
        e.wb(e.ds(0x6B3B), b'\xEE')
        res = e.run(UDB + 0x1062, args=[ptrs[0][0], ptrs[0][1], ptrs[1][0], ptrs[1][1], defense], limit=2_000_000)
        attack.append(dict(hostile=a[0x18A], thac0=a[0x18C], defense=defense, w0=w0, w2=w2, seed=seed,
                           moves=[-1 if m is None else m for m in moves], al=res['ax'] & 0xFF,
                           roll=e.rb(e.ds(0x6B3B))[0], seedAfter=res['seed'], log=r.log))

    # ---- poison tpov_0065:0725 ----
    rng = random.Random(2232)
    r.trap(U116 + 0x0E08, 'leavemap')
    r.trap(UE6 + 0x196A, 'redraw')
    r.trap(UE6 + 0x07BA, 'panel')
    e.trap_start(0, 0x5D5B, lambda em: em.pop_ret(0))
    r.on['leavemap'] = lambda a: r.log.append(['leavemap', who(a[1], a[0])])
    poison = []
    ppool = [0x37, 0x37, 0x37, 0x0F, 0x0F, 0x16, 0x24, 0x0E, 0x19]
    for _ in range(240):
        nodes = [(rng.choice(ppool), 0) for _ in range(rng.randrange(6))]
        rec = bytearray(0x199)
        status = rng.choice([0, 0, 0, 0, 1, 4, 5, 6, 7, 8])
        rec[0x188], rec[0x189], rec[0x197] = status, rng.randrange(2), rng.randrange(1, 100)
        ptrs = e.place([bytes(rec)], current=0)
        recs_lin[:] = [e.rec_lin(0)]
        addrs = r.link(recs_lin[0], nodes)
        node_at.clear()
        node_at.update({a: k for k, a in enumerate(addrs)})
        combat = rng.randrange(2)
        e.wb(e.ds(0x4B49), bytes([5 if combat else 1]))
        cell, node = e.alloc(4), e.alloc(16)
        e.wb(linear(*cell), struct.pack('<HH', ptrs[0][1], ptrs[0][0]))
        act['moves'] = []
        r.log = []
        e.run(U65 + 0x0725, args=[cell[0], cell[1], node[0], node[1], 1], limit=2_000_000)
        after = e.rb(recs_lin[0], 0x199)
        poison.append(dict(nodes=nodes, rec=[status, rec[0x189], rec[0x197]], combat=combat, log=r.log,
                           out=[after[0x188], after[0x189], after[0x197]], after=r.ids(recs_lin[0])))

    with open(out, 'w') as f:
        json.dump(dict(source='cok_effect_rows_oracle.py', dice=dice, cured=cured, trigger=trig, sweep=sweep,
                       attack=attack, poison=poison), f, separators=(',', ':'))
    print(len(dice), 'dice', len(cured), 'cured', len(trig), 'trigger', len(attack), 'attack', len(poison), 'poison')


if __name__ == '__main__':
    main()
