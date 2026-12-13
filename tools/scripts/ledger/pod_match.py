#!/usr/bin/env python3
"""Pair every routine of one Gold Box program with its counterpart in another (s175, PoD ledger G3).

A parameterised driver over cotab_match.py's pairing (the Curse-against-PoR match, s83): same inventory steps,
normalisation, pairing passes, data map, grading and confidence. Used twice for Pools of Darkness v1.10:

  base = Curse v1.3 (its ledger rows give the inventory and, in pod_ledger.py, the C# port and Curse status)
  base = SotSB v1.3 (no ledger: Ghidra's function list only)

Inputs (none of them go into the repo):
  --base / --target            retrore export folders (image.bin + map.json)
  --base-ds / --target-ds      data segment paragraph (Curse 0x0ABE, SotSB 0x0DE2, PoD 0x09E7)
  --base-funcs / --target-funcs  JSON list of Ghidra function entries ("unit:off" strings or linear ints), e.g. from
                               `retrore inventory UNIT --json --compact` per unit (see pod_funcs.py)
  --base-ledger                optional: the base program's routine ledger (cotab-routine-ledger.md); its rows join
                               the inventory
Output: --out JSON in cotab_match.py's layout, with the base under 'por' and the target under 'cotab' (the helper
names are historical), plus 'base_tag' / 'target_tag'.

Run with a Python that has capstone: `python -I tools/scripts/ledger/pod_match.py ...`.
"""
import argparse
import collections
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cotab_match as cm  # noqa: E402

# Hand-set pairs (base unit:off, target unit:off, source). None yet for PoD.
OVERRIDES = {'curse': [], 'sotsb': []}

# Ghidra entries read as no routine (s177, from lane U2's reading in s176): no call or jump in the unit targets them.
# The first twelve are splits inside a routine, made after a call Ghidra took as no-return (owner in the comment);
# the last three start inside string data and disassemble into the next routine. Dropped from the target's
# inventory, so each owner's body runs through them (prune_fragments misses them: nothing jumps into them).
NOT_ROUTINES = {'pod': [
    'tpov_006e:050a', 'tpov_006e:058e', 'tpov_006e:0625',  # inside :0450 (to its retf at :0722)
    'tpov_006e:0763',  # inside :0723 (to :07f0)
    'tpov_006e:0d68', 'tpov_006e:0d83', 'tpov_006e:0de3',  # inside :0ad8 (to :1079)
    'tpov_006e:118b', 'tpov_006e:1264', 'tpov_006e:167d',  # inside :10ba (to :1a72)
    'tpov_006e:1bea',  # inside :1aa3 (to :1dfd)
    'tpov_006e:239f',  # inside :203e (to :2820)
    'tpov_006e:07fc', 'tpov_006e:1084', 'tpov_006e:2001',  # string data 07f1-07fe, 107c-10b9, 1fd7-203d
]}


def unit_lin(units, s):
    """'tpov_00a1:22a0' or 'root:7cbd' -> linear."""
    n, o = s.split(':')
    for u in units:
        if u['name'] == n:
            return u['linear'] + int(o, 16)
    raise KeyError(s)


def load_prog(tag, export, funcs_path, extra=()):
    m = json.load(open(export + '/map.json'))
    img = open(export + '/image.bin', 'rb').read()
    stubs = set(s['address']['linear'] for s in m['stubs'])
    stub_paras = set(s['address']['linear'] & ~0xF for s in m['stubs'])
    calls = {c['linear']: c['target']['linear'] for c in m['calls']}
    prog = {'tag': tag, 'map': m, 'img': img, 'units': m['units'], 'stubs': stubs, 'stub_paras': stub_paras,
            'calls': calls, 'relocs': set(m['relocations']), 'funcs': {}}
    entries = json.load(open(funcs_path)) if funcs_path else []
    for e in entries:
        lin = unit_lin(m['units'], e) if isinstance(e, str) else e
        if lin in stubs or not cm.is_code(m, lin, tag):
            continue
        prog['funcs'][lin] = {'linear': lin, 'addr': '%04x:%04x' % (lin >> 4, lin & 15), 'name': '', 'decomp': '',
                              'decomp_failed': False}
    for lin, why in extra:
        cm.add_func(prog, lin, why)
    return prog


PROLOGUES = (b'\x55\x89\xe5', b'\x55\x8b\xec')


def real_calls(prog, md):
    """Targets of call / lcall instructions only (cotab_match's callee lists also hold jumps into other entries)."""
    out = set(prog['calls'].values())
    fe = set(prog['funcs'])
    for f in prog['funcs'].values():
        base, u, insns = cm.disasm_func(prog, f['linear'], md, fe)
        for ins in insns:
            if ins.mnemonic == 'call' and ins.operands and ins.operands[0].type == cm.capstone.x86.X86_OP_IMM:
                out.add(base + ins.operands[0].imm)
            elif ins.mnemonic == 'lcall' and len(ins.operands) == 2:
                out.add(ins.operands[0].imm * 16 + ins.operands[1].imm)
    return out


def prune_fragments(prog, md):
    """Drop Ghidra entries that are code fragments of another routine: no frame prologue, jumped or fallen into
    from another routine, called by no call instruction and no overlay stub's target, and entries with no
    instruction at all. (PoD's save / load unit tpov_006e came out
    of Ghidra in some 40 such pieces, up to 400 instructions, using their owner's frame.) Re-analysed until none is
    left, so each owner's body runs through its former fragments."""
    stubt = set(s['target']['linear'] for s in prog['map']['stubs'])
    gone = []
    for _ in range(10):
        called = real_calls(prog, md)
        drop = [lin for lin, f in prog['funcs'].items() if not f.get('added') and (f['insns'] == 0 or (
                lin in prog['entered'] and prog['img'][lin:lin + 3] not in PROLOGUES and lin not in called and
                lin not in stubt))]
        if not drop:
            break
        for lin in drop:
            del prog['funcs'][lin]
        gone += drop
        cm.analyse_all(prog, md)
    return sorted(gone)


class Matcher(cm.Matcher):
    """cotab_match's Matcher, refusing a weak pair between a root routine and an overlay routine: the unit-order
    pass otherwise aligns PoD's root sound unit with Curse's overlay effect handlers (s175). A pair across the two
    stands only on a whole-body hash or a similarity of 0.9 or more."""
    def add(self, p, c, how, score):
        pr = self.P['funcs'][p].get('unit') == 'root'
        cr = self.C['funcs'][c].get('unit') == 'root'
        if pr != cr and how not in ('exact body', 'same skeleton') and score < 0.9:
            return False
        return super().add(p, c, how, score)


def ledger_entries(path, units):
    """Rows of a cotab-style ledger ('## Ledger by … unit' tables): the first cell is 'root:off' or 'tpov_NNNN:off'."""
    txt = open(path).read()
    sec = txt[txt.index('## Ledger by '):]
    out = []
    for ln in sec.splitlines():
        mo = re.match(r'\| ((?:root|tpov_[0-9a-f]{4}):[0-9a-f]{4}) \|', ln)
        if mo:
            out.append(unit_lin(units, mo.group(1)))
    return out


def run(a):
    cm.DS_PARA[a.base_tag] = int(a.base_ds, 16)
    cm.DS_PARA[a.target_tag] = int(a.target_ds, 16)
    md = cm.capstone.Cs(cm.capstone.CS_ARCH_X86, cm.capstone.CS_MODE_16)
    md.detail = True
    P = load_prog(a.base_tag, a.base, a.base_funcs)
    if a.base_ledger:
        nl = 0
        for lin in ledger_entries(a.base_ledger, P['units']):
            nl += cm.add_func(P, lin, 'ledger')
    T = load_prog(a.target_tag, a.target, a.target_funcs)
    log, inv = [], {}
    for prog in (P, T):
        prog['rootsegs'] = cm.root_segments(prog)
        cm.analyse_all(prog, md)
        sw = cm.prologue_sweep(prog)
        for x in sw:
            cm.add_func(prog, x, 'sweep')
        if sw:
            cm.analyse_all(prog, md)
        pruned = prune_fragments(prog, md)
        nr = [unit_lin(prog['units'], x) for x in NOT_ROUTINES.get(prog['tag'], [])]
        for lin in nr:
            prog['funcs'].pop(lin, None)
        if nr:
            cm.analyse_all(prog, md)
        nt = 0
        for _ in range(3):
            tg = set(t for f in prog['funcs'].values() for t in f['callees'])
            new = [t for t in sorted(tg) if t not in prog['funcs'] and t not in nr and
                   cm.add_func(prog, t, 'call target')]
            if not new:
                break
            nt += len(new)
            cm.analyse_all(prog, md)
        inv[prog['tag']] = {'ghidra': sum(1 for f in prog['funcs'].values() if not f.get('added')),
                            'ledger_added': sum(1 for f in prog['funcs'].values() if f.get('added') == 'ledger'),
                            'sweep_added': len(sw), 'call_targets_added': nt, 'fragments_dropped': len(pruned),
                            'not_routines_dropped': len(nr),
                            'fragments': ['%x' % x for x in pruned]}
    M = Matcher(P, T)
    for pa, ta, src in OVERRIDES.get(a.base_tag, []):
        pl, tl = unit_lin(P['units'], pa), unit_lin(T['units'], ta)
        if pl in P['funcs'] and tl in T['funcs']:
            M.add(pl, tl, 'override: ' + src, 1.0)
    log.append(('exact body', M.unique_hash(cm.strict_key, 'exact body', 3)))
    log.append(('skeleton', M.unique_hash(cm.loose_key, 'same skeleton', 12)))
    for thr in (0.8, 0.65, 0.5):
        for _ in range(4):
            k = M.neighbour_match(thr) + M.order_match(thr)
            log.append(('graph/order %.2f' % thr, k))
            if not k:
                break
    log.append(('exact body (small)', M.unique_hash(cm.strict_key, 'exact body', 1)))
    log.append(('global 0.6', M.global_match(0.6)))
    for _ in range(3):
        k = M.neighbour_match(0.5) + M.order_match(0.5)
        log.append(('graph/order 0.50', k))
        if not k:
            break
    log.append(('global 0.5', M.global_match(0.5)))
    # byte search: an unpaired base routine whose first 12 bytes occur once in the target, outside every routine
    cov = cm.covered(T)
    not_routines = set(unit_lin(T['units'], x) for x in NOT_ROUTINES.get(T['tag'], []))
    added = []
    for p in sorted(P['funcs']):
        if p in M.p2c:
            continue
        head = P['img'][p:p + 12]
        if len(head) < 12 or any(p + j in P['relocs'] or p + j in P['calls'] for j in range(12)):
            continue
        i = T['img'].find(head)
        if i < 0 or T['img'].find(head, i + 1) >= 0 or cov[i] or i in T['funcs'] or i in not_routines:
            continue
        if cm.add_func(T, i, 'byte search'):
            added.append(i)
    if added:
        cm.analyse_all(T, md)
    inv[T['tag']]['byte_search_added'] = len(added)
    log.append(('byte search (added)', len(added)))
    log.append(('after byte search', M.neighbour_match(0.5) + M.order_match(0.5) + M.global_match(0.5)))
    log.append(('graph/order 0.40 (low)', M.neighbour_match(0.4) + M.order_match(0.4)))
    log.append(('leftovers 0.75', M.leftover_match(0.75, 20)))
    dm = cm.DataMap(cm.build_datamap(M))
    inner = {}
    for prog in (P, T):
        img = prog['img']
        inner[prog['tag']] = set(lin for lin in prog['funcs'] if lin in prog['entered'] and
                                 img[lin:lin + 3] not in (b'\x55\x89\xe5', b'\x55\x8b\xec'))
    out = {'log': log, 'inventory': inv, 'datamap_size': len(dm.dm), 'base_tag': P['tag'], 'target_tag': T['tag'],
           'por': {}, 'cotab': {}, 'rootsegs': {'por': P['rootsegs'], 'cotab': T['rootsegs']},
           'units': {'por': P['units'], 'cotab': T['units']}}
    for key, prog in (('por', P), ('cotab', T)):
        for lin, f in prog['funcs'].items():
            r = {k: f[k] for k in ('linear', 'addr', 'name', 'unit', 'unit_linear', 'insns', 'bytes', 'end',
                                   'strings', 'decomp_failed')}
            r['added'] = f.get('added')
            r['inner'] = lin in inner[prog['tag']]
            r['callees'] = sorted(set(f['callees']))
            out[key]['%x' % lin] = r
    pairs = []
    for p, c in M.p2c.items():
        g, sub, note = cm.grade(M, p, c, dm)
        how, score = M.how[p]
        pairs.append({'por': p, 'cotab': c, 'grade': g, 'sub': sub, 'note': note, 'how': how, 'score': score,
                      'sim': round(cm.sim(P['funcs'][p], T['funcs'][c]), 3)})
    cm.confidence(M, pairs)
    out['pairs'] = sorted(pairs, key=lambda x: x['cotab'])
    json.dump(out, open(a.out, 'w'), indent=0)
    print(inv)
    for k, v in log:
        print('%-28s %d' % (k, v))
    print('pairs', len(pairs), 'of', len(P['funcs']), P['tag'], '/', len(T['funcs']), T['tag'], '; data map', len(dm.dm))
    print(collections.Counter((x['grade'], x['sub']) for x in pairs))
    print(collections.Counter(x['conf'] for x in pairs))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--base', required=True)
    ap.add_argument('--base-tag', required=True)
    ap.add_argument('--base-ds', required=True)
    ap.add_argument('--base-funcs')
    ap.add_argument('--base-ledger')
    ap.add_argument('--target', required=True)
    ap.add_argument('--target-tag', default='pod')
    ap.add_argument('--target-ds', default='0x09E7')
    ap.add_argument('--target-funcs', required=True)
    ap.add_argument('--out', required=True)
    run(ap.parse_args())


if __name__ == '__main__':
    main()
