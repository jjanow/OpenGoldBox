#!/usr/bin/env python3
"""Pools of Darkness v1.10: the text input routines of root segment 047F run by the program itself (por_emu.py,
unicorn), for GoldBox.Core's PodInputTests (docs/re/pod-start-menu.md section 12).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_input_oracle.py GAMEDIR OUT.json

Every prompt and key script is made up here (nothing from the game is stored). The routines run in their own segment
(047F, base 0x47F0: they read CS:070F, CS:09EA, CS:0B0E). Trapped: the glyph routine root:49cf (logged: column, row,
character, count, background, foreground, upper-case flag), the mouse hide / show root:6e21 / root:6e00, the key reads
root:771d (CRT ReadKey) and root:6887 (answers from the case's script; when the script runs out the run stops and is
marked 'out'), the mouse state root:6e42 (buttons from the case's list).
- 'line': root:4f01(result, prompt, fg, bg, maxLen): the events, the keys used, the result string; DS:880E (the demo
  flag) 0 or 1.
- 'number': root:51fa(prompt, fg, bg, maxLen) (line input until a number is read): the events, keys used, the value
  (DX:AX), DS:B16D after.
- 'key': root:531e(fg, bg, prompt): the events, keys used, mouse polls used (DS:C5C5 0 or 1).
- 'device': root:6887 (keys while busy) with no key waiting and the mouse (DS:C5C4) or joystick (DS:C60C) present, so
  its nested readers root:67e8 (mouse) / root:6735 (joystick) run: KeyPressed root:770b answers from the case's list
  (then 0), the mouse state root:6e42 and the joystick read root:72ed (direction byte, buttons word) from the case's
  polls; the key byte returned (the parent's key byte starts as the stack's 0xEE), polls used, DS:C5C5 after.
- 'str': root:57a2(b), Str of a byte, for every byte: the answer.
- 'blank': root:5524(x0, y0, x1, y1, colour) in VGA (DS:8834 = 2) on a screen of 0xEE: SHA-256 of A000:0000..FFFF.
"""
import hashlib
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402

SEG = 0x47F
LINE, NUMBER, KEYPROMPT, BLANK = 0x4F01, 0x51FA, 0x531E, 0x5524   # root
GLYPH, HIDE, SHOW, READKEY, KEY, MOUSE = 0x49CF, 0x6E21, 0x6E00, 0x771D, 0x6887, 0x6E42
KEYPRESSED, JOYSTICK = 0x770B, 0x72ED


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, game):
        self.e = e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
        if e.dseg != 0x9E7:
            raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.trap_glyph = True
        e.trap_start(0, GLYPH, self._glyph)
        e.trap_start(0, HIDE, Emu.ret(0))
        e.trap_start(0, SHOW, Emu.ret(0))
        e.trap_start(0, READKEY, self._key)
        e.trap_start(0, KEY, self._key)
        e.trap_start(0, MOUSE, self._mouse)
        e.trap_start(0, KEYPRESSED, self._pressed)
        e.trap_start(0, JOYSTICK, self._joystick)
        self.pressed, self.npressed, self.device = [], 0, False
        self.buf = e.alloc(0x200)
        self.res = e.alloc(0x200)
        e.set_dsb(0x8834, 2)  # VGA

    def _glyph(self, e):
        if not self.trap_glyph:
            return
        flag, ch, count, bg, fg, row, col = (e.arg(2 * k) & 0xFF for k in range(7))
        self.events.append([col, row, ch, count, bg, fg, flag])
        e.pop_ret(14)

    def _key(self, e):
        if self.used >= len(self.keys):
            self.out = True
            e.uc.emu_stop()
            return
        k = self.keys[self.used]
        self.used += 1
        e.pop_ret(0, k)

    def _pressed(self, e):
        v = self.pressed[self.npressed] if self.npressed < len(self.pressed) else 0
        self.npressed += 1
        e.pop_ret(0, v)

    def _joystick(self, e):
        # pushed: &buttons (far), &direction (far); the routine pops 8 bytes
        doff, dseg, boff, bseg = e.arg(0), e.arg(2), e.arg(4), e.arg(6)
        d, b = self.buttons[self.polls] if self.polls < len(self.buttons) else (0xFF, 0)
        self.polls += 1
        e.wb(dseg * 16 + doff, [d])
        e.wb(bseg * 16 + boff, struct.pack('<H', b))
        e.pop_ret(8)

    def _mouse(self, e):
        if self.device:
            off, seg = e.arg(8), e.arg(10)
            b = self.buttons[self.polls] if self.polls < len(self.buttons) else 0
            self.polls += 1
            e.wb(seg * 16 + off, struct.pack('<H', b))
            e.pop_ret(12)
            return
        # pushed: &buttons, &x, &y (far pointers); the routine pops 12 bytes
        off, seg = e.arg(8), e.arg(10)
        b = self.buttons[self.polls] if self.polls < len(self.buttons) else 0
        self.polls += 1
        e.wb(seg * 16 + off, struct.pack('<H', b))
        e.pop_ret(12)

    def _run(self, off, args):
        self.events, self.used, self.out, self.polls = [], 0, False, 0
        try:
            return self.e.call((SEG, off - SEG * 16), args, limit=5_000_000)
        except RuntimeError:
            if not self.out:
                raise
            return None

    def _prompt(self, s):
        seg, off = self.buf
        self.e.wb(seg * 16 + off, bytes([len(s)]) + s)
        return seg, off

    def line(self, prompt, fg, bg, maxlen, keys, demo):
        e = self.e
        self.keys = keys
        e.set_dsb(0x880E, demo)
        pseg, poff = self._prompt(prompt)
        rseg, roff = self.res
        e.wb(rseg * 16 + roff, b'\xee' * 64)
        self._run(LINE, (rseg, roff, pseg, poff, fg, bg, maxlen))
        r = e.rb(rseg * 16 + roff, 41)
        return {'prompt': prompt.hex(), 'fg': fg, 'bg': bg, 'maxLen': maxlen, 'demo': demo, 'keys': bytes(keys).hex(),
                'used': self.used, 'out': self.out, 'events': self.events,
                'result': None if self.out else r[1:1 + r[0]].hex()}

    def number(self, prompt, fg, bg, maxlen, keys):
        e = self.e
        self.keys = keys
        e.set_dsb(0x880E, 0)
        e.set_dsb(0xB16D, 0xEE)
        pseg, poff = self._prompt(prompt)
        r = self._run(NUMBER, (pseg, poff, fg, bg, maxlen))
        return {'prompt': prompt.hex(), 'fg': fg, 'bg': bg, 'maxLen': maxlen, 'keys': bytes(keys).hex(),
                'used': self.used, 'out': self.out, 'events': self.events,
                'value': None if self.out else r[0] | r[1] << 16, 'index': e.dsb(0xB16D)}

    def key(self, prompt, fg, bg, keys, mouse, buttons):
        e = self.e
        self.keys, self.buttons = keys, buttons
        e.set_dsb(0xC5C5, mouse)
        pseg, poff = self._prompt(prompt)
        self._run(KEYPROMPT, (fg, bg, pseg, poff))
        return {'prompt': prompt.hex(), 'fg': fg, 'bg': bg, 'mouse': mouse, 'buttons': buttons,
                'keys': bytes(keys).hex(), 'used': self.used, 'polls': self.polls, 'out': self.out,
                'events': self.events}

    def device_key(self, mouse, pressed, polls, keys):
        e = self.e
        self.keys, self.pressed, self.npressed, self.buttons = keys, pressed, 0, polls
        e.set_dsb(0xC5C4, mouse)
        e.set_dsb(0xC60C, 0 if mouse else 1)
        e.set_dsb(0xC5C5, 0xEE)
        e.set_dsb(0x880E, 0)
        e.set_dsb(0x92A8, 5)    # sound off: Ctrl-S / Ctrl-U do no sound work
        self.device = True
        keytrap = e.traps[KEY]
        e.traps[KEY] = lambda em: None
        self.events, self.used, self.out, self.polls = [], 0, False, 0
        try:
            r = e.call((0x670, KEY - 0x6700), (), limit=5_000_000)   # its segment: CS:0167 is read
        finally:
            self.device = False
            e.traps[KEY] = keytrap
        return {'mouse': mouse, 'pressed': pressed, 'polls': polls, 'keys': bytes(keys).hex(), 'used': self.used,
                'polled': self.polls, 'key': None if r is None else r[0] & 0xFF, 'c5c5': e.dsb(0xC5C5)}

    def blank(self, x0, y0, x1, y1, colour):
        e = self.e
        e.wb(0xA0000, b'\xee' * 0x10000)
        self._run(BLANK, (x0, y0, x1, y1, colour))
        return {'args': [x0, y0, x1, y1, colour], 'sha256': hashlib.sha256(e.rb(0xA0000, 0x10000)).hexdigest()}


def text(rng, n):
    return bytes(rng.choice([rng.randint(0x20, 0x7E), rng.randint(0x41, 0x5A), rng.randrange(256)]) for _ in range(n))


TYPED = [0x41, 0x61, 0x7A, 0x5A, 0x30, 0x39, 0x21, 0x2E, 0x5F, 0x7B, 0x7F, 0x80, 0xE9, 0x01, 0x09, 0x1F, 0x5B, 0x60]
SCANS = [0x47, 0x48, 0x49, 0x4B, 0x4C, 0x20, 0x4D, 0x4F, 0x50, 0x51, 0x52, 0x3B, 0x1C, 0x0D, 0x53]


def line_keys(rng, n):
    keys = []
    for _ in range(n):
        r = rng.random()
        if r < 0.45:
            keys.append(rng.randint(0x21, 0x7A))
        elif r < 0.6:
            keys.append(0x20)
        elif r < 0.75:
            keys.append(8)
        elif r < 0.88:
            keys += [0, rng.choice(SCANS)]
        else:
            keys.append(rng.choice(TYPED + [rng.randrange(256)]))
    return keys


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = Oracle(argv[1])
    rng = random.Random(1764)
    lines = []
    for k in range(300):
        n = rng.choice([0, 1, 5, rng.randint(0, 40), 40])
        keys = line_keys(rng, rng.choice([0, 1, 3, rng.randint(0, 30), rng.randint(30, 60)]))
        keys.append(rng.choice([13, 13, 27]))
        if k % 25 == 0:
            keys = keys[:-1]          # no end key: runs out
        maxlen = rng.choice([0, 1, 3, 10, 15, 40, rng.randint(0, 50), 255])
        lines.append(o.line(text(rng, n), rng.randrange(16), rng.randrange(16), maxlen, keys,
                            1 if k % 20 == 7 else 0))
    numbers = []
    for k in range(200):
        keys = []
        for _ in range(rng.choice([1, 1, 2, 3])):
            kind = rng.random()
            if kind < 0.5:
                d = ''.join(rng.choice('0123456789') for _ in range(rng.randint(0, 9)))
            elif kind < 0.7:
                d = ''.join(rng.choice('0123456789') for _ in range(rng.randint(9, 14)))
            elif kind < 0.8:
                d = rng.choice(['2147483647', '2147483648', '4294967295', '4294967296', '9999999999', '0000000001'])
            else:
                d = ''.join(rng.choice('0123456789-+ aZ.') for _ in range(rng.randint(1, 8)))
            keys += [ord(c) for c in d]
            if rng.random() < 0.2:
                keys += [8, rng.choice([0x31, 0x20])]
            keys.append(rng.choice([13, 13, 13, 27]))
        if k % 20 == 0:
            keys = keys[:-1]
        numbers.append(o.number(text(rng, rng.choice([0, 10, rng.randint(0, 40)])), rng.randrange(16),
                                rng.randrange(16), rng.choice([0, 3, 5, 9, 10, 12, 40]), keys))
    keyps = []
    for k in range(100):
        keys = [rng.choice([0x41, 0x20, 0, 0x0A, 0x8D, 0x9B]) for _ in range(rng.choice([0, 0, 1, 4]))]
        if k % 10 != 9:
            keys.append(rng.choice([13, 27]))
        mouse = rng.randint(0, 1)
        buttons = [rng.choice([1, 2, 3]) for _ in range(rng.choice([0, 0, 1, 3]))]
        keyps.append(o.key(text(rng, rng.choice([0, 1, rng.randint(0, 40), 40])), rng.randrange(16),
                           rng.randrange(16), keys, mouse, buttons))
    strs = []
    rseg, roff = o.res
    for b in range(256):
        o.e.wb(rseg * 16 + roff, b'\xee' * 8)
        o._run(0x57A2, (rseg, roff, b))
        r = o.e.rb(rseg * 16 + roff, 8)
        strs.append(r[1:1 + r[0]].decode('latin-1'))
    devices = []
    for k in range(200):
        mouse = k % 2
        n = rng.choice([0, 0, 1, 3])
        if mouse:
            polls = [0] * n + [rng.choice([1, 2, 3, 1, 2])]
        else:
            polls = [(rng.choice([8, 9, 0xFF]), 0) for _ in range(n)] + \
                [rng.choice([(rng.randrange(8), rng.choice([0, 1, 2])), (rng.choice([8, 0xFF]), rng.choice([1, 2, 3]))])]
        pressed = [0] * (len(polls) - 1) + ([0, 1] if k % 7 == 3 else [0, 0]) if k % 5 else [0] * len(polls) + [0]
        if k % 11 == 5:
            pressed = [0] * rng.randint(0, len(polls) - 1) + [1, 1]
        devices.append(o.device_key(mouse, pressed, polls, [rng.choice([0x41, 0x0D, 0x20])]))
    blanks = []
    fixed = [(0, 24, 39, 24, 0), (1, 1, 38, 22, 0), (0, 0, 39, 24, 7), (21, 24, 39, 24, 0), (5, 3, 5, 3, 15)]
    for k in range(100):
        if k < len(fixed):
            a = fixed[k]
        else:
            x0, y0 = rng.randint(0, 39), rng.randint(0, 24)
            a = (x0, y0, rng.randint(x0, 39), rng.randint(y0, 24), rng.randrange(256))
        blanks.append(o.blank(*a))
    with open(argv[2], 'w') as f:
        json.dump({'program': 'PoD v1.10 GAME.EXE / GAME.OVR', 'line': lines, 'number': numbers, 'key': keyps, 'device': devices, 'str': strs,
                   'blank': blanks}, f, separators=(',', ':'))
    print(len(lines), 'lines (%d out),' % sum(c['out'] for c in lines), len(numbers), 'numbers (%d out),'
          % sum(c['out'] for c in numbers), len(keyps), 'key prompts,', len(blanks), 'blanks')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
