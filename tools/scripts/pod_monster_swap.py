#!/usr/bin/env python3
"""Pools of Darkness test data: copy one monster over another in a scratch game copy (never a master).

    python3 -I pod_monster_swap.py GAMEDIR DST SRC

MON1CHA / MON1SPC / MON1ITM.DAX block DST := block SRC, the files repacked (RLE runs and literals capped at 127:
control bytes 0x7F / 0x80 hang the original decoder and DaxFile rejects them; fight_save.py's packer allows 128).
s188 lane R: `pod_monster_swap.py COPY 27 31` makes the dragons fight (saves/dragons) a fight with four Beholders
(effect 0x75, the eye rays) that keep the dragon's picture. No game data is stored here.
"""
import sys, struct
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import dax
def pack_rle(raw):
    out = bytearray(); i = 0; n = len(raw)
    while i < n:
        j = i
        while j < n and j - i < 127 and raw[j] == raw[i]:
            j += 1
        if j - i >= 3:
            out += bytes([256 - (j - i), raw[i]]); i = j; continue
        j = i
        while j < n and j - i < 127:
            if j + 2 < n and raw[j] == raw[j + 1] == raw[j + 2]:
                break
            j += 1
        out += bytes([j - i - 1]) + raw[i:j]; i = j
    assert dax.unrle(bytes(out), n) == bytes(raw)
    return bytes(out)
def swap(path, dst, src):
    f = dax.DaxFile(str(path))
    blocks = [(e.id, bytearray(f.block(e))) for e in f.entries]
    d = dict(blocks)
    # a monster with no items / effects has no block in that file: DST then loses its block (or gains SRC's)
    blocks = [(i, d[src] if i == dst else b) for i, b in blocks if i != dst or src in d]
    if dst not in d and src in d:
        blocks = sorted(blocks + [(dst, d[src])])
    index = bytearray(); data = bytearray()
    for bid, b in blocks:
        comp = pack_rle(bytes(b))
        index += struct.pack('<BiHH', bid, len(data), len(b), len(comp)); data += comp
    Path(path).write_bytes(struct.pack('<H', len(index)) + index + data)
g, dst, src = Path(sys.argv[1]), int(sys.argv[2]), int(sys.argv[3])
for n in ('MON1CHA.DAX', 'MON1SPC.DAX', 'MON1ITM.DAX'):
    swap(g / n, dst, src)
