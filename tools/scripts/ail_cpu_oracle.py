#!/usr/bin/env python3
"""Single-instruction cases for GoldBox.Core's RealModeCpu, from unicorn (docs/re/sound.md section 16). No game data in them.

Usage: python3 ail_cpu_oracle.py OUT.txt [--per N]

Every opcode form the four AIL drivers of The Dark Queen of Krynn use, N times with random registers, operands and flags (fixed seed). Memory
is 0x20000 bytes, byte i = (i * 73 + (i >> 8) * 31 + 5) & 255; IN from port p reads (p * 7 + 1) & 255. A line:
  code | ax cx dx bx sp bp si di es cs ss ds ip flags | the same after | flags the 8086 defines | address=byte ... | port:byte ...
"""
import random
import sys

from unicorn import Uc, UcError, UC_ARCH_X86, UC_MODE_16, UC_HOOK_INSN
from unicorn.x86_const import (UC_X86_INS_IN, UC_X86_INS_OUT, UC_X86_REG_AX, UC_X86_REG_BP, UC_X86_REG_BX, UC_X86_REG_CS,
                               UC_X86_REG_CX, UC_X86_REG_DI, UC_X86_REG_DS, UC_X86_REG_DX, UC_X86_REG_EFLAGS, UC_X86_REG_ES,
                               UC_X86_REG_IP, UC_X86_REG_SI, UC_X86_REG_SP, UC_X86_REG_SS)

SIZE = 0x20000
MEM = bytes((i * 73 + (i >> 8) * 31 + 5) & 255 for i in range(SIZE))
REGS = [UC_X86_REG_AX, UC_X86_REG_CX, UC_X86_REG_DX, UC_X86_REG_BX, UC_X86_REG_SP, UC_X86_REG_BP, UC_X86_REG_SI, UC_X86_REG_DI,
        UC_X86_REG_ES, UC_X86_REG_CS, UC_X86_REG_SS, UC_X86_REG_DS, UC_X86_REG_IP]
ALL = 0xCD5                 # CF PF AF ZF SF DF OF
C, P, A, Z, S, O = 1, 4, 0x10, 0x40, 0x80, 0x800

MODRM = ([o + k for o in range(0, 0x40, 8) for k in range(4)] + [0x84, 0x85, 0x86, 0x87, 0x88, 0x89, 0x8A, 0x8B, 0x8C, 0x8D, 0x8E, 0xC4, 0xC5])
GROUPS = {0x80: range(8), 0x81: range(8), 0x83: range(8), 0x8F: [0], 0xC6: [0], 0xC7: [0], 0xD0: [0, 1, 2, 3, 4, 5, 7], 0xD1: [0, 1, 2, 3, 4, 5, 7],
          0xD2: [0, 1, 2, 3, 4, 5, 7], 0xD3: [0, 1, 2, 3, 4, 5, 7], 0xF6: [0, 2, 3, 4, 5, 6], 0xF7: [0, 2, 3, 4, 5, 6], 0xFE: [0, 1], 0xFF: [0, 1, 2, 3, 4, 6]}
PLAIN = ([o + k for o in range(0, 0x40, 8) for k in (4, 5)] + [0x06, 0x0E, 0x16, 0x1E, 0x07, 0x1F] + [b for b in range(0x40, 0x60) if b != 0x54]
         + list(range(0x70, 0x80)) + list(range(0x90, 0x9A)) + [0x9C] + list(range(0xA0, 0xB0)) + list(range(0xB0, 0xC0))
         + [0xC2, 0xC3, 0xCA, 0xCB, 0xCF, 0xD7, 0xE0, 0xE1, 0xE2, 0xE3, 0xE4, 0xE6, 0xE8, 0xE9, 0xEB, 0xEC, 0xEE, 0xF5, 0xF8, 0xF9, 0xFC, 0xFD])


def immediate(op, reg, r):
    if op < 0x40 and op & 7 in (4, 5):
        return r.randbytes(1 + (op & 1))
    if op in (0x80, 0x83, 0xC6, 0xE4, 0xE6, 0xEB, 0xA8, 0xE0, 0xE1, 0xE2, 0xE3) or 0x70 <= op < 0x80 or 0xB0 <= op < 0xB8 or op == 0xF6 and reg == 0:
        return r.randbytes(1)
    if op in (0x81, 0xC7, 0xE8, 0xE9, 0xA9, 0xC2, 0xCA) or 0xA0 <= op < 0xA4 or 0xB8 <= op < 0xC0 or op == 0xF7 and reg == 0:
        return r.randbytes(2)
    return b''


def undefined(op, reg, count):
    """Flags the 8086 leaves undefined."""
    if op in (0xD0, 0xD1, 0xD2, 0xD3):
        if count == 0:
            return 0
        return (O if count != 1 else 0) | (A if reg >= 4 else 0) | (C if reg in (4, 5) and count > (16 if op & 1 else 8) else 0)
    if op in (0xF6, 0xF7) and reg in (4, 5):
        return S | Z | A | P
    if op in (0xF6, 0xF7) and reg == 6:
        return ALL & ~0x400
    if op in (0x84, 0x85, 0xA8, 0xA9) or op in (0xF6, 0xF7) and reg == 0:
        return A
    if op < 0x40 and op >> 3 in (1, 4, 6) and op & 7 < 6 or op in (0x80, 0x81, 0x83) and reg in (1, 4, 6):
        return A
    return 0


def main(argv):
    per = int(argv[argv.index('--per') + 1]) if '--per' in argv else 6
    r = random.Random(235)
    forms = [(o, None) for o in MODRM] + [(o, g) for o, gs in GROUPS.items() for g in gs] + [(o, -1) for o in PLAIN]
    ports = []
    lines = []
    for op, reg in forms:
        done = 0
        while done < per:
            segs = [r.randrange(0, 0xF00) for _ in range(4)]
            regs = [r.randrange(0x10000) for _ in range(8)]
            regs[4] = r.randrange(0x100, 0xFF00) & ~1
            ip = r.randrange(0x200, 0xF000)
            repeat = b''
            if 0xA4 <= op < 0xA8 or 0xAA <= op < 0xB0:
                repeat = r.choice([b'', b'\xf3', b'\xf2']) if op & 0xFE in (0xA6, 0xAE) else r.choice([b'', b'\xf3'])
                regs[1] = r.randrange(0, 9)
            if op in (0xD2, 0xD3):
                regs[1] = regs[1] & 0xFF00 | r.choice([0, 1, 2, 4, 7, 9])
            if op & 0xF8 == 0xE0 and op < 0xE4 and r.random() < .5:
                regs[1] = r.randrange(0, 2)
            prefix = r.choice([b'', b'', b'\x26', b'\x2e', b'\x36', b'\x3e'])
            code = bytes([op])
            g = reg
            if reg is None or reg >= 0:
                g = r.randrange(4) if op == 0x8C else r.choice([0, 3]) if op == 0x8E else r.randrange(8) if reg is None else reg
                mod = r.randrange(3) if op in (0x8D, 0xC4, 0xC5) or op == 0xFF and reg == 3 else r.randrange(4)
                rm = r.randrange(8)
                code += bytes([mod << 6 | g << 3 | rm]) + r.randbytes(2 if mod == 2 or mod == 0 and rm == 6 else 1 if mod == 1 else 0)
            code += immediate(op, g, r)
            code = prefix + repeat + code
            flags = r.randrange(0x10000) & ALL | 2
            uc = Uc(UC_ARCH_X86, UC_MODE_16)
            uc.mem_map(0, SIZE)
            memory = bytearray(MEM)
            at = segs[1] * 16 + ip
            memory[at:at + len(code)] = code
            uc.mem_write(0, bytes(memory))
            ports.clear()

            def read(_uc, port, size, _d):
                return (port * 7 + 1) & 255

            def write(_uc, port, size, value, _d):
                ports.append((port, value & 255))
            uc.hook_add(UC_HOOK_INSN, read, None, 1, 0, UC_X86_INS_IN)
            uc.hook_add(UC_HOOK_INSN, write, None, 1, 0, UC_X86_INS_OUT)
            before = regs + segs + [ip]
            for n, v in zip(REGS, before):
                uc.reg_write(n, v)
            uc.reg_write(UC_X86_REG_EFLAGS, flags)
            try:
                uc.emu_start(at, 0xFFFFFFFF, count=max(1, regs[1] + 1) if repeat else 1)
            except UcError:
                continue            # a divide overflow, or outside the memory
            after = [uc.reg_read(n) & 0xFFFF for n in REGS]
            if repeat and after[12] != (ip + len(code)) & 0xFFFF:
                continue            # unicorn counts the repeats another way
            out = uc.mem_read(0, SIZE)
            changed = [i for i in range(SIZE) if out[i] != memory[i]] if bytes(out) != bytes(memory) else []
            known = ALL & ~undefined(op, g if g is not None else -1, regs[1] & 255 if op in (0xD2, 0xD3) else 1)
            if op == 0x9C:          # the pushed word: bits the engine does not keep
                pushed = (after[10] * 16 + after[4])
                changed = sorted(set(changed) | {pushed, pushed + 1})
            words = lambda v, f: ' '.join('%x' % x for x in v + [f])
            lines.append(' | '.join([code.hex(), words(before, flags), words(after, uc.reg_read(UC_X86_REG_EFLAGS) & ALL | 2), '%x' % known,
                                     ' '.join('%x=%02x' % (i, out[i]) for i in changed), ' '.join('%x:%02x' % p for p in ports)]))
            done += 1
    with open(argv[0], 'w') as f:
        f.write('\n'.join(lines) + '\n')
    print(len(forms), 'forms,', len(lines), 'cases')


main(sys.argv[1:])
