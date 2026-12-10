#!/usr/bin/env python3
"""Fill the Curse status column of docs/re/cotab-routine-ledger.md (s149).

  python3 -I tools/scripts/ledger/cotab_status.py [--doc docs/re/cotab-routine-ledger.md] [--list U,P]

Run after cotab_ledger.py (which writes the unit tables without the two columns). It reads every row of the
`<!-- gen:units -->` block, searches the repo for citations of the routine (its entry, or an address inside it)
and writes two columns after "Verdict": **Curse St** (W / P / U, as PoR's routine-ledger.md; `—` for library,
unit heads, inner entries and N partners) and **Curse evidence**. Hand-checked rows come from `cotab_status_hand.py`
(HAND), which overrides the automatic pass. The `gen:status` block gets the counts.

Citation forms: `tpov_XXXX:YYYY` and `root:YYYY` anywhere, and `OVR 0xNNNN` / `GAME.OVR 0xNNNN` in Curse files
(path with "cotab" / "Cotab" / "Curse") or on a line naming Curse. Sources: C# under src/ (code), tests/ (test),
tools/scripts/cotab_*.py (oracle), docs/re/cotab-*.md, survey-cotab.md and docs/plan-done.md (spec). The ledger,
the port audit and the G9 gate notes are left out.

Automatic status (before HAND): reuse rows are W through PoR's port when PoR's row is W; other game rows are W when
code, a test or an oracle cites the entry, P when only an address inside it or only a spec cites it, U otherwise.
"""
import argparse
import collections
import glob
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cotab_status_hand import HAND  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..'))
GAME_VERDICTS = ('reuse', 'reuse + Curse layout', 'small variant', 'variant', 'new port')
SKIP_DOCS = {'cotab-routine-ledger.md', 'cotab-port-audit.md', 'cotab-g9-gate.md'}

RX_TPOV = re.compile(r'tpov_([0-9a-fA-F]{4}):([0-9a-fA-F]{4})')
RX_ROOT = re.compile(r'root:([0-9a-fA-F]{4})\b')
NEGATING = re.compile(r'\[\?\]|not followed|not ported|not yet ported|still PoR|PoR\'s still|unread|not read')
RX_OVR = re.compile(r'(PoR\S*\s+(?:\S+\s+){0,2})?(?:GAME\.)?OVR\s+(?:offset\s+)?0x([0-9A-Fa-f]{3,5})\b')


def parse_units(doc):
    m = re.search(r'<!-- gen:units -->\n(.*?)<!-- /gen:units -->', doc, re.S)
    rows = []
    unit = None
    for ln in m.group(1).split('\n'):
        h = re.match(r'#### (?:Unit (tpov_[0-9a-f]{4})|START segment ([0-9A-F]{4}))', ln)
        if h:
            unit = h.group(1) or 'root'
            continue
        if not ln.startswith('| ') or ln.startswith('| Curse |'):
            continue
        cells = [c.strip() for c in ln.strip().strip('|').split(' | ')]
        rows.append({'unit': unit, 'cells': cells})
    return m, rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--doc', default=os.path.join(REPO, 'docs/re/cotab-routine-ledger.md'))
    ap.add_argument('--list', help='print the rows with these statuses (comma list), no write')
    ap.add_argument('--audit', action='store_true',
                    help='print the automatic W rows to check by hand (no C# member, or a citing line with an open '
                         'marker), no write')
    a = ap.parse_args()
    doc = open(a.doc).read()
    m, rows = parse_units(doc)
    for r in rows:
        c = r['cells'][:10]  # drop old status columns
        r['cells'] = c
        r['name'], r['ovr'], r['por_st'], r['verdict'] = c[0], c[1], c[6], c[8]
        if r['unit'] == 'root':
            r['addr'] = ('root', int(c[0][5:], 16))
        else:
            r['addr'] = (r['unit'], int(c[0].split(':')[1], 16))
            r['ovr_abs'] = int(c[1], 16)
    # ranges: entry to the next row's entry in the same unit
    by_unit = collections.defaultdict(list)
    for r in rows:
        by_unit[r['addr'][0]].append(r)
    starts = {}
    for u, rs in by_unit.items():
        rs.sort(key=lambda r: r['addr'][1])
        starts[u] = [r['addr'][1] for r in rs]
    ovr_rows = sorted((r for r in rows if 'ovr_abs' in r), key=lambda r: r['ovr_abs'])
    ovr_starts = [r['ovr_abs'] for r in ovr_rows]

    import bisect

    def find(u, off):
        if u not in starts:
            return None, False
        i = bisect.bisect_right(starts[u], off) - 1
        if i < 0:
            return None, False
        r = by_unit[u][i]
        return r, r['addr'][1] == off

    def find_ovr(off):
        i = bisect.bisect_right(ovr_starts, off) - 1
        if i < 0:
            return None, False
        r = ovr_rows[i]
        return r, r['ovr_abs'] == off

    cites = collections.defaultdict(lambda: collections.defaultdict(set))  # name -> kind -> {file:line}
    flags = collections.defaultdict(set)  # name -> citing lines that say the port is open

    def scan(path, kind):
        rel = os.path.relpath(path, REPO)
        cotab_file = bool(re.search(r'cotab|Cotab|Curse', rel))
        try:
            lines = open(path, errors='replace').read().split('\n')
        except OSError:
            return
        for i, ln in enumerate(lines, 1):
            hits = []
            for mm in RX_TPOV.finditer(ln):
                hits.append(find('tpov_' + mm.group(1).lower(), int(mm.group(2), 16)))
            for mm in RX_ROOT.finditer(ln):
                hits.append(find('root', int(mm.group(1), 16)))
            if cotab_file or 'Curse' in ln or 'cotab' in ln.lower():
                for mm in RX_OVR.finditer(ln):
                    if mm.group(1):
                        continue  # a PoR offset
                    hits.append(find_ovr(int(mm.group(2), 16)))
            for r, entry in hits:
                if r is None:
                    continue
                cites[r['name']][kind + ('' if entry else ' (inside)')].add('%s:%d' % (rel, i))
                if entry and kind in ('code', 'spec') and NEGATING.search(ln):
                    flags[r['name']].add('%s:%d' % (rel, i))

    for p in glob.glob(os.path.join(REPO, 'src/**/*.cs'), recursive=True):
        scan(p, 'code')
    for p in glob.glob(os.path.join(REPO, 'tests/**/*.cs'), recursive=True):
        scan(p, 'test')
    for p in glob.glob(os.path.join(REPO, 'tools/scripts/cotab_*.py')):
        scan(p, 'oracle')
    for p in (glob.glob(os.path.join(REPO, 'docs/re/cotab-*.md')) +
              [os.path.join(REPO, 'docs/re/survey-cotab.md'), os.path.join(REPO, 'docs/plan-done.md')]):
        if os.path.basename(p) not in SKIP_DOCS:
            scan(p, 'spec')

    def member_at(ref):
        """Type.Member for a C# file:line citation: the first declaration at or after the line, in its type."""
        f, n = ref.rsplit(':', 1)
        n = int(n)
        lines = open(os.path.join(REPO, f), errors='replace').read().split('\n')
        decl = re.compile(r'^\s*(?:(?:public|internal|private|protected|static|sealed|partial|abstract|readonly|'
                          r'file|ref)\s+)*(?:record\s+(?:struct|class)|class|record|struct|enum|interface)\s+(\w+)')
        stack = []  # [type, depth before its body, body entered]
        depth = 0
        for ln in lines[:n - 1]:
            code = re.sub(r'//.*|"(?:[^"\\]|\\.)*"|\'(?:[^\'\\]|\\.)*\'', '', ln)
            t = decl.match(ln)
            if t and not (';' in code and '{' not in code):
                stack.append([t.group(1), depth, False])
            depth += code.count('{') - code.count('}')
            if stack and depth > stack[-1][1]:
                stack[-1][2] = True
            while stack and stack[-1][2] and depth <= stack[-1][1]:
                stack.pop()
        typ = stack[-1][0] if stack else None
        if typ is None:
            for ln in lines[n:]:
                t = decl.match(ln)
                if t:
                    typ = t.group(1)
                    break
        mem = None
        for ln in lines[n - 1:n + 25]:
            s = ln.strip()
            if s.startswith('//') or s.startswith('[') or not s:
                continue
            t = re.match(r'(?:(?:public|private|internal|protected|static|readonly|override|async|sealed|'
                         r'partial|unsafe|const|virtual)\s+)+[\w<>\[\],.?() ]*?\b(\w+)\s*(?:\(|=|\{|;|=>)', s)
            if t:
                mem = t.group(1)
            break
        if typ and mem and mem != typ:
            return typ + '.' + mem
        return typ or os.path.basename(f)

    counts = collections.Counter()
    wkind = collections.Counter()  # W rows: run (an oracle, a test, the golden traces or DOSBox-X), read (cited), reuse
    listing = []
    for r in rows:
        name, v = r['name'], r['verdict']
        c = cites.get(name, {})
        if v not in GAME_VERDICTS:
            st, ev = '—', ''
        elif name in HAND:
            st, ev = HAND[name]
        else:
            code = sorted(c.get('code', ()))
            strong = code or sorted(c.get('test', ())) or sorted(c.get('oracle', ()))
            if strong:
                st = 'W'
                kinds = [k for k in ('oracle', 'test') if c.get(k)]
                ports = []
                for ref in code:
                    p = member_at(ref)
                    if p not in ports:
                        ports.append(p)
                ev = ', '.join(ports[:3]) if ports else ''
                if kinds:
                    ev = (ev + '; ' if ev else '') + ' + '.join(kinds)
            elif v.startswith('reuse') and r['por_st'] == 'W':
                st, ev = 'W', 'PoR port (same code)'
            elif any(k.endswith('(inside)') and not k.startswith('spec') for k in c) or c.get('spec'):
                st = 'P'
                ev = 'cited: ' + ', '.join(sorted(c))
            else:
                st, ev = 'U', 'not cited'
        if v in GAME_VERDICTS:
            counts[(v, st)] += 1
            if st == 'W':
                if ev.startswith('PoR port (same code)'):
                    how = 'reuse'
                elif c.get('oracle') or c.get('test') or re.search(r'oracle|Tests?\b|golden|DOSBox-X', ev):
                    how = 'run'
                else:
                    how = 'read'
                wkind[how] += 1
        r['st'], r['ev'] = st, ev
        if a.audit and v in GAME_VERDICTS and name not in HAND and st == 'W' and not v.startswith('reuse'):
            why = []
            if not c.get('code'):
                why.append('no C# names the entry')
            if flags.get(name):
                why.append('open: ' + ', '.join(sorted(flags[name])[:4]))
            if why:
                listing.append('%s\t%s\t%s\t%s' % (name, v, '; '.join(why), r['cells'][4]))
        if a.list and st in a.list.split(','):
            listing.append('%s\t%s\t%s\t%s\t%s\t%s' % (name, v, st, ev, r['cells'][4], r['cells'][9]))
    if a.list or a.audit:
        print('\n'.join(listing))
        print(len(listing), 'rows', file=sys.stderr)
        return

    # rewrite the block
    block = m.group(1)
    out = []
    it = iter(rows)
    for ln in block.split('\n'):
        if ln.startswith('| Curse |'):
            out.append('| Curse | GAME.OVR | Insns | PoR | Role (PoR ledger) | Grade | PoR St | PoR port (C#) | '
                       'Verdict | Note | Curse St | Curse evidence |')
        elif ln.startswith('|---'):
            out.append('|---' * 12 + '|')
        elif ln.startswith('| ') and not ln.startswith('| Curse |'):
            r = next(it)
            out.append('| ' + ' | '.join(r['cells'] + [r['st'], r['ev']]) + ' |')
        else:
            out.append(ln)
    doc = doc[:m.start(1)] + '\n'.join(out) + doc[m.end(1):]

    tab = ['| Verdict | W | P | U | N | rows |', '|---|---|---|---|---|---|']
    tot = collections.Counter()
    for v in GAME_VERDICTS:
        n = {k: counts[(v, k)] for k in 'WPUN'}
        tot.update(n)
        tab.append('| %s | %d | %d | %d | %d | %d |' % (v, n['W'], n['P'], n['U'], n['N'], sum(n.values())))
    tab.append('| **total** | **%d** | **%d** | **%d** | **%d** | **%d** |' % (
        tot['W'], tot['P'], tot['U'], tot['N'], sum(tot.values())))
    tab.append('')
    tab.append('W by evidence: **%d run** (an oracle, a test, the golden ECL traces or a DOSBox-X check name it), '
               '**%d read** (the C# follows it per its comments, not checked branch by branch), **%d reuse** (PoR\'s '
               'port of the same code).' % (wkind['run'], wkind['read'], wkind['reuse']))
    sm = re.compile(r'(<!-- gen:status -->\n)(?:.*?\n)?(<!-- /gen:status -->)', re.S)
    if sm.search(doc):
        doc = sm.sub(lambda mm: mm.group(1) + '\n'.join(tab) + '\n' + mm.group(2), doc)
    else:
        print('no gen:status block', file=sys.stderr)
    open(a.doc, 'w').write(doc)
    print('\n'.join(tab))


if __name__ == '__main__':
    main()
