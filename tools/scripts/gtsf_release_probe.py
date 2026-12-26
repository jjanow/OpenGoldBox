#!/usr/bin/env python3
"""Gateway DOS: compare installations and exercise rules where the releases differ.

python3 -B tools/scripts/gtsf_release_probe.py DIR12 DIR100
Uses por_emu (unicorn 2.x). Compares the original overlay units in stub order.
No overlay or character data is written. See docs/re/gtsf-verification.md.
"""
from pathlib import Path
import struct
import sys

from por_emu import Emu


def load(folder, expected_ds):
    files = [(Path(folder) / name).read_bytes() for name in ("GAME.EXE", "GAME.OVR")]
    em = Emu(*files)
    if em.dseg != expected_ds:
        raise ValueError(f"unexpected DOS image: {folder}")
    return em


def changed_offsets(late, early):
    # Screen for changes after address shifts. This is a binary filter, not
    # proof that every word we skipped is an address or has the same meaning.
    i = 0
    while i < len(late):
        if late[i] == early[i]:
            i += 1
            continue
        if i + 1 < len(late):
            x = struct.unpack_from("<H", late, i)[0]
            y = struct.unpack_from("<H", early, i)[0]
            if ((0x44 <= x <= 0x4c7 and y - x in (-1, -2)) or
                    (0x5400 <= x <= 0xa3ff and y - x in (2, -6, -10))):
                i += 2
                continue
        yield i
        i += 1


def compare(current, first):
    equal = 0
    for (at, size, unit), (old_at, old_size, old_unit) in zip(current.units, first.units, strict=True):
        if size != old_size:
            print(f"{unit:04x}/{old_unit:04x} size difference {size - old_size:+}")
            continue
        diff = list(changed_offsets(current.O[at:at + size], first.O[old_at:old_at + size]))
        if diff:
            print(f"{unit:04x}/{old_unit:04x} residuals {len(diff)} from {min(diff):04x} to {max(diff):04x}")
        else:
            equal += 1
    print("same size, no residuals", equal)
    left, right = (em.rb(em.ds(0), len(em.S) - em.dseg * 16) for em in (current, first))
    if len(left) != len(right):
        raise ValueError("unequal initial data sizes")
    changes = [k for k, (a, b) in enumerate(zip(left, right)) if a != b]
    print("initial DS changes", len(changes), "of which outside the map editor",
          [f"{k:04x}" for k in changes if not 0xb70 <= k <= 0xb98])


class Branch(Exception):
    """Stop on arrival, before the target touches the display or rolls damage."""


def entry(em, unit, offset):
    start, size = em.stubs[unit]
    if not 0 <= offset < size:
        raise ValueError((unit, offset))
    return start + offset


def stop_at(em, unit, offset, result):
    def stop(_):
        raise Branch(result)

    em.trap_ovr(entry(em, unit, offset), stop)


def fireball(em, first, submerged):
    # The new spell's first branch either copies the cancellation message
    # or starts the cast. The old spell enters the cast unconditionally.
    area = em.alloc(0x600)
    em.set_dsptr(0x5d6a if first else 0x5d68, area)
    em.wb(area[0] * 16 + 0x3ee, bytes([submerged, 0]))
    if first:
        unit, offset = 0xd1, 0x3aea
        stop_at(em, unit, 0x3af8, "cast")
    else:
        unit, offset = 0xd3, 0x3b05
        stop_at(em, unit, 0x3b29, "refused")
        stop_at(em, unit, 0x3b36, "cast")
    try:
        em.call(entry(em, unit, offset), limit=200)
    except Branch as result:
        return str(result)
    raise ValueError("fireball missed both paths")


def aftermath(em, first, fleeing):
    # Stop after the flight check, before XP or party clean-up.
    unit = 0x4c if first else 0x4d
    party = em.alloc(422)
    mob = em.alloc(422)
    em.set_dsptr(0x77c6 if first else 0x77c4, party)
    em.set_dsptr(0x5d6e if first else 0x5d6c, em.alloc(0x600))
    member = party[0] * 16
    em.wb(member + 0x197, b'\x01')
    em.wb(member + 0x195, bytes([3 if fleeing else 0]))
    em.wb(member + 0x18d, struct.pack("<HH", mob[1], mob[0]))
    done = 0x5cc if first else 0x614
    stop_at(em, unit, done, "party")
    try:
        em.call(entry(em, unit, 0x0566), limit=300)
    except Branch:
        return em.dsb(0x56ad)
    raise ValueError("missed the party walk")


if __name__ == "__main__":
    current, first = sys.argv[1:]
    late, early = load(current, 0x4c7), load(first, 0x4c5)
    compare(late, early)
    for name, game, old in (("1.2", late, False), ("1.00", early, True)):
        for water in (0, 1):
            branch = fireball(game, old, water)
            print(name, "fireball", water, branch)
            if branch != ("refused" if water and not old else "cast"):
                raise AssertionError((name, water, branch))
        for left in (False, True):
            flag = aftermath(game, old, left)
            print(name, "fled", left, "flag", flag)
            if flag != int(left):
                raise AssertionError((name, left, flag))
