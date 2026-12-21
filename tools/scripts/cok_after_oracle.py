#!/usr/bin/env python3
"""Champions of Krynn v1.2 after-combat oracle (lane F, s220): two routines of the after-combat unit tpov_0047 run
under unicorn (cok_oracle.CokEmu) on random lists (AfterCombat.Cok.cs, docs/re/cok-combat.md section 7).

- ``--share``: the share tpov_0047:0037 (GAME.OVR 0x6335; Curse tpov_0045:0037, AfterCombat.ShareCok). The item
  namer tpov_00e6:0488 (retf 0x10) and System GetMem / FreeMem (START 0000:a69f / a6b4) are trapped. Random records (status, side, combat record +0x13, coins, experience
  fields, 0-3 items), a pool, an old treasure list with or without the last thrown item (DS:60A2), $7EE3, $7F3E,
  DS:883F (out of play) and sometimes a duel (DS:883E). Output: the share (the longint it writes), the pool after,
  DS:43C4 (a hostile found) and the treasure list's length after.
- ``--award``: the award tpov_0047:0379 (GAME.OVR 0x6677; SotSB tpov_0072:032b, AfterCombat.AwardSotsb). Random
  records (class, abilities, in play, status) and $4CF5. Output: every record's experience dword (+0x116) after.

- ``--summary`` (lane F2, s221): the summary tpov_0047:0b23 (GAME.OVR 0x6E21; Curse tpov_0045:0abc,
  AfterCombat.CokSummary). The text line root 0521:0353 (each line's row and text logged), the menu 00fd:002a
  (answered 0) and FreeMem are trapped; System's string copy, concat and Str run. Random DS:43C4 (a hostile found),
  DS:43C5 (fled), DS:883E (duel), DS:8844 (won), $6DE6 (view +0x5CC), $4CF5 (globals +0x3EA), a treasure list and
  a pool. Output: the lines, $6DC7 (view +0x58E) after, the treasure list head and the pool after.

Usage: python3 -P -E cok_after_oracle.py --share|--award|--summary OUT.json [GAMEDIR]
Nothing from the game is stored: records and items are random bytes, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu, REC  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

SHARE = 0x6335        # tpov_0047:0037, retf 4
AWARD = 0x6677        # tpov_0047:0379, retf 4
NAMER = 0x36A2E       # tpov_00e6:0488, retf 0x10
VIEW, GLOBALS = 0x4B2C, 0x4B28   # far pointers to the $7C00 view and the $4B00 globals
POOL, TREASURE, THROWN, DUEL, OUT, FOUND = 0x6B0C, 0x6B28, 0x60A2, 0x883E, 0x883F, 0x43C4
STATUS, IN_PLAY, HOSTILE, COMBAT, ITEMS, EXP = 0x188, 0x189, 0x18A, 0x183, 0x143, 0x116


def blocks(e):
    vseg, voff = e.alloc(0x800)
    e.wb(vseg * 16 + voff, bytes(0x800))
    e.set_dsptr(VIEW, (vseg, voff))
    gseg, goff = e.alloc(0x800)
    e.wb(gseg * 16 + goff, bytes(0x800))
    e.set_dsptr(GLOBALS, (gseg, goff))
    return vseg * 16 + voff, gseg * 16 + goff


def chain(e, items):
    """Item nodes (0x3F bytes, next far pointer +0x2A) in order; returns the head (seg, off)."""
    ptrs = [e.alloc(0x3F) for _ in items]
    for i, it in enumerate(items):
        nxt = ptrs[i + 1] if i + 1 < len(items) else (0, 0)
        b = bytearray(it)
        b[0x2A:0x2E] = struct.pack('<HH', nxt[1], nxt[0])
        e.wb(ptrs[i][0] * 16 + ptrs[i][1], bytes(b))
    return (ptrs[0] if ptrs else (0, 0)), ptrs


def item(rng):
    b = bytearray(rng.randrange(256) for _ in range(0x3F))
    b[0x32] = rng.choice([0, 0, 1, 2, 3, 5, 0x81, 0xFE])
    return b


def getmem(e):
    seg, off = e.alloc(e.arg(0))
    e.uc.reg_write(UC_X86_REG_DX, seg)
    e.pop_ret(2, off)


def share(out, game):
    e = CokEmu(game)
    rng = random.Random(2200037)
    e.trap_ovr(NAMER, lambda em: em.pop_ret(0x10, 0))
    e.trap_start(0, 0xA69F, getmem)    # System GetMem (int 0x21 otherwise): a block from the private arena
    e.trap_start(0, 0xA6B4, lambda em: em.pop_ret(6))   # System FreeMem: kept (the arena is reset per case)
    cases = []
    for t in range(600):
        n = rng.randint(1, 6)
        recs, nps, lists = [], [], []
        for i in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            r[STATUS] = rng.choice([0, 0, 1, 2, 3, 4, 5, 6, 7, 8])
            r[HOSTILE] = rng.choice([0, 1, 1, 2])
            r[IN_PLAY] = rng.choice([0, 1])
            for k in range(7):
                r[0xEB + 2 * k:0xED + 2 * k] = struct.pack('<H', rng.choice([0, 0, rng.randrange(0x10000), rng.randrange(50)]))
            recs.append(r)
            nps.append(rng.choice([0, 1]))
            lists.append([item(rng) for _ in range(rng.choice([0, 0, 1, 2, 3]))])
        e.place([bytes(r) for r in recs], current=0)
        view, glob = blocks(e)
        for i in range(n):
            cs, co = e.alloc(0x20)
            comb = bytearray(rng.randrange(256) for _ in range(0x20))
            comb[0x13] = nps[i]
            e.wb(cs * 16 + co, bytes(comb))
            head, _ = chain(e, lists[i])
            lin = e.rec_lin(i)
            e.wb(lin + COMBAT, struct.pack('<HH', co, cs))
            e.wb(lin + ITEMS, struct.pack('<HH', head[1], head[0]))
        e.placed = [e.rb(e.rec_lin(i), REC) for i in range(n)]
        old = [item(rng) for _ in range(rng.choice([0, 0, 1, 2]))]
        ohead, optrs = chain(e, old)
        e.set_dsptr(TREASURE, ohead)
        thrown = rng.choice([-1] + list(range(len(old)))) if old else -1
        e.set_dsptr(THROWN, optrs[thrown] if thrown >= 0 else (0, 0))
        pool = [rng.choice([0, 0, rng.randrange(1000), rng.randrange(1 << 31)]) for _ in range(7)]
        e.wb(e.ds(POOL), struct.pack('<7I', *pool))
        no_items = rng.choice([0, 0, 1])
        e.wb(view + 0x5C6, struct.pack('<H', no_items))
        size = rng.randint(1, 8)
        e.wb(view + 0x67C, struct.pack('<H', size))
        notin = rng.randint(0, size - 1)
        e.set_dsb(OUT, notin)
        duel = 1 if rng.random() < 0.08 else 0
        e.set_dsb(DUEL, duel)
        e.set_dsb(FOUND, 0)
        rs, ro = e.alloc(4)
        e.wb(rs * 16 + ro, bytes(4))
        e.call(SHARE, [rs, ro])
        res = struct.unpack('<i', e.rb(rs * 16 + ro, 4))[0]
        after = list(struct.unpack('<7I', e.rb(e.ds(POOL), 28)))
        cnt, p = 0, (e.dsw(TREASURE + 2), e.dsw(TREASURE))
        while p != (0, 0) and cnt < 100:
            cnt += 1
            raw = e.rb(p[0] * 16 + p[1] + 0x2A, 4)
            p = (raw[2] | raw[3] << 8, raw[0] | raw[1] << 8)
        cases.append(dict(records=[bytes(r).hex() for r in recs], notparty=nps,
                          items=[[bytes(x).hex() for x in l] for l in lists], treasure=[bytes(x).hex() for x in old],
                          thrown=thrown, pool=pool, noitems=no_items, size=size, notinplay=notin, duel=duel,
                          share=res, poolafter=after, found=e.dsb(FOUND), count=cnt))
    dump(out, 'tpov_0047:0037', SHARE, cases)


def award(out, game):
    e = CokEmu(game)
    rng = random.Random(2200379)
    cases = []
    for t in range(800):
        n = rng.randint(1, 6)
        recs = []
        for i in range(n):
            r = bytearray(rng.randrange(256) for _ in range(REC))
            r[0x5B] = rng.choice(list(range(0x12)) + [0x80, 0xFF])
            for a in (0x11, 0x13, 0x15, 0x17):
                r[a] = rng.choice([3, 9, 14, 15, 16, 18, 25, 0x90])
            r[STATUS] = rng.choice([0, 0, 1, 3, 6])
            r[IN_PLAY] = rng.choice([0, 1, 1])
            recs.append(r)
        e.place([bytes(r) for r in recs], current=0)
        view, glob = blocks(e)
        noexp = rng.choice([0, 0, 0, 1])
        e.wb(glob + 0x3EA, struct.pack('<H', noexp))
        sh = rng.choice([0, rng.randrange(100), rng.randrange(40000), rng.randrange(1 << 31), -rng.randrange(1000)])
        e.call(AWARD, [(sh >> 16) & 0xFFFF, sh & 0xFFFF])
        exp = [struct.unpack('<I', e.rb(e.rec_lin(i) + EXP, 4))[0] for i in range(n)]
        cases.append(dict(records=[bytes(r).hex() for r in recs], noexp=noexp, share=sh, exp=exp))
    dump(out, 'tpov_0047:0379', AWARD, cases)


SUMMARY = 0x6E21     # tpov_0047:0b23(share longint), retf 4
FLED, WON = 0x43C5, 0x8844
UNIT0 = 0x62FE        # tpov_0047 in GAME.OVR


def summary(out, game):
    e = CokEmu(game)
    rng = random.Random(0x2210B23)
    lines = []
    with open(os.path.join(game or os.environ['GOLDBOX_COK_DIR'], 'GAME.OVR'), 'rb') as f:
        ovr = f.read()

    def text(em):
        # root 0521:0353(1, row, 10, 0, s far): the far pointer is the last argument pushed
        off, seg = em.arg(0), em.arg(2)
        # logged as the constant's offset in the unit (-1 for a built line) and the number a built line ends with
        n = em.rb(seg * 16 + off, 1)[0]
        txt = em.rb(seg * 16 + off, 1 + n)
        at = ovr.find(txt, UNIT0, UNIT0 + 0x1B50)
        digits = txt[1:].split(b' ')[-1]
        lines.append([em.arg(8) & 0xFF, at - UNIT0 if at >= 0 else -1,
                      int(digits) if at < 0 and digits.isdigit() else None])
        em.pop_ret(12)
    e.trap_start(0, 0x521 * 16 + 0x353, text)
    e.trap_start(0, 0xFD * 16 + 0x2A, lambda em: em.pop_ret(22, 0))   # the press-enter menu
    e.trap_start(0, 0xA6B4, lambda em: em.pop_ret(6))                 # System FreeMem: kept
    cases = []
    for t in range(800):
        e.reset_heap()
        view, glob = blocks(e)
        found, fled, duel, won = (rng.choice([0, 1]) for _ in range(4))
        mirror = rng.choice([0, 0, 1, rng.randrange(0x10000)])
        noexp = rng.choice([0, 0, 1, rng.randrange(0x10000)])
        e.set_dsb(FOUND, found)
        e.set_dsb(FLED, fled)
        e.set_dsb(DUEL, duel)
        e.set_dsb(WON, won)
        e.wb(view + 0x5CC, struct.pack('<H', mirror))
        e.wb(view + 0x58E, struct.pack('<H', 7))
        e.wb(glob + 0x3EA, struct.pack('<H', noexp))
        head, _ = chain(e, [item(rng) for _ in range(rng.choice([0, 1, 2]))])
        e.set_dsptr(TREASURE, head)
        pool = [rng.choice([0, rng.randrange(1000)]) for _ in range(7)]
        e.wb(e.ds(POOL), struct.pack('<7I', *pool))
        sh = rng.choice([0, rng.randrange(100), rng.randrange(40000), rng.randrange(1 << 31)])
        lines.clear()
        e.call(SUMMARY, [(sh >> 16) & 0xFFFF, sh & 0xFFFF])
        cases.append(dict(found=found, fled=fled, duel=duel, won=won, mirror=mirror, noexp=noexp, share=sh,
                          lines=list(lines), result=struct.unpack('<H', e.rb(view + 0x58E, 2))[0],
                          treasure=e.dsw(TREASURE) | e.dsw(TREASURE + 2),
                          poolafter=list(struct.unpack('<7I', e.rb(e.ds(POOL), 28)))))
    dump(out, 'tpov_0047:0b23', SUMMARY, cases)


def dump(out, name, off, cases):
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 GAME.OVR', routine=name, offset=off, cases=cases), f)
    print(len(cases), 'cases')


if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) not in (2, 3) or a[0] not in ('--share', '--award', '--summary'):
        raise SystemExit(__doc__)
    {'--share': share, '--award': award, '--summary': summary}[a[0]](a[1], a[2] if len(a) == 3 else None)
