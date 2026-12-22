#!/usr/bin/env python3
"""Death Knights of Krynn v1.10: the save, load, vault and monster-file routines of tpov_005a run
by the program itself (por_emu.py, unicorn) on a made-up disk, for GoldBox.Core's DkkSaveProgramTests (docs/re/dkk-save.md).

    python3 -P -E dkk_save_oracle.py GAMEDIR OUT.json

Parts:
- ``save``: the writer :2808 with the member writer :0abc, the roster erase :09dc and the vault step (:2e1d, :302d) real; every
  file on the disk after it. Two saves in a row, so that the second letter meets the first's vault.
- ``load``: the loader :1ef0 ("own save") with LoadChar :10d7, the join :1d90 and the roster erase real, on the files of a made-up
  save; what memory, the members and the disk hold after it.
- ``vault``: the reader :2e1d and the writer :302d.
- ``monster``: the monster loader :19a2; the DAX read root:68e3 answers made-up blocks.
- ``scan``: Add's lists :0342 with the scan :0000 real, own files and Champions'; FindFirst / FindNext walk the disk in memory.
Trapped: the disk gate :0443 (yes), menus tpov_00e9:0f1b (scripted), the file routines of the run-time library (a disk in
memory), DiskFree (plenty), GetMem / FreeMem, the recalculations (logged), art and map loads (logged), drawing.
Records, cells and items are random bytes: nothing from the game is stored.
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX  # noqa: E402

CHAR, CASTER, ITEM, EFF = 0xD8, 0xDC, 0x3F, 9
HEAD, CUR, G, V, T = 0xA2C6, 0xA2C2, 0x8C2D, 0x8C31, 0x8C35
EFFECTS, ITEMS, NEXT, COMBAT, WIZ, SLOT = 0x3A, 0x7D, 0xB9, 0xBD, 0xC2, 0x72
MODE, PREV, SPEED, PICS, ANIM, DISK, POS, WALLS = 0x8C4E, 0x8C4F, 0x8C3D, 0x8C52, 0x8C54, 0x98A2, 0xC073, 0xC078
POOL, TREASURE, TAIL, CHANGED, VSLOT, IORESULT = 0xBE58, 0xBE64, 0xFB7A, 0xFB78, 0xFB79, 0xFB92
FOLDER, CHAMPIONS, OWN, EXT = 0x98A4, 0x99A4, 0xC468, 0xC0F8
RECALCS = [(0xCF, 0x0E46, 4, 'stat'), (0xC5, 0x16D8, 6, 'strength'), (0xE5, 0x050B, 4, 'class')]


class Oracle:
    def __init__(self, game):
        self.e = e = Emu(open(os.path.join(game, 'START.EXE'), 'rb').read(), open(os.path.join(game, 'GAME.OVR'), 'rb').read())
        if e.dseg != 0xBCE:
            raise SystemExit('not Death Knights v1.10 (data segment %#x)' % e.dseg)
        self.u = {q: fo for fo, _, q in e.units}
        self.disk, self.open, self.names, self.log, self.answers = {}, {}, {}, [], []
        s, o = e.trap_start, lambda p, off, fn: e.trap_ovr(self.u[p] + off, fn)
        o(0x5A, 0x0443, Emu.ret(0, 1))
        o(0x5A, 0x078F, self.say('icon', 2, 1))
        o(0x10B, 0x016F, self.say('art', 8, 2))
        o(0xE9, 0x00CB, Emu.ret(2))
        o(0xE9, 0x145D, Emu.ret(0))
        o(0xE9, 0x0F1B, self._menu)
        o(0xF2, 0x0712, self.say('bigpic', 2, 1))
        o(0xF7, 0x111B, self.say('map', 2, 1))
        o(0xF7, 0x0EC5, self.say('walls', 4, 2))
        for p, off, n, name in RECALCS:
            o(p, off, self._recalc(name, n))
        s(0, 0x62F4, self._reset)
        s(0, 0x6516, lambda m: m.pop_ret(4, 1 if self.string(0) in self.disk else 0))
        s(0, 0x6175, self._erase)
        s(0, 0x61C4, self._rename)
        s(0, 0xB87E, self._assign)
        s(0, 0xB8B5, self._rewrite)
        s(0, 0xB8AC, self._reopen)
        s(0, 0xB92D, self._close)
        s(0, 0xB997, self._read)
        s(0, 0xB99E, self._write)
        s(0, 0x992E, self._free)
        s(0, 0x51AA, Emu.ret(12))
        s(0, 0x57AA, self._note)
        s(0, 0x59AB, Emu.ret(8))
        s(0, 0x6E60, Emu.ret(0))
        s(0, 0x6AB0, Emu.ret(0))
        s(0, 0xA2AF, lambda m: self.pointer(m.arg(0), 2))
        s(0, 0xA2C4, Emu.ret(6))
        s(0, 0x6ECE, lambda m: self.pointer(ITEM, 0))
        s(0, 0x68E3, self._dax)
        s(0, 0x9962, self._first)
        s(0, 0x99A0, lambda m: self._found(self.lin(0), 4))
        s(0, 0xB9FF, self._seek)
        s(0, 0xBA46, self._size)

    # ---- traps ----
    def lin(self, k):
        return self.e.arg(k + 2) * 16 + self.e.arg(k)

    def pstr(self, at):
        return self.e.rb(at + 1, self.e.rb(at)[0]).decode('latin1')

    def string(self, k):
        return self.pstr(self.lin(k)).upper()

    def say(self, name, nb, args):
        def f(m):
            self.log.append([name] + [m.arg(2 * k) & 0xFF for k in range(args)])
            m.pop_ret(nb)
        return f

    def pointer(self, size, args):
        seg, off = self.e.alloc(size)
        self.e.uc.reg_write(UC_X86_REG_DX, seg)
        self.e.pop_ret(args, off)

    def _recalc(self, name, nb):
        def f(m):
            self.log.append([name])
            m.pop_ret(nb)
        return f

    def _menu(self, m):
        a = self.answers.pop(0) if self.answers else None
        a = [a, 0] if not isinstance(a, list) else a
        if a[0] is None:
            raise RuntimeError('menu script at its end')
        self.log.append(['menu', a[0], a[1]])
        m.set_dsb(EXT, a[1])
        m.pop_ret(12, a[0])

    def _note(self, m):
        self.log.append(['note'])
        m.pop_ret(8)

    def _reset(self, m):
        self.open[self.lin(0)] = [self.string(10), 0]
        m.pop_ret(14, 0)

    def _assign(self, m):
        self.names[self.lin(4)] = self.string(0)
        m.pop_ret(8)

    def _rewrite(self, m):
        name = self.names[self.lin(2)]
        self.disk[name] = b''
        self.open[self.lin(2)] = [name, 0]
        m.set_dsw(IORESULT, 0)
        m.pop_ret(6)

    def _reopen(self, m):
        name = self.names[self.lin(2)]
        m.set_dsw(IORESULT, 0 if name in self.disk else 2)
        self.open[self.lin(2)] = [name, 0]
        m.pop_ret(6)

    def _close(self, m):
        self.open.pop(self.lin(0), None)
        m.pop_ret(4)

    def _read(self, m):
        f = self.open[self.lin(10)]
        data = self.disk[f[0]][f[1]:f[1] + m.arg(4)]
        f[1] += len(data)
        m.wb(self.lin(6), data)
        if m.arg(0) or m.arg(2):
            m.wb(self.lin(0), struct.pack('<H', len(data)))
        m.pop_ret(14)

    def _write(self, m):
        f = self.open[self.lin(10)]
        self.disk[f[0]] += m.rb(self.lin(6), m.arg(4))
        m.pop_ret(14)

    def _first(self, m):  # (path, attribute, var record)
        folder, pattern = self.string(6).rsplit('\\', 1)
        self.log.append(['find', pattern])
        self.found = [k.rsplit('\\', 1)[1] for k in self.disk if k.startswith(folder) and k.endswith(pattern[1:])]
        self._found(self.lin(0), 10)

    def _found(self, at, nb):
        self.e.set_dsw(IORESULT, 0 if self.found else 18)
        if self.found:
            name = self.found.pop(0).encode()
            self.e.wb(at + 0x1E, bytes([len(name)]) + name)
        self.e.pop_ret(nb)

    def _seek(self, m):
        self.open[self.lin(4)][1] = m.arg(0) | m.arg(2) << 16
        m.pop_ret(8)

    def _size(self, m):
        n = len(self.disk[self.open[self.lin(0)][0]])
        m.uc.reg_write(UC_X86_REG_DX, n >> 16)
        m.pop_ret(4, n & 0xFFFF)

    def _erase(self, m):
        name = self.string(0)
        self.log.append(['erase', name, name in self.disk])
        self.disk.pop(name, None)
        m.pop_ret(4)

    def _rename(self, m):
        a, b = self.string(4), self.string(0)
        self.log.append(['rename', a, b])
        self.disk[b] = self.disk.pop(a)
        m.pop_ret(8)

    def _free(self, m):
        m.uc.reg_write(UC_X86_REG_DX, 0x10)
        m.pop_ret(2, 0)

    def _dax(self, m):  # (name, path, id, var size, var pointer)
        name = self.string(14)
        data = self.blocks.get(name[4:7], b'')
        self.log.append(['dax', name, m.arg(8) & 0xFF])
        m.wb(self.lin(4), struct.pack('<H', len(data)))
        if data:
            p = m.alloc(len(data))
            m.wb(p[0] * 16, data)
            m.wb(self.lin(0), struct.pack('<HH', 0, p[0]))
        m.pop_ret(18)

    # ---- memory ----
    def chain(self, at, blocks, nxt):
        for b in blocks:
            p = self.e.alloc(len(b))
            b = bytearray(b)
            b[nxt:nxt + 4] = bytes(4)
            self.e.wb(p[0] * 16, b)
            self.e.wb(at, struct.pack('<HH', 0, p[0]))
            at = p[0] * 16 + nxt

    def nodes(self, at, size, nxt):
        out = []
        while len(out) < 99:
            o, s = struct.unpack('<HH', self.e.rb(at, 4))
            if not (o or s):
                return out
            b = bytearray(self.e.rb(s * 16 + o, size))
            b[nxt:nxt + 4] = bytes(4)
            out.append(b.hex())
            at = s * 16 + o + nxt
        raise RuntimeError('list')

    def reset(self):
        self.e.reset_heap()
        self.disk, self.open, self.names, self.log, self.answers = {}, {}, {}, [], []
        self.g, self.v, self.t = (self.e.alloc(n)[0] for n in (0x400, 0x400, 0x200))
        for a, s in ((G, self.g), (V, self.v), (T, self.t)):
            self.e.set_dsptr(a, (s, 0))
        self.e.wb(self.e.ds(FOLDER), b'\x08C:\\SAVE\\')
        self.e.wb(self.e.ds(HEAD), bytes(4))
        self.e.wb(self.e.ds(CUR), bytes(4))
        self.e.wb(self.e.ds(TREASURE), bytes(4))
        self.e.wb(self.e.ds(POOL), bytes(12))
        self.e.set_dsb(CHANGED, 0)
        self.e.set_dsb(VSLOT, ord('Q'))
        self.e.set_dsb(OWN, 1)

    def areas(self):
        return [self.e.rb(s * 16, n).hex() for s, n in ((self.g, 0x400), (self.v, 0x400), (self.t, 0x200))]

    def files(self):
        return {k.replace('C:\\SAVE\\', ''): self.clean(k, b).hex() for k, b in sorted(self.disk.items())}

    @staticmethod
    def clean(name, b):
        """The heap pointers and what the stack held between the name slots as 0."""
        b = bytearray(b)
        if name.endswith('.PTY'):
            for k in range(8):
                at = 0xA19 + 41 * k
                if k >= b[0xA18]:
                    b[at:at + 41] = bytes(41)
                else:
                    b[at + 1 + b[at]:at + 41] = bytes(40 - b[at])
        elif name.endswith('.GAM'):
            for o in (EFFECTS, ITEMS, NEXT, COMBAT):
                b[o:o + 4] = bytes(4)
            b[WIZ:WIZ + 4] = bytes([1 if any(b[WIZ:WIZ + 4]) else 0, 0, 0, 0])
        elif name.endswith('.EFF'):
            for k in range(0, len(b), EFF):
                b[k + 5:k + 9] = bytes(4)
        elif name.endswith(('.JNK', '.DAT')):
            for k in range(12 if name.endswith('.DAT') else 0, len(b), ITEM):
                b[k + 0x2A:k + 0x2E] = bytes(4)
        return b

    def members(self):
        out, (s, o) = [], self.e.dsptr(HEAD)
        while o or s:
            at = s * 16 + o
            r = bytearray(self.e.rb(at, CHAR))
            co, cs = struct.unpack_from('<HH', r, WIZ)
            out.append(dict(rec=self.clean('.GAM', r).hex(), wiz=self.e.rb(cs * 16 + co, CASTER).hex() if co or cs else None,
                            items=self.nodes(at + ITEMS, ITEM, 0x2A), effects=self.nodes(at + EFFECTS, EFF, 5)))
            o, s = struct.unpack_from('<HH', r, NEXT)
        return out


def data(rng, n):
    return bytes(rng.randrange(256) for _ in range(n))


def member(rng):
    r = bytearray(data(rng, CHAR))
    n = bytes(rng.choice(b'ABCDEFGHKLMNORSTUVW') for _ in range(rng.randrange(1, 13)))
    r[0:16] = bytes([len(n)]) + n.ljust(15, b'\0')
    for o in (EFFECTS, ITEMS, NEXT, COMBAT, WIZ):
        r[o:o + 4] = bytes(4)
    wiz = data(rng, CASTER) if rng.random() < 0.6 else None
    r[WIZ] = 1 if wiz else 0
    items = [data(rng, ITEM) for _ in range(rng.choice([0, 0, 1, 2, 5]))]
    effects = [data(rng, EFF) for _ in range(rng.choice([0, 0, 1, 3]))]
    items = [i[:0x2A] + bytes(4) + i[0x2E:] for i in items]
    effects = [i[:5] + bytes(4) for i in effects]
    return dict(rec=r, wiz=wiz, items=items, effects=effects)


def shown(m):
    return dict(rec=m['rec'].hex(), wiz=m['wiz'].hex() if m['wiz'] else None, items=[i.hex() for i in m['items']],
                effects=[i.hex() for i in m['effects']])


def stored(m, stem, ext='.GAM'):
    f = {stem + ext: bytes(m['rec'])}
    if m['wiz']:
        f[stem + '.WIZ'] = m['wiz']
    if m['items']:
        f[stem + '.JNK'] = b''.join(m['items'])
    if m['effects']:
        f[stem + '.EFF'] = b''.join(m['effects'])
    return f


def vault_file(rng, items, tail=0):
    """A vault as the writer leaves it: the last item's next pointer nil (the reader keeps the file's), the others' any."""
    b = bytearray(data(rng, 12 + ITEM * items + tail))
    if items:
        at = 12 + ITEM * (items - 1) + 0x2A
        b[at:at + 4] = bytes(4)
    return bytes(b)


def save(o, rng):
    e = o.e
    o.reset()
    cells = [data(rng, n) for n in (0x400, 0x400, 0x200)]
    bank = rng.choice([0, 0, 0, 3, 700])
    g = bytearray(cells[0])
    g[0x133:0x135] = struct.pack('<H', bank)
    cells[0] = bytes(g)
    for s, b in zip((o.g, o.v, o.t), cells):
        e.wb(s * 16, b)
    party = [member(rng) for _ in range(rng.randrange(1, 9))]
    at = e.ds(HEAD)
    for m in party:
        p = e.alloc(CHAR)
        e.wb(p[0] * 16, m['rec'])
        e.wb(p[0] * 16 + WIZ, bytes(4))
        e.wb(at, struct.pack('<HH', 0, p[0]))
        at = p[0] * 16 + NEXT
        if m['wiz']:
            o.chain(p[0] * 16 + WIZ, [m['wiz'] + bytes(4)], CASTER)
        o.chain(p[0] * 16 + ITEMS, m['items'], 0x2A)
        o.chain(p[0] * 16 + EFFECTS, m['effects'], 5)
    st = dict(speed=rng.randrange(10), pics=rng.randrange(2), anim=rng.randrange(2), disk=rng.randrange(1, 6),
              pos=list(data(rng, 5)), prev=rng.choice([0, 2, 3, 4]), mode=rng.choice([0, 2]), walls=[rng.choice([-1, 0, 1, 7, 300]) for _ in range(8)])
    for a, k in ((SPEED, 'speed'), (PICS, 'pics'), (ANIM, 'anim'), (DISK, 'disk'), (PREV, 'prev'), (MODE, 'mode')):
        e.set_dsb(a, st[k])
    e.wb(e.ds(POS), st['pos'])
    e.wb(e.ds(WALLS), struct.pack('<8h', *st['walls']))
    if rng.random() < 0.7:  # files of an older party in the slot
        for k in range(1, 9):
            for f, b in stored(member(rng), 'CHRDATA%d' % k).items():
                o.disk['C:\\SAVE\\' + f] = b
    vault = vault_file(rng, rng.randrange(3))
    slot = rng.choice(['Q', 'A', 'B'])
    if slot != 'Q':
        o.disk['C:\\SAVE\\VAULT%s.DAT' % slot] = vault
    e.set_dsb(VSLOT, ord(slot))
    changed = rng.random() < 0.4
    if changed:
        vault = vault_file(rng, rng.randrange(3))
        o.disk['C:\\SAVE\\TMPVAULT.DAT'] = vault
        e.set_dsb(CHANGED, 1)
    before = o.files()
    out = []
    for letter in (0, rng.randrange(10)):
        o.answers, o.log = [letter], []
        e.wb(e.ds(TREASURE), bytes(4))
        e.call(o.u[0x5A] + 0x2808)
        out.append(dict(letter=letter, files=o.files(), erased=sorted({x[1] for x in o.log if x[0] == 'erase' and not x[1].startswith('C:\\SAVE\\CHR')}),
                        slot=e.dsb(VSLOT), changed=e.dsb(CHANGED)))
    return dict(cells=[c.hex() for c in cells], state=st, party=[shown(m) for m in party], before=before, slot=slot, dirty=changed, saves=out)


def load(o, rng):
    e = o.e
    o.reset()
    party = [member(rng) for _ in range(rng.randrange(1, 9))]
    pty = bytearray(data(rng, 0xA18)) + bytes([len(party)]) + bytes(328)
    for k in range(4):
        struct.pack_into('<hh', pty, 0xA08 + 4 * k, rng.choice([-1, 0, 1, 2, 7]), rng.choice([-1, 0, 1]))
    pty[1 + 0xE6] = rng.choice([0, 1, 1, 1])
    letter = rng.randrange(10)
    gone = []
    for k, m in enumerate(party):
        stem = 'CHRDAT%c%d' % (65 + letter, k + 1)
        pty[0xA19 + 41 * k:0xA19 + 41 * k + 9] = bytes([8]) + stem.encode()
        fs = stored(m, stem)
        if rng.random() < 0.08:
            fs.pop(stem + '.GAM')  # a stem without a record is passed over
            gone.append(k)
        for f, b in fs.items():
            o.disk['C:\\SAVE\\' + f] = b
    o.disk['C:\\SAVE\\SAVGAM%c.PTY' % (65 + letter)] = bytes(pty)
    e.set_dsb(MODE, 0x55)
    o.answers = [0, letter]
    e.call(o.u[0x5A] + 0x1EF0)
    out = dict(cells=o.areas(), pos=list(e.rb(e.ds(POS), 5)), speed=e.dsb(SPEED), pics=e.dsb(PICS), anim=e.dsb(ANIM), disk=e.dsb(DISK), prev=e.dsb(PREV),
               mode=e.dsb(MODE), walls=list(struct.unpack('<8h', e.rb(e.ds(WALLS), 16))), slot=e.dsb(VSLOT), party=o.members(),
               log=[x for x in o.log if x[0] in ('bigpic', 'map', 'walls', 'stat', 'strength', 'class')])
    return dict(letter=letter, pty=pty.hex(), party=[shown(m) for m in party], gone=gone, out=out)


def vault(o, rng):
    e = o.e
    o.reset()
    kind = rng.choice(['none', 'slot', 'changed', 'both'])
    bank = rng.choice([0, 1, 9, 700, 65535])
    e.wb(o.g * 16 + 0x133, struct.pack('<H', bank))
    made = {}
    if kind in ('slot', 'both'):
        made['VAULTB.DAT'] = vault_file(rng, rng.randrange(5), rng.choice([0, 0, 7]))
    if kind in ('changed', 'both'):
        made['TMPVAULT.DAT'] = vault_file(rng, rng.randrange(5))
        e.set_dsb(CHANGED, 1)
    e.set_dsb(VSLOT, ord('B'))
    for k, b in made.items():
        o.disk['C:\\SAVE\\' + k] = b
    e.wb(e.ds(POOL), data(rng, 12))
    flags = e.alloc(16)
    e.wb(flags[0] * 16, b'\x55\x55')
    e.call(o.u[0x5A] + 0x2E1D, (flags[0], 0, flags[0], 1))
    t = dict(kind=kind, bank=bank, files={k: b.hex() for k, b in made.items()}, money=e.rb(e.ds(POOL), 12).hex(),
             items=o.nodes(e.ds(TREASURE), ITEM, 0x2A), flags=list(e.rb(flags[0] * 16, 2)))
    name = e.alloc(64)
    path = b'C:\\SAVE\\VAULTC.DAT'
    e.wb(name[0] * 16, bytes([len(path)]) + path)
    e.call(o.u[0x5A] + 0x302D, name)
    t.update(written=o.files()['VAULTC.DAT'], changed=e.dsb(CHANGED))
    return t


def monster(o, rng):
    e = o.e
    o.reset()
    o.blocks = {'CHA': data(rng, CHAR)}
    if rng.random() < 0.5:
        o.blocks['WIZ'] = data(rng, CASTER)
    if rng.random() < 0.6:
        o.blocks['ITM'] = b''.join(data(rng, ITEM) for _ in range(rng.randrange(1, 5)))
    if rng.random() < 0.6:
        o.blocks['SPC'] = b''.join(data(rng, EFF) for _ in range(rng.randrange(1, 6)))
    p = e.alloc(CHAR)
    who, pool = rng.randrange(256), rng.randrange(2)
    disk = rng.randrange(1, 6)
    e.set_dsb(DISK, disk)
    e.set_dsptr(HEAD, p)
    e.call(o.u[0x5A] + 0x19A2, (who, pool, p[0], p[1]))
    return dict(id=who, disk=disk, blocks={k: b.hex() for k, b in o.blocks.items()}, dax=[x[1:] for x in o.log if x[0] == 'dax'], out=o.members()[0])


def scan(o, rng):
    e = o.e
    o.reset()
    own = rng.randrange(2)
    size, npc = (CHAR, 0x3E) if own else (0x199, 0xE7)
    made, party = {}, []

    def name():
        return bytes(rng.choice(b'ABCabc 19') for _ in range(rng.randrange(1, 16)))
    for k in range(rng.randrange(0, 9)):
        ext = rng.choice(['PC'] * 3 + ['WHO'] * 3 + ['GAM'])
        n = rng.choice([size] * 5 + [size - 1, size + 1, CHAR, 0x199])
        b = bytearray(data(rng, n))
        text = name()
        b[0:1 + len(text)] = bytes([len(text)]) + text
        if n > npc:
            b[npc] = rng.choice([0, 1, 0x7F, 0x80, 0xFF, b[npc]])
        made['F%d.%s' % (k, ext)] = bytes(b)
        if rng.random() < 0.3:
            party.append(rng.choice([text, text + b' ', text.lower(), text.upper()])[:15])
    party += [name() for _ in range(rng.randrange(0, 3))]
    for k, b in made.items():
        o.disk[('C:\\SAVE\\' if own else 'C:\\KRYNN\\') + k] = b
    e.wb(e.ds(CHAMPIONS), b'\x09C:\\KRYNN\\')
    recs = []
    for text in party:
        r = bytearray(data(rng, CHAR))
        r[0:1 + len(text)] = bytes([len(text)]) + text
        recs.append(r)
    o.chain(e.ds(HEAD), recs, NEXT)
    e.set_dsb(OWN, own)
    lists = [e.alloc(16) for _ in range(2)]
    e.call(o.u[0x5A] + 0x0342, (lists[0][0], lists[0][1], lists[1][0], lists[1][1]))

    def texts(p):
        return [b[1:1 + b[0]].decode('latin1') for b in (bytes.fromhex(x) for x in o.nodes(p[0] * 16 + p[1], 0x2E, 0x2A))]
    return dict(own=own, files={k: b.hex() for k, b in made.items()}, party=[t.decode() for t in party], find=o.log[0][1],
                a=texts(lists[0]), b=texts(lists[1]))


def main():
    game, out = sys.argv[1], sys.argv[2]
    o = Oracle(game)
    res = {}
    for i, (name, fn, n) in enumerate((('save', save, 60), ('load', load, 80), ('vault', vault, 120), ('monster', monster, 100), ('scan', scan, 200))):
        res[name] = [fn(o, random.Random(0x5A00000 + (i << 16) + k)) for k in range(n)]
    with open(out, 'w') as f:
        json.dump(dict(source='dkk_save_oracle.py', **res), f, separators=(',', ':'))
    print({k: len(v) for k, v in res.items()})


if __name__ == '__main__':
    main()
