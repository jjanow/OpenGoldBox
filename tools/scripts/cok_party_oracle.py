#!/usr/bin/env python3
"""Champions of Krynn v1.2: the start menu's Train and K (knighthood) routines run by the program itself (por_emu.py,
unicorn) on made-up 409-byte records, for GoldBox.Core's CokTrainingProgramTests (docs/re/cok-party.md).

Usage (``python3 -P -E``; needs unicorn 2.x; the game files are untrusted data):
    cok_party_oracle.py GAMEDIR [N] > party.json
    cok_party_oracle.py GAMEDIR N hall127 > train-hall127.json   (Train only, hall byte 127 as the scripts' halls)

Modes, N cases each (default 300):
- ``train``: Train tpov_00a4:4d9e (OVR 0x24FA7) on the current record DS:6096 with DS:4B58 (Create's flag) 0 or 1,
  the debug flag DS:7140 0 or 1 and the hall byte at the area +0x550 (DS:4B2C). Trapped: the member pick
  tpov_00a8:36cc (answers S), the bottom-line message root:5d01 (logged with its string's offset), the window
  root:1a66, the member line tpov_00e6:199d, the text root:5563, the yes / no tpov_00fd:177f (the case's answer,
  logged), the message tpov_00e6:1827 (logged), the spell pick tpov_00a8:34ec (the case's picks, logged with the
  more flag it leaves), the dice tpov_00db:1216 (the case's rolls, logged with sides / count). Run for real: the row
  picker tpov_00e6:371e, the HP routine :4b3a with :4789, the class recalculation tpov_00f7:0433, the level text
  tpov_00e6:11c7.
- ``knight``: K tpov_00a4:5812 (OVR 0x25A1B) on the current record: the member pick tpov_00a8:36cc (S), the screen
  calls (root:1280, root:5563) trapped, the line tpov_00fd:03e2 answering from the case's keys (logged with whether its
  option string is the one with C, DS-relative offset of the string copied, never its text), then :567f (with
  tpov_00a4:257c and tpov_00f7:0433) run for real.
- ``advance``: :567f (OVR 0x25888) alone on a knight of order 1 or 2.
Output per case: the inputs, the record bytes changed, DS:713F, the log. Nothing from the game is stored: the records
are random and the output is the program's answers.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_BP, UC_X86_REG_DX, UC_X86_REG_SS  # noqa: E402

REC = 0x199
U00A4, U00A8, U00E6, U00FD, U00DB = 0x20209, 0x26D6B, 0x365A6, 0x3AE3F, 0x33FAB
TRAIN, KNIGHT, ADVANCE = U00A4 + 0x4D9E, U00A4 + 0x5812, U00A4 + 0x567F
CUR, AREA, CREATING, DEBUG, NOTHING = 0x6096, 0x4B2C, 0x4B58, 0x7140, 0x713F
NULLED = [(0xE3, 4), (0x143, 4), (0x147, 52), (0x17F, 4), (0x183, 4)]


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class Oracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            start = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(start, ovr)
        if e.dseg != 0xBC6:
            raise ValueError('not CoK v1.2 (DS %#x)' % e.dseg)
        e.trap_ovr(U00A8 + 0x36CC, self._member)
        e.trap_start(0, 0x5D01, self._message)
        e.trap_start(0, 0x1A66, Emu.ret(8))
        e.trap_start(0, 0x1280, Emu.ret(2))
        e.trap_ovr(U00E6 + 0x199D, Emu.ret(10))
        e.trap_start(0, 0x5563, Emu.ret(12))
        e.trap_ovr(U00FD + 0x177F, self._yesno)
        e.trap_ovr(U00FD + 0x03E2, self._menu)
        e.trap_ovr(U00E6 + 0x1827, self._logged('message', 4))
        e.trap_ovr(U00A8 + 0x34EC, self._pick)
        e.trap_ovr(U00DB + 0x1216, self._dice)

    def _logged(self, name, nbytes):
        def f(e):
            self.log.append([name])
            e.pop_ret(nbytes)
        return f

    def _member(self, e):
        self.log.append(['member'])
        e.pop_ret(0, 1)

    def _message(self, e):
        # root:5d01: which message, by the stack buffer it was copied to (CS:4d15 wrong hall, CS:4cf6 status,
        # CS:4d34 not enough experience); the text is not stored
        self.log.append(['refuse', {0xFFA2: 'hall', 0xFFA6: 'status', 0xFFAB: 'xp'}.get(e.arg(4), e.arg(4))])
        e.pop_ret(8)

    def _yesno(self, e):
        a = self.answers.pop(0) if self.answers else 'N'
        self.log.append(['yesno', a])
        e.pop_ret(10, ord(a))

    def _menu(self, e):
        # tpov_00fd:03e2(var key, 0, 0, 15, 10, 13, options, prompt): options' first letter (C: the order offered)
        so, ss = e.arg(14), e.arg(16)
        n = e.rb(ss * 16 + so, 1)[0]
        first = e.rb(ss * 16 + so + 1, 1).decode('latin-1') if n else ''
        k = self.keys.pop(0) if self.keys else 'E'
        if k == 'C' and first != 'C':
            k = 'E'  # the line takes only the keys it shows
        self.log.append(['menu', first == 'C', k])
        e.pop_ret(22, 0 if k == '0' else ord(k))

    def _pick(self, e):
        # tpov_00a8:34ec(var more, var index, 4, 4): AL the spell, 0 none; more := the case's
        s, more = self.picks.pop(0) if self.picks else (0, 0)
        mo, ms = e.arg(8), e.arg(10)
        e.wb(ms * 16 + mo, [more])
        self.log.append(['pick', s, more])
        e.pop_ret(12, s)

    def _dice(self, e):
        sides, count = e.arg(0) & 0xFF, e.arg(2) & 0xFF
        r = self.rolls.pop(0) if self.rolls else count
        self.log.append(['dice', sides, count, r])
        e.pop_ret(4, r)

    def run(self, case):
        e = self.e
        e.reset_heap()
        self.log = []
        self.answers = list(case.get('answers', []))
        self.keys = list(case.get('keys', []))
        self.picks = [tuple(p) for p in case.get('picks', [])]
        self.rolls = list(case.get('rolls', []))
        data = bytes.fromhex(case['record'])
        rec = e.alloc(REC)
        e.wb(rec[0] * 16, data)
        e.set_dsptr(CUR, rec)
        area = e.alloc(0x600)
        e.set_dsptr(AREA, area)
        e.wb(area[0] * 16 + 0x550, [case.get('hall', 0)])
        e.set_dsb(CREATING, case.get('creating', 0))
        e.set_dsb(DEBUG, case.get('debug', 0))
        e.set_dsb(NOTHING, 0)
        if case['mode'] == 'advance':
            e.call(ADVANCE, rec)
        else:
            e.call(TRAIN if case['mode'] == 'train' else KNIGHT)
        after = e.rb(rec[0] * 16, REC)
        out = dict(case)
        out['changed'] = {'%X' % i: after[i] for i in range(REC) if after[i] != data[i]}
        out['nothing'] = e.dsb(NOTHING)
        out['log'] = self.log
        return out


def xp_table(e):
    return [[struct.unpack('<i', e.rb(e.ds(0x3C65 + row * 99 + 4 * lv), 4))[0] for lv in range(13)] for row in range(10)]


def record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    for off, size in NULLED:
        r[off:off + size] = bytes(size)
    for o in range(0x10, 0x1C):
        r[o] = rng.randrange(3, 19)
    r[0x1C] = rng.choice([0, rng.randrange(0, 101)])
    r[0x19] = rng.choice([rng.randrange(3, 19), rng.randrange(3, 8), rng.randrange(15, 20)])  # Con
    r[0x5A] = rng.choice([rng.randrange(0, 7), 5, 5, 6])                                   # race (5 kender)
    r[0x5C] = rng.choice([0, 1, 2, 3])
    r[0x5D] = rng.randrange(0, 8)
    r[0x5E] = rng.choice([0, 1, 2, 3])
    for k in range(8):
        r[0xF9 + k] = 0
        r[0x101 + k] = rng.choice([0] * 6 + [rng.randrange(1, 10)])
    for k in rng.sample(range(8), rng.choice([1, 1, 2, 2, 3])):
        r[0xF9 + k] = rng.choice([rng.randrange(1, 10), rng.randrange(1, 4), rng.randrange(5, 9)])
    r[0xD6] = max(r[0xF9:0x101])
    r[0xD7] = rng.choice([0, 0, 0, rng.randrange(0, 12)])
    r[0xD8] = rng.choice([0, 0, 0, rng.randrange(1, 4)])
    r[0xD9] = rng.randrange(256)
    r[0x188] = rng.choice([0] * 8 + [rng.randrange(1, 256)])
    r[0x114] = rng.choice([0, 1])
    return r


def train_cases(n, xp, seed, hall=None):
    forced = hall
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = record(rng)
        held = [k for k in range(8) if r[0xF9 + k]]
        k = rng.choice(held)
        row = {0: 1 if r[0x5D] > 4 else 0, 7: {1: 3, 2: 4, 3: 5}.get(r[0x5C], 0), 2: 2, 4: 6, 5: 7 if r[0x5E] == 1 else 8,
               6: 9}.get(k, 0)
        lv = min(r[0xF9 + k], 10)
        want = xp[row][lv + 1] if lv + 1 < 13 else 0
        x = rng.choice([want, want - 1, want + 1, max(0, want) * 2 + 1, rng.randrange(0, 500000),
                        xp[row][min(lv + 2, 12)], want + rng.randrange(0, 5000)])
        r[0x116:0x11A] = struct.pack('<i', max(0, x))
        bits = [2, 2, 8, 16, 32, 1, 4, 16]
        hall = rng.choice([0xFF, 0, bits[k], bits[k] | rng.randrange(256), rng.randrange(256)])
        if forced is not None:
            hall = forced
        creating = 1 if rng.random() < 0.25 else 0
        out.append({'mode': 'train', 'record': r.hex(), 'hall': hall, 'creating': creating,
                    'debug': 1 if rng.random() < 0.15 else 0,
                    'answers': [rng.choice('YYYN')],
                    'picks': [[0, 1]] * rng.randrange(0, 3) + [[rng.randrange(1, 0x6C), 0]],
                    'rolls': [rng.randrange(1, 21) for _ in range(12)]})
    return out


def knight_cases(n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        r = record(rng)
        r[0x100] = rng.choice([0, rng.randrange(1, 10), rng.randrange(3, 10), rng.randrange(4, 10), rng.randrange(4, 10), 0xFF])
        r[0x5C] = rng.choice([1, 1, 2, 2, 3, 0])
        x = rng.choice([12000, 11999, 27000, 26999, 30000, 13000, rng.randrange(0, 400000), rng.randrange(10000, 60000)])
        r[0x116:0x11A] = struct.pack('<i', x)
        near = rng.random() < 0.6
        for i, o in enumerate(range(0x10, 0x1C, 2)):
            low = [12, 9, 13, 9, 10, 3][i] if r[0x5C] == 1 else [15, 10, 13, 12, 15, 3][i]
            r[o] = low + rng.choice([0, 0, 1, 2, -1 if rng.random() < 0.15 else 3]) if near else rng.randrange(3, 19)
        r[0x19] = rng.choice([r[0x18], rng.randrange(3, 20)])
        r[0x11B] = rng.randrange(256)
        r[0x62] = rng.randrange(256)
        r[0x197] = rng.randrange(256)
        out.append({'mode': 'knight', 'record': r.hex(), 'keys': [rng.choice(['C', 'C', 'E', '0'])]})
    return out


def advance_cases(n, seed):
    rng = random.Random(seed)
    out = []
    for c in knight_cases(n, seed):
        r = bytearray.fromhex(c['record'])
        r[0x5C] = rng.choice([1, 2])
        r[0x100] = rng.randrange(1, 12)
        r[0x116:0x11A] = struct.pack('<i', rng.choice([rng.randrange(0, 400000), rng.randrange(0, 60000)]))
        r[0x11B] = rng.randrange(256)
        r[0x62] = rng.choice([rng.randrange(256), r[0x11B]])
        r[0x197] = rng.choice([rng.randrange(256), r[0x62], max(0, r[0x62] - rng.randrange(0, 10))])
        out.append({'mode': 'advance', 'record': r.hex()})
    return out


# ---- the roster entries: Remove tpov_00a4:3b0a, Drop :2668, Add :37a2 ---------------------------------------------
U009E, U011F = 0x1D6DB, 0x4069A
REMOVE, DROP, ADD = U00A4 + 0x3B0A, U00A4 + 0x2668, U00A4 + 0x37A2
HEAD, SIZE = 0x609A, 0x67C


def pstr(e, seg, off):
    n = e.rb(seg * 16 + off, 1)[0]
    return e.rb(seg * 16 + off + 1, n)


class Roster:
    """The party list in the emulator: records chained through +0x17F (offset) / +0x181 (segment), the head DS:609A,
    the current DS:6096, the party size $7F3E = area (DS:4B2C) +0x67C. Messages are logged by kind (which of the
    program's strings the line ends with), never by text."""

    def __init__(self, gamedir):
        self.o = o = Oracle(gamedir)
        self.e = e = o.e
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        u = lambda base, off: bytes(ovr[base + off + 1:base + off + 1 + ovr[base + off]])
        self.ends = [('dump', u(U00A4, 0x262D)), ('relief', u(U00A4, 0x264C)), ('farewell', u(U00A4, 0x2638)),
                     ('paladin', u(U00A4, 0x374C)), ('rangers', u(U00A4, 0x3770)), ('noevil', u(U00A4, 0x378A))]
        e.trap_ovr(U00E6 + 0x1827, self._message)
        e.trap_ovr(U011F + 0x0156, self._logged('icon_free', 2))
        e.trap_ovr(U00A4 + 0x003C, self._logged('dispose', 4))
        e.trap_ovr(U009E + 0x0A80, self._logged('erase', 4))
        e.trap_ovr(U00E6 + 0x07BA, Emu.ret(4))
        e.trap_ovr(U009E + 0x0453, self._list)
        e.trap_ovr(U00FD + 0x1368, self._pickrow)
        e.trap_ovr(U00FD + 0x0C7B, Emu.ret(0))
        e.trap_ovr(U00FD + 0x000F, self._file)
        e.trap_ovr(U009E + 0x11E5, self._load)
        e.trap_ovr(U009E + 0x0817, self._logged('icons', 2))
        e.trap_ovr(U00FD + 0x18A1, Emu.ret(4))
        e.trap_start(0, 0x5D5B, self._logged('pause', 0))
        e.trap_start(0, 0xA69F, self._getmem)
        e.trap_start(0, 0xA6B4, self._logged('freemem', 6))

    def _logged(self, name, nbytes):
        def f(e):
            self.o.log.append([name])
            e.pop_ret(nbytes)
        return f

    def _message(self, e):
        s = pstr(e, e.arg(2), e.arg(0))
        kind = next((k for k, t in self.ends if t and s.endswith(t)), '?')
        self.o.log.append(['message', kind] + ([s[:-len(dict(self.ends)['noevil'])].decode('latin-1')] if kind == 'noevil' else []))
        e.pop_ret(4)

    def _getmem(self, e):
        seg, off = e.alloc(e.arg(0))
        e.uc.reg_write(UC_X86_REG_DX, seg)
        e.pop_ret(2, off)

    def _list(self, e):
        # tpov_009e:0453(var files, var rows): two non-null lists (their nodes are never read: the menu and the
        # file lookup are trapped)
        for k in (0, 4):
            e.wb(e.arg(k + 2) * 16 + e.arg(k), struct.pack('<HH', 0x10, self.dummy))
        e.pop_ret(8)

    def _pickrow(self, e):
        # tpov_00fd:1368(var row, var index, var flag, ...): 20 words; the row pointer is the caller's [BP-0xC]
        k = self.picks.pop(0) if self.picks else None
        if k is None:
            self.o.log.append(['menu', 'E'])
            e.pop_ret(40, ord('E'))
            return
        self.row = k
        seg, off = self.rows[k]
        bp, ss = e.uc.reg_read(UC_X86_REG_BP), e.uc.reg_read(UC_X86_REG_SS)
        e.wb(ss * 16 + ((bp - 0xC) & 0xFFFF), struct.pack('<HH', off, seg))
        self.o.log.append(['menu', k, pstr(e, seg, off)[:1] == b'*'])
        e.pop_ret(40, 0x0D)

    def _file(self, e):
        e.uc.reg_write(UC_X86_REG_DX, self.dummy)
        e.pop_ret(6, 0x20)

    def _load(self, e):
        # LoadChar tpov_009e:11e5(1, 0, buffer, file): the case's record of the row picked
        e.wb(e.arg(6) * 16 + e.arg(4), self.files[self.row])
        self.o.log.append(['load', self.row])
        e.pop_ret(12)

    def party(self, records):
        e = self.e
        ptrs = [e.alloc(REC) for _ in records]
        for (seg, _), r, nxt in zip(ptrs, records, ptrs[1:] + [(0, 0)]):
            b = bytearray(r)
            b[0x17F:0x183] = struct.pack('<HH', nxt[1], nxt[0])
            e.wb(seg * 16, bytes(b))
        e.set_dsptr(HEAD, ptrs[0] if ptrs else (0, 0))
        return ptrs

    def walk(self):
        e = self.e
        seg, off = e.dsptr(HEAD)
        out, cur = [], e.dsptr(CUR)
        while seg or off:
            out.append((seg, off))
            o2, s2 = struct.unpack('<HH', e.rb(seg * 16 + off + 0x17F, 4))
            seg, off = s2, o2
        return out, cur

    def run(self, case):
        e, o = self.e, self.o
        e.reset_heap()
        o.log = []
        o.answers = list(case.get('answers', []))
        self.dummy = e.alloc(0x40)[0]
        area = e.alloc(0x700)
        e.set_dsptr(AREA, area)
        e.wb(area[0] * 16 + SIZE, struct.pack('<H', case['size']))
        recs = [bytes.fromhex(r) for r in case['party']]
        ptrs = self.party(recs)
        cur = case.get('current')
        e.set_dsptr(CUR, ptrs[cur] if cur is not None and cur < len(ptrs) else (0, 0) if cur is None else e.alloc(REC))
        if case['mode'] == 'remove':
            e.call(REMOVE, [case['p1'], case['p2']])
        elif case['mode'] == 'drop':
            e.call(DROP)
        else:
            self.files = [bytes.fromhex(r) for r in case['files']]
            self.rows = []
            for k in range(len(self.files)):
                row = e.alloc(0x29)
                e.wb(row[0] * 16, bytes([6]) + b'ROW%03d' % k)
                self.rows.append(row)
            self.picks = list(case['picks'])
            e.call(ADD)
        members, cur = self.walk()
        index = {p: i for i, p in enumerate(ptrs)}
        out = dict(case)
        # members: the case's party index of each record listed, or -1 for one Add brought in (then its record's
        # name and +0x137); the current the same way (None: none)
        out['members'] = [index.get(p, -1) for p in members]
        out['joined'] = [[e.rb(s * 16, 16).hex(), e.rb(s * 16 + 0x137, 1)[0]] for s, f in members if (s, f) not in index]
        out['current'] = index.get(cur, -1) if cur != (0, 0) else None
        out['current_in'] = case.get('current')
        out['size_after'] = struct.unpack('<H', e.rb(area[0] * 16 + SIZE, 2))[0]
        out['log'] = o.log
        return out


def roster_record(rng):
    r = bytearray(rng.randrange(256) for _ in range(REC))
    for off, size in NULLED:
        r[off:off + size] = bytes(size)
    name = ''.join(rng.choice('ABCDE') for _ in range(rng.choice([1, 2, 3])))
    r[0:16] = bytes([len(name)]) + name.encode() + bytes(15 - len(name))
    r[0xE7] = rng.choice([0, 0, 0, 0x80, rng.randrange(256)])
    r[0xFC] = rng.choice([0, 0, 0, 1, rng.randrange(256)])
    r[0xFD] = rng.choice([0, 0, 1, 1, rng.randrange(256)])
    r[0x10A] = rng.choice(list(range(9)) + [rng.randrange(256)])
    r[0x115] = rng.choice([0, 1, 2])
    r[0x137] = rng.choice([0xFF, rng.randrange(8)])
    r[0x189] = rng.choice([0, 0, 1, rng.randrange(256)])
    return r


def roster_cases(n, seed):
    rng = random.Random(seed)
    out = []
    for _ in range(n):
        party = [roster_record(rng) for _ in range(rng.choice([0, 1, 2, 3, 5, 6, 7, 8]))]
        size = rng.choice([len(party), len(party), rng.randrange(0, 10)])
        cur = rng.choice([None] + list(range(len(party))) * 2 + [len(party)]) if party else None
        out.append({'mode': 'remove', 'party': [r.hex() for r in party], 'size': size, 'current': cur,
                    'p1': rng.choice([0, 1]), 'p2': rng.choice([0, 1])})
    for _ in range(n):
        party = [roster_record(rng) for _ in range(rng.choice([1, 2, 3, 6]))]
        out.append({'mode': 'drop', 'party': [r.hex() for r in party], 'size': len(party),
                    'current': rng.randrange(len(party)), 'answers': [rng.choice('YYN'), rng.choice('YYN')]})
    for _ in range(n):
        party = [roster_record(rng) for _ in range(rng.choice([0, 0, 1, 2, 3, 4, 5, 6, 7]))]
        files = [roster_record(rng) for _ in range(rng.choice([1, 2, 4, 6]))]
        for f in files:
            if party and rng.random() < 0.2:  # the same name and +0x115 as a member: already in
                m = rng.choice(party)
                f[0:16], f[0x115] = m[0:16], m[0x115]
        picks = [rng.randrange(len(files)) for _ in range(rng.choice([1, 2, 3, 5, 8]))]
        out.append({'mode': 'add', 'party': [r.hex() for r in party], 'files': [r.hex() for r in files],
                    'size': rng.choice([len(party), len(party), rng.randrange(0, 9)]), 'current': 0 if party else None,
                    'picks': picks})
    return out


def main():
    if len(sys.argv) > 3 and sys.argv[3] == 'roster':
        r = Roster(sys.argv[1])
        cases = roster_cases(int(sys.argv[2]), 0x3B0A)
        json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00a4:3b0a, :2668, :37a2', 'cases': [r.run(c) for c in cases]},
                  sys.stdout, separators=(',', ':'))
        return
    gamedir = sys.argv[1]
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    o = Oracle(gamedir)
    xp = xp_table(o.e)
    if len(sys.argv) > 3 and sys.argv[3] == 'hall127':
        # Train only, in the scripts' training halls: ECL1 blocks 16-18 store 127 into $7EA8 before PROGRAM 0
        cases = train_cases(n, xp, 0x7EA8, hall=0x7F)
    else:
        cases = train_cases(n, xp, 0x4D9E) + knight_cases(n, 0x5812) + advance_cases(n, 0x567F)
    out = [o.run(c) for c in cases]
    # the tables the routines read (dice DS:0B6E-0B89; class bits, XP rows, Con table and the recalculation's tables
    # in DS:3000-47FF), as cok_recalc_oracle.py dumps them
    json.dump({'program': 'CoK v1.2 GAME.OVR tpov_00a4:4d9e, :5812, :567f', 'dice_base': 0xB6E,
               'dice': o.e.rb(o.e.ds(0xB6E), 0x1C).hex(), 'ds_base': 0x3000, 'ds': o.e.rb(o.e.ds(0x3000), 0x1800).hex(),
               'cases': out}, sys.stdout, separators=(',', ':'))


if __name__ == '__main__':
    main()
