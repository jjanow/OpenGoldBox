"""insdiff.py COK_ADDR CURSE_ADDR N [full] — instruction diff of a CoK v1.2 routine against its Curse v1.3 partner.

Addresses as tpov_NNNN:off (converted with cok12/bin/cokaddr and cotab13/bin/cotabaddr); N instructions from each.
Without 'full', immediates are masked, so only changed instructions show (moved addresses hidden). Needs
GOLDBOX_COK_DIR and GOLDBOX_COTAB_DIR. Used for the s226 hand grades (tpov_0116:0ad8/0e08, tpov_0111 rows).
"""
import difflib, os, re, subprocess, sys
from capstone import Cs, CS_ARCH_X86, CS_MODE_16

GH = os.path.expanduser('~/snap/ghidra/common/')


def off(tool, addr):
    out = subprocess.run([GH + tool, addr], capture_output=True, text=True, check=True).stdout
    return int(re.search(r'0x([0-9A-F]+)\s*$', out).group(1), 16)


def dis(path, o, n):
    m = open(path, 'rb').read()
    md = Cs(CS_ARCH_X86, CS_MODE_16)
    return [(i.address - o, f'{i.mnemonic} {i.op_str}') for _, i in zip(range(n), md.disasm(m[o:o + n * 8], o))]


def main():
    ck, cu, n = sys.argv[1], sys.argv[2], int(sys.argv[3])
    full = len(sys.argv) > 4 and sys.argv[4] == 'full'
    a = dis(os.environ['GOLDBOX_COK_DIR'] + '/GAME.OVR', off('cok12/bin/cokaddr', ck), n)
    b = dis(os.environ['GOLDBOX_COTAB_DIR'] + '/GAME.OVR', off('cotab13/bin/cotabaddr', cu), n)
    key = (lambda s: s) if full else (lambda s: re.sub(r'0x[0-9a-f]+', '#', s))
    sm = difflib.SequenceMatcher(None, [key(x[1]) for x in a], [key(x[1]) for x in b], autojunk=False)
    for tag, i1, i2, j1, j2 in sm.get_opcodes():
        if tag != 'equal':
            print(tag, [f'{hex(x[0])} {x[1]}' for x in a[i1:i2]], '|', [f'{hex(x[0])} {x[1]}' for x in b[j1:j2]])


main()
