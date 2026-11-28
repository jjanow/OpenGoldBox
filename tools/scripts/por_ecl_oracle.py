#!/usr/bin/env python3
"""The ECL VM's top run by the program itself (por_emu.py, unicorn), for GoldBox.Core's EclLoopProgramTests
(docs/re/ecl-format.md "Instructions and control flow", routine-ledger.md "ECL opcode handlers").

Usage: python3 -I por_ecl_oracle.py GAMEDIR OUT.json.gz     (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Three kinds of case:
- dispatch: the dispatcher 0x3C73 once for every opcode 0..255 in DS:6F7F, every handler entry trapped (logged,
  returned at once): the handler reached, or none (the PC DS:49ED unchanged).
- chkparty: CHKPARTY's helper 0x211D on a made-up caller frame (four destinations, three bytes and a signed byte),
  the VM writer 0x814A run as it is, VM zones and a current record (DS:5D92) made up.
- run: the run loop 0x3EB7 from each vector of every shipped script (and made-up byte runs), with the control-flow,
  compare, arithmetic, RANDOM, SAVE, table and EXIT handlers run as they are (operand loader, reader, writer, IF skip
  0x9379 included) and every other handler trapped: it stops the loop (DS:442E := 1) and is logged. Each pass logs
  PC, opcode and previous opcode (DS:6F7E); a run is capped at 300 passes (DS:442E set at 0x3EC5), and some runs set
  DS:49FF (party destroyed) before the run or at a pass. Out: the log, the VM zones, the six flags DS:6F78-7D, the
  GOSUB depth, the position bytes, the disk byte and RandSeed.
GetMem / FreeMem (the GOSUB stack) come from the emulator's arena. The scripts are the player's; the output goes in
tests/fixtures-private.

Ledger entry. Roots: 0x3C73, 0x211D, 0x3EB7. Trapped: in dispatch every handler entry of the chain (0x0D47 ... 0x3BC3);
in run the handlers not listed in RUN_REAL (below), the wall-set loader 0x2F6FF (logged), S:B1BF GetMem and S:B1D4
FreeMem (START 0AF8:023F / 0254), S:41F8 (START 03F1:02E8, EXIT's area message); 0x3EC5 is hooked (pass log, cap,
DS:49FF). In chkparty nothing is trapped (0x814A, 0x7F47 and START 0x896A run).
"""
import gzip
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu  # noqa: E402
import dax  # noqa: E402
import ecl  # noqa: E402
from capstone import Cs, CS_ARCH_X86, CS_MODE_16  # noqa: E402

DISPATCH, RUNLOOP, CHKHELP = 0x3C73, 0x3EB7, 0x211D
PASS = 0x3EC5
WALLSET = 0x2F6FF
GETMEM, FREEMEM, AREA_MSG = (0xAF8, 0x23F), (0xAF8, 0x254), (0x3F1, 0x2E8)
UNIT = 0xD46                       # the unit holding the dispatcher (near call targets are unit offsets)
# Handlers run as they are in "run": EXIT, GOTO, GOSUB, COMPARE, ADD..MUL, RANDOM, SAVE, RETURN, CMPAND, the IFs,
# AND/OR, GETTABLE, SAVETABLE, ON GOTO / ON GOSUB.
RUN_REAL = {0x0D47, 0x0E3A, 0x0E57, 0x0E6C, 0x0EE9, 0x0F7A, 0x0FD8, 0x17E5, 0x1833, 0x1898, 0x1B35, 0x1BA4, 0x1C02,
            0x263E}
CAP = 300


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


def handlers(ovr):
    """The dispatcher's compare chain: handler GAME.OVR offset per opcode (the ecldisp.py walk)."""
    md = Cs(CS_ARCH_X86, CS_MODE_16)
    out, pending = {}, []
    for ins in md.disasm(ovr[0x3C76:0x3EB5], 0x3C76 - UNIT):
        if ins.mnemonic == 'cmp' and ins.op_str.startswith('al,'):
            pending.append(int(ins.op_str.split(',')[1], 16))
        elif ins.mnemonic == 'call':
            for op in pending:
                out[op] = UNIT + int(ins.op_str, 16)
            pending = []
    return out


class EclOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        self.table = handlers(ovr)
        self.hit = None
        self.mode = 'dispatch'
        self.log = []
        self.passes = 0
        self.kill_at = None
        for h in sorted(set(self.table.values())):
            e.trap_ovr(h, self._handler(h))

        def getmem(em):
            seg, off = em.alloc(em.arg(0))
            em.uc.reg_write(__import__('unicorn').x86_const.UC_X86_REG_DX, seg)
            em.pop_ret(2, off)
        e.trap_start(*GETMEM, getmem)
        e.trap_start(*FREEMEM, Emu.ret(6))
        e.trap_start(*AREA_MSG, Emu.ret(14))
        e.trap_ovr(WALLSET, lambda em: (self.log.append(['wallset', em.arg(2) & 0xFF, em.arg(0) & 0xFF]),
                                        em.pop_ret(4)))
        e.trap_ovr(PASS, self._pass)

    def _handler(self, h):
        def f(em):
            if self.mode == 'run' and h in RUN_REAL:
                return          # run it: the trap only observes the entry
            self.hit = h
            if self.mode == 'run':
                self.log.append(['host', h])
                em.set_dsb(0x442E, 1)
            em.pop_ret(0)
        return f

    def _pass(self, em):
        if self.mode != 'run':
            return
        if em.dsb(0x442E) or em.dsb(0x49FF):
            return
        if self.kill_at is not None and self.passes == self.kill_at:
            em.set_dsb(0x49FF, 1)
            self.log.append(['kill', self.passes])
            return
        if self.passes >= CAP:
            em.set_dsb(0x442E, 1)
            self.log.append(['cap', self.passes])
            return
        self.passes += 1
        pc = em.dsw(0x49ED)
        op = self.script_byte(pc)
        self.log.append([pc, op, em.dsb(0x6F7F)])   # PC, the opcode about to be fetched, the one before it

    # ---- memory ----
    @staticmethod
    def lin(p):
        return p[0] * 16 + p[1]

    def fresh(self, rnd, block):
        e = self.e
        e.reset_heap()
        self.z = {}
        for name, ptr, size in (('4900', 0x49D2, 0x800), ('6B00', 0x49D6, 0x800), ('9700', 0x49DA, 0x400),
                                ('9900', 0x49DE, 0x1E00)):
            p = e.alloc(size)
            e.set_dsptr(ptr, p)
            self.z[name] = (p, size)
        for name in ('4900', '6B00', '9700'):
            p, size = self.z[name]
            words = [0 if rnd.random() < 0.9 else rnd.choice([1, 2, 255, rnd.randrange(16), rnd.randrange(65536)])
                     for _ in range(size // 2)]
            e.wb(self.lin(p), struct.pack('<%dH' % len(words), *words))
        p, size = self.z['9900']
        e.wb(self.lin(p), block[:size])
        rec = e.alloc(0x11D)
        recb = bytearray(rnd.randrange(256) for _ in range(0x11D))
        recb[0x104:0x108] = bytes(4)          # the party link: no next member
        recb = bytes(recb)
        e.wb(self.lin(rec), recb)
        e.set_dsptr(0x5D92, rec)
        e.set_dsptr(0x5D96, rec)
        e.set_dsptr(0x6F70, (0, 0))
        e.set_dsb(0x84E2, 0)
        e.set_dsb(0x4430, 0)
        e.set_dsb(0x49FF, 0)
        e.set_dsb(0x442E, 0)
        e.set_dsb(0x5376, rnd.randrange(1, 9))
        e.set_dsb(0x6AAD, rnd.randrange(16))
        e.set_dsb(0x6AAE, rnd.randrange(16))
        e.set_dsb(0x6AAF, rnd.choice([0, 2, 4, 6]))
        flags = [rnd.randrange(2) for _ in range(6)]
        e.wb(e.ds(0x6F78), bytes(flags))
        e.set_dsb(0x6F7F, rnd.randrange(0x3E))
        seed = rnd.randrange(1 << 32)
        e.set_randseed(seed)
        self.rec = rec
        self.log = []
        self.passes = 0
        return {'record': recb.hex(), 'disk': e.dsb(0x5376), 'pos': list(e.rb(e.ds(0x6AAD), 3)), 'flags': flags,
                'prevOp': e.dsb(0x6F7F), 'seed': seed, 'zones': self.zones()}

    def zones(self):
        """The word zones as sparse [index, value] lists (the non-zero words)."""
        out = {}
        for n, (p, s) in self.z.items():
            if n == '9900':
                continue
            w = struct.unpack('<%dH' % (s // 2), self.e.rb(self.lin(p), s))
            out[n] = [[i, v] for i, v in enumerate(w) if v]
        return out

    def script_diff(self, initial):
        p, size = self.z['9900']
        now = self.e.rb(self.lin(p), size)
        init = initial[:size].ljust(size, b'\0')
        return [[i, now[i]] for i in range(size) if now[i] != init[i]]

    def script_byte(self, pc):
        p, size = self.z['9900']
        return self.e.rb(self.lin(p) + ((pc + 0x6700) & 0xFFFF), 1)[0]

    def gosub_depth(self):
        n = 0
        o, s = struct.unpack('<HH', self.e.rb(self.e.ds(0x6F70), 4))
        while (s, o) != (0, 0) and n < 1000:
            n += 1
            o, s = struct.unpack('<HH', self.e.rb(s * 16 + o + 2, 4))
        return n


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    gamedir, out = sys.argv[1], sys.argv[2]
    x = EclOracle(gamedir)
    e = x.e
    rnd = random.Random(20261128)
    dispatch = []
    x.mode = 'dispatch'
    for op in range(256):
        x.hit = None
        e.set_dsb(0x6F7F, op)
        e.set_dsw(0x49ED, 0x9A00)
        e.call(DISPATCH)
        dispatch.append({'op': op, 'handler': x.hit, 'pc': e.dsw(0x49ED)})

    # chkparty: 0x211D(frame) reads [frame-0x13], -0x15, -0x17, -0x19 (destinations) and the bytes -0x11, -0x10, -0xF,
    # signed -0xA.
    x.mode = 'chk'
    chk = []
    spaces = [lambda: rnd.randrange(0x4900, 0x4D00), lambda: rnd.randrange(0x6B00, 0x6F00),
              lambda: rnd.randrange(0x9700, 0x9900), lambda: rnd.randrange(0x9900, 0xB700),
              lambda: rnd.choice([0xC04B, 0xC04C, 0xC04D, 0x6B20, 0x6B48, 0x6BB8, 0x6BBB, 0x6BF7, 0x6C0C, 0x6E12, 0x00B8,
                                  0x1234, 0xD022])]
    for _ in range(400):
        st = x.fresh(rnd, bytes(0x1E00))
        dsts = [rnd.choice(spaces)() for _ in range(4)]
        vals = [rnd.choice([0, 1, rnd.randrange(256)]) for _ in range(3)] + [rnd.choice([0, 1, 0xFF, rnd.randrange(256)])]
        frame = 0xE000
        for off, a in zip((0x13, 0x15, 0x17, 0x19), dsts):
            e.wb(0x2000 * 16 + frame - off, struct.pack('<H', a))
        for off, v in zip((0x11, 0x10, 0x0F, 0x0A), vals):
            e.wb(0x2000 * 16 + frame - off, [v])
        e.call(CHKHELP, (frame,))
        st.update(dsts=dsts, values=vals, after=x.zones(), recordAfter=e.rb(x.lin(x.rec), 0x11D).hex(),
                  posAfter=list(e.rb(e.ds(0x6AAD), 3)), diskAfter=e.dsb(0x5376), log=x.log)
        chk.append(st)

    # run
    x.mode = 'run'
    blocks = {}
    for path in ecl.ecl_files(gamedir):
        disk = int(os.path.basename(path)[3:-4])
        for bid, b in dax.DaxFile(path).blocks():
            blocks['%d.%d' % (disk, bid)] = b
    runs = []
    keys = sorted(blocks, key=lambda k: tuple(map(int, k.split('.'))))
    for key in keys:
        b = blocks[key]
        vec = [struct.unpack_from('<H', b, ecl.PREFIX + 4 * k + 2)[0] for k in range(ecl.NVEC)]
        for k in range(ecl.NVEC):
            for rep in range(4):
                st = x.fresh(rnd, b[ecl.PREFIX:])
                x.kill_at = None
                if rep == 3:
                    x.kill_at = rnd.randrange(0, 12)
                e.call(RUNLOOP, (vec[k],))
                st.update(script=key, vector=k, pc=vec[k], killAt=x.kill_at, log=x.log, after=x.zones(),
                          flagsAfter=list(e.rb(e.ds(0x6F78), 6)), gosub=x.gosub_depth(), pcAfter=e.dsw(0x49ED),
                          stop=e.dsb(0x442E), dead=e.dsb(0x49FF), posAfter=list(e.rb(e.ds(0x6AAD), 3)),
                          diskAfter=e.dsb(0x5376), seedAfter=e.randseed(), recordAfter=e.rb(x.lin(x.rec), 0x11D).hex(),
                          scriptDiff=x.script_diff(b[ecl.PREFIX:]))
                runs.append(st)
    # made-up byte runs: an unhandled opcode (0x1F, >= 0x3E) after a few pure ones, and a dead party at the start
    for rep in range(40):
        code = bytearray(0x1E00)
        n = rnd.randrange(0, 4)
        p = 0x20
        for _ in range(n):
            code[p:p + 7] = bytes([0x09, 0x00, rnd.randrange(256), 0x01, 0x00, 0x97])  + b'\x00'  # SAVE #v, [$9700]
            p += 6
        code[p] = rnd.choice([0x1F, 0x3E, 0x40, 0x7F, 0xFF])
        st = x.fresh(rnd, bytes(code))
        x.kill_at = 0 if rep % 10 == 9 else None
        if rep % 10 == 8:
            e.set_dsb(0x49FF, 1)
        st['deadBefore'] = e.dsb(0x49FF)
        e.call(RUNLOOP, (0x9920,))
        st.update(script='made-up', code=bytes(code[:p + 1]).hex(), vector=-1, pc=0x9920, killAt=x.kill_at, log=x.log,
                  after=x.zones(), flagsAfter=list(e.rb(e.ds(0x6F78), 6)), gosub=x.gosub_depth(),
                  pcAfter=e.dsw(0x49ED), stop=e.dsb(0x442E), dead=e.dsb(0x49FF), posAfter=list(e.rb(e.ds(0x6AAD), 3)),
                  diskAfter=e.dsb(0x5376), seedAfter=e.randseed(), recordAfter=e.rb(x.lin(x.rec), 0x11D).hex(),
                  scriptDiff=x.script_diff(bytes(code)))
        runs.append(st)
    with gzip.open(out, 'wt') as f:
        json.dump({'source': 'GAME.OVR v1.3 0x3C73 / 0x211D / 0x3EB7 under unicorn (tools/scripts/por_ecl_oracle.py)',
                   'real': sorted(RUN_REAL), 'blocks': {k: v.hex() for k, v in blocks.items()},
                   'dispatch': dispatch, 'chkparty': chk, 'runs': runs}, f, indent=0)
    print('%d dispatch, %d chkparty, %d runs' % (len(dispatch), len(chk), len(runs)))
    return 0


if __name__ == '__main__':
    sys.exit(main())
