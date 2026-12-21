#!/usr/bin/env python3
"""Champions of Krynn v1.2: the small record routines of tpov_00e6 that write a record (or answer from its effect
list), run by the program itself (por_emu.py, unicorn) on made-up 409-byte records, for CokRecordWritesProgramTests
(docs/re/cok-rules.md "Record helpers"):

  tpov_00e6:161b (OVR 0x37BC1) (rec, spell): the first of the 58 memorised slots rec 0x1E.. equal to spell := 0
  tpov_00e6:2447 (OVR 0x389ED) (rec, id, var p): walk the effect list (head rec 0xE3, next +5) for byte 0 = id;
                               AL = found, p = the node (nil when absent)
  tpov_00e6:24d7 (OVR 0x38A7D) (rec, damage): what a hit does to HP rec 0x197 and status 0x188 (in play 0x189, the
                               side 0x18A, the team count DS:6B2C[side] and the combat record rec 0x183 +3 / +0x0E in
                               game mode DS:4B49 = 5); a side byte other than 0 / 1 decrements DS:6B2C + (signed)
                               side, outside the two counts (checked here; the counts stay)
  tpov_00e6:2964 (OVR 0x38F0A) (rec): the actions end: combat record +3, +0, +7, +6 := 0; AL = 1
  tpov_004e:20a6 (OVR 0xAAE7) (damage, rec): ECL DAMAGE's notice: status 6 returns at once; else the line "  " +
                               name + " dies. " (HP + 10 below the damage word) or " is hit FOR " n " points of
                               Damage.", the press-enter prompt first when the row DS:6135 is past 22 (row := 17),
                               then the hit above on the damage's low byte (the print 0521:04AC, prompt 0521:096C,
                               clears 0521:0B60 and redraw 00E6:002A are trapped; the line and flag are read there)

Usage: python3 -P -E cok_record_writes_oracle.py GAMEDIR OUT.json [N]   (needs unicorn 2.x; inputs are untrusted data)

Out per case: the inputs (record, combat record, spell, effect ids, id, damage, mode, team counts) and each routine's
result (bytes it wrote). Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC, NODE, EFFECT = 0x199, 0x16, 9
REMOVE, FIND, HIT, END = 0x37BC1, 0x389ED, 0x38A7D, 0x38F0A
MODE, TEAMS = 0x4B49, 0x6B2C
NOTICE, ROW, COL = 0xAAE7, 0x6135, 0x6134


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def main():
    gamedir, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    with open(find(gamedir, 'START.EXE'), 'rb') as f:
        exe = f.read()
    with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
        ovr = f.read()
    e = Emu(exe, ovr)
    rng = random.Random(0xC0C9)
    nrng = random.Random(0x20A6)   # the notice's own draws, so the earlier cases stay as they were
    seen = {}

    def printed(em):
        off, seg, flag = em.arg(0), em.arg(2), em.arg(4)
        n = em.rb(seg * 16 + off, 1)[0]
        seen['text'] = bytes(em.rb(seg * 16 + off + 1, n)).decode('latin-1')
        seen['clear'] = flag
        em.pop_ret(18)

    def prompt(em):
        seen['prompt'] = True
        em.pop_ret(8)

    e.trap_start(0, 0x521 * 16 + 0x4AC, printed)
    e.trap_start(0, 0x521 * 16 + 0x96C, prompt)
    e.trap_start(0, 0x521 * 16 + 0xB60, Emu.ret(8))
    e.trap_start(0, 0xE6 * 16 + 0x2A, Emu.ret(4))
    cases = []
    for _ in range(count):
        e.reset_heap()
        rec = bytearray(rng.randrange(256) for _ in range(REC))
        spells = [rng.randrange(1, 0x40) for _ in range(4)]
        for k in range(58):
            rec[0x1E + k] = rng.choice([0, 0, rng.choice(spells), rng.choice(spells) | 0x80, rng.randrange(256)])
        spell = rng.choice(spells + [rng.randrange(256)])
        rec[0x188] = rng.choice([0, 0, 0, 1, 1, rng.randrange(0, 8), rng.randrange(256)])
        rec[0x197] = rng.choice([rng.randrange(0, 20), rng.randrange(0, 60), rng.randrange(256), 0])
        # the side byte: 0 / 1 in every CoK record (MON*CHA: 80 at 1, 8 at 0; party 0); other values are the
        # program's out-of-array decrement of DS:6B2C + (signed) side (original-bugs.md, s222), kept off the counts
        rec[0x18A] = rng.choice([0, 1, 0, 1, rng.randrange(2, 256)])
        damage = rng.choice([0, rng.randrange(0, 12), rng.randrange(0, 40), rec[0x197], rec[0x197] + rng.randrange(0, 12),
                             rng.randrange(256)]) & 0xFF
        mode = rng.choice([5, 5, 4, rng.randrange(8)])
        teams = [rng.randrange(1, 20), rng.randrange(1, 20)]
        node = bytearray(rng.randrange(256) for _ in range(NODE))
        ids = [rng.choice([rng.randrange(256), rng.randrange(0x60, 0x70)]) for _ in range(rng.randrange(0, 6))]
        want = rng.choice(ids + [rng.randrange(0x60, 0x70)]) if ids and rng.random() < 0.7 else rng.randrange(256)
        # the effect list, nodes allocated in order and linked through +5 (nil at the end)
        ptrs = []
        for i in ids:
            body = bytearray(rng.randrange(256) for _ in range(EFFECT))
            body[0] = i
            seg, off = e.alloc(EFFECT)
            e.wb(seg * 16 + off, body)
            ptrs.append((seg, off))
        for k, (seg, off) in enumerate(ptrs):
            nxt = ptrs[k + 1] if k + 1 < len(ptrs) else (0, 0)
            e.wb(seg * 16 + off + 5, struct.pack('<HH', nxt[1], nxt[0]))
        head = ptrs[0] if ptrs else (0, 0)
        rec[0xE3:0xE7] = struct.pack('<HH', head[1], head[0])
        nseg, noff = e.alloc(NODE)
        e.wb(nseg * 16 + noff, node)
        rec[0x183:0x187] = struct.pack('<HH', noff, nseg)
        rseg, roff = e.alloc(REC)
        pseg, poff = e.alloc(4)

        def load():
            e.wb(rseg * 16 + roff, rec)
            e.wb(nseg * 16 + noff, node)
            e.set_dsb(MODE, mode)
            e.set_dsb(TEAMS, teams[0])
            e.set_dsb(TEAMS + 1, teams[1])

        case = {'record': bytes(rec).hex(), 'node': bytes(node).hex(), 'spell': spell, 'ids': ids, 'id': want,
                'damage': damage, 'mode': mode, 'teams': teams}
        load()
        e.call(REMOVE, [rseg, roff, spell])
        case['removeSlots'] = bytes(e.rb(rseg * 16 + roff + 0x1E, 58)).hex()
        load()
        e.wb(pseg * 16 + poff, b'\xaa\xaa\xaa\xaa')
        ax, _ = e.call(FIND, [rseg, roff, want, pseg, poff])
        poff2, pseg2 = struct.unpack('<HH', bytes(e.rb(pseg * 16 + poff, 4)))
        case['found'] = ax & 0xFF
        case['foundIndex'] = ptrs.index((pseg2, poff2)) if (pseg2, poff2) in ptrs else -1
        load()
        side = rec[0x18A] - 256 if rec[0x18A] >= 0x80 else rec[0x18A]
        stray = TEAMS + side
        stray_before = e.dsb(stray)
        e.call(HIT, [rseg, roff, damage])
        r2 = e.rb(rseg * 16 + roff, REC)
        changed = [k for k in range(REC) if r2[k] != rec[k]]
        if any(k not in (0x188, 0x189, 0x197) for k in changed):
            raise RuntimeError('the hit wrote record bytes %s' % changed)
        case['hit'] = {'status': r2[0x188], 'inPlay': r2[0x189], 'hp': r2[0x197],
                       'node': bytes(e.rb(nseg * 16 + noff, NODE)).hex(), 'teams': [e.dsb(TEAMS), e.dsb(TEAMS + 1)]}
        if side not in (0, 1) and mode == 5 and r2[0x188] not in (0, 1) and e.dsb(stray) != (stray_before - 1) & 0xFF:
            raise RuntimeError('side %d: DS:%04X not decremented' % (side, stray))
        load()
        ax, _ = e.call(END, [rseg, roff])
        case['end'] = {'al': ax & 0xFF, 'node': bytes(e.rb(nseg * 16 + noff, NODE)).hex()}
        if e.rb(rseg * 16 + roff, REC) != rec:
            raise RuntimeError('the end of actions wrote the record')
        # the notice: a readable name, a damage word (high byte too, which only the dies test reads), a text row
        name = ''.join(nrng.choice('ABCDEFGHIJKLMNOPQRSTUVWXYZ') for _ in range(nrng.randrange(1, 16)))
        nrec = bytearray(rec)
        nrec[0] = len(name)
        nrec[1:1 + len(name)] = name.encode()
        word = damage | (nrng.choice([0, 0, 0, 1, nrng.randrange(256)]) << 8)
        row = nrng.choice([nrng.randrange(17, 23), 22, 23, nrng.randrange(0, 0x30)])
        load()
        e.wb(rseg * 16 + roff, nrec)
        e.set_dsb(ROW, row)
        e.set_dsb(COL, 0)
        seen.clear()
        e.call(NOTICE, [word, rseg, roff])
        r3 = e.rb(rseg * 16 + roff, REC)
        case['notice'] = {'name': name, 'damage': word, 'row': row, 'text': seen.get('text'),
                          'clear': seen.get('clear'), 'prompt': seen.get('prompt', False),
                          'rowAfter': e.dsb(ROW), 'colAfter': e.dsb(COL),
                          'status': r3[0x188], 'inPlay': r3[0x189], 'hp': r3[0x197]}
        cases.append(case)
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump({'program': 'CoK v1.2 GAME.OVR',
                   'routines': {'remove': hex(REMOVE), 'find': hex(FIND), 'hit': hex(HIT), 'end': hex(END),
                                'notice': hex(NOTICE)},
                   'cases': cases}, f, indent=0)
    print(len(cases), 'cases')


if __name__ == '__main__':
    main()
