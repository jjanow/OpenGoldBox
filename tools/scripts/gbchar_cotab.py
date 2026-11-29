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

Specs: docs/re/cotab-character-format.md (record, files, saves), docs/re/cotab-por-import.md (the import).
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


def earlier_class_active(r):
    """tpov_00fe:13d1: a human's level in its first current class > level at change (0xE6). 0 for non-humans."""
    if _s8(r[0x74]) != 7:
        return 0
    lvl = 0
    for i in range(8):
        if _s8(r[0x109 + i]) > 0:
            lvl = _s8(r[0x109 + i])
            break
    return 1 if lvl > _s8(r[0xE6]) else 0


def recalc_stats_no_items(r):
    """tpov_00ed:0c20 with an empty item list (the import strips items)."""
    for i in range(0x151, 0x185):
        r[i] = 0
    r[0x14C] = 0
    r[0x185] = 0
    enc = 0
    for k in range(7):
        enc = (enc + u16(r, 0xFB + 2 * k)) & 0xFFFF
    for j in range(2):
        r[0x19E + j] = r[0x11E + j]
        r[0x1A0 + j] = r[0x120 + j]
        r[0x1A2 + j] = r[0x122 + j]
    r[0x186] = 0
    r[0x19A] = r[0x124]
    r[0x1A5] = r[0xE4]
    r[0x199] = r[0x73]
    acc0 = dex_ac(r[0x17])
    code = strength_code(r)
    if r[0x125]:
        r[0x199] = (r[0x199] + str_to_hit(code)) & 0xFF
        r[0x1A2] = (r[0x1A2] + str_damage(code)) & 0xFF
    # no weapon, no readied items: armour accumulators stay 0
    excess = enc - carry_allowance(code)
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
    struct.pack_into("<H", r, 0x187, enc)
    acc4 = max(0, r[0x19A])
    r[0x19A] = (acc0 + acc4) & 0xFF
    r[0x19B] = (acc4 - 2) & 0xFF
    fighter = _s8(r[0x10B])
    old_fighter = _s8(r[0x113])
    if (fighter < 1 and (old_fighter < 1 or not earlier_class_active(r))) or _s8(r[0x74]) < 1:
        r[0xDD] = 1
    else:
        r[0xDD] = (fighter + old_fighter * earlier_class_active(r)) & 0xFF


def recalc_class_stats(r, prog, thief_residue=7):
    """tpov_00fe:03c6 (no items)."""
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
    recalc_spell_slots(r, ds)
    recalc_saves(r, ds)
    if _s8(r[0x10F]) > 0:
        recalc_thief_skills(r, ds, thief_residue)
    r[0x12B] = 0
    for i in range(8):
        old = _s8(r[0x111 + i])
        if _s8(r[0x109 + i]) > 0 or (old > 0 and old < _s8(r[0xE5])):
            r[0x12B] = (r[0x12B] + ds.ds_byte(DS_CLASS_ITEM_MASK + i)) & 0xFF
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
            raise NotImplementedError("second thief-skill pass of a dual-class thief (its residue) not modelled")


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


def recalc_spell_slots(r, ds):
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
    # readied items with special 0x81 double the magic-user slots: none after the import


def recalc_saves(r, ds):
    """tpov_00fe:07fb (no items)."""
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
        if i == 0 and _s8(r[0x74]) in (1, 5):
            add = 1 if 4 <= con <= 6 else 2 if 7 <= con <= 10 else 3 if 11 <= con <= 13 else \
                4 if 14 <= con <= 17 else 5 if con == 18 else 0
            r[0xDF] = (r[0xDF] + add) & 0xFF
        if i == 0:
            add = 1 if con in (19, 20) else 2 if con in (21, 22) else 3 if con in (23, 24) else 4 if con == 25 else 0
            r[0xDF] = (r[0xDF] + add) & 0xFF


def recalc_thief_skills(r, ds, residue):
    """tpov_00fe:0aea (no items). `residue`: the never-set bonus local [bp-2]; on the import path it holds the
    saving-throw routine's last loop counter, 7 (DOSBox-X s74)."""
    eff = _s8(r[0x10F]) + _s8(r[0x117]) * earlier_class_active(r)
    race = _s8(r[0x74])
    for i in range(1, 9):
        base = ds.ds_byte(DS_THIEF_BASE + eff * 8 + i)
        radj = ds.ds_s8(DS_THIEF_RACE + race * 8 + i)
        if radj < 0 and base < abs(radj) + residue:
            r[0xE9 + i] = 0
        else:
            v = residue + base + radj
            if i < 6:
                v += ds.ds_s8(DS_THIEF_DEX + r[0x17] * 5 + i)
            r[0xE9 + i] = v & 0xFF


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
    if (stem + ".SWG") in listing:
        notes.append("%s.SWG exists: the program would load it as items (item recalculation not modelled)" % stem)
        raise NotImplementedError("items from a .SWG file are not modelled")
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
    recalc_stats_no_items(c)
    recalc_class_stats(c, prog, thief_residue)
    if order is not None:
        c[0x143] = order
    return c, effects, notes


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
    return {"counts": counts, "problems": problems}


def verify_import(fixdir, prog):
    """Replay a DOSBox-X import fixture: convert each PoR file and byte-compare with what CotAB saved (the stale
    pointer bytes skipped; effect records compared on bytes 0-4)."""
    man = json.loads(_read(os.path.join(fixdir, "manifest.json")))
    mask = stale_mask()
    diffs = []
    for pair in man["pairs"]:
        c, eff, _notes = convert_por(os.path.join(fixdir, "por", pair["por"]), prog, order=pair["order"])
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
    """Replay a Curse-mode load: each `CHRDATAn.SAV.in` without items, recalculated as LoadChar does (order n-1),
    against the program's `CHRDATDn.SAV` (pointer bytes skipped)."""
    mask = stale_mask()
    diffs, n = [], 0
    for k in range(1, 9):
        src = os.path.join(fixdir, "CHRDATA%d.SAV.in" % k)
        want = os.path.join(fixdir, "CHRDATD%d.SAV" % k)
        if not os.path.exists(src) or not os.path.exists(want) or os.path.exists(src[:-7] + ".SWG.in"):
            continue
        c = bytearray(_read(src))
        recalc_stats_no_items(c)
        recalc_class_stats(c, prog)
        c[0x143] = k - 1
        w = _read(want)
        n += 1
        diffs += [{"member": k, "offset": hex(i), "ours": c[i], "program": w[i]}
                  for i in range(CHAR_SIZE) if not mask[i] and c[i] != w[i]]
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
        c, effects, notes = convert_por(args[0], prog, fix, residue, int(order) if order is not None else None)
        os.makedirs(args[1], exist_ok=True)
        stem = clean_file_name(pascal(c[0:16], 15))
        with open(os.path.join(args[1], stem + ".GUY"), "wb") as f:
            f.write(c)
        if effects:
            with open(os.path.join(args[1], stem + ".FX"), "wb") as f:
                f.write(b"".join(bytes(e) for e in effects))
        out = {"format": FORMAT_TAG, "kind": "convert-por", "input": args[0], "output": stem + ".GUY",
               "effects": len(effects), "notes": notes, "record": decode_creature(c, raw)}
    else:
        print(__doc__)
        return 2
    print(json.dumps(out, indent=1) if as_json else json.dumps(out))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
