#!/usr/bin/env python3
"""Write the generated parts of docs/re/pod-routine-ledger.md (s175, PoD ledger G3).

  python3 -I tools/scripts/ledger/pod_ledger.py --curse MATCH_CURSE.json --sotsb MATCH_SOTSB.json \
      --curse-ledger docs/re/cotab-routine-ledger.md --por-ledger docs/re/routine-ledger.md \
      --doc docs/re/pod-routine-ledger.md [--dump rows.json]

MATCH_CURSE / MATCH_SOTSB come from pod_match.py (base Curse v1.3 / SotSB v1.3, target PoD v1.10). Each PoD routine
takes its Curse partner's ledger row (role, Curse status, the C# evidence), its SotSB partner's address, an area,
a verdict and a PoD status. The doc's prose stays; each `<!-- gen:NAME -->` … `<!-- /gen:NAME -->` block is replaced.

PoD status (St), automatic pass: W when the C# or a test cites the routine's entry as PoD's, P when only an address
inside it or only a spec (docs/re) cites it, N when the Curse partner is N or has the verdict "not ported (N)"
(platform work, developer pages: the same by design for PoD), `—` for library routines and unit heads, U otherwise
(inner entries included). A PoD address is "PoD's" when its unit exists only in PoD, or when the line says PoD /
Pools. POD_STATUS_HAND overrides the pass (every C# citation read, s175).
"""
import argparse
import collections
import glob
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cotab_ledger import area_of_head, cot_label, seg_of, table  # noqa: E402
from cotab_match import ledger_rows  # noqa: E402

# Curse area -> PoD port area (the split the next sessions port by)
AREA = {
    'ECL VM': 'VM & explore', 'explore & overland': 'VM & explore', 'combat': 'combat',
    'spells & effects': 'spells & effects', 'camp': 'camp', 'shops, temple, training': 'shops, items & treasure',
    'items & treasure': 'shops, items & treasure', 'menus & UI': 'menus, party & creation',
    'party menu & creation': 'menus, party & creation', 'files & saves': 'files & saves', 'end game': 'end game',
    'drawing': 'sound & graphics', 'sound': 'sound & graphics', 'core helpers': 'start-up & core',
    'start-up & core': 'start-up & core', 'library': 'library', 'overlay unit heads': 'overlay unit heads',
    'unplaced': 'unplaced',
}
AREA_ORDER = ['VM & explore', 'combat', 'spells & effects', 'camp', 'shops, items & treasure',
              'menus, party & creation', 'files & saves', 'end game', 'sound & graphics', 'start-up & core',
              'library', 'overlay unit heads', 'unplaced']
GAME_AREAS = AREA_ORDER[:10]

# PoD routines read or recognised (descriptions only, never game text): address -> note
POD_NOTES = {
    'tpov_006b:2829': 'camp menu (pod110 README)',
    'tpov_006b:0221': 'camp entry / exit reset: scroll flags only (pod110 README)',
    'tpov_006b:0000': 'spell preparation time (pod110 README)',
    'tpov_006b:0165': 'pending reset, Memorize\'s No (pod110 README)',
    'tpov_006b:26f2': 'camp FIX (`cotab-fix.md` "PoD\'s FIX")',
    'tpov_00ec:186d': 'cast spell\'s memorised byte gets bit 7, pending (pod110 README)',
    'tpov_00bb:121c': 'the cast (pod110 README)',
    'tpov_007c:0542': 'the fight\'s lost spell (pod110 README)',
}
# PoD status read by hand (s175, reviewed s177): overrides the citation pass. Every C# citation was read; a mention
# is P. s177 put in the s176 lanes' readings (archive/lane-notes/s176-lane-notes.md: lanes G, H3, M2, M3, U1, U2): N for
# platform work (mouse INT 33h, joystick port 0x201, retrace waits, empty unit inits, the copy protection as Curse's
# PROTECT, a device retry loop), W by the s149 rule for routines that run only in EGA or Tandy mode (the engine
# draws VGA), W where the reading found the port under another citation, `—` for string data and library pieces.
_EMPTY = 'empty unit init (push bp / mov bp,sp / pop bp / retf, read s177): nothing to port'
_EGA = 'W by the s149 rule: runs only in EGA / Tandy mode (lane U1, s176); the engine draws VGA (VgaDraw)'
_MOUSE = 'mouse unit (INT 33h; lane U2, s176): platform, the Client\'s own mouse input replaces it'
_JOY = 'joystick unit (port 0x201; lane U2, s176): platform, the Client\'s own pad input replaces it'
_CLICK = 'tpov_0108 mouse-click helper (lanes M2 / M3, s176; pod-start-menu.md 9.5): platform, the Client\'s mouse'
POD_STATUS_HAND = {
    # s183 lane X2: PoD's recolour and the member icon build, ported whole and confirmed by pod_member_icon_oracle.py
    'root:3051': ('W', 'PodMemberIcon.Recolour (modes 0 / 1 / 2); oracle + test'),
    'tpov_006e:07ff': ('W', 'PodMemberIcon.Build, PodCombatDrawer; oracle + test'),
    'tpov_006e:0723': ('W', 'PodMemberIcon.Merge (VGA copy / EGA OR, masks ANDed); oracle + test'),
    'tpov_006b:26f2': ('W', 'CampFix.Pools (the FIX as PoD has it, a QoL option) + CampCareTests'),
    'tpov_006b:189f': ('W', 'CampFix.Pools: cure capacity from level 1 slots'),
    'tpov_006b:1b93': ('W', 'CampFix.Pools: Cure Light Wounds dice from Wisdom > 3 members'),
    'tpov_006b:20c8': ('W', 'CampFix.Pools: per-member remove curse / cure blindness pass'),
    'tpov_006b:25bd': ('W', 'CampFix.Pools: the needs count'),
    'tpov_00ec:186d': ('W', 'FightSpells.RemoveSpell(keep: true) + CampCareTests'),
    # s175's P rows, ported whole by s176's camp and spell lanes
    'tpov_006b:0221': ('W', 'PodCampMenus (the scroll marks off, :01a9); CampCare\'s rest option'),
    'tpov_006b:03be': ('W', 'PodCampSpells / PodCampCheck.Allowed (lane G); CampFix.Pools\' zone test'),
    'tpov_00b2:07c4': ('W', 'PodCamp (the rest tick, PodCampRest.FinishMemorise; lane G)'),
    'tpov_00bb:3336': ('W', 'FightSpells (spell 43, lane E2); the temple calls it (PodHostScreens.TempleSpells)'),
    # s185 lane D: PodCombatIcons.Free under pod_flight_picture_oracle.py (the Client keeps no slot table to free)
    'tpov_013e:0101': ('W', 'PodCombatIcons.Free; oracle (pod_flight_picture_oracle.py frees)'),
    # s185 lane D: not a routine: the operand of tpov_00ec:07c0's far call at :0829 (9a 54 03 7f 04); Ghidra's
    # "caller" tpov_00aa:03a6 is a near jmp 0x31b inside tpov_00aa
    'tpov_00ec:082b': ('—', 'not a routine: the far call operand at tpov_00ec:0829 inside :07c0 (Ghidra false entry)'),
    # string data before a routine (as the Curse ledger's tpov_009d rows): no routine
    'tpov_006b:0371': ('—', 'string data 0371-03bd; the routine is :03be'),
    'tpov_006b:0b11': ('—', 'string data 0b11-0b68; the routine is :0b69'),
    'tpov_00aa:1050': ('—', 'string data 1050-1066; the routine is :1067'),
    'tpov_00aa:22b1': ('—', 'not a routine: inside Sell :21e2\'s lcall at :22ae (5 bytes), no stub or call reaches it (s180)'),
    # s181: lane H3's partial ports finished as loops against pod_view_oracle.py
    'tpov_00aa:0c9d': ('W', 'PodViewLoops.View (the loop whole, s181) + PodViewLoopsProgramTests (oracle "view" 200)'),
    'tpov_00aa:1067': ('W', 'PodViewLoops.ItemsPage (the loop whole, s181) + PodViewLoopsProgramTests (oracle "items" 300)'),
    # lane H3: cited on PoD lines, only partly ported
    'tpov_0052:071e': ('W', 'PodShopLoops.Menu (the loop whole, s182) + PodShopLoopsProgramTests (oracle "shop")'),
    'tpov_0052:00d2': ('W', 'PodShopLoops.List (whole, s182) + PodShopLoopsProgramTests (oracle "buy")'),
    'tpov_0046:000e': ('W', 'PodVaultLoops.Menu (the loop whole, s183) + PodVaultLoopsProgramTests (pod_vault_oracle.py, 400 / 400)'),
    # N: platform and by design
    'tpov_0049:00f4': ('N', 'copy protection: the journal word check, left out as Curse\'s PROTECT and PoR\'s code '
                       'wheel (pod-explore.md)'),
    'root:1c30': ('N', 'wait for vertical retrace: machine timing, rule (b) (pod-view3d.md section 5)'),
    'root:1c3f': ('N', 'wait for vertical retrace: machine timing, rule (b) (pod-view3d.md section 5)'),
    'root:5f66': ('N', 'the game-file check (a missing-file message with an install hint): platform, the import refuses a '
                  'folder without the file; its answer is PodStartUp (removed s194)\'s seam'),
    'root:6a47': ('N', 'device retry loop through DS:C59B with a beep, no direct caller (lanes M3 / U2)'),
    'tpov_006e:0450': ('N', 'the save-disk prompt (Curse partner N); lane U2'),
    'tpov_0075:0015': ('N', 'free a creature record (FreeMem; Curse partner N)'),
    'tpov_0075:5700': ('N', 'joystick calibration (lane M2)'),
    'tpov_013e:0022': ('N', 'tile set loader, Curse partner N (the import decodes the tiles)'),
    'root:6dd0': ('N', _MOUSE + ': detect'), 'root:6e21': ('N', _MOUSE + ': hide'),
    'root:6e99': ('N', _MOUSE + ': set position'), 'root:6ed7': ('N', _MOUSE + ': cursor shape'),
    'root:6f16': ('N', _MOUSE + ': software reset'), 'root:6f37': ('N', _MOUSE + ': pointer offset to an arrow key'),
    'root:7150': ('N', _MOUSE + ': ' + _EMPTY),
    'root:7160': ('N', _JOY + ': calibration init'), 'root:719b': ('N', _JOY + ': stick to direction'),
    'root:7267': ('N', _JOY + ': button test'), 'root:72ed': ('N', _JOY + ': buttons and direction'),
    'root:733c': ('N', _JOY + ': port read'), 'root:7337': ('N', _JOY + ': ' + _EMPTY),
    # W by the s149 rule and by citation found in the reading
    'root:1c4e': ('W', _EGA + ': the EGA mask builder of the loader root:202f'),
    'root:2586': ('W', _EGA + ': EGA byte mirror'), 'root:260b': ('W', _EGA + ': Tandy nibble swap'),
    'root:3da0': ('W', _EGA + ': root:23f4\'s EGA / Tandy plain draw'),
    'root:3e2f': ('W', _EGA + ': root:23f4\'s EGA / Tandy masked draw'),
    'root:4047': ('W', _EGA + ': root:23f4\'s EGA / Tandy branch'),
    'root:40dc': ('W', _EGA + ': root:23f4\'s EGA / Tandy branch'),
    'root:3ecc': ('W', _EGA + ': root:24f0\'s EGA / Tandy branch'),
    'root:417e': ('W', _EGA + ': root:24f0\'s EGA / Tandy branch'),
    'root:42f6': ('W', _EGA + ': the plain inner loop'), 'root:4355': ('W', _EGA + ': the masked inner loop'),
    'root:5887': ('W', _EGA + ': the Tandy glyph write'),
    'root:1f82': ('W', 'the still loader (pod-art.md section 2): PodArtImport, PodCombatIcons, PodStartUp (removed s194)\'s call'),
    'root:47bd': ('W', 'the DAC write (count x 3 bytes to 3C9): VgaPalette.Load'),
    'tpov_012a:0f5f': ('W', 'BACK1 load: PodView3D.Redraw (cited as :0f5f / :0fa3)'),
    'tpov_0043:0000': ('W', 'PROGRAM 1: save to slot Z then quit with 17h (PodGameFlow, pod-ecl.md PROGRAM ids)'),
    'tpov_00ec:146b': ('W', 'reuse: Curse\'s port of the same code (Str of a word)'),
    'tpov_00ec:14a5': ('W', 'reuse: Curse\'s port of the same code (Str of a long integer)'),
    'tpov_012a:1150': ('W', 'Load3DMap: PodMap3D / PodGame.Load3DMap (byte +0xC5 := id); oracle (pod_map_bits_oracle.py)'),
    # library pieces: Turbo Pascal run-time inner entries (Curse partners are library)
    'root:9024': ('—', 'run-time library inner entry (Curse partner root:9d97, library)'),
    'root:927a': ('—', 'run-time library inner entry (Curse partner root:9fed, library)'),
    'root:9473': ('—', 'run-time library inner entry (Curse partner root:a1e6, library)'),
    'root:977f': ('—', 'run-time library inner entry (Curse partner root:a4f2, library)'),
}
for _a in ('root:17d5 tpov_0040:2cf9 tpov_004c:0c0c tpov_004f:1638 tpov_0052:0968 tpov_0055:1b6a tpov_005f:170c '
           'tpov_0068:06e0 tpov_006b:2a0c tpov_006e:3484 tpov_0075:5b36 tpov_00a1:4f44 tpov_00aa:3c6b tpov_00b2:0d69 '
           'tpov_00b5:1670 tpov_00bb:74dd tpov_00e2:2597 tpov_0108:23b5 tpov_0111:0ca8 tpov_012a:1269 tpov_0130:0ba1 '
           'tpov_0135:00e5 tpov_0135:183f tpov_013e:0603 tpov_017e:0394').split():
    POD_STATUS_HAND[_a] = ('N', _EMPTY)
for _a in ('048a 050c 0679 06d2 07cc 081e 093e 09a6 09f0 0a29 0b84 0bae 0c51 0c90').split():
    POD_STATUS_HAND['tpov_0108:' + _a] = ('N', _CLICK)
# s186 hand-check of the citation-only W rows: one file per lane, pod_hand/*.json, {label: [status, evidence]}; a
# reading there overrides the pass and the table above (s185: the pass grades W any routine a PoD line names)
for _f in sorted(glob.glob(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'pod_hand', '*.json'))):
    for _k, _v in json.load(open(_f)).items():
        POD_STATUS_HAND[_k] = (_v[0], _v[1])
# PoD areas set by hand where the pairing gives none (unit -> area), with the evidence in the doc's prose
UNIT_AREA = {
    'root:05a0': 'sound & graphics',  # root:5acc / :5b8f load MUSIC.DAX blocks (survey-pod section 7: sound unit)
    'root:05c0': 'sound & graphics',  # between the MUSIC loaders and the driver calls
    'root:06b9': 'sound & graphics',  # root:6c66 pairs with Curse's sound suspend / resume root:6a64
    'root:06c9': 'sound & graphics',  # INT 66h (the SND.COM driver) at root:6d66 / :6d85
    'root:06dd': 'menus, party & creation',  # input: SotSB-paired; root:733c reads port 0x201 (joystick) [?]
    'root:0716': 'menus, party & creation',  # the same input segment as root:06dd [?]
    'root:0030': 'start-up & core',  # beside the HeapError handler root:0342 [?]
    'tpov_003d': 'start-up & core',
    'tpov_0049': 'start-up & core',  # copy protection (journal word check tpov_0049:00f4), as Curse's tpov_003f  # the introduction (Curse tpov_0039)
    'tpov_0046': 'shops, items & treasure',  # the vault: "tmpvault.dat", View / Take / Pool menu
    'tpov_00ff': 'end game',  # tpov_00ff:0000 is called by the ECL PROGRAM handler tpov_0040:1f1f, as Curse's ending [?]
}


def curse_rows(path, por_ledger):
    """Curse ledger rows: label -> dict(role, grade, st, evidence, verdict, area)."""
    pr = ledger_rows(por_ledger, {'units': json.load(open(os.path.expanduser(
        '~/snap/ghidra/common/por13/por13.export/map.json')))['units']})
    por_head = {cells[0]: head for _, cells, head in pr}
    txt = open(path).read()
    sec = txt[txt.index('## Ledger by Curse unit'):]
    rows, unit = {}, ''
    for ln in sec.splitlines():
        if ln.startswith('#### '):
            unit = ln
            continue
        mo = re.match(r'\| ((?:root|tpov_[0-9a-f]{4}):[0-9a-f]{4}) \|', ln)
        if not mo:
            continue
        c = [x.strip() for x in ln.strip().strip('|').split('|')]
        # Curse | GAME.OVR | Insns | PoR | Role | Grade | PoR St | PoR port | Verdict | Note | Curse St | Curse evidence
        if c[8] == 'library':
            area = 'library'
        elif c[8] == 'none (unit head)':
            area = 'overlay unit heads'
        elif c[3] in por_head:
            area = area_of_head(por_head[c[3]])
        else:
            area = None
        rows[c[0]] = {'role': c[4] or c[9], 'grade': c[5], 'st': c[10], 'ev': c[11], 'verdict': c[8],
                      'area': area, 'unit': unit}
    # NEW Curse rows: majority area of their unit's rows
    ua = collections.defaultdict(collections.Counter)
    for r in rows.values():
        if r['area'] and r['area'] not in ('library', 'overlay unit heads'):
            ua[r['unit']][r['area']] += 1
    for r in rows.values():
        if not r['area']:
            r['area'] = ua[r['unit']].most_common(1)[0][0] if ua[r['unit']] else 'unplaced'
    return rows


def citations(root, pod_units, overlap):
    """PoD address citations: label -> set of kinds ('code' for src/tests C#, 'spec' for docs/re)."""
    pat = re.compile(r'\b((?:root|tpov_[0-9a-f]{4}):[0-9a-f]{4})\b')
    files = [(f, 'code') for f in glob.glob(root + '/src/**/*.cs', recursive=True) + glob.glob(root + '/tests/**/*.cs',
                                                                                                 recursive=True)]
    files += [(f, 'spec') for f in glob.glob(root + '/docs/re/*.md') if not f.endswith('routine-ledger.md')]
    cites = collections.defaultdict(set)
    for f, kind in files:
        for ln in open(f, errors='replace'):
            hits = pat.findall(ln)
            if not hits:
                continue
            pod_line = re.search(r'\bPoD\b|Pools', ln) is not None
            for h in hits:
                u = h.split(':')[0]
                if u not in pod_units:
                    continue
                if u in overlap and not pod_line:
                    continue
                cites[h].add(kind)
    return cites


def short(s, n=110):
    s = s.replace('|', '/').replace('\u00a7', 'section ')  # never the section sign
    return s if len(s) <= n else s[:n - 1].rstrip() + '…'


def gl(r):
    g = r['grade'] + ('-' + r['sub'] if r['grade'] == 'CHANGED' and r['sub'] else '')
    c = {'medium': ' med', 'low': ' `low`'}.get(r['conf'], '')
    return g + c


def build(a):
    dc, ds = json.load(open(a.curse)), json.load(open(a.sotsb))
    # SotSB (target) -> Curse (base) partner, from a pod_match.py run of SotSB against Curse
    cs = {x['cotab']: x['por'] for x in json.load(open(a.curse_sotsb))['pairs']} if a.curse_sotsb else None
    pu, cu, su = dc['units']['cotab'], dc['units']['por'], ds['units']['por']
    pod_units = set(u['name'] for u in pu)
    overlap = pod_units & (set(u['name'] for u in cu) | set(u['name'] for u in su))
    root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
    cites = citations(root, pod_units, overlap)
    crow = curse_rows(a.curse_ledger, a.por_ledger)
    T = {f['linear']: f for f in dc['cotab'].values()}
    for f in ds['cotab'].values():
        T.setdefault(f['linear'], f)
    C = {f['linear']: f for f in dc['por'].values()}
    S = {f['linear']: f for f in ds['por'].values()}
    byc = {x['cotab']: x for x in dc['pairs']}
    bys = {x['cotab']: x for x in ds['pairs']}
    curse_paired = set(x['por'] for x in dc['pairs'])
    sotsb_paired = set(x['por'] for x in ds['pairs'])

    def key_of(lin):
        f = T[lin]
        return f['unit'] if f['unit'] != 'root' else 'root:%04x' % seg_of(dc['rootsegs']['cotab'], lin)

    def is_head(F, units, lin):
        f = F[lin]
        if f['unit'] == 'root' or lin != f['unit_linear']:
            return False
        heads = set(u['linear'] for u in units if u.get('source') == 'GAME.OVR')
        tg = f['callees']
        if not tg:
            return f['insns'] <= 6
        return sum(t in heads for t in tg) >= 0.8 * len(tg) and f['insns'] <= 40

    def unit_head(lin):
        return is_head(T, pu, lin)

    # a pair with a Curse or SotSB unit head (overlay preload, no game logic) is no pair unless PoD's routine is one
    for lin in list(byc):
        if is_head(C, cu, byc[lin]['por']) and not unit_head(lin):
            del byc[lin]
    for lin in list(bys):
        if is_head(S, su, bys[lin]['por']) and not unit_head(lin):
            del bys[lin]
    curse_paired = set(x['por'] for x in byc.values())
    sotsb_paired = set(x['por'] for x in bys.values())

    out = []
    for lin in sorted(T):
        f = T[lin]
        lab, ovr = cot_label(pu, lin)
        r = {'lin': lin, 'pod': lab, 'ovr': ovr, 'insns': f['insns'], 'key': key_of(lin),
             'note': POD_NOTES.get(lab, ''), 'strings': f.get('strings') or []}
        x = byc.get(lin)
        if x:
            cl, _ = cot_label(cu, x['por'])
            cr = crow.get(cl, {'role': 'not in the Curse ledger', 'grade': '', 'st': '—', 'ev': '', 'verdict': '',
                               'area': 'unplaced'})
            r.update({'curse': cl, 'grade': x['grade'], 'sub': x['sub'], 'conf': x['conf'], 'diff': x['note'],
                      'role': cr['role'], 'cst': cr['st'], 'cev': cr['ev'], 'area': AREA[cr['area']],
                      'cverdict': cr['verdict']})
        else:
            r.update({'curse': '—', 'grade': 'NEW', 'sub': '', 'conf': '', 'diff': '', 'role': '', 'cst': '',
                      'cev': '', 'area': None, 'cverdict': ''})
        y = bys.get(lin)
        if y:
            sl, _ = cot_label(su, y['por'])
            r.update({'sotsb': sl, 'sgrade': gl(y)})
        else:
            r.update({'sotsb': '—', 'sgrade': ''})
        # verdict
        if x:
            if r['cverdict'] == 'library' or r['area'] == 'library':
                v = 'library'
            elif r['cverdict'] == 'none (unit head)':
                v = 'none (unit head)'
            elif r['cverdict'] == 'inner entry':
                v = 'inner entry'
            elif r['cst'] == 'N' or r['cverdict'] == 'not ported (N)':
                v = 'not ported (N)'
            elif x['grade'] == 'SAME':
                v = 'reuse'
            elif x['sub'] == 'layout':
                v = 'reuse + PoD layout'
            elif x['sub'] in ('minor', 'calls', 'constants'):
                v = 'small variant'
            else:
                v = 'variant'
        elif unit_head(lin):
            v = 'none (unit head)'
            r['area'] = 'overlay unit heads'
        elif f.get('inner'):
            v = 'inner entry'
        elif y:
            v = 'SotSB variant'
        else:
            v = 'new port'
        r['verdict'] = v
        # PoD status
        if v in ('library', 'none (unit head)'):
            st, ev = '—', ''
        elif lab in cites:
            k = cites[lab]
            st, ev = ('W', 'cited in C# / tests') if 'code' in k else ('P', 'cited in a spec only')
        else:
            inside = [h for h in cites if h.split(':')[0] == lab.split(':')[0] and
                      lin < T[lin]['unit_linear'] + int(h.split(':')[1], 16) < f['end']] if f['unit'] != 'root' else []
            if inside:
                st, ev = 'P', 'an address inside cited: ' + ', '.join(sorted(inside)[:3])
            elif v == 'not ported (N)':
                st, ev = 'N', 'Curse partner N'
            else:
                st, ev = 'U', ''
        if lab in POD_STATUS_HAND:
            st, ev = POD_STATUS_HAND[lab]
        if v == 'inner entry' and st == 'U':
            ev = '[?] no frame prologue, called and also jumped or fallen into: a routine, or a piece of its caller'
        r['st'], r['ev'] = st, ev
        # cross-check: PoD -> SotSB -> Curse should land on the PoD -> Curse partner
        r['xcheck'] = ''
        if cs is not None and x and y:
            via = cs.get(y['por'])
            if via is None:
                r['xcheck'] = 'nopair'
            elif via == x['por']:
                r['xcheck'] = 'agree'
            else:
                r['xcheck'] = 'disagree'
                r['note'] = '; '.join(z for z in (r['note'], '[?] via SotSB the Curse partner is %s'
                                                  % cot_label(cu, via)[0]) if z)
        out.append(r)
    # areas of rows with no Curse partner: majority of their unit's paired rows
    ua = collections.defaultdict(collections.Counter)
    for r in out:
        if r['area'] and r['area'] not in ('overlay unit heads',):
            ua[r['key']][r['area']] += 1
    for r in out:
        if not r['area']:
            r['area'] = UNIT_AREA.get(r['key']) or (ua[r['key']].most_common(1)[0][0] if ua[r['key']] else 'unplaced')
            if r['area'] == 'library' and r['verdict'] in ('new port', 'SotSB variant'):
                r['verdict'] = 'library'
                r['st'] = '—'
    gone = []
    for c in sorted(C):
        if c in curse_paired:
            continue
        cl, _ = cot_label(cu, c)
        cr = crow.get(cl, {'role': 'not in the Curse ledger', 'st': '—', 'area': 'unplaced', 'verdict': ''})
        gone.append({'curse': cl, 'insns': C[c]['insns'], 'role': cr['role'], 'cst': cr['st'],
                     'area': AREA[cr['area']], 'cverdict': cr['verdict']})
    sgone = sum(1 for s in S if s not in sotsb_paired)
    return dc, ds, out, gone, sgone


def gcat(r):
    if r['grade'] != 'CHANGED':
        return r['grade']
    return 'CHANGED-layout' if r['sub'] == 'layout' else \
        'CHANGED-minor' if r['sub'] in ('minor', 'calls', 'constants') else 'CHANGED-logic'


def gen_totals(out, gone):
    g = collections.defaultdict(collections.Counter)
    for r in out:
        g[r['area']][gcat(r)] += 1
        g[r['area']]['St ' + r['st']] += 1
        if r['grade'] == 'NEW' and r['sotsb'] != '—':
            g[r['area']]['NEWs'] += 1
    for r in gone:
        g[r['area']]['GONE'] += 1
    cols = ['SAME', 'CHANGED-layout', 'CHANGED-minor', 'CHANGED-logic', 'NEW', 'NEWs', 'GONE', 'St W', 'St P',
            'St U', 'St N']
    rows, tot = [], collections.Counter()
    for a_ in AREA_ORDER + sorted(set(g) - set(AREA_ORDER)):
        if a_ not in g:
            continue
        rr = {'area': a_, 'n': sum(g[a_][c] for c in cols[:5])}
        for c in cols:
            rr[c] = g[a_][c]
            tot[c] += g[a_][c]
        tot['n'] += rr['n']
        rows.append(rr)
    rows.append({'area': '**total**', 'n': '**%d**' % tot['n'], **{c: '**%d**' % tot[c] for c in cols}})
    return table(rows, ['area', 'n'] + cols, ['Area', 'PoD routines', 'SAME', 'CHANGED-layout', 'CHANGED-minor',
                                              'CHANGED-logic', 'NEW', 'of them SotSB', 'GONE', 'W', 'P', 'U', 'N'])


MEANING = {
    'reuse': 'SAME as Curse: Curse\'s port carries over (data moved only); a PoD path to switch on',
    'reuse + PoD layout': 'same code as Curse; only record field / local offsets or text differ',
    'small variant': 'Curse\'s routine with a small edit: constants, a changed call, or at most 4 instructions in / '
                     'out and no new branch',
    'variant': 'Curse\'s routine, edited (new branches or more than 4 instructions in / out): a PoD variant of '
               'Curse\'s port',
    'SotSB variant': 'no Curse partner, a SotSB partner: SotSB\'s port (v3.0.0) is the starting point',
    'new port': 'neither Curse nor SotSB has it: a new port',
    'not ported (N)': 'Curse partner is N (platform work, developer pages, unit init chains)',
    'library': 'Turbo Pascal run-time, overlay manager, Crt / DOS units',
    'none (unit head)': 'offset 0 of an overlay unit: empty, or far calls to other units\' offset 0 (overlay preload)',
    'inner entry': 'a Ghidra function another routine jumps or falls into, no frame prologue: ported with its owner',
}
VORDER = list(MEANING)


def gen_port(out):
    v = collections.Counter(r['verdict'] for r in out)
    rows = [{'v': k, 'n': v[k], 'm': MEANING[k]} for k in VORDER if v[k]]
    rows.append({'v': '**total**', 'n': '**%d**' % sum(v.values()), 'm': ''})
    return table(rows, ['v', 'n', 'm'], ['Verdict', 'PoD routines', 'Meaning'])


def gen_conf(dc, ds, out):
    rows = []
    for name, d in (('Curse', dc), ('SotSB', ds)):
        c = collections.Counter((x['grade'], x['conf']) for x in d['pairs'])
        for g in ('SAME', 'CHANGED'):
            rows.append({'b': name, 'g': g, 'h': c[(g, 'high')], 'm': c[(g, 'medium')], 'l': c[(g, 'low')]})
    t1 = table(rows, ['b', 'g', 'h', 'm', 'l'], ['Against', 'Grade', 'high', 'medium', 'low'])
    how = collections.Counter(x['how'].split(':')[0] for x in dc['pairs'])
    t2 = table([{'k': k, 'n': n} for k, n in how.most_common()], ['k', 'n'], ['Paired by (Curse run)', 'Pairs'])
    both = sum(1 for r in out if r['curse'] != '—' and r['sotsb'] != '—')
    only_c = sum(1 for r in out if r['curse'] != '—' and r['sotsb'] == '—')
    only_s = sum(1 for r in out if r['curse'] == '—' and r['sotsb'] != '—')
    neither = sum(1 for r in out if r['curse'] == '—' and r['sotsb'] == '—')
    inv = dc['inventory']['pod']
    t3 = ('PoD routines: %d (Ghidra %d, prologue sweep %d, call targets %d, byte search %d in the Curse run). '
          'With a Curse partner %d, with a SotSB partner %d: both %d, Curse only %d, SotSB only %d, neither %d. '
          'Data map: %d DS offsets voted (Curse run), %d (SotSB run).'
          % (len(out), inv['ghidra'], inv['sweep_added'], inv['call_targets_added'], inv.get('byte_search_added', 0),
             len(dc['pairs']), len(ds['pairs']), both, only_c, only_s, neither, dc['datamap_size'],
             ds['datamap_size']))
    xc = collections.Counter(r['xcheck'] for r in out if r['xcheck'])
    xl = collections.Counter(r['conf'] for r in out if r['xcheck'] == 'disagree')
    t4 = ('Cross-check (both partners): PoD → SotSB → Curse (a SotSB-against-Curse run) lands on the PoD → Curse '
          'partner for %d rows; for %d it lands elsewhere (marked `[?]` in the note; Curse-pair confidence of those: '
          '%s), and for %d the SotSB partner has no Curse partner.'
          % (xc['agree'], xc['disagree'], ', '.join('%s %d' % kv for kv in sorted(xl.items())) or 'none',
             xc['nopair']))
    return t1 + '\n\n' + t2 + '\n\n' + t3 + '\n\n' + t4


def gen_gone(gone, sgone):
    rows = [{'a': r['curse'], 'n': r['insns'], 'ar': r['area'], 'r': short(r['role'], 90), 's': r['cst']}
            for r in gone if r['cverdict'] not in ('library', 'none (unit head)', 'inner entry')]
    lib = sum(1 for r in gone if r['cverdict'] in ('library', 'none (unit head)', 'inner entry'))
    head = ('%d Curse routines have no PoD partner: %d game routines (below) and %d library routines, unit heads '
            'and inner entries. Against SotSB, %d SotSB routines have no PoD partner (not listed).\n\n'
            % (len(gone), len(rows), lib, sgone))
    return head + table(rows, ['a', 'n', 'ar', 'r', 's'], ['Curse', 'Insns', 'Area', 'Role (Curse ledger)', 'Curse St'])


def gen_new(out):
    """NEW routines (neither Curse nor SotSB) per unit, with their string constants as a hint."""
    by = collections.defaultdict(list)
    for r in out:
        if r['verdict'] == 'new port':
            by[r['key']].append(r)
    rows = []
    for k in sorted(by, key=lambda k: -sum(r['insns'] for r in by[k])):
        rs = by[k]
        strs = []
        for r in rs:
            for s in r['strings']:
                if s not in strs:
                    strs.append(s)
        rows.append({'u': k if not k.startswith('root:') else 'GAME.EXE segment ' + k[5:].upper(), 'n': len(rs), 'i': sum(r['insns'] for r in rs), 'a': rs[0]['area'],
                     's': short(' / '.join('"%s"' % s[:24] for s in strs[:4]), 120) if strs else ''})
    return table(rows, ['u', 'n', 'i', 'a', 's'], ['PoD unit / segment', 'New routines', 'Insns', 'Area (unit majority)',
                                                     'String constants (first four)'])


def gen_units(out, dc):
    pu = dc['units']['cotab']
    by = collections.defaultdict(list)
    for r in out:
        by[r['key']].append(r)

    def ukey(k):
        if k.startswith('root:'):
            return (0, int(k[5:], 16))
        return (1, [x for x in pu if x['name'] == k][0]['file_offset'])
    parts = []
    for k in sorted(by, key=ukey):
        rs = by[k]
        g = collections.Counter(r['grade'] for r in rs)
        ar = collections.Counter(r['area'] for r in rs)
        if k.startswith('root:'):
            title = 'GAME.EXE segment %s (root:%04x…)' % (k[5:].upper(), int(k[5:], 16) * 16)
        else:
            u = [x for x in pu if x['name'] == k][0]
            title = 'Unit %s, segment %04x, GAME.OVR 0x%X–0x%X' % (k, u['segment'], u['file_offset'],
                                                                  u['file_offset'] + u['size'] - 1)
        desc = ', '.join(a_ for a_, _ in ar.most_common(3))
        parts.append('#### %s: %s (%d routines: SAME %d, CHANGED %d, NEW %d)\n' % (
            title, desc, len(rs), g['SAME'], g['CHANGED'], g['NEW']))
        rows = []
        for r in rs:
            grade = gl(r) if r['grade'] != 'NEW' else 'NEW'
            note = '; '.join(x for x in (r['note'], r['diff']) if x)
            ev = '; '.join(x for x in (r['ev'],) if x)
            rows.append({'p': r['pod'], 'o': r['ovr'], 'n': r['insns'], 'c': r['curse'], 'g': grade,
                         'r': short(r['role'], 90), 'cs': r['cst'], 'ce': short(r['cev']), 's': r['sotsb'],
                         'sg': r['sgrade'], 'v': r['verdict'], 'note': short(note, 120), 'st': r['st'], 'ev': ev})
        parts.append(table(rows, ['p', 'o', 'n', 'c', 'g', 'r', 'cs', 'ce', 's', 'sg', 'v', 'note', 'st', 'ev'],
                           ['PoD', 'GAME.OVR', 'Insns', 'Curse', 'Grade', 'Role (Curse ledger)', 'Curse St',
                            'Curse port (evidence)', 'SotSB', 'SotSB grade', 'Verdict', 'Note (diff against Curse)',
                            'PoD St', 'PoD evidence']) + '\n')
    return '\n'.join(parts)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--curse', required=True)
    ap.add_argument('--sotsb', required=True)
    ap.add_argument('--curse-ledger', required=True)
    ap.add_argument('--por-ledger', required=True)
    ap.add_argument('--curse-sotsb', help='pod_match.py run with base Curse, target SotSB (cross-check)')
    ap.add_argument('--doc', required=True)
    ap.add_argument('--dump')
    a = ap.parse_args()
    dc, ds, out, gone, sgone = build(a)
    gens = {'totals': gen_totals(out, gone), 'port': gen_port(out), 'confidence': gen_conf(dc, ds, out),
            'gone': gen_gone(gone, sgone), 'new': gen_new(out), 'units': gen_units(out, dc)}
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
    print(collections.Counter(r['st'] for r in out))


if __name__ == '__main__':
    main()
