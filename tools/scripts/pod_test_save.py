#!/usr/bin/env python3
"""Make a Pools of Darkness v1.10 test save: a copy of a SAVGAMx.PTY with chosen global VM bytes and position.

    python3 -I pod_test_save.py IN.PTY OUT.PTY [--set ADDR=VAL ...] [--pos X,Y,FACING] [--view A,B]
                                [--mode M880D,M880C] [--wallset N]

PTY layout (docs/re/survey-pod.md section 5): 0-1023 the global VM area $0001-$0400 (byte ADDR-1), 1024-1028 x, y,
facing, two view bytes (DS:A9F3-A9F7), 1029/1030 mode bytes DS:880D/880C, 1031 wall-set word (DS:A9F8), 1033 DS:A9FA
`[?]`, 1035 party count `[?]`, 1036 8 x 41-byte party file names. The CHRDATxn files are not touched: write OUT
over the slot's own PTY in a test copy (pod_dosbox_game.py puts slot A into OUTDIR\\SAVE).

On load the program starts the script whose id is in global byte $0016 (0 = script 16, the city; tpov_0040:2a30),
then runs its init vector. ADDR and VAL take 0x hex or decimal; --set writes one byte (VAL < 256) or, with
ADDR=VAL:w, a little-endian word.
"""
import argparse


def num(s):
    return int(s, 0)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('src')
    ap.add_argument('dst')
    ap.add_argument('--set', action='append', default=[], help='VM address $0001-$0400 = value')
    ap.add_argument('--pos', help='x,y,facing (facing 0/2/4/6 = N/E/S/W in 3D)')
    ap.add_argument('--view', help='the two view bytes DS:A9F6,A9F7')
    ap.add_argument('--mode', help='DS:880D,880C')
    ap.add_argument('--wallset', type=num, help='DS:A9F8 word')
    a = ap.parse_args()
    d = bytearray(open(a.src, 'rb').read())
    if len(d) != 1364:
        raise SystemExit(f'{a.src}: {len(d)} bytes, a PoD PTY has 1364')
    for s in a.set:
        k, v = s.split('=')
        word = v.endswith(':w')
        addr, val = num(k), num(v[:-2] if word else v)
        if not 1 <= addr <= (0x3FF if word else 0x400):
            raise SystemExit(f'{k}: outside $0001-$0400')
        if word:
            d[addr - 1:addr + 1] = val.to_bytes(2, 'little')
        else:
            d[addr - 1] = val
    if a.pos:
        x, y, f = (num(t) for t in a.pos.split(','))
        d[1024:1027] = bytes((x & 0xFF, y & 0xFF, f))
    if a.view:
        d[1027:1029] = bytes(num(t) for t in a.view.split(','))
    if a.mode:
        d[1029:1031] = bytes(num(t) for t in a.mode.split(','))
    if a.wallset is not None:
        d[1031:1033] = a.wallset.to_bytes(2, 'little')
    open(a.dst, 'wb').write(d)


if __name__ == '__main__':
    main()
