#!/usr/bin/env python3
"""Build a ready-to-run Champions of Krynn v1.2 folder for DOSBox-X tests from an unpacked game folder.

    python3 -I cok_dosbox_game.py GAMEDIR OUTDIR [--no-patch] [--trace]

GAMEDIR is the unpacked v1.2 folder (DISK1-3.ARJ extracted, e.g. $GOLDBOX_COK_DIR); it is only read.
Private test-rig helper (held back from the public export): it holds byte patterns of the game program.

What it does (all on the copy in OUTDIR):
1. Copies GAMEDIR into OUTDIR and the shipped party (SAVGAMA.DAT, CHRDATA1-6 .SAV/.STF/.SFX, slot A) into
   OUTDIR/SAVE: START asks "PATH TO SAVE DATA (DEFAULT = C:\\SAVE)" on every start (Return takes the default) and
   writes KRYNN.CFG; the Load finds slot A there.
2. Journal-word patch: GAME.OVR, the two copy-protection word lookups (survey-cok.md: tpov_0041, OVR 0x508A, the
   start-up check; tpov_009a, OVR 0x1AC2B, the second one). Each holds SotSB's shape: after the typed word is
   compared with the answer (StrCmp), the loop's `je` (+0x17, leave the loop on a match) becomes `jmp` and the
   final `jne` (+0x32 in the first, +0x2D in the second: `jne +6; mov [bp-1],1`) becomes two NOPs, so the first
   answer is accepted. The question is still asked. --no-patch skips it.
3. --trace: ECL per-opcode trace hook. GAME.OVR 0x446E (the first 6 bytes of the run-loop body after the two stop
   tests, loop entry tpov_003e:3add, OVR 0x4449: the copy of the current opcode DS:72E7 into the previous-opcode
   cell DS:72E6) -> INT 66h + 4 NOPs, and ECLTRACE.COM built from tools/dosbox/ecltrace_cok.s (GNU as/ld) into
   OUTDIR. Needs DOSBox-X `bochs debug port e9 = true`; without the handler the game crashes at the first script.
   Lines `E pppp oo ff ss dd` (PC, opcode, flags, script id, disk), one state dump before the first.
   Nothing in START.EXE (expanded) or GAME.OVR uses INT 66h. Method: docs/re/dosbox-trace-method.md.

Then: tools/scripts/dosbox_xvfb.sh start :N OUTDIR $'ECLTRACE\\nSTART'   (MACHINE=ega). START asks the graphics,
sound and input questions and the save path on every start (answers 2 EGA, 6 silent, 3 neither, Return);
cok_trace_record.sh sends them, then the boot keys to slot A (in its header).
"""
import argparse
import pathlib
import shutil
import subprocess
import tempfile

REPO = pathlib.Path(__file__).resolve().parents[2]
# cmp [bp-4],3; je +16; lea di,[bp-XXX]; push ss; push di; lea di,[bp-105]; push ss; push di; call far StrCmp; je +3
PROTECT = [  # (offset, bytes, je at, jne at)
    (0x508A, bytes.fromhex('807EFC0374168DBEF8FD16578DBEFBFE16579AC90B460A7403E9'), 0x17, 0x32),
    (0x1AC2B, bytes.fromhex('807EFC0374168DBEF8FC16578DBEFBFE16579AC90B460A7403E9'), 0x17, 0x2D),
]
RESULT = bytes.fromhex('7506C646FF01')          # jne +6; mov [bp-1],1 after the second StrCmp
TRACE_AT = 0x446E                                # v1.2 ECL run loop: mov al,[72E7]; mov [72E6],al
TRACE_OLD = bytes.fromhex('A0E772A2E672')
TRACE_NEW = bytes.fromhex('CD6690909090')        # int 66h; nop x4


def build_ecltrace(out):
    src = REPO / 'tools' / 'dosbox' / 'ecltrace_cok.s'
    with tempfile.TemporaryDirectory() as td:
        obj = pathlib.Path(td) / 'e.o'
        subprocess.run(['as', '-o', str(obj), str(src)], check=True)
        subprocess.run(['ld', '-Ttext=0x100', '--oformat=binary', '-o', str(out / 'ECLTRACE.COM'), str(obj)],
                       check=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('gamedir')
    ap.add_argument('outdir')
    ap.add_argument('--no-patch', action='store_true')
    ap.add_argument('--trace', action='store_true', help='patch the ECL run loop and build ECLTRACE.COM')
    a = ap.parse_args()
    src = pathlib.Path(a.gamedir).resolve()
    out = pathlib.Path(a.outdir).resolve()
    if not (src / 'GAME.OVR').is_file():
        raise SystemExit(f'no GAME.OVR in {src}')
    shutil.copytree(src, out)                    # fails if OUTDIR exists
    (out / 'SAVE').mkdir()
    for f in sorted(out.iterdir()):
        if f.name == 'SAVGAMA.DAT' or f.name.startswith('CHRDATA'):
            shutil.copyfile(f, out / 'SAVE' / f.name)
    ovr = out / 'GAME.OVR'
    d = bytearray(ovr.read_bytes())
    if not a.no_patch:
        for at, pat, je, jne in PROTECT:
            if d[at:at + len(pat)] != pat or d[at + jne:at + jne + len(RESULT)] != RESULT:
                raise SystemExit(f'journal-word check not at 0x{at:X} (not v1.2?); use --no-patch')
            d[at + je] = 0xEB
            d[at + jne:at + jne + 2] = b'\x90\x90'
        print('GAME.OVR patched at 0x50A1/0x50BC and 0x1AC42/0x1AC58 (the journal word accepts any answer)')
    if a.trace:
        if d[TRACE_AT:TRACE_AT + 6] != TRACE_OLD:
            raise SystemExit('ECL run loop not at 0x446E (not v1.2?); no trace patch')
        d[TRACE_AT:TRACE_AT + 6] = TRACE_NEW
        build_ecltrace(out)
        print('GAME.OVR patched at 0x446E (ECL trace hook INT 66h); ECLTRACE.COM built')
    ovr.write_bytes(d)
    print(f'ready: {out}')


if __name__ == '__main__':
    main()
