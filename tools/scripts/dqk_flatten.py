#!/usr/bin/env python3
"""Flatten DQK.EXE (RTLink/Plus overlays) into one MZ that retrore loads normally.

Root image and relocations stay as linked. The data segment (descriptor 12) goes at its link segment 0x322E.
Every code overlay (descriptors 0-11) gets a segment of its own from NEWBASE up; its fixups are rewritten
(values inside its own link range move with it; a value in another overlay's range goes to an overlay that can be
resident beside it, one whose link range does not overlap the referencing one; with two candidates, only ov 1-2 ->
ov 0 or 3, the one with more root stubs wins: an inference) and become MZ relocations. Each 10-byte root stub
(call mgr / jmp far link:off / index) becomes jmp far new:off + nops, so far calls land on the real routine.
Usage: dqk_flatten.py DQK.EXE OUT.EXE MAP.json
"""
import json, struct, sys

DESC = 0x209AF          # 13 x 18-byte descriptors at root 1D99:0C1F
NEWBASE = 0x4100

src, out, mapout = sys.argv[1:4]
d = open(src, 'rb').read()
cblp, cp, crlc, hdr, mina, maxa, ss, sp, cs_, ip, cs, lfarlc = struct.unpack_from('<12H', d, 2)
H = hdr * 16
root_end = (cp - 1) * 512 + cblp if cblp else cp * 512
root = bytearray(d[H:root_end])
relocs = [struct.unpack_from('<HH', d, lfarlc + 4 * i) for i in range(crlc)]

ovs = []
for i in range(13):
    w = struct.unpack_from('<9H', d, DESC + 18 * i)
    link, para, size, nrel, fsize = w[0], w[2], w[4], w[5], w[8]
    tab = para * 16
    code = (tab + nrel * 4 + 15) & ~15
    fix = [struct.unpack_from('<HH', d, tab + 4 * k) for k in range(nrel)]
    ovs.append(dict(i=i, link=link, size=size, file=code, fixtab=tab, fix=fix, fsize=fsize))

data = ovs[12]
code_ovs = ovs[:12]
seg = NEWBASE
for o in code_ovs:
    if (seg & 0xF000) != ((seg + o['size'] - 1) & 0xF000):
        seg = (seg + 0xFFF) & ~0xFFF   # never straddle a 64 KB Ghidra segment: near jumps would wrap wrongly
    o['new'] = seg
    seg += (o['size'] + 0xFF) & ~0xFF  # 4 KB-aligned starts, easy to read
total_paras = seg

# stubs: e8 xx xx ea off seg idx
stubs = []
for p in range(0, len(root) - 10):
    if root[p] == 0xE8 and root[p + 3] == 0xEA:
        off, sg, idx = struct.unpack_from('<HHH', root, p + 4)
        if idx < 12 and code_ovs[idx]['link'] <= sg < code_ovs[idx]['link'] + code_ovs[idx]['size']:
            stubs.append((p, off, sg, idx))
# default overlay per link segment value: the overlay whose stubs most often target that range
from collections import Counter
votes = Counter(idx for _, _, _, idx in stubs)

def owner(val, me):
    if me is not None and me['link'] <= val < me['link'] + me['size']:
        return me
    cands = [o for o in code_ovs if o['link'] <= val < o['link'] + o['size']
             and (me is None or o['link'] + o['size'] <= me['link'] or me['link'] + me['size'] <= o['link'])]
    if not cands:
        return None
    return max(cands, key=lambda o: (votes[o['i']], -o['i']))

img = bytearray(total_paras * 16)
img[:len(root)] = root
img[data['link'] * 16:data['link'] * 16 + data['fsize'] * 16] = d[data['file']:data['file'] + data['fsize'] * 16]
stubseg = {p + 6 for (p, _, _, _) in stubs}
newrel = [(off, sg) for (off, sg) in relocs if sg * 16 + off not in stubseg]
cross = Counter()
rootcross = Counter()
for (off, sg) in newrel:
    v = struct.unpack_from('<H', root, sg * 16 + off)[0]
    if 0x1F4E <= v < 0x322E:
        rootcross[hex(v)] += 1
for o in code_ovs:
    base = o['new'] * 16
    img[base:base + o['size'] * 16] = d[o['file']:o['file'] + o['size'] * 16]
    for (off, sg) in o['fix']:
        at = base + (sg - o['link']) * 16 + off
        v = struct.unpack_from('<H', img, at)[0]
        tgt = owner(v, o)
        if tgt is not None:
            if tgt is not o:
                cross[(o['i'], tgt['i'])] += 1
            v = v - tgt['link'] + tgt['new']
            struct.pack_into('<H', img, at, v)
        newrel.append((at & 0xF, at >> 4))
for (p, off, sg, idx) in stubs:
    o = code_ovs[idx]
    img[p:p + 10] = bytes([0xEA]) + struct.pack('<HH', off, sg - o['link'] + o['new']) + b'\x90' * 5
    newrel.append(((p + 3) & 0xF, (p + 3) >> 4))

# write MZ
nrel = len(newrel)
hdr_paras = (0x1C + 4 * nrel + 15) // 16
hsize = hdr_paras * 16
size = hsize + len(img)
hdrb = bytearray(hsize)
struct.pack_into('<14H', hdrb, 0, 0x5A4D, size % 512, (size + 511) // 512, nrel, hdr_paras, 0x100, 0xFFFF,
                 ss, sp, 0, ip, cs, 0x1C, 0)
for k, (off, sg) in enumerate(newrel):
    struct.pack_into('<HH', hdrb, 0x1C + 4 * k, off, sg)
open(out, 'wb').write(bytes(hdrb) + bytes(img))
m = dict(ds=data['link'], overlays=[dict(i=o['i'], link=o['link'], size=o['size'], new=o['new'], file=o['file'])
                                   for o in code_ovs], data_file=data['file'],
         stubs=len(stubs), cross={f'{a}->{b}': n for (a, b), n in cross.items()}, root_refs=dict(rootcross))
json.dump(m, open(mapout, 'w'), indent=1)
print(json.dumps(m, indent=1))
