#!/usr/bin/env python3
"""Music fixtures from Pools of Darkness v1.10's own music driver (MUSIC.DAX block 0, the same bytes as SOUND.COM;
docs/re/sound.md section 11.2): runs it under unicorn with each song (blocks 1..8) and records what it writes to the
sound ports on every timer interrupt.

Usage: python3 -P -E pod_music_oracle.py GAMEDIR OUT.json [--device D] [--songs 1,3] [--full] [--max N]
       (D: psnd, tsnd, adlib, cms, innov, covox or all (default))

The harness is SotSB's (sotsb_music_oracle.py: the driver loaded at a paragraph, block offset 0 = CS:0100, called as
the program calls it, its INT 1Ch handler run as a real interrupt), with PoD's addresses: DS = CS + 2D1h (the entry's
`mov ax,cs; add ax,2D1h`), the handler's 32-bit counter at CS:2B53 (the handler CS:2BA9 installed by CS:02F0), the
output number at DS:022E as in SotSB, the Innovation card test CS:288F and the Covox register test CS:298B answered
"found". The program (root:6baf / root:6c46, GAME.EXE) calls function 0 with the song buffer's far address, then
function 1 with (0, 0); a new song is a new function 0 (root:5a31 stops the old one with function 3 first).

Per interrupt the JSON holds the OUT writes in order as "port:value" (hex) joined by spaces; per run of BLOCK (25)
interrupts the first 16 hex digits of the SHA-1 of those lines joined by newlines (as SotSB's fixtures), or the
lines themselves with --full. Each run also holds "stops": function 3 after 1, 20 and 777 interrupts, and
"restart": function 1 called again after 777 interrupts (root:5a31 with the song already playing calls function 1
alone: the song starts over), its writes and the next 200 interrupts' writes in full.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sotsb_music_oracle as o  # noqa: E402
import dax  # noqa: E402

o.DSEG = o.CS + 0x2D1
o.COUNTER = 0x2B53
PROBES = {'innov': 0x288F, 'covox': 0x298B}
STOPS = (1, 20, 777)


class PodDriver(o.MusicDriver):
    def __init__(self, drv, song, device):
        super().__init__(drv, song, 'psnd' if device in PROBES else device)   # no SotSB probe hooks
        self.device = device
        if device in PROBES:
            self.uc.hook_add(o.UC_HOOK_CODE, self._found, None, o.CS * 16 + PROBES[device], o.CS * 16 + PROBES[device])


o.MusicDriver = PodDriver


def restart_case(drv, song, device, after=777, then=200):
    d = PodDriver(drv, song, device)
    d.call(0, 0, o.SONG)
    d.uc.mem_write(o.CS * 16 + o.COUNTER, o.struct.pack('<I', 1))
    d.call(1, 0)
    for _ in range(after):
        d.interrupt()
    d.writes = []
    d.call(1, 0)
    play = ' '.join(d.writes)
    ticks = []
    for _ in range(then):
        d.writes = []
        d.interrupt()
        ticks.append(' '.join(d.writes))
    return {'after': after, 'play_writes': play, 'ticks': ticks}


def main(argv):
    device, songs, max_ints = 'all', list(range(1, 9)), 40000
    rest = []
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == '--device':
            device = argv[i + 1]
            i += 1
        elif a == '--songs':
            songs = [int(s) for s in argv[i + 1].split(',')]
            i += 1
        elif a == '--max':
            max_ints = int(argv[i + 1])
            i += 1
        elif not a.startswith('--'):
            rest.append(a)
        i += 1
    game, out = rest
    path = next(os.path.join(game, f) for f in os.listdir(game) if f.upper() == 'MUSIC.DAX')
    b = dict(dax.DaxFile(path).blocks())
    res = {'block': o.BLOCK, 'runs': []}
    for n in songs:
        for dev in (o.DEVICES if device == 'all' else [device]):
            r = o.run(b[0], b[n], dev, max_ints)
            r['song'] = n
            if '--full' not in argv:
                r['hashes'] = o.hashed(r.pop('ticks'))
            r['stops'] = [o.stop_case(b[0], b[n], dev, k) for k in STOPS]
            r['restart'] = restart_case(b[0], b[n], dev)
            res['runs'].append(r)
            print('song', n, dev, 'interrupts', r['interrupts'], file=sys.stderr)
    with open(out, 'w') as f:
        json.dump(res, f, indent=0, sort_keys=True)


if __name__ == '__main__':
    main(sys.argv[1:])
