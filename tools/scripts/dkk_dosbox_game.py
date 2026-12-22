#!/usr/bin/env python3
"""Build a ready-to-run Death Knights of Krynn v1.10 folder for DOSBox-X tests from an unpacked game folder.

    python3 -I dkk_dosbox_game.py GAMEDIR OUTDIR [--no-patch] [--trace] [--cok COKDIR]

GAMEDIR is the unpacked v1.10 folder (DISK1.ARJ and SAVE.ARJ extracted, e.g. $GOLDBOX_DKK_DIR); it is only read.
Private test-rig helper (held back from the public export): it holds byte patterns of the game program.

What it does (all on the copy in OUTDIR):
1. Copies GAMEDIR into OUTDIR and the shipped party (SAVGAMA.PTY, CHRDATA1-6 .GAM/.WIZ/.JNK/.EFF, VAULTA.DAT) into
   OUTDIR/SAVE as slot A. --cok copies Champions' save files (SAVGAM?.DAT, *.SAV, *.WHO, *.STF, *.SFX) from
   COKDIR into OUTDIR/KRYNN/SAVE (the program's default path), for its own import.
   DKK.CFG is written as START.EXE writes it after the answers 2 (EGA), 5 (silent), 3 (neither) and two Returns (the
   default save paths C:\\SAVE and, for Champions' characters, C:\\KRYNN\\SAVE).
2. Journal-word patch: GAME.OVR 0x413B (tpov_0035:0232). After the typed word is compared with the answer (StrCmp),
   the loop's `je` (0x4152) becomes `jmp` and the final `jne` (0x416D) two NOPs, so the first answer is accepted. The
   question is still asked. --no-patch skips it.
3. --trace: ECL per-opcode trace hook. GAME.OVR 0x351D (tpov_002f:2d00: the copy of the current opcode DS:C60D into
   the previous-opcode cell DS:C60C) -> INT 65h + 4 NOPs, and ECLTRACE.COM built from tools/dosbox/ecltrace_dkk.s (GNU
   as/ld) into OUTDIR. Needs DOSBox-X `bochs debug port e9 = true`; without the handler the game crashes at the
   first script. Method: docs/re/dosbox-trace-method.md "Death Knights of Krynn (v1.10)".
"""
import argparse
import pathlib
import shutil
import subprocess
import tempfile

REPO = pathlib.Path(__file__).resolve().parents[2]
# cmp [bp-4],3; je +16; lea di,[bp-XXX]; push ss; push di; lea di,[bp-105]; push ss; push di; call far StrCmp; je +3
PROTECT = 0x413B
PROTECT_OLD = bytes.fromhex('807EFC0374168DBEFBFD16578DBEFBFE16579AC90B070A7403E9')
JE, JNE = 0x17, 0x32
RESULT = bytes.fromhex('7506C646FF01')          # jne +6; mov [bp-1],1 after the second StrCmp
CFG = ('E', 'S', 'N', 'C:\\SAVE\\', 'C:\\KRYNN\\SAVE\\', 'F') + ('0',) * 14   # as START writes it: EGA, silent, no pad or mouse
TRACE_AT = 0x351D                                # v1.10 ECL run loop: mov al,[C60D]; mov [C60C],al
TRACE_OLD = bytes.fromhex('A00DC6A20CC6')
TRACE_NEW = bytes.fromhex('CD6590909090')        # int 65h; nop x4


def build_ecltrace(out):
    src = REPO / 'tools' / 'dosbox' / 'ecltrace_dkk.s'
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
    ap.add_argument('--cok', help='folder with Champions of Krynn save files, copied to KRYNN/SAVE')
    a = ap.parse_args()
    src = pathlib.Path(a.gamedir).resolve()
    out = pathlib.Path(a.outdir).resolve()
    if not (src / 'GAME.OVR').is_file():
        raise SystemExit(f'no GAME.OVR in {src}')
    shutil.copytree(src, out)                    # fails if OUTDIR exists
    (out / 'SAVE').mkdir()
    for f in sorted(out.iterdir()):
        if f.name in ('SAVGAMA.PTY', 'VAULTA.DAT') or f.name.startswith('CHRDATA'):
            shutil.copyfile(f, out / 'SAVE' / f.name)
    (out / 'DKK.CFG').write_bytes(''.join(x + '\r\n' for x in CFG).encode())
    if a.cok:
        (out / 'KRYNN' / 'SAVE').mkdir(parents=True)
        for f in sorted(pathlib.Path(a.cok).iterdir()):
            if f.name.upper().startswith('SAVGAM') or f.suffix.upper() in ('.SAV', '.WHO', '.STF', '.SFX'):
                shutil.copyfile(f, out / 'KRYNN' / 'SAVE' / f.name.upper())
    ovr = out / 'GAME.OVR'
    d = bytearray(ovr.read_bytes())
    if not a.no_patch:
        at = PROTECT
        if d[at:at + len(PROTECT_OLD)] != PROTECT_OLD or d[at + JNE:at + JNE + len(RESULT)] != RESULT:
            raise SystemExit(f'journal-word check not at 0x{at:X} (not v1.10?); use --no-patch')
        d[at + JE] = 0xEB
        d[at + JNE:at + JNE + 2] = b'\x90\x90'
        print('GAME.OVR patched at 0x4152/0x416D (the journal word accepts any answer)')
    if a.trace:
        if d[TRACE_AT:TRACE_AT + 6] != TRACE_OLD:
            raise SystemExit('ECL run loop not at 0x351D (not v1.10?); no trace patch')
        d[TRACE_AT:TRACE_AT + 6] = TRACE_NEW
        build_ecltrace(out)
        print('GAME.OVR patched at 0x351D (ECL trace hook INT 65h); ECLTRACE.COM built')
    ovr.write_bytes(d)
    print(f'ready: {out}')


if __name__ == '__main__':
    main()
