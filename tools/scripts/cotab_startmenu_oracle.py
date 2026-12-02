#!/usr/bin/env python3
"""Curse of the Azure Bonds v1.3: the start menu tpov_00a7:01cc (OVR 0x201B3) run by the program itself (por_emu.py,
unicorn) on generated parties and key sequences, for GoldBox.Core's CotabStartMenuProgramTests
(docs/re/cotab-start-menu.md).

Usage (run with ``python3 -I``; needs unicorn 2.x; inputs are untrusted data):
    cotab_startmenu_oracle.py GAMEDIR OUT.json [N]

Each case: a party of 0..8 made-up 0x1A6-byte records (list head DS:6524, links +0x189; the current one DS:6520) with
the race (0x74), the class levels 0x111..0x118 and the NPC byte 0xF7 chosen to reach H's test; the hall flag $7EA8,
the end-game cell $4CFD, the demo flag DS:4FD5, DS:4FD3 and DS:5D0B on entry; then a key sequence (letters of the
hotkey line but J, space, Escape (0), extended Home / End / Up) and yes / no answers. Trapped (logged, nothing drawn):
the menu tpov_0104:03d8 (answers the next key and its extended flag; when the keys run out the run stops), every entry's
routine (Create :0752, Drop :25da, Modify :2830, Train :4d07, H tpov_00fe:0eed, View tpov_00af:0b70, Add :3648, the
roster writer tpov_00a1:0dfc, Load :37b5, Save :3f5e (sets DS:5D0B = 1 as the writer does), the removal :3a25 (applied
to the list as the routine does), the selection tpov_00af:32cf, the yes / no tpov_0104:11e4, the quit root:6700), the
party list tpov_00ed:0798, the message tpov_00ed:172c, the window root:1330, text root:5029 and the redraws
root:1466 / 1582. tpov_00fe:13b2 / 12aa (H's test) and the run-time library run as they are. J is not sent (it reads
the command line). Out: per menu call the enabled bytes DS:057C + 42·i, DS:5D0B and the current member; the calls in
order; how the run ended (Begin's return with DS:4FD3 and $7EA8, the quit, or the keys used up).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

REC = 0x1A6
LINK = 0x189
MENU = 0x201B3
HOTKEYS = 'CDMTHVARLSBE'
ROUTINES = {
    'create': (0x20739, 0), 'drop': (0x225C1, 0), 'modify': (0x22817, 0), 'train': (0x24CEE, 0),
    'human': (0x3BB4D, 4), 'view': (0x27BCD, 4), 'add': (0x2362F, 0), 'roster': (0x1C52D, 8),
    'load': (0x1EEE6, 0), 'message': (0x38DD1, 4), 'partylist': (0x37E3D, 4),
}
ASK, CLEAR, YESNO, SELECT, REMOVE, SAVE = 0x3C465, 0x3C87B, 0x3D271, 0x2A32C, 0x23A0C, 0x1F68F
ROOT = {'window': (0x1330, 0), 'text': (0x5029, 12), 'redraw1466': (0x1466, 0), 'redraw1582': (0x1582, 0)}
QUIT = 0x6700


class Stop(Exception):
    pass


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class MenuOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        for name, (off, n) in ROUTINES.items():
            e.trap_ovr(off, self._logger(name, n))
        e.trap_ovr(ASK, self._ask)
        e.trap_ovr(CLEAR, Emu.ret(0))
        e.trap_ovr(YESNO, self._yesno)
        e.trap_ovr(SELECT, self._select)
        e.trap_ovr(REMOVE, self._remove)
        e.trap_ovr(SAVE, self._save)
        for name, (off, n) in ROOT.items():
            e.trap_start(0, off, self._logger(name, n, quiet=True))
        e.trap_start(0, QUIT, self._quit)

    def _logger(self, name, nbytes, quiet=False):
        def f(e):
            if not quiet:
                self.log.append(['call', name])
            e.pop_ret(nbytes)
        return f

    def _cur(self):
        return self.index.get(self.e.dsptr(0x6520), -1)

    def _ask(self, e):
        enabled = [e.dsb(0x57C + 42 * i) for i in range(12)]
        self.log.append(['menu', enabled, e.dsb(0x5D0B), self._cur()])
        if self.k >= len(self.keys):
            self.ended = 'keys'
            e.uc.emu_stop()
            raise Stop()
        key, ext = self.keys[self.k]
        self.k += 1
        off, seg = e.arg(0), e.arg(2)  # the flag's pointer is pushed last (Ghidra's param_1)
        e.wb(seg * 16 + off, [ext])
        e.pop_ret(22, key)

    def _yesno(self, e):
        a = self.answers[self.a % len(self.answers)]
        self.a += 1
        self.log.append(['yesno', a])
        e.pop_ret(10, ord(a))

    def _select(self, e):
        self.log.append(['select', e.arg(0) & 0xFF])
        e.pop_ret(2)

    def _save(self, e):
        self.log.append(['call', 'save'])
        e.set_dsb(0x5D0B, 1)
        e.pop_ret(0)

    def _quit(self, e):
        self.ended = 'quit'
        e.uc.emu_stop()
        raise Stop()

    def _remove(self, e):
        p1, p2 = e.arg(0) & 0xFF, e.arg(2) & 0xFF  # 3a25(p1, p2) in Ghidra's order: p1 is pushed last
        self.log.append(['call', 'remove', p1, p2])
        # tpov_00a7:3a25: the current member leaves the list; the head goes with the next current, another member with
        # its predecessor current; $7F3E - 1 when p2 = 0
        cur = e.dsptr(0x6520)
        order = self.order
        if cur in order:
            i = order.index(cur)
            order.remove(cur)
            for j, r in enumerate(order):
                nxt = order[j + 1] if j + 1 < len(order) else (0, 0)
                self._link(r, nxt)
            e.set_dsptr(0x6524, order[0] if order else (0, 0))
            e.set_dsptr(0x6520, (order[i - 1] if i > 0 else order[0]) if order else (0, 0))
            if p2 == 0:
                lin = self.view[0] * 16 + 0x67C
                e.wb(lin, struct.pack('<H', (struct.unpack('<H', e.rb(lin, 2))[0] - 1) & 0xFFFF))
        e.pop_ret(4)

    def _link(self, r, nxt):
        self.e.wb(r[0] * 16 + LINK, struct.pack('<HH', nxt[1], nxt[0]))

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.log = []
        self.keys = case['keys']
        self.answers = case['answers']
        self.k = self.a = 0
        self.ended = 'begin'
        areas = e.alloc(0x800)
        self.view = view = e.alloc(0x800)
        e.set_dsptr(0x4FB2, areas)
        e.set_dsptr(0x4FB6, view)
        e.wb(areas[0] * 16 + 0x3FA, struct.pack('<H', case['end_game']))
        e.wb(view[0] * 16 + 0x550, struct.pack('<H', case['hall']))
        e.wb(view[0] * 16 + 0x67C, struct.pack('<H', len(case['members'])))
        for i, b in enumerate(case['initial_enabled']):
            e.set_dsb(0x57C + 42 * i, b)
        e.set_dsb(0x4FD3, case['mode'])
        e.set_dsb(0x4FD5, case['demo'])
        e.set_dsb(0x4FDB, 1)
        e.set_dsb(0x5D0B, case['saved'])
        recs = [e.alloc(REC) for _ in case['members']]
        self.index = {r: i for i, r in enumerate(recs)}
        self.order = list(recs)
        for i, (r, h) in enumerate(zip(recs, case['members'])):
            b = bytearray(bytes.fromhex(h))
            nxt = recs[i + 1] if i + 1 < len(recs) else (0, 0)
            struct.pack_into('<HH', b, LINK, nxt[1], nxt[0])
            e.wb(r[0] * 16, b)
        e.set_dsptr(0x6524, recs[0] if recs else (0, 0))
        e.set_dsptr(0x6520, recs[case['current']] if recs and case['current'] >= 0 else (0, 0))
        try:
            e.call(MENU)
        except (Stop, RuntimeError):
            if self.ended == 'begin':
                raise
        out = dict(case)
        out['log'] = self.log
        out['ended'] = self.ended
        if self.ended == 'begin':
            out['mode_after'] = e.dsb(0x4FD3)
            out['hall_after'] = struct.unpack('<H', e.rb(view[0] * 16 + 0x550, 2))[0]
        return out


def member(rng):
    b = bytearray(rng.randrange(256) for _ in range(REC))
    b[0x74] = rng.choice([7, 7, rng.randrange(8)])
    for k in range(8):
        b[0x111 + k] = rng.choice([0, 0, 0, 0, rng.randrange(1, 12), rng.randrange(0x80, 0x100)])
    b[0xF7] = rng.choice([0, rng.randrange(0x80), 0x80 | rng.randrange(0x80)])
    return bytes(b)


def cases(n, seed=1201):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        count = rng.choice([0, 0, 1, rng.randrange(1, 9)])
        keys = []
        for _ in range(rng.randrange(1, 14)):
            r = rng.random()
            if r < 0.75:
                keys.append([ord(rng.choice(HOTKEYS)), 0])
            elif r < 0.85:
                keys.append([rng.choice([0x47, 0x4F, 0x48, 0x50]), 1])
            else:
                keys.append([rng.choice([0, 0x20]), 0])
        out.append({
            'members': [member(rng).hex() for _ in range(count)],
            'current': rng.choice([-1, 0, rng.randrange(count)]) if count else -1,
            'hall': rng.choice([0, 0, 1, rng.randrange(1, 0x10000)]),
            'end_game': rng.choice([0, 0, 0, 255]),
            'demo': rng.choice([0, 0, 0, 1]),
            'mode': rng.choice([4, 3, 2]),
            'saved': rng.choice([0, 1]),
            'initial_enabled': [rng.choice([0, 1, 1]) for _ in range(12)],
            'keys': keys,
            'answers': [rng.choice('YN') for _ in range(4)],
        })
    return out


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    n = int(argv[3]) if len(argv) > 3 else 600
    o = MenuOracle(argv[1])
    res = [o.run(c) for c in cases(n)]
    with open(argv[2], 'w') as f:
        json.dump({'game': 'cotab', 'routine': 'tpov_00a7:01cc', 'cases': res}, f)
    print('%d cases: %s' % (len(res), {k: sum(1 for r in res if r['ended'] == k) for k in ('begin', 'quit', 'keys')}))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
