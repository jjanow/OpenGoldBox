#!/usr/bin/env python3
"""The end game 0x20941 run by the program itself (por_emu.py, unicorn) for every party size and game speed, for
GoldBox.Core's EndGameProgramTests (docs/re/endgame.md, EndGame.Steps).

Usage: python3 -I por_endgame_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

The routine's own steps are what it calls, so every callee is trapped and logged with its arguments (word list, the
far call's arguments as the routine pushed them): the text line START 0x76B6 (its string's length only, no game
text), the block load START 0x4751, the picture draw START 0x53B1, the animation 0x206A3 (the drawing, another
lane's), START 0x7E63 / 0x7E4E, the redraw START 0x3379 and Str START 0xC2E6 (run). The party size is VM $6E3E
([DS:49D6]+0x67C), the speed DS:49E2. Out: the call log per case.
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import por_items_oracle as io  # noqa: E402

END = 0x20941


class EndOracle(io.ItemsOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        for name, lin in (('line', 0x76B6), ('load', 0x4751), ('draw', 0x53B1), ('t7E63', 0x7E63), ('t7E4E', 0x7E4E),
                          ('redraw', 0x3379)):
            seg = max(x for x in (0x0, 0xBA, 0x3DA, 0x3ED, 0x3F1, 0x42B, 0x464, 0x709, 0x802, 0x899, 0x8AE, 0xA31, 0xA32,
                                  0xA40, 0xAA2, 0xAF8) if x * 16 <= lin)
            n = self.retf(seg, lin - seg * 16)

            def f(em, name=name, n=n):
                args = [em.arg(2 * i) for i in range(n // 2)]
                if name == 'line':
                    # (column, row, colour, string far: pushed last): the string's length instead of its text
                    s = em.arg(2) * 16 + em.arg(0)
                    args = [em.rb(s, 1)[0]] + args[2:]
                self.log.append([name] + args)
                em.pop_ret(n)
            e.trap_start(seg, lin - seg * 16, f)  # replaces the base class's trap there (one hook)

        def anim(em):
            # near call (push cs; call): a far return frame as the other entries
            self.log.append(['anim'] + [em.arg(2 * i) for i in range(4)])
            em.pop_ret(self.anim_n)
        self.anim_n = self.retf_ovr(0x206A3)
        e.trap_ovr(0x206A3, anim)

    def retf_ovr(self, off):
        for i in self.md.disasm(self.e.O[off:off + 0x1000], off):
            if i.mnemonic == 'retf':
                return int(i.op_str, 16) if i.op_str else 0
        raise ValueError(hex(off))

    def run(self, size, speed):
        e = self.e
        e.reset_heap()
        self.log = []
        vm = e.alloc(0x800)
        e.set_dsptr(0x49D6, vm)
        e.wb(self.lin(vm) + 0x67C, struct.pack('<H', size))
        e.set_dsb(0x49E2, speed)
        e.call(END)
        return {'size': size, 'speed': speed, 'log': self.log}


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = EndOracle(argv[1])
    cases = [o.run(size, speed) for size in range(0, 9) for speed in range(0, 10)]
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_endgame_oracle.py)',
                   'anim_args_bytes': o.anim_n, 'cases': cases}, f)
    print(len(cases), cases[20]['log'])
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
