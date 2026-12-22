#!/usr/bin/env python3
"""Build Curse's text catalogue (CotabTextCatalog.cs) from PoR's (PorTextCatalog.cs).

For every PoR key, the PoR routine that prints the string is found (a `mov di,imm / push cs / push di` string
reference in its overlay unit), its Curse partner is taken from docs/re/cotab-routine-ledger.md, and the key gets the
Curse string that partner references when its bytes equal PoR's. Two fall-backs: a string with PoR's bytes found once
in Curse's GAME.OVR, and the hand-checked keys in ACCEPTED (same job, other wording: the aligned string reference of
the paired routine, read in both programs). PoR's START.EXE keys moved into Curse's overlay (unit tpov_00ed), so
Curse's catalogue holds only GAME.OVR offsets. Prints the C# entries (offsets only, no text) and a summary of the keys
left out on stderr.

usage: cotab_text_catalog.py --por-export DIR --cotab-export DIR --por-ovr GAME.OVR --cotab-ovr GAME.OVR [--repo DIR]
"""
import argparse, bisect, json, os, re, sys

# Keys whose Curse string has other wording for the same job (read in both routines, s87): key -> how it was checked.
ACCEPTED = {
    'Msg.HmenuButton': 'HMENU button line, same routine (tpov_0039 HMENU), words reordered',
    'Msg.Interrupted': 'rest interrupted line, same routine, other sentence',
    'PartyMsg.ModifyPrompt': 'party menu Modify prompt, shorter',
    'CombatMsg.SelectCoin': 'coin type prompt, one trailing space more',
}
# Keys paired by hand where the routines' string references do not align: key -> (Curse GAME.OVR offset, how checked).
HAND = {
    'Msg.LostDuel': (0x6673, 'the summary tpov_0045:0abc\'s lost line, worded for any lost fight: Curse also shows it '
                             'outside a duel ($7EE6 set, no winner; s104)'),
    # the spell list titles of tpov_00af:347c (kinds 1, 5, 6; CS:3433 / 345E / 346A; s114), Curse's own wording
    'Msg.InSpellBook': (0x2A490, 'list title kind 1, "in Grimoire" (PoR "in Spell Book")'),
    'Msg.ToBeMemorised': (0x2A4BB, 'list title kind 5, "to Memorize"'),
    'Msg.ToBeScribed': (0x2A4C7, 'list title kind 6, "to Scribe"'),
    'Msg.CampPrompt': (0x1B382, 'the camp menu\'s prompt, no trailing space: the items start at column 5 (DOSBox-X s121)'),
    'Msg.RestMenu': (0x2B460, 'the rest-time menu tpov_00b6:0751 (CS:070A): Days / Hours / Mins / Add / Subtract (s117)'),
    # s151: the unpaired keys whose Curse string sits at the same place in the partner routine
    'Msg.IsItADeal': (0x297E2, 'the sell routine\'s copy (tpov_00af:27c2), between GoldPiecesForYour and Sold; 0x29A24 is IdentifyDeal'),
    'Msg.CombatOnly': (0x2F21F, '"can\'t be cast here...", first string of the camp cast tpov_00c2:12e1'),
    'CombatMsg.Blocked': (0xB06F, '"can\'t go there", tpov_0057:0b26'),
    # the camp Display's labels (tpov_009d:103a), key n = CampSpells.AllLabelledEffects[n]; 14-18 are Curse's own (OwnKeys)
    'EffectLabel.0': (0x19E88, 'id 4 Dispel Evil'), 'EffectLabel.1': (0x19E94, 'id 7 Faerie Fire'),
    'EffectLabel.2': (0x19EA0, 'id 27 Fumbling'), 'EffectLabel.4': (0x19EB2, 'id 35 Confused'),
    'EffectLabel.6': (0x19EC9, 'id 50 Hot Fire Shield'), 'EffectLabel.7': (0x19ED9, 'id 54 Cold Fire Shield'),
    'EffectLabel.14': (0x19F10, 'id 63 Minor Globe of Invulnerability'), 'EffectLabel.15': (0x19F2F, 'id 68 enfeebled'),
    'EffectLabel.16': (0x19F39, 'id 69 invisible to animals'), 'EffectLabel.17': (0x19F64, 'id 73 protected from dragon breath'),
    'EffectLabel.18': (0x19F81, 'id 77 berserk'),
    # Curse's own keys (CotabTextCatalog.OwnKeys): the NPC share line tpov_0045:150e in four parts, his / her by sex
    'Msg.NpcHidesShare': (0x7145, 'NPC share line, its verb (tpov_0045:150e, CS:14C8; s104)'),
    'Msg.NpcHis': (0x7157, 'NPC share line, sex 0 (CS:14DA)'),
    'Msg.NpcHer': (0x7163, 'NPC share line, other sex (CS:14E6)'),
    'Msg.NpcShareEnd': (0x715B, 'NPC share line, its end (CS:14DE)'),
    # Curse's own keys: camp Alter's Pics menu tpov_009d:1d38 (s139), pictures DS:4FD7 and animation DS:4FD8
    'Msg.CotabPicsOn': (0x1AC6D, 'Alter Pics, pictures on (CS:1CFF)'),
    'Msg.CotabAnimationOn': (0x1AC77, 'Alter Pics, animation on (CS:1D09)'),
    'Msg.CotabAnimationOff': (0x1AC86, 'Alter Pics, animation off (CS:1D18)'),
    'Msg.CotabPicsOff': (0x1AC96, 'Alter Pics, pictures off (CS:1D28)'),
    # Curse's own keys: the effect handlers' texts (unit tpov_0064, docs/re/cotab-spells.md §10)
    'EffectMsg.CotabSnakes': (0xFFAB, 'Sticks to Snakes 0x03, tpov_0064:00dc, CS:00C4'),
    'EffectMsg.CotabStupid': (0x11465, 'Feeblemind 0x44, tpov_0064:1595, CS:157E'),
    'EffectMsg.CotabLostSpell': (0x1146F, 'Feeblemind 0x44, CS:1588'),
    'EffectMsg.CotabUnaffected': (0x115AB, 'item power 0x49, tpov_0064:16d2, CS:16C4'),
    'EffectMsg.CotabRunsAway': (0x10892, 'Confusion 0x23, tpov_0064:09d9, CS:09AB'),
    'EffectMsg.CotabConfused': (0x1089C, 'Confusion 0x23, CS:09B5'),
    'EffectMsg.CotabBerserk': (0x108A8, 'Confusion 0x23, CS:09C1'),
    'EffectMsg.CotabEnraged': (0x108B5, 'Confusion 0x23, CS:09CE'),
    'EffectMsg.CotabZapped': (0x12850, 'Fire Shield 0x8F, tpov_0064:2975, CS:2969'),
    'EffectMsg.CotabDispelled': (0x128DF, 'Dispel Evil 0x91, tpov_0064:2a19, CS:29F8'),
    'EffectMsg.CotabResistsDispelEvil': (0x128EC, 'Dispel Evil 0x91, CS:2A05'),
    'EffectMsg.CotabSuffocates': (0x10255, 'suffocation 0x0D, tpov_0064:0379, CS:036E'),
    'EffectMsg.CotabGoesBerzerk': (0x1168D, 'berserk 0x4D, tpov_0064:17b3, CS:17A6'),
    'EffectMsg.CotabParalyzed': (0x123FD, 'paralysing 0x7A, tpov_0064:2523, CS:2516'),
    'EffectMsg.CotabEngulfs': (0x17391, 'engulf 0x39, tpov_008d:4032, CS:4029 (the name follows)'),
    'EffectMsg.CotabHugs': (0x17B6E, 'hug 0x60, tpov_008d:480c, CS:4806 (the name follows)'),
    'EffectMsg.CotabFlameType': (0x32BBE, 'Fire Shield menu, tpov_00c2:4c42, CS:4C09'),
    'EffectMsg.CotabHotCold': (0x32BCB, 'Fire Shield menu words, CS:4C16'),
    'EffectMsg.CotabAbortSpell': (0x32BE2, 'Fire Shield second menu, CS:4C2D'),
    'EffectMsg.CotabAbortYesNo': (0x32BF0, 'Fire Shield second menu words, CS:4C3B'),
    'EffectMsg.CotabMiscasts': (0x2F26B, 'the miscast, tpov_00c2:12e1, CS:12B6'),
    'EffectMsg.CotabTeleports': (0x328DC, 'Dimension Door, tpov_00c2:4931, CS:4927'),
    'EffectMsg.CotabDeadlyCloud': (0x32F30, 'Cloud Kill, tpov_00c2:4f95, CS:4F7B'),
    'EffectMsg.CotabTerror': (0x32A7A, 'Fear, tpov_00c2:4ae2'),
    'EffectMsg.CotabClumsy': (0x32D97, 'Fumble, tpov_00c2:4df6'),
    'EffectMsg.CotabEntangled': (0x32663, 'Entangle, tpov_00c2:46bb'),
    'EffectMsg.CotabHighlighted': (0x3271D, 'Faerie Fire, tpov_00c2:4777'),
    'EffectMsg.HealedBy62': (0x3206D, 'the healing potion, tpov_00c2 id 62'),
    # Curse's monster specials tpov_00c2:585e-:62a4 and the rays tpov_008d:42f2 (cotab-spells.md §10)
    'EffectMsg.CotabGazes': (0x337F3, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabReflects': (0x337FC, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabStoned': (0x33809, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabBreathes': (0x33A08, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabSpitsAcid': (0x33B82, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabSpitsAndMisses': (0x33B8D, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabBreathesAcid': (0x33CCB, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabBreathesFire': (0x33EAB, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabBitesFire': (0x34038, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabThrowsLightning': (0x34155, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabIsParalyzed': (0x3424C, 'monster specials, tpov_00c2:585e-:62a4'),
    'EffectMsg.CotabDisintegrateRay': (0x175E3, 'the rays 0x57, tpov_008d:42f2'),
    'EffectMsg.CotabDisintegrated': (0x175FC, 'the rays 0x57, tpov_008d:42f2'),
    'EffectMsg.CotabStoneRay': (0x1760E, 'the rays 0x57, tpov_008d:42f2'),
    'EffectMsg.CotabRayStoned': (0x17629, 'the rays 0x57, tpov_008d:42f2'),
    'EffectMsg.CotabDeathRay': (0x17633, 'the rays 0x57, tpov_008d:42f2'),
    'EffectMsg.CotabRayKilled': (0x17645, 'the rays 0x57, tpov_008d:42f2'),
    'EffectMsg.CotabWoundsYou': (0x1764F, 'the rays 0x57, tpov_008d:42f2'),
}
# PoR's own end sequence, intro credits, passwords and file name: Curse has none of them.
POR_ONLY = re.compile(r'^(End\.|Intro\.|Hall\.(Password|Understood)$|Fight\.Password$)')


def pstr(b, o):
    return bytes(b[o:o + 1 + b[o]])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--por-export', required=True)
    ap.add_argument('--cotab-export', required=True)
    ap.add_argument('--por-ovr', required=True)
    ap.add_argument('--cotab-ovr', required=True)
    ap.add_argument('--repo', default=os.path.join(os.path.dirname(__file__), '..', '..'))
    a = ap.parse_args()

    def load(export, ovr):
        m = json.load(open(os.path.join(export, 'map.json')))
        img = open(os.path.join(export, 'image.bin'), 'rb').read()
        root = [u for u in m['units'] if u['name'] == 'root'][0]
        return dict(start=img[:root['size']], ovr=open(ovr, 'rb').read(),
                    units=[u for u in m['units'] if u.get('source') == 'GAME.OVR'])

    por, cot = load(a.por_export, a.por_ovr), load(a.cotab_export, a.cotab_ovr)
    pl = open(os.path.join(a.repo, 'docs/re/routine-ledger.md')).read()
    cl = open(os.path.join(a.repo, 'docs/re/cotab-routine-ledger.md')).read()
    pstarts = sorted(int(x, 16) for x in re.findall(r'^\| (0x[0-9A-F]+) \|', pl, re.M))
    psstarts = sorted(int(x, 16) for x in re.findall(r'^\| START (0x[0-9A-F]+) \|', pl, re.M))
    rows = re.findall(r'^\| (?:tpov_[0-9a-f]+:[0-9a-f]+|root:[0-9a-f]+) \| (0x[0-9A-F]+|—) \| \d+ \| (START 0x[0-9A-F]+|0x[0-9A-F]+|—)',
                      cl, re.M)
    cstarts = sorted(int(c, 16) for c, _ in rows if c.startswith('0x'))
    p2c = {int(p, 16): int(c, 16) for c, p in rows if c.startswith('0x') and p.startswith('0x')}
    ps2c = {int(p.split()[1], 16): int(c, 16) for c, p in rows if c.startswith('0x') and p.startswith('START')}

    def unit(g, off):
        return next(u for u in g['units'] if u['file_offset'] <= off < u['file_offset'] + u['size'])

    def extent(starts, off):
        k = bisect.bisect_right(starts, off) - 1
        return starts[k], (starts[k + 1] if k + 1 < len(starts) else off + 0x400)

    def refs(g, lo, hi):
        u, b, out = unit(g, lo), g['ovr'], []
        for i in range(lo, hi - 4):
            if b[i] == 0xBF and b[i + 3] == 0x0E and b[i + 4] == 0x57:
                so = u['file_offset'] + (b[i + 1] | b[i + 2] << 8)
                if so < u['file_offset'] + u['size']:
                    out.append((i, so))
        return out

    def curse_refs(cs):
        return refs(cot, cs, extent(cstarts, cs)[1])

    src = open(os.path.join(a.repo, 'src/GoldBox.Data/Por/PorTextCatalog.cs')).read()
    ov_part, img_part = src.split('IReadOnlyDictionary<string, int> Image = new')[:2]
    img_part = img_part.split('};')[0]
    entry = r'\["([^"]+)"\] = (0x[0-9A-Fa-f]+)'
    ovk = [(k, int(o, 16)) for k, o in re.findall(entry, ov_part.split('Overlay = new')[1])]
    imk = [(k, int(o, 16)) for k, o in re.findall(entry, img_part)]

    found, left = {}, {}
    for k, o in ovk:
        if POR_ONLY.match(k) or k == 'End.File':
            left[k] = 'PoR only'
            continue
        s, u = pstr(por['ovr'], o), unit(por, o)
        sites = [i for i, so in refs(por, u['file_offset'], u['file_offset'] + u['size']) if so == o]
        pick, aligned = None, None
        for site in sites:
            rs, re_ = extent(pstarts, site)
            if rs not in p2c:
                continue
            cr, pr = curse_refs(p2c[rs]), refs(por, rs, re_)
            same = [so for _, so in cr if pstr(cot['ovr'], so) == s]
            if same:
                pick = (same[0], 'routine')
                break
            if len(pr) == len(cr):
                aligned = cr[[j for j, (ii, _) in enumerate(pr) if ii == site][0]][1]
        if not pick:
            hits = [m.start() for m in re.finditer(re.escape(s), cot['ovr'])]
            if len(hits) == 1:
                pick = (hits[0], 'content')
            elif k in ACCEPTED and aligned:
                pick = (aligned, 'accepted')
            elif len(hits) > 1:
                left[k] = f'{len(hits)} copies, reader not paired'
            else:
                left[k] = 'other wording [?]' if aligned else 'not found [?]'
        if pick:
            found[k] = pick
    for k, o in imk:
        s, pick = pstr(por['start'], o), None
        for rs in psstarts:
            _, re_ = extent(psstarts, rs)
            b = por['start']
            reads = any(b[i] == 0xBF and b[i + 3] == 0x0E and b[i + 4] == 0x57
                        and 0 <= o - (b[i + 1] | b[i + 2] << 8) <= rs and (o - (b[i + 1] | b[i + 2] << 8)) % 16 == 0
                        for i in range(rs, re_ - 4))
            if reads and rs in ps2c:
                same = [so for _, so in curse_refs(ps2c[rs]) if pstr(cot['ovr'], so) == s]
                if same:
                    pick = (same[0], 'routine (START → overlay)')
                    break
        if pick:
            found[k] = pick
        else:
            left[k] = 'not found [?]'
    for k, (off, how) in HAND.items():
        left.pop(k, None)
        found[k] = (off, 'hand')
    for k, (off, how) in found.items():
        print(f'        ["{k}"] = 0x{off:X},' + (f' // {how}' if how != 'routine' else ''))
    kinds = {}
    for k, why in left.items():
        kinds.setdefault(why, []).append(k)
    print(f'found {len(found)}, left out {len(left)}', file=sys.stderr)
    for why, ks in kinds.items():
        print(f'  {why}: {len(ks)}: {" ".join(ks)}', file=sys.stderr)


if __name__ == '__main__':
    main()
