"""Champions of Krynn v1.2: the ECL opcode dispatcher tpov_003e:386d (OVR 0x41D9), run by the program itself
(por_emu.py, unicorn) for all 256 opcode bytes, for CokEclDispatchProgramTests.

Usage: python3 -P cok_ecl_dispatch_oracle.py GAMEDIR OUT.json   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

The program has no handler numbers, so the traps sit on every handler the dispatcher's call instructions reach: they are
read from the dispatcher's own bytes (PUSH CS / CALL near, tpov_003e:386d-:3adc). Each case sets DS:72E7 and calls the
dispatcher; the output is the list of handlers run (unit offsets) per opcode, an empty list for none.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_ecl_vm_oracle import Vm  # noqa: E402

BASE, FIRST, LAST = 0x96C, 0x386D, 0x3ADD


def main():
    game, out = sys.argv[1], sys.argv[2]
    vm = Vm(game)
    e = vm.e
    with open(os.path.join(game, 'GAME.OVR'), 'rb') as f:
        code = f.read()[BASE + FIRST:BASE + LAST]
    handlers = set()
    for i in range(len(code) - 4):
        if code[i] == 0x0E and code[i + 1] == 0xE8:  # PUSH CS; CALL near
            handlers.add((FIRST + i + 4 + struct.unpack_from('<h', code, i + 2)[0]) & 0xFFFF)
    ran = []

    def trap(h):
        def f(em):
            ran.append(h)
            em.pop_ret(0)
        return f

    for h in handlers:
        e.trap_ovr(BASE + h, trap(h))
    ops = []
    for op in range(256):
        vm.setup()
        e.set_dsb(0x72E7, op)
        ran.clear()
        e.call(BASE + FIRST, [])
        ops.append(['%04x' % h for h in ran])
    with open(out, 'w') as f:
        json.dump({'source': 'CoK v1.2 GAME.OVR tpov_003e:386d (cok_ecl_dispatch_oracle.py)', 'handlers': ops}, f)
    print(len(handlers), 'handlers,', sum(1 for o in ops if o), 'opcodes handled')
    print(' '.join('%02X:%s' % (i, ','.join(o)) for i, o in enumerate(ops) if o))


if __name__ == '__main__':
    main()
