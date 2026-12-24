#!/usr/bin/env python3
"""Write docs/re/gtsf-routine-ledger.md: every routine of Gateway to the Savage Frontier v1.2 against Curse of the Azure Bonds v1.3.

Reads tools/scripts/ledger/gtsf_hand: pairs.txt (routine, size, Curse partner, likeness), ids.txt (effect and spell ids from the
program's own tables), units.txt (a line per overlay unit) and rows.txt (hand-read rows; they win over everything else). Role and C# of a
paired routine come from its partner's row in cotab-routine-ledger.md. "--out FILE" writes a trial copy.
"""
import collections, os, re, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
HAND = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'gtsf_hand')
SAME = 0.95    # as good as equal once addresses are renamed
PAIRED = 0.25  # below this the likeness says nothing


def lines(name):
    return [x.rstrip('\n').split('|') for x in open(os.path.join(HAND, name)) if x.strip() and not x.startswith('#')]


curse = {}
for x in open(ROOT + '/docs/re/cotab-routine-ledger.md'):
    m = re.match(r'\| ((?:tpov_\w{4}|root):\w+) \|', x)
    if m:
        c = [y.strip() for y in x.strip().strip('|').split('|')]
        if len(c) >= 12:
            curse.setdefault(m[1], c)
ids = {a: ', '.join(t for t in ('effect ' + e.replace(' ', ', ') if e else '', 'spell ' + s.replace(' ', ', ') if s else '') if t)
       for a, e, s in lines('ids.txt')}
units = {a: (what, note, st) for a, what, note, st in lines('units.txt')}
hand = {r[0]: r[1:] for r in lines('rows.txt')}
assert all(len(r) == 4 for r in hand.values()), [k for k, r in hand.items() if len(r) != 4]
rows, count, used = collections.OrderedDict(), collections.Counter(), set()
for addr, size, partner, like in lines('pairs.txt'):
    unit = addr.split(':')[0]
    what, note, default = units.get(unit, ('drawing, files, input, sound', '', 'N'))
    paired = bool(partner) and float(like) >= PAIRED
    row = curse.get(partner) if paired else None
    role, port, extra = (row[4], row[7]) + ('',) if row else ('', '', '')
    role = re.sub(r'see `([^`]+)`\s*', r'\1: ', role)
    st = 'W' if row and row[-2] == 'W' else 'N' if paired else default
    if addr in hand:
        st, role, port2, extra = hand[addr]
        port = port2 or port
        used.add(addr)
    if addr in ids:
        role = ids[addr] + ('; ' + role if role and not role.startswith(('effect handler', 'spell')) else '')
    if not paired:
        partner = like = ''
        role = role or what
    verdict = 'same' if paired and float(like) >= SAME else 'read' if paired else 'alone'
    if st == 'N':
        port = ''
    count[unit, st] += 1
    count['', st] += 1
    count['', verdict] += 1
    rows.setdefault(unit, []).append('| %s | %s | %s | %s | %s | %s | %s | %s | %s |\n' % (
        addr, size, partner, like, role[:110], port[:90], verdict, extra, st))
assert not set(hand) - used, sorted(set(hand) - used)
n = sum(count['', s] for s in 'WN')
t = '''# Gateway to the Savage Frontier routine ledger (GAME.EXE and GAME.OVR v1.2)

Every routine of the program against Curse of the Azure Bonds v1.3, whose program it grew from. Written by
`tools/scripts/ledger/gtsf_ledger.py` from `gtsf_hand/`; edit those files, not this one. Addresses are `unit:offset` of the Ghidra project
`gtsf12`, the partner's of `cotab13`.

- **Like**: how much of the code is equal once addresses are renamed (0 to 1).
- **Verdict**: *same* (likeness %.2f or more: compared by script), *read* (read side by side; what differs is in the unit's note),
  *alone* (no partner by likeness: new, or too short to pair; a row without a line in `rows.txt` has its unit's role).
- **Role** and **C#** are the partner's, from `cotab-routine-ledger.md`, unless the row was written by hand.
- **St**: W = a rule our code has: the partner's method, or a Gateway branch of it; N = no rule (drawing, files, input, sound, library,
  debug). W rests on Curse's proof and this reading. Where a Gateway test or a check in the running game covers it is in `gtsf-g9-gate.md`.

%d routines: %d W, %d N; %d same, %d read, %d alone.

| Unit | What | W | N | Note |
|---|---|---|---|---|
''' % (SAME, n, count['', 'W'], count['', 'N'], count['', 'same'], count['', 'read'], count['', 'alone'])
for u in rows:
    what, note, _ = units.get(u, ('drawing, files, input, sound', '', 'N'))
    t += '| %s | %s | %d | %d | %s |\n' % (u, what, count[u, 'W'], count[u, 'N'], '`%s`' % note if note else '')
for u in rows:
    t += '\n## %s\n\n| Gateway | Instr. | Curse | Like | Role | C# | Verdict | Difference or evidence | St |\n|---|---|---|---|---|---|---|---|---|\n' % u
    t += ''.join(rows[u])
open(sys.argv[2] if sys.argv[1:2] == ['--out'] else ROOT + '/docs/re/gtsf-routine-ledger.md', 'w').write(t)
print(n, 'routines', dict((k[1], v) for k, v in count.items() if not k[0]))
