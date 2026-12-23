#!/usr/bin/env python3
"""Write a Dark Queen of Krynn test save: a copy of a .QSV with cells, position, members and items changed.

    python3 -I dqk_test_save.py IN.QSV OUT.QSV [CELL=VALUE...] [pos=X,Y,FACING] [event=B] [mode=PREV,CUR] [wallset=N]
                                [item=MEMBER:HEX] [noitems=MEMBER] [ready=MEMBER:ITEM,0|1] [rec=MEMBER:OFFSET,BYTE...]
    python3 -I dqk_test_save.py IN.QSV --list

CELL is a VM address in hex ($0001-$0400), VALUE one byte (decimal or 0x..). Facing is 0, 2, 4, 6 (N E S W); mode 3 is the
overland, 4 the 3D map. $0016 is the script the load starts. item= appends a 17-byte item in file order (type, three name
words, weight, value, plus, save bonus, readied, name bits, cursed, amount, three effect bytes). MEMBER, ITEM count from 0;
rec= pokes bytes of the 414-byte record. Arguments apply in order. File layout: docs/re/dqk-ecl.md section 6. The loader
recomputes what follows from the items. For the trace rig only (dqk_trace_boot.sh).
"""
import pathlib
import struct
import sys

REC, ITEM, SIZE = 0x19E, 17, 7965


def read(b):
    o, members = 0x40F, []
    for _ in range(struct.unpack_from('<H', b, 0x40D)[0]):
        r = bytearray(b[o:o + REC])
        o += REC
        items, fx = [], []
        for _ in range(struct.unpack_from('<I', r, 8)[0]):
            n = 1 + (b[o + 13] if b[o] == 0x49 else 0)      # a bundle is followed by its scrolls
            items.append(bytes(b[o:o + ITEM * n]))
            o += ITEM * n
        more = any(r[4:8])
        while more:
            fx.append(bytes(b[o:o + 9]))
            more = any(b[o + 5:o + 9])
            o += 9
        members.append([r, items, fx])
    return bytearray(b[:0x40F]), members, o


def write(head, members, filler):
    out = bytearray(head)
    struct.pack_into('<H', out, 0x40D, len(members))
    for r, items, fx in members:
        struct.pack_into('<I', r, 8, len(items))
        out += r + b''.join(items) + b''.join(fx)
    return bytes(out + filler[:max(0, SIZE - len(out))])


def main():
    src = pathlib.Path(sys.argv[1]).read_bytes()
    head, members, end = read(src)
    if sys.argv[2] == '--list':
        print('cells', ' '.join(f'${i + 1:04X}={v}' for i, v in enumerate(head[:0x400]) if v))
        print('x y facing wall event', *head[0x400:0x405], ' modes', head[0x405], head[0x407], ' wall set', head[0x409])
        for n, (r, items, fx) in enumerate(members):
            print(n, r[0x68:0x78].split(b'\0')[0].decode('latin1'), f'HP {r[0x198]}/{r[0x89]} AC byte {r[0x18E]} status {r[0x64]}')
            for k, i in enumerate(items):
                print('   item', k, i.hex())
            for f in fx:
                print('   effect', f[:5].hex())
        return
    for a in sys.argv[3:]:
        k, v = a.split('=')
        if ':' in v:
            who, v = v.split(':')
        elif k == 'noitems':
            who = v
        if k == 'item':
            members[int(who)][1].append(bytes.fromhex(v))
            assert len(members[int(who)][1][-1]) == ITEM
            continue
        if k == 'noitems':
            members[int(who)][1].clear()
            continue
        v = [int(x, 0) for x in v.split(',')]
        if k == 'ready':
            i = bytearray(members[int(who)][1][v[0]])
            i[10] = v[1]
            members[int(who)][1][v[0]] = bytes(i)
        elif k == 'rec':
            members[int(who)][0][v[0]:v[0] + len(v) - 1] = bytes(v[1:])
        elif k == 'pos':
            head[0x400:0x403] = bytes(v)
        elif k == 'event':
            head[0x404] = v[0]
        elif k == 'mode':
            struct.pack_into('<HH', head, 0x405, *v)
        elif k == 'wallset':
            struct.pack_into('<H', head, 0x409, v[0])
        else:
            c = int(k.lstrip('$'), 16)
            assert 1 <= c <= 0x400
            head[c - 1] = v[0]
    out = pathlib.Path(sys.argv[2])
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(write(head, members, src[end:] if len(src) >= SIZE else bytes(SIZE)))
    print(f'{out}: {out.stat().st_size} bytes, script {head[0x15]}, position {head[0x400]},{head[0x401]} facing {head[0x402]}')


if __name__ == '__main__':
    main()
