# ---- hand-ranked gap lists (exec'd at the end of render.py) ----
GAP_PLAY = [
]
# the W rows still by citation after s64 (each with the reason it is not run), shown under "Still by citation"
GAP_DONE = [
    ('S:46bb', 'runs only in CGA mode; ported as OverlandRecovery.CgaValue and run inside 0x649C\'s CGA cases (geo-format.md "The land recovers"); the engine draws EGA'),
    ('S:5b49', 'runs only in CGA mode (0x5C07\'s CGA mirror); the engine draws EGA'),
    ('S:5bd6', 'runs only in Tandy mode (0x5C07\'s Tandy mirror); the engine draws EGA'),
    ('S:36fe', 'read whole s64 (geo-format.md, START 0x36FE): its own output is DS:49F3 := 3; the five drawing routines it calls are their own rows, run by execution'),
]
GAP_PRES = [
]
G = []
G.append('## Gaps on the title-to-ending path')
G.append('')
G.append('Ranked by how much of play they can change (rules, state, branching), then by size and callers. Each line '
         'is a candidate [play] item: read the routine whole, port every branch, add an oracle check where the '
         '`por_*_oracle.py` pattern fits, then confirm in DOSBox-X.')
G.append('')
G.append('### Play (rules, state, branching)')
G.append('')
G.append('| # | Routine | Role | St | Why it is open |')
G.append('|---|---|---|---|---|')
for i, (k, note) in enumerate(GAP_PLAY, 1):
    G.append('| %d | %s | %s | %s | %s |' % (i, addr(k), role(k), ST[k], note))
if not GAP_PLAY:
    G[-2:] = ['None since s52: every play row is W or N (the W-by-citation rows are listed in the unit tables).']
G.append('')
G.append('### Presentation only (drawing, text, sound, input timing)')
G.append('')
G.append('| # | Routine | Role | St | Why it is open |')
G.append('|---|---|---|---|---|')
for i, (k, note) in enumerate(GAP_PRES, 1):
    G.append('| %d | %s | %s | %s | %s |' % (i, addr(k), role(k), ST[k], note))
if not GAP_PRES:
    G[-2:] = ['None since s63: every presentation row is W or N.']
G.append('')
G.append('### Still by citation (s64)')
G.append('')
G.append('s64 ran the W-by-citation rows under emulation in nine lanes: each has an oracle and a test that compares the '
         'routine\'s own output (state, pixels, strings or port writes); the routines\' facts are in the specs, each '
         'oracle\'s traps in its fixture and its credit in `cite.py`. Earlier reads are in the specs (s52), '
         'the specs that each s60 row\'s reason names, and under "Statuses set by hand". These rows stay W by '
         'citation:')
G.append('')
G.append('| Routine | Role | St | Note |')
G.append('|---|---|---|---|')
for k, note in GAP_DONE:
    G.append('| %s | %s | %s | %s |' % (addr(k), role(k), ST[k], note))
G.append('')
G.append('Not gaps: the N rows (DAX reader START segment 0802, disk numbers, memory release, the code wheel) and the '
         'library segments, which the module format and .NET replace.')
G.append('')
G.append('### Statuses set by hand')
G.append('')
G.append('| Routine | St | Why |')
G.append('|---|---|---|')
for k in sorted((k for k in OV if OV[k].get('status') and k in rows), key=lambda k: (k[0], rows[k]['addr'])):
    G.append('| %s | %s | %s |' % (addr(k), OV[k]['status'], OV[k].get('why', '')))
G.append('')
missing = [k for k in rows if ST[k] in 'PU' and KIND[k] == 'play' and k not in dict(GAP_PLAY)]
print('play gaps not ranked:', [addr(k) for k in missing])
print('pres gaps not ranked:', [addr(k) for k in rows if ST[k] in 'PU' and KIND[k] == 'pres' and k not in dict(GAP_PRES)])
print('ranked but not P / U:', [addr(k) for k, _ in GAP_PLAY + GAP_PRES if ST[k] not in 'PU'])
print('closed but still P / U:', [addr(k) for k, _ in GAP_DONE if ST[k] in 'PU'])
body = open(W + 'ledger_body.md').read()
i = body.index('## ECL opcode handlers')
doc = body[:i] + '\n'.join(G) + '\n' + body[i:]
open(ROOT + 'docs/re/routine-ledger.md', 'w').write(doc)
print('written', len(doc))
