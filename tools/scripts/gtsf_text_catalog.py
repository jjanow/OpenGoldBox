#!/usr/bin/env python3
"""Build Gateway's text catalogue (src/GoldBox.Data/Gtsf/GtsfTextCatalog.Overlay.cs) from Curse's (CotabTextCatalog.cs).

Each routine of Gateway's GAME.OVR is aligned instruction by instruction with its partner in Curse (pairs.tsv, score 0.3
and up); a Curse key takes the string its partner instruction references when the bytes are equal, else the one string of
Gateway's overlay with Curse's bytes. HAND holds the keys checked by hand (other wording, or a string found several
times). Every other string the overlay code references gets a key of its own by place: Gtsf.<unit>.<code offset>. Left
out: file names, the debug menu (00a6), the map editor (00a9) and the script opcode names (013d). Offsets only, no text.

usage: gtsf_text_catalog.py --ghidra DIR --cotab-ovr GAME.OVR --gtsf-ovr GAME.OVR [--repo DIR] > GtsfTextCatalog.Overlay.cs
(DIR holds gtsf12/ and cotab13/ with their .export folders and gtsf12/pairs.tsv; needs capstone)
"""
import argparse, collections, difflib, json, os, re, sys

EXCLUDED = {'tpov_00a6', 'tpov_00a9', 'tpov_013d'}
FILE_NAME = re.compile(rb'[*A-Za-z0-9]*\.[A-Za-z]{2,3}')
OPEN = re.compile(rb'\x55\x8b\xec|\x55\x89\xe5')
# Same job, other wording (read in both routines), or picked by the order of the strings in the unit.
HAND = {
    'Msg.MonstersRejoice': 0x84B6, 'EffectMsg.CotabStoneRay': 0x1A842, 'Msg.AlreadyScribing': 0x1F82E, 'Msg.Exp': 0x2DA19,
    'EffectMsg.Praying': 0x383B0, 'PartyMsg.ChooseFunction': 0x26840, 'Hall.ChooseFunction': 0x26840,
    'PartyMsg.YouDump': 0x28D3C, 'PartyMsg.OutBack': 0x28D46, 'PartyMsg.QuitUnsaved': 0x268A8,
    'PartyMsg.AddPaladinEvil': 0x29E74, 'EffectMsg.Affected': 0x36A1D, 'EffectMsg.Protected': 0x36A5E,
    'EffectMsg.Silenced': 0x37176, 'EffectMsg.Invisible': 0x373CF, 'EffectMsg.Weakened': 0x374BA,
    'EffectMsg.Paralyzed': 0x38F66, 'EffectMsg.HealedBy62': 0x38FA8, 'EffectMsg.InvisibleItem': 0x39007,
    'Pick.Select': 0x41EA6, 'Pick.Exit': 0x41EB3, 'CombatMsg.SpeedExit': 0xCCC6, 'Msg.AcLabel': 0x2E007,
    'Msg.HpLabel': 0x2E013, 'Msg.Thac0Label': 0x2E020, 'Msg.DamageLabel': 0x2E02C, 'Msg.Encumbrance': 0x2E033,
    'Msg.Movement': 0x2E040, 'PartyMsg.OverwriteEnd': 0x2284F,
    # Curse's START.EXE strings that sit in Gateway's overlay
    'PartyMsg.CouldntFind': 0x53247, 'PartyMsg.CouldntFindEnd': 0x53256,
    # Gateway's own lines the shell shows by name
    'Msg.GtsfNoTreasure': 0x7720, 'Msg.GtsfMissionDone': 0x216BF, 'Msg.GtsfMissionItems': 0x216E0, 'Msg.GtsfRing': 0x216FE,
    'Msg.GtsfStatuetteEast': 0x2170F, 'Msg.GtsfStatuetteWest': 0x21725, 'Msg.GtsfStatuetteNorth': 0x2173B,
    'Msg.GtsfStatuetteSouth': 0x21752, 'CombatMsg.GtsfMazeClear': 0x4A536, 'CombatMsg.GtsfMazeGoOn': 0x4A554,
    'CombatMsg.GtsfMazeEdge': 0x4A570,
}


def units(ghidra, export):
    d = os.path.join(ghidra, export)
    img = open(os.path.join(d, 'image.bin'), 'rb').read()
    us = {}
    for u in json.load(open(os.path.join(d, 'map.json')))['units']:
        if u.get('source') == 'GAME.OVR':
            us[u['name']] = (u['file_offset'], img[u['image_offset']:u['image_offset'] + u['size']])
    return us


def main():
    a = argparse.ArgumentParser()
    a.add_argument('--ghidra', required=True); a.add_argument('--cotab-ovr', required=True)
    a.add_argument('--gtsf-ovr', required=True); a.add_argument('--repo', default='.')
    a = a.parse_args()
    from capstone import Cs, CS_ARCH_X86, CS_MODE_16
    md = Cs(CS_ARCH_X86, CS_MODE_16)
    G, C = units(a.ghidra, 'gtsf12/gtsf12.export'), units(a.ghidra, 'cotab13/cotab13.export')
    go, co = open(a.gtsf_ovr, 'rb').read(), open(a.cotab_ovr, 'rb').read()

    def string(b, o):
        return bytes(b[o:o + 1 + b[o]]) if 0 <= o < len(b) else b''

    def routine(us, name, off):
        c = us[name][1]
        e = OPEN.search(c, off + 3)
        r = [(i.address, i.mnemonic, i.op_str) for i in md.disasm(c[off:e.start() if e else len(c)], off)]
        if len(r) > 3 and r[2][1] == 'mov' and r[2][2].startswith('ax') and 'call' in r[3][1]:
            del r[2:4]  # Gateway's stack check
        return r

    def mask(i):
        _, m, o = i
        if m[0] == 'j' or 'call' in m:
            return m
        return m + ' ' + re.sub(r'0x[0-9a-f]{2,4}\b', 'N', re.sub(r'bp - (0x[0-9a-f]+|\d+)', 'bp - L', o))

    def string_ref(r, k):
        x = re.fullmatch(r'di, 0x([0-9a-f]+)', r[k][2]) if r[k][1] == 'mov' else None
        return int(x[1], 16) if x and k + 1 < len(r) and r[k + 1][1:] == ('push', 'cs') else None

    votes = collections.defaultdict(collections.Counter)
    for line in open(os.path.join(a.ghidra, 'gtsf12/pairs.tsv')).read().split('\n')[1:]:
        f = line.split('\t')
        if len(f) < 4 or f[2] == '-' or float(f[3]) < .3:
            continue
        (gu, g), (cu, c) = f[0].split(':'), f[2].split(':')
        if gu not in G or cu not in C:
            continue
        A, B = routine(G, gu, int(g, 16)), routine(C, cu, int(c, 16))
        for i, j, n in difflib.SequenceMatcher(None, [mask(x) for x in B], [mask(x) for x in A], autojunk=False).get_matching_blocks():
            for k in range(n):
                b, s = string_ref(B, i + k), string_ref(A, j + k)
                if b is not None and s is not None:
                    votes[C[cu][0] + b][G[gu][0] + s] += 1

    refs = {}  # file offset -> (unit, code offset) of every printable string an instruction references
    for name, (base, c) in G.items():
        for m in re.finditer(rb'\xbf(..)\x0e', c, re.S):
            x = int.from_bytes(m[1], 'little')
            s = string(c, x)
            if len(s) > 1 and len(s) == 1 + s[0] and all(32 <= b < 127 for b in s[1:]):
                refs[base + x] = (name, x)

    src = open(os.path.join(a.repo, 'src/GoldBox.Data/Cotab/CotabTextCatalog.cs')).read().split('public static int PairedWithPor')[0]
    out, left = {}, []
    for key, o in re.findall(r'\["([^"]+)"\] = (0x[0-9A-Fa-f]+)', src):
        s = string(co, int(o, 16))
        if key in HAND:
            continue
        v = votes.get(int(o, 16))
        if v and string(go, v.most_common(1)[0][0]) == s:
            out[key] = v.most_common(1)[0][0]
            continue
        hits = [m.start() for m in re.finditer(re.escape(s), go)]
        used = [h for h in hits if h in refs]
        if len(used) == 1 or len(hits) == 1:
            out[key] = (used or hits)[0]
        else:
            left.append(key)
    out.update(HAND)
    paired = len(out)
    taken = set(out.values())
    for at, (unit, x) in sorted(refs.items()):
        if at not in taken and unit not in EXCLUDED and not FILE_NAME.fullmatch(string(go, at)[1:]):
            out[f'Gtsf.{unit[5:]}.{x:04x}'] = at
    print('// Written by tools/scripts/gtsf_text_catalog.py: change the script, not this file.')
    print('namespace GoldBox.Data.Gtsf;\n\npublic static partial class GtsfTextCatalog\n{')
    print('    /// <summary>GAME.OVR file offsets by key: Curse\'s keys first, then Gateway\'s own by place.</summary>')
    print('    public static readonly IReadOnlyDictionary<string, int> Overlay = new Dictionary<string, int>\n    {')
    for key, at in out.items():
        print(f'        ["{key}"] = 0x{at:X},')
    print('    };\n}')
    print(f'{paired} of Curse\'s keys, {len(out) - paired} of its own; left out: {" ".join(left)}', file=sys.stderr)


main()
