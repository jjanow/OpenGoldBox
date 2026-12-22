"""Champions of Krynn v1.2: the ECL handlers COMBAT tpov_003e:191c (OVR 0x2288) and CALL tpov_003e:329b (OVR 0x3C07),
run by the program itself (por_emu.py, unicorn), for CokEclCombatCallProgramTests and CokScriptScreenTests.

Usage: python3 -P cok_ecl_combat_call_oracle.py GAMEDIR OUT.json   (GAMEDIR: the CoK v1.2 files; needs unicorn 2.x)

The callees are trapped and recorded in order (shop, temple, fight, after-combat, big-picture load, redraws, sounds, frame
draw); the overlay-load brackets are trapped and not recorded. COMBAT's view distance tpov_004e:04a9 runs, on a wall
reader that answers `wall`. Output: the calls and the program bytes and area words left.
"""
import itertools
import json
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_ecl_vm_oracle import Vm  # noqa: E402

U = {'3e': 0x96C, '44': 0x5135, '47': 0x62FE, '4a': 0x7F62, '4e': 0x8A41, '58': 0xAD57, '5b': 0xC527, '5e': 0xE19A,
     '88': 0x14D6A, '96': 0x1A559, 'e6': 0x365A6, '102': 0x3C7C1, '105': 0x3C985, '10b': 0x3D296, '111': 0x3E759,
     '116': 0x3F310}
FLAGS = {'picture': 0x884A, 'sprite': 0x884D, 'f884F': 0x884F, 'f8850': 0x8850, 'f8852': 0x8852, 'spriteUp': 0x8830,
         'closeUp': 0x8831}
EVENT = 0x2D  # what the trapped event reader tpov_010b:07a5 answers


def main():
    game, out = sys.argv[1], sys.argv[2]
    vm = Vm(game)
    e = vm.e
    rng = random.Random(2271)
    calls = []
    cur = {'wall': 0, 'id': 0}

    def note(unit, off, nargs, name, ax=None, arg=False):
        def f(em):
            if name:
                calls.append(name + (' %d' % (em.arg(0) & 0xFF) if arg else ''))
            em.pop_ret(nargs, ax() if ax else None)
        e.trap_ovr(U[unit] + off, f)

    def root(off, nargs, name=None, arg=False):
        def f(em):
            if name:
                calls.append(name + (' %04X' % em.arg(0) if arg else ''))
            em.pop_ret(nargs)
        e.trap_start(0, off, f)

    # the units' empty first routines (overlay loads)
    for unit in ('44', '47', '4a', '58', '5b', '5e', '96', '10b', '111', '116'):
        note(unit, 0, 0, None)
    note('88', 0x1E96, 0, None)
    note('4a', 0x7DA, 0, 'shop')
    note('44', 0xEA9, 0, 'temple')
    note('58', 0x172, 0, 'fight')
    note('47', 0x1968, 0, 'after')
    note('105', 0x7ED, 2, 'bigpic', arg=True)
    note('e6', 0x2C17, 0, 'interface')
    note('96', 5, 0, 'marker')
    note('10b', 0x6A2, 6, None, ax=lambda: cur['wall'])
    note('10b', 0x7A5, 4, None, ax=lambda: EVENT)
    note('102', 0xBA, 0, 'view')
    note('e6', 0x2D75, 0, 'position')
    note('4e', 0x32, 2, None)
    note('4e', 0x6CC, 4, None, ax=lambda: cur['id'])
    note('4e', 0x1BED, 0, 'step')
    note('105', 0xA, 10, 'frame')
    root(0x7EA0, 2, 'sound', arg=True)
    root(0x7F5A, 0)
    root(0x7481, 0)
    root(0x7460, 0)
    root(0x5D5B, 0, 'hold')

    def area(off):
        return vm.buf[0x4B2C] + off

    def word(lin):
        b = e.rb(lin, 2)
        return b[0] | b[1] << 8

    def start(view):
        vm.setup()
        e.set_dsb(0x713A, 0)
        e.wb(vm.buf[0x4B28] + 0x1CC, [view, 0])
        st = {k: rng.choice([0, 0, 1]) for k in FLAGS}
        for k, a in FLAGS.items():
            e.set_dsb(a, st[k])
        calls.clear()
        return st

    def left():
        return {k: e.dsb(a) for k, a in FLAGS.items()}

    e.set_dsb(0x577C, 0)
    combat = []
    for loaded, shop, temple, view, wall in itertools.product((0, 1), (0, 1, 2), (0, 1, 2), (0, 1), (0, 1)):
        st = start(view)
        dist, search = rng.randrange(4), rng.choice([0, 1, 2, 3, 0x101])
        cur['wall'] = wall
        e.set_dsb(0x577C, 0)
        e.set_dsb(0x8851, loaded)
        e.set_dsb(0x883E, 0)
        e.set_dsb(0x8858, 0)
        e.set_dsb(0x4B4E, 1)
        e.set_dsb(0x4B49, 7)
        e.set_dsb(0x4B57, 0)
        for a, v in ((0x6D8, shop), (0x5C4, temple), (0x582, dist), (0x594, search)):
            e.wb(area(a), [v & 0xFF, v >> 8])
        e.call(U['3e'] + 0x191C, [])
        combat.append(dict(loaded=loaded, shop=shop, temple=temple, view=view, wall=wall, dist=dist, search=search,
                           flags=st, calls=[c for c in calls if not c.startswith('sound')], left=left(),
                           shopLeft=word(area(0x6D8)), templeLeft=word(area(0x5C4)), distLeft=word(area(0x582)),
                           searchLeft=word(area(0x594)), covers=e.dsb(0x4B4E), mode=e.dsb(0x4B49)))
    call = []
    for ident, view, sound, n in itertools.product(
            (0x2E10, 0xB203, 0xC01E, 0xC018, 0x6803, 0x8000, 0x8001, 0x2C90, 0x2DCB, 0xBA03, 0xB200, 0, 0xFFFF),
            (0, 1), (0, 8, 10), range(4)):
        st = start(view)
        cur['id'], cur['wall'] = ident, 5
        e.set_dsw(0x8834, sound)
        e.set_dsb(0x6D88, 0x77)
        e.set_dsb(0x6D89, 0x66)
        e.set_dsb(0x6DA2, 3)
        frame = rng.randrange(1, 4)
        e.set_dsb(0x6DA3, frame)
        e.call(U['3e'] + 0x329B, [])
        call.append(dict(id=ident, view=view, sound=sound, flags=st, calls=[
            {'sound %04X' % e.dsw(0x1E5C): 'Step', 'sound %04X' % e.dsw(0x1E5E): 'Fireball'}.get(c, c) for c in calls],
            left=left(), wall=e.dsb(0x6D88), event=e.dsb(0x6D89), frame=frame, frameLeft=e.dsb(0x6DA3)))
    with open(out, 'w') as f:
        json.dump({'source': 'CoK v1.2 GAME.OVR tpov_003e:191c, :329b (cok_ecl_combat_call_oracle.py)',
                   'eventRead': EVENT, 'combat': combat, 'call': call}, f)
    print(len(combat), 'COMBAT cases,', len(call), 'CALL cases;',
          sorted({' > '.join(c['calls']) for c in combat}), sorted({(hex(c['id']), ' > '.join(c['calls'])) for c in call}))


if __name__ == '__main__':
    main()
