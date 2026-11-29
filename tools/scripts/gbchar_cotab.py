#!/usr/bin/env python3
"""Curse of the Azure Bonds (DOS v1.3) characters, saves and the Pool of Radiance import.

Run with ``python3 -I`` (inputs are untrusted data). Standard library only. Nothing from the game is embedded:
the rule tables the import's recalculation needs are read from the player's own CotAB START.EXE (``--cotab DIR``).

    gbchar_cotab.py char FILE.SAV|FILE.GUY [--json] [--raw]   422-byte record (+ .SWG items, .FX effects beside it)
    gbchar_cotab.py items FILE.SWG [--json]                  63-byte item records
    gbchar_cotab.py effects FILE.FX [--json]                 9-byte effect records
    gbchar_cotab.py savegame SAVGAMx.DAT [--json]            13,149-byte game state + party files
    gbchar_cotab.py monsters MONnCHA.DAX [--json]            422-byte monster records (+ MONnITM/MONnSPC)
    gbchar_cotab.py check GAMEDIR                            parse every shipped record, report leftovers/problems
    gbchar_cotab.py verify-import FIXDIR --cotab DIR         replay the DOSBox-X import fixture (manifest.json)
    gbchar_cotab.py verify-load FIXDIR --cotab DIR           replay the Curse-mode load fixture
    gbchar_cotab.py convert-por PORCHAR OUTDIR --cotab DIR [--order N] [--fix-strength] [--thief-residue N]
                                                             the program's PoR import (LoadChar, Pool mode)
    gbchar_cotab.py convert-hil FILE.HIL OUTDIR --cotab DIR [--order N] [--random-id N] [--fix-strength]
                                [--thief-residue N] [--fixed]
                                                             the program's Hillsfar import (LoadChar, mode 2):
                                                             merged into the same-named .GUY / .CHA beside it, or new;
                                                             --fixed: the three Hillsfar-path fixes only (the
                                                             Strength slip and thief residue have their own options)
    gbchar_cotab.py verify-hil FIXDIR --cotab DIR            replay the DOSBox-X Hillsfar fixture (run*/in, run*/out)

Specs: docs/re/cotab-character-format.md (record, files, saves), docs/re/cotab-por-import.md (the import),
docs/re/hillsfar-import.md (the Hillsfar import).
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dax  # noqa: E402
import gbitem  # noqa: E402  (EXEPACK unpacker, data-segment finder)

FORMAT_TAG = "gbchar-cotab/1"
CHAR_SIZE = 0x1A6           # 422
POR_SIZE = 0x11D            # 285
ITEM_SIZE = 63
BASE_ITEM_SIZE = 16         # one entry of the base item table ITEMS
EFFECT_SIZE = 9
SAVGAM_SIZE = 13149

RACES = ["monster", "dwarf", "elf", "gnome", "half-elf", "halfling", "half-orc", "human"]
CLASSES = ["cleric", "druid", "fighter", "paladin", "ranger", "magic-user", "thief", "monk",
           "cleric/fighter", "cleric/fighter/magic-user", "cleric/ranger", "cleric/magic-user", "cleric/thief",
           "fighter/magic-user", "fighter/thief", "fighter/magic-user/thief", "magic-user/thief", "monster"]
BASE_CLASSES = ["cleric", "druid", "fighter", "paladin", "ranger", "magic-user", "thief", "monk"]
GENDERS = ["male", "female"]
ALIGNMENTS = ["lawful good", "lawful neutral", "lawful evil", "neutral good", "true neutral", "neutral evil",
              "chaotic good", "chaotic neutral", "chaotic evil"]
STATUSES = {0: "okay", 1: "animated", 3: "fled", 4: "unconscious", 5: "dying", 6: "dead", 7: "petrified", 8: "gone"}
STATS = ["str", "int", "wis", "dex", "con", "cha"]
SAVES = ["paralyzation_poison_death", "petrification_polymorph", "rod_staff_wand", "breath_weapon", "spell"]
THIEF_SKILLS = ["pick_pockets", "open_locks", "find_remove_traps", "move_silently", "hide_in_shadows",
                "hear_noise", "climb_walls", "read_languages"]
MONEY = ["copper", "silver", "electrum", "gold", "platinum", "gems", "jewelry"]
SPELL_LISTS = ["cleric", "druid", "magic-user"]
EQUIP_SLOTS = ["weapon", "shield", "body_armor", "gauntlets", "helm", "belt", "robe", "cloak", "boots",
               "ring1", "ring2", "arrows", "bolts"]
# Effect ids the Pool import keeps from a NAME.SPC file: the set constant at GAME.OVR unit tpov_00a1:2280 (read s74).
POR_KEPT_EFFECTS = {18, 26, 47, 48, 97, 107, 124}

# SAVGAMx.DAT pieces in file order: (key, size)
SAVGAM_LAYOUT = [("disk", 1), ("gbvm_4B00", 2048), ("gbvm_7C00", 2048), ("gbvm_7A00", 1024), ("script_8000", 7680),
                 ("party_position", 5), ("prev_interface_state", 1), ("interface_state", 1), ("wall_sets", 12),
                 ("party_count", 1), ("party_files", 328)]


def _s16(v):
    return v - 0x10000 if v & 0x8000 else v


def _s8(v):
    return v - 256 if v > 127 else v


def _enum(table, v):
    if isinstance(table, dict):
        return {"id": v, "name": table.get(v)}
    return {"id": v, "name": table[v] if 0 <= v < len(table) else None}


def pascal(b, maxlen):
    n = b[0]
    return bytes(b[1:1 + min(n, maxlen)]).decode("cp437")


def u16(b, o):
    return struct.unpack_from("<H", b, o)[0]


def u32(b, o):
    return struct.unpack_from("<I", b, o)[0]


# ----------------------------------------------------------------------------------------------------------------
# The 422-byte record

def decode_creature(r, raw=False):
    if len(r) != CHAR_SIZE:
        raise ValueError("creature record must be %d bytes, got %d" % (CHAR_SIZE, len(r)))
    d = {}
    d["name"] = pascal(r[0:16], 15)
    d["abilities"] = {s: {"permanent": r[0x10 + 2 * i], "current": r[0x11 + 2 * i]} for i, s in enumerate(STATS)}
    d["abilities"]["str_exc"] = {"current": r[0x1C], "base": r[0x1D]}
    mem = []
    for slot in range(84):
        v = r[0x1E + slot]
        if v:
            mem.append({"slot": slot, "spell": v & 0x7F, "pending": bool(v & 0x80)})
    d["spells"] = {"memorized": mem, "prep_hours": _s8(r[0x72]),
                   "known": [i for i in range(1, 101) if r[0x78 + i]],
                   "slots": {SPELL_LISTS[k]: list(r[0x12D + 5 * k:0x12D + 5 * k + 5]) for k in range(3)}}
    d["thac0_base"] = 60 - r[0x73]
    d["race"] = _enum(RACES, _s8(r[0x74]))
    d["class"] = _enum(CLASSES, _s8(r[0x75]))
    d["age"] = u16(r, 0x76)
    d["hp"] = {"max": r[0x78], "rolled": r[0x12C], "current": r[0x1A4]}
    d["attack_level"] = r[0xDD]
    d["size"] = {"raw": r[0xDE], "icon_dims": r[0xDE] & 0x7F, "large": bool(r[0xDE] & 0x80)}
    d["saves"] = {k: r[0xDF + i] for i, k in enumerate(SAVES)}
    d["movement_base"] = r[0xE4]
    d["level_highest"] = _s8(r[0xE5])
    d["level_at_change"] = _s8(r[0xE6])
    d["drain"] = {"levels": r[0xE7], "hp": r[0xE8]}
    d["undead_turn_index"] = _s8(r[0xE9])
    d["thief_skills"] = {k: r[0xEA + i] for i, k in enumerate(THIEF_SKILLS)}
    d["byte_0xF6"] = r[0xF6]
    d["npc"] = {"raw": r[0xF7], "is_npc": r[0xF7] > 0x7F, "treasure_share": r[0xF8] & 7, "share_raw": r[0xF8]}
    d["reserved"] = {"0xF9": r[0xF9], "0xFA": r[0xFA]}
    d["money"] = {k: u16(r, 0xFB + 2 * i) for i, k in enumerate(MONEY)}
    d["levels"] = {k: _s8(r[0x109 + i]) for i, k in enumerate(BASE_CLASSES)}
    d["levels_old"] = {k: _s8(r[0x111 + i]) for i, k in enumerate(BASE_CLASSES)}
    d["gender"] = _enum(GENDERS, _s8(r[0x119]))
    d["creature_type"] = r[0x11A]
    d["alignment"] = _enum(ALIGNMENTS, r[0x11B])
    d["attacks"] = {
        "primary": {"attacks_x2": r[0x11C], "dice": r[0x11E], "sides": r[0x120], "bonus": _s8(r[0x122])},
        "secondary": {"attacks_x2": r[0x11D], "dice": r[0x11F], "sides": r[0x121], "bonus": _s8(r[0x123])},
        "str_bonus_allowed": r[0x125]}
    d["ac_base"] = 60 - r[0x124]
    d["random_id"] = r[0x126]
    d["xp"] = u32(r, 0x127)
    d["item_usability_mask"] = r[0x12B]
    d["monster"] = {"xp_base": u16(r, 0x13C), "xp_per_rolled_hp": r[0x13E]}
    d["portrait"] = {"head": r[0x13F], "body": r[0x140]}
    d["icon"] = {"head": r[0x141], "body": r[0x142], "order": r[0x143], "size": r[0x144],
                 "colors": list(r[0x145:0x14B])}
    d["creature_type_flags"] = r[0x14B]
    d["item_count"] = r[0x14C]
    d["cure_disease_uses"] = r[0x191]
    d["script_flags"] = list(r[0x192:0x195])
    d["combat"] = {"status": _enum(STATUSES, r[0x195]), "in_play": r[0x196], "hostile": _s8(r[0x197]),
                   "autocombat": r[0x198]}
    d["derived"] = {
        "thac0": 60 - r[0x199], "ac": 60 - r[0x19A], "ac_rear": 60 - r[0x19B],
        "attacks": {"primary": {"attacks_x2": r[0x19C], "dice": r[0x19E], "sides": r[0x1A0], "bonus": _s8(r[0x1A2])},
                    "secondary": {"attacks_x2": r[0x19D], "dice": r[0x19F], "sides": r[0x1A1],
                                  "bonus": _s8(r[0x1A3])}},
        "movement": r[0x1A5], "hands_used": r[0x185], "save_bonus": _s8(r[0x186]), "encumbrance": u16(r, 0x187)}
    if raw:
        d["raw"] = bytes(r).hex()
    return d


def decode_item(r):
    return {"name_cache": pascal(r[0:41], 40), "byte29": r[0x29], "type": r[0x2E],
            "name_words": [r[0x31], r[0x30], r[0x2F]], "plus": _s8(r[0x32]), "save_bonus": _s8(r[0x33]),
            "readied": r[0x34], "hidden_mask": r[0x35], "cursed": r[0x36], "weight": u16(r, 0x37),
            "count": r[0x39], "value": u16(r, 0x3A), "props": list(r[0x3C:0x3F]), "raw": bytes(r).hex()}


def decode_effect(r):
    return {"id": r[0], "minutes": u16(r, 1), "param": r[3], "remove_calls_handler": r[4], "raw": bytes(r).hex()}


def split_records(data, size):
    n, rest = divmod(len(data), size)
    return [data[i * size:(i + 1) * size] for i in range(n)], rest


def _read(path):
    with open(path, "rb") as f:
        return f.read()


def _sidecar(path, ext):
    d, b = os.path.split(path)
    stem = os.path.splitext(b)[0]
    want = (stem + ext).upper()
    for n in os.listdir(d or "."):
        if n.upper() == want:
            return os.path.join(d, n)
    return None


def load_list(path, size, decode):
    data = _read(path)
    recs, rest = split_records(data, size)
    return {"file": path, "size": len(data), "records": [decode(r) for r in recs], "leftover_bytes": rest}


def load_character(path, raw=False):
    data = _read(path)
    out = {"format": FORMAT_TAG, "kind": "character", "file": path, "size": len(data)}
    out["record"] = decode_creature(data[:CHAR_SIZE], raw)
    out["leftover_bytes"] = len(data) - CHAR_SIZE
    sw = _sidecar(path, ".SWG")
    fx = _sidecar(path, ".FX")
    out["items"] = load_list(sw, ITEM_SIZE, decode_item) if sw else None
    out["effects"] = load_list(fx, EFFECT_SIZE, decode_effect) if fx else None
    return out


def load_savegame(path, party=True, raw=False):
    b = _read(path)
    out = {"format": FORMAT_TAG, "kind": "savegame", "file": path, "size": len(b)}
    if len(b) != SAVGAM_SIZE:
        out["error"] = "expected %d bytes" % SAVGAM_SIZE
        return out
    pos = {}
    o = 0
    for k, n in SAVGAM_LAYOUT:
        pos[k] = (o, n)
        o += n
    z0 = pos["gbvm_4B00"][0]

    def cell0(addr):
        return u16(b, z0 + 2 * (addr - 0x4B00))

    def cell1(addr):
        return u16(b, pos["gbvm_7C00"][0] + 2 * (addr - 0x7C00))
    pp = pos["party_position"][0]
    ws = pos["wall_sets"][0]
    count = b[pos["party_count"][0]]
    names = []
    pf = pos["party_files"][0]
    for i in range(min(count, 8)):
        names.append(pascal(b[pf + 41 * i:pf + 41 * i + 41], 40))
    out["layout"] = {k: {"offset": v[0], "size": v[1]} for k, v in pos.items()}
    out["disk"] = b[0]
    out["party_position"] = {"x": _s8(b[pp]), "y": _s8(b[pp + 1]), "facing": b[pp + 2], "wall": b[pp + 3],
                             "event": b[pp + 4]}
    out["prev_interface_state"] = b[pos["prev_interface_state"][0]]
    out["interface_state"] = b[pos["interface_state"][0]]
    out["wall_sets"] = [{"walldef_id": struct.unpack_from("<h", b, ws + 4 * i)[0],
                         "slot": struct.unpack_from("<h", b, ws + 4 * i + 2)[0]} for i in range(3)]
    out["cells"] = {"map_id_4BC5": cell0(0x4BC5), "view_3d_4BE6": cell0(0x4BE6), "game_speed_4BFC": cell0(0x4BFC),
                    "picture_flags_4BFF": cell0(0x4BFF), "data_disk_7F12": cell1(0x7F12),
                    "party_size_7F3E": cell1(0x7F3E)}
    out["party_count"] = count
    out["party_files"] = names
    if party:
        d = os.path.dirname(path)
        members = []
        for n in names:
            p = None
            for f in os.listdir(d or "."):
                if f.upper() == (n + ".SAV").upper():
                    p = os.path.join(d, f)
            members.append(load_character(p, raw) if p else {"file": n + ".SAV", "missing": True})
        out["party"] = members
    if raw:
        out["raw"] = b.hex()
    return out


def load_monsters(path):
    d, b = os.path.split(path)
    itm = os.path.join(d, b.upper().replace("CHA.DAX", "ITM.DAX"))
    spc = os.path.join(d, b.upper().replace("CHA.DAX", "SPC.DAX"))
    blocks = {i: x for i, x in dax.DaxFile(path).blocks()}
    items = {i: x for i, x in dax.DaxFile(itm).blocks()} if os.path.exists(itm) else {}
    effs = {i: x for i, x in dax.DaxFile(spc).blocks()} if os.path.exists(spc) else {}
    mons = []
    for i in sorted(blocks):
        m = {"id": i, "block_size": len(blocks[i])}
        if len(blocks[i]) == CHAR_SIZE:
            m["record"] = decode_creature(blocks[i])
        if i in items:
            recs, rest = split_records(items[i], ITEM_SIZE)
            m["items"] = [r.hex() for r in recs]
            m["items_leftover"] = rest
        if i in effs:
            recs, rest = split_records(effs[i], EFFECT_SIZE)
            m["effects"] = [r.hex() for r in recs]
            m["effects_leftover"] = rest
        mons.append(m)
    orphans = sorted((set(items) | set(effs)) - set(blocks))
    return {"format": FORMAT_TAG, "kind": "monsters", "file": path, "monsters": mons, "orphan_ids": orphans}


# ----------------------------------------------------------------------------------------------------------------
# Rule tables, read from the player's START.EXE data segment (offsets: docs/re/cotab-por-import.md "Tables")

class CotabProgram:
    def __init__(self, gamedir):
        start = None
        for n in os.listdir(gamedir):
            if n.upper() == "START.EXE":
                start = os.path.join(gamedir, n)
        if not start:
            raise SystemExit("START.EXE not found in %s" % gamedir)
        img, ecs, eip, _packed = gbitem.unexepack(_read(start))
        self.image = img
        e = ecs * 16 + eip
        self.ds = None
        if img[e] == 0x9A:
            off, seg = struct.unpack_from("<HH", img, e + 1)
            t = seg * 16 + off
            for k in range(t, t + 16):
                if img[k] == 0xBA and img[k + 3:k + 5] == b"\x8E\xDA":
                    self.ds = struct.unpack_from("<H", img, k + 1)[0] * 16
        if self.ds is None:
            raise SystemExit("data segment not found in %s" % start)
        self.gamedir = gamedir
        # sanity: the race ability-limit row of humans (race 7) holds Str 3..18 for both genders
        row = self.ds_bytes(0x3F88 + 7 * 16, 4)
        if list(row) != [3, 3, 18, 18]:
            raise SystemExit("START.EXE does not look like CotAB v1.3 (race limit table not at DS:3F88)")

    def ds_byte(self, off):
        return self.image[self.ds + (off & 0xFFFF)]

    def ds_s8(self, off):
        return _s8(self.ds_byte(off))

    def ds_bytes(self, off, n):
        return self.image[self.ds + off:self.ds + off + n]


DS_RACE_LIMITS = 0x3F88     # race*16: str min[g], str max[g], exc max[g], int/wis/dex/con/cha min,max
DS_THAC0 = 0x3E3A           # class*13 + level
DS_CLASS_ITEM_MASK = 0x3EA2  # class
DS_THIEF_BASE = 0x3EC0      # level*8 + skill (1..8)
DS_THIEF_RACE = 0x3F20      # race*8 + skill (1..8), signed
DS_THIEF_DEX = 0x3F33       # dex*5 + skill (1..5), signed
DS_SPELLS = 0x37DC          # id*16: +0 caster list (0 cleric, 1 druid, 2 magic-user, 3 special), +1 spell level
DS_SLOT_GAIN = 0x42BC       # class*99 + level*5 + spell level (1..5): slots gained at that level
DS_SAVES = 0x45BE           # class*60 + level*5 + save


def strength_code(r):
    """CotAB tpov_00ed (4cb5:127f): from current Str 0x11 and current exceptional Str 0x1C."""
    s = r[0x11]
    if s < 18:
        return s
    if s == 18:
        e = r[0x1C]
        if e == 0:
            return 18
        if e <= 50:
            return 19
        if e <= 75:
            return 20
        if e <= 90:
            return 21
        if e <= 99:
            return 22
        if e == 100:
            return 23
        return None     # the routine returns a stack byte it never wrote [?]
    if s < 26:
        return s + 5
    return None


def dex_ac(dex):
    if 1 <= dex <= 3:
        return -4
    if 4 <= dex <= 6:
        return dex - 7
    if 15 <= dex <= 18:
        return dex - 14
    if dex in (19, 20):
        return 4
    if 21 <= dex <= 23:
        return 5
    if dex in (24, 25):
        return 6
    return 0


def str_to_hit(code):
    if code is None:
        return 0
    if 1 <= code <= 3:
        return -3
    if code in (4, 5):
        return -2
    if code in (6, 7):
        return -1
    if 17 <= code <= 19:
        return 1
    if 20 <= code <= 22:
        return 2
    if 23 <= code <= 25:
        return 3
    if code in (26, 27):
        return 4
    if 28 <= code <= 30:
        return code - 23
    return 0


def str_damage(code):
    if code is None:
        return 0
    if 1 <= code <= 2:
        return -2
    if 3 <= code <= 5:
        return -1
    if code == 16:
        return 1
    if 17 <= code <= 19:
        return code - 16
    if 20 <= code <= 29:
        return code - 17
    if code == 30:
        return 14
    return 0


def carry_allowance(code):
    if code is None:
        return 0
    if 1 <= code <= 3:
        return -350
    if code in (4, 5):
        return -250
    if code in (6, 7):
        return -150
    if code in (12, 13):
        return 100
    if code in (14, 15):
        return 200
    if code == 16:
        return 350
    if 17 <= code <= 21:
        return 500 + 250 * (code - 17)
    if 22 <= code <= 26:
        return 2000 + 1000 * (code - 22)
    if code == 27:
        return 7500
    if 28 <= code <= 30:
        return 9000 + 3000 * (code - 28)
    return 0


def dex_missile(dex):
    """tpov_00ed:11fd: Dex missile (to-hit) adjustment: 0-2 -4, 3-5 dex-6, 16-18 dex-15, 19-20 3, 21-23 4, 24-25 5."""
    if dex < 3:
        return -4
    if dex <= 5:
        return dex - 6
    if 16 <= dex <= 18:
        return dex - 15
    if dex in (19, 20):
        return 3
    if 21 <= dex <= 23:
        return 4
    if dex in (24, 25):
        return 5
    return 0


def earlier_class_active(r):
    """tpov_00fe:13d1: 1 when tpov_00fe:1362 (a human's first non-zero current level among slots 0-6, else slot 7's;
    0 for non-humans) is above the level at change 0xE6 (signed bytes)."""
    if _s8(r[0x74]) != 7:
        lvl = 0
    else:
        k = 0
        while k < 7 and r[0x109 + k] == 0:
            k += 1
        lvl = _s8(r[0x109 + k])
    return 1 if lvl > _s8(r[0xE6]) else 0


class BaseItems:
    """The base item table DS:5D10 (16 bytes per type): the start-up routine tpov_0060:0054 reads it from the
    game's `ITEMS` file (Reset with record size 1, Seek 2, BlockRead 0x810 bytes into DS:5D10)."""

    def __init__(self, gamedir):
        path = None
        for n in os.listdir(gamedir):
            if n.upper() == "ITEMS":
                path = os.path.join(gamedir, n)
        if not path:
            raise SystemExit("ITEMS not found in %s" % gamedir)
        self.table = bytearray(_read(path)[2:2 + 0x810].ljust(0x810, b"\0"))

    def __call__(self, t, k):
        return self.table[(t & 0xFF) * 16 + k]


def _readied(items):
    return [it for it in items if it[0x34]]


def _special_found(items, want):
    """The first readied item with special 0x3E > 0x80 (loop ends at the first match of any of `want`)."""
    found = None
    for it in items:
        if it[0x3E] > 0x80 and it[0x34]:
            v = it[0x3E] & 0x7F
            if v in want:
                found = v
                break
    return found


def recalc_stats(r, items, base):
    """tpov_00ed:0c20 (with 4cb5:0023 weapon, :021e armour movement, :02a6 AC, :03c4 encumbrance, :117b Dex AC,
    tpov_00ed:11fd Dex missile, :1317 / :13ba Str to-hit / damage, :1440 allowance). `items`: the .SWG records in
    list order (bytearrays). Returns the 13 equipment slots as item indices (the record keeps far pointers)."""
    eq = [None] * 13
    for i in range(0x151, 0x185):
        r[i] = 0
    r[0x14C] = 0
    r[0x185] = 0
    weight = 0
    readied_w = 0        # DS:4CD0: only read by the bag code, which no branch reaches (its flag [bp-8] stays 0)
    for n, it in enumerate(items):
        r[0x14C] = (r[0x14C] + 1) & 0xFF
        w = u16(it, 0x37)
        if it[0x39]:
            w = (it[0x39] * w) & 0xFFFF
        weight = (weight + w) & 0xFFFF
        if it[0x34]:
            readied_w = (readied_w + w) & 0xFFFF
            t = it[0x2E]
            slot = base(t, 0)
            if slot < 9:
                eq[slot] = n
            elif slot == 9:
                if eq[9] is None:
                    eq[9] = n
                elif eq[10] is None:
                    eq[10] = n
            if t == 0x49:
                eq[11] = n
            if t == 0x1C:
                eq[12] = n
            r[0x185] = (r[0x185] + base(t, 1)) & 0xFF
    for k in range(7):
        weight = (weight + u16(r, 0xFB + 2 * k)) & 0xFFFF
    for j in range(2):
        r[0x19E + j] = r[0x11E + j]
        r[0x1A0 + j] = r[0x120 + j]
        r[0x1A2 + j] = r[0x122 + j]
    f = [0, 0, 0, 0, 0]      # Dex, shield, other items, ring, armour (signed bytes)
    magic = False
    r[0x186] = 0
    r[0x19A] = r[0x124]
    r[0x1A5] = r[0xE4]
    r[0x199] = r[0x73]
    f[0] = dex_ac(r[0x17])
    code = strength_code(r)
    hit = str_to_hit(code) if r[0x125] else 0
    dmg = str_damage(code) if r[0x125] else 0
    if eq[0] is None:
        r[0x199] = (r[0x199] + hit) & 0xFF
        r[0x1A2] = (r[0x1A2] + dmg) & 0xFF
    else:
        wpn = items[eq[0]]
        t = wpn[0x2E]
        flags = base(t, 14)
        r[0x199] = r[0x73]
        if flags & 2:
            r[0x199] = (r[0x199] + dex_missile(r[0x17])) & 0xFF
        r[0x1A2] = base(t, 11)
        if flags & 4:
            r[0x199] = (r[0x199] + hit) & 0xFF
            r[0x1A2] = (r[0x1A2] + dmg) & 0xFF
        plus = _s8(wpn[0x32])
        if flags > 0x7F and eq[12] is not None:
            plus = _s8((plus + _s8(items[eq[12]][0x32])) & 0xFF)
        if flags & 1 and eq[11] is not None:
            plus = _s8((plus + _s8(items[eq[11]][0x32])) & 0xFF)
        r[0x1A2] = (r[0x1A2] + plus) & 0xFF
        if _s8(r[0x74]) == 2 and (0x28 < t < 0x2D or t in (0x25, 0x24)):
            plus = _s8((plus + 1) & 0xFF)
        r[0x199] = (r[0x199] + plus) & 0xFF
        r[0x19E] = base(t, 9)
        r[0x1A0] = base(t, 10)
    for it in _readied(items):
        t = it[0x2E]
        if base(t, 0) == 2:                                   # 4cb5:021e
            w = u16(it, 0x37)
            r[0x1A5] = r[0xE4] if w < 0x97 else 9 if w <= 399 else 6
            if it[0x32] and r[0x1A5] < 10:
                r[0x1A5] += 3
        b = base(t, 6)                                        # 4cb5:02a6
        if b > 0x7F:
            b &= 0x7F
            slot = base(t, 0)
            plus = _s8(it[0x32])
            if slot == 1:
                f[1] = _s8((b + plus) & 0xFF)
            elif b == 0:
                if slot == 9:
                    if f[3] < plus:
                        f[3] = plus
                else:
                    f[2] = _s8((f[2] + plus) & 0xFF)
                r[0x186] = (r[0x186] + it[0x33]) & 0xFF
            elif f[4] < b + plus:
                f[4] = _s8((b + plus) & 0xFF)
                if plus > 0 and slot == 2:
                    magic = True
    if magic:
        f[3] = 0
    struct.pack_into("<H", r, 0x187, weight)
    excess = _s16((weight - carry_allowance(code)) & 0xFFFF)  # 4cb5:03c4
    if excess < 0:
        excess = 0
    if excess <= 0x200:
        cap = r[0x1A5]
    elif excess <= 0x300:
        cap = 9
    elif excess <= 0x400:
        cap = 6
    else:
        cap = 3
    if cap < r[0x1A5]:
        r[0x1A5] = cap
    if f[4] < r[0x19A]:
        f[4] = _s8(r[0x19A])
    r[0x19A] = sum(f) & 0xFF
    r[0x19B] = (f[4] + f[2] + f[3] - 2) & 0xFF
    fighter = _s8(r[0x10B])
    old_fighter = _s8(r[0x113])
    if (fighter < 1 and (old_fighter < 1 or not earlier_class_active(r))) or _s8(r[0x74]) < 1:
        r[0xDD] = 1
    else:
        r[0xDD] = (fighter + old_fighter * earlier_class_active(r)) & 0xFF
    return eq


def recalc_load(c, items, prog, base, residue=7, fix_bonus=False, stats_after_unready=False):
    """LoadChar's two recalculations on record `c` and `items` (changed in place). Faithful by default; the manager's
    fixes (docs/re/original-bugs.md): residue 0, fix_bonus (special 0xB's skill-2 bonus not kept for skills 3-8),
    stats_after_unready (both routines again after an unready, so the result is stable across loads)."""
    readied = [it[0x34] for it in items]
    eq = recalc_stats(c, items, base)
    recalc_class_stats(c, prog, residue, items, eq, base, fix_bonus)
    if stats_after_unready and any(it[0x34] != w for it, w in zip(items, readied)):
        eq = recalc_stats(c, items, base)
        recalc_class_stats(c, prog, residue, items, eq, base, fix_bonus)


def recalc_stats_no_items(r):
    """tpov_00ed:0c20 with an empty item list (the import strips items)."""
    recalc_stats(r, [], None)


def recalc_class_stats(r, prog, thief_residue=7, items=(), eq=None, base=None, fix_bonus=False):
    """tpov_00fe:03c6. `items`, `eq` (from recalc_stats) and `base` for a character with items: readied items
    whose class mask (base byte 13) misses the usability 0x12B and that are not cursed are unreadied (0x34 := 0,
    after the stats were counted), special 0x81 doubles the magic-user slots, specials 6 / 0xB / 2 change saves
    and thief skills. `thief_residue`: the thief-skill routine's never-set bonus (see recalc_thief_skills)."""
    ds = prog
    r[0x73] = 0
    for i in range(8):
        lvl = _s8(r[0x109 + i])
        t = ds.ds_byte(DS_THAC0 + i * 13 + lvl)
        if t > r[0x73]:
            r[0x73] = t
        if _s8(r[0xE5]) < lvl:
            r[0xE5] = lvl & 0xFF
        if (i == 2 and lvl > 6) or (i == 4 and lvl > 7) or (i == 3 and lvl > 6):
            r[0x11C] = 3
    recalc_spell_slots(r, ds, items)
    recalc_saves(r, ds, items)
    if _s8(r[0x10F]) > 0:
        recalc_thief_skills(r, ds, thief_residue, items, fix_bonus)
    r[0x12B] = 0
    for i in range(8):
        old = _s8(r[0x111 + i])
        if _s8(r[0x109 + i]) > 0 or (old > 0 and old < _s8(r[0xE5])):
            r[0x12B] = (r[0x12B] + ds.ds_byte(DS_CLASS_ITEM_MASK + i)) & 0xFF
    for k in range(13):
        if eq is not None and eq[k] is not None:
            it = items[eq[k]]
            if (base(it[0x2E], 13) & r[0x12B]) == 0 and it[0x36] == 0:
                it[0x34] = 0
    if earlier_class_active(r):
        # a human whose current level exceeds 0xE6 (also every human with 0xE6 = 0, as in the shipped saves)
        for i in range(8):
            lvl = _s8(r[0x111 + i])
            if (i in (2, 3) and lvl > 6) or (i == 4 and lvl > 7):
                r[0x11C] = 3
            t = ds.ds_byte(DS_THAC0 + i * 13 + lvl)
            if t > r[0x73]:
                r[0x73] = t
        if _s8(r[0x113]) > 6 or _s8(r[0x115]) > 7 or _s8(r[0x114]) > 6:
            r[0x11C] = 3
        if _s8(r[0x117]) > 0:
            # the second pass of a former thief: the same routine again. Its stale bonus is the first pass's last
            # value (13d1's frame between the calls writes only [bp-1]), or the save routine's 7 when the first
            # pass did not run, so this pass gives the first pass's bytes again
            recalc_thief_skills(r, ds, thief_residue, items, fix_bonus)


def recalc_cleric_bonus(r, ds, rebuild):
    """tpov_00fe:0686."""
    eff = _s8(r[0x109]) + _s8(r[0x111]) * earlier_class_active(r)
    if eff <= 0:
        return
    if rebuild:
        for k in range(2, 6):
            r[0x12C + k] = 0
        r[0x12D] = 1
        for j in range(2, eff + 1):
            for k in range(1, 6):
                r[0x12C + k] = (r[0x12C + k] + ds.ds_byte(DS_SLOT_GAIN + j * 5 + k)) & 0xFF
    wis = r[0x15]
    for thr, k in ((12, 1), (13, 1), (14, 2), (15, 2), (16, 3), (17, 4)):
        if wis > thr and r[0x12C + k]:
            r[0x12C + k] += 1


def recalc_spell_slots(r, ds, items=()):
    """tpov_00fe:000f."""
    for i in range(0x12D, 0x13C):
        r[i] = 0
    eca = earlier_class_active(r)
    for i in range(8):
        old = _s8(r[0x111 + i])
        lvl = old if (eca and old != 0) else _s8(r[0x109 + i])
        if lvl <= 0:
            continue
        if i == 0:
            r[0x12D] += 1
            for j in range(2, lvl + 1):
                for k in range(1, 6):
                    r[0x12C + k] = (r[0x12C + k] + ds.ds_byte(DS_SLOT_GAIN + j * 5 + k)) & 0xFF
            recalc_cleric_bonus(r, ds, False)
            for m in range(1, 101):
                if ds.ds_byte(DS_SPELLS + m * 16) == 0 and r[0x12C + ds.ds_s8(DS_SPELLS + m * 16 + 1)] and m != 36:
                    r[0x78 + m] = 1
        elif i == 3 and lvl > 8:
            for j in range(9, lvl + 1):
                for k in range(1, 6):
                    r[0x12C + k] = (r[0x12C + k] + ds.ds_byte(DS_SLOT_GAIN + 3 * 99 + j * 5 + k)) & 0xFF
            for m in range(1, 101):
                if ds.ds_byte(DS_SPELLS + m * 16) == 0 and r[0x12C + ds.ds_s8(DS_SPELLS + m * 16 + 1)]:
                    r[0x78 + m] = 1
        elif i == 4 and lvl > 7:
            for j in range(8, lvl + 1):
                for k in range(1, 4):
                    r[0x131 + k] = (r[0x131 + k] + ds.ds_byte(DS_SLOT_GAIN + 4 * 99 + j * 5 + k)) & 0xFF
                for k in range(4, 6):
                    r[0x136 + k - 3] = (r[0x136 + k - 3] + ds.ds_byte(DS_SLOT_GAIN + 4 * 99 + j * 5 + k)) & 0xFF
            for m in range(1, 101):
                if ds.ds_byte(DS_SPELLS + m * 16) == 1:
                    r[0x78 + m] = 1
        elif i == 5:
            r[0x137] += 1
            for j in range(2, lvl + 1):
                for k in range(1, 6):
                    r[0x136 + k] = (r[0x136 + k] + ds.ds_byte(DS_SLOT_GAIN + 5 * 99 + j * 5 + k)) & 0xFF
    for it in items:
        if it[0x3E] == 0x81 and it[0x34]:     # each readied item with special exactly 0x81 doubles MU levels 1-3
            for k in range(1, 4):
                r[0x136 + k] = (r[0x136 + k] * 2) & 0xFF


def recalc_saves(r, ds, items=()):
    """tpov_00fe:07fb. A readied item with special 6 gives the dwarf/halfling Constitution bonus on save 0."""
    con_item = _special_found(items, (6,)) is not None
    for i in range(5):
        r[0xDF + i] = 20
        for j in range(8):
            lvl = _s8(r[0x109 + j])
            if lvl > 0:
                t = ds.ds_byte(DS_SAVES + j * 60 + lvl * 5 + i)
                if t < r[0xDF + i]:
                    r[0xDF + i] = t
        old7 = _s8(r[0x118])
        if old7 < _s8(r[0x110]):
            t = ds.ds_byte(DS_SAVES + 7 * 60 + old7 * 5 + i)
            if t < r[0xDF + i]:
                r[0xDF + i] = t
        con = r[0x19]
        if i == 0 and (_s8(r[0x74]) in (1, 5) or con_item):
            add = 1 if 4 <= con <= 6 else 2 if 7 <= con <= 10 else 3 if 11 <= con <= 13 else \
                4 if 14 <= con <= 17 else 5 if con == 18 else 0
            r[0xDF] = (r[0xDF] + add) & 0xFF
        if i == 0:
            add = 1 if con in (19, 20) else 2 if con in (21, 22) else 3 if con in (23, 24) else 4 if con == 25 else 0
            r[0xDF] = (r[0xDF] + add) & 0xFF


def recalc_thief_skills(r, ds, residue, items=(), fix_bonus=False):
    """tpov_00fe:0aea. `residue`: the bonus local [bp-2], which only a readied special-0xB item sets; otherwise it
    holds what the caller's frame left there: on the class recalculation the saving-throw routine's last loop
    counter, 7 (DOSBox-X s74). The first readied item with special 0xB or 2 (the loop stops at it) decides:
    0xB raises the level used for skill 1 to 5 and for skill 2 to 7 (bonus 0), or gives bonus 5 when the level is
    already that high, and the bonus of skill 2 stays for skills 3-8; 2 raises a level below 4 to 4, or adds 10 to
    every skill from level 4 up."""
    sp = _special_found(items, (0xB, 2))
    s0b, s02 = sp == 0xB, sp == 2
    level = _s8((_s8(r[0x10F]) + _s8(r[0x117]) * earlier_class_active(r)) & 0xFF)
    if level < 4 and s02:
        level, s02 = 4, False
    race = _s8(r[0x74])
    bonus = residue
    for i in range(1, 9):
        lv = level
        if s0b and i == 1:
            if level < 5:
                lv, bonus = 5, 0
            else:
                bonus = 5
        elif s0b and i == 2:
            if level < 7:
                lv, bonus = 7, 0
            else:
                bonus = 5
        elif s0b and fix_bonus:
            bonus = residue     # the manager's fix: skills 3-8 do not keep skill 2's bonus
        base = ds.ds_byte(DS_THIEF_BASE + lv * 8 + i)
        radj = ds.ds_s8(DS_THIEF_RACE + race * 8 + i)
        if radj < 0 and base < abs(radj) + bonus:
            r[0xE9 + i] = 0
        else:
            v = bonus + base + radj
            if i < 6:
                v += ds.ds_s8(DS_THIEF_DEX + r[0x17] * 5 + i)
            r[0xE9 + i] = v & 0xFF
        if s02:
            r[0xE9 + i] = (r[0xE9 + i] + 10) & 0xFF


# ----------------------------------------------------------------------------------------------------------------
# The PoR import (tpov_00a1:22a0 LoadChar in Pool mode, conversion tpov_00a1:14b3)

def clean_file_name(name):
    """root:61ea: drop ' . * , ? / \\ : ; |', keep 8 characters, upper case."""
    for ch in " .*,?/\\:;|":
        name = name.replace(ch, "")
    return name[:8].upper()


def convert_por_record(p, prog, fix_strength=False):
    if len(p) < POR_SIZE:
        raise ValueError("PoR record must be %d bytes" % POR_SIZE)
    c = bytearray(CHAR_SIZE)
    c[0x74] = p[0x2E]
    c[0x119] = p[0x9E]
    n = min(p[0], 15)
    c[0:1 + n] = bytes([n]) + bytes(p[1:1 + n])
    race, gender = _s8(c[0x74]), _s8(c[0x119])
    lim = DS_RACE_LIMITS + race * 16
    for i in range(6):
        v = p[0x10 + i]
        if i == 0:
            lo, hi = prog.ds_byte(lim + gender), prog.ds_byte(lim + 2 + gender)
        else:
            lo, hi = prog.ds_byte(lim + 4 + 2 * i), prog.ds_byte(lim + 5 + 2 * i)
        if v < lo:
            v = lo
        if v > hi:
            v = hi
        c[0x10 + 2 * i] = v
        c[0x11 + 2 * i] = v
    c[0x1C] = p[0x16]
    exc_max = prog.ds_byte(lim + 4 + gender)
    if c[0x10] < exc_max and not fix_strength:
        c[0x10] = exc_max            # the program's slip: permanent Str := exceptional-Str limit (original bug);
                                     # the manager's fix skips this store, nothing else
    c[0x1D] = p[0x16]
    if fix_strength and c[0x1C] > exc_max:
        # the fix does what the slipped code was meant to (creation's cap, tpov_00a7:192a)
        c[0x1C] = exc_max
        c[0x1D] = exc_max
    c[0x73] = p[0x2D]
    c[0x75] = p[0x2F]
    c[0x76:0x78] = p[0x30:0x32]
    c[0x78] = p[0x32]
    c[0x79:0x79 + 56] = p[0x33:0x33 + 56]
    c[0x9C] = 0                      # spell id 36 forgotten
    c[0xDD] = p[0x6B]
    c[0xDE] = p[0x6C]
    c[0xDF:0xE4] = p[0x6D:0x72]
    c[0xE4] = p[0x72]
    c[0xE5] = p[0x73]
    c[0xE6] = c[0xE5]
    c[0xE7] = p[0x74]
    c[0xE8] = p[0x75]
    c[0xE9] = p[0x76]
    c[0xEA:0xF2] = p[0x77:0x7F]
    c[0xF6:0xFB] = p[0x83:0x88]
    struct.pack_into("<H", c, 0x103, 300)
    c[0x109:0x111] = p[0x96:0x9E]
    c[0x11A] = p[0x9F]
    c[0x11B] = p[0xA0]
    c[0x11C:0x124] = p[0xA1:0xA9]
    c[0x124] = p[0xA9]
    c[0x125] = p[0xAA]
    c[0x126] = p[0xAB]
    c[0x127:0x12B] = p[0xAC:0xB0]
    c[0x12B] = p[0xB0]
    c[0x12C] = p[0xB1]
    for j in range(1, 4):
        c[0x12C + j] = p[0xB1 + j]
        c[0x136 + j] = p[0xB4 + j]
    c[0x13C:0x13F] = p[0xB8:0xBB]
    c[0x13F:0x143] = p[0xBB:0xBF]
    c[0x144] = p[0xC0]
    c[0x145:0x14B] = p[0xC1:0xC7]
    c[0x14C] = p[0xC7]
    c[0x151:0x185] = p[0xCC:0x100]
    c[0x185] = p[0x100]
    c[0x186] = p[0x101]
    c[0x187:0x189] = p[0x102:0x104]
    c[0x195:0x198] = p[0x10C:0x10F]
    c[0x199:0x1A4] = p[0x110:0x11B]
    c[0x1A4] = p[0x11B]
    c[0x1A5] = p[0x11C]
    return c


def convert_por(porpath, prog, fix_strength=False, thief_residue=7, order=None):
    """Returns (record, effects, notes). The side files are looked up the program's way: in the folder of PORCHAR,
    by the converted character's cleaned name (not by PORCHAR's own name)."""
    p = _read(porpath)
    notes = []
    if len(p) != POR_SIZE:
        notes.append("file is %d bytes; the Add list only shows files of exactly 285 bytes" % len(p))
    if p[0x84] > 0x7F:
        notes.append("byte 0x84 > 0x7F (NPC): the Add list leaves this file out")
    c = convert_por_record(p, prog, fix_strength)
    d = os.path.dirname(porpath) or "."
    stem = clean_file_name(pascal(c[0:16], 15))
    listing = {n.upper(): os.path.join(d, n) for n in os.listdir(d)}
    effects = []
    items = []
    if (stem + ".SWG") in listing:
        recs, _ = split_records(_read(listing[stem + ".SWG"]), ITEM_SIZE)
        items = [bytearray(x) for x in recs]
        notes.append("%s.SWG: %d items taken (CotAB's own item file of that name)" % (stem, len(items)))
    if (stem + ".FX") in listing:
        recs, _ = split_records(_read(listing[stem + ".FX"]), EFFECT_SIZE)
        effects += [bytearray(x) for x in recs]
        notes.append("%s.FX: %d effects kept as they are" % (stem, len(recs)))
    if (stem + ".SPC") in listing:
        recs, _ = split_records(_read(listing[stem + ".SPC"]), EFFECT_SIZE)
        kept = [bytearray(x) for x in recs if x[0] in POR_KEPT_EFFECTS]
        notes.append("%s.SPC: %d of %d effects kept (ids %s)" % (stem, len(kept), len(recs),
                                                                 [x[0] for x in kept]))
        effects += kept
    for e in effects:
        e[5:9] = bytes(4)
    base = BaseItems(prog.gamedir) if items else None
    eq = recalc_stats(c, items, base)
    recalc_class_stats(c, prog, thief_residue, items, eq, base)
    if order is not None:
        c[0x143] = order
    return c, effects, notes, items


# ----------------------------------------------------------------------------------------------------------------
# The Hillsfar import (tpov_00a1:22a0 LoadChar in Hillsfar mode 2; merge tpov_00a1:1f35; silent training
# tpov_00a7:4d07). Spec: docs/re/hillsfar-import.md.

HIL_SIZE = 0xBC             # 188
DS_CLASS_BIT = 0x3EAA       # class: training-hall bit
DS_CON_HP_LEVELS = 0x3EBB   # class: Con HP bonus applies below this level
DS_CON_HP = 0x4281          # con: HP bonus per level (signed)
DS_XP = 0x4293              # class*99 + level*4: XP for that level (signed 32-bit; <= 0 = cannot reach)
DS_ICON_COLORS = 0x3EC2     # 1..6: default icon colours
DS_HIL_CLASS = 0x051A       # Hillsfar class nibble -> CotAB class
DS_COIN_VALUE = 0x0CA4      # coin 0..4: value in coppers (32-bit); DS:0CB0 (gold's) is the divisor
# Hillsfar's racial effects on the from-scratch path, by CotAB race (tpov_00a1:2a7b..): (icon size, effect ids)
HIL_RACE_EFFECTS = {5: (1, [0x61]), 1: (1, [0x61, 0x1A, 0x2F]), 3: (1, [0x61, 0x12, 0x2F, 0x30]),
                    2: (2, [0x6B]), 4: (2, [0x7C])}
# Items made from Hillsfar charges on the .GUY path (tpov_00ed:327f arguments): record offset, then the bytes
# 0x2E..0x31, 0x32, weight per charge, value per charge, 0x3D
HIL_ITEMS = [(0x1D, (0x46, 0xA8, 0xA7, 0x57), 0, 0, 200, 0x1F),     # chime
             (0x23, (0x4F, 0xCE, 0xA7, 0x45), 1, 1, 350, 0x41),     # wand (weight 1, not per charge)
             (0x86, (0x45, 0xA8, 0xA7, 0x42), 0, 0, 200, 0x1F),     # ring
             (0x87, (0x46, 0xB9, 0xA7, 0x40), 0, 10, 400, 0x3E)]    # potions (weight 10 per potion)


def _s16(v):
    return v - 0x10000 if v & 0x8000 else v


def _s32(b, o):
    return struct.unpack_from("<i", b, o)[0]


def hil_name(h):
    """The C string at 4 (tpov_00a1:001e), as the 15-character Pascal string the program compares."""
    raw = bytes(h[4:20])
    n = raw.index(0) if 0 in raw else 16
    return raw[:min(n, 15)].decode("cp437")


def con_hp_bonus(r, ds):
    """tpov_00a7:45c1: the Con hit-point bonus per level over the classes still below their Con-bonus level."""
    b = 0
    for i in range(8):
        lvl = _s8(r[0x109 + i])
        if lvl > 0 and r[0x109 + i] < ds.ds_byte(DS_CON_HP_LEVELS + i):
            b += ds.ds_s8(DS_CON_HP + r[0x19])
            if _s8(r[0x75]) in (2, 3, 4):
                con = r[0x19]
                b += {17: 1, 18: 2, 19: 3, 20: 3, 21: 4, 22: 4, 23: 4, 24: 5, 25: 5}.get(con, 0)
            if i == 4 and _s8(r[0x10D]) == 1:
                b *= 2
    return _s8(b & 0xFF)


def coin_value(r, ds):
    """tpov_00af:33ae: (coins 0..4 x their value + 100) / gold's value, signed 32-bit."""
    t = 0
    for i in range(5):
        t += u16(r, 0xFB + 2 * i) * struct.unpack_from("<i", ds.image, ds.ds + DS_COIN_VALUE + 4 * i)[0]
    t = (t + 100) & 0xFFFFFFFF
    t = t - (1 << 32) if t & 0x80000000 else t
    d = struct.unpack_from("<i", ds.image, ds.ds + DS_COIN_VALUE + 12)[0]
    return int(t / d)


def give_platinum(r, n):
    """tpov_00ba:021c with its weight check tpov_00ba:006d: the coins that fit under carry allowance + 1500."""
    cap = (carry_allowance(strength_code(r)) + 1500) & 0xFFFF
    w = u16(r, 0x187)
    if (w + n) & 0xFFFF > cap:
        n = (cap - w) & 0xFFFF
    struct.pack_into("<H", r, 0x103, (u16(r, 0x103) + n) & 0xFFFF)
    struct.pack_into("<H", r, 0x187, (w + n) & 0xFFFF)


def _demi_limit(r, i, lvl):
    """tpov_00a7:4d07's demi-human level limits (equalities on the current level, current Str 0x11 / Int 0x13)."""
    race, s, n = _s8(r[0x74]), r[0x11], r[0x13]
    if race == 1:
        return i == 2 and (lvl == 9 or (lvl == 8 and s == 17) or (lvl == 7 and s < 17))
    if race == 2:
        return (i == 2 and (lvl == 7 or (lvl == 6 and s == 17) or (lvl == 5 and s < 17))) or \
               (i == 5 and (lvl == 11 or (lvl == 9 and n < 17) or (lvl == 10 and n == 17)))
    if race == 3:
        return i == 2 and (lvl == 6 or (lvl == 5 and s < 18))
    if race == 4:
        if i == 0:
            return lvl == 5
        return (i in (2, 4) and (lvl == 8 or (lvl == 7 and s == 17) or (lvl == 6 and s < 17))) or \
               (i == 5 and (lvl == 8 or (lvl == 7 and n == 17) or (lvl == 6 and n < 17)))
    if race == 5:
        return i == 2 and (lvl == 6 or (lvl == 5 and s == 17) or (lvl == 4 and s < 17))
    return False


def train_silently(r, ds, thief_residue=7):
    """tpov_00a7:4d07 with the silent flag (DS:4FE1 = 1) and the hall mask 0xFF, called until it sets the done flag:
    every class whose next level's XP the character has goes up one level, then the class recalculation, until none
    can. No cost, no XP change, no class or hall limit; demi-human limits apply. The HP rolls are not modelled (every
    caller overwrites max, rolled and current HP afterwards)."""
    if r[0x195] != 0:
        raise ValueError("status %d: the program's training refuses a character that is not okay without setting its "
                         "done flag, so Curse loops for ever (original bug); not imported" % r[0x195])
    for _ in range(1000):
        can = 0
        for i in range(8):
            lvl = _s8(r[0x109 + i])
            if lvl <= 0 or _demi_limit(r, i, r[0x109 + i]):
                continue
            o = DS_XP + i * 99 + _s8((r[0x109 + i] + 1) & 0xFF) * 4
            need = struct.unpack_from("<i", ds.image, ds.ds + (o & 0xFFFF))[0]
            if need <= _s32(r, 0x127) and need > 0:
                can = (can + ds.ds_byte(DS_CLASS_BIT + i)) & 0xFF
        if can == 0:
            return
        r[0x12B] = 0
        for i in range(8):
            if _s8(r[0x109 + i]) > 0 and ds.ds_byte(DS_CLASS_BIT + i) & can:
                r[0x109 + i] = (r[0x109 + i] + 1) & 0xFF
                if r[0xE7]:
                    r[0xE8] = (r[0xE8] - r[0xE8] // r[0xE7]) & 0xFF
                    r[0xE7] -= 1
        recalc_class_stats(r, ds, thief_residue)
        mu = r[0x10E]
        if mu == 2:
            r[0x87] = 1
        elif mu == 3:
            r[0x9A] = 1
            r[0x82] = 1
        elif mu == 4:
            r[0x97] = 1
        elif mu == 5:
            r[0xA7] = 1
    raise RuntimeError("training did not end")


def _set_class_flags(r, h):
    r[0x109] = 1 if h[0xB7] else 0
    r[0x10E] = 1 if h[0xB8] else 0
    r[0x10B] = 1 if h[0xB9] else 0
    r[0x10F] = 1 if h[0xBA] else 0
    r[0xE5] = 1


def _set_hp(r, h, ds):
    r[0x78] = h[0x21]
    r[0x12C] = (r[0x78] - con_hp_bonus(r, ds)) & 0xFF
    r[0x1A4] = h[0x20]


def merge_hil(r, h, ds, thief_residue=7):
    """tpov_00a1:1f35: the Hillsfar record into an existing character (a CotAB .GUY or a converted PoR .CHA)."""
    if r[0x10] < h[0x14]:
        r[0x10] = r[0x11] = h[0x14]
    if r[0x1C] < h[0x15]:
        r[0x1C] = r[0x1D] = h[0x15]
    for i in range(1, 6):
        if r[0x10 + 2 * i] < h[0x15 + i]:
            r[0x10 + 2 * i] = r[0x11 + 2 * i] = h[0x15 + i]
    if _s32(r, 0x127) < _s32(h, 0x2E):
        r[0x127:0x12B] = h[0x2E:0x32]
    gold = _s32(h, 0x28)
    if coin_value(r, ds) < gold:
        for i in range(5):
            c = u16(r, 0xFB + 2 * i)
            struct.pack_into("<H", r, 0xFB + 2 * i, 0)
            struct.pack_into("<H", r, 0x187, (u16(r, 0x187) - c) & 0xFFFF)
        give_platinum(r, int(gold / 5) & 0xFFFF)
    if u16(r, 0x76) < u16(h, 0x1E):
        r[0x76:0x78] = h[0x1E:0x20]
    _set_class_flags(r, h)
    if h[0x26]:
        r[0x192] = 1
    train_silently(r, ds, thief_residue)
    _set_hp(r, h, ds)


def hil_items(h):
    out = []
    for off, words, b32, wt, val, b3d in HIL_ITEMS:
        n = h[off]
        if not n:
            continue
        it = bytearray(ITEM_SIZE)
        it[0x2E:0x32] = bytes(words)
        it[0x32] = b32
        struct.pack_into("<H", it, 0x37, (wt * n if off == 0x87 else wt) & 0xFFFF)
        struct.pack_into("<H", it, 0x3A, (val * n) & 0xFFFF)
        it[0x3C] = n
        it[0x3D] = b3d
        out.append(it)
    return out


def hil_from_scratch(h, ds, thief_residue=7, random_id=0):
    """LoadChar mode 2 with no same-named .GUY or .CHA (tpov_00a1:2a00..2c8c): a new level-1 character from the
    Hillsfar record, trained silently, with 300 platinum."""
    r = bytearray(CHAR_SIZE)
    for k in range(1, 7):
        v = ds.ds_byte(DS_ICON_COLORS + k)
        r[0x144 + k] = (v + (v + 8) * 16) & 0xFF
    r[0x124] = 0x32
    r[0x73] = 0x28
    r[0x195] = 0
    r[0x196] = 1
    r[0x13F] = 1
    r[0x140] = 1
    r[0xDE] = 1
    r[0x126] = random_id & 0xFF
    r[0x143] = 10
    r[0x11C] = 2
    r[0x11E] = 1
    r[0x120] = 2
    r[0x125] = 1
    r[0xE4] = 0x0C
    name = hil_name(h).encode("cp437")
    r[0] = len(name)
    r[1:1 + len(name)] = name
    r[0x10] = r[0x11] = h[0x14]
    r[0x1C] = r[0x1D] = h[0x15]
    for i in range(1, 6):
        r[0x10 + 2 * i] = r[0x11 + 2 * i] = h[0x15 + i]
    r[0x74] = (h[0x2D] + 1) & 0xFF
    if r[0x74] == 6:
        r[0x74] = 7
    size, ids = HIL_RACE_EFFECTS.get(r[0x74], (2, []))
    r[0x144] = size
    effects = [bytearray([e, 0, 0, 0xFF, 0, 0, 0, 0, 0]) for e in ids]
    r[0x75] = ds.ds_byte(DS_HIL_CLASS + (h[0x35] & 0xF))
    r[0x76:0x78] = h[0x1E:0x20]
    _set_class_flags(r, h)
    r[0x119] = h[0x2C]
    r[0x11B] = h[0x1C]
    r[0x127:0x12B] = h[0x2E:0x32]
    if _s8(r[0x10E]) > 0:
        for o in (0x83, 0x8A, 0x8B, 0x8D):
            r[o] = 1
    train_silently(r, ds, thief_residue)
    give_platinum(r, 300)
    _set_hp(r, h, ds)
    return r, effects


def _stored_name_match(folder, ext, name):
    """tpov_00a1:13ae: a file *ext in the folder whose first 16 bytes, as a Pascal string, equal `name`."""
    for n in sorted(os.listdir(folder)):
        if n.upper().endswith(ext.upper()):
            b = _read(os.path.join(folder, n))[:16]
            if b and b[0] <= 15 and bytes(b[1:1 + b[0]]).decode("cp437") == name:
                return n
    return None


def convert_hil(hilpath, prog, fix_strength=False, thief_residue=7, order=None, random_id=0, faithful=True):
    """Returns (record, items, effects, path, notes): LoadChar in Hillsfar mode, its side files looked up as the
    program does in the .HIL's folder. faithful=False applies the manager's fixes for the lost .SWG items, the
    .CHA path's missing racial effects and the from-scratch path's .FX (docs/re/original-bugs.md)."""
    h = _read(hilpath)
    notes = []
    if len(h) != HIL_SIZE:
        notes.append("file is %d bytes; the Add list only shows files of exactly 188 bytes" % len(h))
    h = bytearray(h[:HIL_SIZE].ljust(HIL_SIZE, b"\0"))
    d = os.path.dirname(hilpath) or "."
    listing = {n.upper(): os.path.join(d, n) for n in os.listdir(d)}
    stem = os.path.splitext(os.path.basename(hilpath))[0].upper()
    name = hil_name(h)
    items, effects, made = [], [], []
    if _stored_name_match(d, ".GUY", name):
        path = "guy"
        src = listing.get(stem + ".GUY")
        if not src:
            raise FileNotFoundError("a .GUY holds the name %r but %s.GUY does not exist: the program waits for a "
                                    "disk" % (name, stem))
        r = bytearray(_read(src)[:CHAR_SIZE])
        for o in (0x14D, 0xF2, 0x18D, 0x189):
            r[o:o + 4] = bytes(4)
        merge_hil(r, h, prog, thief_residue)
        made = hil_items(h)
        items += made
    elif _stored_name_match(d, ".CHA", name):
        path = "cha"
        src = listing.get(stem + ".CHA")
        if not src:
            raise FileNotFoundError("a .CHA holds the name %r but %s.CHA does not exist" % (name, stem))
        r = convert_por_record(_read(src)[:POR_SIZE], prog, fix_strength)
        merge_hil(r, h, prog, thief_residue)
        if not faithful:
            spc = listing.get(stem + ".SPC")
            if spc:
                recs, _ = split_records(_read(spc), EFFECT_SIZE)
                effects += [bytearray(x[:5]) + bytes(4) for x in recs if x[0] in POR_KEPT_EFFECTS]
                notes.append("fix: racial effects from %s.SPC kept" % stem)
    else:
        path = "scratch"
        r, effects = hil_from_scratch(h, prog, thief_residue, random_id)
    cname = clean_file_name(pascal(r[0:16], 15))
    if (cname + ".SWG") in listing:
        recs, _ = split_records(_read(listing[cname + ".SWG"]), ITEM_SIZE)
        if made and faithful:
            notes.append("%s.SWG: %d items lost (chained after the Hillsfar item template; original bug)"
                         % (cname, len(recs)))
        else:
            items += [bytearray(x) for x in recs]
    if (cname + ".FX") in listing:
        recs, _ = split_records(_read(listing[cname + ".FX"]), EFFECT_SIZE)
        if effects and path == "scratch" and faithful:
            notes.append("%s.FX: %d effects lost (the program chains them to an unset pointer; original bug)"
                         % (cname, len(recs)))
        else:
            effects += [bytearray(x) for x in recs]
    for e in effects:
        e[5:9] = bytes(4)
    for it in items:
        it[0x2A:0x2E] = bytes(4)
    recalc_load(r, items, prog, BaseItems(prog.gamedir) if items else None, thief_residue,
                not faithful, not faithful)
    if order is not None:
        r[0x143] = order
    notes.append("path: " + path)
    return r, items, effects, path, notes


def verify_hil(fixdir, prog):
    """Replay the Hillsfar fixture (tests/fixtures-private/hillsfar): each run's .HIL files in list order (file names
    sorted), converted from run*/in and byte-compared with run*/out/CHRDATHn (stale pointers skipped; the
    from-scratch random byte 0x126 skipped)."""
    mask = stale_mask()
    diffs, n = [], 0
    for run in sorted(x for x in os.listdir(fixdir) if x.startswith("run")):
        ind = os.path.join(fixdir, run, "in")
        outd = os.path.join(fixdir, run, "out")
        hils = [x for x in os.listdir(ind) if x.upper().endswith(".HIL")]
        hils.sort(key=str.upper)     # the Add list's order: the folder's (DOSBox-X: file names sorted)
        for k, f in enumerate(hils, 1):
            r, items, effects, path, _ = convert_hil(os.path.join(ind, f), prog, order=k - 1)
            want = _read(os.path.join(outd, "CHRDATH%d.SAV" % k))
            n += 1
            for i in range(CHAR_SIZE):
                if not mask[i] and r[i] != want[i] and not (path == "scratch" and i == 0x126):
                    diffs.append({"run": run, "hil": f, "offset": hex(i), "ours": r[i], "program": want[i]})
            for ext, have, size, cmp in ((".SWG", items, ITEM_SIZE, 0x2A), (".FX", effects, EFFECT_SIZE, 5)):
                p = os.path.join(outd, "CHRDATH%d%s" % (k, ext))
                w, _ = split_records(_read(p), size) if os.path.exists(p) else ([], 0)
                if len(w) != len(have):
                    diffs.append({"run": run, "hil": f, ext: [len(have), len(w)]})
                for a, b in zip(have, w):
                    if bytes(a[:cmp]) + bytes(a[cmp + 4:]) != bytes(b[:cmp]) + bytes(b[cmp + 4:]):
                        diffs.append({"run": run, "hil": f, ext: [bytes(a).hex(), bytes(b).hex()]})
    return {"members": n, "differences": diffs}


# Bytes a byte-compare with the program's own files must skip: far pointers written as they were in memory.
STALE = [(0xF2, 4), (0x14D, 4), (0x151, 52), (0x189, 4), (0x18D, 4)]


def stale_mask():
    m = bytearray(CHAR_SIZE)
    for o, n in STALE:
        for i in range(o, o + n):
            m[i] = 1
    return m


# ----------------------------------------------------------------------------------------------------------------

def run_check(gamedir):
    problems = []
    counts = {}
    item_types = []
    files = {n.upper(): os.path.join(gamedir, n) for n in os.listdir(gamedir)}
    save_dirs = [gamedir] + [os.path.join(gamedir, n) for n in os.listdir(gamedir)
                             if os.path.isdir(os.path.join(gamedir, n)) and n.upper() == "SAVE"]
    for sd in save_dirs:
        for n in sorted(os.listdir(sd)):
            p = os.path.join(sd, n)
            u = n.upper()
            if u.startswith("SAVGAM") and u.endswith(".DAT"):
                g = load_savegame(p)
                counts["savegames"] = counts.get("savegames", 0) + 1
                if g.get("error"):
                    problems.append("%s: %s" % (n, g["error"]))
                    continue
                for m in g["party"]:
                    if m.get("missing"):
                        problems.append("%s: member file %s missing" % (n, m["file"]))
            elif u.endswith(".SAV") or u.endswith(".GUY"):
                c = load_character(p)
                counts["characters"] = counts.get("characters", 0) + 1
                r = c["record"]
                if c["leftover_bytes"]:
                    problems.append("%s: %d bytes left over" % (n, c["leftover_bytes"]))
                for s in STATS:
                    if not 3 <= r["abilities"][s]["current"] <= 25:
                        problems.append("%s: %s %d" % (n, s, r["abilities"][s]["current"]))
                if r["race"]["name"] is None or r["class"]["name"] is None or r["combat"]["status"]["name"] is None:
                    problems.append("%s: unknown enum code" % n)
                if r["hp"]["current"] > r["hp"]["max"]:
                    problems.append("%s: current HP above max" % n)
                ni = len(c["items"]["records"]) if c["items"] else 0
                if ni != r["item_count"]:
                    problems.append("%s: item count %d, .SWG holds %d" % (n, r["item_count"], ni))
                for k in ("items", "effects"):
                    if c[k] and c[k]["leftover_bytes"]:
                        problems.append("%s: %s file has %d bytes left over" % (n, k, c[k]["leftover_bytes"]))
                counts["effects"] = counts.get("effects", 0) + (len(c["effects"]["records"]) if c["effects"] else 0)
                counts["items"] = counts.get("items", 0) + ni
    for n in sorted(files):
        if n.startswith("MON") and n.endswith("CHA.DAX"):
            m = load_monsters(files[n])
            for x in m["monsters"]:
                counts["monsters"] = counts.get("monsters", 0) + 1
                if x["block_size"] != CHAR_SIZE:
                    problems.append("%s block %d: %d bytes" % (n, x["id"], x["block_size"]))
                if x.get("items_leftover") or x.get("effects_leftover"):
                    problems.append("%s block %d: item/effect block not a record multiple" % (n, x["id"]))
                counts["monster_items"] = counts.get("monster_items", 0) + len(x.get("items", []))
                counts["monster_effects"] = counts.get("monster_effects", 0) + len(x.get("effects", []))
            if m["orphan_ids"]:
                problems.append("%s: ITM/SPC ids without a CHA block: %s" % (n, m["orphan_ids"]))
        if n.startswith("ITEM") and n.endswith(".DAX") and n[4:5].isdigit():
            for i, b in dax.DaxFile(files[n]).blocks():
                counts["treasure_items"] = counts.get("treasure_items", 0) + len(b) // ITEM_SIZE
                if len(b) % ITEM_SIZE:
                    problems.append("%s block %d: %d bytes, not a multiple of 63" % (n, i, len(b)))
                item_types += [("%s block %d" % (n, i), b[k * ITEM_SIZE + 0x2E]) for k in range(len(b) // ITEM_SIZE)]
        if n.startswith("MON") and n.endswith("ITM.DAX"):
            for i, b in dax.DaxFile(files[n]).blocks():
                item_types += [("%s block %d" % (n, i), b[k * ITEM_SIZE + 0x2E]) for k in range(len(b) // ITEM_SIZE)]
    # The base item table ITEMS: u16 header + 128 types x 16 bytes, read at start-up from offset 2 into DS:5D10
    # (0x810 bytes, tpov_0060:0054). An item record's type byte +0x2E indexes it (docs/re/survey-cotab.md section 5).
    if "ITEMS" in files:
        size = os.path.getsize(files["ITEMS"])
        counts["item_types"] = (size - 2) // BASE_ITEM_SIZE
        if size != 2 + 128 * BASE_ITEM_SIZE:
            problems.append("ITEMS: %d bytes, expected %d" % (size, 2 + 128 * BASE_ITEM_SIZE))
    for where, t in item_types:
        if t >= 128:
            problems.append("%s: item type %d outside the 128-entry base table" % (where, t))
    counts["item_records_type_checked"] = len(item_types)
    return {"counts": counts, "problems": problems}


def verify_import(fixdir, prog):
    """Replay a DOSBox-X import fixture: convert each PoR file and byte-compare with what CotAB saved (the stale
    pointer bytes skipped; effect records compared on bytes 0-4)."""
    man = json.loads(_read(os.path.join(fixdir, "manifest.json")))
    mask = stale_mask()
    diffs = []
    for pair in man["pairs"]:
        c, eff, _notes, _items = convert_por(os.path.join(fixdir, "por", pair["por"]), prog, order=pair["order"])
        want = _read(os.path.join(fixdir, "cotab", pair["cotab"] + ".SAV"))
        for i in range(CHAR_SIZE):
            if not mask[i] and c[i] != want[i]:
                diffs.append({"file": pair["por"], "offset": hex(i), "ours": c[i], "program": want[i]})
        fxp = os.path.join(fixdir, "cotab", pair["cotab"] + ".FX")
        wfx, _ = split_records(_read(fxp), EFFECT_SIZE) if os.path.exists(fxp) else ([], 0)
        if len(wfx) != len(eff):
            diffs.append({"file": pair["por"], "effects": [len(eff), len(wfx)]})
        for a, b in zip(eff, wfx):
            if bytes(a[:5]) != bytes(b[:5]):
                diffs.append({"file": pair["por"], "effect": [bytes(a).hex(), bytes(b).hex()]})
    return {"pairs": len(man["pairs"]), "differences": diffs}


def verify_load(fixdir, prog):
    """Replay a Curse-mode load: each `CHRDATAn.SAV.in` (with its `CHRDATAn.SWG.in` items when present),
    recalculated as LoadChar does (order n-1), against the program's `CHRDATDn.SAV` / `.SWG` (pointer bytes
    skipped: record 0xF2.., item next pointer +0x2A..+0x2D)."""
    mask = stale_mask()
    diffs, n = [], 0
    base = None
    for k in range(1, 9):
        src = os.path.join(fixdir, "CHRDATA%d.SAV.in" % k)
        want = os.path.join(fixdir, "CHRDATD%d.SAV" % k)
        if not os.path.exists(src) or not os.path.exists(want):
            continue
        c = bytearray(_read(src))
        swg = src[:-7] + ".SWG.in"
        items = []
        if os.path.exists(swg):
            items = [bytearray(x) for x in split_records(_read(swg), ITEM_SIZE)[0]]
            base = base or BaseItems(prog.gamedir)
        eq = recalc_stats(c, items, base)
        recalc_class_stats(c, prog, 7, items, eq, base)
        c[0x143] = k - 1
        w = _read(want)
        n += 1
        diffs += [{"member": k, "offset": hex(i), "ours": c[i], "program": w[i]}
                  for i in range(CHAR_SIZE) if not mask[i] and c[i] != w[i]]
        wswg = want[:-4] + ".SWG"
        wit = split_records(_read(wswg), ITEM_SIZE)[0] if os.path.exists(wswg) else []
        if len(wit) != len(items):
            diffs.append({"member": k, "items": [len(items), len(wit)]})
        for j, (x, y) in enumerate(zip(items, wit)):
            diffs += [{"member": k, "item": j, "offset": hex(i), "ours": x[i], "program": y[i]}
                      for i in range(ITEM_SIZE) if not 0x2A <= i < 0x2E and x[i] != y[i]]
    return {"members": n, "differences": diffs}


def _opt(argv, name, default=None):
    if name in argv:
        i = argv.index(name)
        v = argv[i + 1]
        del argv[i:i + 2]
        return v
    return default


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    cmd, args = argv[1], argv[2:]
    as_json = "--json" in args
    raw = "--raw" in args
    args = [a for a in args if a not in ("--json", "--raw")]
    if cmd == "char":
        out = load_character(args[0], raw)
    elif cmd == "items":
        out = load_list(args[0], ITEM_SIZE, decode_item)
    elif cmd == "effects":
        out = load_list(args[0], EFFECT_SIZE, decode_effect)
    elif cmd == "savegame":
        out = load_savegame(args[0], raw=raw)
    elif cmd == "monsters":
        out = load_monsters(args[0])
    elif cmd == "check":
        out = run_check(args[0])
        print(json.dumps(out, indent=1))
        return 1 if out["problems"] else 0
    elif cmd == "verify-load":
        cot = _opt(args, "--cotab")
        if not cot or len(args) != 1:
            print("usage: verify-load FIXDIR --cotab COTABDIR")
            return 2
        out = verify_load(args[0], CotabProgram(cot))
        print(json.dumps(out, indent=1))
        return 1 if out["differences"] or not out["members"] else 0
    elif cmd == "verify-import":
        cot = _opt(args, "--cotab")
        if not cot or len(args) != 1:
            print("usage: verify-import FIXDIR --cotab COTABDIR   (FIXDIR holds manifest.json, por/, cotab/)")
            return 2
        prog = CotabProgram(cot)
        out = verify_import(args[0], prog)
        print(json.dumps(out, indent=1))
        return 1 if out["differences"] else 0
    elif cmd == "verify-hil":
        cot = _opt(args, "--cotab")
        if not cot or len(args) != 1:
            print("usage: verify-hil FIXDIR --cotab COTABDIR   (FIXDIR holds run*/in, run*/out)")
            return 2
        out = verify_hil(args[0], CotabProgram(cot))
        print(json.dumps(out, indent=1))
        return 1 if out["differences"] or not out["members"] else 0
    elif cmd == "convert-hil":
        cot = _opt(args, "--cotab")
        order = _opt(args, "--order")
        residue = int(_opt(args, "--thief-residue", "7"))
        rid = int(_opt(args, "--random-id", "0"), 0)
        fix = "--fix-strength" in args
        fixed = "--fixed" in args
        args = [a for a in args if a not in ("--fix-strength", "--fixed")]
        if not cot or len(args) != 2:
            print("usage: convert-hil FILE.HIL OUTDIR --cotab COTABDIR [--order N] [--random-id N] [--fix-strength] "
                  "[--thief-residue N] [--fixed]")
            return 2
        prog = CotabProgram(cot)
        c, items, effects, path, notes = convert_hil(args[0], prog, fix, residue,
                                                     int(order) if order is not None else None, rid, not fixed)
        os.makedirs(args[1], exist_ok=True)
        stem = clean_file_name(pascal(c[0:16], 15))
        with open(os.path.join(args[1], stem + ".GUY"), "wb") as f:
            f.write(c)
        if items:
            with open(os.path.join(args[1], stem + ".SWG"), "wb") as f:
                f.write(b"".join(bytes(i) for i in items))
        if effects:
            with open(os.path.join(args[1], stem + ".FX"), "wb") as f:
                f.write(b"".join(bytes(e) for e in effects))
        out = {"format": FORMAT_TAG, "kind": "convert-hil", "input": args[0], "output": stem + ".GUY", "path": path,
               "items": len(items), "effects": len(effects), "notes": notes, "record": decode_creature(c, raw)}
    elif cmd == "convert-por":
        cot = _opt(args, "--cotab")
        order = _opt(args, "--order")
        residue = int(_opt(args, "--thief-residue", "7"))
        fix = "--fix-strength" in args
        args = [a for a in args if a != "--fix-strength"]
        if not cot or len(args) != 2:
            print("usage: convert-por PORCHAR OUTDIR --cotab COTABDIR [--order N] [--fix-strength] "
                  "[--thief-residue N]")
            return 2
        prog = CotabProgram(cot)
        c, effects, notes, items = convert_por(args[0], prog, fix, residue, int(order) if order is not None else None)
        os.makedirs(args[1], exist_ok=True)
        stem = clean_file_name(pascal(c[0:16], 15))
        with open(os.path.join(args[1], stem + ".GUY"), "wb") as f:
            f.write(c)
        if effects:
            with open(os.path.join(args[1], stem + ".FX"), "wb") as f:
                f.write(b"".join(bytes(e) for e in effects))
        if items:
            with open(os.path.join(args[1], stem + ".SWG"), "wb") as f:
                f.write(b"".join(bytes(x) for x in items))
        out = {"format": FORMAT_TAG, "kind": "convert-por", "input": args[0], "output": stem + ".GUY",
               "effects": len(effects), "notes": notes, "record": decode_creature(c, raw)}
    else:
        print(__doc__)
        return 2
    print(json.dumps(out, indent=1) if as_json else json.dumps(out))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
