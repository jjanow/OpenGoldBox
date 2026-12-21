"""Champions of Krynn v1.2: the ECL PROGRAM command tpov_003e:3473 (OVR 0x3DDF) and the camp it runs for 9,
tpov_003e:3403 (OVR 0x3D6F), run by the program itself (por_emu.py, unicorn) on made-up states, for
CokProgramProgramTests.

Usage: python3 -P cok_program_oracle.py GAMEDIR OUT.json [COUNT]   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

Each case sets the value the operand fetch returns (tpov_004e:0168, AL; its loader :0032 is trapped too), the exit
guard $4C38 (+0x270 in the DS:4B28 buffer), the view flag $4BE6 (+0x1CC), DS:6E00, the camp's answer (the byte
tpov_009a:2c31 writes through its pointer), DS:43BA with the saved record DS:43BF, DS:8858, DS:4B43 and the vector
numbers DS:4B3D / DS:4B3F, then calls PROGRAM. Trapped, in the order run: the camp setup tpov_009a:0000, the vector
runner tpov_003e:3add (OVR 0x4449, its argument), the camp tpov_009a:2c31, the redraws tpov_00e6:2c17,
tpov_0102:00ba, tpov_0096:0005, the hall tpov_00a4:0000 and :01b4, EXIT tpov_003e:0050 (OVR 0x9BC). Each trap
records its name and the vector runner moves DS:4B43 the way it does (DS:4B43 := its argument) so the save and restore
around the camp shows. After the call: the trace, DS:713A, DS:5885, DS:8858, DS:4B43, DS:6096/6098 and DS:43BA.
"""
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_ecl_vm_oracle import Vm  # noqa: E402

PROGRAM, CAMP, RUN, EXIT = 0x3DDF, 0x3D6F, 0x4449, 0x9BC


def main():
    game, out = sys.argv[1], sys.argv[2]
    count = int(sys.argv[3]) if len(sys.argv) > 3 else 400
    vm = Vm(game)
    e = vm.e
    trace = []
    st = {}

    def unit(u, off):
        return e.stubs[u][0] + off

    def rec(name, nb, ax=None):
        def f(em):
            trace.append(name)
            em.pop_ret(nb, ax)
        return f

    def fetch(em):
        trace.append('fetch %d' % (em.arg(0) & 0xFF))
        em.pop_ret(2, st['v'])

    def loader(em):
        trace.append('load %d' % (em.arg(0) & 0xFF))
        em.pop_ret(2)

    def run(em):
        v = em.arg(0)
        trace.append('vector %d' % v)
        em.set_dsw(0x4B43, v)
        em.pop_ret(2)

    def camp(em):
        trace.append('camp')
        em.wb(em.arg(2) * 16 + em.arg(0), [st['flag']])
        em.pop_ret(4)

    e.trap_ovr(unit(0x4E, 0x0032), loader)
    e.trap_ovr(unit(0x4E, 0x0168), fetch)
    e.trap_ovr(RUN, run)
    e.trap_ovr(EXIT, rec('exit', 0))
    e.trap_ovr(unit(0x9A, 0x0000), rec('campsetup', 0))
    e.trap_ovr(unit(0x9A, 0x2C31), camp)
    e.trap_ovr(unit(0xE6, 0x2C17), rec('redraw', 0))
    e.trap_ovr(unit(0x102, 0x00BA), rec('view', 0))
    e.trap_ovr(unit(0x96, 0x0005), rec('marker', 0))
    e.trap_ovr(unit(0xA4, 0x0000), rec('hall0', 0))
    e.trap_ovr(unit(0xA4, 0x01B4), rec('hall', 0))

    rng = random.Random(0x3473)
    cases = []
    for i in range(count):
        st = dict(
            v=rng.choice([0, 9, 0, 9, rng.randrange(256), 0x109 & 0xFF, 1, 8, 10]),
            guard=rng.choice([0, 0, 1, rng.randrange(1, 0x10000)]),
            view=rng.choice([0, 0, 1, rng.randrange(1, 0x10000)]),
            d6e00=rng.choice([9, 0, rng.randrange(256)]),
            flag=rng.choice([0, 1, rng.randrange(256)]),
            d43ba=rng.choice([0, 1]),
            saved=[rng.randrange(0x10000), rng.randrange(0x10000)],
            cur=[rng.randrange(0x10000), rng.randrange(0x10000)],
            d8858=rng.randrange(256),
            pc=rng.randrange(0x8000, 0x9E00),
            v2=rng.randrange(0x8000, 0x9E00),
            v3=rng.randrange(0x8000, 0x9E00),
        )
        vm.setup()
        vm.store(0x4C38, st['guard'])
        vm.store(0x4BE6, st['view'])
        e.set_dsb(0x6E00, st['d6e00'])
        e.set_dsb(0x43BA, st['d43ba'])
        e.set_dsw(0x43BF, st['saved'][0])
        e.set_dsw(0x43C1, st['saved'][1])
        e.set_dsw(0x6096, st['cur'][0])
        e.set_dsw(0x6098, st['cur'][1])
        e.set_dsb(0x8858, st['d8858'])
        e.set_dsw(0x4B43, st['pc'])
        e.set_dsw(0x4B3D, st['v2'])
        e.set_dsw(0x4B3F, st['v3'])
        e.set_dsb(0x713A, 0x55)
        e.set_dsb(0x5885, 0x55)
        trace = []
        e.call(PROGRAM, [])
        st['trace'] = trace
        st['after'] = {'713A': e.dsb(0x713A), '5885': e.dsb(0x5885), '8858': e.dsb(0x8858), '4B43': e.dsw(0x4B43),
                       '6096': [e.dsw(0x6096), e.dsw(0x6098)], '43BA': e.dsb(0x43BA)}
        cases.append(st)
    with open(out, 'w') as f:
        json.dump({'source': 'CoK v1.2 GAME.OVR tpov_003e:3473 / :3403 (cok_program_oracle.py)', 'cases': cases}, f,
                  indent=0)
    kinds = {}
    for c in cases:
        k = ' '.join(t.split()[0] for t in c['trace'])
        kinds[k] = kinds.get(k, 0) + 1
    for k, n in sorted(kinds.items(), key=lambda x: -x[1]):
        print(n, k)


if __name__ == '__main__':
    main()
