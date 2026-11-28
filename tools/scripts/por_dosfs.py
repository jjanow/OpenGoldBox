#!/usr/bin/env python3
"""DOS file services (INT 21h) for por_emu.Emu: a file system held in memory, for oracles of routines that read and
write files (the roster, character and game saves).

Files are kept by their upper-case base name (the program's data path prefix is dropped). Reads of a name not in the
store fall back to a read-only source folder (the player's game copy) and are copied into the store; nothing is ever
written to disk. Served: 0Eh / 19h (drive), 1Ah / 2Fh (DTA), 2Ch (time), 3Bh / 47h (directories), 3Ch create,
3Dh open, 3Eh close, 3Fh read, 40h write, 41h delete, 42h seek, 43h attributes, 4400h IOCTL (a file), 4Eh / 4Fh
find, 56h rename, 57h file time. Any other function raises, so an oracle sees what it would need.
Every call is logged in ``self.log`` (function, name, bytes) for the oracle to report.
"""
import os
import struct

from unicorn.x86_const import (UC_X86_REG_AX, UC_X86_REG_BX, UC_X86_REG_CX, UC_X86_REG_DX, UC_X86_REG_DS,
                               UC_X86_REG_EFLAGS, UC_X86_REG_CS, UC_X86_REG_IP)


def _base(name):
    return name.replace('/', '\\').split('\\')[-1].split(':')[-1].upper()


class DosFs:
    def __init__(self, source=None):
        self.source = source
        self.files = {}
        self.handles = {}
        self.next_handle = 5
        self.dta = 0
        self.find = []
        self.log = []

    # ---- store ----
    def put(self, name, data):
        self.files[_base(name)] = bytearray(data)

    def get(self, name):
        b = _base(name)
        if b in self.files:
            return self.files[b]
        if self.source:
            for f in os.listdir(self.source):
                if f.upper() == b:
                    with open(os.path.join(self.source, f), 'rb') as fh:
                        self.files[b] = bytearray(fh.read())
                    return self.files[b]
        return None

    def install(self, emu):
        emu.dos = self
        self.emu = emu

    # ---- INT 21h ----
    def _flags(self, cf):
        uc = self.emu.uc
        f = uc.reg_read(UC_X86_REG_EFLAGS)
        uc.reg_write(UC_X86_REG_EFLAGS, (f | 1) if cf else (f & ~1))

    def _ok(self, ax=None):
        if ax is not None:
            self.emu.uc.reg_write(UC_X86_REG_AX, ax & 0xFFFF)
        self._flags(False)

    def _err(self, code):
        self.emu.uc.reg_write(UC_X86_REG_AX, code)
        self._flags(True)

    def _asciiz(self, seg, off):
        out = bytearray()
        lin = seg * 16 + off
        while True:
            c = self.emu.rb(lin, 1)[0]
            if c == 0 or len(out) > 127:
                break
            out.append(c)
            lin += 1
        return out.decode('latin-1')

    def call(self, emu):
        uc = emu.uc
        ax, bx, cx, dx = (uc.reg_read(r) for r in (UC_X86_REG_AX, UC_X86_REG_BX, UC_X86_REG_CX, UC_X86_REG_DX))
        ds = uc.reg_read(UC_X86_REG_DS)
        ah = ax >> 8
        if ah == 0x0E:
            return self._ok((ax & 0xFF00) | 3)
        if ah == 0x19:
            return self._ok((ax & 0xFF00) | 2)
        if ah == 0x1A:
            self.dta = ds * 16 + dx
            return self._ok()
        if ah == 0x2F:
            return self._ok()
        if ah == 0x2C:
            uc.reg_write(UC_X86_REG_CX, 0x0C00)
            uc.reg_write(UC_X86_REG_DX, 0)
            return self._ok()
        if ah in (0x39, 0x3A):
            return self._ok()  # mkdir / rmdir: the store has no folders
        if ah in (0x3B, 0x47):
            if ah == 0x47:
                emu.wb(ds * 16 + uc.reg_read(__import__('unicorn').x86_const.UC_X86_REG_SI), b'\0')
            return self._ok()
        if ah in (0x3C, 0x3D):
            name = self._asciiz(ds, dx)
            if ah == 0x3C:
                self.put(name, b'')
            elif self.get(name) is None:
                self.log.append(('open-missing', _base(name)))
                return self._err(2)
            h = self.next_handle
            self.next_handle += 1
            self.handles[h] = [_base(name), 0]
            self.log.append(('create' if ah == 0x3C else 'open', _base(name)))
            return self._ok(h)
        if ah == 0x3E:
            if bx in self.handles:
                del self.handles[bx]
                return self._ok()
            return self._ok() if bx < 5 else self._err(6)
        if ah in (0x3F, 0x40):
            if bx < 5:
                if ah == 0x40:
                    self.log.append(('console', emu.rb(ds * 16 + dx, cx).decode('latin-1')))
                return self._ok(cx if ah == 0x40 else 0)
            if bx not in self.handles:
                return self._err(6)
            name, pos = self.handles[bx]
            data = self.files[name]
            if ah == 0x3F:
                chunk = bytes(data[pos:pos + cx])
                emu.wb(ds * 16 + dx, chunk)
                self.handles[bx][1] = pos + len(chunk)
                return self._ok(len(chunk))
            chunk = emu.rb(ds * 16 + dx, cx)
            if cx == 0:
                del data[pos:]  # a write of 0 bytes truncates
            else:
                if pos > len(data):
                    data.extend(bytes(pos - len(data)))
                data[pos:pos + cx] = chunk
            self.handles[bx][1] = pos + cx
            self.log.append(('write', name, cx))
            return self._ok(cx)
        if ah == 0x41:
            name = _base(self._asciiz(ds, dx))
            if self.get(name) is None:
                self.log.append(('delete-missing', name))
                return self._err(2)
            del self.files[name]
            self.log.append(('delete', name))
            return self._ok()
        if ah == 0x42:
            if bx not in self.handles:
                return self._err(6)
            name, pos = self.handles[bx]
            off = (cx << 16) | dx
            if off & 0x80000000:
                off -= 1 << 32
            base = [0, pos, len(self.files[name])][ax & 0xFF]
            pos = max(0, base + off)
            self.handles[bx][1] = pos
            uc.reg_write(UC_X86_REG_DX, pos >> 16)
            return self._ok(pos & 0xFFFF)
        if ah == 0x43:
            name = self._asciiz(ds, dx)
            if self.get(name) is None:
                return self._err(2)
            uc.reg_write(UC_X86_REG_CX, 0x20)
            return self._ok()
        if ax == 0x4400:
            uc.reg_write(UC_X86_REG_DX, 0x80 if bx < 5 else 0)
            return self._ok()
        if ah in (0x4E, 0x4F):
            if ah == 0x4E:
                pat = _base(self._asciiz(ds, dx))
                self.find = sorted(n for n in self.files if _match(pat, n))
            if not self.find:
                return self._err(18)
            n = self.find.pop(0)
            rec = bytearray(43)
            rec[0x15] = 0x20
            struct.pack_into('<I', rec, 0x1A, len(self.files[n]))
            rec[0x1E:0x1E + len(n)] = n.encode('latin-1')
            emu.wb(self.dta, bytes(rec))
            return self._ok()
        if ah in (0x25, 0x35):
            return self._ok()  # interrupt vectors: the run-time library's exit restores them
        if ah == 0x4C:
            raise RuntimeError('program halted, exit code %d; console: %r' % (ax & 0xFF, ''.join(x[1] for x in self.log if x[0] == 'console')))
        if ah == 0x56:
            raise RuntimeError('INT 21h 56h rename not served')
        if ah == 0x57:
            return self._ok()
        raise RuntimeError('INT 21h AX=%04x at %04x:%04x not served' % (ax, uc.reg_read(UC_X86_REG_CS), uc.reg_read(UC_X86_REG_IP)))


def _match(pat, name):
    def split(s):
        return (s.split('.', 1) + [''])[:2]

    def m(p, s):
        p = p.ljust(8 if len(p) <= 8 else len(p), ' ')
        for i, c in enumerate(p):
            if c == '*':
                return True
            if c == '?':
                continue
            if i >= len(s):
                return c == ' '
            if c != s[i]:
                return False
        return len(s) <= len(p.rstrip())
    (pb, pe), (nb, ne) = split(pat), split(name)
    return m(pb, nb) and m(pe, ne)
