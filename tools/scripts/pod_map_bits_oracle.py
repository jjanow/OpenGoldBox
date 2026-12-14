#!/usr/bin/env python3
"""Pools of Darkness v1.10: three small routines run by the program itself (por_emu.py, unicorn) for GoldBox.Core's
PodMapBitsProgramTests (lane D, s185).

Usage (inputs are untrusted data: run it from outside the game folder with ``python3 -P -E``):
    pod_map_bits_oracle.py GAMEDIR OUT.json [N]

- 'clouds': tpov_00e2:22b0, the cloud cells put back on the arena: a made-up list DS:AE5D (nodes of 0x20 bytes: +4
  next, +0x10 + i used, +0x1A / +0x1B the square, +0x1E the terrain) and arena DS:A6E0 (0x600 random bytes). Out: the
  arena after.
- 'gates': tpov_00e2:21fc(creature, hit points, text): the square tpov_0135:0ca2 / :0cca, the placing :122b (answer
  from the case), the show :141f (with DS:AEF0 logged), the message tpov_00ec:2601 and the team count :2a17 trapped and
  logged; DS:880C from the case. Out: the answer, record +0x1ED / +0x1EE / +0x1FC and DS:AEF0 after. (Lane C's
  port FightSpells.PodEnterFight is the routine's; this section is kept as evidence of its call order, not tested.)
- 'load3d': tpov_012a:1150(id), Load3DMap: the block reader root:6545 hands a 0x402-byte block (random bytes), FreeMem
  returns. Out: the planes DS:A9EA (0x400 bytes) and the global area's byte +0xC5 (DS:87F8).
Nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

U_E2, U_EC, U_0135, U_012A = 202768, 212638, 255221, 247409   # GAME.OVR offsets
RESTAMP, GATE, LOAD3D = U_E2 + 0x22B0, U_E2 + 0x21FC, U_012A + 0x1150
SQX, SQY, PLACE, SHOW = U_0135 + 0x0CA2, U_0135 + 0x0CCA, U_0135 + 0x122B, U_0135 + 0x141F
MESSAGE, TEAMS = U_EC + 0x2601, U_EC + 0x2A17
READER, FREEMEM = 0x6545, 0x5C00
CLOUDS, ARENA, MODE, AEF0, PLANES, GLOBALS = 0xAE5D, 0xA6E0, 0x880C, 0xAEF0, 0xA9EA, 0x87F8


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def main(argv):
    game, out = argv[1], argv[2]
    n = int(argv[3]) if len(argv) > 3 else 200
    e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
    if e.dseg != 0x9E7:
        raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
    ds0 = e.rb(e.ds(0), 0x10000)
    rng = random.Random(0x22B0)
    log = []
    st = {}

    def fresh():
        e.reset_heap()
        e.wb(e.ds(0), ds0)
        log.clear()

    def text(seg, off):
        lin = seg * 16 + off
        return e.rb(lin + 1, e.rb(lin)[0]).hex()

    e.trap_ovr(SQX, lambda em: em.pop_ret(4, st['x']))
    e.trap_ovr(SQY, lambda em: em.pop_ret(4, st['y']))

    def place(em):
        log.append(['place', em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF])
        em.pop_ret(10, st['place'])
    e.trap_ovr(PLACE, place)

    def show(em):
        log.append(['show', em.arg(2) & 0xFF, em.arg(0) & 0xFF, em.dsb(AEF0)])
        em.pop_ret(8)
    e.trap_ovr(SHOW, show)

    def message(em):
        # pushed: creature (far), 1, text (far)
        log.append(['message', text(em.arg(2), em.arg(0)), em.arg(4) & 0xFF])
        em.pop_ret(10)
    e.trap_ovr(MESSAGE, message)
    e.trap_ovr(TEAMS, lambda em: (log.append(['teams']), em.pop_ret(0)))

    def reader(em):
        seg, off = em.alloc(0x402)
        e.wb(seg * 16, st['block'])
        e.wb(em.arg(6) * 16 + em.arg(4), struct.pack('<H', 0x402))
        e.wb(em.arg(2) * 16 + em.arg(0), struct.pack('<HH', off, seg))
        log.append(['read', em.arg(8), text(em.arg(16), em.arg(14)), text(em.arg(12), em.arg(10))])
        em.pop_ret(0x12)
    e.trap_start(0, READER, reader)
    e.trap_start(0, FREEMEM, lambda em: (log.append(['freemem', em.arg(0)]), em.pop_ret(6)))

    clouds = []
    for _ in range(n):
        fresh()
        aseg, _ = e.alloc(0x600)
        arena = bytes(rng.randrange(256) for _ in range(0x600))
        e.wb(aseg * 16, arena)
        e.set_dsptr(ARENA, (aseg, 0))
        nodes = []
        prev = None
        for _ in range(rng.randrange(0, 5)):
            seg, _ = e.alloc(0x20)
            node = bytearray(0x20)
            used = [0] + [rng.choice([0, 1, 1]) for _ in range(9)]
            for i in range(1, 10):
                node[0x10 + i] = used[i] * rng.choice([1, 1, 0xFF])
            x, y = rng.choice([rng.randrange(50), rng.randrange(-1, 51)]), rng.choice([rng.randrange(25), rng.randrange(-1, 26)])
            node[0x1A], node[0x1B], node[0x1E] = x & 0xFF, y & 0xFF, rng.randrange(256)
            e.wb(seg * 16, node)
            if prev is None:
                e.set_dsptr(CLOUDS, (seg, 0))
            else:
                e.wb(prev * 16 + 4, struct.pack('<HH', 0, seg))
            prev = seg
            nodes.append(dict(x=node[0x1A], y=node[0x1B], used=[node[0x10 + i] for i in range(10)], terrain=node[0x1E]))
        if prev is None:
            e.set_dsptr(CLOUDS, (0, 0))
        e.call(RESTAMP)
        clouds.append(dict(arena=arena.hex(), nodes=nodes, out=e.rb(aseg * 16, 0x600).hex()))

    gates = []
    for _ in range(n):
        fresh()
        rseg, _ = e.alloc(0x200)
        rec = bytes(rng.randrange(256) for _ in range(0x200))
        e.wb(rseg * 16, rec)
        t = bytes(rng.randrange(32, 127) for _ in range(rng.choice([8, 0, 40, 60])))
        tseg, _ = e.alloc(0x100)
        e.wb(tseg * 16, bytes([len(t)]) + t)
        st.update(x=rng.randrange(50), y=rng.randrange(25), place=rng.choice([0, 1, 1]))
        mode = rng.choice([5, 5, 2, 0])
        aef0 = rng.choice([0, 1, 7])
        e.set_dsb(MODE, mode)
        e.set_dsb(AEF0, aef0)
        hp = rng.randrange(256)
        ax, _ = e.call(GATE, (rseg, 0, hp, tseg, 0))
        gates.append(dict(record=rec[0x1E0:0x200].hex(), text=t.hex(), hp=hp, mode=mode, aef0=aef0, x=st['x'], y=st['y'],
                          place=st['place'], ax=ax & 0xFF, log=log[:],
                          after=list(e.rb(rseg * 16 + 0x1E0, 0x20)), aef0After=e.dsb(AEF0)))

    loads = []
    for _ in range(max(1, n // 4)):
        fresh()
        st['block'] = bytes(rng.randrange(256) for _ in range(0x402))
        pseg, _ = e.alloc(0x400)
        gseg, _ = e.alloc(0x400)
        g = bytes(rng.randrange(256) for _ in range(0x400))
        e.wb(gseg * 16, g)
        e.set_dsptr(PLANES, (pseg, 0))
        e.set_dsptr(GLOBALS, (gseg, 0))
        mid = rng.randrange(256)
        e.call(LOAD3D, (mid,))
        after = e.rb(gseg * 16, 0x400)
        loads.append(dict(id=mid, block=st['block'].hex(), log=log[:], planes=e.rb(pseg * 16, 0x400).hex(),
                          changed=[[i, after[i]] for i in range(0x400) if after[i] != g[i]]))

    with open(out, 'w') as f:
        json.dump(dict(program='PoD v1.10 GAME.EXE / GAME.OVR', clouds=clouds, gates=gates, loads=loads), f,
                  separators=(',', ':'))
    print(len(clouds), 'clouds,', len(gates), 'gates,', len(loads), 'loads; gate logs e.g.', gates[0]['log'],
          'load log', loads[0]['log'])


if __name__ == '__main__':
    main(sys.argv)
