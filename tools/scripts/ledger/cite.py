import os as _os
_ROOT = _os.path.dirname(_os.path.dirname(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))) + '/'
_WORK = _os.environ.get('LEDGER_WORK', '/tmp/goldbox-ledger').rstrip('/') + '/'
_GAME = _os.environ.get('GOLDBOX_POR_DIR', '').rstrip('/') + '/'

"""Collect program-address citations from docs/*.md, docs/re/*.md and src/**/*.cs (comments); map them to routines.

Rules:
- "START 0xN" / "START.EXE 0xN" (and numbers joined to it by , / – and or then → ..) = START linear address.
- "SSSS:OOOO" with SSSS a START code segment = START seg*16+off; with SSSS an overlay stub = GAME.OVR via the stub.
- Other 0xNNNN (4-5 digits, or 3 digits >= 0xC00) = GAME.OVR file offset.
- Skipped: after '+', '$', 'DS:', 'hunk N', 'stub', 'Amiga'.
- A citation counts for a routine when the number is one of the routine's decoded instruction addresses.
"""
import json, re, os, glob, collections, struct, sys
sys.path.insert(0, _ROOT + 'tools/scripts')
import por_emu
ROOT = _ROOT
G = _GAME
S, cs0, ip0 = por_emu.load_image(open(G + 'START.EXE', 'rb').read())
d = json.load(open(_WORK + 'cg.json'))
R = d['routines']
DLIN = d['dseg'] * 16
SEGS = set(d['segs'])
stubs = {}
for p in range(len(S) // 16):
    o = p * 16
    if S[o:o + 4] == b'\xcd\x3f\x00\x00':
        stubs[p] = struct.unpack_from('<I', S, o + 4)[0]
HEX = re.compile(r'0x([0-9A-Fa-f]{3,5})\b')
SEGOFF = re.compile(r'(?<![0-9A-Fa-fx+$])(?:0x)?([0-9A-Fa-f]{2,4}):(?:0x)?([0-9A-Fa-f]{2,4})\b')
SEP = r'(?:\s*(?:[,/;]|–|-|\(|\)|\band\b|\bor\b|\bthen\b|→|\.\.|\s)\s*)*'
RANGE = re.compile(r'0x([0-9A-Fa-f]{4,5})\s*(?:–|\.\.)\s*(?:0x)?([0-9A-Fa-f]{4,5})\b')
START_RUN = re.compile(r'START(?:\.EXE)?(?:\s+image)?\s+((?:0x[0-9A-Fa-f]{3,5}\b' + SEP + r')+)')

insn = {'S': {}, 'O': {}}
entries = {'S': set(), 'O': set()}
for r in R:
    entries[r['space']].add(r['addr'])
RI = json.load(open(_WORK + 'insns.json'))
for k, lst in RI.items():
    sp, a = k.split(':')
    a = int(a, 16)
    io = insn[sp]
    for x in lst:
        if x not in io or abs(io[x] - x) > abs(a - x) and a <= x:
            io[x] = a


def owner(space, a):
    if a in entries[space]:
        return a
    return insn[space].get(a)


def segoff(seg, off):
    if seg in stubs:
        lin = seg * 16 + off
        if S[lin:lin + 2] == b'\xcd\x3f':
            return 'O', stubs[seg] + struct.unpack_from('<H', S, lin + 2)[0]
        return None
    if seg in SEGS:
        return 'S', seg * 16 + off
    return None


cites = collections.defaultdict(lambda: {'docs': collections.Counter(), 'src': collections.Counter(),
                                         'entry_docs': collections.Counter(), 'entry_src': collections.Counter(),
                                         'q_lines': 0, 'seen_lines': 0, 'lines': [], 'elines': []})
files = [(f, 'docs') for f in glob.glob(ROOT + 'docs/re/*.md')] + [(f, 'docs') for f in glob.glob(ROOT + 'docs/*.md')]
files += [(f, 'src') for f in glob.glob(ROOT + 'src/**/*.cs', recursive=True)]
raw = collections.Counter()
s_as_o = collections.Counter()


def add(sp, a, kind, rel, ln, line):
    o = owner(sp, a)
    if o is None:
        return
    raw[(sp, a)] += 1
    c = cites[(sp, o)]
    c[kind][rel] += 1
    if a == o:
        c['entry_' + kind][rel] += 1
        if len(c['elines']) < 40:
            c['elines'].append('%s:%d' % (rel, ln))
        if kind == 'docs':
            if '[?]' in line:
                c['q_lines'] += 1
            if re.search(r'DOSBox|FS-UAE|\bseen\b', line):
                c['seen_lines'] += 1
    if len(c['lines']) < 40:
        c['lines'].append('%s:%d' % (rel, ln))


start_named = collections.defaultdict(set)
start_named_all = set()
for f, kind in files:
    rel = os.path.relpath(f, ROOT)
    for line in open(f, encoding='utf-8', errors='replace'):
        for m in START_RUN.finditer(line):
            for h in HEX.finditer(m.group(1)):
                start_named[rel].add(int(h.group(1), 16))
                start_named_all.add(int(h.group(1), 16))
for f, kind in files:
    rel = os.path.relpath(f, ROOT)
    if '/survey-' in rel or rel.endswith('prior-art.md') or rel.endswith('routine-ledger.md'):
        continue
    if '/cotab-' in rel:
        continue  # Curse specs (s74 on): their GAME.OVR offsets are Curse's, not PoR's
    if re.search(r'/s\d+-lane-[A-Z]\.md$', rel):
        continue  # session lane notes (s52 on): a record of the reads, not a spec; their rows reach the ledger through overrides.py
    last_start = -99
    for ln, line in enumerate(open(f, encoding='utf-8', errors='replace'), 1):
        if 'START' in line:
            last_start = ln
        if kind == 'src':
            i = line.find('//')
            if i < 0:
                continue
            line = line[i:]
        taken = set()
        for m in SEGOFF.finditer(line):
            pre = line[max(0, m.start() - 12):m.start()]
            if re.search(r'(hunk \d+ |stub |Amiga )$', pre):
                continue
            t = segoff(int(m.group(1), 16), int(m.group(2), 16))
            if t:
                add(t[0], t[1], kind, rel, ln, line)
                taken.update(range(m.start(), m.end()))
        if '0x' not in line:
            continue
        for m in RANGE.finditer(line):
            pre = line[max(0, m.start() - 12):m.start()]
            if pre.endswith('+') or re.search(r'(stub|Amiga|hunk \d+)\s*$', pre):
                continue
            a, b = int(m.group(1), 16), int(m.group(2), 16)
            if not (0 < b - a < 0x2000):
                continue
            sp = 'S' if re.search(r'START(\.EXE)?\s*$', pre) else 'O'
            for e in sorted(entries[sp]):
                if a < e <= b:
                    c = cites[(sp, e)]
                    c[kind][rel] += 1
                    c['entry_' + kind][rel] += 1
                    if len(c['elines']) < 40:
                        c['elines'].append('%s:%d' % (rel, ln))
        starts = set()
        for m in START_RUN.finditer(line):
            for h in HEX.finditer(m.group(1)):
                starts.add(m.start(1) + h.start())
        for h in HEX.finditer(line):
            if h.start() in taken:
                continue
            pre = line[max(0, h.start() - 12):h.start()]
            if pre.endswith('+') or pre.endswith('$') or pre.endswith('DS:'):
                continue
            if re.search(r'(stub|Amiga|hunk \d+)\s*$', pre):
                continue
            a = int(h.group(1), 16)
            if h.start() in starts:
                if a < DLIN and owner('S', a) is not None:
                    add('S', a, kind, rel, ln, line)
                    continue
                # a GAME.OVR number chained after a START one (e.g. "START 0x1713, 0xA4F2"): no START routine holds it
            if len(h.group(1)) < 4 and a < 0xC00 and a not in entries['O']:
                continue
            if a in entries['S'] and a not in entries['O']:
                if 'START' in line or a in start_named_all or ln - last_start <= 15:
                    add('S', a, kind, rel, ln, line)
                    continue
                s_as_o[(a, rel)] += 1
            add('O', a, kind, rel, ln, line)

# oracle-run routines (e.call targets in tools/scripts/por_*_oracle.py; trapped ones are stubbed and not counted)
ORACLE_O = {0x143F3: 'ai', 0x148BE: 'ai', 0xAEAB: 'ai', 0x22AC4: 'ai', 0x22827: 'ai', 0x228D7: 'ai',
            0x19EEB: 'chargen', 0xCDE1: 'combat', 0xD785: 'combat', 0xCE75: 'combat', 0xDFC6: 'combat',
            0x30ADA: 'combat', 0x313F3: 'combat', 0x300CD: 'combat', 0x3045B: 'combat', 0x14E38: 'combat',
            0x1D1AC: 'icon', 0x2AA87: 'level', 0x1BA1E: 'modify', 0x1D932: 'modify', 0x1DA0B: 'modify',
            0x29C5B: 'restore', 0x11DFD: 'spell', 0x2A42B: 'spell', 0x2AEEA: 'spell', 0x2AF10: 'spell',
            0x250D5: 'trade', 0x2276E: 'trade', 0x6F0D: 'trade', 0x1C32D: 'train',
            0x23819: 'venue', 0x4864: 'venue', 0x22F8C: 'venue',
            # s49 oracles: por_round_oracle.py, por_handler_oracle.py, por_spellcast_oracle.py, por_cast_oracle.py
            0x127FB: 'round', 0x9938: 'round', 0x12F0D: 'round', 0x2B9D1: 'round',
            0x2BC4D: 'handler', 0x27C38: 'spellcast', 0x275B4: 'spellcast', 0x14C0F: 'cast', 0x24331: 'cast',
            # s51: por_altx_oracle.py
            0x1638E: 'altx',
            # s51: por_items_oracle.py
            0x21F32: 'items',
            # s52: por_venue_oracle.py (combat-format.md "After combat"; loot take, award, the loot menu, the temple entries through a variable)
            0x62B6: 'venue', 0x58D3: 'venue', 0x644B: 'venue',
            0x47C0: 'venue', 0x4978: 'venue', 0x4A87: 'venue', 0x4CC8: 'venue', 0x4DB1: 'venue', 0x4E9F: 'venue',
            # s52: por_trade_oracle.py (shop-format.md; treasure, money, coin take, appraise)
            0x25C99: 'trade', 0x25191: 'trade', 0x252C3: 'trade', 0x25711: 'trade', 0x24E8C: 'trade', 0x2663B: 'trade',
            # s52: callees run untrapped inside those (no closure entry for these
            # oracle methods, whose traps differ from the s49 'venue' / 'trade' sets)
            0x6184: 'venue', 0x6092: 'venue', 0x25C07: 'venue', 0x25C5B: 'trade', 0x25269: 'trade',
            # s52: por_spell_oracle.py, por_round_oracle.py, por_handler_oracle.py (spells-effects.md, combat-map.md)
            0x27F67: 'spell', 0x13965: 'spell', 0x13B4C: 'spell', 0x2BF2B: 'spell',
            0x15074: 'round', 0x15103: 'round', 0x130AD: 'round', 0x13465: 'round', 0x317E1: 'handler',
            0x2BDF0: 'round',  # run untrapped inside the flee 0x13465
            # s52: por_clock_oracle.py (and its untrapped callees; camp.md "Rest"), por_ai_oracle.py sections (combat-ai.md)
            0x241A1: 'clock', 0x2416F: 'clock', 0x24246: 'clock', 0x244ED: 'clock', 0x24A66: 'clock',
            0x23DCC: 'clock', 0x240BE: 'clock', 0x2463D: 'clock', 0x246F1: 'clock', 0x247B3: 'clock', 0x248D6: 'clock',
            0x2497E: 'clock',
            0xBE4D: 'ai', 0xB235: 'ai', 0xBC97: 'ai', 0xBB0F: 'ai', 0xAFA4: 'ai', 0xB105: 'ai',
            # s52: por_door_oracle.py, por_camp_oracle.py (geo-format.md, camp.md)
            0x1695F: 'door', 0x16BAA: 'door', 0x16D13: 'door', 0x16901: 'door', 0x16CB9: 'door',
            0x17831: 'camp', 0x1798A: 'camp', 0x179CD: 'camp', 0x17A45: 'camp', 0x17A8D: 'camp', 0x17B9D: 'camp',
            0x18055: 'camp', 0x18CDA: 'camp', 0x18E32: 'camp', 0x1813B: 'camp', 0x1838C: 'camp',
            # s52: por_list_oracle.py (combat-menu.md, the list routine 0x2D669)
            0x2D594: 'list', 0x2D3D2: 'list', 0x2D502: 'list',
            # s63: por_coinrow_oracle.py
            0x2581C: 'coinrow',
            # s60, credited s64 (shop-format.md "The list window"): por_listwin_oracle.py runs 0x2D669 whole (menu 0x2CC8C and entry 0x2C8CF
            # trapped); ListWindowProgramTests compares the rows, highlights and blanks its helpers draw
            0x2D669: 'listwin', 0x2D073: 'listwin', 0x2CFE0: 'listwin', 0x2D2D7: 'listwin', 0x2D1F2: 'listwin',
            0x2D1A6: 'listwin', 0x2D238: 'listwin', 0x2C936: 'listwin',
            # s64 (view3d.md "Wall sets"): por_picture_oracle.py (PictureLoadProgramTests: walls, tiles, fatal cases)
            0x32270: 'picture', 0x2F6FF: 'picture',
            # s64 (ecl-format.md, view3d.md): por_explore_oracle.py (ExploreProgramTests), por_ecl_oracle.py (EclLoopProgramTests),
            # por_arealoop_oracle.py (AreaLoopProgramTests), por_recovery_oracle.py (RecoveryProgramTests),
            # por_monster_oracle.py (MonsterLoadProgramTests); traps in the oracles' sources
            0x16D58: 'explore', 0x16E06: 'explore', 0x166CB: 'explore', 0x16EE3: 'explore',
            0x3C73: 'ecl', 0x211D: 'ecl', 0x3EB7: 'ecl',
            0x403E: 'arealoop', 0x3EFA: 'arealoop', 0x3B19: 'arealoop', 0x17054: 'arealoop', 0x17438: 'arealoop',
            0x20D50: 'recovery', 0x1EEAA: 'monster', 0x1F248: 'monster', 0x2F9BE: 'monster',
            # s64 (start-menu.md §1a, view3d.md "Font"): por_intro_oracle.py (IntroProgramTests), por_message_oracle.py (MessageProgramTests; 0x2A332's
            # fight branch run, its camp branch read)
            0x6FB: 'intro', 0x2DA: 'intro', 0xD4: 'intro', 0x2A332: 'message',
            # s64 (start-menu.md, camp.md): por_partymenu_oracle.py (PartyMenuProgramTests), por_campmenu_oracle.py (CampMenuProgramTests,
            # ViewMenuProgramTests); traps in the oracles' sources
            0x19AE0: 'partymenu', 0x1F42C: 'partymenu', 0x1B8B6: 'partymenu', 0x1CD66: 'partymenu', 0x1C9EC: 'partymenu',
            0x196A0: 'campmenu', 0x18C22: 'campmenu', 0x1948A: 'campmenu', 0x18FB1: 'campmenu', 0x192C8: 'campmenu',
            0x19116: 'campmenu', 0x21AED: 'campmenu',
            # s64 (ecl-format.md "LOADMON", geo-format.md, start-menu.md): por_iconload_oracle.py (IconLoadProgramTests), por_overlandframe_oracle.py
            # (OverlandFrameProgramTests), por_startup_oracle.py (StartupProgramTests)
            0x31C34: 'iconload', 0x2E03F: 'overlandframe', 0xE600: 'startup',
            # s64 (por-art-formats.md "DOS drawing primitives"): por_draw_oracle.py, por_iconbuild_oracle.py (IconBuildProgramTests; 0x1E315 inside 0x1E468),
            # por_viewpic_oracle.py, por_overland_draw_oracle.py, por_endgame_anim_oracle.py
            0x3083F: 'draw', 0x1E468: 'iconbuild', 0x1E315: 'iconbuild', 0x1CF3D: 'iconbuild', 0x1CE5E: 'iconbuild',
            0x2E0CE: 'viewpic', 0x2E7D6: 'viewpic', 0x2DE38: 'overland_draw', 0x206A3: 'endgame_anim',
            # s64 (save-format.md, training.md "End game"): por_save_oracle.py over por_dosfs.py (SaveProgramTests), por_endgame_oracle.py
            0x1E684: 'save', 0x1EAD2: 'save', 0x1FD3E: 'save', 0x1F5E8: 'save', 0x1DFF6: 'save', 0x1E19E: 'save',
            0x20941: 'endgame',
            # s64 (combat-menu.md, combat-format.md, shop-format.md): por_fight_oracle.py (FightProgramTests), por_spell_oracle.py turn cases (0xADC3),
            # por_handler_oracle.py call cases (73 / 74), por_after_oracle.py (AfterCombatProgramTests),
            # por_shop_oracle.py (ShopProgramTests); traps in the oracles' sources
            0x9881: 'fight', 0x99FD: 'fight', 0xA087: 'fight', 0xA806: 'fight', 0xAA32: 'fight', 0x2BB39: 'fight',
            0x27AA9: 'fight', 0xA64C: 'fight', 0xA8FD: 'fight', 0x9B21: 'fight', 0x9E6D: 'fight', 0xADC3: 'spell',
            0x161CD: 'handler', 0x16281: 'handler',
            0x6AA5: 'after', 0x5A47: 'after', 0x557E: 'after', 0x672A: 'after', 0x6866: 'after',
            0x4636: 'shop', 0x7035: 'shop',
            # s64 (camp.md): por_money_oracle.py (MoneyProgramTests, MoneyTradeProgramTests), por_campdisplay_oracle.py
            # (CampRestProgramTests, CampDisplayProgramTests; 0x18668 inside 0x187ED), por_wallcache_oracle.py
            0x24F1D: 'money', 0x2568A: 'money', 0x234E1: 'money', 0x23190: 'money',
            0x17FAB: 'campdisplay', 0x243BC: 'campdisplay', 0x187ED: 'campdisplay', 0x18668: 'campdisplay',
            # s64 (combat-ai.md, combat-menu.md): por_aiturn_oracle.py (AiTurnProgramTests; 0xB6FC / 0xB3B2 inside 0xABCF, 0xD8B2 / 0xD815
            # inside 0xE402), por_summary_oracle.py (SummaryProgramTests), por_cointake_oracle.py (CoinTakeProgramTests)
            0xBB81: 'aiturn', 0xBF8A: 'aiturn', 0xABCF: 'aiturn', 0xB6FC: 'aiturn', 0xB3B2: 'aiturn', 0xA1E6: 'aiturn',
            0xA54C: 'aiturn', 0xE402: 'aiturn', 0xD8B2: 'aiturn', 0xD815: 'aiturn', 0x5E94: 'summary', 0x25974: 'cointake',
            # s64 (shop-format.md, camp.md "Cast"): por_venuemenu_oracle.py (VenueMenuProgramTests; 0x4F4E inside the temple loop)
            0x5280: 'venuemenu', 0x7212: 'venuemenu', 0x4F4E: 'venuemenu', 0x458A: 'venuemenu', 0x6D04: 'venuemenu',
            0x17CD2: 'venuemenu'}
ORACLE_S = {0x9E5C: 'sound', 0x9ECA: 'sound', 0xA222: 'sound', 0xA28E: 'sound', 0x2FD3: 'combat', 0x30FB: 'combat', 0x3AF7: 'level', 0x1758: 'trade',
            # s52: por_print_oracle.py, por_input_oracle.py (view3d.md "START screen, text and key helpers")
            0x77F8: 'print', 0x7A73: 'input', 0x7BF6: 'input',
            # s58, credited s64: por_recolour_oracle.py runs START 0x464:0x1E5C; OverlandRecoveryTests compares the tiles
            0x649C: 'recolour',
            # s64 (sound.md §2.1): por_sound_oracle.py --commands (SoundCommandProgramTests: ports, ticks, gate, tune, timer)
            0x8BBC: 'soundcmd', 0x8C5B: 'soundcmd', 0x8C85: 'soundcmd', 0x8AE0: 'soundcmd', 0x8B4C: 'soundcmd',
            0x9E91: 'soundcmd', 0xA2FA: 'soundcmd',
            # s64 (view3d.md "Font"): por_textdraw_oracle.py (TextDrawProgramTests: EGA pixels, delays, clock, key poll),
            # por_print_oracle.py (0x7737 / 0x77A4 inside 0x77F8, glyph cells compared), por_message_oracle.py
            0x726F: 'textdraw', 0x76B6: 'textdraw', 0x767B: 'textdraw', 0x4047: 'textdraw', 0x7E63: 'textdraw',
            0x3F10: 'textdraw', 0x41F8: 'textdraw', 0x7C85: 'textdraw', 0x7DF8: 'textdraw', 0x2233: 'textdraw',
            0x7E4E: 'textdraw', 0x7CCF: 'textdraw', 0x8AB2: 'textdraw', 0x7737: 'print', 0x77A4: 'print',
            0x2B8B: 'message',
            # s64 (start-menu.md §1): por_main_oracle.py (MainProgramProgramTests: stage order), por_config_oracle.py
            # (ConfigProgramTests: the sound letter; video E only, the installer byte unread by the engine)
            0x0006: 'main', 0x4354: 'config',
            # s64: Guard runs untrapped inside 0xBB0F (AiUnitProgramTests.Finish_matches_0xBB0F) and 0xA64C
            0x3226: 'ai',
            # s64 (por-art-formats.md "DOS drawing primitives"): por_draw_oracle.py (DrawProgramTests: EGA pixels; 0x5AC4 runs inside 0x5C07)
            0x6C72: 'draw', 0x53B1: 'draw', 0x5C07: 'draw', 0x5AC4: 'draw', 0x4F14: 'draw', 0x5F91: 'draw',
            0x6192: 'draw', 0x704D: 'draw',
            # s64 (por-art-formats.md "DOS drawing primitives"): por_picture_oracle.py (PictureLoadProgramTests: header, planes and mask vs DaxPicture)
            0x4751: 'picture', 0x48E5: 'picture', 0x4640: 'picture', 0x6ACE: 'picture'}
disp = json.load(open(_WORK + 'disp.json'))
for sid in range(1, 68):  # s52: every spell id 1..67 (por_spell_oracle.py; spells-effects.md "Checked under emulation")
    ORACLE_O[int(disp['spells'][str(sid)][2:], 16)] = 'spell'
for hid in [81, 82, 83, 85, 86]:
    ORACLE_O[int(disp['handlers'][str(hid)][2:], 16)] = 'spell'
for hid in [40, 84, 88, 90, 97,  # por_handler_oracle.py (90 / 97 inside the saving throw 0x2BC4D)
            # s52: the 'call' cases (HandlerCallProgramTests; spells-effects.md "Every handler under emulation")
            1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12, 14, 15, 17, 18, 20, 21, 22, 23, 25, 26, 28, 29, 30, 31, 32, 33, 34,
            35, 36, 37, 38, 39, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 56, 57, 58, 59, 61, 62, 64, 65,
            66, 67, 68, 69, 70, 71, 72, 75, 76, 77, 78, 79, 80, 87, 89, 91, 93, 94, 95, 96, 98, 99, 100, 101, 102,
            103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118, 119, 120, 121, 122, 123,
            124, 125, 126, 128, 129, 130, 131, 132, 133, 134, 135, 136, 137, 138, 139]:
    ORACLE_O.setdefault(int(disp['handlers'][str(hid)][2:], 16), 'handler')
# s52: the unit's helpers, run inside those handlers (not trapped)
for a in (0xEC5B, 0xEC7A, 0xECB3, 0xFC07, 0xFC78, 0x11570, 0x101A0, 0x10246, 0x2BCCD, 0x2BD18):
    ORACLE_O.setdefault(a, 'handler')
oracle = {}
for a, n in ORACLE_O.items():
    oracle['O:%x' % a] = n
for a, n in ORACLE_S.items():
    oracle['S:%x' % a] = n

out = {'%s:%x' % k: {kk: (dict(v) if isinstance(v, collections.Counter) else v) for kk, v in c.items()}
       for k, c in cites.items()}
json.dump({'cites': out, 'oracle': oracle, 'raw': {'S': sum(1 for k in raw if k[0] == 'S'), 'O': sum(1 for k in raw if k[0] == 'O')}},
          open(_WORK + 'cites.json', 'w'), indent=0)
print('distinct raw addrs S', sum(1 for k in raw if k[0] == 'S'), 'O', sum(1 for k in raw if k[0] == 'O'))
print('routines cited S', sum(1 for k in cites if k[0] == 'S'), 'O', sum(1 for k in cites if k[0] == 'O'))
print('routines entry-cited S', sum(1 for k, c in cites.items() if k[0] == 'S' and (c['entry_docs'] or c['entry_src'])),
      'O', sum(1 for k, c in cites.items() if k[0] == 'O' and (c['entry_docs'] or c['entry_src'])))
print('START entries cited as bare hex (counted as O):', len(s_as_o))
for (a, rel), n in sorted(s_as_o.items())[:60]:
    print('  %x %s %d' % (a, rel, n))
for k in oracle:
    sp, a = k.split(':')
    if int(a, 16) not in entries[sp]:
        print('oracle addr not a routine entry', k)
