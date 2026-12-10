#!/usr/bin/env python3
"""Secret of the Silver Blades v1.30: the camp's scribing on scrolls and bundles, run by the program itself under
unicorn (sotsb_scroll_oracle.py's set-up) on made-up characters and items, for GoldBox.Core's
SotsbSpellProgramTests.Scribe (docs/re/sotsb-spells.md §4, docs/re/sotsb-town.md §2).

Usage (run with ``python3 -P -E``: ``-I`` hides the user-site unicorn; inputs are untrusted data):
    sotsb_scribe_oracle.py GAMEDIR OUT.json [N]

Kinds (N scales the count, default 1):
- prep: tpov_00e1:0023(creature): the minutes (AX) and the record after (+0x69 the preparation hours).
- finish: tpov_010c:095e(var done, creature) with done 0 or 1: AL (the next pending level), done after, the record
  (the book +0x70 + id) and the items after. Run as they are: the readable test tpov_0113:6440 and the spend :647f.
  Trapped and logged: the rest-time display tpov_010c:0553 and the scribed message tpov_0113:6628 (spell).
- mark: Scribe tpov_00e1:10a7 with the activity check :089c answered yes and the list tpov_0100:3b5a answered: first
  (0, 6) nothing, then (3, 3) the case's spell, then (3, 3) nothing; the messages tpov_0151:16e3 / :173f logged with
  their text. Out: the log and the items after.
- reset: tpov_00e1:060c(creature), bit 7 off the readable items' scroll bytes: the items after.
Items: 67-byte records at +0x161 linked at +0x2A, a bundle (type 0x49) with its pieces chained at +0x3F.
Output holds only the program's answers and the made-up records (no game text beyond the messages' own words).
"""
import json
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sotsb_cast_oracle as co  # noqa: E402
from sotsb_cast_oracle import lin, creature, pack  # noqa: E402
from sotsb_scroll_oracle import ScrollOracle, item  # noqa: E402

PREP, FINISH, MARK, RESET = 0x1A088, 0x2C030, 0x1B10C, 0x1A671
REST_SHOWN, SCRIBED, LISTPICK, CHECK, MSG16E3, MSG173F, QUESTION = (0x2BC25, 0x32C73, 0x2ACBB, 0x1A901, 0x39834,
                                                                    0x39890, 0x3EA58)
ITEM = co.ITEM


class ScribeOracle(ScrollOracle):
    def __init__(self, gamedir):
        super().__init__(gamedir)
        e = self.e
        e.trap_ovr(REST_SHOWN, self._rest_shown)
        e.trap_ovr(SCRIBED, self._scribed)
        e.trap_ovr(LISTPICK, self._listpick)
        e.trap_ovr(CHECK, self._check)
        e.trap_ovr(MSG16E3, self._msg16e3)
        e.trap_ovr(MSG173F, self._msg173f)
        e.trap_ovr(QUESTION, self._question)
        self.picks = []

    def _text(self, off, seg):
        n = self.e.rb(seg * 16 + off)[0]
        return self.e.rb(seg * 16 + off + 1, n).decode('latin-1')

    def _rest_shown(self, em):
        self.log.append(['restShown'])
        em.pop_ret(2)

    def _scribed(self, em):
        self.log.append(['scribed', em.arg(0) & 0xFF])
        em.pop_ret(10)

    def _listpick(self, em):
        # tpov_0100:3b5a(var flag, var index, a, b): AL = the spell; flag 1 when a list was shown
        a, b = em.arg(8) & 0xFF, em.arg(10) & 0xFF
        spell = self.picks.pop(0) if (a, b) == (3, 3) and self.picks else 0
        self.log.append(['list', a, b, spell])
        em.wb(em.arg(2) * 16 + em.arg(0), bytes([1 if spell else 0]))
        em.wb(em.arg(6) * 16 + em.arg(4), b'\xff\xff')
        em.pop_ret(12, spell)

    def _check(self, em):
        em.pop_ret(2, 1)

    def _msg16e3(self, em):
        self.log.append(['message', self._text(em.arg(0), em.arg(2))])
        em.pop_ret(4)

    def _msg173f(self, em):
        self.log.append(['message', self._text(em.arg(4), em.arg(6))])
        em.pop_ret(12)

    def _question(self, em):
        self.log.append(['question'])
        em.pop_ret(12, ord('Y'))

    def prep(self, case):
        e = self.e
        p = self.setup(case)
        ax = e.call(PREP, [p[0], p[1]])[0]
        rec, _ = self.read_creature(p)
        return {'minutes': ax & 0xFFFF, 'record': rec.hex(), 'items': self.read_items(p)}

    def finish(self, case):
        e = self.e
        p = self.setup(case)
        done = e.alloc(16)
        e.wb(lin(done), bytes([case['done']]))
        al = e.call(FINISH, [p[0], p[1], done[0], done[1]])[0] & 0xFF  # Pascal order: the creature, then var done
        rec, _ = self.read_creature(p)
        return {'level': al, 'done': e.rb(lin(done))[0], 'record': rec.hex(), 'items': self.read_items(p),
                'log': list(self.log)}

    def reset(self, case):
        e = self.e
        p = self.setup(case)
        e.call(RESET, [p[0], p[1]])
        return {'items': self.read_items(p)}

    def mark(self, case):
        e = self.e
        p = self.setup(case)
        self.picks = [case['spell']]
        e.call(MARK)
        rec, _ = self.read_creature(p)
        return {'log': [x for x in self.log if x[0] != 'call'], 'items': self.read_items(p)}


def scribe_item(rng, pool, typ=None):
    b = item(rng, pool, typ)
    for k in range(3):
        b[0x3C + k] = rng.choice([0, rng.choice(pool), rng.choice(pool) | 0x80, rng.choice(pool) | 0x80])
    b[0x2F] = rng.choice([100, 101, 102, 99, rng.randrange(256)])
    return b


def scribe_items(rng, pool):
    out = []
    for _ in range(rng.randrange(0, 6)):
        top = scribe_item(rng, pool, rng.choice([0x27, 0x28, 0x49, 0x49, rng.randrange(0x80)]))
        recs = [top]
        if top[0x2E] == 0x49:
            n = rng.randrange(1, 5)
            top[0x39] = rng.choice([n, n, n, rng.randrange(1, n + 1)])
            recs += [scribe_item(rng, pool, rng.choice([0x27, 0x28, 0x27, rng.randrange(0x80)])) for _ in range(n)]
        out.append([bytes(r).hex() for r in recs])
    return out


def scribe_creature(rng, pool):
    c = creature(rng)
    for k in range(0x4B):
        c[0x1E + k] = rng.choice([0, 0, 0, rng.choice(pool), rng.choice(pool) | 0x80])
    for k in range(1, 118):
        c[0x70 + k] = rng.choice([0, 0, 0, 1])
    for o in range(0x132, 0x14E):
        c[o] = rng.choice([0, 0, rng.randrange(1, 5)])
    return pack(c)


def make_cases(rng, scale):
    pool = list(range(1, 118))
    cases = []
    for kind, n in (('prep', 200), ('finish', 300), ('mark', 300), ('reset', 100)):
        for _ in range(n * scale):
            its = scribe_items(rng, pool)
            c = {'kind': kind, 'creatures': [scribe_creature(rng, pool)], 'items': its, 'classes': []}
            if kind == 'finish':
                c['done'] = rng.choice([0, 0, 1])
            if kind == 'mark':
                present = [b & 0x7F for recs in its for r in recs for b in bytes.fromhex(r)[0x3C:0x3F] if b & 0x7F]
                c['spell'] = rng.choice(present + present + [rng.randrange(1, 118)])
                rec = bytearray(bytes.fromhex(c['creatures'][0]['record']))
                if rng.random() < 0.6:
                    rec[0x70 + c['spell']] = 0
                c['creatures'][0]['record'] = rec.hex()
            cases.append(c)
    return cases


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__)
        return 2
    o = ScribeOracle(argv[1])
    scale = int(argv[3]) if len(argv) == 4 else 1
    rng = random.Random(20261210)
    out, errors = [], 0
    for i, c in enumerate(make_cases(rng, scale)):
        c['seed'] = o.fresh(rng)
        try:
            c['result'] = getattr(o, c['kind'])(c)
        except Exception as x:  # a case the emulation cannot finish is reported, not kept
            o.restore()
            errors += 1
            print('case %d %s: %s' % (i, c['kind'], x), file=sys.stderr)
            continue
        out.append(c)
    with open(argv[2], 'w') as f:
        json.dump({'source': 'GAME.OVR / START.EXE v1.30 run under unicorn (tools/scripts/sotsb_scribe_oracle.py)',
                   'cases': out}, f, separators=(',', ':'))
        f.write('\n')
    print('%d cases, %d not finished' % (len(out), errors))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
