#!/usr/bin/env python3
"""SotSB stitched areas by script (docs/automap.md "Stitched areas", s170): the big-map pair over one 16 x 16 map.

Run with ``python3 -I``; inputs are untrusted data. GEOJSON = ``geo.py dump GEO?.DAX --json``, ECL = ``ecl.py --vm sotsb
dis`` of the block (its table bytes are read from the listing's ``db`` lines).

    sotsb_stitch_check.py route GEOJSON ECL MAP CFG x,y,f,lvl,side,bx,by [N [K]]   shortest keys (U step, L / R turn)
                                                                              to N table moves and then K plain steps
                                                                              onto squares not stood on before, with each state
    sotsb_stitch_check.py wrap GEOJSON ECL MAP CFG x,y,f,lvl,side,bx,by        shortest keys to a step across 0 / 99
    sotsb_stitch_check.py cover GEOJSON ECL MAP CFG x,y,f,lvl,side,bx,by [...] [--dump FILE]
                                                                              every state reachable (from each start
                                                                              given): big squares, and those reached
                                                                              from two small squares; --dump writes
                                                                              the big squares, one x,y a line

CFG 80, 82, or the mines' 49, 50 (lvl = $4C05, 0-3: levels 1-4 / 5-8, map 48) and 51 (lvl 0-2: levels 9, 10 and the temple, map 49); f 0-3 (N E S W); side = $4C6B. Steps counted as the scripts' step
vectors do (80 / 82: walls 0, 4, 6, 8; mines 0, 2, 3, 4, 10), the table wall (5; mines 1) moves by the event byte's
table entry. Not modelled: the step guards $4C01 / $4C02 (cleared at the arrival), events, exits. No game data here.
"""
import json, sys, re, collections
mode = sys.argv.pop(1)
dump = None
if '--dump' in sys.argv:
    i = sys.argv.index('--dump'); dump = sys.argv[i+1]; del sys.argv[i:i+2]
geo = json.load(open(sys.argv[1])); ecl = open(sys.argv[2]).read().splitlines(); mid = int(sys.argv[3]); cfg = sys.argv[4]
sq = [b for b in geo if b['id'] == mid][0]['squares']
mem = {}
for l in ecl:
    mm = re.match(r'^([0-9A-F]{4})\s+db ((?:[0-9a-f]{2} ?)+)$', l.strip())
    if mm:
        a = int(mm.group(1), 16)
        for i, b in enumerate(mm.group(2).split()): mem[a+i] = int(b, 16)
CFG = {
 '80': dict(count={0,4,6,8}, table=5, sq=(0x9C2C,0x9C58), T={(0,0):(0x9C84,0x9CAF,None),(0,1):(0x9CDA,0x9D05,(4,1)),(1,0):(0x9D30,0x9D5B,(17,0)),(1,1):(0x9D86,0x9DB1,None)}),
 '82': dict(count={0,4,6,8}, table=5, sq=(0x9BF7,0x9C23), T={(0,0):(0x9C4F,0x9C7A,None),(0,1):(0x9CA5,0x9CD0,None),(1,0):(0x9C4F,0x9C7A,None),(1,1):(0x9CA5,0x9CD0,None)}),
 '50': dict(count={0,2,3,4,10}, table=1, sq=(0x99EF,0x99B2), T={(0,0):(0x9A2C,0x9A68,None),(0,1):(0x9AA4,0x9AE0,None),(1,0):(0x9B1C,0x9B58,None),(1,1):(0x9B94,0x9BD0,None),(2,0):(0x9C0C,0x9C48,None),(2,1):(0x9C84,0x9CC0,None),(3,0):(0x9CFC,0x9D38,None),(3,1):(0x9D74,0x9DB0,None)}),
 '51': dict(count={0,2,3,4,10}, table=1, sq=(0x99EB,0x9A28), T={(0,0):(0x9A65,0x9AA1,None),(0,1):(0x9ADD,0x9B19,None),(1,0):(0x9B55,0x9B91,None),(1,1):(0x9BCD,0x9C09,None)}),
 '49': dict(count={0,2,3,4,10}, table=1, sq=(0x999A,0x995D), T={(0,0):(0x99D7,0x9A13,None),(0,1):(0x9A4F,0x9A8B,None),(1,0):(0x9AC7,0x9B03,None),(1,1):(0x9B3F,0x9B7B,None),(2,0):(0x9BB7,0x9BF3,None),(2,1):(0x9C2F,0x9C6B,None),(3,0):(0x9CA7,0x9CE3,None),(3,1):(0x9D1F,0x9D5B,None)}),
}[cfg]
D = [(0,-1),(1,0),(0,1),(-1,0)]
def step(st):
    x,y,f,lvl,side,bx,by = st
    s = sq[y*16+x]; w = s['walls'][f]; b = s['barrier'][f]; dx,dy = D[f]
    nb = ((bx+dx)%100, (by+dy)%100)
    if w == CFG['table']:
        e = (s['event'] & 63) - 1
        if cfg == '51' and e == 61: return None, 'hole'   # event 62: block 51's hole (NEWECL 64), not a table
        if cfg == '51' and lvl == 2:   # the temple level, block 51 L84EA (after the SUB #1): events 27 / 49 to table
            if e not in (26, 48): return None, 'wall'   # entries 49 / 27; events 2 / 13 / 14 dead ends
            return (mem[CFG['sq'][0]+(49 if e == 26 else 27)], mem[CFG['sq'][1]+(49 if e == 26 else 27)], f, lvl, 0) + nb, 'table'
        dt, st_, lv = CFG['T'][(lvl,side)]
        d, ns = mem[dt+e], mem[st_+e]
        if ns >= 128: return None, 'rubble'
        nl = lv[1] if lv and e == lv[0] else lvl
        return (mem[CFG['sq'][0]+d], mem[CFG['sq'][1]+d], f, nl, ns) + nb, 'table'
    if w in CFG['count'] and (w == 0 or b in (1,2,3)):
        nx, ny = x+dx, y+dy
        if not (0<=nx<16 and 0<=ny<16): return None, 'edge'
        return (nx,ny,f,lvl,side)+nb, 'step'
    return None, 'wall'
start = tuple(map(int, sys.argv[5].split(',')))
if mode == 'cover':   # several start states may be given (entries sharing one big map): searched together
    starts = [tuple(map(int, a.split(','))) for a in sys.argv[5:]]
    seen = set(starts); q = collections.deque(starts); big = collections.defaultdict(set)
    while q:
        st = q.popleft(); big[(st[5], st[6])].add((st[0], st[1]))
        for f in range(4):
            n, k = step(st[:2] + (f,) + st[3:])
            if n is not None:
                n = n[:2] + (0,) + n[3:]
                if n not in seen: seen.add(n); q.append(n)
    two = {k: v for k, v in big.items() if len(v) > 1}
    print('states', len(seen), 'big squares', len(big), 'from two small squares', len(two), sorted(two.items())[:8])
    if dump:   # --dump FILE: one "x,y" line per big square (for a set diff against the Client's cover walk)
        with open(dump, 'w') as out:
            out.writelines(f'{x},{y}\n' for x, y in sorted(big))
    sys.exit(0)
if mode == 'wrap':   # shortest keys to a step across the pair's 0 / 99 wrap (blocks 80 / 82)
    q = collections.deque([(start, '')]); seen = {start}
    while q:
        st, keys = q.popleft()
        for k, ns in (('L', st[:2]+((st[2]+3)%4,)+st[3:]), ('R', st[:2]+((st[2]+1)%4,)+st[3:]), ('U', step(st)[0])):
            if ns is None or ns in seen: continue
            if k == 'U' and (abs(ns[5]-st[5]) == 99 or abs(ns[6]-st[6]) == 99):
                print('keys', keys + 'U', len(keys) + 1, 'from', st, 'to', ns); sys.exit(0)
            seen.add(ns); q.append((ns, keys + k))
    print('no wrap reached'); sys.exit(0)
want = int(sys.argv[6]) if len(sys.argv) > 6 else 2   # table moves wanted
more = int(sys.argv[7]) if len(sys.argv) > 7 else 0   # then plain steps onto new squares
# BFS over (state, tablemoves, new steps after them) for shortest keys
def new_square(keys, ns):   # ns's big square not stood on along keys
    st = start; stood = {st[5:7]}
    for k in keys:
        if k == 'U': st = step(st)[0]; stood.add(st[5:7])
        else: st = st[:2]+(((st[2]+(3 if k=='L' else 1))%4),)+st[3:]
    return ns[5:7] not in stood
q = collections.deque([(start, 0, 0, '')]); seen = {(start,0,0)}
while q:
    st, n, m, keys = q.popleft()
    if n >= want and m >= more:
        print('keys', keys, len(keys)); break
    x,y,f = st[:3]
    for k, ns in (('L', st[:2]+((f+3)%4,)+st[3:]), ('R', st[:2]+((f+1)%4,)+st[3:])):
        if (ns,n,m) not in seen: seen.add((ns,n,m)); q.append((ns,n,m,keys+k))
    ns, kind = step(st)
    if ns is not None:
        nn = n + (kind == 'table')
        nm = m + (n >= want and kind == 'step' and new_square(keys, ns))
        if (ns,nn,nm) not in seen: seen.add((ns,nn,nm)); q.append((ns,nn,nm,keys+'U'))
# replay route printing states
st = start; print(st)
for k in keys:
    if k == 'U': st, kind = step(st); print('U', kind, st)
    else: st = st[:2]+(((st[2]+(3 if k=='L' else 1))%4),)+st[3:]
