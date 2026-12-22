#!/usr/bin/env python3
"""Sound-driver fixtures from the program itself: runs Pool of Radiance v1.3's PC-speaker / Tandy driver (START.EXE,
docs/re/sound.md) under unicorn (por_emu.py) and records what it writes to the sound ports on every timer tick. The
same driver sits in Curse of the Azure Bonds v1.3's START.EXE (sound.md section 6) and in Secret of the Silver Blades
v1.3's (section 9: 13 tunes); the game is told apart by the driver's layout (GAMES below) and the same runs work on its
files.

Usage: python3 -I por_sound_oracle.py GAMEDIR OUT.json [TICKS] [--full]   (GAMEDIR: PoR, Curse or SotSB v1.3; unicorn 2.x)
       python3 -I por_sound_oracle.py GAMEDIR OUT.json --commands [CASES]   (the game-side entries, below)

For each device (speaker, tandy) and each tune id 0..20 the oracle runs the driver's own routines: the timer install
(INT 21h 35h/25h served here), the device's tune programmer (far call, the tune id as argument), then the timer
interrupt handler TICKS times (default 600), each as a real interrupt (flags, CS, IP pushed; IRET back). The BIOS
handler the driver chains every 13th tick is an IRET here. Per tick the JSON holds the OUT writes in order as
"port:value" (hex), joined by spaces; the file keeps, per run of BLOCK (25) ticks, the first 16 hex digits of the
SHA-1 of those ticks' lines joined by newlines (GoldBox.Core's SoundDriverProgramTests computes the same), or the lines
themselves with --full. The entry points are found by the same code signatures the importer uses
(GoldBox.Data PorSoundDriver), not fixed offsets. Two more cases check the driver's state across tunes: a second tune
started mid-way (the voices it has no stream for keep running) and output gating (command 0 / 1 path).

--commands runs the game-side entries instead (sound.md section 2.1): the program's start-up (sound suspend CS:017B,
then auto-stop 0 and set auto-stop(100) CS:01A5, as START 0x45B2 and OVR 0xEA29 do), then a scripted sequence of
sound commands (CS:00DC, every command word), set auto-stop brackets, sound suspends and resident timer ticks, in
each sound mode (DS:5372 0 Tandy, 1 speaker, 2 off). DOS Get Time (INT 21h 2Ch, read by the sound time CS:0000 inside
the sound delay CS:006C) is served from the BIOS tick count, which the chained BIOS handler advances; before every
read of a delay but its first, one timer interrupt runs, so the delay ends at the read after its second BIOS tick, as
on the machine. Per operation the JSON holds the number and a hash of the port writes (install and uninstall
included), the timer ticks run and the driver state (mode, saved mode, auto-stop, gate, tune, timer installed).

For Curse and SotSB, --commands runs Curse's own sound unit instead (SotSB's is the same unit with its own mode
numbers: 4 speaker, 2 AdLib (effects on the speaker), 3 Tandy, 5 off; each case names its device) (sound.md section 6.2: no sound delay, no auto-stop, the
timer resident from the start-up): the start-up (the unit init CS:00FF, then the install CS:00D4 as START 0x126 does),
sound commands (CS:0020, every word 0..21, 255 and a few outside the accepted set), the overlay-load bracket the
program puts around loading overlay units (command 255, then CS:00D4 when the flag DS:5C06 is clear), CS:00D4 when the
timer is not installed, and timer ticks, in each sound mode (DS:5C04: 0 speaker, 1 Tandy, 2 off). Curse's sound unit
never reads the time: an INT 21h 2Ch fails the run.

The output holds the driver's port writes only (no tables); it goes in tests/fixtures-private all the same.
"""
import hashlib
import json
import os
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, SENT_SEG, STACKSEG  # noqa: E402
from unicorn import UC_HOOK_INSN  # noqa: E402
from unicorn.x86_const import (UC_X86_INS_IN, UC_X86_INS_OUT, UC_X86_REG_AX, UC_X86_REG_BX, UC_X86_REG_CS,  # noqa: E402
                               UC_X86_REG_CX, UC_X86_REG_DX, UC_X86_REG_DS, UC_X86_REG_ES, UC_X86_REG_IP, UC_X86_REG_SP,
                               UC_X86_REG_SS)

BLOCK = 25
IRET_STUB = 0x10  # SENT_SEG:0010 holds an IRET: the chained BIOS handler


# The sound unit's game-side entries and state per game, keyed by the timer install's offset in the driver segment
# (found by its code below). PoR's are in CommandOracle; Curse's (sound.md section 6.2): unit init (clears the exit
# countdown CS:011E), sound command, install ("suspend"), the mode / saved mode / timer-wanted flag in the data
# segment, the output gate byte (CS:175D writes it) and the current tune word (the tune programmers write it).
GAMES = {
    0x137C: {'game': 'por'},
    0x12BF: {'game': 'cotab', 'init': 0x00FF, 'command': 0x0020, 'suspend': 0x00D4, 'mode': 0x5C04, 'saved': 0x5C05,
             'flag': 0x5C06, 'gate': 0x0150, 'tune': 0x0142},
    # SotSB v1.3 (sound.md section 9): Curse's unit with SotSB's mode numbers (DS:741A: 2 AdLib and 4 speaker play the
    # effects on the speaker, 3 Tandy, 5 off) and 13 tunes.
    0x344E: {'game': 'sotsb', 'init': 0x00FB, 'command': 0x0020, 'suspend': 0x00CB, 'mode': 0x741A, 'saved': 0x741B,
             'flag': 0x741C, 'gate': 0x014E, 'tune': 0x0140, 'tunes': 13,
             'modes': {'speaker': 4, 'tandy': 3, 'off': 5, 'adlib': 2}},
    # Champions v1.2 (sound.md section 13.5): SotSB's mode numbers (DS:577A; 0 C/MS and 1 Roland play the effects on the
    # speaker as 2 AdLib does); commands 13 and 14 play nothing.
    0x12C5: {'game': 'cok', 'init': 0x0105, 'command': 0x0020, 'suspend': 0x00DA, 'mode': 0x577A, 'saved': 0x577B,
             'flag': 0x577C, 'gate': 0x0156, 'tune': 0x0148,
             'modes': {'speaker': 4, 'tandy': 3, 'off': 5, 'adlib': 2}},
    # Death Knights v1.10 (sound.md, the Death Knights section): Champions' driver, 0x31 bytes lower; the entries are the
    # driver segment's own (the unit around them is in the root code, dkk_sound_oracle.py).
    0x1294: {'game': 'dkk', 'init': 0x00D4, 'command': 0x0000, 'suspend': 0x00A9, 'mode': 0x987E, 'saved': 0x987F,
             'flag': 0x9896, 'gate': 0x0125, 'tune': 0x0117,
             'modes': {'speaker': 4, 'tandy': 3, 'off': 5, 'adlib': 2}},
}
# Curse's mode numbers (DS:5C04); PoR's are in CommandOracle.
COTAB_MODES = {'speaker': 0, 'tandy': 1, 'off': 2}
DEVICE_ORDER = ('speaker', 'tandy', 'off')


def find_driver(img):
    """Return dict of segment and entry offsets, found by code signatures (as PorSoundDriver does)."""
    m = list(re.finditer(re.escape(b'\xb0\xb6\xe6\x43\xb8') + b'..' + re.escape(b'\xe6\x40\x8a\xc4\xe6\x40'), img, re.S))
    if len(m) != 1:
        raise ValueError('timer install signature found %d times' % len(m))
    p = m[0].start()
    # install: push ds; push es; mov ax,CODE; mov ds,ax ... back from the signature
    q = img.rfind(b'\x1e\x06\xb8', 0, p)
    seg = struct.unpack_from('<H', img, q + 3)[0]
    base = seg * 16
    d = {'seg': seg, 'install': q - base, 'divisor': struct.unpack_from('<H', img, p + 5)[0]}
    # the ISR offset: mov dx, isr; mov ax, 2508h; int 21h
    m = re.search(re.escape(b'\xba') + b'..' + re.escape(b'\xb8\x08\x25\xcd\x21'), img[q:p], re.S)
    d['isr'] = struct.unpack_from('<H', img, q + m.start() + 1)[0]
    seg_bytes = img[base:base + 0x10000]
    # tune programmers: push bp; mov bp,sp; push ax; push bx; push di; push si; push ds; mov si,CODE; mov ds,si
    progs = [x.start() for x in re.finditer(re.escape(b'\x55\x8b\xec\x50\x53\x57\x56\x1e\xbe' + struct.pack('<H', seg)
                                                      + b'\x8e\xde'), seg_bytes)]
    if len(progs) != 2:
        raise ValueError('tune programmers found %d times' % len(progs))
    # each: mov di, blocks; mov ax, [si + table]
    blocks = {}
    for o in progs:
        mm = re.search(re.escape(b'\xbf') + b'..' + re.escape(b'\x8b\x84'), seg_bytes[o:o + 64], re.S)
        blocks[o] = struct.unpack_from('<H', seg_bytes, o + mm.start() + 1)[0]
    # the tick routine that writes port 42h drives the speaker: mov si, blocks before it
    t = seg_bytes.find(b'\xe6\x42')
    spk_blocks = None
    for x in re.finditer(re.escape(b'\xbe') + b'..' + re.escape(b'\x89\x36'), seg_bytes[:t], re.S):
        spk_blocks = struct.unpack_from('<H', seg_bytes, x.start() + 1)[0]
    for o, b in blocks.items():
        d['speaker' if b == spk_blocks else 'tandy'] = o
    if 'speaker' not in d or 'tandy' not in d:
        raise ValueError('speaker/tandy programmers not told apart')
    if d['install'] not in GAMES:
        raise ValueError('unknown sound unit layout (install at CS:%04X)' % d['install'])
    d['game'] = GAMES[d['install']]['game']
    return d


class SoundOracle(Emu):
    def __init__(self, gamedir):
        rd = lambda n: open(os.path.join(gamedir, n), 'rb').read()  # noqa: E731
        super().__init__(rd('START.EXE'), rd('GAME.OVR'))
        self.drv = find_driver(self.S)
        self.ports = []
        self.p61 = 0
        self.vector = (0, 0)
        self.wb(SENT_SEG * 16 + IRET_STUB, b'\xcf')
        self.uc.hook_add(UC_HOOK_INSN, self._out, None, 1, 0, UC_X86_INS_OUT)
        self.uc.hook_add(UC_HOOK_INSN, self._in, None, 1, 0, UC_X86_INS_IN)
        self.game = GAMES[self.drv['install']]
        if 'init' in self.game:  # Curse: the unit init (START 0x3E) clears the exit countdown the ISR reads
            self.far(self.game['init'])

    def _out(self, uc, port, size, value, _ud):
        if port == 0x61:
            self.p61 = value & 0xFF
        if port != 0x20:  # the EOI is not sound
            self.ports.append('%02X:%02X' % (port, value & 0xFF))

    def _in(self, uc, port, size, _ud):
        return self.p61 if port == 0x61 else 0

    def _intr(self, uc, intno, ud):
        if intno == 0x21:
            ah = uc.reg_read(UC_X86_REG_AX) >> 8
            if ah == 0x35:  # get vector: the BIOS handler is the IRET stub
                uc.reg_write(UC_X86_REG_ES, SENT_SEG)
                uc.reg_write(UC_X86_REG_BX, IRET_STUB)
                return
            if ah == 0x25:
                self.vector = (uc.reg_read(UC_X86_REG_DS), uc.reg_read(UC_X86_REG_DX))
                return
        super()._intr(uc, intno, ud)

    def far(self, off, args=()):
        self.call((self.drv['seg'], off), args)

    def tick(self):
        """One timer interrupt: push flags, CS, IP and enter the installed handler."""
        uc = self.uc
        seg, off = self.vector
        uc.reg_write(UC_X86_REG_SS, STACKSEG)
        sp = 0xFFF0 - 6
        self.wb(STACKSEG * 16 + sp, struct.pack('<HHH', 0, SENT_SEG, 0x0202))
        uc.reg_write(UC_X86_REG_SP, sp)
        uc.reg_write(UC_X86_REG_CS, seg)
        uc.reg_write(UC_X86_REG_IP, off)
        self.ports = []
        uc.emu_start(seg * 16 + off, SENT_SEG * 16, count=2_000_000)
        if uc.reg_read(UC_X86_REG_CS) != SENT_SEG or uc.reg_read(UC_X86_REG_IP) != 0:
            raise RuntimeError('tick did not return')
        return ' '.join(self.ports)


def run(gamedir, ticks):
    out = {'ticks': ticks, 'tunes': {}, 'cases': {}}
    game = GAMES[SoundOracle(gamedir).drv['install']]
    for dev in ('speaker', 'tandy'):
        for tune in range(game.get('tunes', 21)):
            o = SoundOracle(gamedir)
            o.far(o.drv['install'])
            o.far(o.drv[dev], [tune])
            out['tunes']['%s/%d' % (dev, tune)] = [o.tick() for _ in range(ticks)]
    # a tune started while another runs (no reset of the driver between them)
    last = game.get('tunes', 21) - 1
    for dev, a, b in (('speaker', 1, 9), ('tandy', 1, 2), ('tandy', min(13, last), 6)):
        o = SoundOracle(gamedir)
        o.far(o.drv['install'])
        o.far(o.drv[dev], [a])
        tr = [o.tick() for _ in range(40)]
        o.far(o.drv[dev], [b])
        tr += [o.tick() for _ in range(ticks - 40)]
        out['cases']['%s/%d+40/%d' % (dev, a, b)] = tr
    d = SoundOracle(gamedir).drv
    out['driver'] = {k: v for k, v in d.items()}
    return out


class CommandOracle(SoundOracle):
    """The game-side entries with a served DOS clock (see --commands above)."""
    DELAY, COMMAND, SUSPEND, AUTOSTOP = 0x006C, 0x00DC, 0x017B, 0x01A5

    def __init__(self, gamedir, base_ticks):
        super().__init__(gamedir)
        self.vec8 = (SENT_SEG, IRET_STUB)
        self.bios = base_ticks
        self.first = self.again = False
        self.ticks = 0
        self.all = []
        self._trap(SENT_SEG * 16 + IRET_STUB, self._bios_tick)
        self.trap_start(self.drv['seg'], self.DELAY, self._delay_entry)

    def _bios_tick(self, _e):
        self.bios += 1

    def _delay_entry(self, _e):
        self.first = True

    def _out(self, uc, port, size, value, ud):
        if port == 0x61:
            self.p61 = value & 0xFF
        if port != 0x20:
            self.all.append('%02X:%02X' % (port, value & 0xFF))

    def installed(self):
        return self.vec8 == (self.drv['seg'], self.drv['isr'])

    def dos_time(self):
        # DOS: centiseconds from the BIOS tick count (DOSBox's formula, 1193182 / 65536 ticks a second)
        t = 5 * self.bios
        cs = ((t // 59659) << 16) + ((t % 59659) << 16) // 59659
        s, c = divmod(cs, 100)
        m, s = divmod(s, 60)
        h, m = divmod(m, 60)
        return h % 24, m, s, c

    def _intr(self, uc, intno, ud):
        if intno == 0x21:
            ah = uc.reg_read(UC_X86_REG_AX) >> 8
            if ah == 0x35:
                uc.reg_write(UC_X86_REG_ES, self.vec8[0])
                uc.reg_write(UC_X86_REG_BX, self.vec8[1])
                return
            if ah == 0x25:
                self.vec8 = (uc.reg_read(UC_X86_REG_DS), uc.reg_read(UC_X86_REG_DX))
                return
            if ah == 0x2C:
                if self.first or self.again:
                    self.first = self.again = False
                    h, m, s, c = self.dos_time()
                    uc.reg_write(UC_X86_REG_CX, h << 8 | m)
                    uc.reg_write(UC_X86_REG_DX, s << 8 | c)
                    return
                if not self.installed():
                    raise RuntimeError('sound delay with no timer installed')
                # a timer interrupt arrives before this read: run the handler, which returns to the INT 21h
                ss, sp = uc.reg_read(UC_X86_REG_SS), uc.reg_read(UC_X86_REG_SP) - 6
                self.wb(ss * 16 + sp, struct.pack('<HHH', uc.reg_read(UC_X86_REG_IP) - 2, uc.reg_read(UC_X86_REG_CS), 0x0202))
                uc.reg_write(UC_X86_REG_SP, sp)
                uc.reg_write(UC_X86_REG_CS, self.vec8[0])
                uc.reg_write(UC_X86_REG_IP, self.vec8[1])
                self.again = True
                self.ticks += 1
                return
        Emu._intr(self, uc, intno, ud)

    def resident_ticks(self, n):
        uc = self.uc
        for _ in range(n):
            if not self.installed():
                break
            seg, off = self.vec8
            uc.reg_write(UC_X86_REG_SS, STACKSEG)
            sp = 0xFFF0 - 6
            self.wb(STACKSEG * 16 + sp, struct.pack('<HHH', 0, SENT_SEG, 0x0202))
            uc.reg_write(UC_X86_REG_SP, sp)
            uc.reg_write(UC_X86_REG_CS, seg)
            uc.reg_write(UC_X86_REG_IP, off)
            uc.emu_start(seg * 16 + off, SENT_SEG * 16, count=2_000_000)
            if uc.reg_read(UC_X86_REG_CS) != SENT_SEG or uc.reg_read(UC_X86_REG_IP) != 0:
                raise RuntimeError('tick did not return')
            self.ticks += 1

    def state(self):
        base = self.drv['seg'] * 16
        return {'mode': self.dsb(0x5372), 'saved': self.dsb(0x5373), 'auto': self.dsw(0x5374),
                'gate': self.rb(base + 0x20D)[0], 'tune': struct.unpack('<H', self.rb(base + 0x1FF, 2))[0],
                'installed': int(self.installed())}

    def op(self, op):
        self.all = []
        self.ticks = 0
        b0 = self.bios
        kind, arg = op
        if kind == 'cmd':
            self.far(self.COMMAND, [arg])
        elif kind == 'auto':
            self.far(self.AUTOSTOP, [arg])
        elif kind == 'suspend':
            self.far(self.SUSPEND)
        elif kind == 'ticks':
            self.resident_ticks(arg)
        elif kind == 'startup':  # START 0x45B2 (suspend), then OVR 0xEA29 (auto-stop 0, set auto-stop(100))
            self.far(self.SUSPEND)
            self.set_dsw(0x5374, 0)
            self.far(self.AUTOSTOP, [100])
        else:
            raise ValueError(kind)
        r = {'op': kind, 'arg': arg, 'writes': len(self.all),
             # the program's sound time keeps only the low word of minutes x 6000, so a delay across a minute where
             # that wraps (11, 22, 33, 44, 55) or across an hour ends early (sound.md §2.1)
             'quirk': int(kind == 'cmd' and self.dsw(0x5374) != 0 and self.dsb(0x5372) != 2 and self.bios - b0 != 2),
             'ports': hashlib.sha1(' '.join(self.all).encode()).hexdigest()[:16], 'ticks': self.ticks,
             'chains': self.bios - b0}
        r.update(self.state())
        return r


class CotabCommandOracle(SoundOracle):
    """Curse's sound unit (see --commands above): no DOS clock, the timer stays installed between commands."""

    def __init__(self, gamedir):
        super().__init__(gamedir)
        self.vec8 = (SENT_SEG, IRET_STUB)
        self.bios = 0
        self.ticks = 0
        self.all = []
        self._trap(SENT_SEG * 16 + IRET_STUB, self._bios_tick)

    def _bios_tick(self, _e):
        self.bios += 1

    def _out(self, uc, port, size, value, ud):
        if port == 0x61:
            self.p61 = value & 0xFF
        if port != 0x20:
            self.all.append('%02X:%02X' % (port, value & 0xFF))

    def installed(self):
        return self.vec8 == (self.drv['seg'], self.drv['isr'])

    def _intr(self, uc, intno, ud):
        if intno == 0x21:
            ah = uc.reg_read(UC_X86_REG_AX) >> 8
            if ah == 0x35:
                uc.reg_write(UC_X86_REG_ES, self.vec8[0])
                uc.reg_write(UC_X86_REG_BX, self.vec8[1])
                return
            if ah == 0x25:
                self.vec8 = (uc.reg_read(UC_X86_REG_DS), uc.reg_read(UC_X86_REG_DX))
                return
        Emu._intr(self, uc, intno, ud)

    def resident_ticks(self, n):
        uc = self.uc
        for _ in range(n):
            if not self.installed():
                break
            seg, off = self.vec8
            uc.reg_write(UC_X86_REG_SS, STACKSEG)
            sp = 0xFFF0 - 6
            self.wb(STACKSEG * 16 + sp, struct.pack('<HHH', 0, SENT_SEG, 0x0202))
            uc.reg_write(UC_X86_REG_SP, sp)
            uc.reg_write(UC_X86_REG_CS, seg)
            uc.reg_write(UC_X86_REG_IP, off)
            uc.emu_start(seg * 16 + off, SENT_SEG * 16, count=2_000_000)
            if uc.reg_read(UC_X86_REG_CS) != SENT_SEG or uc.reg_read(UC_X86_REG_IP) != 0:
                raise RuntimeError('tick did not return')
            self.ticks += 1

    def state(self):
        g, base = self.game, self.drv['seg'] * 16
        return {'mode': self.dsb(g['mode']), 'saved': self.dsb(g['saved']), 'flag': self.dsb(g['flag']),
                'gate': self.rb(base + g['gate'])[0], 'tune': struct.unpack('<H', self.rb(base + g['tune'], 2))[0],
                'installed': int(self.installed())}

    def op(self, op):
        self.all = []
        self.ticks = 0
        kind, arg = op
        g = self.game
        if kind == 'cmd':
            self.far(g['command'], [arg])
        elif kind == 'suspend':
            if self.installed():
                raise ValueError('install over the driver\'s own vector (the program never does)')
            self.far(g['suspend'])
        elif kind == 'reload':  # the bracket around an overlay load (e.g. OVR 0x2125..0x2146)
            if self.dsb(g['flag']):
                self.far(g['command'], [255])
            if not self.dsb(g['flag']):
                self.far(g['suspend'])
        elif kind == 'ticks':
            self.resident_ticks(arg)
        elif kind == 'startup':  # START 0x3E (unit init), START 0x126 (install)
            self.far(g['init'])
            self.far(g['suspend'])
        else:
            raise ValueError(kind)
        r = {'op': kind, 'arg': arg, 'writes': len(self.all),
             'ports': hashlib.sha1(' '.join(self.all).encode()).hexdigest()[:16], 'ticks': self.ticks}
        r.update(self.state())
        return r


def cotab_command_cases(n, seed=6402, tunes=21):
    import random
    rnd = random.Random(seed)
    cases = []
    for k in range(n):
        mode = k % 3 if k % 10 else 2 - (k // 10) % 2  # 0 speaker, 1 Tandy, 2 off (DEVICE_ORDER)
        ops = [('startup', 0)]
        installed = mode != 2
        for _ in range(rnd.randint(2, 9)):
            r = rnd.random()
            if r < 0.55:
                c = rnd.choice([0, 1, 255, 15, 16, 22, 300] + list(range(2, 15)) * 3 + list(range(15, 22)))
                if mode == 1 and c == 19 and tunes == 21:
                    c = 18  # Tandy tune 18 reads driver code the module does not hold (SoundDriverProgramTests)
                if c - 1 >= tunes and 2 <= c <= 14:
                    c = 2 + (c - 2) % (tunes - 1)  # past the song table (SotSB: command 14, no caller; sound.md 9)
                ops.append(('cmd', c))
                if c == 255 and mode != 2:
                    installed = False
            elif r < 0.65:
                ops.append(('reload', 0))
                installed = installed or mode != 2
            elif r < 0.72 and not installed:
                ops.append(('suspend', 0))
                installed = mode != 2
            else:
                ops.append(('ticks', rnd.choice([1, 5, 13, 40, 120, 400, 1500])))
        ops.append(('ticks', rnd.choice([3, 60, 600])))
        cases.append({'mode': mode, 'ops': ops})
    return cases


def run_cotab_commands(gamedir, n):
    """Curse's unit, or SotSB's (the same unit, its own mode numbers: each case also names its device; a tenth of
    SotSB's speaker cases use the AdLib mode 2, which plays the effects on the speaker)."""
    out = []
    game = GAMES[SoundOracle(gamedir).drv['install']]
    modes = game.get('modes', COTAB_MODES)
    for k, c in enumerate(cotab_command_cases(n, tunes=game.get('tunes', 21))):
        o = CotabCommandOracle(gamedir)
        dev = DEVICE_ORDER[c['mode']]
        mode = modes['adlib'] if dev == 'speaker' and 'adlib' in modes and k % 7 == 3 else modes[dev]
        o.set_dsb(o.game['mode'], mode)
        out.append({'mode': mode, 'device': dev, 'ops': [o.op(op) for op in c['ops']]})
    return {'game': game['game'], 'commands': out}


def command_cases(n, seed=6401):
    import random
    rnd = random.Random(seed)
    cases = []
    for k in range(n):
        mode = k % 3 if k % 10 else 2 - (k // 10) % 2
        ops = [('startup', 0)]
        resident = False
        for _ in range(rnd.randint(2, 9)):
            r = rnd.random()
            if r < 0.55:
                c = rnd.choice([0, 1, 255] + list(range(2, 22)) * 3)
                if mode == 0 and c == 19:
                    c = 18  # Tandy tune 18 reads driver code the module does not hold (SoundDriverProgramTests)
                ops.append(('cmd', c))
            elif r < 0.75:
                # never auto-stop 0 twice in a row: every caller brackets (a second install would chain to itself)
                ops.append(('auto', rnd.choice([10, 10, 1, 100, 300]) if resident else 0))
                resident = not resident
            elif r < 0.85 and not resident:
                # not inside a bracket: a suspend there installs over the driver's own vector, and the uninstall
                # that closes the bracket leaves the timer chaining to itself (the program hangs; sound.md §2.1)
                ops.append(('suspend', 0))
            else:
                ops.append(('ticks', rnd.choice([1, 5, 13, 40, 120, 400])))
            if resident and rnd.random() < 0.5:
                ops.append(('ticks', rnd.choice([1, 7, 26, 90, 300])))
        if resident:
            ops.append(('ticks', rnd.choice([3, 60])))
            ops.append(('auto', 10))
        cases.append({'mode': mode, 'base': rnd.choice([0, 1, 7, 12, 1000, 12010, 40000, 65540, 1570000]), 'ops': ops})
    return cases


def run_commands(gamedir, n):
    out = []
    for c in command_cases(n):
        o = CommandOracle(gamedir, c['base'])
        o.set_dsb(0x5372, c['mode'])
        out.append({'mode': c['mode'], 'base': c['base'], 'ops': [o.op(op) for op in c['ops']]})
    return {'commands': out}


def blocks(trace):
    return [hashlib.sha1('\n'.join(trace[i:i + BLOCK]).encode()).hexdigest()[:16] for i in range(0, len(trace), BLOCK)]


def main(argv):
    full = '--full' in argv
    argv = [a for a in argv if a != '--full']
    if '--commands' in argv:
        argv = [a for a in argv if a != '--commands']
        n = int(argv[3]) if len(argv) > 3 else 300
        cotab = SoundOracle(argv[1]).drv['game'] in ('cotab', 'sotsb', 'cok', 'dkk')
        res = run_cotab_commands(argv[1], n) if cotab else run_commands(argv[1], n)
        with open(argv[2], 'w') as f:
            json.dump(res, f, indent=0, sort_keys=True)
        ops = [o for c in res['commands'] for o in c['ops']]
        print('cases', len(res['commands']), 'ops', len(ops), 'ticks', sum(o['ticks'] for o in ops),
              'quirks', sum(o.get('quirk', 0) for o in ops))
        return 0
    if len(argv) < 3:
        print(__doc__)
        return 2
    ticks = int(argv[3]) if len(argv) > 3 else 600
    res = run(argv[1], ticks)
    if not full:
        res['block'] = BLOCK
        for group in ('tunes', 'cases'):
            res[group] = {k: blocks(v) for k, v in res[group].items()}
    with open(argv[2], 'w') as f:
        json.dump(res, f, indent=0, sort_keys=True)
    print('driver', {k: hex(v) if isinstance(v, int) else v for k, v in res['driver'].items()})
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
