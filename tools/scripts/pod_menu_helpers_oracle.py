#!/usr/bin/env python3
"""Pools of Darkness v1.10: run the menu helpers of tpov_0055 under unicorn (docs/re/pod-explore.md section 12).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages,
so run with python3 -P -E):
    pod_menu_helpers_oracle.py GAMEDIR [N] > menu-helpers.json

Routines:
  tilde     tpov_0055:0e45(var line, var hotkeys, var count): the '~' line on a 256-byte String buffer (random length,
            random bytes past the length: the loop reads them).
  wait      tpov_0055:0f49(prompt, line, escape, arg): the one-line wait menu. tpov_0108:00cb, tpov_0108:1009 (answers
            from the case's list, DS:AAE6 set per answer), tpov_00ec:0987 and tpov_00aa:2f7b stubbed and logged.
  vertical  tpov_0055:1031(...): the vertical menu's call; tpov_0108:00cb and tpov_0108:1d45 stubbed and logged.

Nothing from the game is stored: the inputs are random, the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

T0055, T0108, T00AA, T00EC = 0x65EB, 0x39419, 0x23891, 0x36EBA - 0x301C
AREA = 0x87F8


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Done(Exception):
    pass


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != 0x9E7:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self.calls = []
        self.answers = []
        e.trap_ovr(T0108 + 0xCB, self._log('tpov_0108:00cb', 2))
        e.trap_ovr(T0108 + 0x1009, self._menu)
        e.trap_ovr(T00EC + 0x987, self._member)
        e.trap_ovr(T00AA + 0x2F7B, self._log('tpov_00aa:2f7b', 2, 0xFF))  # a byte (AH is left over)
        e.trap_ovr(T0108 + 0x1D45, self._log('tpov_0108:1d45', 36))
        self.area = e.alloc(0x400)
        e.set_dsptr(AREA, self.area)
        self.member = e.alloc(0x200)
        self.snapshot = e.rb(0, 0x100000)
        self.heap = e.heap

    def pstr(self, seg, off):
        lin = seg * 16 + off
        n = self.e.rb(lin)[0]
        return self.e.rb(lin + 1, n).hex()

    def _log(self, name, n, mask=0xFFFF):
        def f(e):
            words = [e.arg(k) & mask for k in range(n - 2, -2, -2)] if n else []
            self.calls.append([name] + words)
            e.pop_ret(n, 0x77)
        return f

    def _menu(self, e):
        arg, one = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        items = self.pstr(e.arg(6), e.arg(4))
        prompt = self.pstr(e.arg(10), e.arg(8))
        self.calls.append(['tpov_0108:1009', prompt, items, one, arg])
        if not self.answers:
            raise Done()
        a, ext = self.answers.pop(0)
        e.set_dsb(0xAAE6, ext)
        e.pop_ret(12, a)

    def _member(self, e):
        same = (e.arg(4), e.arg(2)) == self.e.dsptr(0x9CEE)
        self.calls.append(['tpov_00ec:0987', e.arg(0) & 0xFF, 'current' if same else 'other'])
        e.pop_ret(6)

    def fresh(self):
        self.e.wb(0, self.snapshot)
        self.e.heap = self.heap
        self.calls = []

    def string(self, data, size=256):
        p = self.e.alloc(size)
        self.e.wb(p[0] * 16, data)
        return p

    def tilde(self, c):
        e = self.e
        buf = bytes.fromhex(c['buffer'])
        s = self.string(buf)
        out = self.string(b'\x05JUNK!' + bytes(36), 41)
        cnt = self.string(b'\xAA', 16)
        e.call(T0055 + 0xE45, [s[0], s[1], out[0], out[1], cnt[0], cnt[1]])
        return {'buffer': e.rb(s[0] * 16, 256).hex(), 'hotkeys': self.pstr(*out), 'count': e.rb(cnt[0] * 16)[0]}

    def wait(self, c):
        e = self.e
        prompt = self.string(bytes.fromhex(c['prompt']))
        line = self.string(bytes.fromhex(c['line']))
        e.set_dsb(0x880C, c['mode'])
        e.wb(self.area[0] * 16 + 0x21, [c['g21']])
        e.set_dsptr(0x9CEE, self.member)
        self.answers = [tuple(a) for a in c['answers']]
        try:
            ax, _ = e.call(T0055 + 0xF49, [prompt[0], prompt[1], line[0], line[1], c['escape'], c['arg']],
                           limit=5_000_000)
            r = ax & 0xFF
        except Done:
            r = None
        return {'answer': r, 'calls': self.calls, 'left': len(self.answers)}

    def vertical(self, c):
        e = self.e
        prompt = self.string(bytes.fromhex(c['prompt']))
        line = self.string(bytes.fromhex(c['line']))
        ws = c['words']
        far = [self.string(bytes(4), 16) for _ in range(3)]
        args = [prompt[0], prompt[1], line[0], line[1]] + ws
        for p in far:
            args += [p[0], p[1]]
        e.call(T0055 + 0x1031, args)
        out = []
        for call in self.calls:
            if call[0] == 'tpov_0108:1d45':
                w = call[1:]
                # prompt (seg, off), text (seg, off), then the rest; the far pointers as which of the three
                fp = []
                for k in (12, 14, 16):
                    seg, off = w[k], w[k + 1]
                    fp.append(next((i for i, p in enumerate(far) if p == (seg, off)), -1))
                out.append(['tpov_0108:1d45', self.pstr(w[0], w[1]), self.pstr(w[2], w[3]), w[4:12], fp])
            else:
                out.append(call)
        return {'calls': out, 'line': e.rb(line[0] * 16, 256).hex()}


ALPHA = b'~~~~abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,!?-~'


def buffer(rng, maxlen=255):
    n = rng.choice([0, 1, 2, 3, rng.randrange(0, 20), rng.randrange(0, 80), rng.randrange(0, maxlen + 1)])
    body = bytes(rng.choice(ALPHA) if rng.random() < 0.9 else rng.randrange(256) for _ in range(n))
    tail = bytes(rng.choice(ALPHA) if rng.random() < 0.5 else rng.randrange(256) for _ in range(255 - n))
    if rng.random() < 0.2:
        body = body[:-1] + b'~' if body else body
    if rng.random() < 0.1:
        body = (b'~a' * 128)[:n]
    return bytes([n]) + body + tail


def make_cases(rng, scale):
    cases = []
    for _ in range(500 * scale):
        cases.append({'kind': 'tilde', 'buffer': buffer(rng).hex()})
    for _ in range(300 * scale):
        words = rng.randrange(0, 4)
        text = b' '.join(b'~' + bytes(rng.choice(b'ABCDEFGHIJKLMNOPQRSTUVWXYZ') for _ in range(rng.randrange(1, 6)))
                         for _ in range(words))
        if rng.random() < 0.2:
            text = bytes(rng.choice(ALPHA) for _ in range(rng.randrange(0, 30)))
        line = bytes([len(text)]) + text + bytes(255 - len(text))
        prompt = bytes(rng.choice(ALPHA) for _ in range(rng.randrange(0, 50)))
        answers = [(rng.choice([0, 1, 2, 3, 5, 0x1B, 0x48, 0x50, 0xFF, rng.randrange(256)]), rng.choice([0, 0, 1]))
                   for _ in range(rng.randrange(1, 8))]
        cases.append({'kind': 'wait', 'line': line.hex(), 'prompt': (bytes([len(prompt)]) + prompt).hex(),
                      'escape': rng.choice([0, 1]), 'arg': rng.randrange(256), 'mode': rng.choice([0, 2, 3, 4, 3]),
                      'g21': rng.choice([0, 1, 1, 2]), 'answers': answers})
    for _ in range(100 * scale):
        prompt = bytes(rng.choice(ALPHA) for _ in range(rng.randrange(0, 60)))
        cases.append({'kind': 'vertical', 'prompt': (bytes([len(prompt)]) + prompt).hex(), 'line': buffer(rng).hex(),
                      'words': [rng.randrange(256), rng.randrange(256), rng.randrange(256), rng.randrange(256),
                                rng.randrange(65536), rng.randrange(65536), rng.randrange(256)]})
    return cases


def main(argv):
    if len(argv) not in (2, 3):
        print(__doc__)
        return 2
    o = Oracle(argv[1])
    scale = int(argv[2]) if len(argv) == 3 else 1
    rng = random.Random(20261219)
    out = []
    for c in make_cases(rng, scale):
        o.fresh()
        c['result'] = getattr(o, c['kind'])(c)
        out.append(c)
    json.dump({'source': 'GAME.OVR / GAME.EXE v1.10 run under unicorn (tools/scripts/pod_menu_helpers_oracle.py)',
               'cases': out}, sys.stdout, separators=(',', ':'))
    sys.stdout.write('\n')
    print('%d cases' % len(out), file=sys.stderr)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
