#!/usr/bin/env python3
"""Build Pools of Darkness DOS v1.10's text catalogue (PodTextCatalog.cs) from Silver Blades' (SotsbTextCatalog.cs).

SotSB's keys are Curse's (and PoR's) plus SotSB's own. For each key the Pascal string SotSB's program holds at the key's
offset (GAME.OVR for the overlay keys, START.EXE's unpacked image for the single image keys; length byte included) is
searched in PoD's program:
  - in GAME.OVR, only copies code references count: `mov di,imm / push cs / push di` in the copy's overlay unit with
    imm = the copy's offset in the unit (the unit map is the Ghidra export's map.json); one copy: "content"; several:
    the one with SotSB's neighbouring string before or after it ("context"), else the first ("N copies, the first");
  - else in GAME.EXE's data segment (image 0x9E70 + DS), copies referenced as `mov di,imm / push ds / push di` in the
    overlay or the root code (imm = the DS offset); these keys go to the image list;
  - otherwise the key is left out ("other wording / not found [?]" or "not referenced [?]").
PoD's own tables are found through their readers (mov dx,size / mul dx / mov di,ax / add di,imm) and keyed by PoD's
codes: races DS:103D + 9·code (0..6), classes DS:0E57 + 27·code (0..17), genders DS:1115 + 7·g, alignments DS:107C +
17·a, status DS:1144 + 13·s, money DS:1123 + 11·k (platinum, gems, jewelry), the start menu DS:11B9 + 42·i (13 entries, each
keyed by SotSB's entry with the same words, case ignored; PoD's own entries get PartyMsg.PodMenuEntryN), the spell
level headings DS:0AAC + 41·level (Curse's Msg.SpellLevel1..9; one string per level) and the icon editor's menu lines
DS:3191 + 46·state (PartyMsg.IconMenu1..5).

Prints the C# entries (offsets only, no text) and a summary on stderr. With --text the left-out keys' SotSB strings are
printed too (for checking by hand; never paste them into docs).

usage: pod_text_catalog.py --sotsb DIR --pod DIR [--map map.json] [--repo DIR] [--text]
"""
import argparse, json, os, re, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gbitem import unexepack  # noqa: E402

SOTSB_DS = 0xDE20  # SotSB's data segment in the unpacked START.EXE image
POD_DS = 0x9E70    # PoD's (GAME.EXE, paragraph 0x9E7)

# PoD's image tables: key prefix, DS origin (index 0), stride, first index, last index (inclusive).
POD_TABLES = [
    ('PartyMsg.Race', 0x103D, 9, 0, 6),
    ('PartyMsg.Class', 0x0E57, 27, 0, 17),
    ('PartyMsg.Gender', 0x1115, 7, 0, 1),
    ('PartyMsg.Alignment', 0x107C, 17, 0, 8),
    ('PartyMsg.Status', 0x1144, 13, 0, 8),
    ('PartyMsg.Coin', 0x1123, 11, 0, 2),
    ('Msg.SpellLevel', 0x0AAC, 41, 1, 9),
    ('PartyMsg.IconMenu', 0x3191, 46, 1, 5),
]
MENU = (0x11B9, 42, 13)  # 13 entries; slot 13 holds another string (the next table)


def find(folder, name):
    for f in os.listdir(folder):
        if f.lower() == name.lower():
            return os.path.join(folder, f)
    raise SystemExit(f'{name} not in {folder}')


def pstr(b, o):
    return bytes(b[o:o + 1 + b[o]])


def printable(b, o):
    n = b[o]
    return n > 0 and o + 1 + n <= len(b) and all(0x20 <= c <= 0x7E for c in b[o + 1:o + 1 + n])


def hits(hay, s, lo=0):
    out, i = [], hay.find(s, lo)
    while i >= 0:
        out.append(i)
        i = hay.find(s, i + 1)
    return out


def before(b, o, limit=64):
    for st in range(max(0, o - limit), o):
        if st + 1 + b[st] == o and printable(b, st):
            return st
    return None


def keys_of(src, name):
    body = src.split(f'IReadOnlyDictionary<string, int> {name} = new')[1].split('\n    };')[0]
    return [(k, int(o, 16)) for k, o in re.findall(r'\["([^"]+)"\] = (0x[0-9A-Fa-f]+)', body)]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--sotsb', required=True)
    ap.add_argument('--pod', required=True)
    ap.add_argument('--repo', default=os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
    ap.add_argument('--text', action='store_true')
    ap.add_argument('--map', default=os.path.expanduser('~/snap/ghidra/common/pod110/pod110.export/map.json'))
    a = ap.parse_args()
    so = open(find(a.sotsb, 'GAME.OVR'), 'rb').read()
    si = unexepack(open(find(a.sotsb, 'START.EXE'), 'rb').read())[0]
    po = open(find(a.pod, 'GAME.OVR'), 'rb').read()
    pi = unexepack(open(find(a.pod, 'GAME.EXE'), 'rb').read())[0]

    src = open(os.path.join(a.repo, 'src/GoldBox.Data/Sotsb/SotsbTextCatalog.cs'), encoding='utf-8').read()
    ovk = keys_of(src, 'Overlay')
    imk = [(k, o) for k, o in keys_of(src, 'Image')
           if not re.match(r'PartyMsg\.(Race|Class|Gender|Alignment|Status|Coin|MenuEntry|IconMenu)\d', k)
           and not k.startswith('Msg.TempleName') and not k.startswith('Msg.SotsbSpellOrdinal')]
    # (key, SotSB string, SotSB buffer, offset) for every key to pair
    todo = [(k, pstr(so, o), so, o) for k, o in ovk if printable(so, o)] + \
           [(k, pstr(si, o), si, o) for k, o in imk if printable(si, o)]

    units = [u for u in json.load(open(a.map))['units'] if u.get('source') == 'GAME.OVR']
    referenced = set()
    for u in units:
        lo, hi = u['file_offset'], u['file_offset'] + u['size']
        for i in range(lo, hi - 4):
            if po[i] == 0xBF and po[i + 3] == 0x0E and po[i + 4] == 0x57:
                referenced.add(lo + (po[i + 1] | po[i + 2] << 8))
    ds_refs = set()
    for b in (po, pi[:POD_DS]):
        for i in range(len(b) - 4):
            if b[i] == 0xBF and b[i + 3] == 0x1E and b[i + 4] == 0x57:
                ds_refs.add(b[i + 1] | b[i + 2] << 8)

    ovr, img, left = {}, {}, {}
    for k, s, sb, so_off in todo:
        allh = hits(po, s)
        hs = [h for h in allh if h in referenced]
        if hs:
            if len(hs) == 1:
                ovr[k] = (hs[0], 'content')
                continue
            nxt = pstr(sb, so_off + len(s)) if so_off + len(s) < len(sb) and printable(sb, so_off + len(s)) else None
            pb = before(sb, so_off)
            prv = pstr(sb, pb) if pb is not None else None
            ctx = [h for h in hs if (nxt is not None and po[h + len(s):h + len(s) + len(nxt)] == nxt)
                   or (prv is not None and (pp := before(po, h)) is not None and pstr(po, pp) == prv)]
            ovr[k] = (ctx[0], 'context') if len(ctx) == 1 else (hs[0], f'{len(hs)} copies, the first')
            continue
        dh = [h for h in hits(pi, s, POD_DS) if h - POD_DS in ds_refs]
        if len(dh) >= 1:
            img[k] = (dh[0], f'DS:{dh[0] - POD_DS:04X}, referenced' + (f', {len(dh)} copies, the first' if len(dh) > 1 else ''))
        else:
            left[k] = 'not referenced [?]' if allh or hits(pi, s, POD_DS) else 'other wording / not found [?]'

    for prefix, org, stride, lo, hi in POD_TABLES:
        for i in range(lo, hi + 1):
            x = POD_DS + org + stride * i
            if printable(pi, x):
                img[f'{prefix}{i}'] = (x, f'DS:{org:04X}+{stride}*i')
    # the start menu: SotSB's entries by text
    sm = {pstr(si, o).lower(): k for k, o in keys_of(src, 'Image') if k.startswith('PartyMsg.MenuEntry') or k == 'PartyMsg.SotsbMenuEntryInput'}
    org, stride, count = MENU
    for j in range(count):
        x = POD_DS + org + stride * j
        k = sm.get(pstr(pi, x).lower(), f'PartyMsg.PodMenuEntry{j}')
        img[k] = (x, f'start menu entry {j}')

    print('    public static readonly IReadOnlyDictionary<string, int> Overlay = new Dictionary<string, int>\n    {')
    for k, (o, how) in sorted(ovr.items(), key=lambda kv: kv[1][0]):
        print(f'        ["{k}"] = 0x{o:X}, // {how}')
    print('    };\n')
    print('    public static readonly IReadOnlyDictionary<string, int> Image = new Dictionary<string, int>\n    {')
    for k, (o, how) in sorted(img.items(), key=lambda kv: kv[1][0]):
        print(f'        ["{k}"] = 0x{o:X}, // {how}')
    print('    };')
    total = len(todo)
    paired = sum(1 for k, *_ in todo if k in ovr or k in img)
    print(f'SotSB keys searched {total}, paired {paired} (overlay {len(ovr)}, data segment '
          f'{paired - len(ovr)}), left {len(left)}; PoD table keys {len(img) - (paired - len(ovr))}', file=sys.stderr)
    reasons = {}
    for k, why in left.items():
        reasons[why] = reasons.get(why, 0) + 1
    print('left out: ' + ', '.join(f'{n} {w}' for w, n in sorted(reasons.items())), file=sys.stderr)
    if a.text:
        for k, s, *_ in todo:
            if k in left:
                print(f'  {k}: {left[k]}: {s[1:].decode("latin1")!r}', file=sys.stderr)


if __name__ == '__main__':
    main()
