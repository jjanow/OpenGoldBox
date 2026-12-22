#!/usr/bin/env python3
"""Write the generated parts of docs/re/dkk-routine-ledger.md (s231, DKoK ledger G3).

  python3 -I tools/scripts/ledger/dkk_ledger.py funcs DUMPDIR OUT.json      # function entries of a text dump
  python3 -I tools/scripts/ledger/dkk_ledger.py doc --cok d_cok.json --pod d_pod.json --match m_cok.json \
      [--skipped] [--dump rows.json]

d_*.json come from dkk_diff.py, m_cok.json from dkk_match.py. Each row is a rules routine of DKoK v1.10 with its CoK
v1.2 and PoD v1.10 partner, the C# port of the nearer one (from cok-routine-ledger.md / pod-routine-ledger.md), a verdict,
the difference, a status and the lane. Hand readings: dkk_hand/*.json, {label: {"d": difference, "v": verdict,
"st": status, "ev": evidence, "lane": lane, "role": role, "rules": bool, "port": port}}, every key optional, later
files override earlier ones.
"""
import argparse
import collections
import glob
import json
import os
import re
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
sys.path.insert(0, HERE)
G = os.path.expanduser('~/snap/ghidra/common/')

LANE = {'0068': 'E1', '00c5': 'E1', '00a3': 'E2', '004b': 'F', '004e': 'F', '0051': 'F', '0089': 'F', '0061': 'R',
        '00e5': 'R', '00cf': 'R', '0092': 'T', '003e': 'T', '0038': 'T', '0032': 'T', '003b': 'T', '009d': 'T',
        '0057': 'C', '009a': 'C', '0054': 'C', '00e2': 'C', '002f': 'V', '0041': 'V', '005a': 'X',
        '0102': 'A', '00fd': 'F', '00e9': 'F'}
AREA = {'E1': 'effect handlers and checks', 'E2': 'spells and monster specials', 'F': 'combat',
        'R': 'recalculation, creation, training, common', 'T': 'items, venues, treasure, coins',
        'C': 'camp, clock, moons, exploring', 'V': 'script opcodes and VM', 'X': 'save, load, import', 'A': 'view'}
LABEL = re.compile(r'(root|tpov_[0-9a-f]{4}):[0-9a-f]{4}$')
# dispatch tables: DS paragraph, effect table, spell table (DS + 4 * id)
TABLES = {'cok12': (0x6B94, 0x6E3A, 128, 107), 'dkok110': (0xBE7E, 0xC150, 130, 114), 'pod110': (0xA7E6, 0xAB3E, 127, 150)}


def ledger(path):
    rows, hdr = {}, None
    for ln in open(path, encoding='utf-8'):
        if ln.startswith('| '):
            c = [x.strip() for x in ln.strip().strip('|').split(' | ')]
            if LABEL.match(c[0]):
                if hdr and len(hdr) >= 12:
                    rows[c[0]] = dict(zip(hdr, c))
            else:
                hdr = c
    return rows


def handler_ids(prog):
    """label -> ['e12', 's40'] from the two dispatch tables, as the program's init code fills them."""
    img = open(G + '%s/%s.export/image.bin' % (prog, prog), 'rb').read()
    m = json.load(open(G + '%s/%s.export/map.json' % (prog, prog)))
    units = {u['name']: u['linear'] for u in m['units']}
    st = {s['address']['linear']: '%s:%04x' % (s['unit'], s['target']['linear'] - units[s['unit']]) for s in m['stubs']}
    e, s, ne, ns = TABLES[prog]
    out = collections.defaultdict(list)
    for mo in re.finditer(rb'\xb8(..)\xba(..)\xa3(..)\x89\x16(..)', img, re.S):
        off, seg, a, b = (struct.unpack('<H', x)[0] for x in mo.groups())
        lab = st.get(seg * 16 + off)
        if b != a + 2 or lab is None:
            continue
        if a >= e and (a - e) % 4 == 0 and (a - e) // 4 <= ne:
            out[lab].append(('e', (a - e) // 4))
        elif a >= s and (a - s) % 4 == 0 and (a - s) // 4 <= ns:
            out[lab].append(('s', (a - s) // 4))
    return {k: sorted(set(v)) for k, v in out.items()}


def ids_text(v):
    t = []
    for k, w in (('e', 'effect'), ('s', 'spell')):
        n = [str(i) for q, i in v if q == k]
        if n:
            t.append('%s %s' % (w, ', '.join(n[:9]) + (' ... (%d ids)' % len(n) if len(n) > 9 else '')))
    return '; '.join(t)


def ports(ev):
    """C# names in a ledger row's evidence, tests and oracles left out."""
    out = []
    for w in re.findall(r'\b[A-Z][A-Za-z]+[A-Za-z0-9]*(?:\.[A-Z]\w+)*(?:\.cs)?', ev or ''):
        if re.search(r'Test|Oracle|Program$|\.(OVR|EXE|DAX)$', w) or w in out:
            continue
        if '.' in w or re.match(r'(Cok|Pod|Effect|Fight|Ecl|Cotab|Combat)[A-Z]\w+', w):
            if not any(w in o for o in out):
                out.append(w)
        if len(out) == 3:
            break
    return ', '.join(out)


def auto(lines):
    """The difference in words when every line of it is a known kind; '' when something needs reading."""
    out, k = [], 0
    ls = [x for x in lines if x != '.']
    text = []
    while k < len(ls):
        x = ls[k]
        nx = ls[k + 1] if k + 1 < len(ls) else ''
        mo = re.match(r'~ push "(.*)" => push "(.*)"$', x)
        if mo:
            text.append('"%s" -> "%s"' % (mo.group(1)[:44], mo.group(2)[:44]))
        elif x == '+ cmp byte ptr [0x8c4e], 5' and re.match(r'\+ jne', nx) or \
                re.match(r'\+ jne', x) and nx == '+ cmp byte ptr [0x8c4e], 5':
            out.append('only in a fight (game mode DS:8C4E = 5)')
            k += 1
        elif x == '- cmp byte ptr [bp + 6], 0' and re.match(r'- j', nx) and not out:
            out.append('no test of the "remove" flag (last argument)')
            k += 1
        elif re.match(r'~ (cmp|mov) .*, 0x(39|3a) => \1 .*, 0x(49|4a)$', x):
            if '74 memorised slots (CoK 58)' not in out:
                out.append('74 memorised slots (CoK 58)')
        elif re.match(r'[+-] mov byte ptr \[0xa7dc\], [01]$', x):  # PoD's multi-target flag
            if 'PoD\'s DS:A7DC is not set' not in out:
                out.append('PoD\'s DS:A7DC is not set')
        else:
            return ''
        k += 1
    if text:
        out.append(('text only: ' if not out else 'text ') + '; '.join(text[:4]) + ('; ...' if len(text) > 4 else ''))
    return '; '.join(out)


def citations():
    """partner address -> C# files of src/ that name it."""
    pat = re.compile(r'\b((?:root|tpov_[0-9a-f]{4}):[0-9a-f]{4})\b')
    c = {'cok': collections.defaultdict(set), 'pod': collections.defaultdict(set)}
    for f in glob.glob(ROOT + '/src/**/*.cs', recursive=True):
        b = os.path.basename(f)
        for ln in open(f, encoding='utf-8', errors='replace'):
            for h in pat.findall(ln):
                if 'Cok' in b or re.search(r'\bCoK\b|Champions|Krynn', ln):
                    c['cok'][h].add(b)
                elif 'Pod' in b or re.search(r'\bPoD\b|Pools', ln):
                    c['pod'][h].add(b)
    return c


def read_hand():
    h = collections.defaultdict(dict)
    for f in sorted(glob.glob(os.path.join(HERE, 'dkk_hand', '*.json'))):
        for k, v in json.load(open(f, encoding='utf-8')).items():
            h[k].update(v)
    return h


def grade(p):
    if not p:
        return ''
    if p['resid'] == 0:
        return 'same' if p['grade'] == 'SAME' else 'layout'
    return '%d of %d differ' % (p['resid'], max(p['n'], p['bn']))


def build(a):
    import cok_ledger as cl
    dc = json.load(open(a.cok))['rows']
    dp = json.load(open(a.pod))['rows']
    m = json.load(open(a.match))
    ck = ledger(ROOT + '/docs/re/cok-routine-ledger.md')
    pk = ledger(ROOT + '/docs/re/pod-routine-ledger.md')
    ids = {p: handler_ids(p) for p in TABLES}
    cites = citations()
    hand = read_hand()
    rows, skipped = [], []
    for f in m['cotab'].values():
        lab = '%s:%04x' % (f['unit'], f['linear'] - f['unit_linear'])
        if f['unit'] == 'root' or f['unit'][5:] not in LANE:
            continue
        h = hand.get(lab, {})
        c, p = dc.get(lab), dp.get(lab)
        cr, pr = ck.get(c['pair']) if c else None, pk.get(p['pair']) if p else None
        lane = LANE[f['unit'][5:]]
        did = ids['dkok110'].get(lab, [])
        # the nearer partner: CoK unless PoD's is clearly closer
        near = 'cok' if c and (not p or c['resid'] <= 2 * p['resid'] + 6) else 'pod' if p else None
        best = c if near == 'cok' else p
        role = ids_text(did)
        for r_, k in ((cr, 'Role (Curse ledger)'), (pr, 'Role (Curse ledger)')):
            t = re.sub(r'see `[^`]*`[^,;]*', '', (r_ or {}).get(k, '')).strip(' ;,')
            if t.count('(') != t.count(')') or re.search(r'Pool of Radiance|Curse-only|program read|hunks numbered|^\W|^spell 0$|^effect handler', t):
                continue  # a fragment of the older ledgers' cross-references
            if t and not did:
                role = t
                break
        rules = bool(cr) or bool(did)
        if not rules and not c and pr:
            rules = cl.is_rules({'pod': '', 'verdict': pr.get('Verdict', ''), 'role': pr.get('Role (Curse ledger)', ''),
                                 'area': {'E1': 'combat', 'E2': 'combat', 'F': 'combat', 'V': 'script opcodes'}.get(lane, '-')})
        if not c and not p:
            rules = True
        if f['insns'] <= 3 and not did:
            rules = False
        rules = h.get('rules', rules)
        ev = (cr or {}).get('CoK evidence', '') if near == 'cok' else (pr or {}).get('PoD evidence', '')
        port = ports(re.split(r'\b[Ll]ive\b', ev)[0])
        if not port and best:
            port = ', '.join(sorted(cites[near].get(best['pair'], ()))[:3])
        if not best or (best['conf'] == 'low' and best['sim'] < 0.5):
            v = 'new'
        elif best['resid'] == 0:
            v = 'same' if best['grade'] == 'SAME' else 'layout only'
        else:
            v = 'small change' if best['resid'] <= 12 else 'changed'
        note = ''
        if did and best:
            pid = ids['cok12' if near == 'cok' else 'pod110'].get(best['pair'], [])
            if pid != did:
                note = '%s id %s' % ('CoK' if near == 'cok' else 'PoD', ids_text(pid) or 'none')
        au = auto(best['diff']) if best and best['resid'] else ''
        h = dict({'d': au} if au else {}, **h)
        r = {'a': lab, 'n': f['insns'], 'c': c and c['pair'], 'cg': grade(c) + (' `low`' if c and c['conf'] == 'low' else ''),
             'p': p and p['pair'], 'pg': grade(p) + (' `low`' if p and p['conf'] == 'low' else ''), 'near': near or '',
             'role': h.get('role', role), 'port': h.get('port', port), 'v': h.get('v', v), 'note': note, 'd': h.get('d', ''),
             'st': h.get('st', 'P' if h.get('d') else 'U'), 'ev': h.get('ev', ''), 'lane': h.get('lane', lane), 'unit': f['unit'],
             'cited': sorted(cites['cok'].get(c['pair'], ())) if c else [], 'prole': (pr or {}).get('Role (Curse ledger)', '')}
        (rows if rules else skipped).append(r)
    unknown = [k for k in hand if k not in {r['a'] for r in rows + skipped}]
    if unknown:
        print('hand rows with no routine:', unknown, file=sys.stderr)
    pairs = {r['c'] for r in rows + skipped if r['c']}
    gone = [(k, v) for k, v in ck.items() if k not in pairs and not k.startswith('root')]
    return rows, skipped, gone


def cell(s):
    return str(s if s is not None else '').replace('|', '/').replace('\n', ' ')


def table(hdr, rows):
    return '\n'.join(['| ' + ' | '.join(hdr) + ' |', '|' + '---|' * len(hdr)] +
                     ['| ' + ' | '.join(cell(x) for x in r) + ' |' for r in rows])


VS = ['same', 'layout only', 'small change', 'changed', 'new', 'dead']


def gen_totals(rows):
    out = []
    for ln in list(AREA) + ['all']:
        rs = [r for r in rows if ln in ('all', r['lane'])]
        if rs:
            v = collections.Counter(r['v'] for r in rs)
            s = collections.Counter(r['st'] for r in rs)
            out.append([ln, AREA.get(ln, ''), len(rs)] + [v[x] for x in VS] + [sum(r['near'] == 'pod' for r in rs)] +
                       [s[x] for x in 'WPUN'])
    return table(['Lane', 'Area', 'Rows'] + VS + ['nearer to PoD', 'W', 'P', 'U', 'N'], out)


def gen_rows(rows):
    parts = []
    for ln in AREA:
        rs = [r for r in rows if r['lane'] == ln]
        if not rs:
            continue
        parts.append('### Lane %s: %s (%d rows)\n' % (ln, AREA[ln], len(rs)))
        parts.append(table(['DKoK', 'Insns', 'CoK pair', 'against CoK', 'PoD pair', 'against PoD', 'What', 'C# port of the nearer pair',
                            'Verdict', 'Difference', 'St'],
                           [[r['a'], r['n'], r['c'] or 'none', r['cg'], r['p'] or 'none', r['pg'], r['role'][:110], r['port'],
                             r['v'] + (' (PoD)' if r['near'] == 'pod' else ''),
                             '; '.join(x for x in (r['d'], r['note'], r['ev']) if x), r['st']] for r in rs]) + '\n')
    return '\n'.join(parts)


def gen_gone(gone):
    return table(['CoK', 'Insns', 'Role', 'CoK port'],
                 [[k, v.get('Insns', ''), v.get('Role (Curse ledger)', '')[:80], ports(v.get('CoK evidence', ''))] for k, v in gone])


def main():
    if len(sys.argv) > 1 and sys.argv[1] == 'funcs':
        o = []
        for f in glob.glob(sys.argv[2] + '/*.c'):
            o += re.findall(r'^//==== (\S+) size', open(f, encoding='utf-8', errors='replace').read(), re.M)
        json.dump(sorted(set(o)), open(sys.argv[3], 'w'))
        print(len(set(o)), 'functions')
        return
    ap = argparse.ArgumentParser()
    ap.add_argument('mode', choices=['doc'])
    ap.add_argument('--cok', required=True)
    ap.add_argument('--pod', required=True)
    ap.add_argument('--match', required=True)
    ap.add_argument('--skipped', action='store_true')
    ap.add_argument('--dump')
    a = ap.parse_args()
    rows, skipped, gone = build(a)
    if a.skipped:
        for r in skipped:
            print(r['a'], r['n'], r['c'], r['cg'], '|', r['p'], r['pg'], '|', r['prole'][:90], '|', ','.join(r['cited'])[:80])
        return
    doc = ROOT + '/docs/re/dkk-routine-ledger.md'
    if os.path.exists(doc):
        t = open(doc, encoding='utf-8').read()
        for k, v in {'totals': gen_totals(rows), 'rows': gen_rows(rows), 'gone': gen_gone(gone)}.items():
            t = re.sub(r'(<!-- gen:%s -->\n)(?:.*?\n)?(<!-- /gen:%s -->)' % (k, k),
                       lambda mo: mo.group(1) + v.rstrip('\n') + '\n' + mo.group(2), t, flags=re.S)
        t = ''.join(ch if ord(ch) < 128 else {'\u2013': '-', '\u2014': '-', '\u2192': '->', '\u2212': '-', '\u2026': '...',
                                              '\u00d7': 'x', '\u2264': '<=', '\u2265': '>=', '\u2260': '!='}.get(ch, '?') for ch in t)
        open(doc, 'w', encoding='utf-8').write(t)
    if a.dump:
        json.dump({'rows': rows, 'skipped': skipped, 'gone': gone}, open(a.dump, 'w'), indent=0)
    print(gen_totals(rows))


if __name__ == '__main__':
    main()
