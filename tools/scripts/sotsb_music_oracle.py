#!/usr/bin/env python3
"""Title-music fixtures from the program itself: runs Secret of the Silver Blades v1.3's music driver (SOUND.DAX block
1, docs/re/sound.md section 9.5) under unicorn with its song (block 2) and records what it writes to the sound ports on
every timer interrupt.

Usage: python3 sotsb_music_oracle.py GAMEDIR OUT.json [--device D] [--full] [--max N] [--fixed-parts]
       (D: psnd, tsnd, adlib, cms, innov, covox or all (default); unicorn 2.x; tools/scripts/dax.py reads the file)

The driver is a far-called blob: it is loaded at a paragraph (block offset 0 = CS:0100, DS = CS + 2B0h), called as
the program does (tpov_004b: function 0 with the song's far address, then function 1 with song 0), and its INT 1Ch
handler (installed by function 0, with the PIT channel 0 divisor 4000h) is then run as a real interrupt again and
again. The handler chains the old vector (an IRET here) and runs the sequencer on every second interrupt.

The output device is the one the driver's own detection picks (it is called with no option, as the program does):
the probes' IN reads are answered as that device's hardware answers them, everything else reads FFh. psnd: nothing
answers (the speaker remains); tsnd: the Tandy ROM byte FC00:0000 = 21h; adlib: port 388h reads 06h (an idle OPL2
status); cms: base+0Ah reads back what was written to base+6 at 220h; innov: the SID's +1Bh at 280h reads a changing
value, and its card test CS:26A0 is answered "found" (the detection then takes base 280h); covox: its register test
CS:2790 is answered "found" (the first port of DS:0266). 'all' runs all six (Innovation and Covox since s156). After the init DS:022E must hold the device's number or the run fails.

The play call waits for the first interrupt (its start time is the interrupt counter and it loops while that is 0):
the counter is set to 1 before the call, as the first interrupt after the init leaves it. Interrupts then run until
function 2 (busy) returns 0, or --max (default 40000). Every emu_start must end at the sentinel (no runaway).

Per interrupt the JSON holds the OUT writes in order as "port:value" (hex) joined by spaces; per run of BLOCK (25)
interrupts the first 16 hex digits of the SHA-1 of those lines joined by newlines (GoldBox.Core's tests compute the
same), or the lines themselves with --full. The init's writes are kept whole. Each run also holds "stops": function 3
called after 1, 20, 777, 3000 and 6160 interrupts (the title's end, mid-song or after it), its writes whole. The output holds port writes only; it
goes in tests/fixtures-private all the same.

--fixed-parts (s170, test rig): block 1's part reader CS:0124 patched in memory to read its size words through SS, as
the engine plays (docs/re/original-bugs.md): CS:018E `xor ax,ax; mov [bp-24h],ax; mov [bp-26h],ax; mov [bp-22h],ax;
mov si,10h; push ds; push ss; pop ds; nop` and CS:0201 the sum's `xor dx,dx; adc [bp-24h],dx` made `adc word
[bp-24h],0` to free a byte for `pop ds` at CS:0220. Gives title_music_parts_fixed.json (with the stops dropped).
"""
import hashlib
import json
import os
import struct
import sys

from unicorn import Uc, UC_ARCH_X86, UC_MODE_16, UC_HOOK_CODE, UC_HOOK_INTR, UC_HOOK_INSN
from unicorn.x86_const import (UC_X86_INS_IN, UC_X86_INS_OUT, UC_X86_REG_AX, UC_X86_REG_CS, UC_X86_REG_CX,
                               UC_X86_REG_DS, UC_X86_REG_DX, UC_X86_REG_ES, UC_X86_REG_IP, UC_X86_REG_SP,
                               UC_X86_REG_SS)

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dax  # noqa: E402

BLK = 0x2000                 # paragraph the block is loaded at
CS = BLK - 0x10              # block offset 0 = CS:0100
DSEG = CS + 0x2B0
SONG = 0x6000
SS = 0x9000
SENT = 0xF000
BLOCK = 25
DEVICES = {'psnd': 0, 'tsnd': 1, 'adlib': 2, 'cms': 3, 'innov': 4, 'covox': 5}
COUNTER = 0x293D             # CS: the handler's 32-bit interrupt counter


class MusicDriver:
    def __init__(self, drv, song, device):
        self.uc = uc = Uc(UC_ARCH_X86, UC_MODE_16)
        uc.mem_map(0, 0x100000)
        uc.mem_write(BLK * 16, drv)
        uc.mem_write(SONG * 16, song)
        uc.mem_write(SENT * 16, b'\xcf' * 16)
        uc.mem_write(0xFFFFE, b'\xff')                    # PC model byte (not a PCjr)
        if device == 'tsnd':
            uc.mem_write(0xFC000, b'\x21')                # the Tandy 1000 ROM byte the driver tests
        uc.mem_write(0, struct.pack('<HH', 0, SENT) * 256)   # every vector -> an IRET
        self.device = device
        self.writes = []
        self.p61 = 0
        self.latch = {}
        self.sid = 0
        uc.hook_add(UC_HOOK_INSN, self._out, None, 1, 0, UC_X86_INS_OUT)
        uc.hook_add(UC_HOOK_INSN, self._in, None, 1, 0, UC_X86_INS_IN)
        uc.hook_add(UC_HOOK_INTR, self._intr)
        # Innovation and Covox: the probe's card test answers "found" (the SID test CS:26A0 for each base 280h..2E0h,
        # the Covox register test CS:2790 for each port of DS:0266): the probe then takes its first base as the real
        # card would make it, and the output's init and song run as on that card. The cards' read-backs themselves are
        # not modelled `[?]` (read s156).
        probe = {'innov': 0x26A0, 'covox': 0x2790}.get(device)
        if probe is not None:
            uc.hook_add(UC_HOOK_CODE, self._found, None, CS * 16 + probe, CS * 16 + probe)

    def _found(self, uc, _addr, _size, _):
        sp = uc.reg_read(UC_X86_REG_SP)
        ip = struct.unpack('<H', uc.mem_read(SS * 16 + sp, 2))[0]   # the probe's near call: ret (the caller pops)
        uc.reg_write(UC_X86_REG_SP, sp + 2)
        uc.reg_write(UC_X86_REG_AX, 1)
        uc.reg_write(UC_X86_REG_IP, ip)

    def _out(self, uc, port, size, value, _):
        value &= 0xFF
        self.writes.append('%x:%02x' % (port, value))
        if port == 0x61:
            self.p61 = value
        if self.device == 'cms' and port == 0x226:
            self.latch[0x22A] = value

    def _in(self, uc, port, size, _):
        if port == 0x61:
            return self.p61
        if self.device == 'adlib' and port == 0x388:
            return 0x06
        if self.device == 'cms' and port in self.latch:
            return self.latch[port]
        if self.device == 'innov' and port == 0x29B:
            self.sid = (self.sid * 75 + 74) % 65537 & 0xFF
            return self.sid
        return 0xFF

    def _intr(self, uc, intno, _):
        ah = uc.reg_read(UC_X86_REG_AX) >> 8
        if intno == 0x1A and ah == 0:             # BIOS time: CX:DX = 0 (read once by the init)
            uc.reg_write(UC_X86_REG_CX, 0)
            uc.reg_write(UC_X86_REG_DX, 0)
            return
        raise RuntimeError('unexpected INT %02Xh AH=%02Xh' % (intno, ah))

    def _push(self, *words):
        sp = self.uc.reg_read(UC_X86_REG_SP)
        for w in words:
            sp -= 2
            self.uc.mem_write(SS * 16 + sp, struct.pack('<H', w & 0xFFFF))
        self.uc.reg_write(UC_X86_REG_SP, sp)

    def _run(self, seg, off, count):
        uc = self.uc
        uc.reg_write(UC_X86_REG_CS, seg)
        uc.reg_write(UC_X86_REG_IP, off)
        uc.emu_start(seg * 16 + off, SENT * 16, count=count)
        if uc.reg_read(UC_X86_REG_CS) * 16 + uc.reg_read(UC_X86_REG_IP) != SENT * 16:
            raise RuntimeError('runaway: stopped at %04x:%04x' % (uc.reg_read(UC_X86_REG_CS),
                                                                  uc.reg_read(UC_X86_REG_IP)))

    def call(self, func, p1=0, p2=0):
        uc = self.uc
        uc.reg_write(UC_X86_REG_SS, SS)
        uc.reg_write(UC_X86_REG_SP, 0xFFF0)
        uc.reg_write(UC_X86_REG_DS, 0x5000)
        uc.reg_write(UC_X86_REG_ES, 0x5000)
        self._push(p2, p1, func, SENT, 0)        # far call: (function, word, word), caller pops
        self._run(CS, 0x100, 20_000_000)
        return uc.reg_read(UC_X86_REG_AX)

    def interrupt(self):
        uc = self.uc
        off, seg = struct.unpack('<HH', uc.mem_read(0x1C * 4, 4))
        if seg == SENT:
            raise RuntimeError('INT 1Ch not hooked')
        uc.reg_write(UC_X86_REG_SS, SS)
        uc.reg_write(UC_X86_REG_SP, 0xFFF0)
        uc.reg_write(UC_X86_REG_DS, 0x5000)
        self._push(0x202, SENT, 0)
        self._run(seg, off, 2_000_000)

    def word(self, at):
        return struct.unpack('<H', self.uc.mem_read(DSEG * 16 + at, 2))[0]

    def counter(self):
        return struct.unpack('<I', self.uc.mem_read(CS * 16 + COUNTER, 4))[0]


FIXED_PARTS = [
    (0x018E, 'c746dc0000c746da0000be1000c746de0000', '31c08946dc8946da8946debe10001e161f90'),
    (0x0201, '8b46d4d1e0050c0033d20146da1156dc8bded1e38d46e003d88b078b5e0a8907',
     '8b46d4d1e0050c000146da8356dc008bded1e38d46e003d88b078b5e0a89071f'),
]


def fixed_parts(drv):
    d = bytearray(drv)
    for cs, old, new in FIXED_PARTS:
        at = cs - 0x100
        old, new = bytes.fromhex(old), bytes.fromhex(new)
        if d[at:at + len(old)] != old:
            raise RuntimeError('part reader not as expected at CS:%04X' % cs)
        d[at:at + len(new)] = new
    return bytes(d)


def blocks(sound_dax):
    data = open(sound_dax, 'rb').read()
    entries = dax._parse_index(data, False)
    out = {}
    for e in entries:
        start = 2 + len(entries) * 9 + e.offset
        out[e.id] = dax.unrle(data[start:start + e.comp_size], e.raw_size)
    return out


def run(drv, song, device, max_ints=40000):
    d = MusicDriver(drv, song, device)
    d.writes = []
    init = d.call(0, 0, SONG)
    got = d.word(0x22E)
    if got != DEVICES[device]:
        raise RuntimeError('detection picked output %d, wanted %s' % (got, device))
    init_writes = d.writes
    d.uc.mem_write(CS * 16 + COUNTER, struct.pack('<I', 1))
    d.writes = []
    play = d.call(1, 0)
    play_writes = d.writes
    ticks = []
    while len(ticks) < max_ints:
        d.writes = []
        d.interrupt()
        ticks.append(' '.join(d.writes))
        if d.counter() % 2 == 0 and d.call(2) == 0:
            break
    return {'device': device, 'init': init, 'play': play, 'start_counter': 1,
            'init_writes': ' '.join(init_writes), 'play_writes': ' '.join(play_writes),
            'interrupts': len(ticks), 'ticks': ticks}


STOPS = (1, 20, 777, 3000, 6160)


def stop_case(drv, song, device, after):
    """Function 3 after AFTER interrupts (the title's end): its writes and the hook afterwards."""
    d = MusicDriver(drv, song, device)
    d.call(0, 0, SONG)
    d.uc.mem_write(CS * 16 + COUNTER, struct.pack('<I', 1))
    d.call(1, 0)
    for _ in range(after):
        d.interrupt()
    d.writes = []
    d.call(3)
    hooked = struct.unpack('<HH', d.uc.mem_read(0x1C * 4, 4))[1] != SENT
    return {'after': after, 'writes': ' '.join(d.writes), 'hooked': hooked}


def hashed(ticks):
    return [hashlib.sha1('\n'.join(ticks[i:i + BLOCK]).encode()).hexdigest()[:16]
            for i in range(0, len(ticks), BLOCK)]


def main(argv):
    args = [a for a in argv if not a.startswith('--')]
    device = 'all'
    max_ints = 40000
    for i, a in enumerate(argv):
        if a == '--device':
            device = argv[i + 1]
        if a == '--max':
            max_ints = int(argv[i + 1])
    args = [a for a in args if a not in (device, str(max_ints))]
    game, out = args[0], args[1]
    path = next(os.path.join(game, f) for f in os.listdir(game) if f.upper() == 'SOUND.DAX')
    b = blocks(path)
    if '--fixed-parts' in argv:
        b[1] = fixed_parts(b[1])
    res = {'block': BLOCK, 'runs': []}
    for dev in (DEVICES if device == 'all' else [device]):
        r = run(b[1], b[2], dev, max_ints)
        if '--full' not in argv:
            r['hashes'] = hashed(r.pop('ticks'))
        r['stops'] = [stop_case(b[1], b[2], dev, n) for n in STOPS]
        res['runs'].append(r)
        print(dev, 'interrupts', r['interrupts'], file=sys.stderr)
    with open(out, 'w') as f:
        json.dump(res, f, indent=0, sort_keys=True)


if __name__ == '__main__':
    main(sys.argv[1:])
