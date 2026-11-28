#!/usr/bin/env python3
"""The party menu (GAME.OVR 0x19AE0, also the training hall's PROGRAM 0) and its own entries run by the program itself
(por_emu.py, unicorn), for GoldBox.Client's PartyMenuProgramTests (docs/re/start-menu.md section 2).

Usage: python3 -I por_partymenu_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Characters are the game's own CHRDATA1-6.SAV records (por_items_oracle.py's set-up: GetMem from the arena, drawing
trapped) with names, NPC bytes and icon slots made up here, linked as the party list DS:5D96 (+0x104), DS:5D92 current.
Kinds:
- menu: 0x19AE0 whole on a scripted key list. The menu read 0x2CC8C is answered from the script (key in AL, the
  extended byte through its var pointer) and logs the eleven enabled bytes DS:0642 + 42·i it sees; when the script is
  out the run stops there. Every entry is trapped and logged with the state it sees: Create 0x19EEB, Drop 0x1B8B6,
  Modify 0x1BA1E, Train 0x1C32D, View 0x21AED, Add 0x1C9EC, Remove's character save 0x1E684, Load 0x1F5E8 (sets
  DS:49F3 to the script's value), Save 0x1FD3E (sets DS:557D to the script's value), the quit 0899:0000 (stops the
  run), the yes/no 0x2D9A0 (Exit's question, answered from the script), ParamStr START 0xC63C (J's word: the program's
  or another) and the message START 0x2233 (logged). Remove's list step 0x1CC10 and the member step 0x23819 run as
  they are (0x1CC10's effect release 0x31BBA trapped and logged).
- join: 0x1F42C(record) on a party of 0..8 with icon slots made up (0..7, duplicates, 8+, 0xFF); the level stats
  0x2AA87 trapped and logged. Out: the list order, current, every icon slot, the party size word [DS:49D6]+0x67C.
- drop: 0x1B8B6 with the two yes/no answers scripted; 0x1CC10 runs; out: the list, current, the messages (by kind).
Out: per case the start state, the log and the end state (tests/fixtures-private).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, SENT_SEG  # noqa: E402
import por_items_oracle as io  # noqa: E402
from unicorn.x86_const import UC_X86_REG_CS, UC_X86_REG_IP  # noqa: E402

MENU_LOOP = 0x19AE0
MENU_READ, MENU_END, YESNO = 0x2CC8C, 0x2CFCA, 0x2D9A0
CREATE, DROP, MODIFY, TRAIN, ADD, REMOVE_STEP = 0x19EEB, 0x1B8B6, 0x1BA1E, 0x1C32D, 0x1C9EC, 0x1CC10
VIEW, SAVE_CHAR, LOAD, SAVE, SELECT, JOIN = 0x21AED, 0x1E684, 0x1F5E8, 0x1FD3E, 0x23819, 0x1F42C
LEVEL_STATS, EFFECTS_FREE = 0x2AA87, 0x31BBA
QUIT, PARAMSTR, PARTY_LIST, MESSAGE = (0x899, 0x0), (0xAF8, 0x16BC), (0xBA, 0x767), (0xBA, 0x1693)
REC = io.REC
ENTRIES = 'CDMTVARLSBE'


def retf_o(oracle, off):
    for i in oracle.md.disasm(oracle.e.O[off:off + 0x3000], off):
        if i.mnemonic == 'retf':
            return int(i.op_str, 16) if i.op_str else 0
    raise ValueError(hex(off))


class PartyMenuOracle(io.ItemsOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        self.unit_cs = e.unit_linear(MENU_LOOP)[1]
        # J's word: the Pascal string at the menu unit's CS:0x143
        lin = self.unit_cs * 16 + 0x143
        self.word = e.rb(lin + 1, e.rb(lin, 1)[0])
        self.initial_enabled = [e.dsb(0x642 + 42 * i) for i in range(11)]

        def stop_here(em):
            em.uc.reg_write(UC_X86_REG_CS, SENT_SEG)
            em.uc.reg_write(UC_X86_REG_IP, 0)
            em.uc.emu_stop()

        self.stop_here = stop_here

        def menu_read(em):
            self.log.append({'menu': self.enabled(), 'state': self.state()})
            # The menu routine returns a letter only when it is a hotkey of its line (the capitals and digits,
            # shop-format.md "The menu routine") and an extended code only with the keypad flag; it waits on
            # through any other key, so such script keys are skipped here.
            line_lin = em.arg(16) * 16 + em.arg(14)
            line = em.rb(line_lin + 1, em.rb(line_lin, 1)[0])
            hot = {c for c in line if 0x30 <= c <= 0x39 or 0x41 <= c <= 0x5A}
            hot |= {0, 0x20}                      # Escape returns 0, space ' ', whatever the line holds
            if em.arg(8) & 0xFF or em.arg(10) & 0xFF:
                hot.add(13)                       # Enter only with [bp+0x0E] or [bp+0x10] set
            keypad = em.arg(6) & 0xFF
            while self.script and ((self.script[0][1] and not keypad) or
                                   (not self.script[0][1] and self.script[0][0] not in hot)):
                self.log.append({'ignored': self.script.pop(0)[0]})
            if not self.script:
                self.log.append({'end': True})
                stop_here(em)
                return
            key, ext = self.script.pop(0)
            self.log.append({'key': key, 'ext': ext, 'hot': ''.join(chr(c) for c in line if c in hot and c > 0x20)})
            em.wb(em.arg(2) * 16 + em.arg(0), bytes([ext]))
            em.pop_ret(self.r_menu, key)

        def sub(name, nbytes, effect=None):
            def f(em):
                entry = {'call': name, 'state': self.state()}
                if effect:
                    effect(em, entry)
                self.log.append(entry)
                em.pop_ret(nbytes)
            return f

        def load(em, entry):
            v = self.answers.pop(0) if self.answers else 0
            entry['set49F3'] = v
            em.set_dsb(0x49F3, v)

        def save(em, entry):
            v = self.answers.pop(0) if self.answers else 1
            entry['set557D'] = v
            em.set_dsb(0x557D, v)

        def yesno(em):
            a = self.answers.pop(0) if self.answers else 0
            a = 'Y' if a else 'N'
            self.log.append({'yesno': a, 'state': self.state()})
            em.pop_ret(self.r_yesno, ord(a))

        def quit_(em):
            self.log.append({'quit': True, 'state': self.state()})
            stop_here(em)

        def paramstr(em):
            # ParamStr(n): function result var (pushed first: seg, off at arg 4 / 2), n at arg 0
            w = self.word if self.answers.pop(0) else b'NOTHING'
            em.wb(em.arg(4) * 16 + em.arg(2), bytes([len(w)]) + w)
            em.pop_ret(2)

        def message(em):
            self.log.append({'message': True})
            em.pop_ret(4)

        def free(em):
            self.log.append({'freeEffects': self.index_of_member(self.ptr(em.ds(0x5D92)))})
            em.pop_ret(self.r_free)

        def level_stats(em):
            self.log.append({'levelStats': self.index_of_member((em.arg(2), em.arg(0)))})
            em.pop_ret(4)

        self.make_sub = sub
        self.r_menu = retf_o(self, MENU_READ)
        self.r_yesno = retf_o(self, YESNO)
        self.r_free = retf_o(self, EFFECTS_FREE)
        e.trap_ovr(MENU_READ, menu_read)
        e.trap_ovr(MENU_END, Emu.ret(retf_o(self, MENU_END)))
        e.traps[e.unit_linear(YESNO)[0]] = yesno
        for name, off, eff in (('create', CREATE, None), ('drop', DROP, None), ('modify', MODIFY, None),
                               ('train', TRAIN, None), ('view', VIEW, None), ('add', ADD, None),
                               ('saveChar', SAVE_CHAR, None), ('load', LOAD, load), ('save', SAVE, save)):
            e.trap_ovr(off, sub(name, retf_o(self, off), eff))
        self.sub_traps = {CREATE, DROP, ADD}
        e.trap_start(*QUIT, quit_)
        e.trap_start(*PARAMSTR, paramstr)
        e.trap_start(*PARTY_LIST, Emu.ret(self.retf(*PARTY_LIST)))
        e.traps[MESSAGE[0] * 16 + MESSAGE[1]] = message
        e.trap_ovr(EFFECTS_FREE, free)
        e.trap_ovr(LEVEL_STATS, level_stats)
        self.members = []

    def untrap(self, off):
        """Let a trapped entry run as it is (the kind under test)."""
        self.e.traps.pop(self.e.unit_linear(off)[0], None)

    # ---- state ----
    def ptr(self, lin):
        o, s = struct.unpack('<HH', self.e.rb(lin, 4))
        return (s, o)

    def index_of_member(self, p):
        if p == (0, 0):
            return None
        return self.members.index(p) if p in self.members else -1

    def chain_members(self):
        out = []
        p = self.ptr(self.e.ds(0x5D96))
        while p != (0, 0) and len(out) < 12:
            out.append(p)
            p = self.ptr(self.lin(p) + 0x104)
        return out

    def enabled(self):
        return [self.e.dsb(0x642 + 42 * i) for i in range(11)]

    def order(self):
        out = []
        p = self.ptr(self.e.ds(0x5D96))
        while p != (0, 0) and len(out) < 12:
            out.append(self.index_of_member(p))
            p = self.ptr(self.lin(p) + 0x104)
        return out

    def state(self):
        e = self.e
        return {'order': self.order(), 'current': self.index_of_member(self.ptr(e.ds(0x5D92))),
                'saved': e.dsb(0x557D), 'debug': e.dsb(0x470C), 'iface': e.dsb(0x49F3), 'loaded': e.dsb(0x49F8)}

    # ---- set-up ----
    def member(self, rnd, k):
        b = self.record(rnd)
        name = rnd.choice(['ALDO', 'BREN', 'CORA', 'DAX', 'ALDO']).encode()
        b[0] = len(name)
        b[1:16] = name.ljust(15, b'\0')
        b[0x84] = rnd.choice([0, 0, 0, 0x80, 0x81])
        b[0xAB] = rnd.choice([0, 1, 2])
        b[0xBF] = rnd.choice([0, 1, 2, 3, 4, 5, 6, 7, 7, 8, 9, 0xFF])
        return b

    def build_party(self, rnd, n, current):
        e = self.e
        self.members = []
        recs = []
        for k in range(n):
            rec = self.member(rnd, k)
            p, _ = self.place(rec, [])
            self.members.append(p)
            recs.append(rec.hex())
        for i, p in enumerate(self.members):
            e.wb(self.lin(p) + 0x104, io.ptr_bytes(self.members[i + 1] if i + 1 < n else None))
        e.set_dsptr(0x5D96, self.members[0] if n else (0, 0))
        e.set_dsptr(0x5D92, self.members[current] if current is not None else (0, 0))
        return recs

    def fresh(self, rnd):
        e = self.e
        e.reset_heap()
        self.log = []
        vm = e.alloc(0x800)
        e.set_dsptr(0x49D6, vm)
        self.vm = vm
        e.set_dsptr(0x49D2, vm)
        # start-up's values: DS:557D 0 (0xEA1A); the enabled bytes as the program file holds them
        e.set_dsb(0x557D, 0)
        for off in (0x470C, 0x49F3, 0x49F8):
            e.set_dsb(off, rnd.choice([0, 0, 1]))
        for i in range(11):
            e.set_dsb(0x642 + 42 * i, self.initial_enabled[i])

    # ---- kinds ----
    def menu_case(self, rnd, pool=None):
        e = self.e
        self.fresh(rnd)
        n = rnd.choice([0, 0, 1, 2, 3, 4, 6, 8])
        cur = None if n == 0 else rnd.randrange(n)
        recs = self.build_party(rnd, n, cur)
        mask = rnd.choice([0, 0, 0, 5, 116])
        e.wb(self.lin(self.vm) + 0x550, struct.pack('<H', mask))
        keys = []
        for _ in range(rnd.randint(1, 10)):
            r = rnd.random()
            if pool:
                keys.append((ord(rnd.choice(pool)), 0))
            elif r < 0.7:
                keys.append((rnd.choice([ord(c) for c in ENTRIES + 'J' + 'XQ'] + [0, 0x20, 13]), 0))
            elif r < 0.85:
                keys.append((rnd.choice([0x47, 0x4F]), 1))
            else:
                keys.append((rnd.choice([0x48, 0x50, 0x3B, ord('C'), ord('E')]), 1))
        self.script = list(keys)
        self.answers = [rnd.choice([0, 1, 1]) for _ in range(40)]
        answers = list(self.answers)
        start = self.state()
        e.call(MENU_LOOP)
        if not any('end' in x or 'quit' in x for x in self.log):
            self.log.append({'returned': True, 'state': self.state()})
        return {'kind': 'menu', 'initialEnabled': self.initial_enabled, 'members': recs, 'mask': mask, 'keys': keys, 'answers': answers, 'start': start,
                'log': self.log, 'end': self.state()}

    def join_case(self, rnd):
        e = self.e
        self.fresh(rnd)
        n = rnd.choice([0, 1, 2, 3, 5, 7, 8])
        recs = self.build_party(rnd, n, rnd.randrange(n) if n else None)
        size = rnd.choice([0, n, n, 3])
        e.wb(self.lin(self.vm) + 0x67C, struct.pack('<H', size))
        rec = self.member(rnd, n)
        p, _ = self.place(rec, [])
        self.members.append(p)
        e.call(JOIN, list(p))
        slots = [e.rb(self.lin(m) + 0xBF, 1)[0] for m in self.members]
        return {'kind': 'join', 'members': recs, 'record': rec.hex(), 'size': size, 'log': self.log,
                'end': self.state(), 'slots': slots,
                'sizeAfter': struct.unpack('<H', e.rb(self.lin(self.vm) + 0x67C, 2))[0]}

    def drop_case(self, rnd):
        e = self.e
        self.fresh(rnd)
        n = rnd.choice([0, 1, 2, 3, 6])
        cur = None if n == 0 or rnd.random() < 0.05 else rnd.randrange(n)
        recs = self.build_party(rnd, n, cur)
        for m in self.members:
            e.wb(self.lin(m) + 0x10D, bytes([rnd.choice([0, 1, 1])]))
        self.answers = [rnd.choice([0, 1, 1]) for _ in range(2)]
        answers = list(self.answers)
        size = n
        e.wb(self.lin(self.vm) + 0x67C, struct.pack('<H', size))
        start = self.state()
        inplay = [e.rb(self.lin(m) + 0x10D, 1)[0] for m in self.members]
        e.call(DROP)
        return {'kind': 'drop', 'members': recs, 'inPlay': inplay, 'answers': answers, 'start': start,
                'log': self.log, 'end': self.state(),
                'sizeAfter': struct.unpack('<H', e.rb(self.lin(self.vm) + 0x67C, 2))[0]}


NAMES = ['ALDO', 'BREN', 'CORA', 'DAX', 'EMBER', 'FINN', 'GORM', 'HILDA', 'IVO']


def add_setup(o):
    """Add 0x1C9EC whole, with its file and list routines trapped: LoadCharlist 0x1DFF6 hands over a list of name nodes
    made here (a party member's name marked '*'), the list routine 0x2D669 answers a scripted key and node, LoadChar
    0x1EAD2 writes the node's generated record into the record Add allocated, 0x1E468 (after the join) and SaveCharlist
    0x1E19E / the list release 0x2DAC2 are logged. The join 0x1F42C runs (its level stats trapped, logged)."""
    e = o.e
    o.e.traps.pop(e.unit_linear(ADD)[0], None)
    r_list = retf_o(o, 0x2D669)

    def entries(em):
        lin = em.arg(2) * 16 + em.arg(0)
        em.wb(lin, io.ptr_bytes(o.nodes[0] if o.nodes else None))
        o.log.append({'entries': len(o.nodes)})
        em.pop_ret(4)

    def listing(em):
        if not o.script:
            o.log.append({'end': True})
            o.stop_here(em)
            return
        key, row = o.script.pop(0)
        node = o.nodes[row]
        vlin = em.arg(2) * 16 + em.arg(0)   # the node var, pushed last
        em.wb(vlin, io.ptr_bytes(node))
        name = em.rb(o.lin(node) + 1, em.rb(o.lin(node), 1)[0]).decode('latin-1')
        o.log.append({'list': key, 'row': row, 'name': name})
        em.pop_ret(r_list, key)

    def load(em):
        node = (em.arg(10), em.arg(8))   # LoadChar(node, var rec, 0, 1): the node pushed first
        row = o.nodes.index(node)
        dst = (em.arg(6), em.arg(4))
        em.wb(o.lin(dst), o.roster[row])
        o.log.append({'load': row})
        em.pop_ret(o.r_load)

    o.r_load = retf_o(o, 0x1EAD2)
    e.trap_ovr(0x1DFF6, entries)
    e.traps[e.unit_linear(0x2D669)[0]] = listing
    e.trap_ovr(0x1EAD2, load)
    for name, off in (('after', 0x1E468), ('writeEntries', 0x1E19E), ('freeList', 0x2DAC2)):
        e.trap_ovr(off, o.make_sub(name, retf_o(o, off)))


def add_case(o, rnd):
    e = o.e
    o.fresh(rnd)
    n = rnd.choice([0, 0, 1, 2, 4, 5, 6, 7])
    recs = o.build_party(rnd, n, rnd.randrange(n) if n else None)
    e.wb(o.lin(o.vm) + 0x67C, struct.pack('<H', n))
    names = rnd.sample(NAMES, rnd.randint(1, 8))
    party_names = {e.rb(o.lin(m) + 1, e.rb(o.lin(m), 1)[0]).decode('latin-1') for m in o.members}
    o.nodes, o.roster = [], []
    for nm in names:
        node = e.alloc(0x30)
        s = ('* ' + nm if nm in party_names else nm).encode()
        e.wb(o.lin(node), bytes([len(s)]) + s)
        o.nodes.append(node)
        b = o.member(rnd, 0)
        b[0] = len(nm)
        b[1:16] = nm.encode().ljust(15, b'\0')
        b[0xC8:0xCC] = bytes(4)
        b[0x104:0x108] = bytes(4)
        o.roster.append(bytes(b))
    keys = [(rnd.choice([ord('A'), ord('A'), 13]), rnd.randrange(len(names))) for _ in range(rnd.randint(1, 9))]
    if rnd.random() < 0.7:
        keys.append((rnd.choice([ord('E'), 0]), 0))
    o.script = list(keys)
    o.answers = []
    e.call(ADD)
    if not any('end' in x for x in o.log):
        o.log.append({'returned': True})
    return {'kind': 'add', 'members': recs, 'names': names, 'roster': [r.hex() for r in o.roster], 'keys': keys,
            'log': o.log, 'end': o.state(), 'size': struct.unpack('<H', e.rb(o.lin(o.vm) + 0x67C, 2))[0],
            'order': [e.rb(o.lin(p) + 1, e.rb(o.lin(p), 1)[0]).decode('latin-1') for p in o.chain_members()]}


def portrait_case(o, rnd):
    """0x1CD66 (creation's portrait pick) on DS:5D92: head 0xBB / body 0xBC made up (edge values too), keys scripted
    (H, B, K, others); the portrait draw 0x2E5C7 trapped."""
    e = o.e
    o.fresh(rnd)
    recs = o.build_party(rnd, 1, 0)
    p = o.members[0]
    head, body = rnd.choice([0, 1, 5, 13, 14, 15, 200]), rnd.choice([0, 1, 5, 11, 12, 13, 255])
    e.wb(o.lin(p) + 0xBB, bytes([head, body]))
    keys = [(ord(rnd.choice('HHHBBBXE')), 0) for _ in range(rnd.randint(0, 20))] + [(ord('K'), 0)]
    o.script = list(keys)
    o.answers = []
    e.call(0x1CD66)
    return {'kind': 'portrait', 'head': head, 'body': body, 'keys': keys, 'log': o.log,
            'after': list(e.rb(o.lin(p) + 0xBB, 2))}


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = PartyMenuOracle(argv[1])
    rnd = random.Random(64016)
    o.rnd = rnd
    cases = [o.menu_case(rnd) for _ in range(500)]
    # the training hall's reachable keys (with a party): the hooked entries, Save, Exit, other letters
    cases += [o.menu_case(rnd, 'CDMVASSEEEXQ') for _ in range(200)]
    # a save, then a hidden entry's letter (Load with a party), space or Escape, then Exit: DS:557D cleared or not
    cases += [o.menu_case(rnd, 'SSLE \x00E') for _ in range(200)]
    cases += [o.join_case(rnd) for _ in range(300)]
    o.untrap(DROP)
    cases += [o.drop_case(rnd) for _ in range(200)]
    o.e.trap_ovr(0x2E5C7, Emu.ret(retf_o(o, 0x2E5C7)))
    cases += [portrait_case(o, rnd) for _ in range(300)]
    add_setup(o)
    cases += [add_case(o, rnd) for _ in range(400)]
    data = {'source': 'GAME.OVR / START.EXE v1.3 run under unicorn (tools/scripts/por_partymenu_oracle.py)',
            'cases': cases}
    with open(argv[2], 'w') as f:
        json.dump(data, f, indent=0)
    for k in ('menu', 'join', 'drop'):
        cs = [c for c in cases if c['kind'] == k]
        calls = {}
        for c in cs:
            for x in c['log']:
                for t in ('call', 'quit', 'yesno', 'message', 'freeEffects', 'levelStats', 'end'):
                    if t in x:
                        nm = x['call'] if t == 'call' else t
                        calls[nm] = calls.get(nm, 0) + 1
        print(k, len(cs), sorted(calls.items()))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
