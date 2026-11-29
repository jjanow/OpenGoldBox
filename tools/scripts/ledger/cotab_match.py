#!/usr/bin/env python3
"""Pair every Curse of the Azure Bonds v1.3 routine with its Pool of Radiance v1.3 counterpart (s83).

Inputs (none of them go into the repo):
  --por / --cotab      retrore export folders (image.bin + map.json): ~/snap/ghidra/common/{por13/por13,cotab13/cotab13}.export
  --por-decomp / --cotab-decomp   `retrore batch` decomp dumps (one decomp row per Ghidra function)
  --compare            `retrore compare por13 cotab13` pages (JSON), any number
Output: --out JSON with every routine of both programs, its features and the pairing (read by cotab_ledger.py).

Run with a Python that has capstone (the ledger venv): `python -I tools/scripts/ledger/cotab_match.py ...`.

Signals, strongest first:
  1. exact body: the instruction skeleton (mnemonics, operand shapes, jump structure) and every constant equal, far /
     near call targets and segment fixups masked; unique on both sides.
  2. retrore compare's same_body / changed_candidate matches.
  3. skeleton equal up to constants (unique on both sides), with at least 12 instructions.
  4. call-graph propagation: the ordered callee lists of a matched pair are aligned, and aligned unmatched callees
     whose bodies are similar are paired; unique unmatched callers likewise.
  5. order inside an overlay unit: between two matched routines of the same PoR unit / Curse unit, the unmatched
     routines are aligned in order (Turbo Pascal keeps a unit's routine order across revisions).
  6. global similarity: instruction n-gram overlap + sequence ratio + shared string constants, mutual best.
Each pair keeps the signal and a score; grading (SAME / CHANGED) is done here as well, after the data map is built.
"""
import argparse
import collections
import difflib
import json
import re
import sys

try:
    import capstone
except ImportError:  # cotab_ledger.py imports the helpers only
    capstone = None

DS_PARA = {'por': 0x0C7C, 'cotab': 0x0ABE}
HEX = re.compile(r'0x[0-9a-f]+|\b\d+\b')


def is_code(m, lin, tag):
    """Inside an overlay unit, or in root below the data segment (Ghidra also made a few functions out of data)."""
    for u in m['units']:
        if u['linear'] <= lin < u['linear'] + u['size']:
            return u['name'] != 'root' or lin < DS_PARA[tag] * 16
    return False


# Pairs settled by hand from earlier sessions' reading (PoR ledger address, Curse seg:off, source).
OVERRIDES = [
    ('0x1EAD2', 'tpov_00a1:22a0', 'character load: Curse LoadChar (docs/re/cotab-por-import.md, cotab13 README)'),
]

# Curse entries no call reaches (START linear offsets), with the evidence.
CURSE_ENTRIES = [
    (0x7CBD, 'sound timer interrupt: the timer install root:7c4f (PoR START 0x9E5C) sets the vector to 0699:132D, '
             'as PoR sets 08AE:13EA = START 0x9ECA; the first 32 bytes match PoR\'s up to data offsets'),
]


def load_prog(tag, export, decomp):
    m = json.load(open(export + '/map.json'))
    img = open(export + '/image.bin', 'rb').read()
    units = m['units']
    stubs = set()
    for s in m['stubs']:
        stubs.add(s['address']['linear'])
    stub_paras = set(s['address']['linear'] & ~0xF for s in m['stubs'])
    calls = {c['linear']: c['target']['linear'] for c in m['calls']}
    relocs = set(m['relocations'])
    funcs = {}
    rows = json.load(open(decomp))['results']
    for r in rows:
        res = r.get('result')
        if not res:
            seg, off = r['address'].split(':')
            lin = int(seg, 16) * 16 + int(off, 16)
            res = {'address': r['address'], 'linear': lin, 'name': '', 'decompilation': '', 'failed': True}
        lin = res['linear']
        if lin in stubs or not is_code(m, lin, tag):
            continue
        funcs[lin] = {'linear': lin, 'addr': res['address'], 'name': res.get('name', ''),
                      'decomp': res.get('decompilation', ''), 'decomp_failed': bool(res.get('failed'))}
    return {'tag': tag, 'map': m, 'img': img, 'units': units, 'stubs': stubs, 'stub_paras': stub_paras,
            'calls': calls, 'relocs': relocs, 'funcs': funcs}


def ledger_rows(path, por_map):
    """The PoR ledger's per-routine rows ("Ledger by program unit" tables): list of (linear, cells, heading)."""
    units = [u for u in por_map['units'] if u.get('source') == 'GAME.OVR']
    txt = open(path).read()
    sec = txt[txt.index('## Ledger by program unit'):]
    rows, head = [], ''
    for ln in sec.splitlines():
        if ln.startswith('#### '):
            head = ln[5:]
            continue
        mo = re.match(r'\| (START )?0x([0-9A-F]+) \|', ln)
        if not mo:
            continue
        v = int(mo.group(2), 16)
        lin = None
        if mo.group(1):
            lin = v
        else:
            for u in units:
                if u['file_offset'] <= v < u['file_offset'] + u['size']:
                    lin = u['linear'] + v - u['file_offset']
        cells = [c.strip() for c in ln.strip().strip('|').split('|')]
        rows.append((lin, cells, head))
    return rows


def add_func(prog, lin, name):
    if lin in prog['funcs'] or lin in prog['stubs'] or not is_code(prog['map'], lin, prog['tag']):
        return False
    prog['funcs'][lin] = {'linear': lin, 'addr': '%04x:%04x' % (lin >> 4, lin & 15), 'name': name, 'decomp': '',
                          'decomp_failed': False, 'added': name}
    return True


def analyse_all(prog, md):
    prog['entered'] = set()
    fe = set(prog['funcs'])
    for f in prog['funcs'].values():
        features(prog, f, md, fe)
        f['dnorm'] = decomp_norm(f['decomp'])


def covered(prog):
    cov = bytearray(len(prog['img']))
    for f in prog['funcs'].values():
        for a, n in f['spans']:
            cov[a:a + n] = b'\x01' * n
    return cov


def prologue_sweep(prog):
    """Routine prologues (55 89 E5 / 55 8B EC) that no routine's decoded instructions cover."""
    cov = covered(prog)
    img = prog['img']
    found = []
    for u in prog['units']:
        lo, hi = u['linear'], u['linear'] + u['size']
        for pat in (b'\x55\x89\xe5', b'\x55\x8b\xec'):
            i = img.find(pat, lo, hi)
            while i >= 0:
                if not cov[i] and (i & ~0xF) not in prog['stub_paras']:
                    found.append(i)
                i = img.find(pat, i + 1, hi)
    return sorted(set(found))


def unit_of(prog, lin):
    best = None
    for u in prog['units']:
        if u['linear'] <= lin < u['linear'] + u['size']:
            best = u
    return best


def root_segments(prog):
    """Segment bases inside root: from relocated words (segment values) and far-call targets."""
    root = [u for u in prog['units'] if u['name'] == 'root'][0]
    segs = {0}
    img = prog['img']
    for r in prog['relocs']:
        if r + 2 <= len(img) and r < root['size']:
            v = img[r] | img[r + 1] << 8
            if v * 16 < root['size']:
                segs.add(v)
    return sorted(segs)


def seg_base(prog, lin):
    u = unit_of(prog, lin)
    if u and u['name'] != 'root':
        return u['linear'], u
    base = 0
    for s in prog['rootsegs']:
        if s * 16 <= lin:
            base = s * 16
    return base, u


def pstring(img, at):
    if at <= 0 or at >= len(img):
        return None
    n = img[at]
    if n < 3 or at + 1 + n > len(img):
        return None
    s = img[at + 1:at + 1 + n]
    if all(32 <= c < 127 for c in s) and sum(c >= 65 for c in s) >= 2:
        return s.decode('ascii')
    return None


MEMRE = re.compile(r'(?:\b([cdes]s):)?\[([^\]]*)\]')


def norm_insn(ins, prog, reloc_hit):
    """Return (skeleton token, [(kind, value, extra)]) for one non-branch instruction.

    Kinds: mem = absolute DS address; arr = DS-default [reg+disp] with disp >= 0x100 (a global array base);
    field = a displacement off a pointer (segment override, or a small displacement); local = [bp+disp];
    imm = immediate; seg = a word with a segment fixup (ignored)."""
    op = ins.op_str
    nums = []

    def mem_sub(mo):
        sego, inner = mo.group(1), mo.group(2)
        regs = re.findall(r'\b(bx|bp|si|di)\b', inner)
        disp = re.findall(r'0x[0-9a-f]+|\b\d+\b', inner)
        if disp:
            v = int(disp[-1], 0)
            if '- ' + disp[-1] in inner:
                v = -v
            if not regs:
                k = 'mem' if sego in (None, 'ds') else 'field'
            elif 'bp' in regs:
                k = 'local'
            elif sego in (None, 'ds') and abs(v) >= 0x100:
                k = 'arr'
            else:
                k = 'field'
            nums.append([k, v & 0xFFFF, None])
        return (sego + ':' if sego else '') + '[' + ','.join(regs) + ('+#' if disp else '') + ']'
    op2 = MEMRE.sub(mem_sub, op)

    def imm_sub(mo):
        nums.append(['imm', int(mo.group(0), 0) & 0xFFFF, None])
        return '#'
    op2 = re.sub(r'(?<![\w#])(0x[0-9a-f]+|\d+)\b', imm_sub, op2)
    if reloc_hit:
        for nn in nums:
            if nn[0] == 'imm':
                nn[0] = 'seg'
    return ins.mnemonic + ' ' + op2, nums


BRANCH = {'jmp', 'je', 'jne', 'jb', 'jae', 'jbe', 'ja', 'jl', 'jge', 'jle', 'jg', 'js', 'jns', 'jo', 'jno', 'jp',
          'jnp', 'jcxz', 'loop', 'loope', 'loopne'}


def disasm_func(prog, entry, md, fentries):
    img = prog['img']
    base, u = seg_base(prog, entry)
    ulo = u['linear'] if u else 0
    uhi = (u['linear'] + u['size']) if u else len(img)
    seen = {}
    work = [entry]
    n = 0
    while work and n < 30000:
        pc = work.pop()
        while ulo <= pc < uhi and pc not in seen:
            if pc != entry and pc in fentries:
                prog.setdefault('entered', set()).add(pc)
                break  # ran into another routine (fall-through / tail jump)
            if (pc & ~0xF) in prog['stub_paras'] and u and u['name'] == 'root':
                break
            try:
                ins = next(md.disasm(img[pc:pc + 8], pc - base))
            except StopIteration:
                break
            seen[pc] = ins
            n += 1
            mn = ins.mnemonic
            nxt = pc + ins.size
            if mn in BRANCH:
                if ins.operands and ins.operands[0].type == capstone.x86.X86_OP_IMM:
                    work.append(base + ins.operands[0].imm)
                if mn == 'jmp':
                    break
            elif mn in ('ret', 'retf', 'iret', 'hlt') or (mn == 'int' and ins.op_str == '0x20'):
                break
            elif mn == 'jmp' or (mn == 'ljmp'):
                break
            pc = nxt
    return base, u, [seen[k] for k in sorted(seen)]


def features(prog, f, md, fentries):
    base, u, insns = disasm_func(prog, f['linear'], md, fentries)
    img = prog['img']
    addr_index = {base + i.address: k for k, i in enumerate(insns)}
    skel = []
    nums = []
    callees = []
    strings = []
    dsbase = DS_PARA[prog['tag']] * 16
    prev = []
    for k, ins in enumerate(insns):
        lin = base + ins.address
        mn = ins.mnemonic
        reloc_hit = any(lin + j in prog['relocs'] for j in range(ins.size))
        if mn in BRANCH:
            tgt = None
            if ins.operands and ins.operands[0].type == capstone.x86.X86_OP_IMM:
                tl = base + ins.operands[0].imm
                if tl in addr_index:
                    tgt = '@%d' % (addr_index[tl] - k)
                elif tl in fentries:
                    callees.append(tl)
                    tgt = 'F'
                else:
                    tgt = '?'
            else:
                tgt = 'ind'
            skel.append(mn + ' ' + (tgt or ''))
            nums.append([])
        elif mn == 'call' or mn == 'lcall':
            tl = None
            if lin in prog['calls']:
                tl = prog['calls'][lin]
            elif mn == 'call' and ins.operands and ins.operands[0].type == capstone.x86.X86_OP_IMM:
                tl = base + ins.operands[0].imm
            elif mn == 'lcall' and len(ins.operands) == 2:
                tl = ins.operands[0].imm * 16 + ins.operands[1].imm
            if tl is not None:
                callees.append(tl)
                skel.append('call F')
                nums.append([])
            else:
                t, nn = norm_insn(ins, prog, reloc_hit)
                skel.append(t)
                nums.append(nn)
        else:
            t, nn = norm_insn(ins, prog, reloc_hit)
            skel.append(t)
            nums.append(nn)
            if mn == 'push' and ins.op_str in ('cs', 'ds') and prev:
                for back in (1, 2):
                    if len(prev) < back:
                        break
                    p = prev[-back]
                    if p.mnemonic == 'mov' and p.operands and len(p.operands) == 2 and \
                            p.operands[1].type == capstone.x86.X86_OP_IMM:
                        at = (base if ins.op_str == 'cs' else dsbase) + (p.operands[1].imm & 0xFFFF)
                        s = pstring(img, at)
                        for nn in nums[k - back]:
                            if nn[0] == 'imm':
                                nn[0] = ins.op_str
                                nn[2] = s if s is not None else img[at:at + 1 + img[at]].hex()
                        if s:
                            strings.append(s)
                        break
        prev.append(ins)
    end = (base + insns[-1].address + insns[-1].size) if insns else f['linear']
    f.update({'unit': u['name'] if u else '?', 'unit_linear': u['linear'] if u else 0,
              'insns': len(insns), 'skel': skel, 'nums': nums, 'callees': callees, 'strings': strings,
              'end': end, 'bytes': sum(i.size for i in insns),
              'spans': [(base + i.address, i.size) for i in insns]})


def decomp_norm(text):
    t = re.sub(r'/\*.*?\*/', '', text, flags=re.S)
    t = re.sub(r'\b(FUN|tpov|DAT|LAB|PTR|s|u|switchD|caseD)_[0-9A-Za-z_]+', 'N', t)
    t = re.sub(r'\b(local|param|in|unaff|extraout|auStack|uStack|iStack|cStack|lStack|pvStack|puStack|bStack)_?\w*', 'V', t)
    t = re.sub(r'\b[a-z]{1,3}Var\d+\b', 'V', t)
    t = re.sub(r'0x[0-9a-fA-F]+|\b\d+\b', '#', t)
    return [ln.strip() for ln in t.splitlines() if ln.strip()]


def ngrams(skel, n=3):
    ops = [s.split(' ')[0] for s in skel]
    return set(tuple(ops[i:i + n]) for i in range(max(0, len(ops) - n + 1)))


def ops_only(skel):
    return [s.split(' @')[0] for s in skel]


def sim(a, b):
    """Similarity of two routines' bodies (0..1)."""
    sa, sb = a['skel'], b['skel']
    if not sa or not sb:
        return 0.0
    la, lb = len(sa), len(sb)
    if min(la, lb) / max(la, lb) < 0.25:
        return min(la, lb) / max(la, lb)
    sm = difflib.SequenceMatcher(None, ops_only(sa), ops_only(sb), autojunk=False)
    r = sm.ratio()
    if a['strings'] and b['strings']:
        sa_, sb_ = set(a['strings']), set(b['strings'])
        j = len(sa_ & sb_) / len(sa_ | sb_)
        r = 0.8 * r + 0.2 * j
    return r


class Matcher:
    def __init__(self, P, C):
        self.P, self.C = P, C
        self.p2c, self.c2p = {}, {}
        self.how = {}

    def add(self, p, c, how, score):
        if p in self.p2c or c in self.c2p:
            return False
        self.p2c[p] = c
        self.c2p[c] = p
        self.how[p] = (how, round(score, 3))
        return True

    def unique_hash(self, keyf, how, minlen=0):
        hp, hc = collections.defaultdict(list), collections.defaultdict(list)
        for p, f in self.P['funcs'].items():
            if p not in self.p2c and f['insns'] >= minlen:
                hp[keyf(f)].append(p)
        for c, f in self.C['funcs'].items():
            if c not in self.c2p and f['insns'] >= minlen:
                hc[keyf(f)].append(c)
        n = 0
        for k, ps in hp.items():
            cs = hc.get(k)
            if cs and len(ps) == 1 and len(cs) == 1:
                n += self.add(ps[0], cs[0], how, 1.0)
        return n

    def neighbour_match(self, minscore):
        """Align the ordered callee lists of each matched pair."""
        n = 0
        Pf, Cf = self.P['funcs'], self.C['funcs']
        for p, c in list(self.p2c.items()):
            pc = [x for x in dict.fromkeys(Pf[p]['callees']) if x in Pf]
            cc = [x for x in dict.fromkeys(Cf[c]['callees']) if x in Cf]
            if not pc or not cc:
                continue
            ta = [('M%x' % self.p2c[x]) if x in self.p2c else 'U' for x in pc]
            tb = [('M%x' % x) if x in self.c2p else 'U' for x in cc]
            sm = difflib.SequenceMatcher(None, ta, tb, autojunk=False)
            for tag, i1, i2, j1, j2 in sm.get_opcodes():
                if tag in ('equal', 'replace'):
                    for i, j in zip(range(i1, i2), range(j1, j2)):
                        a, b = pc[i], cc[j]
                        if a in self.p2c or b in self.c2p:
                            continue
                        s = sim(Pf[a], Cf[b])
                        if s >= minscore:
                            n += self.add(a, b, 'callee of matched pair', s)
        # unique unmatched caller on both sides
        pcallers, ccallers = collections.defaultdict(set), collections.defaultdict(set)
        for p, f in Pf.items():
            for x in f['callees']:
                pcallers[x].add(p)
        for c, f in Cf.items():
            for x in f['callees']:
                ccallers[x].add(c)
        for p, c in list(self.p2c.items()):
            up = [x for x in pcallers[p] if x not in self.p2c and x in Pf]
            uc = [x for x in ccallers[c] if x not in self.c2p and x in Cf]
            if len(up) == 1 and len(uc) == 1:
                s = sim(Pf[up[0]], Cf[uc[0]])
                if s >= minscore:
                    n += self.add(up[0], uc[0], 'caller of matched pair', s)
        return n

    def order_match(self, minscore):
        """Between matched routines of one PoR unit and one Curse unit, align the unmatched routines in order."""
        n = 0
        Pf, Cf = self.P['funcs'], self.C['funcs']
        byu_p = collections.defaultdict(list)
        for p in sorted(Pf):
            byu_p[Pf[p]['unit']].append(p)
        byu_c = collections.defaultdict(list)
        for c in sorted(Cf):
            byu_c[Cf[c]['unit']].append(c)
        for pu, plist in byu_p.items():
            # Curse units that hold this PoR unit's matches
            cnt = collections.Counter(Cf[self.p2c[p]]['unit'] for p in plist if p in self.p2c)
            for cu, k in cnt.items():
                clist = byu_c[cu]
                pidx = {p: i for i, p in enumerate(plist)}
                cidx = {c: i for i, c in enumerate(clist)}
                anchors = sorted((pidx[p], cidx[self.p2c[p]]) for p in plist
                                 if p in self.p2c and Cf[self.p2c[p]]['unit'] == cu)
                # longest increasing chain of anchors
                chain = lis(anchors)
                chain = [(-1, -1)] + chain + [(len(plist), len(clist))]
                for (a0, b0), (a1, b1) in zip(chain, chain[1:]):
                    gp = [plist[i] for i in range(a0 + 1, a1) if plist[i] not in self.p2c]
                    gc = [clist[j] for j in range(b0 + 1, b1) if clist[j] not in self.c2p]
                    if not gp or not gc:
                        continue
                    n += self.align_gap(gp, gc, minscore, 'unit order')
        return n

    def align_gap(self, gp, gc, minscore, how):
        Pf, Cf = self.P['funcs'], self.C['funcs']
        if len(gp) * len(gc) > 4000:
            return 0
        # DP: monotone alignment maximising summed similarity above threshold
        S = [[sim(Pf[a], Cf[b]) for b in gc] for a in gp]
        n_, m_ = len(gp), len(gc)
        best = [[0.0] * (m_ + 1) for _ in range(n_ + 1)]
        bt = [[None] * (m_ + 1) for _ in range(n_ + 1)]
        for i in range(n_ - 1, -1, -1):
            for j in range(m_ - 1, -1, -1):
                opts = [(best[i + 1][j], 'p'), (best[i][j + 1], 'c')]
                if S[i][j] >= minscore:
                    opts.append((best[i + 1][j + 1] + S[i][j], 'm'))
                best[i][j], bt[i][j] = max(opts)
        i = j = 0
        n = 0
        while i < n_ and j < m_:
            t = bt[i][j]
            if t == 'm':
                n += self.add(gp[i], gc[j], how, S[i][j])
                i += 1
                j += 1
            elif t == 'p':
                i += 1
            else:
                j += 1
        return n

    def leftover_match(self, minscore, minlen):
        """Every unpaired PoR routine against every unpaired Curse routine (no n-gram prefilter), mutual best."""
        Pf, Cf = self.P['funcs'], self.C['funcs']
        up = [p for p in Pf if p not in self.p2c and Pf[p]['insns'] >= minlen]
        uc = [c for c in Cf if c not in self.c2p and Cf[c]['insns'] >= minlen]
        S = {(p, c): sim(Pf[p], Cf[c]) for p in up for c in uc}
        n = 0
        for (p, c), s in sorted(S.items(), key=lambda kv: -kv[1]):
            if s < minscore:
                break
            if p in self.p2c or c in self.c2p:
                continue
            if max(S[(p, x)] for x in uc if x not in self.c2p) > s or \
                    max(S[(x, c)] for x in up if x not in self.p2c) > s:
                continue
            n += self.add(p, c, 'leftover similarity', s)
        return n

    def global_match(self, minscore):
        Pf, Cf = self.P['funcs'], self.C['funcs']
        up = [p for p in Pf if p not in self.p2c and Pf[p]['insns'] >= 8]
        uc = [c for c in Cf if c not in self.c2p and Cf[c]['insns'] >= 8]
        index = collections.defaultdict(set)
        cng = {}
        for c in uc:
            cng[c] = ngrams(Cf[c]['skel'])
            for g in cng[c]:
                index[g].add(c)
        best_p = {}
        for p in up:
            g = ngrams(Pf[p]['skel'])
            if not g:
                continue
            cnt = collections.Counter()
            for x in g:
                if len(index[x]) < 60:
                    cnt.update(index[x])
            cands = []
            for c, k in cnt.most_common(8):
                j = k / len(g | cng[c])
                if j < 0.2:
                    continue
                cands.append((sim(Pf[p], Cf[c]), c))
            if cands:
                best_p[p] = max(cands)
        best_c = {}
        for p, (s, c) in best_p.items():
            if c not in best_c or best_c[c][0] < s:
                best_c[c] = (s, p)
        n = 0
        for p, (s, c) in sorted(best_p.items(), key=lambda kv: -kv[1][0]):
            if s >= minscore and best_c[c][1] == p:
                n += self.add(p, c, 'global similarity', s)
        return n


def lis(pairs):
    """Longest chain increasing in both coordinates (pairs sorted by first)."""
    if not pairs:
        return []
    import bisect
    tails, tails_i, prev = [], [], [None] * len(pairs)
    for k, (a, b) in enumerate(pairs):
        pos = bisect.bisect_left(tails, b)
        if pos == len(tails):
            tails.append(b)
            tails_i.append(k)
        else:
            tails[pos] = b
            tails_i[pos] = k
        prev[k] = tails_i[pos - 1] if pos > 0 else None
    out, k = [], tails_i[-1]
    while k is not None:
        out.append(pairs[k])
        k = prev[k]
    return out[::-1]


def strict_key(f):
    return (tuple(f['skel']),
            tuple(tuple((k, x if k in ('cs', 'ds') else v) for k, v, x in nn if k != 'seg') for nn in f['nums']))


def loose_key(f):
    return tuple(f['skel'])


def build_datamap(M):
    """PoR DS offset -> Curse DS offset, voted from pairs whose skeletons are equal (absolute operands only)."""
    votes = collections.defaultdict(collections.Counter)
    Pf, Cf = M.P['funcs'], M.C['funcs']
    for p, c in M.p2c.items():
        a, b = Pf[p], Cf[c]
        if a['skel'] != b['skel']:
            continue
        for na, nb in zip(a['nums'], b['nums']):
            if len(na) != len(nb):
                continue
            for (ka, va, _), (kb, vb, _) in zip(na, nb):
                if ka == kb == 'mem':
                    votes[va][vb] += 1
    dm = {}
    for va, cnt in votes.items():
        vb, k = cnt.most_common(1)[0]
        dm[va] = vb
    return dm


class DataMap:
    """Voted PoR -> Curse DS offsets; an unvoted offset is accepted when its shift equals a voted neighbour's."""
    def __init__(self, dm):
        self.dm = dm
        self.keys = sorted(dm)

    def moved(self, va, vb):
        if va in self.dm:
            return self.dm[va] == vb
        import bisect
        i = bisect.bisect_left(self.keys, va)
        for j in (i - 1, i):
            if 0 <= j < len(self.keys):
                k = self.keys[j]
                if abs(k - va) <= 0x200 and (self.dm[k] - k) & 0xFFFF == (vb - va) & 0xFFFF:
                    return True
        return False


KIND_NOTE = {'imm': 'constant', 'field': 'record field offset', 'local': 'local variable offset',
             'mem': 'global not in the data map', 'arr': 'array base not in the data map', 'text': 'text',
             'ptr': 'string pointer'}


def grade(M, p, c, dm):
    """SAME / CHANGED, with a sub-kind: exact, moved (data or strings moved), layout (only record field / local
    offsets or text differ), constants (some immediates differ), logic (the code differs)."""
    Pf, Cf = M.P['funcs'], M.C['funcs']
    a, b = Pf[p], Cf[c]
    notes = []
    pcall = [M.p2c.get(x, ('P', x)) for x in a['callees']]
    ccall = list(b['callees'])
    calls_same = pcall == ccall
    if a['skel'] == b['skel']:
        diffs = collections.Counter()
        for na, nb in zip(a['nums'], b['nums']):
            for (ka, va, xa), (kb, vb, xb) in zip(na, nb):
                if ka == 'seg' or kb == 'seg':
                    continue
                if ka in ('cs', 'ds') and kb == ka:
                    if xa == xb:
                        if va != vb:
                            diffs['moved'] += 1
                    else:
                        diffs['text'] += 1
                    continue
                if va == vb:
                    continue
                if ka in ('mem', 'arr') or (ka == 'imm' and va >= 0x100):
                    if dm.moved(va, vb):
                        diffs['moved'] += 1
                        continue
                diffs[ka] += 1
        bad = {k: v for k, v in diffs.items() if k != 'moved'}
        if not bad and calls_same:
            return 'SAME', ('exact' if not diffs else 'moved'), \
                ('' if not diffs else 'data / strings moved (%d)' % diffs['moved'])
        if not bad:
            return 'CHANGED', 'calls', 'same code, calls ' + call_note(M, a, b)
        sub = 'constants' if ('imm' in bad or 'mem' in bad or 'arr' in bad) else 'layout'
        notes.append('same code, ' + ', '.join('%d %s%s' % (v, KIND_NOTE.get(k, k), 's' if v > 1 and k != 'text' else '')
                                               for k, v in sorted(bad.items())))
        if not calls_same:
            notes.append('calls ' + call_note(M, a, b))
            sub = 'calls'
        return 'CHANGED', sub, '; '.join(notes)
    sa, sb = ops_only(a['skel']), ops_only(b['skel'])
    sm = difflib.SequenceMatcher(None, sa, sb, autojunk=False)
    ins = dele = 0
    newbr = 0
    for tag, i1, i2, j1, j2 in sm.get_opcodes():
        if tag in ('insert', 'replace'):
            ins += j2 - j1
            newbr += sum(1 for t in sb[j1:j2] if t.split(' ')[0] in BRANCH and t.split(' ')[0] != 'jmp')
        if tag in ('delete', 'replace'):
            dele += i2 - i1
    notes.append('%d → %d instructions (+%d / −%d)' % (a['insns'], b['insns'], ins, dele))
    if newbr:
        notes.append('%d new branch%s' % (newbr, 'es' if newbr > 1 else ''))
    if not calls_same:
        notes.append('calls ' + call_note(M, a, b))
    # minor: at most 4 instructions in or out and no new conditional branch (e.g. an extra parameter pushed)
    return 'CHANGED', ('minor' if ins + dele <= 4 and not newbr else 'logic'), ', '.join(notes)


def call_note(M, a, b):
    pset = collections.Counter(M.p2c.get(x, -1) for x in a['callees'])
    cset = collections.Counter(b['callees'])
    added = cset - pset
    removed = collections.Counter({k: v for k, v in (pset - cset).items()})
    new_unpaired = sum(v for k, v in added.items() if k not in M.c2p)
    parts = []
    if added:
        parts.append('+%d' % sum(added.values()) + (' (%d to Curse-only routines)' % new_unpaired if new_unpaired else ''))
    if removed:
        parts.append('−%d' % sum(removed.values()))
    if not parts:
        parts.append('reordered')
    return ' '.join(parts)


def unit_key(prog, f):
    if f['unit'] != 'root':
        return f['unit']
    return 'root:%04x' % (seg_base(prog, f['linear'])[0] >> 4)


def confidence(M, pairs):
    """high: a unique whole-body hash (exact or skeleton), retrore same_body, or similarity >= 0.9;
    medium: similarity >= 0.65, or the decompiled text (names and numbers stripped) >= 0.85 alike;
    low ([?]): the rest, and any pair whose Curse unit is not where its PoR unit's other routines went
    (unless a PoR neighbour moved to the same Curse unit, or the pair is a whole-body hash)."""
    Pf, Cf = M.P['funcs'], M.C['funcs']
    byu = collections.defaultdict(list)
    for p in sorted(Pf):
        byu[unit_key(M.P, Pf[p])].append(p)
    dest = {}
    for u, ps in byu.items():
        cnt = collections.Counter(Cf[M.p2c[p]]['unit'] for p in ps if p in M.p2c)
        dest[u] = set(k for k, v in cnt.items() if v >= max(2, cnt.most_common(1)[0][1] // 4)) if cnt else set()
    for x in pairs:
        p, c = x['por'], x['cotab']
        a, b = Pf[p], Cf[c]
        la, lb = a['dnorm'][:400], b['dnorm'][:400]
        x['dsim'] = round(difflib.SequenceMatcher(None, la, lb, autojunk=False).ratio(), 3) if la and lb else None
        strong = x['how'] in ('exact body', 'same skeleton', 'retrore same_body')
        if x['how'].startswith('override'):
            conf = 'medium'
        elif strong and (x['how'] != 'same skeleton' or a['insns'] >= 12) or (x['sim'] >= 0.9 and a['insns'] >= 12):
            conf = 'high'
        elif (x['sim'] >= 0.65 or (x['dsim'] or 0) >= 0.85) and a['insns'] >= 6:
            conf = 'medium'
        else:
            conf = 'low'
        u = unit_key(M.P, a)
        moved = b['unit'] not in dest[u]
        if moved and not strong and not x['how'].startswith('override'):
            ps = byu[u]
            i = ps.index(p)
            nb = [ps[j] for j in (i - 1, i + 1) if 0 <= j < len(ps) and ps[j] in M.p2c]
            if not any(Cf[M.p2c[q]]['unit'] == b['unit'] for q in nb):
                conf = 'low'
        x['moved'] = moved
        x['conf'] = conf


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--por', required=True)
    ap.add_argument('--cotab', required=True)
    ap.add_argument('--por-decomp', required=True)
    ap.add_argument('--cotab-decomp', required=True)
    ap.add_argument('--compare', nargs='*', default=[])
    ap.add_argument('--ledger', required=True, help='docs/re/routine-ledger.md')
    ap.add_argument('--out', required=True)
    a = ap.parse_args()
    P = load_prog('por', a.por, a.por_decomp)
    C = load_prog('cotab', a.cotab, a.cotab_decomp)
    md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_16)
    md.detail = True
    log = []
    inv = {}
    lrows = ledger_rows(a.ledger, P['map'])
    nl = sum(add_func(P, lin, 'ledger') for lin, _, _ in lrows if lin is not None)
    for tag, prog in (('por', P), ('cotab', C)):
        prog['rootsegs'] = root_segments(prog)
        analyse_all(prog, md)
        sw = prologue_sweep(prog)
        for x in sw:
            add_func(prog, x, 'sweep')
        if tag == 'cotab':
            for x, why in CURSE_ENTRIES:
                add_func(prog, x, 'entry list')
        if sw or tag == 'cotab':
            analyse_all(prog, md)
        # call targets that are no routine entry yet (e.g. under an interrupt handler), until none is left
        nt = 0
        for _ in range(3):
            tg = set(t for f in prog['funcs'].values() for t in f['callees'])
            new = [t for t in sorted(tg) if t not in prog['funcs'] and add_func(prog, t, 'call target')]
            if not new:
                break
            nt += len(new)
            analyse_all(prog, md)
        inv[tag] = {'ghidra': sum(1 for f in prog['funcs'].values() if not f.get('added')),
                    'ledger_added': sum(1 for f in prog['funcs'].values() if f.get('added') == 'ledger'),
                    'sweep_added': len(sw), 'call_targets_added': nt,
                    'listed_added': sum(1 for f in prog['funcs'].values() if f.get('added') == 'entry list')}
    M = Matcher(P, C)
    cunits = {u['name']: u for u in C['units']}
    for pa, ca, src in OVERRIDES:
        v = int(pa, 16)
        pu = [u for u in P['units'] if u.get('source') == 'GAME.OVR' and u['file_offset'] <= v < u['file_offset'] + u['size']]
        pl = pu[0]['linear'] + v - pu[0]['file_offset']
        n_, o_ = ca.split(':')
        cl = cunits[n_]['linear'] + int(o_, 16)
        if pl in P['funcs'] and cl in C['funcs']:
            M.add(pl, cl, 'override: ' + src, 1.0)
    log.append(('exact body', M.unique_hash(strict_key, 'exact body', 3)))
    # retrore compare matches
    n = 0
    for fn in a.compare:
        d = json.load(open(fn))
        for mt in d.get('matches', []):
            def lin(x):
                s, o = x['address'].split(':')
                return int(s, 16) * 16 + int(o, 16)
            p, c = lin(mt['before']), lin(mt['after'])
            if p in P['funcs'] and c in C['funcs']:
                s = sim(P['funcs'][p], C['funcs'][c])
                if mt['status'] == 'same_body' or s >= 0.5:
                    n += M.add(p, c, 'retrore ' + mt['status'], s)
    log.append(('retrore compare', n))
    log.append(('skeleton', M.unique_hash(loose_key, 'same skeleton', 12)))
    for thr in (0.8, 0.65, 0.5):
        for _ in range(4):
            k = M.neighbour_match(thr) + M.order_match(thr)
            log.append(('graph/order %.2f' % thr, k))
            if not k:
                break
    log.append(('exact body (small)', M.unique_hash(strict_key, 'exact body', 1)))
    log.append(('global 0.6', M.global_match(0.6)))
    for _ in range(3):
        k = M.neighbour_match(0.5) + M.order_match(0.5)
        log.append(('graph/order 0.50', k))
        if not k:
            break
    log.append(('global 0.5', M.global_match(0.5)))
    # byte search: an unpaired PoR routine whose first bytes occur once in Curse, outside every known routine
    cov = covered(C)
    added = []
    for p in sorted(P['funcs']):
        if p in M.p2c:
            continue
        head = P['img'][p:p + 12]
        if len(head) < 12 or any(p + j in P['relocs'] or p + j in P['calls'] for j in range(12)):
            continue
        i = C['img'].find(head)
        if i < 0 or C['img'].find(head, i + 1) >= 0 or cov[i] or i in C['funcs']:
            continue
        if add_func(C, i, 'byte search'):
            added.append(i)
    if added:
        analyse_all(C, md)
    inv['cotab']['byte_search_added'] = len(added)
    log.append(('byte search (added)', len(added)))
    k = M.neighbour_match(0.5) + M.order_match(0.5) + M.global_match(0.5)
    log.append(('after byte search', k))
    k = M.neighbour_match(0.4) + M.order_match(0.4)
    log.append(('graph/order 0.40 (low)', k))
    log.append(('leftovers 0.75', M.leftover_match(0.75, 20)))
    dm = DataMap(build_datamap(M))
    inner = {}
    for tag, prog in (('por', P), ('cotab', C)):
        img = prog['img']
        inner[tag] = set(lin for lin in prog['funcs'] if lin in prog['entered'] and
                         img[lin:lin + 3] not in (b'\x55\x89\xe5', b'\x55\x8b\xec'))
    out = {'log': log, 'inventory': inv, 'datamap_size': len(dm.dm), 'por': {}, 'cotab': {},
           'rootsegs': {'por': P['rootsegs'], 'cotab': C['rootsegs']},
           'units': {'por': P['units'], 'cotab': C['units']}}
    for tag, prog in (('por', P), ('cotab', C)):
        for lin, f in prog['funcs'].items():
            out[tag]['%x' % lin] = {k: f[k] for k in ('linear', 'addr', 'name', 'unit', 'unit_linear', 'insns',
                                                      'bytes', 'end', 'strings', 'decomp_failed')}
            out[tag]['%x' % lin]['added'] = f.get('added')
            # an entry that another routine jumps or falls into, without a bp frame prologue:
            # most likely a jump target Ghidra split off, not a routine of its own
            out[tag]['%x' % lin]['inner'] = lin in inner[tag]
            out[tag]['%x' % lin]['callees'] = sorted(set(f['callees']))
    pairs = []
    for p, c in M.p2c.items():
        g, sub, note = grade(M, p, c, dm)
        how, score = M.how[p]
        pairs.append({'por': p, 'cotab': c, 'grade': g, 'sub': sub, 'note': note, 'how': how, 'score': score,
                      'sim': round(sim(P['funcs'][p], C['funcs'][c]), 3)})
    confidence(M, pairs)
    out['pairs'] = sorted(pairs, key=lambda x: x['cotab'])
    json.dump(out, open(a.out, 'w'), indent=0)
    print(inv)
    for k, v in log:
        print('%-28s %d' % (k, v))
    print('pairs', len(pairs), 'of', len(P['funcs']), 'PoR /', len(C['funcs']), 'Curse; data map', len(dm.dm))
    print(collections.Counter((x['grade'], x['sub']) for x in pairs)); print(collections.Counter(x['conf'] for x in pairs))


if __name__ == '__main__':
    main()
