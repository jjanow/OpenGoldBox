#!/usr/bin/env python3
"""Pools of Darkness v1.10: the menu widgets of tpov_0108 run by the program itself (pod_party_emu.py, unicorn) on
made-up menus and key lists, for GoldBox.Core's PodMenuWidgetTests (docs/re/pod-start-menu.md section 9).

Usage (run with ``python3 -P -E``; inputs are untrusted data):
    pod_menu_widgets_oracle.py GAMEDIR [N] > menu_widgets.json

Three kinds of case, each run whole (and menus with the picture's frames, "frames": DS:AA16.., AA32..AA34, the
animate flag, the clock stepping 7 a GetTime call and root:6977 saying no "wait" times before the first key):
- "menu": the horizontal menu tpov_0108:1009(prompt, words, keypad flag, 0) with the word table DS:AB0E (20 slots of
  word index, hotkey), the lit entry DS:AAE5 and the time-out DS:AAE8 / AAEA / AAEC set by the case;
- "yesno": the question tpov_0108:2254(text, lit) over the real :1009;
- "list": the vertical list tpov_0108:1d45 over the real :1009, on a linked list of 0x2E-byte nodes (the text at +0,
  the label byte +0x29, the next pointer +0x2A) built here, with the top DS:AAE3 and the index set by the case.

Keys are what the program's ReadKey root:6887 returns, one byte a call (0 then the scan code for an extended key);
root:6977 (a key ready) says yes while keys are left and no once they are used up; GetTime root:539d steps 7
hundredths a call once the keys are used up, so the time-out answers when the keys run out and a time-out is set (else the case stops with
"keys used up"). Mouse (DS:C5C5) and joystick (DS:C60C) off, no picture animation (DS:AA34 0) and no colour cycling
(DS:AA08 0). Logged in order: root:4b44 (string: column, row, ink, paper, text), root:49cf (glyph: column, row, ink,
paper, count, character, fold), root:1637 (clear: column 1, row 1, column 2, row 2). Out: the answer (AL), DS:AAE5,
DS:AAE6, DS:AAE7, DS:AAE3, DS:AB06 / AB07, the word table, and for the list the index, the result node's number
(-1 none) and the redraw byte.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pod_party_emu import PodEmu  # noqa: E402

from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

MENU, YESNO, LIST = 'tpov_0108:1009', 'tpov_0108:2254', 'tpov_0108:1d45'


class KeysUsedUp(Exception):
    pass


class Oracle:
    def __init__(self, gamedir):
        self.p = p = PodEmu(gamedir)
        self.e = e = p.e
        for where in ('root:6e21', 'root:6e00', 'root:6a11', 'tpov_0111:0bd8'):
            p.stub(where)
        # the picture frame draw (push order: 3, 3, animate, frame)
        p.stub('tpov_0111:00a8', row=lambda e: ['f', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        n6e42 = p.retf_size('root:6e42')
        p.trap('root:6e42', lambda e: (self._zero_far(e, 8), e.pop_ret(n6e42)))
        n72ed = p.retf_size('root:72ed')
        p.trap('root:72ed', lambda e: (self._zero_far(e, 4), e.pop_ret(n72ed)))
        p.stub('root:539d', ax=lambda e: self._time(e))
        p.stub('root:6977', ax=lambda e: self._ready())
        p.stub('root:6887', ax=lambda e: self._read())
        p.stub('root:4b44', row=lambda e: ['s', e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF, e.arg(4) & 0xFF,
                                           p.pstr(0)])
        p.stub('root:49cf', row=lambda e: ['g', e.arg(12) & 0xFF, e.arg(10) & 0xFF, e.arg(8) & 0xFF, e.arg(6) & 0xFF,
                                           e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])
        p.stub('root:1637', row=lambda e: ['c', e.arg(6) & 0xFF, e.arg(4) & 0xFF, e.arg(2) & 0xFF, e.arg(0) & 0xFF])

    @staticmethod
    def _zero_far(e, k):
        off, seg = e.arg(k), e.arg(k + 2)
        e.wb(seg * 16 + off, b'\0\0')

    def _time(self, e):
        if not self.keys or self.wait is not None:  # the clock runs only once the keys are used up (the time-out answers after the last key)
            self.clock += 7
        e.uc.reg_write(UC_X86_REG_DX, self.clock >> 16)
        return self.clock & 0xFFFF

    def _ready(self):
        if self.wait:
            self.wait -= 1
            return 0
        if self.keys:
            return 1
        self.idle += 1
        if not self.timeout or self.idle > 100000:
            raise KeysUsedUp()
        return 0

    def _read(self):
        if not self.keys:
            raise KeysUsedUp()
        return self.keys.pop(0)

    def _str(self, s):
        b = s.encode('latin-1')
        seg, off = self.e.alloc(len(b) + 1)
        self.e.wb(seg * 16, bytes([len(b)]) + b)
        return seg, off

    def _setup(self, case):
        e = self.e
        e.reset_heap()
        self.p.log = []
        self.clock = 1000
        self.idle = 0
        self.wait = case.get('wait')
        self.keys = list(case['keys'])
        t = case.get('timeout', [0, 0])
        self.timeout = t[0] > 0
        e.set_dsw(0xAAE8, t[0])
        e.set_dsw(0xAAEA, 0)
        e.set_dsb(0xAAEC, t[1])
        for off, v in ((0xAB36, 10), (0xAB37, 13), (0xAB38, 15), (0xC5C5, 0), (0xC60C, 0), (0xC5C4, 0),
                       (0xAA34, 0), (0xAA08, 0), (0xAA15, 1), (0xAAE6, 0), (0xAAE7, 0), (0xC584, 0), (0xAE86, 0),
                       (0x880C, case.get('mode', 0))):
            e.set_dsb(off, v)
        e.set_dsb(0xAAE5, case['lit'])
        e.set_dsw(0xAAE3, case.get('top', 0))
        e.wb(e.ds(0xAB0E), bytes.fromhex(case['table']))
        if 'frames' in case:  # the picture's frames: DS:AA16 + k the delays (tenths), DS:AA32 / AA33 / AA34
            e.wb(e.ds(0xAA16), bytes(case['frames']['delays']))
            e.wb(e.ds(0xAA32), bytes([case['frames']['loop'], case['frames']['last'], case['frames']['frame']]))
            e.set_dsb(0xAA15, case['frames']['aa15'])

    def _out(self, ax):
        e = self.e
        return {'ax': ax & 0xFF, 'lit': e.dsb(0xAAE5), 'ext': e.dsb(0xAAE6), 'clicked': e.dsb(0xAAE7),
                'top': e.dsw(0xAAE3), 'ab06': e.dsb(0xAB06), 'ab07': e.dsb(0xAB07),
                'table': e.rb(e.ds(0xAB0E), 40).hex(), 'log': self.p.log}

    def run(self, case):
        e, p = self.e, self.p
        self._setup(case)
        out = dict(case)
        try:
            if case['kind'] == 'menu':
                ps, pw = self._str(case['prompt']), self._str(case['words'])
                ax, _ = e.call(p.ovr(MENU), [ps[0], ps[1], pw[0], pw[1], case['keypad'], case.get('animate', 0)],
                               limit=50_000_000)
                out['out'] = self._out(ax)
            elif case['kind'] == 'yesno':
                ps = self._str(case['prompt'])
                ax, _ = e.call(p.ovr(YESNO), [ps[0], ps[1], case['sel']], limit=50_000_000)
                out['out'] = self._out(ax)
            else:
                out['out'] = self._list(case)
        except KeysUsedUp:
            out['out'] = {'error': 'keys used up', 'log': p.log}
        except Exception as ex:  # noqa: BLE001
            out['out'] = {'error': str(ex).split(' at ')[0], 'log': p.log}
        return out

    def _list(self, case):
        e, p = self.e, self.p
        nodes = []
        for text, label in case['nodes']:
            seg, _ = e.alloc(0x2E)
            b = text.encode('latin-1')
            e.wb(seg * 16, bytes([len(b)]) + b)
            e.wb(seg * 16 + 0x29, [label])
            nodes.append(seg)
        for k, seg in enumerate(nodes):
            nxt = nodes[k + 1] if k + 1 < len(nodes) else 0
            e.wb(seg * 16 + 0x2A, struct.pack('<HH', 0, nxt))
        head = nodes[0] if nodes else 0
        ps, pw = self._str(case['prompt']), self._str(case['words'])
        cell, _ = e.alloc(16)  # +0 redraw byte, +2 index word, +4 result pointer
        e.wb(cell * 16, [case['redraw'], 0] + list(struct.pack('<H', case['index'])) + [0xEE] * 4)
        left, top, right, bottom = case['rect']
        args = [ps[0], ps[1], pw[0], pw[1], left, top, right, bottom, head, 0, case['exit'], case['last'],
                cell, 0, cell, 2, cell, 4]
        ax, _ = e.call(p.ovr(LIST), args, limit=200_000_000)
        out = self._out(ax)
        off, seg = struct.unpack('<HH', e.rb(cell * 16 + 4, 4))
        out['index'] = struct.unpack('<H', e.rb(cell * 16 + 2, 2))[0]
        out['redraw'] = e.rb(cell * 16)[0]
        out['node'] = nodes.index(seg) if seg in nodes and off == 0 else (-1 if seg == 0 and off == 0 else -2)
        return out


WORDS = ['Yes No', 'Pools Secret Exit', 'Add Drop Exit', 'View Train Modify Exit', 'Next Prev Manual Target Center Exit',
         'Keep Exit', 'Buy View Take Pool Share Appraise Exit', 'Item@Spell Exit', 'Head Body Shield Weapon@Colours Size Exit',
         'Exit', 'Save', '1 2 3 4 5', 'Aim: Next Prev', 'Use  Ready Drop', 'abc Def', 'X', 'Rest Encamp Fix@View Magic Exit',
         'Left Right Up Down Done', 'Game 9 Speed', 'Alter Leave']
PROMPTS = ['', 'Choose: ', 'Pools: ', 'Modify : ', 'Aim:', 'Are you sure? ', 'Camp: ', 'A very long prompt text here ']
KEYS = [ord(c) for c in 'YNAPSEDVTMXKBRLUI123456789\\0 abcde@,.48262'] + [13, 27, 9, 8]
EXT = [0x4B, 0x4D, 0x48, 0x50, 0x49, 0x51, 0x47, 0x4F, 0x10, 0x3B, 0x4E, 0x45]


def keys(rng, n, mostly_ext=False):
    out = []
    for _ in range(n):
        if rng.random() < (0.5 if mostly_ext else 0.25):
            out += [0, rng.choice(EXT)]
        else:
            out.append(rng.choice(KEYS))
    return out


def table(rng, nwords):
    t = bytearray([0xFF] * 40)
    x = rng.random()
    if x < 0.6:
        shown = list(range(nwords))
    elif x < 0.9:
        shown = sorted(rng.sample(range(nwords), rng.randint(1, nwords)))
    else:
        shown = sorted(rng.sample(range(nwords + 2), rng.randint(1, nwords + 1)))
    for j, w in enumerate(shown[:20]):
        t[2 * j] = w
    if rng.random() < 0.2:  # a stale hotkey left by an earlier menu
        j = rng.randrange(len(shown), 20)
        t[2 * j + 1] = rng.choice(b'YNAPEX')
        if rng.random() < 0.5:
            t[2 * j] = rng.randrange(6)
    return t.hex()


def menu_case(rng):
    words = rng.choice(WORDS)
    n = sum(1 for k, c in enumerate(words) if c.isupper() or c.isdigit())
    c = {'kind': 'menu', 'prompt': rng.choice(PROMPTS), 'words': words, 'keypad': rng.choice([0, 0, 1]),
         'lit': rng.choice([0, 1, 1, 2, 3, n, n + 1]), 'table': table(rng, max(n, 1)),
         'keys': keys(rng, rng.randrange(1, 6)) + [rng.choice([13, 13, 27])]}
    if rng.random() < 0.15:
        c['keys'] = c['keys'][:-1]
        c['timeout'] = [rng.choice([30, 300]), rng.randrange(6)]
    return c


def anim_case(rng):
    c = menu_case(rng)
    c.pop('timeout', None)
    c['keys'] = [13]
    last = rng.choice([0, 1, 2, 3, 5, 8])
    delays = [rng.choice([0, 1, 2, 3, 5, 99]) for _ in range(28)]
    c['animate'] = 1
    c['wait'] = rng.choice([0, 3, 10, 40, 120])
    c['frames'] = {'delays': delays, 'loop': rng.randrange(last + 1), 'last': last, 'frame': rng.randrange(last + 2),
                   'aa15': 1 if rng.random() < 0.1 else 0}
    return c


def yesno_case(rng):
    return {'kind': 'yesno', 'prompt': rng.choice(PROMPTS[1:]), 'sel': rng.choice([0, 1]),
            'lit': rng.randrange(4), 'table': table(rng, 2), 'keys': keys(rng, rng.randrange(1, 6)) + [13]}


NAMES = ['Thorin', 'Mira the Bold', 'A', 'Ralf', 'Elerion', 'Grim', 'Saya', 'Long Name Of The Party Member!!',
         'Bob', 'Zed', 'Ivy', 'Kai']


def list_case(rng):
    n = rng.choice([0, 1, 2, 3, 5, 8, 11, 12, 15, 25])
    nodes = []
    for k in range(n):
        label = 1 if rng.random() < (0.5 if k == 0 else 0.12) else 0
        nodes.append([('  ' if rng.random() < 0.2 else '') + rng.choice(NAMES) + (' ' if rng.random() < 0.2 else ''),
                      label])
    top = rng.choice([2, 3, 12])
    rows = rng.choice([1, 3, 5, 11, 21])
    left = rng.choice([1, 3, 9])
    rect = [left, top, min(0x26, left + rng.choice([10, 20, 29])), min(0x16, top + rows - 1)]
    words = rng.choice(['Select', 'Add', 'View Select', 'Use Ready Drop', ''])
    nw = sum(1 for ch in words if ch.isupper())
    t = bytearray([0xFF] * 40)
    for j in range(nw):
        t[2 * j] = j
    if rng.random() < 0.2 and nw:
        t[2 * (nw - 1)] = 0xFF
    return {'kind': 'list', 'prompt': rng.choice(PROMPTS), 'words': words, 'nodes': nodes, 'rect': rect,
            'exit': rng.choice([0, 1, 1]), 'last': (nw - 1) & 0xFF if rng.random() < 0.9 else 0xFF,
            'index': rng.choice([0, 1, 2, 5, 9, 14]), 'top': rng.choice([0, 0, 1, 3, 10, 30]),
            'redraw': rng.choice([0, 1]), 'lit': rng.randrange(5), 'table': t.hex(),
            'keys': keys(rng, rng.randrange(1, 9), mostly_ext=True) + [13, 27]}


def main():
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    o = Oracle(gamedir)
    rng = random.Random(176003)
    res = []
    for k in range(n):
        res.append(o.run(menu_case(rng)))
        res.append(o.run(yesno_case(rng)))
        res.append(o.run(list_case(rng)))
    rng = random.Random(176109)
    for k in range(n // 3):
        res.append(o.run(anim_case(rng)))
    json.dump({'game': 'pod', 'program': 'PoD v1.10 GAME.OVR', 'routines': [MENU, YESNO, LIST], 'cases': res},
              sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
