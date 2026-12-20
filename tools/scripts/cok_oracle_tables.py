#!/usr/bin/env python3
"""CoK v1.2's two fight dispatch tables, read off the program after its own builders ran (cok_oracle.CokEmu), next to
Curse v1.3's, paired through the CoK routine ledger (s219 lane K2; docs/re/cok-effects.md).

    python3 -P -E cok_oracle_tables.py OUT.json        (GOLDBOX_COK_DIR and GOLDBOX_COTAB_DIR set)

CoK: the effect-handler table DS:6B94 + 4·id (ids 1..120; dispatcher GAME.OVR 0x3418C ``lcall [di+6B94h]``) is
filled by tpov_0065:38ea (0x144D2) and, for some ids, by the spell-table builder tpov_00ba:58ed (0x334F8), which
fills the spell-routine table DS:6E3A + 4·id (ids 0..107; caller 0x2F31D ``lcall [di+6E3Ah]``).
Curse: DS:6FC0 + 4·id (1..147) by tpov_0064:2ad8 and tpov_00c2:658f, spells DS:72BA + 4·id (0..100).
Each entry is a far pointer to an overlay stub (CD 3F, then the routine's offset in its unit); the unit is named
tpov_<stub paragraph>. Output: per table, id -> "tpov_XXXX:YYYY" (null when unset), and the ledger's pairing of
each CoK routine (Curse partner, verdict) where the ledger has a row. Nothing from the game is stored.
"""
import json
import os
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cok_oracle import CokEmu  # noqa: E402
from por_emu import Emu  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def unit_off(e, p):
    for fo, _size, q in e.units:
        if q == p:
            return fo
    raise KeyError(hex(p))


def resolve(e, off):
    """The routine a table entry at DS:off points to, as tpov_XXXX:YYYY (None when unset)."""
    o, s = struct.unpack('<HH', e.rb(e.ds(off), 4))
    if (o, s) == (0, 0):
        return None
    if s not in e.stubs:
        return 'far %04x:%04x' % (s, o)
    lin = s * 16 + o
    if e.rb(lin, 2) != b'\xcd\x3f':
        return 'far %04x:%04x' % (s, o)
    r = struct.unpack('<H', e.rb(lin + 2, 2))[0]
    return 'tpov_%04x:%04x' % (s, r)


def table(e, base, ids):
    return {i: resolve(e, base + 4 * i) for i in ids}


def ledger():
    """CoK routine -> (Curse partner, grade, verdict) from docs/re/cok-routine-ledger.md's unit tables."""
    rows = {}
    with open(os.path.join(ROOT, 'docs', 're', 'cok-routine-ledger.md')) as f:
        for line in f:
            if not line.startswith('| tpov_'):
                continue
            c = [x.strip() for x in line.strip().strip('|').split('|')]
            if len(c) >= 11 and re.match(r'0x[0-9A-F]+$', c[1]):
                rows[c[0]] = dict(curse=c[3] if c[3] != '—' else None, grade=c[4], verdict=c[10])
    return rows


def gone():
    """Curse routines with no CoK partner (the ledger's GONE table)."""
    out = set()
    with open(os.path.join(ROOT, 'docs', 're', 'cok-routine-ledger.md')) as f:
        inside = False
        for line in f:
            if line.startswith('<!-- gen:gone'):
                inside = True
            elif line.startswith('<!-- /gen:gone'):
                break
            elif inside and line.startswith('| tpov_'):
                out.add(line.split('|')[1].strip())
    return out


def main(out):
    k = CokEmu()
    k.call(0x144D2)
    k.call(unit_off(k, 0xBA) + 0x58ED)
    cok_h = table(k, 0x6B94, range(1, 121))
    cok_s = table(k, 0x6E3A, range(0, 108))
    cg = os.environ['GOLDBOX_COTAB_DIR']
    with open(os.path.join(cg, 'START.EXE'), 'rb') as a, open(os.path.join(cg, 'GAME.OVR'), 'rb') as b:
        c = Emu(a.read(), b.read())
    c.call(unit_off(c, 0x64) + 0x2AD8)
    c.call(unit_off(c, 0xC2) + 0x658F)
    cur_h = table(c, 0x6FC0, range(1, 148))
    cur_s = table(c, 0x72BA, range(0, 101))
    led = ledger()
    pair = {r: led.get(r) for r in sorted({v for v in list(cok_h.values()) + list(cok_s.values()) if v})}
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, 'w') as f:
        json.dump(dict(program='CoK v1.2 / Curse v1.3 GAME.OVR', cok_handlers=cok_h, cok_spells=cok_s,
                       curse_handlers=cur_h, curse_spells=cur_s, ledger=pair, gone=sorted(gone())), f, indent=1)
    print(sum(v is not None for v in cok_h.values()), 'CoK handlers,', sum(v is not None for v in cok_s.values()),
          'CoK spells,', sum(v is not None for v in cur_h.values()), 'Curse handlers,',
          sum(v is not None for v in cur_s.values()), 'Curse spells')


if __name__ == '__main__':
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    main(sys.argv[1])
