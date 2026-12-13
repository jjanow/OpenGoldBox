#!/usr/bin/env python3
"""Pools of Darkness v1.10 under unicorn (por_emu.py) for the start-menu oracles (pod_train_oracle.py and the
others of docs/re/pod-start-menu.md): the program loaded from a game folder's GAME.EXE / GAME.OVR, traps on routines
named by unit and offset (`tpov_NNNN:oooo` or `root:oooo`), each trap returning with the routine's own RETF size.

Inputs are untrusted data: run with ``python3 -P -E`` from outside the game folder (unicorn and capstone from the user
site-packages)."""
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402

from capstone import CS_ARCH_X86, CS_MODE_16, Cs  # noqa: E402

DSEG = 0x9E7          # PoD v1.10's data segment
RANDSEED = 0x7DD8     # System's RandSeed (root:9836 reads DS:7DD8 / 7DDA)
CURRENT = 0x9CEE      # the current character's record pointer
REC = 0x1FE           # the record's size


def find(gamedir, name):
    for f in os.listdir(gamedir):
        if f.upper() == name:
            return os.path.join(gamedir, f)
    raise FileNotFoundError(name)


class PodEmu:
    def __init__(self, gamedir):
        with open(find(gamedir, 'GAME.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        if e.dseg != DSEG:
            raise ValueError('not PoD v1.10 (DS %#x)' % e.dseg)
        self._md = Cs(CS_ARCH_X86, CS_MODE_16)
        self.log = []

    def linear(self, where):
        unit, off = where.split(':')
        off = int(off, 16)
        if unit == 'root':
            return off
        return self.e.unitseg[int(unit[5:], 16)] * 16 + off

    def ovr(self, where):
        """The GAME.OVR offset of an overlay routine (for Emu.call)."""
        unit, off = where.split(':')
        fo, _size = self.e.stubs[int(unit[5:], 16)]
        return fo + int(off, 16)

    def retf_size(self, where):
        """The routine's argument bytes: the first RETF n from its entry (Turbo Pascal has one epilogue)."""
        lin = self.linear(where)
        code = self.e.rb(lin, 0x2000)
        for i in self._md.disasm(code, 0):
            if i.mnemonic == 'retf':
                return int(i.op_str, 16) if i.op_str else 0
        raise ValueError('no retf in ' + where)

    def trap(self, where, fn):
        """fn(e) runs at the routine's entry; it must return with e.pop_ret (see stub)."""
        self.e._trap(self.linear(where), fn)

    def stub(self, where, row=None, ax=None):
        """Trap a routine: log row(e) (a list) when given, then return with ax."""
        n = self.retf_size(where)

        def f(e):
            if row is not None:
                self.log.append(row(e))
            e.pop_ret(n, ax(e) if callable(ax) else ax)
        self.trap(where, f)

    def pstr(self, k):
        """The Pascal string whose far pointer is at argument word k (offset k, segment k + 2)."""
        e = self.e
        off, seg = e.arg(k), e.arg(k + 2)
        n = e.rb(seg * 16 + off)[0]
        return e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def set_seed(self, v):
        self.e.set_dsw(RANDSEED, v & 0xFFFF)
        self.e.set_dsw(RANDSEED + 2, v >> 16)

    def seed(self):
        return self.e.dsw(RANDSEED) | self.e.dsw(RANDSEED + 2) << 16

    def record(self, data):
        """A fresh record (data) as the current character: (seg, 0)."""
        e = self.e
        rp = e.alloc(REC)
        e.wb(rp[0] * 16, data)
        e.set_dsptr(CURRENT, rp)
        return rp

    def long(self, lin):
        return struct.unpack('<i', self.e.rb(lin, 4))[0]
