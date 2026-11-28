#!/usr/bin/env python3
"""View's money routines run by the program itself (por_emu.py, unicorn) on generated characters and scripted keys,
for GoldBox.Core's MoneyProgramTests and GoldBox.Client's MoneyTradeProgramTests (docs/re/camp.md "Trade",
start-menu.md "4. Add, Remove, Drop, View", combat-menu.md "View / Use").

Usage: python3 -I por_money_oracle.py GAMEDIR OUT.json        (GAMEDIR: the PoR v1.3 files; needs unicorn 2.x)

Kinds (fixed seed):
- input: the amount input 0x24F1D(max, prompt, colour) whole, the key read START 0x89E9 answered from the case's keys
  (digits, Backspace, other bytes, then Return or Escape). Logged: every START 0x76B6 (column, row, colour, text) and
  START 0x767B (column, row, colour, count) call, the keys read before each, and the value returned.
- dropCoins: 0x2568A(record, amount, kind) whole with DS:49F3 0..6 and a pool DS:67F4 (7 longints). Out: the record's
  coin words and weight 0x102, the pool.
- drop: View's Drop 0x234E1 whole with 0x2581C (coin row parser), 0x24F1D and 0x2568A untrapped; the list window
  0x2D669 answered from the script (a row, or nil = Escape) and its rows logged; 0x24F1D's keys from the script;
  START 0x76B6 / 0x767B and the money lines 0x21547 trapped. Out: per pass the rows, the row picked, the value
  0x24F1D returned; the coins, weight and pool after.
- trade: the money Trade 0x23190 whole on a party of 2-4 (DS:5D92 the giver), 0x2581C, 0x24F1D and the transfer 0x250D5
  (with its limit 0x24C89 -> START 0x1F4B) untrapped; the member pick START 0x37E8 answered from the script (a member
  or nil) and its start DS:471A logged; START 0x3379, the page 0x21084 (DS:4716 := DS:5D92, as it does), the money
  lines 0x21547 and the row message START 0x2233 trapped and logged; the list and the keys as in drop. The flag
  [bp-0x131] (read unwritten when the first coin list is left) comes from the oracle's stack fill (0xEE: non-zero)
  unless the case writes 0 there ('flag0').
Records are zeros with the coin words 0x88 + 2k, weight 0x102 and Strength 0x10 / 0x16 made up. Out:
tests/fixtures-private.
"""
import gzip
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from por_emu import Emu, STACKSEG  # noqa: E402
from unicorn.x86_const import UC_X86_REG_DX, UC_X86_REG_SP  # noqa: E402

INPUT, DROPCOINS, DROP, TRADE = 0x24F1D, 0x2568A, 0x234E1, 0x23190
LIST, PAGE, MONEYLINES = 0x2D669, 0x21084, 0x21547
GETKEY, TEXT, BLANK, PICK, REDRAW, ROWMSG = 0x89E9, 0x76B6, 0x767B, 0x37E8, 0x3379, 0x2233
GETMEM, FREEMEM = 0xB1BF, 0xB1D4
REC = 0x11D


def find(dirpath, name):
    for f in os.listdir(dirpath):
        if f.upper() == name:
            return os.path.join(dirpath, f)
    raise FileNotFoundError(name)


class Starved(Exception):
    pass


class MoneyOracle:
    def __init__(self, gamedir):
        with open(find(gamedir, 'START.EXE'), 'rb') as f:
            exe = f.read()
        with open(find(gamedir, 'GAME.OVR'), 'rb') as f:
            ovr = f.read()
        self.e = e = Emu(exe, ovr)
        self.log = []
        self.keys = []
        self.lists = []
        self.picks = []

        def getmem(em):
            seg, off = em.alloc(em.arg(0))
            em.uc.reg_write(UC_X86_REG_DX, seg)
            em.pop_ret(2, off)

        def key(em):
            if not self.keys:
                self.log.append({'starved': True})
                em.uc.emu_stop()
                return
            k = self.keys.pop(0)
            self.log.append({'key': k})
            em.pop_ret(0, ax=k)

        def text(em):
            self.log.append({'text': [em.arg(8) & 0xFF, em.arg(6) & 0xFF, em.arg(4) & 0xFF,
                                      self.pstr(em.arg(2), em.arg(0))]})
            em.pop_ret(10)

        def blank(em):
            self.log.append({'blank': [em.arg(6) & 0xFF, em.arg(4) & 0xFF, em.arg(2) & 0xFF, em.arg(0) & 0xFF]})
            em.pop_ret(8)

        def listing(em):
            # 0x2D669 (retf 0x28): the list head args 14 / 16, var position args 4 / 6, var item args 0 / 2
            o, s = em.arg(14), em.arg(16)
            rows, nodes, p = [], [], (s, o)
            while p != (0, 0) and len(rows) < 10:
                lin = p[0] * 16 + p[1]
                rows.append(self.pstr(*p))
                nodes.append(p)
                no, ns = struct.unpack('<HH', em.rb(lin + 0x2A, 4))
                p = (ns, no)
            pick = self.lists.pop(0) if self.lists else None
            if pick is not None and pick >= len(rows):
                pick = len(rows) - 1
            self.log.append({'list': rows, 'pick': pick})
            node = nodes[pick] if pick is not None else (0, 0)
            em.wb(em.arg(2) * 16 + em.arg(0), struct.pack('<HH', node[1], node[0]))
            em.wb(em.arg(6) * 16 + em.arg(4), struct.pack('<H', pick or 0))
            em.pop_ret(0x28, 13 if pick is not None else 0)

        def member_pick(em):
            # START 0x37E8(var who: pointer; flag; prompt): the start is what the var holds
            var = em.arg(2) * 16 + em.arg(0)
            o, s = struct.unpack('<HH', em.rb(var, 4))
            start = self.members.index((s, o)) if (s, o) in self.members else -1
            pick = self.picks.pop(0) if self.picks else None
            self.log.append({'memberPick': pick, 'start': start})
            p = self.members[pick] if pick is not None else (0, 0)
            em.wb(var, struct.pack('<HH', p[1], p[0]))
            em.pop_ret(10)

        def note(name, nbytes):
            def f(em):
                self.log.append({'call': name})
                em.pop_ret(nbytes)
            return f

        def page(em):
            em.wb(em.ds(0x4716), em.rb(em.ds(0x5D92), 4))
            self.log.append({'call': 'page'})
            em.pop_ret(self.retf_o(PAGE))

        def rowmsg(em):
            self.log.append({'message': self.pstr(em.arg(2), em.arg(0))})
            em.pop_ret(4)

        def peek(name, nargs):
            # logs the arguments and lets the routine run as it is
            def f(em):
                self.log.append({name: [em.arg(2 * i) for i in range(nargs)]})
            return f

        e._trap(GETMEM, getmem)
        e._trap(FREEMEM, Emu.ret(6))
        e._trap(GETKEY, key)
        e._trap(TEXT, text)
        e._trap(BLANK, blank)
        e._trap(PICK, member_pick)
        e._trap(REDRAW, note('redraw', 0))
        e._trap(ROWMSG, rowmsg)
        e.trap_ovr(LIST, listing)
        e.trap_ovr(PAGE, page)
        e.trap_ovr(MONEYLINES, note('moneyLines', self.retf_o(MONEYLINES)))
        self.peek_input = peek('input', 4)
        self.peek_drop = peek('dropCoins', 4)
        self.peek_give = peek('give', 6)
        self.prompt = e.alloc(0x100)

    def retf_o(self, off):
        """The retf size of GAME.OVR routine off (its last ret instruction's operand)."""
        if not hasattr(self, '_retf'):
            self._retf = {}
        if off not in self._retf:
            from capstone import Cs, CS_ARCH_X86, CS_MODE_16
            lin = self.e.unit_linear(off)[0]
            code = self.e.rb(lin, 0x1000)
            md = Cs(CS_ARCH_X86, CS_MODE_16)
            n = None
            for ins in md.disasm(code, 0):
                if ins.mnemonic == 'retf':
                    n = int(ins.op_str, 16) if ins.op_str else 0
                    break
            self._retf[off] = n
        return self._retf[off]

    def pstr(self, seg, off):
        lin = seg * 16 + off
        n = self.e.rb(lin, 1)[0]
        return self.e.rb(lin + 1, n).decode('latin-1')

    def lin(self, p):
        return p[0] * 16 + p[1]

    # ---- records ----
    def record(self, rnd, coins=None):
        rec = bytearray(REC)
        rec[0x10] = rnd.randint(3, 18)
        rec[0x16] = rnd.choice([0, 0, 50, 100]) if rec[0x10] == 18 else 0
        if coins is None:
            coins = [rnd.choice([0, 0, 0, 1, 2, 5, 17, 100, 999, 30000, 65535]) for _ in range(7)]
        for k, v in enumerate(coins):
            struct.pack_into('<H', rec, 0x88 + 2 * k, v)
        struct.pack_into('<H', rec, 0x102, rnd.choice([0, 10, 100, 500, 1400, 1600, 3000, sum(coins) & 0xFFFF]))
        return rec

    def place(self, rec):
        p = self.e.alloc(REC)
        self.e.wb(self.lin(p), bytes(rec))
        return p

    def money(self, p):
        b = self.e.rb(self.lin(p) + 0x88, 14)
        return list(struct.unpack('<7H', b)), struct.unpack('<H', self.e.rb(self.lin(p) + 0x102, 2))[0]

    def pool(self):
        return list(struct.unpack('<7I', self.e.rb(self.e.ds(0x67F4), 28)))

    def amount_keys(self, rnd):
        keys = []
        for _ in range(rnd.randint(0, 8)):
            r = rnd.random()
            if r < 0.7:
                keys.append(ord(rnd.choice('0123456789')))
            elif r < 0.85:
                keys.append(8)
            else:
                keys.append(rnd.choice([ord('A'), ord('-'), 0, 0x20, ord('k')]))
        keys.append(rnd.choice([13, 13, 13, 0x1B]))
        return keys

    # ---- kinds ----
    def input_case(self, rnd):
        e = self.e
        e.reset_heap()
        self.prompt = e.alloc(0x100)
        mx = rnd.choice([0, 1, 5, 9, 10, 99, 100, 300, 1234, 9999, 10000, 65535, rnd.randint(0, 65535)])
        prompt = rnd.choice([b'HOW MUCH? ', b'', b'X' * 30, b'AMOUNT '])
        ps, po = self.prompt
        e.wb(ps * 16 + po, bytes([len(prompt)]) + prompt)
        keys = self.amount_keys(rnd)
        colour = rnd.choice([10, 13, 15])
        self.keys, self.log = list(keys), []
        ax, _ = e.call(INPUT, [mx, ps, po, colour], limit=20_000_000)
        return {'kind': 'input', 'max': mx, 'prompt': prompt.decode(), 'colour': colour, 'keys': keys,
                'value': ax, 'log': self.log}

    def drop_coins_case(self, rnd):
        e = self.e
        e.reset_heap()
        rec = self.record(rnd)
        p = self.place(rec)
        kind = rnd.randrange(7)
        have = struct.unpack_from('<H', rec, 0x88 + 2 * kind)[0]
        amount = rnd.choice([0, have, min(have, 1), rnd.randint(0, have)])
        ctx = rnd.randint(0, 6)
        e.set_dsb(0x49F3, ctx)
        pool = [rnd.choice([0, 0, 7, 0xFFFFFF00, rnd.getrandbits(32)]) for _ in range(7)]
        e.wb(e.ds(0x67F4), struct.pack('<7I', *pool))
        e.call(DROPCOINS, [p[0], p[1], amount, kind])
        coins, weight = self.money(p)
        return {'kind': 'dropCoins', 'record': bytes(rec).hex(), 'coin': kind, 'amount': amount, 'context': ctx,
                'pool': pool, 'coins': coins, 'weight': weight, 'poolAfter': self.pool()}

    def drop_case(self, rnd):
        e = self.e
        e.reset_heap()
        rec = self.record(rnd)
        p = self.place(rec)
        e.set_dsptr(0x5D92, p)
        ctx = rnd.randint(0, 6)
        e.set_dsb(0x49F3, ctx)
        pool = [rnd.choice([0, 0, 7, rnd.getrandbits(20)]) for _ in range(7)]
        e.wb(e.ds(0x67F4), struct.pack('<7I', *pool))
        self.lists = [rnd.choice([None] + list(range(7))) if rnd.random() < 0.15 else rnd.randrange(7)
                      for _ in range(8)] + [None]
        self.keys = []
        for _ in range(9):
            self.keys += self.amount_keys(rnd)
        lists, keys = list(self.lists), list(self.keys)
        self.log = []
        e._trap(e.unit_linear(INPUT)[0], self.peek_input)
        e.trap_ovr(DROPCOINS, self.peek_drop)
        e.call(DROP, [], limit=200_000_000)
        coins, weight = self.money(p)
        return {'kind': 'drop', 'record': bytes(rec).hex(), 'context': ctx, 'pool': pool, 'lists': lists,
                'keys': keys, 'log': self.log, 'coins': coins, 'weight': weight, 'poolAfter': self.pool()}

    def trade_case(self, rnd, flag0):
        e = self.e
        e.reset_heap()
        n = rnd.randint(2, 4)
        recs = [self.record(rnd) for _ in range(n)]
        self.members = [self.place(r) for r in recs]
        giver = rnd.randrange(n)
        e.set_dsptr(0x5D92, self.members[giver])
        start = rnd.choice([giver, rnd.randrange(n)])
        e.set_dsptr(0x471A, self.members[start])
        e.set_dsb(0x49F3, rnd.choice([0, 1, 2, 4]))
        self.picks = [rnd.choice([None] + list(range(n))) if rnd.random() < 0.2 else rnd.randrange(n) for _ in range(5)]
        self.picks += [None]
        self.lists = [rnd.choice([None] + list(range(7))) if rnd.random() < 0.25 else rnd.randrange(7)
                      for _ in range(10)] + [None] * 6
        self.keys = []
        for _ in range(11):
            self.keys += self.amount_keys(rnd)
        picks, lists, keys = list(self.picks), list(self.lists), list(self.keys)
        self.log = []
        e._trap(e.unit_linear(INPUT)[0], self.peek_input)
        e.trap_ovr(0x250D5, self.peek_give)
        # The flag [bp-0x131] of 0x23190: the stack below the arguments is 0xEE (por_emu); 'flag0' writes 0 there.
        self.flag0 = flag0
        e.call(TRADE, [], limit=200_000_000) if not flag0 else self.call_flag0()
        after = [self.money(m) for m in self.members]
        return {'kind': 'trade', 'records': [bytes(r).hex() for r in recs], 'giver': giver, 'start': start,
                'context': e.dsb(0x49F3), 'flag0': flag0, 'picks': picks, 'lists': lists, 'keys': keys,
                'log': self.log, 'coins': [a[0] for a in after], 'weights': [a[1] for a in after],
                'target': self.members.index(e.dsptr(0x471A)) if e.dsptr(0x471A) in self.members else -1}

    def call_flag0(self):
        """0x23190 with 0 in the byte the stack fill gives the unwritten flag: the fill byte at the flag's address is
        0 instead of 0xEE (the call's SP is fixed: por_emu starts at SS:0xFFF0, so the frame is the same every run)."""
        e = self.e
        # SP at entry: 0xFFF0 - 4 (return) = 0xFFEC; push bp -> bp = 0xFFEA; the flag at bp-0x131.
        lin = STACKSEG * 16 + 0xFFEA - 0x131
        first = e.unit_linear(TRADE)[0]

        def hook(em):
            em.wb(lin, b'\x00')
        e._trap(first, hook)
        try:
            e.call(TRADE, [], limit=200_000_000)
        finally:
            e._trap(first, lambda em: None)


def main(argv):
    if len(argv) != 3:
        print(__doc__, file=sys.stderr)
        return 2
    o = MoneyOracle(argv[1])
    rnd = random.Random(64171)
    cases = [o.input_case(rnd) for _ in range(500)]
    cases += [o.drop_coins_case(rnd) for _ in range(300)]
    cases += [o.drop_case(rnd) for _ in range(300)]
    cases += [o.trade_case(rnd, k % 3 == 0) for k in range(300)]
    with (gzip.open(argv[2], 'wt') if argv[2].endswith('.gz') else open(argv[2], 'w')) as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.3 under unicorn (tools/scripts/por_money_oracle.py)',
                   'cases': cases}, f, indent=0)
    starved = sum(1 for c in cases if any('starved' in x for x in c.get('log', [])))
    print(len(cases), 'cases, starved', starved)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
