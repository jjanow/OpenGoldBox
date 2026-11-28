#!/usr/bin/env python3
"""A drawing harness over por_emu.Emu for the presentation oracles (s64): the EGA card, the program's own picture
records, the DAX block read and the BIOS video calls.

- **EGA.** Video memory A000:0000–FFFF is unmapped from the flat RAM and served by four 64 KB planes through
  unicorn's MMIO callbacks; OUT / IN on the sequencer (3C4h / 3C5h: map mask) and the graphics controller (3CEh / 3CFh:
  set/reset, enable set/reset, rotate / function, read map, mode, bit mask) are modelled for write modes 0, 1 and 2 and
  read mode 0, with the latches loaded on every read. Any other register, a rotate count, a read in read mode 1 or a
  port outside these stops the run (RuntimeError), so an unmodelled path cannot pass silently. The screen is mode 0Dh:
  40 bytes a row from the page start (page 0 at A000:0000, the program's back page at A200:0000, DS:5050 = row · 40).
- **Memory.** GetMem (TP 0AF8:023F) is served from a 190 KB arena above the overlay units; FreeMem (0AF8:0254) is a
  no-op, so freed records stay readable.
- **DAX.** The block read START 0x802:0x716 (linear 0x8736; N in the ledger: the importer replaces it) is trapped and
  answered from the player's DAX files through dax.py (or from blocks the caller registers), so the program's own
  loaders (START 0x4751 → 0x6ACE → 0x48E5) build the picture records.
- **INT 10h.** The Dos unit's Intr (0A32:000B) is trapped and its register record logged (AX, BX, CX, DX).
- The key flush START 0x899:0x104 (linear 0x8A94) is a no-op; MaxAvail (0AF8:02B8) answers the arena's free bytes.

Nothing from the game is stored by this module.
"""
import os
import struct

from unicorn import UC_HOOK_INSN
from unicorn.x86_const import UC_X86_INS_IN, UC_X86_INS_OUT, UC_X86_REG_DX

from por_emu import Emu
import dax

GETMEM = (0xAF8, 0x23F)
FREEMEM = (0xAF8, 0x254)
INTR = (0xA32, 0x00B)
DAXREAD = (0x802, 0x716)
KEYFLUSH = (0x899, 0x104)
MAXAVAIL = (0xAF8, 0x2B8)
ARENA0, ARENA1 = 0x71000, 0x9FF00
VIDEO = 0x4A1E
PLANES = 0x25F6
BUFFER = 0x4A20          # the off-screen buffer record (168 x 168, cell 1, 1)
DIRTY, SPAN0, SPANS0, SPANS1 = 0x4A28, 0x4AD0, 0x4C20, 0x4D70
ROWS = 0x5050


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name.upper():
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Ega:
    def __init__(self):
        self.planes = [bytearray(0x10000) for _ in range(4)]
        self.latch = [0, 0, 0, 0]
        self.seq_index = 0
        self.gc_index = 0
        self.map_mask = 0xF
        self.gc = [0] * 9
        self.gc[8] = 0xFF
        self.writes = 0
        self.regs_used = set()

    def out(self, port, value):
        if port == 0x3C4:
            self.seq_index = value
        elif port == 0x3C5:
            if self.seq_index != 2:
                raise RuntimeError('EGA: sequencer register %d not modelled' % self.seq_index)
            self.map_mask = value & 0xF
            self.regs_used.add('seq2')
        elif port == 0x3CE:
            self.gc_index = value
        elif port == 0x3CF:
            i = self.gc_index
            if i not in (0, 1, 2, 3, 4, 5, 7, 8):
                raise RuntimeError('EGA: graphics register %d not modelled' % i)
            self.gc[i] = value
            self.regs_used.add('gc%d' % i)
        else:
            raise RuntimeError('OUT %#x not modelled' % port)

    def read(self, off):
        for p in range(4):
            self.latch[p] = self.planes[p][off]
        if self.gc[5] & 8:
            raise RuntimeError('EGA: read mode 1 not modelled')
        return self.planes[self.gc[4] & 3][off]

    def write(self, off, v):
        mode = self.gc[5] & 3
        if self.gc[3] & 7:
            raise RuntimeError('EGA: rotate not modelled')
        func = (self.gc[3] >> 3) & 3
        bm = self.gc[8]
        self.writes += 1
        for p in range(4):
            if not self.map_mask & (1 << p):
                continue
            if mode == 1:
                self.planes[p][off] = self.latch[p]
                continue
            if mode == 0:
                d = (0xFF if self.gc[0] & (1 << p) else 0) if self.gc[1] & (1 << p) else v
            elif mode == 2:
                d = 0xFF if v & (1 << p) else 0
            else:
                raise RuntimeError('EGA: write mode 3')
            la = self.latch[p]
            if func == 1:
                d &= la
            elif func == 2:
                d |= la
            elif func == 3:
                d ^= la
            self.planes[p][off] = (d & bm) | (la & ~bm & 0xFF)

    def screen(self, page=0, width=320, height=200):
        """The page as colour indices (plane p = bit p), row-major."""
        out = bytearray(width * height)
        bpr = width // 8
        for y in range(height):
            for xb in range(bpr):
                o = page + y * bpr + xb
                b0, b1, b2, b3 = (self.planes[p][o] for p in range(4))
                for bit in range(8):
                    m = 0x80 >> bit
                    out[y * width + xb * 8 + bit] = ((b0 & m) and 1) | ((b1 & m) and 2) | ((b2 & m) and 4) | \
                        ((b3 & m) and 8)
        return bytes(out)

    def set_screen(self, pixels, page=0, width=320, height=200):
        bpr = width // 8
        for y in range(height):
            for xb in range(bpr):
                o = page + y * bpr + xb
                for p in range(4):
                    b = 0
                    for bit in range(8):
                        if pixels[y * width + xb * 8 + bit] & (1 << p):
                            b |= 0x80 >> bit
                    self.planes[p][o] = b


class DrawEmu(Emu):
    def __init__(self, gamedir):
        self.gamedir = gamedir
        super().__init__(open(find(gamedir, 'START.EXE'), 'rb').read(), open(find(gamedir, 'GAME.OVR'), 'rb').read())
        top = max(self.unitseg[p] * 16 + size for _fo, size, p in self.units)
        if top >= ARENA0:
            raise ValueError('overlay units reach the arena')
        uc = self.uc
        uc.mem_unmap(0xA0000, 0x10000)
        self.ega = Ega()
        uc.mmio_map(0xA0000, 0x10000, self._vread, None, self._vwrite, None)
        uc.hook_add(UC_HOOK_INSN, self._out, None, 1, 0, UC_X86_INS_OUT)
        uc.hook_add(UC_HOOK_INSN, self._in, None, 1, 0, UC_X86_INS_IN)
        self.big = ARENA0
        self.trap_start(*GETMEM, self._getmem)
        self.trap_start(*FREEMEM, self.ret(6))
        self.trap_start(*INTR, self._intr10)
        self.trap_start(*DAXREAD, self._daxread)
        self.trap_start(*KEYFLUSH, self.ret(0))
        self.trap_start(*MAXAVAIL, self._maxavail)
        self.int10 = []
        self.dax_reads = []
        self.blocks = {}       # (name upper, block) -> bytes, served before the files
        self._dax = {}
        self.traps_used = set()

    # ---- hardware ----
    def _vread(self, uc, offset, size, _ud):
        v = 0
        for k in range(size):
            v |= self.ega.read((offset + k) & 0xFFFF) << (8 * k)
        return v

    def _vwrite(self, uc, offset, size, value, _ud):
        for k in range(size):
            self.ega.write((offset + k) & 0xFFFF, (value >> (8 * k)) & 0xFF)

    def _out(self, uc, port, size, value, _ud):
        if size == 1:
            self.ega.out(port, value & 0xFF)
        else:
            self.ega.out(port, value & 0xFF)
            self.ega.out(port + 1, (value >> 8) & 0xFF)

    def _in(self, uc, port, size, _ud):
        raise RuntimeError('IN %#x not modelled' % port)

    # ---- run-time traps ----
    def _getmem(self, e):
        size = e.arg(0)
        lin = (self.big + 15) & ~15
        self.big = lin + size + 16
        if self.big >= ARENA1:
            raise MemoryError('draw arena full')
        e.wb(lin, bytes(size))
        e.uc.reg_write(UC_X86_REG_DX, lin >> 4)
        e.pop_ret(2, ax=0)

    def _maxavail(self, e):
        free = ARENA1 - self.big
        e.uc.reg_write(UC_X86_REG_DX, free >> 16)
        e.pop_ret(0, ax=free & 0xFFFF)

    def reset_heap(self):
        super().reset_heap()
        self.big = ARENA0

    def _intr10(self, e):
        off, seg = e.arg(0), e.arg(2)
        n = e.arg(4) & 0xFF
        r = struct.unpack('<4H', e.rb(seg * 16 + off, 8))
        self.int10.append((n,) + r)
        e.pop_ret(6)

    def pstr(self, off, seg):
        n = self.rb(seg * 16 + off)[0]
        return self.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _block(self, name, block):
        key = (name.upper(), block)
        if key in self.blocks:
            return self.blocks[key]
        fn = name.upper()
        if fn not in self._dax:
            try:
                self._dax[fn] = dax.DaxFile(find(self.gamedir, fn))
            except FileNotFoundError:
                self._dax[fn] = None
        d = self._dax[fn]
        if d is None:
            return None
        for ent in d.entries:
            if ent.id == block:
                return d.block(ent)
        return None

    def _daxread(self, e):
        # (name, extension, block, var size, var ptr): ptr at +0, size at +4, block at +8, extension (far) at +10,
        # name (far) at +14
        poff, pseg = e.arg(0), e.arg(2)
        soff, sseg = e.arg(4), e.arg(6)
        block = e.arg(8) & 0xFF
        name = self.pstr(e.arg(14), e.arg(16)) + self.pstr(e.arg(10), e.arg(12))
        data = self._block(name, block)
        self.dax_reads.append((name, block, None if data is None else len(data)))
        if data is None:
            e.wb(sseg * 16 + soff, b'\0\0')
            e.wb(pseg * 16 + poff, b'\0\0\0\0')
        else:
            lin = (self.big + 15) & ~15
            self.big = lin + len(data) + 16
            e.wb(lin, data)
            e.wb(sseg * 16 + soff, struct.pack('<H', len(data) & 0xFFFF))
            e.wb(pseg * 16 + poff, struct.pack('<HH', 0, lin >> 4))
        e.pop_ret(0x12)

    # ---- picture records (EGA, DS:4A1E = 1) ----
    def planes_table(self):
        return [self.dsb(PLANES + k) for k in range(4)]

    def ptr_at(self, lin):
        o, s = struct.unpack('<HH', self.rb(lin, 4))
        return s * 16 + o

    def record(self, lin):
        """A picture record at linear lin: header and, per item, pixels (EGA) and the 1-bit mask (1 = see-through)."""
        h, w, x, y = struct.unpack('<HHhh', self.rb(lin, 8))
        items = self.rb(lin + 8)[0]
        size = struct.unpack('<H', self.rb(lin + 0x11, 2))[0]
        mask = self.ptr_at(lin + 0x13)
        planes = self.planes_table()
        pics, masks = [], []
        for k in range(items):
            data = self.rb(lin + 0x17 + k * size, size)
            px = bytearray(h * w * 8)
            for r in range(h):
                for g in range(w):
                    for p in range(4):
                        b = data[(r * w + g) * 4 + p]
                        for bit in range(8):
                            if b & (0x80 >> bit):
                                px[r * w * 8 + g * 8 + bit] |= planes[p]
            pics.append(bytes(px))
            if mask:
                mb = self.rb(mask + k * (size // 4), size // 4)
                m = bytearray(h * w * 8)
                for r in range(h):
                    for g in range(w):
                        b = mb[r * w + g]
                        for bit in range(8):
                            m[r * w * 8 + g * 8 + bit] = 1 if b & (0x80 >> bit) else 0
                masks.append(bytes(m))
        return dict(h=h, w=w, x=x, y=y, items=items, size=size, pics=pics, masks=masks)

    def write_pixels(self, lin, item, px):
        """Overwrite item `item` of the record at lin with pixels px (EGA plane bytes)."""
        h, w = struct.unpack('<HH', self.rb(lin, 4))
        size = struct.unpack('<H', self.rb(lin + 0x11, 2))[0]
        planes = self.planes_table()
        data = bytearray(size)
        for r in range(h):
            for g in range(w):
                for p in range(4):
                    b = 0
                    for bit in range(8):
                        if px[r * w * 8 + g * 8 + bit] & planes[p]:
                            b |= 0x80 >> bit
                    data[(r * w + g) * 4 + p] = b
        self.wb(lin + 0x17 + item * size, data)

    def load_block(self, raw, colour=0, mask=1, name='TEST', block=1):
        """Runs START 0x4751 (block read → 0x6ACE allocate → 0x48E5 decode) on raw DaxBlock bytes; returns the
        record's linear address."""
        self.blocks[(name.upper() + '.DAX', block)] = bytes(raw)
        slot = self.alloc_big(4)
        nm = self.alloc_big(16)
        self.wb(nm, bytes([len(name)]) + name.encode())
        self.call((0x464, 0x111), [nm >> 4, 0, block, mask, colour, slot >> 4, 0])
        return self.ptr_at(slot), slot

    def alloc_big(self, n):
        lin = (self.big + 15) & ~15
        self.big = lin + n + 16
        self.wb(lin, bytes(n))
        return lin


def encode_block(w8, h, x, y, items, cga=b'\0' * 8):
    """A DaxBlock (por-art-formats.md §3) from items of w8·8 × h indices: packed nibbles, high = left."""
    out = bytearray(struct.pack('<HHhhB', h, w8, x, y, len(items)))
    out += cga
    for px in items:
        for i in range(0, len(px), 2):
            out.append((px[i] << 4) | px[i + 1])
    return bytes(out)
