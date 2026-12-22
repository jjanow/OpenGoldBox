#!/usr/bin/env python3
"""Instruction diff of every Death Knights routine against its Champions or Pools pair, layout changes removed (s231).

  python3 tools/scripts/ledger/dkk_diff.py --match m_cok.json --base EXPORT --base-ds 0x0BC6 --target EXPORT \
      --out diff_cok.json

A difference that is only storage is taken out: moved DS addresses (voted over routines with one skeleton), record
offsets by survey-dkk.md section 5's table (CoK) or by vote (both), the hop to the caster part (`les di, es:[di+0C2h]`),
word cells that became bytes (`xor ah, ah` beside them), stack frame sizes,
texts moved to DS, jump forms. What is left is the rule difference: `resid` = the number of
instructions in it, `diff` = its lines (`-` base, `+` DKoK, `~` a number that differs). Needs capstone (no -I).
"""
import argparse
import collections
import difflib
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cotab_match as cm  # noqa: E402

# survey-dkk.md section 5: CoK offset, bytes, DKoK offset, part
COPY = [(0x00, 30, 0x00, 'rec'), (0x58, 11, 0x1E, 'rec'), (0xCF, 8, 0x29, 'rec'), (0xDA, 12, 0x31, 'rec'),
        (0xF3, 39, 0x3F, 'rec'), (0x11A, 2, 0x6B, 'rec'), (0x130, 3, 0x6D, 'rec'), (0x135, 12, 0x70, 'rec'),
        (0x142, 70, 0x7C, 'rec'), (0x188, 17, 0xC7, 'rec'), (0x1E, 58, 0x00, 'wiz'), (0x63, 107, 0x4A, 'wiz')]
FIELD = collections.defaultdict(set)
for _a, _n, _b, _p in COPY:
    for _i in range(-1, _n + 1):  # one before and past: loops from 1 index base - 1
        FIELD[_a + _i].add(_b + _i)
for _c in range(4):
    for _l in range(-1, 6):
        FIELD[0x11C + 5 * _c + _l].add(0xBC + 8 * _c + _l)
NOISE = {'xor ah, ah', 'xor dx, dx', 'cwde', 'cbw', 'nop', 'cwd', 'mov sp, bp'}
CONST = {'dkk': {0x4558, 0x42D0, 0x42D1, 0x42D2, 0x42D3, 0x830C, 0x830D}}  # never written: 0xFF, 0, 1, 2, 4, 0, 1
BR = cm.BRANCH


def load(tag, export, side, d, ds):
    cm.DS_PARA[tag] = ds
    m = json.load(open(export + '/map.json'))
    p = {'tag': tag, 'map': m, 'img': open(export + '/image.bin', 'rb').read(), 'units': m['units'],
         'stub_paras': set(s['address']['linear'] & ~0xF for s in m['stubs']),
         'stubt': {s['address']['linear']: s['target']['linear'] for s in m['stubs']},
         'calls': {c['linear']: c['target']['linear'] for c in m['calls']}, 'relocs': set(m['relocations']),
         'rootsegs': d['rootsegs'][side], 'funcs': {int(k, 16): v for k, v in d[side].items()}}
    return p


def label(p, lin):
    for u in p['units']:
        if u['linear'] <= lin < u['linear'] + u['size'] and (u['name'] != 'root'):
            return '%s:%04x' % (u['name'], lin - u['linear'])
    return 'root:%04x' % lin


def tokens(p, lin, md, hop):
    """[(token without numbers, [(kind, value)], text, call target)]"""
    base, _, insns = cm.disasm_func(p, lin, md, set(p['funcs']))
    at = {base + i.address for i in insns}
    out = []
    dsb = cm.DS_PARA[p['tag']] * 16
    for ins in insns:
        a = base + ins.address
        t = (ins.mnemonic + ' ' + ins.op_str).strip()
        mo = re.search(r'byte ptr \[(0x[0-9a-f]+)\]', t)
        if mo and int(mo.group(1), 16) in CONST.get(p['tag'], ()):  # a constant kept in a DS cell
            t = t.replace(mo.group(0), hex(p['img'][dsb + int(mo.group(1), 16)]) if dsb else '')
            out.append((re.sub(r'\b(a|c|d)[lx]\b', r'\1x', re.sub(r', .*', ', #', t)),
                        [('imm', p['img'][dsb + int(mo.group(1), 16)])], t, None, None, a))
            continue
        if t in NOISE or t.startswith('sub sp, ') or (hop and re.match(r'les di, .*es:\[di \+ 0xc2\]', t)):
            continue
        if ins.mnemonic in BR:
            tl = base + ins.operands[0].imm if ins.operands and ins.operands[0].type == cm.capstone.x86.X86_OP_IMM else None
            out.append((ins.mnemonic + (' @' if tl in at else ' F'), [], t, None, tl, a))
            continue
        if ins.mnemonic in ('call', 'lcall'):
            tl = p['calls'].get(a)
            if tl is None and ins.operands[0].type == cm.capstone.x86.X86_OP_IMM:
                tl = base + ins.operands[0].imm if ins.mnemonic == 'call' else \
                    ins.operands[0].imm * 16 + ins.operands[1].imm
            if tl is not None:
                tl = p['stubt'].get(tl, tl)
                out.append(('call F', [], 'call ' + label(p, tl), tl, None, a))
                continue
        rel = any(a + j in p['relocs'] for j in range(ins.size))
        tok, nums = cm.norm_insn(ins, p, rel)
        tok = tok.replace('word ptr', 'ptr').replace('byte ptr', 'ptr')
        tok = re.sub(r'\b(a|c|d)[lx]\b', r'\1x', tok)
        nn = [(k, v) for k, v, _ in nums]
        if ins.mnemonic == 'mov' and nn and nn[0][0] == 'imm' and ins.op_str.startswith(('di, ', 'ax, ')):
            for b in (dsb, base):
                s = cm.pstring(p['img'], b + nn[0][1])
                if s and len(s) >= 3:
                    t += '  "%s"' % s[:50]
                    break
        out.append((tok, nn, t, None, None, a))
    return tidy(p, out, dsb, base)


INV = {'je': 'jne', 'jne': 'je', 'jb': 'jae', 'jae': 'jb', 'jbe': 'ja', 'ja': 'jbe', 'jl': 'jge', 'jge': 'jl',
       'jle': 'jg', 'jg': 'jle'}


def raw_string(p, at):
    n = p['img'][at] if at < len(p['img']) else 0
    return p['img'][at + 1:at + 1 + n].decode('latin1')


def tidy(p, t, dsb, base):
    """Rewrites that say the same in both programs: a short jump over a long one, a text argument (a copy from the
    code segment to a local, or a pointer into DS), a cell address read from DS (`mov ax, [860h]; add ax, 7C00h`)."""
    out, k = [], 0
    while k < len(t):
        txt = [x[2] for x in t[k:k + 8]]
        # jcc +3; jmp X
        if len(txt) > 1 and txt[0] and txt[0].split()[0] in INV and txt[1].startswith('jmp 0x') and k + 2 < len(t) and \
                t[k][4] is not None and t[k][4] == t[k + 2][5]:
            j = INV[txt[0].split()[0]]
            out.append((j + ' @', [], j + ' ' + txt[1].split()[1], None))
            k += 2
            continue
        # text argument
        off = 0
        if len(txt) > 6 and txt[0].startswith('lea di, [bp') and txt[1:3] == ['push ss', 'push di'] and \
                txt[3].startswith('mov di, ') and txt[4:6] == ['push cs', 'push di'] and txt[6].startswith('call root'):
            off = 7
            m = txt[3]
        elif len(txt) > 2 and txt[0].startswith('mov di, ') and txt[1] in ('push cs', 'push ds') and \
                txt[2] == 'push di':
            off = 3
            m = txt[0]
        if off == 0 and len(txt) > 1 and txt[0] == 'xor ax, ax' and re.match(r'mov word ptr es:\[di \+ [^,]*\], ax$', txt[1]) \
                and not (len(txt) > 2 and txt[2].endswith(', ax')):  # a word cleared: a cell that became a byte
            x = t[k + 1]
            out.append(('mov ptr es:[di+#], #', x[1] + [('imm', 0)], x[2][:-2] + '0', None))
            k += 2
            continue
        if off:
            mo = re.match(r'mov di, (0x[0-9a-f]+|\d+)', m)
            if mo:
                at = (base if 'push cs' in txt[:off] else dsb) + int(mo.group(1), 0)
                w = raw_string(p, at)
                if w == '' or w.isprintable():
                    out.append(('push TEXT', [('text', w)], 'push "%s"' % w, None))
                    k += off
                    continue
        # cell address constant in DS
        if len(txt) > 1 and re.match(r'mov ax, word ptr \[0x[0-9a-f]+\]', txt[0]) and txt[1] == 'add ax, 0x7c00':
            v = int(re.search(r'\[(0x[0-9a-f]+)\]', txt[0]).group(1), 16)
            val = p['img'][dsb + v] | p['img'][dsb + v + 1] << 8
            for q in range(k + 2, min(k + 8, len(t))):
                if t[q][2] == 'add di, ax':
                    t[q] = ('SKIP', [], '', None, None, None)
                elif re.search(r'es:\[di - 0x7c00\]', t[q][2]):
                    x = t[q]
                    t[q] = (x[0], [(a, val if b == 0x8400 else b) for a, b in x[1]],
                            x[2].replace('di - 0x7c00', 'di + 0x%x' % val), None, x[4], x[5])
                    break
            k += 2
            continue
        if t[k][0] != 'SKIP':
            out.append(t[k][:4])
        k += 1
    return out


def run(a):
    d = json.load(open(a.match))
    md = cm.capstone.Cs(cm.capstone.CS_ARCH_X86, cm.capstone.CS_MODE_16)
    md.detail = True
    B = load('base', a.base, 'por', d, int(a.base_ds, 16))
    T = load('dkk', a.target, 'cotab', d, 0x0BCE)
    cok = int(a.base_ds, 16) == 0x0BC6
    p2c = {x['por']: x['cotab'] for x in d['pairs']}
    toks = {x['cotab']: (tokens(B, x['por'], md, False), tokens(T, x['cotab'], md, cok)) for x in d['pairs']}
    votes = {'call': collections.defaultdict(collections.Counter), 'mem': collections.defaultdict(collections.Counter), 'field': collections.defaultdict(collections.Counter)}
    aligned = {}
    for c, (x, y) in toks.items():
        sm = difflib.SequenceMatcher(None, [t[0] for t in x], [t[0] for t in y], autojunk=False)
        aligned[c] = sm.get_opcodes()
        for tag, i1, i2, j1, j2 in aligned[c]:
            if tag != 'equal' or (i2 - i1 < 4 and len(x) > 12):
                continue
            for k in range(i2 - i1):
                if x[i1 + k][3] is not None and y[j1 + k][3] is not None:
                    votes['call'][x[i1 + k][3]][y[j1 + k][3]] += 1
                for (ka, va), (kb, vb) in zip(x[i1 + k][1], y[j1 + k][1]):
                    if ka in ('mem', 'arr') or (ka in ('imm', 'cs', 'ds') and va >= 0x100):
                        votes['mem'][va][vb] += 1
                    elif ka == 'field' and va != vb:
                        votes['field'][va][vb] += 1
    top = {v: c.most_common(1)[0] for v, c in votes['mem'].items()}

    def same(ka, va, vb):
        if ka in ('seg', 'local') or va == vb:
            return True
        if ka == 'text':
            return False
        if ka in ('mem', 'arr') or (ka in ('imm', 'cs', 'ds') and va >= 0x100):
            n = votes['mem'][va][vb]
            if n >= 2 and n >= top[va][1] * 0.5 or (ka in ('mem', 'arr') and va in top and top[va][0] == vb):
                return True
            for w in range(-24, 25):  # a neighbour in the same table moved by the same distance
                if w and va + w in top and top[va + w][0] == vb + w and top[va + w][1] >= 2:
                    return True
            return False
        if ka == 'field':
            if cok and vb in FIELD.get(va, ()):
                return True
            if va == 2 * vb:  # a word cell that became a byte
                return True
            return votes['field'][va][vb] >= 4 and not (cok and va in FIELD)
        return False
    res = {}
    for c, (x, y) in toks.items():
        lines, resid = [], 0
        for tag, i1, i2, j1, j2 in aligned[c]:
            if tag == 'equal':
                for k in range(i2 - i1):
                    s, t = x[i1 + k], y[j1 + k]
                    if s[3] is not None:
                        cv = votes['call'][s[3]]
                        if p2c.get(s[3]) != t[3] and not (cv[t[3]] >= 3 and cv[t[3]] >= 0.7 * sum(cv.values())):
                            lines.append('~ %s => %s%s' % (s[2], t[2], '' if s[3] in p2c else ' (unpaired)'))
                            resid += 1
                        continue
                    bad = [(ka, va, vb) for (ka, va), (kb, vb) in zip(s[1], t[1]) if not same(ka, va, vb)]
                    if bad:
                        lines.append('~ %s => %s' % (s[2], t[2]))
                        resid += 1
            else:
                lines += ['- ' + s[2] for s in x[i1:i2]] + ['+ ' + s[2] for s in y[j1:j2]]
                resid += (i2 - i1) + (j2 - j1)
                lines.append('.')
        res[label(T, c)] = {'n': len(y), 'resid': resid, 'diff': lines}
    for x in d['pairs']:
        r = res[label(T, x['cotab'])]
        r.update({'pair': label(B, x['por']), 'sim': x['sim'], 'conf': x['conf'], 'grade': x['grade'], 'sub': x['sub'],
                  'how': x['how'], 'bn': len(toks[x['cotab']][0])})
    json.dump({'rows': res, 'field_votes': {'%x' % k: {'%x' % b: n for b, n in v.most_common(4)}
                                            for k, v in sorted(votes['field'].items())}}, open(a.out, 'w'), indent=0)
    print(len(res), 'rows; resid 0:', sum(r['resid'] == 0 for r in res.values()), '; 1-12:',
          sum(0 < r['resid'] <= 12 for r in res.values()), '; more:', sum(r['resid'] > 12 for r in res.values()))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--match', required=True)
    ap.add_argument('--base', required=True)
    ap.add_argument('--base-ds', required=True)
    ap.add_argument('--target', required=True)
    ap.add_argument('--out', required=True)
    run(ap.parse_args())


if __name__ == '__main__':
    main()
