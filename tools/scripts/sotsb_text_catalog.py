#!/usr/bin/env python3
"""Build Secret of the Silver Blades' text catalogue (SotsbTextCatalog.cs) from Curse's (CotabTextCatalog.cs).

Curse's keys are PoR's plus Curse's own (cotab_text_catalog.py). For each key of Curse's overlay list, the Pascal
string Curse's GAME.OVR holds at the key's offset (length byte included) is searched in SotSB's GAME.OVR:
  - only copies that code references count: a `mov di,imm / push cs / push di` in the copy's overlay unit with
    imm = the copy's offset in the unit (as cotab_text_catalog.py; the unit map is the Ghidra export's map.json);
  - "content": one referenced copy;
  - "context": several, and exactly one has the same string right before or right after it in its pool as Curse's
    copy has (the routine's neighbouring constant); "N copies, the first": several with the same bytes, no single
    context (any copy gives the key's text);
  - otherwise the key is left out: "other wording / not found [?]" (no copy) or "not referenced [?]".
Curse's START.EXE tables (the image keys: start menu entries, the name tables, temple names, spell level headings,
icon menu lines; CotabTextCatalog.Image) are found through their readers (mov dx,size / mul dx / mov di,ax / add
di,imm / push ds / push di, SotSB's own size): the origin whose entries are all printable and at least half hold one of
Curse's entries ("N of M reworded" otherwise); the start menu's entries are keyed by Curse's text; SotSB's spell list
heading parts get own keys.

Prints the C# entries (offsets only, no text) and a summary of the keys left out on stderr. With --text the left-out
keys' Curse strings are printed too (for checking by hand; never paste them into docs).

usage: sotsb_text_catalog.py --cotab DIR --sotsb DIR [--map map.json] [--repo DIR] [--text]
"""
import argparse, json, os, re, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gbitem import unexepack  # noqa: E402

COTAB_DS = 0xABE0  # Curse's data segment in the unpacked image (CotabTextCatalog.DataSegmentImage)
SOTSB_DS = 0xDE20  # SotSB's (DGROUP 0x0DE2, ~/snap/ghidra/common/sotsb13/README.md)

# Curse's image tables (CotabTextCatalog.Image): key prefix, Curse's origin (index 0) image offset, Curse's stride,
# SotSB's stride, first index, last index, key of index i = prefix + (i - keyshift).
COTAB_TABLES = [
    ('PartyMsg.Race', COTAB_DS + 0xE9E, 10, 9, 0, 7, 0),  # SotSB: string[8], another order (docs §1)
    ('PartyMsg.Class', COTAB_DS + 0xCB8, 27, 27, 0, 17, 0),
    ('PartyMsg.Gender', COTAB_DS + 0xF87, 7, 7, 0, 1, 0),
    ('PartyMsg.Alignment', COTAB_DS + 0xEEE, 17, 17, 0, 8, 0),
    ('PartyMsg.Status', COTAB_DS + 0xFE2, 13, 13, 0, 9, 0),
    ('PartyMsg.Coin', COTAB_DS + 0xF95, 11, 11, 0, 6, 0),
    ('Msg.TempleName', COTAB_DS + 0xBD, 41, 41, 1, 10, 1),
    ('PartyMsg.IconMenu', COTAB_DS + 0x723, 41, 41, 1, 5, 0),
]
# The start menu (string[40]s, 42 bytes each): SotSB's has 13 entries (one more than Curse's 12); each entry takes the
# key of Curse's entry with its bytes, the new one SotSB's own key.
MENU = ('PartyMsg.MenuEntry', COTAB_DS + 0x553, 42, 12, 13, 'PartyMsg.SotsbMenuEntryInput')
# Curse's single image strings (CotabTextCatalog.Image): key -> image offset.
COTAB_SINGLE = {
    'PartyMsg.CouldntFind': 0x5E97, 'PartyMsg.CouldntFindEnd': 0x5EA6,
    'PartyMsg.StartWord': 0x0, 'PartyMsg.TitlePrompt': 0x6, 'PartyMsg.TitleWords': 0x25,
    'PartyMsg.DebugWord': COTAB_DS + 0x24EE, 'PartyMsg.MenuHotkeys': COTAB_DS + 0x52A,
}


# The title screen's strings (main program, root:008b), found by their readers, not by Curse's bytes.
TITLE_KEYS = ['PartyMsg.StartWord', 'PartyMsg.SotsbTitleLine1', 'PartyMsg.SotsbTitleLine2', 'PartyMsg.TitlePrompt',
              'PartyMsg.TitleWords', 'PartyMsg.SotsbDemoPrompt']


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


def hits(hay, s):
    out, i = [], hay.find(s)
    while i >= 0:
        out.append(i)
        i = hay.find(s, i + 1)
    return out


def before(b, o, limit=64):
    """The printable Pascal string ending right before offset o (its start), or None."""
    for st in range(max(0, o - limit), o):
        if st + 1 + b[st] == o and printable(b, st):
            return st
    return None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--cotab', required=True)
    ap.add_argument('--sotsb', required=True)
    ap.add_argument('--repo', default=os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
    ap.add_argument('--text', action='store_true')
    ap.add_argument('--map', default=os.path.expanduser('~/snap/ghidra/common/sotsb13/sotsb13.export/map.json'))
    a = ap.parse_args()
    co = open(find(a.cotab, 'GAME.OVR'), 'rb').read()
    so = open(find(a.sotsb, 'GAME.OVR'), 'rb').read()
    ci = unexepack(open(find(a.cotab, 'START.EXE'), 'rb').read())[0]
    si = unexepack(open(find(a.sotsb, 'START.EXE'), 'rb').read())[0]

    src = open(os.path.join(a.repo, 'src/GoldBox.Data/Cotab/CotabTextCatalog.cs'), encoding='utf-8').read()
    ov = src.split('IReadOnlyDictionary<string, int> Overlay = new')[1].split('\n    };')[0]
    keys = [(k, int(o, 16)) for k, o in re.findall(r'\["([^"]+)"\] = (0x[0-9A-Fa-f]+)', ov)]

    units = [u for u in json.load(open(a.map))['units'] if u.get('source') == 'GAME.OVR']
    referenced = set()
    for u in units:
        lo, hi = u['file_offset'], u['file_offset'] + u['size']
        for i in range(lo, hi - 4):
            if so[i] == 0xBF and so[i + 3] == 0x0E and so[i + 4] == 0x57:
                referenced.add(lo + (so[i + 1] | so[i + 2] << 8))
    found, left, img_keys = {}, {}, {}
    for k, o in keys:
        s = pstr(co, o)
        allh = hits(so, s)
        hs = [h for h in allh if h in referenced]
        pick = None
        if len(hs) == 1:
            pick = (hs[0], 'content')
        elif hs:
            nxt = pstr(co, o + len(s)) if o + len(s) < len(co) and printable(co, o + len(s)) else None
            pb = before(co, o)
            prv = pstr(co, pb) if pb is not None else None
            ctx = []
            for h in hs:
                n_ok = nxt is not None and so[h + len(s):h + len(s) + len(nxt)] == nxt
                pbs = before(so, h)
                p_ok = prv is not None and pbs is not None and pstr(so, pbs) == prv
                if n_ok or p_ok:
                    ctx.append(h)
            # every copy has the same bytes, so any copy gives the key's text; the context only picks the reader's
            pick = (ctx[0], 'context') if len(ctx) == 1 else (hs[0], f'{len(hs)} copies, the first')
        else:
            left[k] = 'not referenced [?]' if allh else 'other wording / not found [?]'
        if pick:
            found[k] = pick

    img = dict(img_keys)
    def readers(stride):
        """Origins of string arrays read as mov dx,stride / mul dx / mov di,ax / add di,imm / push ds / push di."""
        pat = bytes([0xBA, stride, 0, 0xF7, 0xE2, 0x8B, 0xF8, 0x81, 0xC7])
        out = set()
        for b in (si, so):
            for i in hits(b, pat):
                if b[i + 11:i + 13] == bytes([0x1E, 0x57]):
                    out.add(b[i + 9] | b[i + 10] << 8)
        return out

    for prefix, cbase, cstride, sstride, lo, hi, shift in COTAB_TABLES:
        want = {pstr(ci, cbase + cstride * i) for i in range(lo, hi + 1)}
        best = None
        for org in readers(sstride):
            at = [SOTSB_DS + org + sstride * i for i in range(lo, hi + 1)]
            if not all(x < len(si) and printable(si, x) for x in at):
                continue
            score = sum(pstr(si, x) in want for x in at)
            if 2 * score >= len(at) and (best is None or score > best[1]):
                best = (org, score)
        if best is None:
            for i in range(lo, hi + 1):
                left[f'{prefix}{i - shift}'] = 'image table not found [?]'
            continue
        org, score = best
        n = hi - lo + 1
        for i in range(lo, hi + 1):
            img[f'{prefix}{i - shift}'] = (SOTSB_DS + org + sstride * i,
                                           f'reader DS:{org:04X}+{sstride}*i' + (f', {n - score} of {n} reworded' if score < n else ''))
    prefix, cbase, stride, ccount, scount, own = MENU
    orgs = [o for o in readers(stride) if printable(si, SOTSB_DS + o)
            and pstr(si, SOTSB_DS + o) == pstr(ci, cbase)]
    if len(orgs) == 1:
        cw = {pstr(ci, cbase + stride * i).lower(): i for i in range(ccount)}
        for j in range(scount):
            x = SOTSB_DS + orgs[0] + stride * j
            k = cw.get(pstr(si, x).lower())  # one entry differs in case only
            img[f'{prefix}{k}' if k is not None else own] = (x, f'start menu entry {j}')
    else:
        for i in range(ccount):
            left[f'{prefix}{i}'] = 'start menu not found [?]'
    # SotSB's spell lists build the level heading from two parts (Curse: one string[40] per level, Msg.SpellLevelN):
    # the ordinal string[3] DS:org + 4·level, then the word DS:w (mov di,ax / shl di,1 / shl di,1 / add di,org /
    # push ds / push di / call, then mov di,w / push ds / push di, at OVR 0x2CB3B and two more). Own keys.
    pat = bytes([0x8B, 0xF8, 0xD1, 0xE7, 0xD1, 0xE7, 0x81, 0xC7])
    heads = set()
    for i in hits(so, pat):
        j = i + len(pat)
        if so[j + 2:j + 4] == bytes([0x1E, 0x57]) and so[j + 9] == 0xBF and so[j + 12:j + 14] == bytes([0x1E, 0x57]):
            heads.add((so[j] | so[j + 1] << 8, so[j + 10] | so[j + 11] << 8))
    if len(heads) == 1:
        org, word = heads.pop()
        if all(printable(si, SOTSB_DS + org + 4 * lv) for lv in range(1, 10)) and printable(si, SOTSB_DS + word):
            for lv in range(1, 10):
                img[f'Msg.SotsbSpellOrdinal{lv}'] = (SOTSB_DS + org + 4 * lv, f'spell list heading, ordinal (DS:{org:04X}+4*level)')
            img['Msg.SotsbSpellLevelWord'] = (SOTSB_DS + word, 'spell list heading, the word after the ordinal')
    # the camp's Memorize / Scribe question tpov_00e1:10a7 / :0e92: the verb, then " these spells?" (s158)
    for k, o in (('MemorizeWord', 0x065C), ('ScribeWord', 0x0666), ('TheseSpells', 0x03C8)):
        img[f'Msg.Sotsb{k}'] = (SOTSB_DS + o, 'camp Memorize / Scribe question')
    for k in (f'Msg.SpellLevel{lv}' for lv in range(1, 10)):
        left[k] = 'SotSB builds the heading from two strings (Msg.SotsbSpellOrdinalN + Msg.SotsbSpellLevelWord)'
    for k, o in COTAB_SINGLE.items():
        hs = hits(si, pstr(ci, o))
        if len(hs) == 1:
            img[k] = (hs[0], 'content')
        elif k not in TITLE_KEYS:
            left[k] = f'image: {len(hs)} copies [?]'
    # The main program's title screen (root:008b, s155): its own words, found by their readers in the code segment
    # (mov di,imm / push cs / push di): the start word ParamStr(1) is compared with (then jz/jnz), the two title lines
    # (string copy, then the write at column 10, rows 0x16 / 0x17), the title menu's prompt and words (copied, then the
    # menu's colours 13, 10, 15; the first such menu is the title's, the second the demo loop's prompt with the same words).
    def rx(pat):
        return [m for m in re.finditer(pat, si[:0x1000], re.S)]
    title = {}
    sw = rx(rb'\xbf(..)\x0e\x57\x9a....[\x74\x75]')
    lines = rx(rb'\xb0\x00\x50\xb0([\x16\x17])\x50\xb0\x00\x50\xb0\x0a\x50\x8d\x7e.\x16\x57\xbf(..)\x0e\x57')
    menus = rx(rb'\xbf(..)\x0e\x57\x9a....\x8d\x7e.\x16\x57\xbf(..)\x0e\x57\x9a....\xb0\x0d\x50\xb0\x0a\x50\xb0\x0f\x50')
    w = lambda b: b[0] | b[1] << 8
    if len(sw) == 1:
        title['PartyMsg.StartWord'] = (w(sw[0].group(1)), 'compared with ParamStr(1)')
    if [m.group(1) for m in lines] == [b'\x16', b'\x17']:
        title['PartyMsg.SotsbTitleLine1'] = (w(lines[0].group(2)), 'title screen, row 0x16')
        title['PartyMsg.SotsbTitleLine2'] = (w(lines[1].group(2)), 'title screen, row 0x17')
    if len(menus) == 2 and menus[0].group(2) == menus[1].group(2):
        title['PartyMsg.TitlePrompt'] = (w(menus[0].group(1)), 'title menu prompt')
        title['PartyMsg.TitleWords'] = (w(menus[0].group(2)), 'title menu words')
        title['PartyMsg.SotsbDemoPrompt'] = (w(menus[1].group(1)), 'the demo loop\'s menu prompt (the same words)')
    for k in TITLE_KEYS:
        if k in title and printable(si, title[k][0]):
            img[k] = title[k]
        else:
            left[k] = 'title screen reader not found [?]'

    # SotSB's own overlay strings (s156, docs/re/sotsb-start-menu.md): the offsets their routines push, read in Ghidra
    # (the start menu tpov_00ef:01a1, Add's sources tpov_00ef:3455, the character gate tpov_0100:40c8, the title's
    # credits page tpov_0047:029c); each checked to be a printable Pascal string here.
    own = {
        'PartyMsg.SotsbChooseFunction': 0x1D6B3, 'PartyMsg.SotsbMenuSelect': 0x1D6C6,
        'PartyMsg.SotsbQuitUnsaved': 0x1D6FB, 'PartyMsg.SotsbAddSources': 0x209F1,
        'PartyMsg.SotsbPickCharacter': 0x2B1ED, 'PartyMsg.SotsbPickWords': 0x2B1FD,
    }
    credits = [0x9b, 0xb7, 0xd5, 0xe1, 0xf1, 0x112, 0x134, 0x155, 0x175, 0x180, 0x192, 0x19c, 0x1bd, 0x1df, 0x1fc,
               0x20b, 0x216, 0x225, 0x233, 0x23d, 0x256, 0x279]
    for i, o in enumerate(credits):
        own[f'PartyMsg.SotsbCredit{i}'] = 0xD2 + o  # tpov_0047:0000 is GAME.OVR 0xD2
    # the effect handlers' own strings (s156, lane X; EffectHandlers.SotsbEffectTexts): the CS strings tpov_00a4 pushes
    # (tpov_00a4:0000 is GAME.OVR 0x10CCB) and the DS strings it joins with them ("is " DS:1B4D, "gains " DS:204D)
    for k, o in (('TurnedToStone', 0x174F), ('ParalyzedByPoison', 0x0000), ('Terrified', 0x2A29),
                 ('StaresBlankly', 0x22D5), ('Spits', 0x28A2), ('SpitsAndMisses', 0x28AB), ('Weakened', 0x1456),
                 ('MadeStupid', 0x21A0), ('AnItem', 0x0802)):
        own[f'EffectMsg.Sotsb{k}'] = 0x10CCB + o
    # the ageing test at a fight's end tpov_0089:0387 (tpov_0089:0000 is GAME.OVR 0xB3EB; Core SotsbAging)
    for k, o in (('Warning', 0x21F), ('Strain', 0x233), ('StrainEnd', 0x267), ('He', 0x26B), ('She', 0x26E),
                 ('Crumples', 0x272), ('Dies', 0x2AD), ('NoWitness', 0x2BB), ('Weeps', 0x2F9), ('Grief', 0x32B),
                 ('Body', 0x370)):
        own[f'Msg.SotsbAge{k}'] = 0xB3EB + o
    for k, o in (('Is', 0x1B4D), ('Gains', 0x204D), ('Poisoned', 0x2A51), ('Healed', 0x1C4D), ('Slowed', 0x2863),
                 ('GiantStrength', 0x32ED),
                 # the spell routines' words after "is " (s158, SotsbEffectTexts.BySpell)
                 ('Blessed', 0x224D),
                 ('Cursed', 0x2273),
                 ('Affected', 0x1D4D),
                 ('Protected', 0x1F4D),
                 ('ResistCold', 0x23A3),
                 ('Friendly', 0x243B),
                 ('Shielded', 0x24AD),
                 ('Held', 0x29DF),
                 ('ResistFire', 0x251F),
                 ('Silenced', 0x2545),
                 ('Charmed', 0x23C9),
                 ('Duplicated', 0x264F),
                 ('WeakenedSpell', 0x2675),
                 ('Blind', 0x270D),
                 ('Diseased', 0x2733),
                 ('Prayer', 0x296D),
                 ('Blinking', 0x27A5),
                 ('Hastened', 0x27F1),
                 ('Highlighted', 0x2CB1),
                 ('Invisible', 0x25DD),
                 ('Confused', 0x2759),
                 ('Stunned', 0x31E3)):
        img[f'EffectMsg.Sotsb{k}'] = (SOTSB_DS + o, 'effect handler text')
    # the character page tpov_0100:0041 / :078e (tpov_0100:0000 is GAME.OVR 0x27161; s156 lane P) and the after-combat
    # summary tpov_0072:09d7 ("no " at CS:09D3; "The party has found " DS:0310, "treasure!" DS:0326)
    for k, o in (('Status', 0x0), ('Years', 0x8), ('Level', 0x11), ('Experience', 0x17), ('Str', 0x23), ('Int', 0x28),
                 ('Wis', 0x2D), ('Dex', 0x32), ('Con', 0x37), ('Cha', 0x3C), ('HitPoints', 0x74B),
                 ('ArmorClass', 0x757), ('Encumbrance', 0x763), ('Thac0', 0x76F), ('Movement', 0x778),
                 ('Damage', 0x787)):
        own[f'Msg.SotsbSheet{k}'] = 0x27161 + o
    own['Msg.SotsbFoundNo'] = 0x744B
    img['Msg.SotsbFoundTreasure'] = (SOTSB_DS + 0x310, 'after-combat summary, row 10')
    img['Msg.SotsbFoundEnd'] = (SOTSB_DS + 0x326, 'after-combat summary, row 10 end')
    img['Msg.SotsbAgeContinue'] = (SOTSB_DS + 0xB54, "root:5e1d's prompt after each ageing page")
    for k, off in own.items():
        if printable(so, off):
            found[k] = (off, 'content')
        else:
            left[k] = 'own string not printable [?]'

    for k, (off, how) in found.items():
        print(f'        ["{k}"] = 0x{off:X},' + (f' // {how}' if how != 'content' else ''))
    print('    // image')
    for k, (off, how) in img.items():
        ds = f'DS:{off - SOTSB_DS:04X}' if off >= SOTSB_DS else f'root:{off:04x}'
        print(f'        ["{k}"] = 0x{off:X}, // {ds}, {how}')
    kinds = {}
    for k, why in left.items():
        kinds.setdefault(why, []).append(k)
    print(f'overlay {len(found)} of {len(keys)}, image {len(img)}, left out {len(left)}', file=sys.stderr)
    for why, ks in kinds.items():
        print(f'  {why}: {len(ks)}: {" ".join(ks)}', file=sys.stderr)
        if a.text:
            for k in ks:
                if k in dict(keys):
                    print(f'    {k}: {pstr(co, dict(keys)[k])[1:].decode("latin1")!r}', file=sys.stderr)


if __name__ == '__main__':
    main()
