#!/usr/bin/env python3
"""Handler 84's range word under emulation (s68; docs/re/s68-lane-D.md section 1, spells-effects.md "Handlers 40, 84,
88, 90, 97 under emulation").

Usage: python3 -I por_gaze_residue_probe.py GAMEDIR        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

The AI turn 0xABCF run whole as in por_aiturn_oracle.py's turn cases, with the first creature carrying effect 0x54
(handler 84, the charm gaze; optionally 0x7E as the vampires do) and 70 % of the others one class-1 effect. The stack
is filled with 0xEE (por_emu); at the handler's entry the word at its [bp-2] is read, and every write to that cell is
hooked. Prints per variant the values seen and how many gazes charmed. The unicorn stack sits 0xC130 above DOSBox-X's:
0xFF88 here is DOSBox-X's 0x3E58. No game data is stored in this file.
"""
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_aiturn_oracle import AiTurnOracle, turn_setup  # noqa: E402
import por_spell_oracle as so  # noqa: E402,F401
from por_round_oracle import weapon_types, item, effect, FLOOR, ARROWS, BOLTS  # noqa: E402,F401


def probe_cases(o, rnd, n, variant):
    """0xABCF(creature) whole on a combat map: the item use 0x22AC4 and the casts 0x14C0F / 0x27C38 trapped and logged
    (the cast's done scripted); MakeAttack 0x1407F, the moves, morale, turn undead and the rest run."""
    e = o.e
    kinds = weapon_types(o.base)
    pool = [t for v in kinds.values() for t in v]
    spells = [s for s in range(1, 68) if e.rb(e.ds(0x31FA) + 16 * s + 11, 1)[0] != 0]
    out = []
    o.map_mode = True
    o.real_remove = True
    for i in range(n):
        k = rnd.randint(2, 8)
        side = rnd.choice([1, 1, 0])
        undead = rnd.random() < 0.15  # a cleric against undead (row 0x76), for 0xADC3
        cs = []
        for j in range(k):
            r = bytearray(so.creature(rnd))
            r[0x10D], r[0x10C] = 1, 0
            if j > 0 and rnd.random() < 0.1:
                r[0x10D], r[0x10C] = 0, rnd.choice([3, 4, 5, 6])
            r[0x10E] = side if j == 0 else (side if rnd.random() < 0.3 else 1 - side)
            r[0x10F] = 1 if j == 0 else rnd.randrange(2)
            r[0x6C] = 1
            r[0x11] = rnd.choice([3, 5, 6, 12])
            r[0x2F] = rnd.choice([0, 0, 1, 2, 3, 5])
            r[0xB0] = 0xFF
            r[0xA3], r[0xA5], r[0xA7] = rnd.choice([1, 1, 2]), rnd.choice([2, 4, 6, 8]), rnd.choice([0, 0, 1])
            r[0x11C] = rnd.choice([6, 9, 12, 12, 3])
            r[0x84] = rnd.choice([0, 0, 0x80, 0x80 + rnd.randrange(60)])
            r[0x13] = rnd.randrange(3, 19)
            r[0x17:0x2C] = bytes(21)
            if j == 0 and rnd.random() < 0.15:
                for m in rnd.sample(range(21), rnd.randint(1, 3)):
                    r[0x17 + m] = rnd.choice(spells)
            if undead:
                if j == 0:
                    r[0x96] = rnd.randint(1, 9)
                elif rnd.random() < 0.6:
                    r[0x76] = rnd.randint(1, 10)  # PoR rows are 1-10
            if j == 0 and rnd.random() < 0.05:
                r[0x10D], r[0x10C] = 0, rnd.choice([3, 4, 5])
            items = []
            if j == 0 and rnd.random() < 0.12:  # an item with a spell, for the item use 0xAFA4
                b = bytearray.fromhex(item(rnd.randrange(1, 0x60), rnd.random() < 0.7))
                b[0x3D] = rnd.choice(spells + [0x39, 0x50])
                b[0x3E] = rnd.choice([0, 1, 1, 0x80])
                b[0x39] = rnd.choice([1, 5])
                items.append(b.hex())
            if rnd.random() < 0.8:
                t = rnd.choice(pool)
                items.append(item(t, rnd.random() < 0.7, rnd.choice([1, 1, 5, 20])))
                fl = o.base[16 * t + 14]
                if fl & 8 and rnd.random() < 0.8:
                    items.append(item(ARROWS if fl & 1 else BOLTS, rnd.random() < 0.8, rnd.choice([1, 5, 20])))
            effects = []
            if j == 0:
                effects.append(effect(0x54))
                if variant['gazer7e']:
                    effects.append(effect(0x7E))
            elif variant['target1'] and rnd.random() < 0.7:
                effects.append(effect(variant['target1']))
            cs.append({'record': r.hex(), 'effects': effects, 'items': items})
        ptrs = o.build(cs)
        o.ptrs = ptrs
        for p in ptrs:
            o.set_equipment(p)
        dense = rnd.choice([0.05, 0.08, 0.3, 0.5])
        cells = bytearray(FLOOR if rnd.random() > dense else rnd.choice([1, 5, 26, 29]) for _ in range(1250))
        taken = set()
        cx, cy = rnd.randrange(6, 43), rnd.randrange(5, 19)
        places = [(cx, cy, 1)]
        taken.add((cx, cy))
        for j in range(1, k):
            spread = rnd.choice([1, 2, 3, 6])
            while True:
                x, y = cx + rnd.randint(-spread, spread), cy + rnd.randint(-spread, spread)
                if (x, y) not in taken and 1 <= x < 49 and 1 <= y < 24:
                    taken.add((x, y))
                    break
            places.append((x, y, 1))
        for x, y, _s in places:
            cells[y * 50 + x] = FLOOR
        o.setup_map({'cells': cells.hex(), 'places': places}, ptrs)
        e.set_dsb(0x49F3, 5)
        o.fresh_zone1(0, rnd.choice([0, 0, 1]))
        facing = rnd.randrange(8)
        e.set_dsb(0x6AAF, facing)
        combats, others = [], []
        for j, p in enumerate(ptrs):
            cb = bytearray(0x16)
            cb[1], cb[2] = 1, 1
            cb[3] = rnd.randrange(1, 13)
            cb[4] = rnd.choice([1, 2])
            cb[5] = rnd.randrange(0, 3)
            cb[6] = rnd.choice([0, 2, 6, 12, 12, 24])
            cb[9] = rnd.randrange(8)
            if j == 0:
                cb[0x10] = 1 if rnd.random() < 0.08 else 0
                cb[0x11] = rnd.randrange(2)
                cb[0x15] = rnd.randrange(7)
                if rnd.random() < 0.05:
                    cb[0] = rnd.choice(spells)  # a spell begun earlier
            oi = None
            if rnd.random() < 0.35:
                oi = rnd.randrange(k)
            if oi is not None:
                cb[0x0A:0x0E] = struct.pack('<HH', ptrs[oi][1], ptrs[oi][0])
            others.append(oi)
            e.wb(o.combat(p), cb)
            combats.append(cb.hex())
        enemies = sum(1 for c in cs if bytes.fromhex(c['record'])[0x10E] != side and bytes.fromhex(c['record'])[0x10D])
        e.set_dsb(0x6814, enemies if side == 1 else k - enemies)
        e.set_dsb(0x6815, enemies if side == 0 else k - enemies)
        e.set_dsb(0x6E2F, rnd.choice([0, 50, 100, 30]))
        e.set_dsb(0x6E30, rnd.randrange(2))
        e.set_dsptr(0x5D92, ptrs[0])
        e.set_dsb(0x681F, 0)
        e.set_dsb(0x6DBF, 0)
        o.script = {'done': rnd.randrange(2)}
        seed = rnd.getrandbits(32)
        e.set_randseed(seed)
        o.log = []
        o.handlers = []
        o.hits = []
        o.wlog = []
        cs_in = [o.read_creature(p) for p in ptrs]
        cells_in = {'teams': [e.dsb(0x6814), e.dsb(0x6815)], 'hpPercent': e.dsb(0x6E2F), 'quick': e.dsb(0x6E30)}
        e.call(0xABCF, [*ptrs[0]])
        slots = []
        for kk in range(1, k + 1):
            b = e.rb(e.ds(0x5F27 + 4 * kk), 4)
            slots.append(list(b))

        def oth(p):
            off, sg = struct.unpack('<HH', e.rb(o.combat(p) + 0x0A, 4))
            return o.index((sg, off)) if (sg, off) != (0, 0) else None
        out.append({'wlog': list(o.wlog), 'hits': o.hits, 'variant': dict(variant), 'creatures': cs_in, 'cells': cells.hex(), 'places': places, 'combat': combats, 'others': others,
                    'facing': facing, **cells_in, 'teamsAfter': [e.dsb(0x6814), e.dsb(0x6815)], 'partyMove': e.rb(o.lin(o.zone1_ptr()) + 0x6E4, 1)[0],
                    'scripted': o.script['done'], 'seed': seed, 'log': o.log,
                    'handlers': [[hid, o.index(c)] for hid, c, rec, rm in o.handlers],
                    'after': [o.read_creature(p) for p in ptrs], 'afterCombat': [o.read_combat(p) for p in ptrs],
                    'othersAfter': [oth(p) for p in ptrs], 'slots': slots, 'seedAfter': e.randseed()})
    return out



def main():
    o = AiTurnOracle(sys.argv[1])
    turn_setup(o)
    e = o.e
    def h84b(em):
        from unicorn.x86_const import UC_X86_REG_SP, UC_X86_REG_SS
        uc = em.uc
        ss = uc.reg_read(UC_X86_REG_SS); sp = uc.reg_read(UC_X86_REG_SP)
        w = struct.unpack('<H', em.rb(ss*16 + ((sp-4) & 0xFFFF), 2))[0]
        o.hits.append([sp, w, [h[0] for h in o.handlers]])
    e.trap_ovr(0x10AD2, h84b)
    from unicorn import UC_HOOK_MEM_WRITE
    from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_IP
    o.wlog = []
    def mw(uc, access, address, size, value, user):
        o.wlog.append((uc.reg_read(UC_X86_REG_CS)*16+uc.reg_read(UC_X86_REG_IP), address, size, value))
        if len(o.wlog) > 50: del o.wlog[:25]
    cell = 0x2000*16 + 0xFE92
    e.uc.hook_add(UC_HOOK_MEM_WRITE, mw, begin=cell-1, end=cell+1)
    res = {}
    seen = set()
    for name, var in [('plain', {'gazer7e': 0, 'target1': 0}), ('g7e', {'gazer7e': 1, 'target1': 0}),
                      ('g7e_t19', {'gazer7e': 1, 'target1': 0x19}), ('g7e_t25', {'gazer7e': 1, 'target1': 0x25}), ('g7e_t3f', {'gazer7e': 1, 'target1': 0x3F}), ('g7e_t47', {'gazer7e': 1, 'target1': 0x47})]:
        rnd = random.Random(7)
        cs = probe_cases(o, rnd, 150, var)
        hits = [(c['hits']) for c in cs if c['hits']]
        vals = {}
        ch = {}
        for c in cs:
            if not c['hits']: continue
            w = c['hits'][0][1]
            before = sum(1 for cr in c['creatures'] for ef in cr['effects'] if ef[:2] == '0b')
            after = sum(1 for cr in c['after'] for ef in cr['effects'] if ef[:2] == '0b')
            k = '%04X' % w
            ch.setdefault(k, [0, 0])
            ch[k][0] += 1
            ch[k][1] += after > before
        print('   charm given', ch)
        for hl in hits:
            for sp, w, hs in hl:
                vals['%04X sp=%04X' % (w, sp)] = vals.get('%04X sp=%04X' % (w, sp), 0) + 1
        for c in cs:
            for sp, w, hs in c['hits']:
                if name not in seen: seen.add(name); print('  last writes', [(hex(a),hex(b),z,hex(v)) for a,b,z,v in c['wlog'][-6:]])
                if w not in (0, 0xFF88): print('  odd', hex(w), 'handlers before', hs, 'log', c['log'][:6], 'k', len(c['creatures']))
        print(name, 'cases', len(cs), 'with gaze', len(hits), vals)

if __name__ == '__main__':
    main()
