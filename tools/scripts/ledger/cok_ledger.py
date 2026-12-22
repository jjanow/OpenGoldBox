#!/usr/bin/env python3
"""Write the generated parts of docs/re/cok-routine-ledger.md (s217, CoK ledger G3).

  python3 -I tools/scripts/ledger/cok_ledger.py --curse MATCH_CURSE.json --sotsb MATCH_SOTSB.json \
      --curse-sotsb MATCH_CS.json --curse-ledger docs/re/cotab-routine-ledger.md --por-ledger docs/re/routine-ledger.md \
      --doc docs/re/cok-routine-ledger.md [--dump rows.json]

MATCH_* come from cok_match.py (base Curse v1.3 / SotSB v1.3, target CoK v1.2) and pod_match.py (Curse against
SotSB, the cross-check). The join is pod_ledger.py's (its build() runs with CoK's tables swapped in): each CoK routine
takes its Curse partner's ledger row (role, Curse status, C# evidence), its SotSB partner's address, an area, a verdict
and a CoK status. The whole program is classified; the doc's unit tables list only the **rules** rows (RULES below),
the totals count every area. The doc's prose stays; each `<!-- gen:NAME -->` block is replaced.

CoK status (St): the citation pass of pod_ledger (a CoK line: the file or the line names CoK / Krynn), then
COK_STATUS_HAND (the ECL handlers, from docs/re/cok-ecl.md and the `Cok` handler set of EclVm).
"""
import argparse
import collections
import glob
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pod_ledger as pl  # noqa: E402
from cotab_ledger import table  # noqa: E402

# Curse area -> CoK area. The script opcodes stay apart from exploring (PoD merged them).
AREA = dict(pl.AREA)
AREA.update({'ECL VM': 'script opcodes', 'explore & overland': 'explore & overland'})
AREA_ORDER = ['script opcodes', 'combat', 'spells & effects', 'camp', 'shops, items & treasure', 'explore & overland',
              'menus, party & creation', 'files & saves', 'end game', 'sound & graphics', 'start-up & core', 'library',
              'overlay unit heads', 'unplaced']
# Rules areas: every row in them is a ledger row unless its role is screen or menu work (SCREEN).
RULES_AREAS = {'script opcodes', 'combat', 'spells & effects', 'camp', 'shops, items & treasure'}
# Other areas: a row is a rules row when its role names a rule (RULE): creation, training, transfer, experience.
RULE = re.compile(r'\b(?:experience|exp|EP|XP|level\w*|train\w*|hit points?|HP|THAC0|saving throws?|abilit\w*|'
                  r'strength|dexterity|constitution|age|ageing|aging|class\w*|race\w*|money|coins?|prices?|costs?|'
                  r'treasure|items?|damage|heal\w*|spells?|effects?|encounters?|monsters?|morale|surprise|rest|'
                  r'memori\w*|transfer|import|rolls?|dice|random|bonus\w*|penalt\w*|armou?r|AC|weapons?|attacks?|'
                  r'rules?|EclPartyRules|carrying|helpless|undead|missiles?|targets?|hits?|creatures?|status)\b', re.I)
SCREEN = re.compile(r'\b(?:draw|draws|drawing|display|displays|print|prints|show|shows|menu|menus|icon|icons|window|'
                    r'picture|screen|cursor|palette|sound|key|keys|input|frame|text|typed|scroll|highlight|widget|'
                    r'blit|font|glyph|sprite|message|colou?r|column|page|loader|video|EGA|VGA|debug|View)\b')


def role_text(role):
    """The role without doc file names (`combat-menu.md` names a doc, not a menu)."""
    return re.sub(r'`[^`]*\.md`', '', role or '')


# Exceptions read by hand (label -> True rules / False not rules), with the reason in COK_NOTES.
RULES_HAND = {
    'tpov_00a4:003c': False,  # frees a creature record (memory housekeeping)
    'tpov_00e6:0488': True,   # item name (the unidentified digits and the race and moon words decide what it shows)
    'tpov_00b3:028d': True,   # the amount input of Trade, Drop and Take
    'tpov_00b3:044b': True,   # coins from one member to another
    'tpov_00b3:0511': True,   # the shop's Pool
    'tpov_00b3:05e0': True,   # members who share
    'tpov_00b3:063a': True,   # the shop's Share
    'tpov_009a:0376': False,  # the manual word check ("what is word #", copy protection)
    'tpov_0092:02f3': True,   # door Bash (strength roll)
    'tpov_0092:05b6': True,   # door Pick (thief roll)
    'tpov_0092:0275': True,   # a member with a level in class k (door menu test)
    'tpov_0092:06c6': True,   # a member with spell n memorised (door menu test)
    'tpov_0092:0720': True,   # door Knock (spell)
    'tpov_00e6:26e2': True,   # the enemy count and its list, the yeller first (combat)
}

COK_NOTES = {}
UNIT_AREA = {}

# CoK status of the script handlers (cok-ecl.md, EclVm's `Cok` handler set, CokProfileTests).
_VM = ('W', 'the `Cok` handler set runs Curse\'s EclVm handler (cok-ecl.md section 4; CokProfileTests)')
_HOST = ('P', 'record handler: the `Cok` set sends it to the host with a diagnostic (PSURPRISE: writes 0 with a diagnostic); body read in cok-ecl.md '
              'section 7 (G3), not ported')
_SKIP = ('P', 'the `Cok` set skips it with a trace and a diagnostic (EclVm); body read in cok-ecl.md section 7 (G3)')
_PART = ('P', 'Curse\'s EclVm handler runs; CoK\'s own block read in cok-ecl.md section 7 (G3), not ported')
_DIFF = ('P', 'Curse\'s EclVm handler runs; CoK\'s difference (cok-ecl.md sections 2.1 / 4) is not ported')
_LISTED = ('P', 'Curse\'s EclVm handler runs; CoK\'s difference listed in cok-ecl.md section 4, body not read `[?]`')
COK_STATUS_HAND = {}
for _a in ('0050 00eb 0108 011d 019a 023d 029b 03c9 08d6 0a11 0a57 0acf 0b6b 0bbf 0c24 0c9a 0e84 0ef3 0f51 '
           '14b9 1856 1c69 2adf 2b7e 2c33 2fe1 3005 303a 351b 354f 3add 3b47').split():
    COK_STATUS_HAND['tpov_003e:' + _a] = _VM
for _a in '136c 1517 17b6 229e 2c80 311c 318b'.split():
    COK_STATUS_HAND['tpov_003e:' + _a] = _HOST
for _a in '35a3 36dc'.split():
    COK_STATUS_HAND['tpov_003e:' + _a] = _SKIP
# tpov_003e:3063 CLEARBOX is Curse's handler plus a drawing flag (cok-ecl.md section 7.9): no port, graded in cok_hand/s220_M.json.
for _a in '0465 1d21 329b 3473'.split():
    COK_STATUS_HAND['tpov_003e:' + _a] = _PART
for _a in '12fe 191c 3c28'.split():
    COK_STATUS_HAND['tpov_003e:' + _a] = _LISTED
for _a in '0914 0f9d 116d 23e5 30b6 3516 386d'.split():
    COK_STATUS_HAND['tpov_003e:' + _a] = _DIFF
COK_STATUS_HAND['tpov_003e:02e9'] = ('W', 'LOADCHAR on EclPartyRules (Curse rule, record offsets moved; s216)')
COK_STATUS_HAND['tpov_003e:0cf4'] = ('W', 'DoLoadPiecesCok (EclVm; CokProfileTests, s216)')
# G6 hand readings (s219 on): one file per lane, cok_hand/*.json, {label: [status, evidence]}; later files override
# earlier ones and the table above. A W there names the C#, its oracle test and its non-test caller on the live path
# (FightKit.Create's fight, the `Cok` handler set of EclVm, the camp or a shop); an oracle with no live caller is P.
for _f in sorted(glob.glob(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'cok_hand', '*.json'))):
    for _k, _v in json.load(open(_f)).items():
        COK_STATUS_HAND[_k] = (_v[0], _v[1])


def cok_citations(root, cok_units, overlap):
    """CoK address citations: label -> kinds. A line counts when its file or the line names CoK / Krynn."""
    pat = re.compile(r'\b((?:root|tpov_[0-9a-f]{4}):[0-9a-f]{4})\b')
    files = [(f, 'code') for f in glob.glob(root + '/src/**/*.cs', recursive=True) +
             glob.glob(root + '/tests/**/*.cs', recursive=True)]
    files += [(f, 'spec') for f in glob.glob(root + '/docs/re/*.md') if not f.endswith('routine-ledger.md')]
    cites = collections.defaultdict(set)
    for f, kind in files:
        cokfile = re.search(r'(^|/)(cok|Cok)', f) is not None
        for ln in open(f, errors='replace'):
            hits = pat.findall(ln)
            if not hits:
                continue
            if not (cokfile or re.search(r'\bCoK\b|\bCok\b|Krynn', ln)):
                continue
            for h in hits:
                if h.split(':')[0] in cok_units:
                    cites[h].add(kind)
    return cites


def is_rules(r):
    if r['pod'] in RULES_HAND:
        return RULES_HAND[r['pod']]
    if r['verdict'] in ('library', 'none (unit head)'):
        return False
    role = role_text(r['role'])
    if r['area'] == 'script opcodes':
        return True
    if r['area'] in RULES_AREAS:
        return not (SCREEN.search(role) and not RULE.search(role))
    return bool(role) and RULE.search(role) is not None and not SCREEN.search(role)


def build(a):
    pl.AREA, pl.AREA_ORDER = AREA, AREA_ORDER
    pl.POD_NOTES, pl.POD_STATUS_HAND, pl.UNIT_AREA = COK_NOTES, COK_STATUS_HAND, UNIT_AREA
    pl.citations = cok_citations
    dc, ds, out, gone, sgone = pl.build(a)
    for r in out:
        if r['verdict'] == 'reuse + PoD layout':
            r['verdict'] = 'reuse + CoK layout'
        r['rules'] = is_rules(r)
        # s219 (the PoD s185 lesson): a C# citation alone is not W; only a hand reading (cok_hand) grades W
        if r['st'] == 'W' and r['pod'] not in COK_STATUS_HAND:
            r['st'], r['ev'] = 'P', 'cited in C# / tests, not hand-checked (cok_hand)'
    for r in gone:
        r['rules'] = r['cverdict'] not in ('library', 'none (unit head)', 'inner entry', 'not ported (N)') and \
            is_rules({'pod': r['curse'], 'verdict': r['cverdict'], 'role': r['role'], 'area': r['area']})
    return dc, ds, out, gone, sgone


MEANING = {
    'reuse': 'SAME as Curse: Curse\'s port carries over (data moved only); a CoK path to switch on',
    'reuse + CoK layout': 'same code as Curse; only record field / local offsets or text differ',
    'small variant': 'Curse\'s routine with a small edit: constants, a changed call, or at most 4 instructions in / '
                     'out and no new branch',
    'variant': 'Curse\'s routine, edited (new branches or more than 4 instructions in / out): a CoK variant of '
               'Curse\'s port',
    'SotSB variant': 'no Curse partner, a SotSB partner: SotSB\'s port (v3.0.0) is the starting point',
    'new port': 'neither Curse nor SotSB has it: a new port',
    'not ported (N)': 'Curse partner is N (platform work, developer pages, unit init chains)',
    'inner entry': 'a Ghidra function another routine jumps or falls into, no frame prologue: ported with its owner',
}
VORDER = list(MEANING)


def gen_totals(out, gone):
    """Every CoK routine by area (whole program), then the rules rows' grades, verdicts and statuses."""
    g = collections.defaultdict(collections.Counter)
    for r in out:
        g[r['area']]['n'] += 1
        if r['rules']:
            g[r['area']]['rules'] += 1
            g[r['area']][pl.gcat(r)] += 1
            g[r['area']]['St ' + r['st']] += 1
            if r['grade'] == 'NEW' and r['sotsb'] != '—':
                g[r['area']]['NEWs'] += 1
    for r in gone:
        if r.get('rules'):
            g[r['area']]['GONE'] += 1
    cols = ['n', 'rules', 'SAME', 'CHANGED-layout', 'CHANGED-minor', 'CHANGED-logic', 'NEW', 'NEWs', 'GONE',
            'St W', 'St P', 'St U', 'St N']
    rows, tot = [], collections.Counter()
    for a_ in AREA_ORDER + sorted(set(g) - set(AREA_ORDER)):
        if a_ not in g:
            continue
        rr = {'area': a_}
        for c in cols:
            rr[c] = g[a_][c]
            tot[c] += g[a_][c]
        rows.append(rr)
    rows.append({'area': '**total**', **{c: '**%d**' % tot[c] for c in cols}})
    return table(rows, ['area'] + cols, ['Area', 'CoK routines', 'rules rows', 'SAME', 'CHANGED-layout',
                                         'CHANGED-minor', 'CHANGED-logic', 'NEW', 'of them SotSB', 'GONE (Curse rules)',
                                         'W', 'P', 'U', 'N'])


def gen_port(out):
    v = collections.Counter(r['verdict'] for r in out if r['rules'])
    rows = [{'v': k, 'n': v[k], 'm': MEANING[k]} for k in VORDER if v[k]]
    rows.append({'v': '**total**', 'n': '**%d**' % sum(v.values()), 'm': ''})
    return table(rows, ['v', 'n', 'm'], ['Verdict', 'CoK rules rows', 'Meaning'])


def gen_conf(dc, ds, out):
    rows = []
    for name, d in (('Curse', dc), ('SotSB', ds)):
        c = collections.Counter((x['grade'], x['conf']) for x in d['pairs'])
        for g in ('SAME', 'CHANGED'):
            rows.append({'b': name, 'g': g, 'h': c[(g, 'high')], 'm': c[(g, 'medium')], 'l': c[(g, 'low')]})
    t1 = table(rows, ['b', 'g', 'h', 'm', 'l'], ['Against (whole program)', 'Grade', 'high', 'medium', 'low'])
    inv = dc['inventory']['cok']
    ru = [r for r in out if r['rules']]
    both = sum(1 for r in ru if r['curse'] != '—' and r['sotsb'] != '—')
    only_c = sum(1 for r in ru if r['curse'] != '—' and r['sotsb'] == '—')
    only_s = sum(1 for r in ru if r['curse'] == '—' and r['sotsb'] != '—')
    neither = sum(1 for r in ru if r['curse'] == '—' and r['sotsb'] == '—')
    t3 = ('CoK routines: %d (Ghidra %d, prologue sweep %d, call targets %d, byte search %d in the Curse run). '
          'With a Curse partner %d, with a SotSB partner %d. Rules rows %d: both partners %d, Curse only %d, SotSB '
          'only %d, neither %d. Data map: %d DS offsets voted (Curse run), %d (SotSB run).'
          % (len(out), inv['ghidra'], inv['sweep_added'], inv['call_targets_added'], inv.get('byte_search_added', 0),
             len(dc['pairs']), len(ds['pairs']), len(ru), both, only_c, only_s, neither, dc['datamap_size'],
             ds['datamap_size']))
    xc = collections.Counter(r['xcheck'] for r in ru if r['xcheck'])
    xl = collections.Counter(r['conf'] for r in ru if r['xcheck'] == 'disagree')
    t4 = ('Cross-check (rules rows with both partners): CoK → SotSB → Curse (a SotSB-against-Curse run) lands on the '
          'CoK → Curse partner for %d rows; for %d it lands elsewhere (marked "via SotSB" in the note; Curse-pair confidence '
          'of those: %s), and for %d the SotSB partner has no Curse partner.'
          % (xc['agree'], xc['disagree'], ', '.join('%s %d' % kv for kv in sorted(xl.items())) or 'none',
             xc['nopair']))
    return t1 + '\n\n' + t3 + '\n\n' + t4


def gen_gone(gone, sgone):
    rows = [{'a': r['curse'], 'n': r['insns'], 'ar': r['area'], 'r': pl.short(r['role'], 90), 's': r['cst']}
            for r in gone if r.get('rules')]
    head = ('%d Curse routines have no CoK partner; %d of them are rules routines (below, same rules test as the CoK '
            'rows). Against SotSB, %d SotSB routines have no CoK partner (not listed).\n\n'
            % (len(gone), len(rows), sgone))
    return head + table(rows, ['a', 'n', 'ar', 'r', 's'], ['Curse', 'Insns', 'Area', 'Role (Curse ledger)', 'Curse St'])


def gen_new(out):
    by = collections.defaultdict(list)
    for r in out:
        if r['rules'] and r['verdict'] in ('new port', 'SotSB variant'):
            by[r['key']].append(r)
    rows = []
    for k in sorted(by, key=lambda k: -sum(r['insns'] for r in by[k])):
        rs = by[k]
        strs = []
        for r in rs:
            for x in r['strings']:
                if x not in strs:
                    strs.append(x)
        rows.append({'u': k if not k.startswith('root:') else 'START.EXE segment ' + k[5:].upper(), 'n': len(rs),
                     'sv': sum(r['verdict'] == 'SotSB variant' for r in rs), 'i': sum(r['insns'] for r in rs),
                     'a': rs[0]['area'],
                     's': pl.short(' / '.join('"%s"' % x[:24] for x in strs[:4]), 120) if strs else ''})
    return table(rows, ['u', 'n', 'sv', 'i', 'a', 's'], ['CoK unit / segment', 'Rules rows, no Curse partner',
                                                         'of them SotSB', 'Insns', 'Area', 'String constants'])


def gen_units(out, dc):
    pu = dc['units']['cotab']
    by = collections.defaultdict(list)
    for r in out:
        if r['rules']:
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
            title = 'START.EXE segment %s' % k[5:].upper()
        else:
            u = [x for x in pu if x['name'] == k][0]
            title = 'Unit %s, GAME.OVR 0x%X–0x%X' % (k, u['file_offset'], u['file_offset'] + u['size'] - 1)
        desc = ', '.join(a_ for a_, _ in ar.most_common(3))
        parts.append('#### %s: %s (%d rules rows: SAME %d, CHANGED %d, NEW %d)\n' % (
            title, desc, len(rs), g['SAME'], g['CHANGED'], g['NEW']))
        rows = []
        for r in rs:
            grade = pl.gl(r) if r['grade'] != 'NEW' else 'NEW'
            note = '; '.join(x for x in (r['note'], r['diff']) if x)
            rows.append({'p': r['pod'], 'o': r['ovr'], 'n': r['insns'], 'c': r['curse'], 'g': grade,
                         'r': pl.short(r['role'], 90), 'cs': r['cst'], 'ce': pl.short(r['cev']), 's': r['sotsb'],
                         'sg': r['sgrade'], 'v': r['verdict'], 'note': pl.short(note, 120), 'st': r['st'],
                         'ev': r['ev']})
        parts.append(table(rows, ['p', 'o', 'n', 'c', 'g', 'r', 'cs', 'ce', 's', 'sg', 'v', 'note', 'st', 'ev'],
                           ['CoK', 'GAME.OVR', 'Insns', 'Curse', 'Grade', 'Role (Curse ledger)', 'Curse St',
                            'Curse port (evidence)', 'SotSB', 'SotSB grade', 'Verdict', 'Note (diff against Curse)',
                            'CoK St', 'CoK evidence']) + '\n')
    return '\n'.join(parts)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--curse', required=True)
    ap.add_argument('--sotsb', required=True)
    ap.add_argument('--curse-ledger', required=True)
    ap.add_argument('--por-ledger', required=True)
    ap.add_argument('--curse-sotsb')
    ap.add_argument('--doc')
    ap.add_argument('--dump')
    a = ap.parse_args()
    dc, ds, out, gone, sgone = build(a)
    if a.doc:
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
    ru = [r for r in out if r['rules']]
    print('rows', len(out), 'rules rows', len(ru))
    print(collections.Counter(r['verdict'] for r in ru))
    print(collections.Counter(r['st'] for r in ru))
    print(collections.Counter(r['area'] for r in ru))


if __name__ == '__main__':
    main()
