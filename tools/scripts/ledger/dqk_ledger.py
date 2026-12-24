#!/usr/bin/env python3
"""Write the generated parts of docs/re/dqk-routine-ledger.md (Dark Queen of Krynn, DQK.EXE v1.1).

Reads tools/scripts/ledger/dqk_hand: rows.txt (hand-read rows by area), effects.txt (effect handlers by id), then
rows-*.txt and effects-*.txt (later readings: a line replaces that of the same routine or id), screens-*.txt (routines
without a rule), status-*.txt (what our code does: "ADDR or effect ID|W, N, D (drawing, or never reached: nothing to prove) or read (handler read twice, not run)|C# method|evidence"; W wins when two files
differ), data.json (sizes, dispatch tables, measured pairs). "--out FILE" writes a trial copy. The C# column comes from the partner's row in pod-routine-ledger.md or
dkk-routine-ledger.md. Text between <!-- gen:X --> marks is replaced; the rest of the document is kept.
"""
import collections, glob, json, os, re, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
HAND = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'dqk_hand')
DOC = ROOT + '/docs/re/dqk-routine-ledger.md'
D = json.load(open(HAND + '/data.json'))
NAMES = {'P': 'PoD', 'K': 'DKoK'}
HEAD = '| DQK | Bytes | Partner | What / ids | C# (ours or the partner) | Verdict | Difference | St |\n|---|---|---|---|---|---|---|---|\n'


def later(kind):
    return [x.rstrip('\n') for p in sorted(glob.glob(HAND + '/%s-*.txt' % kind)) for x in open(p)]


def ports():
    out = {}
    for path, kind in (('pod-routine-ledger.md', 'P'), ('dkk-routine-ledger.md', 'K')):
        for line in open(ROOT + '/docs/re/' + path):
            m = re.match(r'\| ((?:tpov_\w{4}|root):\w+) \|', line)
            if not m:
                continue
            c = [x.strip() for x in line.strip().strip('|').split('|')]
            text = (c[7] if len(c) > 7 else '') if kind == 'K' else c[-1]
            if kind == 'K' and not text and len(c) > 9:
                text = c[9]
            ids = [i for i in re.findall(r'\b[A-Z][A-Za-z]+(?:\.[A-Za-z]\w+)+|\b(?:Pod|Dkk|Cok|Sotsb|Fight|Effect)[A-Z]\w+', text)
                   if not re.search(r'Tests|\.md|\.json|_', i)]
            out.setdefault((kind, m[1]), ', '.join(dict.fromkeys(ids[:3])))
    return out


def statuses():
    out = {}
    for path in sorted(glob.glob(HAND + '/status-*.txt')):
        for line in open(path):
            m = re.match(r'(?:0x([0-9A-F]{5})|effect (\d+))\|(W|N|D|read)\|([^|]*)\|', line)
            if not m:
                assert line.startswith('#') or not line.strip(), (path, line)
                continue
            key = m[1] or int(m[2])
            if key not in out or m[3] == 'W' or out[key][0] != 'W':
                out[key] = (m[3], m[4].strip())
    return out


PORT = ports()
STATUS = statuses()
used = set()
live = collections.OrderedDict()
count = collections.OrderedDict()
unlocated = 0
seen = set()


def row(area, addr, kind, partner, what, verdict, diff, guessed=False, key=None):
    global unlocated
    st = 'P'
    if verdict == 'platform':
        verdict = 'N'
    if verdict in ('U', 'N'):
        st, verdict = verdict, 'not read' if verdict == 'U' else 'screen'
    name = '%s %s' % (NAMES[kind], partner or 'not located') if kind else 'none'
    proved = STATUS.get(key or addr, ('',))[0] in ('W', 'D')  # our method was compared itself: the partner no longer matters
    if kind and (not partner or guessed) and not proved and verdict in ('same', 'small change', 'changed'):
        verdict += ' `[?]`'
        unlocated += 1
    count.setdefault(area, collections.Counter())[(st, verdict.replace(' `[?]`', ''))] += 1
    port = PORT.get((kind, partner), '') if kind else ''
    key = key or addr
    if key in STATUS:
        used.add(key)
        if st == 'P':
            st = 'W' if STATUS[key][0] == 'W' else 'N' if STATUS[key][0] == 'D' or verdict == 'dead' and STATUS[key][0] == 'N' else 'B'  # dead: nothing to write
        port = STATUS[key][1] or port
    live.setdefault(area, collections.Counter())[st] += 1
    return '| 0x%s | %s | %s | %s | %s | %s | %s | %s |\n' % (
        addr, D['size'].get(addr, ''), name, what, port, verdict, diff, st)


def by_routine(table):
    out = collections.defaultdict(list)
    for i, a in table.items():
        out[a].append(int(i))
    return {a: ', '.join(map(str, sorted(v))) for a, v in out.items()}


def effects():
    hand = {}
    for line in list(open(HAND + '/effects.txt')) + later('effects'):
        m = re.match(r'(\d+) (\S+) ([^|]*)\|(.*)', line)
        if m:
            hand[int(m[1])] = (m[2], m[3].strip(), m[4].strip())
    shared = {}
    for i in sorted(hand):
        shared.setdefault(D['effects'].get(str(i)), i)
    out = HEAD
    for i in range(1, 216):
        a = D['effects'].get(str(i))
        if a is None:
            continue
        pod = D['pod_effects'].get(str(i))
        if i in hand:
            p, verdict, diff = hand[i]
            if p[0] == 'P':
                kind, partner = 'P', p[2:] or (pod[0] if pod else None)
            elif p[0] == 'K':
                kind, partner = 'K', D['dkok_effects'].get(p[1:])
                diff = ('Death Knights\' effect %s. ' % p[1:] + diff).strip()
            else:
                kind, partner = None, None
        elif a == '52DBF':
            kind, partner, verdict, diff = None, None, 'new', 'no handler: a flag other rules test'
            if pod:
                kind, partner = 'P', pod[0]
                verdict = 'same' if pod[1] < 3 else 'U'
        elif a in shared:
            first = shared[a]
            kind, partner, verdict, diff = None, None, hand[first][1], 'the routine of effect %d' % first
        elif pod:
            kind, partner = 'P', pod[0]
            alike = pod[2] <= 8 and pod[2] * 3 <= pod[1]
            verdict = 'same' if alike else 'U'
            diff = '' if alike else 'script comparison only: %d words differ, the partner has %d' % (pod[2], pod[1])
        else:
            kind, partner, verdict, diff = None, None, 'U', ''
        out += row('Effects', a, kind, partner, 'effect %d' % i, verdict, diff, key=i)
    return out


def areas():
    out, area = {}, None
    ids = by_routine(D['spells'])
    eff = by_routine(D['effects'])
    rows = {}
    for line in [x.rstrip('\n') for x in open(HAND + '/rows.txt')] + later('rows'):
        if line.startswith('@'):
            area = line[1:]
            continue
        m = re.match(r'([0-9A-F]{5})\|([^|]*)\|([^|]*)\|(.*)', line)
        if m:
            rows[area, m[1]] = m.groups()
    order = list(dict.fromkeys(k[0] for k in rows))
    for area, a in sorted(rows, key=lambda k: order.index(k[0])):
        a, p, verdict, diff = rows[area, a]
        seen.add(a)
        out.setdefault(area, HEAD)
        kind = p[0] if p[:1] in 'PK' and p else None
        partner = p[2:].strip() or None if kind else None
        what = ''
        if a in ids:
            what = 'spell ' + ids[a]
            if kind == 'P' and not partner and a in D['pod_spells']:
                partner = D['pod_spells'][a][0]
        elif a in eff:
            what = 'also effect ' + eff[a]
        guessed = False
        if partner == '!':
            partner = None
        elif kind and not partner:
            guessed = True
            partner = D['pairs'].get(a, {}).get(kind, [None])[0]
        out[area] += row(area, a, kind, partner, what, verdict.strip(), diff.strip(), guessed)
    return out


gen = {'effects': effects()}
gen.update({'area-' + k.lower(): v for k, v in areas().items()})
cols = ['same', 'small change', 'changed', 'new', 'dead', 'not read', 'screen']
t = '| Area | Rows | ' + ' | '.join(cols) + ' |\n|' + '---|' * (len(cols) + 2) + '\n'
total = collections.Counter()
for area, c in count.items():
    v = collections.Counter()
    for (st, verdict), n in c.items():
        v[verdict] += n
    odd = set(v) - set(cols)
    assert not odd, odd
    total += v
    t += '| %s | %d | %s |\n' % (area, sum(v.values()), ' | '.join(str(v[k]) for k in cols))
t += '| **total** | **%d** | %s |\n' % (sum(total.values()), ' | '.join(str(total[k]) for k in cols))
t += '\n| Area | W | B | P | N |\n|---|---|---|---|---|\n'
for area, c in live.items():
    t += '| %s | %s |\n' % (area, ' | '.join(str(c[k]) for k in 'WBPN'))
t += '| **total** | %s |\n' % ' | '.join(str(sum(c[k] for c in live.values())) for k in 'WBPN')
gen['totals'] = t + '\n%d of them have a partner that was not located or only paired by script, and no proof of ours (verdict with `[?]`). A routine with several effect ids has a row for each.\n' % unlocated
screens = dict(m.groups() for m in (re.match(r'([0-9A-F]{5})\|(.*)', x) for x in later('screens')) if m)
left = {u: [a for a in v if a not in seen and a not in screens] for u, v in sorted(D['norow'].items())}
gen['norow'] = 'Not read:\n\n' + ''.join('- %s (%d): %s\n' % (u, len(v), ' '.join(v)) for u, v in left.items() if v)
gen['norow'] += '\nRead, no rule in them:\n\n' + ''.join('- 0x%s: %s\n' % x for x in screens.items())
doc = open(DOC).read()
for k, v in gen.items():
    doc, n = re.subn(r'(<!-- gen:%s -->\n).*?(<!-- /gen:%s -->)' % (k, k), lambda m: m[1] + v + m[2], doc, flags=re.S)
    if not n:
        print('no mark for', k)
open(sys.argv[2] if sys.argv[1:2] == ['--out'] else DOC, 'w').write(doc)
print(gen['totals'])
print('status lines without a row:', ' '.join(map(str, sorted(set(STATUS) - used, key=str))) or 'none')
