#!/usr/bin/env python3
"""The coin take 0x25974 run by the program itself (v1.3, por_emu.py / unicorn), for GoldBox.Client's
CoinTakeProgramTests (shop-format.md "Take"; s64 lane R).

Usage: python3 -I por_cointake_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Set-up as por_trade_oracle.py (its TradeOracle: the game's characters with money made up, GetMem / FreeMem from the
emulator's arena, START 0x2233 = 00BA:1693 counted as the row-24 message, START 0x3379 / 0x37E8 trapped). Cases (fixed
seed): 0x25974 on DS:5D92 with the pool DS:67F4 made up; the list routine 0x2D669 scripted (a row of the list it is
given, with Return, or Escape = 0; logged with the rows, the position word and the prompt), the amount input 0x24F1D
scripted (an amount up to the maximum it is given; logged with its prompt and maximum); the coin rows (the names DS:0FFA,
START 0xC2E6), the kind lookup 0x25B45 / 0x2581C, the take step 0x25711 and the list free 0x2DAC2 run for real; the
window START 0x41F8 (03F1:02E8) trapped and logged.
Roots (e.call): 0x25974. Traps: START (linear) 0x41F8, 0x2233, 0x3379, 0x37E8, 0xB1BF, 0xB1D4; GAME.OVR 0x2D669,
0x24F1D. The output holds the program's texts and the game's characters: it belongs in tests/fixtures-private only.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_trade_oracle import TradeOracle, REC  # noqa: E402

TAKE, LIST, AMOUNT, WINDOW = 0x25974, 0x2D669, 0x24F1D, 0x41F8


def pstr(e, seg, off):
    b = e.rb(seg * 16 + off, 256)
    return b[1:1 + b[0]].decode('latin-1')


def main(argv):
    if len(argv) != 3:
        print(__doc__)
        return 2
    o = TradeOracle(argv[1])
    e = o.e
    st = {}

    def window(em):
        st['log'].append(['window', [em.arg(k) & 0xFF for k in (14, 12, 10, 8)]])
        em.pop_ret(16)

    def lst(em):
        # 0x2D669(var item, var position, var flag, 1, list, 8, 15, 2, 2, 15, 10, 13, word, prompt): item pushed last
        off, sg = em.arg(14), em.arg(16)
        rows, nodes = [], []
        while (sg, off) != (0, 0):
            rows.append(pstr(em, sg, off))
            nodes.append((sg, off))
            off, sg = struct.unpack('<HH', em.rb(sg * 16 + off + 0x2A, 4))
        pos = struct.unpack('<H', em.rb(em.arg(6) * 16 + em.arg(4), 2))[0]
        r = st['rnd']
        if st['passes'] >= st['limit'] or not rows or r.random() < 0.12:
            key, row = 0, None
        else:
            key, row = 13, r.randrange(len(rows))
        st['passes'] += 1
        st['log'].append(['list', rows, pos, pstr(em, em.arg(38), em.arg(36)), key, row])
        if row is not None:
            em.wb(em.arg(2) * 16 + em.arg(0), struct.pack('<HH', nodes[row][1], nodes[row][0]))
            em.wb(em.arg(6) * 16 + em.arg(4), struct.pack('<H', row))
        em.pop_ret(40, key)

    def amount(em):  # 0x24F1D(colour, prompt, maximum): colour pushed last
        mx = em.arg(6)
        r = st['rnd']
        a = r.choice([0, 1, mx, mx, r.randint(0, mx), r.randint(0, min(mx, 50))])
        st['log'].append(['amount', pstr(em, em.arg(4), em.arg(2)), mx, a, em.arg(0) & 0xFF])
        em.pop_ret(8, a)
    e.trap_start(0, WINDOW, window)
    e.trap_ovr(LIST, lst)
    e.trap_ovr(AMOUNT, amount)
    rnd = random.Random(0x25974)
    out = []
    for _ in range(400):
        e.reset_heap()
        r = o.record(rnd)
        p, _ = o.place(r, [])
        e.set_dsptr(0x5D92, p)
        pool = [rnd.choice([0, 0, 0, 1, 5, 100, 1001, 40000, 65535, 65536, 70000, 0x80000005]) for _ in range(7)]
        e.wb(e.ds(0x67F4), struct.pack('<7I', *pool))
        e.set_dsb(0x6DC0, 0xEE)
        st.update(rnd=random.Random(rnd.getrandbits(32)), passes=0, limit=rnd.choice([1, 2, 3, 5]), log=[])
        o.messages = 0
        e.call(TAKE)
        out.append({'record': r.hex(), 'pool': pool, 'log': st['log'], 'messages': o.messages,
                    'after': e.rb(o.lin(p), REC).hex(), 'poolAfter': list(struct.unpack('<7I', e.rb(e.ds(0x67F4), 28))),
                    'pooled': e.dsb(0x6DC0)})
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_cointake_oracle.py)',
                   'take': out}, f, separators=(',', ':'))
    print('take %d' % len(out))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
