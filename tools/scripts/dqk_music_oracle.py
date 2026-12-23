#!/usr/bin/env python3
"""Music fixtures from The Dark Queen of Krynn's own AIL drivers (docs/re/sound.md section 16) under unicorn.

Usage: python3 dqk_music_oracle.py GAMEDIR OUT.json [--device adlib|tandy|speaker|roland] [--songs 0,7] [--max TICKS]

GAMEDIR holds DISK1. The driver is loaded at a paragraph and called through its function table as the program calls it (DQK.EXE unit
0E56 over its AIL copy 000C): describe, init with the descriptor's ports, one XMIDI file's sequences registered, their instruments
from INSTR.AD installed, volume, start, then the service call once per tick (120 a second) until the sequence is done or --max.
Song n is sound word 32 + n. Per 25 ticks: the first 16 hex digits of the SHA-1 of the lines of port writes ("port:value ..." per tick);
"set" is the same over the writes before the first tick, "memory" the SHA-1 of the driver's segment at the end. A stop after the last
tick ("stop") closes a run. Without --device: all but the Roland, whose driver spends minutes per song in wait loops here.
IN: 388h reads 0 (no timer has run out), 61h what was written, 331h 0x80 then 0 by turns, all else FFh.
"""
import hashlib
import json
import os
import struct
import sys

from unicorn import Uc, UC_ARCH_X86, UC_MODE_16, UC_HOOK_INSN
from unicorn.x86_const import (UC_X86_INS_IN, UC_X86_INS_OUT, UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_DX, UC_X86_REG_IP, UC_X86_REG_SP,
                               UC_X86_REG_SS)

DRV, XMI, STATE, STACK, CACHE, TIMBRE = 0x1000, 0x2000, 0x2800, 0x3000, 0x4000, 0x5000
SENTINEL = 0x5F000
DEVICES = {'adlib': ('ADLIB', 'AD', 'INSTR.AD'), 'tandy': ('TANDY', 'TY', None), 'speaker': ('PCSPKR', 'PC', None), 'roland': ('MT32MPU', 'RO', None)}
FILES, SEQUENCES = (1, 2, 2, 2, 2, 2, 2, 3), (0, 0, 1, 2, 3, 4, 5, 0)     # DS:1F21, DS:1F31


class Driver:
    def __init__(self, folder, device):
        name, self.letters, lib = DEVICES[device]
        read = lambda f: open(os.path.join(folder, 'DISK1', f), 'rb').read()
        self.read, self.lib = read, read(lib) if lib else b''
        d = self.image = read(name + '.ADV')
        uc = self.uc = Uc(UC_ARCH_X86, UC_MODE_16)
        uc.mem_map(0, 0x60000)
        uc.mem_write(DRV * 16, d)
        self.table, at = {}, struct.unpack_from('<H', d)[0]
        while (k := struct.unpack_from('<2H', d, at))[0] != 0xFFFF:
            self.table[k[0]] = k[1]
            at += 4
        self.writes, self.p61, self.mpu = [], 0, 0
        uc.hook_add(UC_HOOK_INSN, self.port_in, None, 1, 0, UC_X86_INS_IN)
        uc.hook_add(UC_HOOK_INSN, self.port_out, None, 1, 0, UC_X86_INS_OUT)
        uc.reg_write(UC_X86_REG_SS, STACK)
        uc.reg_write(UC_X86_REG_SP, 0xFFF0)
        a = self.call(100)
        info = uc.mem_read((a >> 16) * 16 + (a & 0xFFFF), 0x16)
        self.rate = struct.unpack_from('<H', info, 0x14)[0]
        self.call(102, *struct.unpack_from('<4H', info, 0x0C))
        self.state = self.call(150) & 0xFFFF
        if size := self.call(153) & 0xFFFF:
            self.call(154, 0, CACHE, size)

    def port_in(self, _uc, port, _size, _d):
        if port == 0x331:
            self.mpu ^= 0x80
            return self.mpu
        return self.p61 if port == 0x61 else 0 if port == 0x388 else 0xFF

    def port_out(self, _uc, port, _size, value, _d):
        if port == 0x61:
            self.p61 = value & 255
        self.writes.append('%x:%x' % (port, value & 255))

    def call(self, function, *args):
        uc = self.uc
        if function not in self.table:
            return 0
        sp = uc.reg_read(UC_X86_REG_SP)
        block = struct.pack('<%dH' % (len(args) + 3), SENTINEL & 0xF, SENTINEL >> 4, 0, *args)
        uc.mem_write(STACK * 16 + sp - len(block), block)
        uc.reg_write(UC_X86_REG_SP, sp - len(block))
        uc.reg_write(UC_X86_REG_CS, DRV)
        uc.emu_start(DRV * 16 + self.table[function], SENTINEL)
        assert uc.reg_read(UC_X86_REG_CS) * 16 + uc.reg_read(UC_X86_REG_IP) == SENTINEL
        uc.reg_write(UC_X86_REG_SP, sp)
        return uc.reg_read(UC_X86_REG_DX) << 16 | uc.reg_read(UC_X86_REG_AX)

    def instrument(self, bank, patch):
        at = 0
        while self.lib[at + 1] != 0xFF:
            p, b, off = struct.unpack_from('<BBI', self.lib, at)
            if (p, b) == (patch, bank):
                return self.lib[off:off + struct.unpack_from('<H', self.lib, off)[0]]
            at += 6
        raise SystemExit('no instrument %d:%d' % (bank, patch))

    def load(self, number):
        self.uc.mem_write(XMI * 16, self.read('%sDQ%d.XMI' % (self.letters, number)))
        self.handles = []
        for i in range(6):
            h = self.call(151, 0, XMI, i, i * self.state, STATE, 0, 0) & 0xFFFF
            if h == 0xFFFF:
                break
            self.handles.append(h)
        for h in self.handles:
            while (want := self.call(155, h) & 0xFFFF) != 0xFFFF:
                self.uc.mem_write(TIMBRE * 16, bytes(self.instrument(want >> 8, want & 255)))
                self.call(156, want >> 8, want & 255, 0, TIMBRE)

    def take(self):
        s, self.writes = ' '.join(self.writes), []
        return s


def sha(lines):
    return hashlib.sha1('\n'.join(lines).encode()).hexdigest()[:16]


def run(folder, device, song, most):
    d = Driver(folder, device)
    d.load(FILES[song])
    h = d.handles[SEQUENCES[song]]
    d.call(177, h, 100, 0)
    d.call(170, h)
    out, ticks = {'device': device, 'song': song, 'rate': d.rate, 'sequences': len(d.handles), 'set': sha([d.take()])}, []
    while d.call(174, h) & 0xFFFF == 1 and len(ticks) < most:
        d.call(103)
        ticks.append(d.take())
    out['ticks'], out['writes'] = len(ticks), sum(len(t.split()) for t in ticks)
    out['hashes'] = [sha(ticks[i:i + 25]) for i in range(0, len(ticks), 25)]
    out['ended'] = d.call(174, h) & 0xFFFF != 1
    if not out['ended']:
        d.call(171, h)
    out['stop'] = d.take()
    out['memory'] = hashlib.sha1(bytes(d.uc.mem_read(DRV * 16, len(d.image)))).hexdigest()[:16]
    return out


def main(argv):
    opt = lambda k, v: argv[argv.index(k) + 1] if k in argv else v
    devices = [opt('--device', '')] if '--device' in argv else ['adlib', 'tandy', 'speaker']
    songs = [int(s) for s in opt('--songs', '0,1,2,3,4,5,6,7').split(',')]
    runs = []
    for r in (run(argv[0], d, s, int(opt('--max', '40000'))) for d in devices for s in songs):
        runs.append(r)
        print({k: v for k, v in r.items() if k not in ('hashes', 'stop')}, flush=True)
    json.dump({'program': 'dqk 1.1', 'runs': runs}, open(argv[1], 'w'), indent=0)


main(sys.argv[1:])
