#!/usr/bin/env python3
"""Write the generated parts of docs/re/cotab-routine-ledger.md from cotab_match.py's JSON and the PoR ledger (s83).

  python3 -I tools/scripts/ledger/cotab_ledger.py --match MATCH.json --ledger docs/re/routine-ledger.md \
      --doc docs/re/cotab-routine-ledger.md

The doc's hand-written prose stays; each `<!-- gen:NAME -->` … `<!-- /gen:NAME -->` block is replaced.
"""
import argparse
import collections
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cotab_match import ledger_rows  # noqa: E402

# PoR ledger unit heading (start) -> program area
AREAS = [
    ('main program', 'start-up & core'), ('game core helpers', 'core helpers'),
    ('windows and frames', 'menus & UI'), ('start-up configuration', 'start-up & core'),
    ('pictures: read', 'drawing'), ('text, input, time', 'menus & UI'), ('DAX archive', 'files & saves'),
    ('disk number', 'files & saves'), ('sound driver', 'sound'), ('start-up odds', 'start-up & core'),
    ('introduction', 'start-up & core'), ('code wheel', 'start-up & core'), ('game start-up', 'start-up & core'),
    ('ECL', 'ECL VM'), ('temple', 'shops, temple, training'), ('shop', 'shops, temple, training'),
    ('level stats', 'shops, temple, training'), ('party menu', 'party menu & creation'),
    ('after combat', 'combat'), ('the fight', 'combat'), ('monster AI', 'combat'), ('combat', 'combat'),
    ('effect handlers', 'spells & effects'), ('spells:', 'spells & effects'), ('effect list', 'spells & effects'),
    ('explore', 'explore & overland'), ('overland view', 'explore & overland'),
    ('3D view / overland redraw', 'explore & overland'), ('3D view drawing', 'drawing'),
    ('pictures and sprites', 'drawing'), ('tiles and icons', 'drawing'), ('picture load', 'drawing'),
    ('camp', 'camp'), ('effect timeouts', 'camp'), ('roster and save', 'files & saves'), ('end game', 'end game'),
    ('items', 'items & treasure'), ('money, treasure', 'items & treasure'), ('menus and lists', 'menus & UI'),
    ('text page', 'menus & UI'),
]
AREA_ORDER = ['ECL VM', 'combat', 'spells & effects', 'camp', 'shops, temple, training', 'party menu & creation',
              'items & treasure', 'explore & overland', 'menus & UI', 'files & saves', 'drawing', 'sound',
              'core helpers', 'start-up & core', 'end game', 'library', 'overlay unit heads', 'unplaced']
LIB_SEGS = {0x03DA, 0x03ED, 0x0A31, 0x0A32, 0x0A40, 0x0AA2, 0x0AF8}

# Curse routines read in earlier sessions (s74, s80) or recognised here; descriptions only, never game text.
CURSE_NOTES = {
    'tpov_00a1:008b': 'character list scan for Add (save and character files)',
    'tpov_00a1:14b3': 'PoR record conversion (nested in LoadChar; `cotab-por-import.md`)',
    'tpov_00a1:1f35': 'Hillsfar merge (`cotab-por-import.md`)',
    'tpov_00a1:22a0': 'LoadChar: character load, Curse / PoR / Hillsfar files (`cotab-por-import.md`)',
    'tpov_00ed:0c20': 'item / stat recalculation (`cotab-por-import.md`)',
    'tpov_00fe:000f': 'spell slots rebuilt from class levels (`cotab-por-import.md`)',
    'tpov_00fe:03c6': 'class-derived recalculation: THAC0 base, highest level, attacks, slots, saves, thief '
                      'skills, usability mask (`cotab-por-import.md`)',
    'tpov_00fe:0686': 'Wisdom spell bonus (`cotab-por-import.md`)',
    'tpov_00fe:07fb': 'saving throws rebuilt (`cotab-por-import.md`)',
    'tpov_00fe:0aea': 'thief skills rebuilt (`cotab-por-import.md`)',
    'tpov_00fe:0eed': 'class change: new class pick and qualification check (dual class)',
    'tpov_00fe:13d1': 'reads the level at class change (`cotab-character-format.md`)',
    'tpov_0130:023e': 'ECL trace with the opcode names (debug mode)',
    'tpov_00af:10a6': 'item record debug display: unreachable (V is no hotkey; the list loops on extended keys; '
                      'DOSBox-X s148, cotab-items.md)',
    'root:61ea': 'file-name clean-up (cotab13 README)',
    # s83, from calls and data only; every one has a port since (s151)
    'tpov_009d:2338': 'camp FIX (`cotab-fix.md`)',
    'tpov_009d:208f': 'FIX: missing HP sum (`cotab-fix.md`)',
    'tpov_009d:1f22': 'FIX: memorised cure pool (`cotab-fix.md`)',
    'tpov_009d:1f02': 'FIX: member status okay test (`cotab-fix.md`)',
    'tpov_003c:3271': 'called by the ECL dispatcher: a Curse-only opcode handler',
    'tpov_003c:32a5': 'called by the ECL dispatcher: a Curse-only opcode handler',
    'tpov_003c:32f9': 'called by the ECL dispatcher: a Curse-only opcode handler',
    'tpov_003f:0118': 'called by the ECL PROTECT handler and the main program: copy protection',
    'tpov_00ac:111c': 'called by the ECL PROGRAM handler: the end-game sequence (its 28 messages)',
    'tpov_008d:42f2': 'monster special: disintegration ray',
    'tpov_008d:4032': 'monster special: engulfing',
    'tpov_00af:36d7': 'View menu: a heal ability (whom-to-heal prompt)',
    'tpov_00af:37ec': 'View menu: a cure ability (whom-to-cure prompt)',
    'tpov_00af:2c10': 'coin type pick for a trade',
    'tpov_00fe:0d3e': 'class change helper (called by the class change)',
}

# s151: roles the PoR ledger leaves as "[?]" / "not read", read from the Curse code (retrore); applied to the join
ROLE_SETTLED = {
'root:2505':"picture decode (block unpack into the off-screen buffer)",
'root:2df4':"picture draw variant (with 0x5AC4 / 0x5B49 / 0x5BD6)",
'root:2260':"picture decode helper (read s60, `por-art-formats.md` \"The program's picture routines\")",
'root:4ce0':'EGA text helper under 0x7147: resets the graphics controller and the sequencer map mask (`view3d.md` "Text helpers", read s60; machine level)',
'root:4d51':'shows a video page (INT 10h AH 5) and sets DS:4A16 (`view3d.md` "Text helpers", read s60; machine level)',
'root:4d80':'sets the draw page DS:4A18 (`view3d.md` "Text helpers", read s60; machine level)',
'root:4d97':'fills a rectangle of text cells in EGA write mode 2 (`view3d.md` "Text helpers", read s60; machine level)',
'root:4e5c':"loads the font (8X8D1.DAX block 201 into DS:5E20; `view3d.md` \"Text helpers\", read s60; the importer's job)",
'root:56e2':'clears the whole screen (`view3d.md` "Text helpers", read s60; machine level)',
'root:5bd0':'frees a picture buffer (FreeMem, size rounded up to a multiple of 8; read s151)',
'root:5bf0':'allocates a picture buffer (GetMem, size rounded up to a multiple of 8; read s151)',
'root:5c10':'puts one character at a text cell with a colour (writes the 16-byte call block DS:4FE4 and calls 0x813B; in mode DS:5000 = 0 the colour goes through the table DS:256F; read s151; machine level)',
'root:5c7c':'writes a string at a text cell, one 0x5C10 call per character, column + 1 each (read s151)',
'root:5cec':'draws the block character 0xDB at a text cell through 0x5C10 (read s151)',
'root:5d0a':'one-line message on the bottom text row (0x18): 40-character string, wait for a key (0x6812), then the row blanked with block characters (read s151; machine-level text)',
'root:5dd8':'the disk check at start-up (`start-menu.md` 1, N)',
'root:5e29':'file-name builder: a 2-character string plus a suffix, copied to a 40-character name through 0x8242 (read s151; called by the character loads 0x1EAD2 / 0x1F5E8; file naming is N)',
'root:611b':"the program's file name (`start-menu.md` 5, `PorRoster.DosStem`; PoR 0x8376)",
'root:62d4':'run-length unpack of a DAX block (count byte 0..0x7E: copy count + 1 literal bytes; negative: repeat the next byte -count times; read s151)',
'root:6390':'DAX file set-up: joins two 20-character names, tests each with 0x5EB7 against the table DS:25B0 (by the drive DS:5C08), reads a 2-byte length; returns found / not found (read s151; called by 0x8736 only)',
'root:6483':'closes two files (0xA82B twice; read s151; called by 0x8736 only)',
'root:64a8':"DAX block read: finds the block id in the file's directory, allocates (0x5BF0), reads and run-length unpacks it (0x62D4); clears the pointer and size when not found; a block over 36000 bytes shows a message (read s151; `por-art-formats.md` DOS block, N; its sound cut, command 0 before the read and 1 after, settled by rule (b) s151 where work comes between the cue and the read; no script sound right before a read: `cotab_sound_before_load_scan.cs`, every CALL $B200 followed by the $2E10 redraw and DELAY, sound.md 6.2)",
'root:66ef':'disk helper: current drive DS:5C08 := DS:5C09 (default drive; read s151; disk swap is platform, N)',
'tpov_004c:0442':'loads a character record by number (GetMem 0x1A6, LoadChar tpov_00a1:329c) and returns two 4-byte fields of it (+0x14D, +0xF2; read s151)',
'tpov_004c:077e':'position of a character record in the party list (linked list, next pointer at +0x189), 0 when not in it (read s151)',
'tpov_004c:1def':'the robbery: each of the seven coin / valuables words at +0xFB…+0x107 recomputed through the Turbo Pascal real-number helpers (read s151; `EclPartyRules.RobMoney`)',
'tpov_0104:1253':'builds a linked list of N records of 0x2E bytes (GetMem each, next pointer at +0x2A; read s151)',
'tpov_0110:008d':'wrapper over tpov_0110:000a (picture number as given, first argument 0; read s151)',
'tpov_0110:00ad':'wrapper over tpov_0110:000a (picture number + 5, first argument 0; read s151)',
'tpov_0116:0542':'range test: both arguments in 0..15, the view grid (read s151; `EncounterRules.ViewDistance`)',
}
INNER_NOTES = {
'root:9d97':'called from root:a0e7, a1d3, a1e6, a50b (xrefs s151): a called routine without a frame prologue',
'root:9fed':'jumped to and called from root:9fd6 (xrefs s151): an inner entry of that routine',
'root:a1e6':'jumped to from root:a1d3, called from tpov_00ac:00b8 (xrefs s151)',
'root:a4f2':'called from root:a1e6 (xrefs s151)',
'tpov_009d:0307':'called from tpov_004c:1a77 (xrefs s151): a called routine without a frame prologue',
'tpov_009d:0de5':'called from tpov_00af:0b70 (xrefs s151): a called routine without a frame prologue',
'tpov_009d:0e0d':'called from tpov_009d:0bab (xrefs s151): a called routine without a frame prologue',
'tpov_009d:0e24':'called from tpov_009d:0bab (xrefs s151): a called routine without a frame prologue',
'tpov_00af:28a2':'called from tpov_009d:07c2 (xrefs s151): a called routine without a frame prologue',
'tpov_00fe:005e':'called from tpov_00af:2f97 (xrefs s151): a called routine without a frame prologue',
}
CURSE_NOTES.update(INNER_NOTES)
GONE_SETTLED = {'START 0x4F14': 'masked piece draw (tiles, wall pieces; read s60)',
                '0x17EC1': 'not a routine: PoR code split mid-routine by Ghidra (settled s151)',
                '0x28664': 'not a routine: an empty return split off by Ghidra (settled s151)',
                '0x2889C': 'not a routine: PoR code split mid-routine by Ghidra (settled s151)',
                '0x28A72': 'not a routine: PoR code split mid-routine by Ghidra (settled s151)'}


def area_of_head(head):
    h = re.sub(r'^(Segment [0-9A-F]+|Unit 0x[0-9A-F]+–0x[0-9A-F]+ \(stub [0-9A-F]+\)): ', '', head)
    for k, v in AREAS:
        if h.startswith(k) or (k == 'combat' and 'combat' in h.split('(')[0]):
            return v
    return 'unplaced'


def ovr_off(units, lin):
    for u in units:
        if u.get('source') == 'GAME.OVR' and u['linear'] <= lin < u['linear'] + u['size']:
            return u['file_offset'] + lin - u['linear'], u
    return None, None


def seg_of(rootsegs, lin):
    s = 0
    for x in rootsegs:
        if x * 16 <= lin:
            s = x
    return s


def por_label(units, lin):
    o, u = ovr_off(units, lin)
    return '0x%X' % o if o is not None else 'START 0x%04X' % lin


def cot_label(units, lin):
    o, u = ovr_off(units, lin)
    if o is None:
        return 'root:%04x' % lin, '—'
    return '%s:%04x' % (u['name'], lin - u['linear']), '0x%X' % o


def build(match, ledger_path):
    d = json.load(open(match))
    pu, cu = d['units']['por'], d['units']['cotab']
    pm = {'units': pu}
    rows = ledger_rows(ledger_path, pm)
    led = {lin: (cells, head) for lin, cells, head in rows if lin is not None}
    P = {f['linear']: f for f in d['por'].values()}
    C = {f['linear']: f for f in d['cotab'].values()}
    byp = {x['por']: x for x in d['pairs']}
    byc = {x['cotab']: x for x in d['pairs']}

    def por_info(lin):
        if lin in led:
            cells, head = led[lin]
            return {'role': cells[1], 'st': cells[2], 'kind': cells[3], 'port': cells[6], 'area': area_of_head(head),
                    'head': head}
        f = P[lin]
        if f['unit'] == 'root' and seg_of(d['rootsegs']['por'], lin) in LIB_SEGS or \
                (f['unit'] == 'root' and lin >= 0xAF80):
            return {'role': 'Turbo Pascal run-time / library', 'st': 'L', 'kind': '', 'port': '—',
                    'area': 'library', 'head': 'library'}
        return {'role': 'not in the PoR ledger', 'st': '—', 'kind': '', 'port': '—', 'area': 'unplaced', 'head': '—'}

    def unit_head(c):
        f = C[c]
        if f['unit'] == 'root' or c != f['unit_linear']:
            return False
        tg = f['callees']
        heads = set(u['linear'] for u in cu if u.get('source') == 'GAME.OVR')
        if not tg:
            return f['insns'] <= 6  # empty far routine at offset 0
        return sum(t in heads for t in tg) >= 0.8 * len(tg) and f['insns'] <= 40

    # Curse rows
    out = []
    ckeys = {}
    for c in sorted(C):
        f = C[c]
        key = f['unit'] if f['unit'] != 'root' else 'root:%04x' % seg_of(d['rootsegs']['cotab'], c)
        ckeys[c] = key
    # area of a Curse unit: majority area of its paired routines
    uarea = collections.defaultdict(collections.Counter)
    for c, key in ckeys.items():
        if c in byc:
            uarea[key][por_info(byc[c]['por'])['area']] += 1
    for c in sorted(C):
        f = C[c]
        lab, ovr = cot_label(cu, c)
        x = byc.get(c)
        r = {'lin': c, 'curse': lab, 'ovr': ovr, 'insns': f['insns'], 'key': ckeys[c], 'note': CURSE_NOTES.get(lab, '')}
        if x:
            pi = por_info(x['por'])
            r.update({'por': por_label(pu, x['por']), 'role': pi['role'], 'grade': x['grade'], 'sub': x['sub'],
                      'conf': x['conf'], 'st': pi['st'], 'port': pi['port'], 'area': pi['area'],
                      'diff': x['note'], 'how': x['how'], 'sim': x['sim']})
            if pi['st'] == 'L' or pi['area'] == 'library':
                v = 'library'
            elif pi['st'] == 'N':
                v = 'not ported (N)'
            elif x['grade'] == 'SAME':
                v = 'reuse'
            elif x['sub'] == 'layout':
                v = 'reuse + Curse layout'
            elif x['sub'] in ('minor', 'calls', 'constants'):
                v = 'small variant'
            else:
                v = 'variant'
            if lab in ROLE_SETTLED:
                r['role'] = ROLE_SETTLED[lab]
            r['verdict'] = v
        else:
            ua = uarea.get(ckeys[c])
            area = ua.most_common(1)[0][0] if ua else 'unplaced'
            if unit_head(c):
                area, v = 'overlay unit heads', 'none (unit head)'
            elif f.get('inner'):
                v = 'inner entry'
            elif area == 'library':
                v = 'library'
            else:
                v = 'new port'
            r.update({'por': '—', 'role': '', 'grade': 'NEW', 'sub': '', 'conf': '', 'st': '', 'port': '',
                      'area': area if ua or area == 'overlay unit heads' else 'unplaced', 'diff': '', 'how': '',
                      'verdict': v})
        out.append(r)
    gone = []
    for p in sorted(P):
        if p not in byp:
            pi = por_info(p)
            pl = por_label(pu, p)
            if pl in GONE_SETTLED:
                pi = {**pi, 'role': GONE_SETTLED[pl]}
            gone.append({'lin': p, 'por': pl, 'insns': P[p]['insns'], **pi})
    return d, out, gone, led, P, byp


def table(rows, cols, heads):
    s = ['| ' + ' | '.join(heads) + ' |', '|' + '---|' * len(heads)]
    for r in rows:
        s.append('| ' + ' | '.join(str(r.get(c, '')) for c in cols) + ' |')
    return '\n'.join(s)


def gen_totals(out, gone):
    g = collections.defaultdict(collections.Counter)
    for r in out:
        k = r['grade'] if r['grade'] != 'CHANGED' else ('CHANGED-layout' if r['sub'] == 'layout' else
                                                        'CHANGED-minor' if r['sub'] in ('minor', 'calls', 'constants')
                                                        else 'CHANGED-logic')
        g[r['area']][k] += 1
    for r in gone:
        g[r['area']]['GONE'] += 1
    cols = ['SAME', 'CHANGED-layout', 'CHANGED-minor', 'CHANGED-logic', 'NEW', 'GONE']
    rows = []
    tot = collections.Counter()
    for a in AREA_ORDER + sorted(set(g) - set(AREA_ORDER)):
        if a not in g:
            continue
        rr = {'area': a}
        for c in cols:
            rr[c] = g[a][c]
            tot[c] += g[a][c]
        rr['curse'] = sum(g[a][c] for c in cols[:5])
        rows.append(rr)
    rows.append({'area': '**total**', **{c: '**%d**' % tot[c] for c in cols},
                 'curse': '**%d**' % sum(tot[c] for c in cols[:5])})
    return table(rows, ['area', 'curse'] + cols, ['Area', 'Curse routines'] + cols)


def gen_port(out):
    v = collections.Counter(r['verdict'] for r in out)
    vg = collections.Counter(r['verdict'] for r in out if r['area'] not in ('library', 'overlay unit heads')
                             and r['verdict'] != 'inner entry')
    order = ['reuse', 'reuse + Curse layout', 'small variant', 'variant', 'new port', 'not ported (N)', 'library', 'none (unit head)', 'inner entry']
    meaning = {'reuse': 'SAME pair: the PoR port carries over unchanged (data moved only)',
               'reuse + Curse layout': 'same code; only record field / local offsets or text differ: the PoR port '
                                       'with the Curse record layout and text',
               'small variant': 'same routine with a small edit: constants, a changed call, or at most 4 '
                                'instructions in / out and no new branch (often one extra parameter pushed)',
               'variant': 'same routine, edited (new branches or more than 4 instructions in / out): a Curse '
                          'variant of the PoR port',
               'new port': 'no PoR counterpart: a new port',
               'not ported (N)': 'PoR counterpart is N (platform work the module format replaces)',
               'library': 'Turbo Pascal run-time, overlay manager, Crt / DOS units',
               'none (unit head)': 'the routine at offset 0 of an overlay unit: empty, or far calls to other units\' '
                                   'offset 0 (an overlay preload chain, no game logic)',
               'inner entry': 'a Ghidra function that another routine jumps or falls into, with no frame '
                                  'prologue: most likely a jump target split off, ported with its owner'}
    rows = [{'v': k, 'n': v[k], 'g': vg[k], 'm': meaning[k]} for k in order if v[k]]
    rows.append({'v': '**total**', 'n': '**%d**' % sum(v.values()), 'g': '**%d**' % sum(vg.values()), 'm': ''})
    return table(rows, ['v', 'n', 'g', 'm'], ['Verdict', 'Curse routines', 'of them game routines', 'Meaning'])


def gen_conf(d, out):
    c = collections.Counter((r['grade'], r['conf']) for r in out if r['grade'] != 'NEW')
    how = collections.Counter(x['how'].split(':')[0] for x in d['pairs'])
    rows = []
    for g in ('SAME', 'CHANGED'):
        rows.append({'g': g, 'h': c[(g, 'high')], 'm': c[(g, 'medium')], 'l': c[(g, 'low')]})
    t1 = table(rows, ['g', 'h', 'm', 'l'], ['Grade', 'high', 'medium', 'low'])
    rows = [{'k': k, 'n': n} for k, n in how.most_common()]
    t2 = table(rows, ['k', 'n'], ['Paired by', 'Pairs'])
    inv = d['inventory']
    t3 = ('Inventory: PoR %d routines (%d Ghidra functions, %d ledger rows Ghidra had not split out, %d found by the '
          'prologue sweep, %d call targets); Curse %d (%d Ghidra functions, %d by the prologue sweep, %d listed by hand, '
          '%d call targets, %d by the byte search). '
          'Ghidra functions outside code (in the data segment) are left out. Data map: %d PoR → Curse DS offsets '
          'voted from equal-skeleton pairs.' % (
              len(d['por']), inv['por']['ghidra'], inv['por']['ledger_added'], inv['por']['sweep_added'],
              inv['por']['call_targets_added'],
              len(d['cotab']), inv['cotab']['ghidra'], inv['cotab']['sweep_added'], inv['cotab']['listed_added'],
              inv['cotab']['call_targets_added'],
              inv['cotab'].get('byte_search_added', 0), d['datamap_size']))
    return t3 + '\n\n' + t1 + '\n\n' + t2


def gen_ledger_cov(d, led, byp, P):
    n = len(led)
    found = sum(1 for lin in led if lin in byp)
    st = collections.Counter()
    stf = collections.Counter()
    for lin, (cells, head) in led.items():
        st[cells[2]] += 1
        if lin in byp:
            stf[(cells[2], byp[lin]['grade'])] += 1
    lib = [p for p in P if p not in led]
    libf = sum(1 for p in lib if p in byp)
    rows = []
    for s in ('W', 'N'):
        rows.append({'s': s, 'n': st[s], 'same': stf[(s, 'SAME')], 'ch': stf[(s, 'CHANGED')],
                     'g': st[s] - stf[(s, 'SAME')] - stf[(s, 'CHANGED')]})
    rows.append({'s': 'L and other routines not listed one by one', 'n': len(lib), 'same': '', 'ch': '',
                 'g': len(lib) - libf, 'f': libf})
    return ('Of the PoR ledger\'s %d per-routine rows (812 W / N rows; the 143 library routines are one line per '
            'segment there), **%d found a Curse partner** and %d did not. Of the other %d PoR routines (library and a '
            'few Ghidra functions the ledger does not list), %d found one.\n\n' % (n, found, n - found, len(lib), libf)
            + table(rows, ['s', 'n', 'same', 'ch', 'g'], ['PoR status', 'Rows', 'Curse SAME', 'Curse CHANGED', 'GONE']))


def gen_gone(gone):
    rows = []
    for r in gone:
        rows.append({'a': r['por'], 'n': r['insns'], 'r': r['role'], 's': r['st'], 'ar': r['area'], 'p': r['port']})
    return table(rows, ['a', 'n', 'ar', 'r', 's', 'p'], ['PoR', 'Insns', 'Area', 'Role (PoR ledger)', 'St', 'Port (C#)'])


def gen_units(out, d):
    cu = d['units']['cotab']
    by = collections.defaultdict(list)
    for r in out:
        by[r['key']].append(r)
    parts = []
    def ukey(k):
        if k.startswith('root:'):
            return (0, int(k[5:], 16))
        u = [x for x in cu if x['name'] == k][0]
        return (1, u['file_offset'])
    for k in sorted(by, key=ukey):
        rs = by[k]
        g = collections.Counter(r['grade'] for r in rs)
        ar = collections.Counter(r['area'] for r in rs if r['grade'] != 'NEW')
        if k.startswith('root:'):
            title = 'START segment %s (root:%04x…)' % (k[5:].upper(), int(k[5:], 16) * 16)
        else:
            u = [x for x in cu if x['name'] == k][0]
            title = 'Unit %s, segment %04x, GAME.OVR 0x%X–0x%X' % (k, u['segment'], u['file_offset'],
                                                                  u['file_offset'] + u['size'] - 1)
        desc = ', '.join(a for a, _ in ar.most_common(3)) or 'Curse only'
        parts.append('#### %s: %s (%d routines: SAME %d, CHANGED %d, NEW %d)\n' % (
            title, desc, len(rs), g['SAME'], g['CHANGED'], g['NEW']))
        rows = []
        for r in rs:
            conf = {'high': '', 'medium': 'med', 'low': '`low`'}.get(r['conf'], '')
            grade = r['grade'] + ('-' + r['sub'] if r['grade'] == 'CHANGED' and r['sub'] else '')
            note = '; '.join(x for x in (r['note'], r['diff']) if x)
            rows.append({'c': r['curse'], 'o': r['ovr'], 'n': r['insns'], 'p': r['por'], 'r': r['role'],
                         'g': grade + (' ' + conf if conf else ''), 's': r['st'], 'port': r['port'],
                         'v': r['verdict'], 'note': note})
        parts.append(table(rows, ['c', 'o', 'n', 'p', 'r', 'g', 's', 'port', 'v', 'note'],
                           ['Curse', 'GAME.OVR', 'Insns', 'PoR', 'Role (PoR ledger)', 'Grade', 'PoR St',
                            'PoR port (C#)', 'Verdict', 'Note']) + '\n')
    return '\n'.join(parts)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--match', required=True)
    ap.add_argument('--ledger', required=True)
    ap.add_argument('--doc', required=True)
    ap.add_argument('--dump', help='also write the joined rows as JSON here (scratch)')
    a = ap.parse_args()
    d, out, gone, led, P, byp = build(a.match, a.ledger)
    gens = {'totals': gen_totals(out, gone), 'port': gen_port(out), 'confidence': gen_conf(d, out),
            'coverage': gen_ledger_cov(d, led, byp, P), 'gone': gen_gone(gone), 'units': gen_units(out, d)}
    doc = open(a.doc).read()
    for k, v in gens.items():
        pat = re.compile(r'(<!-- gen:%s -->\n)(?:.*?\n)?(<!-- /gen:%s -->)' % (k, k), re.S)
        if not pat.search(doc):
            print('no block', k, file=sys.stderr)
            continue
        doc = pat.sub(lambda m: m.group(1) + v.rstrip('\n') + '\n' + m.group(2), doc)
    open(a.doc, 'w').write(doc)
    if a.dump:
        json.dump({'rows': out, 'gone': gone}, open(a.dump, 'w'), indent=0)
    print(collections.Counter(r['verdict'] for r in out))


if __name__ == '__main__':
    main()
