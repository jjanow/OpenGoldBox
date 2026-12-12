#!/usr/bin/env python3
"""Curse ECL5 block 53 (the caverns) by script: does a part lay out one big map? (docs/automap.md "Curse's stitched
areas", s171.)

Run with ``python3 -I``; inputs are untrusted data. GEOJSON = ``geo.py dump GEO5.DAX --json``, ECL = ``ecl.py --vm cotab
dis GAMEDIR ECL5 53`` (its table bytes are read from the listing's ``db`` lines).

    cotab_block53_check.py cover GEOJSON ECL PART x,y,f,lvl,bx,by   every state reachable from the start: big squares
                                                                    (per level and over all levels) held by two squares
    cotab_block53_check.py walk  GEOJSON ECL PART x,y,f,lvl,bx,by KEYS   replay keys (U step, L / R turn), each state
    cotab_block53_check.py route GEOJSON ECL PART x,y,f,lvl,bx,by x,y,lvl   the fewest keys to that square and level
    --no-dest0 (either mode): the doors to destination 0 are left out

PART 0-2 ($4C08), lvl = $4C07, f 0-3 (N E S W), bx, by = the pair $4C04 / $4C03. Modelled from the listing: vector 0
(`L820D`): a wall ahead of 9 or 14 and up is a door; the square's event (AND 63) indexes the part's and level's three
tables (first, second, and the third compared with $4C03: equal keeps the first); walls 9 and 14 are stairs (`L831A`:
the destination by facing from $9531, $4C02 = 1, the pair, $4C05 and the level from the part's stair tables, going up
when $4C05 = $4C03; up from level 0 leaves); a destination below 64 is a square ($9537 / $956F), 64-127 a level change
(`L8589`), 128 and up a false door (no move), 0 left as the script gives it (square 0,0's table entry). The step: wall
0 or a barrier of 1-3 moves (the program's face test; 2 / 3 are doors with a menu, taken as opened). Vector 1
(`L86B2`): unless $4C02 = 1, a changed square counts one square by facing. Events, encounters and exits not modelled.
No game data here.
"""
import collections
import json
import re
import sys

mode = sys.argv.pop(1)
no_dest0 = '--no-dest0' in sys.argv   # leave out the doors to destination 0 (s170's offline walk did)
if no_dest0:
    sys.argv.remove('--no-dest0')
geo = json.load(open(sys.argv[1]))
ecl = open(sys.argv[2]).read().splitlines()
part = int(sys.argv[3])
sq = [b for b in geo if b['id'] == 53][0]['squares']
mem = {}
for line in ecl:
    mm = re.match(r'^([0-9A-F]{4})\s+db ((?:[0-9a-f]{2} ?)+)$', line.strip())
    if mm:
        a = int(mm.group(1), 16)
        for i, b in enumerate(mm.group(2).split()):
            mem[a + i] = int(b, 16)
# (part, level) -> first, second, third table (L824A, L85D6, L8644)
DOORS = {(0, 0): (0x95A7, 0x95DF, 0x9617), (0, 1): (0x964F, 0x9687, 0x96BF), (0, 2): (0x96F7, 0x972F, 0x9767),
         (1, 0): (0x979F, 0x97D7, 0x980F), (1, 1): (0x9847, 0x987F, 0x98B7),
         (2, 0): (0x98EF, 0x9927, 0x995F), (2, 1): (0x9997, 0x99CF, 0x9A07)}
# stairs (L831A): down: $4C05, $4C04, the level step; up: $4C03, $4C04, $4C05, the level step
DOWN = {0: (0x950B, 0x951D, 0x952E), 1: (0x9513, 0x9523, 0x952E), 2: (0x9519, 0x9527, 0x952E)}
UP = {0: (0x9508, 0x9520, 0x950E, 0x952B), 1: (0x9511, 0x9525, 0x9515, 0x952B), 2: (0x9517, 0x9529, 0x951B, 0x952B)}
D = [(0, -1), (1, 0), (0, 1), (-1, 0)]


def b(a):
    return mem[a]


def step(st):
    """One Up: (new state, kind) or (None, why). st = (x, y, f, lvl, bx, by, s5) with s5 = $4C05."""
    x, y, f, lvl, bx, by, s5 = st
    s = sq[y * 16 + x]
    w = s['walls'][f]
    if w >= 14 or w == 9:
        e = s['event'] & 63
        t1, t2, t3 = DOORS[(part, lvl)]
        dest, alt = b(t1 + e), b(t2 + e)
        skip = False
        if w in (9, 14):   # stairs
            alt = 255
            dest = b(0x9531 + f)
            skip = True
            if s5 == by:   # up
                if lvl == 0:
                    return None, 'leave'
                c3, c4, c5, ce = UP[part]
                by, bx, s5 = b(c3 + lvl), b(c4 + lvl), b(c5 + lvl)
                lvl -= b(ce + lvl)
            else:
                c5, c4, ce = DOWN[part]
                s5, bx = b(c5 + lvl), b(c4 + lvl)
                by = s5
                lvl += b(ce + lvl)
        if alt != 255 and b(t3 + e) != by:
            dest = alt
        if dest >= 128:
            return None, 'false door'
        if 64 <= dest:
            if dest <= 100:
                lvl += 100 - dest
                dest = b(0x9536 + lvl)
            else:
                lvl -= dest - 100
                dest = b(0x9535 + lvl)
        if (part, lvl) not in DOORS:
            return None, 'level %d' % lvl
        if dest == 0 and no_dest0:
            return None, 'destination 0'
        nx, ny = b(0x9537 + dest), b(0x956F + dest)
        if not skip and (nx, ny) != (x, y):
            dx, dy = D[f]
            bx, by = bx + dx, by + dy
        return (nx, ny, f, lvl, bx, by, s5), 'stairs' if skip else 'door %d' % dest
    if w == 0 or s['barrier'][f] in (1, 2, 3):
        dx, dy = D[f]
        nx, ny = x + dx, y + dy
        if not (0 <= nx < 16 and 0 <= ny < 16):
            return None, 'edge'
        return (nx, ny, f, lvl, bx + dx, by + dy, s5), 'step'
    return None, 'wall'


start = tuple(map(int, sys.argv[4].split(',')))
start = start + (start[5],) if len(start) == 6 else start   # $4C05 = $4C03 at the entry
if mode == 'walk':
    st = start
    print(st)
    for k in sys.argv[5]:
        if k == 'U':
            n, kind = step(st)
            st = n or st
            print('U', kind, st)
        else:
            st = st[:2] + ((st[2] + (3 if k == 'L' else 1)) % 4,) + st[3:]
    sys.exit(0)
if mode == 'route':
    goal = tuple(map(int, sys.argv[5].split(',')))
    prev = {start: None}
    q = collections.deque([start])
    while q:
        st = q.popleft()
        if (st[0], st[1], st[3]) == goal:
            keys = []
            while prev[st] is not None:
                st, k = prev[st]
                keys.append(k)
            print(''.join(reversed(keys)))
            break
        for k in 'ULR':
            if k == 'U':
                n, _ = step(st)
            else:
                n = st[:2] + ((st[2] + (3 if k == 'L' else 1)) % 4,) + st[3:]
            if n is not None and n not in prev and len(prev) < 400000:
                prev[n] = (st, k)
                q.append(n)
    else:
        print('not reached')
    sys.exit(0)
seen = {start}
q = collections.deque([start])
lv = collections.defaultdict(set)
allv = collections.defaultdict(set)
while q:
    st = q.popleft()
    if len(seen) > 200000:
        print('stopped at 200000 states (unbounded)')
        break
    lv[(st[3], st[4], st[5])].add((st[0], st[1]))
    allv[(st[4], st[5])].add((st[0], st[1], st[3]))
    for f in range(4):
        n, _ = step(st[:2] + (f,) + st[3:])
        if n is not None:
            n = n[:2] + (0,) + n[3:]
            if n not in seen:
                seen.add(n)
                q.append(n)
two = sorted((k, sorted(v)) for k, v in lv.items() if len(v) > 1)
levels = sorted({k[0] for k in lv})
print('states', len(seen), 'levels', levels, 'big squares per level',
      [sum(1 for k in lv if k[0] == L) for L in levels])
print('per level, big squares under two squares:', len(two), two[:8])
xs = [k[1] for k in lv]
ys = [k[2] for k in lv]
print('pair range x', min(xs), max(xs), 'y', min(ys), max(ys))
print('over all levels, big squares under two squares:', sum(1 for v in allv.values() if len(v) > 1))
