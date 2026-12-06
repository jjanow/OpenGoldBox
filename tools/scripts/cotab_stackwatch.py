#!/usr/bin/env python3
"""Decode the port-E9 log of SWATCH.COM (tools/dosbox/stackwatch_cotab.s): who wrote the two stack cells Curse's
cone routine reads before writing them, with the call chain of each write.

    cotab_stackwatch.py PROBE.txt [--export DIR] [--last N]

PROBE.txt: the E9 lines (grep -a 'E9h' LOG | sed 's/.*E9h: //'). DIR: the retrore export of the program
(image.bin + map.json; default ~/snap/ghidra/common/cotab13/cotab13.export). Code addresses are found by their
bytes, so the overlay units' load segments need not be known. docs/re/dosbox-trace-method.md "Stack cell watch".
"""
import argparse, json, os, re, struct


def load(export):
    img = open(os.path.join(export, 'image.bin'), 'rb').read()
    units = sorted(json.load(open(os.path.join(export, 'map.json')))['units'], key=lambda u: u['linear'])
    return img, units


def name(units, lin):
    for u in units:
        if u['linear'] <= lin < u['linear'] + u['size']:
            return '%s:%04x' % (u['name'], lin - u['linear'])
    return 'linear %x' % lin


def find(img, units, code, at):
    """code[at] is the byte at the address looked for; match the bytes before it (far-call operands as wildcards)."""
    for n in (at, 9, 7, 5, 3):
        if n > at:
            continue
        pre = code[at - n:at]
        pat = b''
        i = 0
        while i < len(pre):
            if pre[i] == 0x9A and i + 5 <= len(pre):
                pat += b'\x9a....'
                i += 5
            else:
                pat += re.escape(pre[i:i + 1])
                i += 1
        hits = [m.end() for m in re.finditer(pat, img, re.S)]
        if len(hits) == 1:
            return name(units, hits[0])
        if len(hits) > 1 and n == 3:
            return '%d places' % len(hits)
    return '?'


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('probe')
    ap.add_argument('--export', default=os.path.expanduser('~/snap/ghidra/common/cotab13/cotab13.export'))
    ap.add_argument('--last', type=int, default=8)
    a = ap.parse_args()
    img, units = load(a.export)
    lines, cur = [], None
    for l in open(a.probe, errors='replace').read().split('\n'):
        if l[:2] in ('C ', 'G ', 'W '):
            lines.append(l.strip())
        elif lines and lines[-1].startswith('W ') and l.strip():
            lines[-1] += l.strip()            # the log wraps long lines
    block = []

    def flush():
        for cell in '01':
            ws = [w for w in block if w[2] == cell][-a.last:]
            for w in ws:
                b = bytes.fromhex(w[4:4 + 228])
                ip, cs, val, sp, mk, bp = struct.unpack_from('<6H', b, 0)
                top = struct.unpack_from('<4H', b, 12)
                print('  cell %s := %04X at SP %04X BP %04X %s  after %s  (stack %s)' % (
                    cell, val, sp, bp, chr(mk & 255), find(img, units, b[20:34], 10),
                    ' '.join('%04X' % t for t in top)))
                chain = []
                for k in range(5):
                    o = 34 + 16 * k
                    chain.append(find(img, units, b[o + 4:o + 16] + b'\0', 12))
                print('      from ' + ' < '.join(chain))
        block.clear()

    for l in lines:
        if l.startswith('W '):
            block.append(l)
        else:
            if l.startswith('C '):
                flush()
            print(l)
    flush()


if __name__ == '__main__':
    main()
