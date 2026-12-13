#!/usr/bin/env python3
"""Pools of Darkness v1.10: the text routines run by the program itself (por_emu.py, unicorn), for GoldBox.Core's
PodTextTests (docs/re/pod-art.md section 8).

Usage (inputs are untrusted data: run it from outside the game folder; unicorn comes from the user site-packages):
    python3 -P -E pod_text_oracle.py GAMEDIR OUT.json

Four parts, every string, font and box made up here (nothing from the game is stored):
- 'glyphs': the glyph routine root:49cf in VGA mode (DS:8834 = 2) with its pixel loop root:5996 running, on a random
  256-glyph font at DS:9D86: per case the arguments and the SHA-256 of the 64,000-byte screen at A000:0 after the call
  (the screen starts at 0xEE).
- 'print': the text window print root:4c88 (box, colours, clear flag, cursor DS:9D92 / DS:9D93, typing flag DS:8815
  with the delay byte +0x11 of the global area [DS:87F8]) on random texts. Trapped and logged in order: the glyph
  routine (column, row, character, count, background, foreground, upper-case flag), the box clear root:56f7, the page
  prompt root:5715 (returns at once), Delay root:76ac; the key flush
  root:6a11 after the page returns at once. Then the cursor after, or 'hung' (glyph or instruction limit).
- 'strings': the string at a cell root:4b44 (trapped glyphs).
- 'page': the page prompt root:5715 itself (the prompt's characters stored as 0), with the glyph routine trapped, the key read root:6887 stubbed to
  answer Return (the prompt's key set CS:0B0E = Return, Escape), DS:C5C5 = 0, the box clear trapped.
- 'menus': the menu line tpov_0108:025a, a nested procedure, run on a made-up parent frame: the line (a Pascal
  string at bp-0x288, its length copied to bp-0x150), first column bp-0x151, row bp-0x187, entry ranges bp-0x17b + 2k / bp-0x17a + 2k,
  the current entry, colours DS:AB36 / DS:AB38. Trapped: the glyph routine and CLEARBOX root:1637. Then the entry
  range builder tpov_0108:0135 on the same line ('built': each entry's first and last, the count, the '@' entry).
"""
import hashlib
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402

GLYPH, STRING, PRINT = 0x49CF, 0x4B44, 0x4C88          # root
CLEAR, PAGE, DELAY, CLEARBOX = 0x56F7, 0x5715, 0x76AC, 0x1637
HIDE, SHOW, FLUSH, KEY = 0x6E21, 0x6E00, 0x6A11, 0x6887  # mouse hide / show, key flush (670:311), key read (670:187)
MENU_LINE = 0x39419 + 0x25A                              # GAME.OVR offset of tpov_0108:025a
MENU_RANGES = 0x39419 + 0x135                            # tpov_0108:0135
LIMIT_EXTRA = 600

WORDCHARS = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789'
DELIMS = '!,-.:;?'


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


def make_text(rng, n):
    out = []
    while len(out) < n:
        r = rng.random()
        if r < 0.6:
            out.extend(rng.choice(WORDCHARS) for _ in range(rng.randint(1, 12)))
        elif r < 0.8:
            out.extend(' ' * rng.randint(1, 3))
        elif r < 0.95:
            out.extend(rng.choice(DELIMS) for _ in range(rng.randint(1, 3)))
        else:
            out.append(chr(rng.choice([0x40, 0x5F, 0x60, 0x7B, 0x7E, 0x80, 0xE9, 0xFF, 0x01])))
    return ''.join(out[:n]).encode('latin-1')


class Oracle:
    def __init__(self, game):
        self.e = e = Emu(open(find(game, 'GAME.EXE'), 'rb').read(), open(find(game, 'GAME.OVR'), 'rb').read())
        if e.dseg != 0x9E7:
            raise SystemExit('not PoD v1.10 (data segment %#x)' % e.dseg)
        self.trap_glyph = True
        self.events = []
        self.glyphs = 0
        self.limit = 0
        self.hung = False
        e.trap_start(0, GLYPH, self._glyph)
        e.trap_start(0, CLEAR, self._clear)
        e.trap_start(0, CLEARBOX, self._clearbox)
        e.trap_start(0, PAGE, self._page)
        e.trap_start(0, DELAY, self._delay)
        e.trap_start(0, HIDE, Emu.ret(0))
        e.trap_start(0, SHOW, Emu.ret(0))
        e.trap_start(0, FLUSH, Emu.ret(0))
        e.trap_start(0, KEY, Emu.ret(0, 0x0D))
        self.buf = e.alloc(0x200)
        self.font = e.alloc(0x800)
        self.globals = e.alloc(0x400)
        e.set_dsptr(0x87F8, self.globals)
        e.set_dsb(0x8834, 2)  # VGA

    def _glyph(self, e):
        if not self.trap_glyph:
            return
        # pushed: column, row, foreground, background, count, character, upper-case flag
        flag, ch, count, bg, fg, row, col = (e.arg(2 * k) & 0xFF for k in range(7))
        self.events.append(['g', col, row, ch, count, bg, fg, flag])
        self.glyphs += 1
        if self.glyphs >= self.limit:
            e.uc.emu_stop()
            self.hung = True
            return
        e.pop_ret(14)

    def _clear(self, e):
        y1, x1, y0, x0 = (e.arg(2 * k) & 0xFF for k in range(4))
        self.events.append(['c', x0, y0, x1, y1])
        e.pop_ret(8)

    def _clearbox(self, e):
        y1, x1, y0, x0 = (e.arg(2 * k) & 0xFF for k in range(4))
        self.events.append(['b', x0, y0, x1, y1])
        e.pop_ret(8)

    def _page(self, e):
        self.events.append(['p'])
        e.pop_ret(0)

    def _delay(self, e):
        self.events.append(['d', e.arg(0)])
        e.pop_ret(2)

    def glyph(self, font, args):
        e = self.e
        e.wb(self.font[0] * 16, font)
        e.set_dsptr(0x9D86, self.font)
        e.wb(0xA0000, b'\xee' * 64000)
        self.trap_glyph = False
        try:
            e.call((0, GLYPH), args)
        finally:
            self.trap_glyph = True
        return hashlib.sha256(e.rb(0xA0000, 64000)).hexdigest()

    def print_(self, box, fg, bg, clear, cursor, typing, speed, s):
        e = self.e
        seg, off = self.buf
        e.wb(seg * 16 + off, bytes([len(s)]) + s)
        e.set_dsb(0x9D92, cursor[0])
        e.set_dsb(0x9D93, cursor[1])
        e.set_dsb(0x8815, typing)
        e.wb(self.globals[0] * 16 + 0x11, [speed])
        self.events, self.glyphs, self.limit, self.hung = [], 0, len(s) + LIMIT_EXTRA, False
        x0, y0, x1, y1 = box
        try:
            e.call((0, PRINT), (x0, y0, x1, y1, fg, bg, clear, seg, off), limit=20_000_000)
        except RuntimeError:
            self.hung = True
        return {'box': list(box), 'fg': fg, 'bg': bg, 'clear': clear, 'cursor': list(cursor), 'typing': typing,
                'speed': speed, 'text': s.hex(), 'events': self.events, 'hung': self.hung,
                'after': None if self.hung else [e.dsb(0x9D92), e.dsb(0x9D93)]}

    def string(self, col, row, fg, bg, s):
        e = self.e
        seg, off = self.buf
        e.wb(seg * 16 + off, bytes([len(s)]) + s)
        self.events, self.glyphs, self.limit, self.hung = [], 0, 10_000, False
        e.call((0, STRING), (col, row, fg, bg, seg, off))
        return {'col': col, 'row': row, 'fg': fg, 'bg': bg, 'text': s.hex(), 'events': self.events}

    def page(self):
        e = self.e
        self.events, self.glyphs, self.limit, self.hung = [], 0, 10_000, False
        e.set_dsb(0xC5C5, 0)
        e.call((0x47F, PAGE - 0x47F0), ())  # its segment: 531e reads the key set at CS:0B0E
        # the prompt's characters are the program's text: logged as glyph events only, its length kept
        return {'events': [ev if ev[0] != 'g' or ev[4] != 1 else ev[:3] + [0] + ev[4:] for ev in self.events],
                'promptLength': e.dsb(0xE12)}

    def menu(self, line, col, row, ranges, current, normal, lit):
        e = self.e
        bp = 0xC000
        base = STACKSEG * 16 + bp
        e.wb(base - 0x300, bytes(0x300))
        e.wb(base - 0x150, [len(line)])
        e.wb(base - 0x288, [len(line)])  # the line is a Pascal string at bp-0x288; the menu copies its length to bp-0x150
        e.wb(base - 0x288 + 1, line)
        e.wb(base - 0x151, [col])
        e.wb(base - 0x187, [row])
        for k, (a, b) in enumerate(ranges):
            e.wb(base - 0x17B + 2 * k, [a, b])
        e.set_dsb(0xAB36, normal)
        e.set_dsb(0xAB38, lit)
        self.events, self.glyphs, self.limit, self.hung = [], 0, 10_000, False
        e.call(MENU_LINE, (current, bp), sp=0xB000)
        line_events = self.events
        # then the range builder on the same line: entry k (1-based) at bp-0x17b + 2k, the count at bp-0x17a, the
        # '@' entry at bp-0x188
        e.call(MENU_RANGES, (bp,), sp=0xB000)
        count = e.rb(base - 0x17A, 1)[0]
        built = [list(e.rb(base - 0x17B + 2 * k, 2)) for k in range(1, count + 1)]
        self.events = line_events
        return {'built': built, 'count': count, 'breakEntry': e.rb(base - 0x188, 1)[0],
'line': line.hex(), 'col': col, 'row': row, 'ranges': [list(r) for r in ranges], 'current': current,
                'normal': normal, 'lit': lit, 'events': self.events}


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = Oracle(argv[1])
    rng = random.Random(1761)
    font = bytes(rng.randrange(256) for _ in range(0x800))
    glyphs = []
    for _ in range(150):
        args = [rng.choice([rng.randrange(0, 40), rng.randrange(0, 50)]), rng.choice([rng.randrange(0, 25), 24, 25]),
                rng.randrange(256), rng.randrange(256), rng.choice([0, 1, 1, 2, 5]), rng.randrange(256),
                rng.randint(0, 1)]
        glyphs.append({'args': args, 'sha256': o.glyph(font, args)})
    prints = []
    boxes = [(1, 17, 38, 22), (23, 1, 38, 21), (1, 21, 38, 22), (2, 5, 37, 22), (1, 1, 38, 22)]
    for k in range(400):
        box = tuple(rng.randint(0, 45) for _ in range(4)) if k % 10 == 0 else rng.choice(boxes)
        x0, y0, x1, y1 = box
        cursor = (rng.randint(x0, max(x0, x1) + 1), rng.randint(y0, max(y0, y1) + 1)) if rng.random() < 0.8 else \
            (rng.randint(0, 60), rng.randint(0, 30))
        cursor = (cursor[0] & 0xFF, cursor[1] & 0xFF)
        n = rng.choice([0, 1, 2, rng.randint(1, 40), rng.randint(40, 254), rng.randint(200, 255), 255, 254])
        prints.append(o.print_(box, rng.choice([10, 13, 14, 15]), rng.choice([0, 0, 0, 1, 4]), rng.randint(0, 1),
                               cursor, rng.randint(0, 1), rng.randrange(0, 6), make_text(rng, n)))
    prints.append(o.print_((1, 17, 38, 22), 10, 0, 1, (1, 17), 1, 2, (b'A' * 37 + b' ') * 6 + b'X'))
    prints.append(o.print_((1, 17, 38, 22), 10, 0, 1, (1, 17), 1, 2, (b'LONG TEST TEXT FOR THE PRINT ' * 9)[:255]))
    prints.append(o.print_((1, 17, 38, 22), 10, 0, 1, (1, 17), 1, 2, (b'LONG TEST TEXT FOR THE PRINT ' * 9)[:254]))
    strings = []
    for _ in range(100):
        strings.append(o.string(rng.randrange(0, 45), rng.randrange(0, 45), rng.randrange(16), rng.randrange(16),
                                make_text(rng, rng.choice([0, 1, rng.randint(1, 50)]))))
    # the page prompt itself (its own trap is lifted for this call)
    o.e.traps[PAGE] = lambda em: None
    page = o.page()
    menus = []
    for _ in range(150):
        words = [rng.choice(['Yes', 'No', 'Area', 'Cast', 'View', 'Exit', 'PREV', 'nEXT', '1st', 'Look', 'Go'])
                 for _ in range(rng.randint(1, 7))]
        line = b''
        ranges = []
        for w in words:
            if rng.random() < 0.08:
                line += b'@'
            start = len(line) + 1
            line += w.encode() + b' '
            ranges.append((start, len(line) - 1))
        line = line[:rng.choice([len(line), len(line) - 1, rng.randint(0, len(line))])]
        menus.append(o.menu(line, rng.choice([0, 0, 1, 5, 30]), rng.choice([24, 24, 23, 0]), ranges,
                            rng.randrange(0, len(ranges) + 1), rng.choice([10, 10, 2]), rng.choice([15, 15, 0, 9])))
    hung = sum(c['hung'] for c in prints)
    with open(argv[2], 'w') as f:
        json.dump({'program': 'PoD v1.10 GAME.EXE / GAME.OVR', 'font': font.hex(), 'glyphs': glyphs,
                   'print': prints, 'strings': strings, 'page': page, 'menus': menus}, f, separators=(',', ':'))
    print(len(glyphs), 'glyphs,', len(prints), 'prints (%d hung),' % hung, len(strings), 'strings,', len(menus),
          'menus')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
