#!/usr/bin/env python3
"""SotSB stitched areas by script (docs/automap.md "Stitched areas", s170): the big-map pair over one 16 x 16 map.

Run with ``python3 -I``; inputs are untrusted data. GEOJSON = ``geo.py dump GEO?.DAX --json``, ECL = ``ecl.py --vm sotsb
dis`` of the block (its table bytes are read from the listing's ``db`` lines).

    sotsb_stitch_check.py route GEOJSON ECL MAP CFG x,y,f,lvl,side,bx,by [N]   shortest keys (U step, L / R turn) to N
                                                                              table moves, with each state
    sotsb_stitch_check.py cover GEOJSON ECL MAP CFG x,y,f,lvl,side,bx,by       every state reachable: big squares, and
                                                                              those reached from two small squares

CFG 80, 82, or the mines' 49, 50 (lvl = $4C05, 0-3: levels 1-4 / 5-8, map 48) and 51 (lvl 0-1: levels 9, 10, map 49); f 0-3 (N E S W); side = $4C6B. Steps counted as the scripts' step
vectors do (80 / 82: walls 0, 4, 6, 8; mines 0, 2, 3, 4, 10), the table wall (5; mines 1) moves by the event byte's
table entry. Not modelled: the step guards $4C01 / $4C02 (cleared at the arrival), events, exits. No game data here.
"""
import json, sys, re, collections
mode = sys.argv.pop(1)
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
if mode == 'cover':
    seen = {start}; q = collections.deque([start]); big = collections.defaultdict(set)
    while q:
        st = q.popleft(); big[(st[5], st[6])].add((st[0], st[1]))
        for f in range(4):
            n, k = step(st[:2] + (f,) + st[3:])
            if n is not None:
                n = n[:2] + (0,) + n[3:]
                if n not in seen: seen.add(n); q.append(n)
    two = {k: v for k, v in big.items() if len(v) > 1}
    print('states', len(seen), 'big squares', len(big), 'from two small squares', len(two), sorted(two.items())[:8])
    sys.exit(0)
want = int(sys.argv[6]) if len(sys.argv) > 6 else 2   # table moves wanted
# BFS over (state, tablemoves) for shortest keys
q = collections.deque([(start, 0, '')]); seen = {(start,0)}
while q:
    st, n, keys = q.popleft()
    if n >= want:
        print('keys', keys, len(keys)); break
    x,y,f = st[:3]
    for k, ns in (('L', st[:2]+((f+3)%4,)+st[3:]), ('R', st[:2]+((f+1)%4,)+st[3:])):
        if (ns,n) not in seen: seen.add((ns,n)); q.append((ns,n,keys+k))
    ns, kind = step(st)
    if ns is not None:
        nn = n + (kind == 'table')
        if (ns,nn) not in seen: seen.add((ns,nn)); q.append((ns,nn,keys+'U'))
# replay route printing states
st = start; print(st)
for k in keys:
    if k == 'U': st, kind = step(st); print('U', kind, st)
    else: st = st[:2]+(((st[2]+(3 if k=='L' else 1))%4),)+st[3:]
