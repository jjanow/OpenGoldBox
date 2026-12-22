#!/usr/bin/env python3
"""Champions of Krynn Amiga v1.0: run the program's own two unpackers on every picture block (docs/re/cok-amiga-art.md).

h28:9dc (the .daa block files) and h88:c (PIC / SPRIT's packed frames) run under unicorn out of the relocated image of the
retrore export; the output's length and SHA-256 per block go to a JSON the tests compare the C# port with (no game data).

  cok_amiga_art_oracle.py EXPORT_DIR DISKS_DIR OUT.json
"""
import glob, hashlib, json, os, struct, sys
from unicorn import Uc, UC_ARCH_M68K, UC_MODE_BIG_ENDIAN, UC_HOOK_CODE
from unicorn import m68k_const as m

export, disks, out = sys.argv[1:4]
image = open(os.path.join(export, "image.bin"), "rb").read()
units = {u["name"]: u for u in json.load(open(os.path.join(export, "map.json")))["units"]}
BASE = min(u["linear"] for u in units.values())
lin = lambda h, o: units[h]["linear"] + o
STACK, SRC, DST, VARS, STOP = 0x300000, 0x400000, 0x500000, 0x600000, 0x700000

uc = Uc(UC_ARCH_M68K, UC_MODE_BIG_ENDIAN)
uc.ctl_set_cpu_model(m.UC_CPU_M68K_M68000)
uc.mem_map(0, 0x800000)
uc.mem_write(BASE, image)
bad = []
ERROR = lin("h14", 0x18)  # the "past the end" message
uc.hook_add(UC_HOOK_CODE, lambda u, a, s, d: (bad.append(a), u.emu_stop()), begin=ERROR, end=ERROR)

# Exec's CopyMem (-0x270 off the library base, A0 → A1, D0 bytes), the one system call the two routines reach.
EXEC = 0x200000


def copy_mem(u, *_):
    n = u.reg_read(m.UC_M68K_REG_D0)
    u.mem_write(u.reg_read(m.UC_M68K_REG_A1), bytes(u.mem_read(u.reg_read(m.UC_M68K_REG_A0), n)))


uc.mem_write(4, struct.pack(">I", EXEC))
uc.mem_write(EXEC - 0x270, b"\x4E\x75")  # rts
uc.hook_add(UC_HOOK_CODE, copy_mem, begin=EXEC - 0x270, end=EXEC - 0x270)


def call(entry, args):
    """args: packed stack bytes above the return address."""
    sp = STACK - len(args) - 4
    uc.mem_write(sp, struct.pack(">I", STOP) + args)
    uc.reg_write(m.UC_M68K_REG_A7, sp)
    bad.clear()
    uc.emu_start(entry, STOP, count=20_000_000)
    assert not bad and uc.reg_read(m.UC_M68K_REG_PC) == STOP, (hex(uc.reg_read(m.UC_M68K_REG_PC)), bad)


def dax(src, raw):
    uc.mem_write(SRC, src + b"\0" * 4)
    uc.mem_write(DST, b"\xA5" * (raw + 0x100))
    uc.mem_write(VARS, struct.pack(">HH", raw + 0x100, len(src)))  # the loader's slack (h28:dd8)
    call(lin("h28", 0x9DC), struct.pack(">IIII", VARS, VARS + 2, DST, SRC))
    # A block's last code is often FF 00; after a literal the program takes FF as "as before", a literal of 256 bytes:
    # its first byte is the 00 a run of one gives, the other 255 land in the loader's 0x100 bytes of slack.
    return bytes(uc.mem_read(DST, raw))


def packbits(src, size):
    uc.mem_write(SRC, src + b"\0" * 4)
    uc.mem_write(DST, b"\xA5" * (size + 16))
    uc.mem_write(VARS, struct.pack(">II", DST, SRC))
    call(lin("h88", 0xC), struct.pack(">HHII", size, len(src), VARS, VARS + 4))
    d = bytes(uc.mem_read(DST, size + 16))
    assert d[size:] == b"\xA5" * 16, "wrote past size"
    return d[:size]


sha = lambda d: hashlib.sha256(d).hexdigest()[:16]
rows = []
for path in sorted(glob.glob(os.path.join(disks, "Disk T*", "*.[dD][aA][aA]"))):
    name = os.path.basename(os.path.dirname(path)) + "/" + os.path.basename(path).upper()
    if name.endswith("POINTERS.DAA"):
        continue
    b = open(path, "rb").read()
    n = struct.unpack(">H", b[:2])[0]
    if os.path.basename(path).lower().startswith(("pic", "sprit")):
        for i in range((n - 2) // 6):
            bid, _, off = struct.unpack(">BBI", b[2 + 6 * i : 8 + 6 * i])
            p = n + off
            k = struct.unpack(">H", b[p : p + 2])[0]
            head = packbits(b[p + 2 : p + 2 + k], 86)
            p += 2 + k
            rows.append([name, bid, -1, 86, sha(head)])
            rowsn, width, _, _, count = struct.unpack(">5H", head[:10])
            for f in range(count):
                size = struct.unpack(">H", head[74 + 2 * f : 76 + 2 * f])[0]
                d = packbits(b[p : p + size], rowsn * ((width + 1) & ~1) * 5)
                rows.append([name, bid, f, len(d), sha(d)])
                p += size + 2
    else:
        for i in range((n - 2) // 9):
            bid, off, raw, comp = struct.unpack(">BIHH", b[2 + 9 * i : 11 + 9 * i])
            try:
                d = dax(b[n + off : n + off + comp], raw)
            except AssertionError as e:
                print(name, bid, "not unpacked:", e)
                continue
            rows.append([name, bid, 0, raw, sha(d)])
json.dump({"source": "cok_amiga_art_oracle.py: h28:9dc and h88:c under unicorn", "rows": rows}, open(out, "w"), separators=(",", ":"))
print(len(rows), "outputs")
