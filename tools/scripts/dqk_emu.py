"""DQK.EXE v1.1 as one linear program under unicorn, for the dqk_*_oracle.py scripts (s236).

``Dqk(FLAT.EXE)`` loads dqk_flatten.py's output (the Ghidra project's DQKFLAT.EXE) at segment 0; DS is 0x322E. Routines are named by their file
offset in DQK.EXE, as docs/re/dqk-routine-ledger.md does; ``lin`` turns one into the linear address. ``trap(at, f)`` answers a routine by
``f(em)`` (its result is AX; None keeps AX) and returns to the caller, popping the arguments when the routine itself does (``retf n``, read from
the code). ``watch(at, f)`` only looks and lets the routine run. Random (0x107DD) is Turbo Pascal's on ``seed``, so GoldBox.Core's
TurboPascalRandom replays the draws; the two allocator calls are answered from a bump heap. ``call`` runs a routine with words pushed.
"""
import struct

from unicorn import Uc, UC_ARCH_X86, UC_MODE_16, UC_HOOK_CODE
from unicorn.x86_const import UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_DS, UC_X86_REG_ES, UC_X86_REG_IP, UC_X86_REG_SP, UC_X86_REG_SS

DS, STACK, HEAP, SENTINEL = 0x322E, 0xA000, 0xA8000, 0xFFFF0
# (first file offset, last, linear - file) of the root and each overlay (dqk_flatten.py's map: new segment x 16 - file)
OVERLAYS = [(140288, 2434, 16640), (179440, 497, 19200), (187920, 618, 19712), (200400, 1622, 20480), (227600, 621, 22272), (238784, 1419, 23040),
            (262848, 1024, 24576), (280496, 1097, 25600), (299504, 1067, 26880), (319120, 1780, 28672), (349888, 1760, 30464), (379824, 1544, 32768)]
ROOT = 0x2400


def lin(at):
    for file, paras, seg in OVERLAYS:
        if file <= at < file + paras * 16:
            return at - file + seg * 16
    assert at < OVERLAYS[0][0], hex(at)
    return at - ROOT


class Dqk:
    def __init__(self, path):
        exe = open(path, 'rb').read()
        self.img = exe[struct.unpack_from('<H', exe, 8)[0] * 16:]
        uc = self.uc = Uc(UC_ARCH_X86, UC_MODE_16)
        uc.mem_map(0, 0x100000)
        uc.mem_write(0, self.img)
        self.seed, self.at, self.segs = 0, HEAP, {}
        self.trap(0x107DD, lambda em: em.random(em.arg(0)))
        self.trap(0x1068C, self._alloc)
        self.trap(0x10751, lambda em: 0)
        uc.reg_write(UC_X86_REG_DS, DS)
        uc.reg_write(UC_X86_REG_ES, DS)
        uc.reg_write(UC_X86_REG_SS, STACK)
        uc.reg_write(UC_X86_REG_SP, 0x7F00)

    # ---- routines answered and watched
    def _pops(self, start):
        """The bytes a routine takes off itself: 'retf n' of its first return after 'pop bp' or 'mov sp, bp'."""
        i = start
        while True:
            b = self.img[i:i + 3]
            if b[0] in (0xCB, 0xCA) and self.img[i - 1] in (0x5D, 0xC9, 0x5F, 0x5E, 0x1F, 0x07):
                return struct.unpack_from('<H', b, 1)[0] if b[0] == 0xCA else 0
            i += 1
            assert i < start + 0x1000, hex(start)

    def trap(self, at, f):
        a = lin(at)
        n = self._pops(a)

        def hook(uc, _a, _s, _u):
            r = f(self)
            if r is not None:
                uc.reg_write(UC_X86_REG_AX, r & 0xFFFF)
            sp = uc.reg_read(UC_X86_REG_SP)
            ip, cs = struct.unpack('<2H', uc.mem_read(STACK * 16 + sp, 4))
            uc.reg_write(UC_X86_REG_SP, sp + 4 + n)
            uc.reg_write(UC_X86_REG_CS, cs)
            uc.reg_write(UC_X86_REG_IP, ip)
        self.uc.hook_add(UC_HOOK_CODE, hook, None, a, a)

    def watch(self, at, f):
        a = lin(at)
        self.uc.hook_add(UC_HOOK_CODE, lambda *_: f(self), None, a, a)

    def arg(self, k):
        """Argument word k of the far routine just entered."""
        sp = self.uc.reg_read(UC_X86_REG_SP)
        return self.word(STACK * 16 + sp + 4 + 2 * k)

    def farg(self, k):
        """The linear address argument words k, k + 1 point at (0 for a null pointer)."""
        o, s = self.arg(k), self.arg(k + 1)
        return s * 16 + o

    def random(self, n):
        self.seed = (self.seed * 134775813 + 1) & 0xFFFFFFFF
        return (self.seed >> 16) % n if n else 0  # as TurboPascalRandom.Next

    def _alloc(self, em):
        em.wb(em.farg(0), em.ptr(em.alloc(em.arg(2) or 0x40)))
        return 1

    # ---- memory
    def alloc(self, n):
        p = self.at
        self.at += (n + 31) & ~15
        assert self.at < 0xFF000
        self.uc.mem_write(p, bytes(self.at - p))
        return p

    @staticmethod
    def ptr(p):
        return struct.pack('<2H', 0, p >> 4) if p else bytes(4)

    def rb(self, a, n):
        return bytes(self.uc.mem_read(a, n))

    def wb(self, a, b):
        self.uc.mem_write(a, bytes(b))

    def word(self, a):
        return struct.unpack('<H', self.uc.mem_read(a, 2))[0]

    def far(self, a):
        o, s = struct.unpack('<2H', self.uc.mem_read(a, 4))
        return s * 16 + o

    def ds(self, off):
        return DS * 16 + (off & 0xFFFF)

    def set(self, off, b):
        self.wb(self.ds(off), b)

    def get(self, off):
        return self.rb(self.ds(off), 1)[0]

    # ---- calls
    def seg(self, at):
        """The code segment the program itself calls the routine with (its jump tables are read through it)."""
        a = lin(at)
        if a not in self.segs:
            i, own = self.img.find(b'\x9a'), [seg for _, paras, seg in OVERLAYS if seg * 16 <= a < (seg + paras) * 16]
            first = own[0] if own else 0
            while i >= 0 and a not in self.segs:
                o, s = struct.unpack_from('<2H', self.img, i + 1)
                if s * 16 + o == a:
                    self.segs[a] = s
                elif own and first < s <= a >> 4:
                    own.append(s)
                i = self.img.find(b'\x9a', i + 1)
            if a not in self.segs:  # only called near or through a table: the last segment of its overlay that starts before it
                self.segs[a] = max(own)
        return self.segs[a]

    def call(self, at, *args, limit=3_000_000):
        uc = self.uc
        sp = 0x7F00 - 2 * len(args) - 4
        uc.mem_write(STACK * 16 + sp, struct.pack('<%dH' % (len(args) + 2), SENTINEL & 0xF, SENTINEL >> 4, *[x & 0xFFFF for x in args]))
        uc.reg_write(UC_X86_REG_SP, sp)
        uc.reg_write(UC_X86_REG_DS, DS)
        seg = self.seg(at)
        uc.reg_write(UC_X86_REG_CS, seg)
        uc.emu_start(lin(at), SENTINEL, count=limit)
        if uc.reg_read(UC_X86_REG_CS) * 16 + uc.reg_read(UC_X86_REG_IP) != SENTINEL:
            raise RuntimeError('%05X did not return (at %04X:%04X)' % (at, uc.reg_read(UC_X86_REG_CS), uc.reg_read(UC_X86_REG_IP)))
        return uc.reg_read(UC_X86_REG_AX)
