using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights v1.10's side of the two recalculations (docs/re/dkk-party.md section 1): the movement
/// <c>tpov_00cf:1241</c> inside the stat recalculation <c>tpov_00cf:0e46</c>, and the class recalculation
/// <c>tpov_00e5:050b</c> with its slots <c>:0000</c> and thief skills <c>:0b3d</c>. The rest (weapon, armour class, load,
/// Wisdom's slots, saves) is Champions' code on DKoK's tables. Oracle: <c>tools/scripts/dkk_party_oracle.py</c>
/// (recalc.json), DkkRecalcProgramTests.
/// </summary>
public sealed partial class CokRecalc
{
    /// <summary>Death Knights: the area cell whose offset DS:0862 holds (0x372), a byte added to a party member's movement
    /// (<c>tpov_00cf:1241</c>): <see cref="PartyMovementCell"/>. A fight's end clears it (<c>tpov_003b</c>). Null: 0.</summary>
    public Func<byte>? PartyMovement { get; set; }

    /// <summary>The area at DS:8C31 is $7C00, a byte a cell: + 0x372.</summary>
    public const ushort PartyMovementCell = 0x7F72;

    /// <summary>The program's thief skill sum, which wraps below 0 to a skill above 200 (docs/re/original-bugs.md); off (the
    /// default) it stops at 0.</summary>
    public bool FaithfulThiefWrap { get; init; }

    private static bool IsDkk(KrynnRecord r) => r.Layout == CreatureLayout.Dkk;

    /// <summary><c>tpov_00cf:1241</c>: base, readied armour, load, then the effects 0x27 (x 2), 0x2A (/ 2) and 9 (x 2), then for
    /// side 0 the area's byte. The program returns the byte doubled (half squares) and the recalculation halves it again, so
    /// bit 7 is lost.</summary>
    private void DkkMovement(EclCharacter c) =>
        c[F.Movement] = (byte)(FightRules.DkkMovement(c, PartyMovement?.Invoke() ?? 0, type => Item(type, 0)) >> 1);

    /// <summary><c>tpov_00e5:050b</c>: Champions' steps without a second class; the paladin attacks as the fighter and the
    /// knight do (3 halves from level 7, 4 from 13); the highest level is worked out anew, last.</summary>
    private void DkkClass(EclCharacter c)
    {
        KrynnRecord r = c.Record;
        r[F.Thac0Base] = 0;
        for (int k = 0; k < 8; k++)
        {
            sbyte lvl = S(r[F.Levels + k]);
            r[F.Thac0Base] = Math.Max(r[F.Thac0Base], D(Tables.Thac0 + Tables.Thac0Stride * k + lvl));
            if (k is 2 or 3 or 7 && lvl > 6)
                r[F.BaseAttacks] = lvl < 13 ? (byte)3 : (byte)4;
            else if (k == 4 && lvl > 7)
                r[F.BaseAttacks] = 3;
        }
        if ((r[F.Deity] == 6 && r[F.Race] is 3 or 4) || r[F.Deity] == 3)
            r[F.Thac0Base]++;
        DkkSlots(r);
        SavesOf(c);
        if (S(r[F.Levels + 6]) > 0)
            DkkThiefSkills(r);
        r[F.ItemUsability] = 0;
        for (int k = 0; k < 8; k++)
            if (S(r[F.Levels + k]) > 0)
                r[F.ItemUsability] += D(Tables.ClassItemBits + k);
        foreach (var it in Equipment(c))
            if (it is not null && (Item(it[0x2E], 13) & r[F.ItemUsability]) == 0 && it[0x36] == 0)
                it[0x34] = 0;
        r[F.LevelHighest] = 0;
        for (int k = 0; k < 8; k++)
            if (S(r[F.LevelHighest]) < S(r[F.Levels + k]))
                r[F.LevelHighest] = r[F.Levels + k];
    }

    /// <summary><c>tpov_00e5:0000</c>: nothing without a caster part. Cleric, knight from 6 (not of the Crown) and paladin from
    /// 9 (four levels) into the cleric list, ranger from 8 (four druid, four mage levels), mage by robe; the known
    /// spells of each spell level with a slot.</summary>
    private void DkkSlots(KrynnRecord r)
    {
        if (!DkkRecord.HasCaster(r.Bytes))
            return;
        r.ClearSlots();
        for (int k = 0; k < 8; k++)
        {
            sbyte lvl = S(r[F.Levels + k]);
            if (lvl <= 0)
                continue;
            switch (k)
            {
                case 0: // the row's gains are added before Wisdom's routine starts the list again
                    ClericWisdom(r);
                    Known(r, Tables.KnownLevels);
                    break;
                case 3 when lvl > 8:
                    AddColumns(r, F.ClericSlots, Tables.PaladinGain!.Value, 0, 4, 9, lvl);
                    Known(r, 4);
                    break;
                case 4 when lvl > 7:
                    AddColumns(r, F.DruidSlots, Tables.RangerGain, 0, 4, 8, lvl);
                    AddColumns(r, F.MageSlots, Tables.RangerGain, 4, 4, 8, lvl);
                    for (int id = 1; id <= Tables.LastRangerSpell; id++)
                        if (D(Tables.Spells + 16 * id) == 1 && r[F.DruidSlots + S(D(Tables.Spells + 1 + 16 * id)) - 1] != 0)
                            r[F.SpellsKnown + id] = 1;
                    break;
                case 5:
                    r[F.MageSlots]++;
                    if (lvl > 1)
                        Gain(r, F.MageSlots, r[F.Robe] == 1 ? 7 : 8, 2, lvl, Tables.SlotLevels);
                    break;
                case 7 when lvl > 5 && r[F.KnightOrder] != 1:
                    Gain(r, F.ClericSlots, r[F.KnightOrder] == 2 ? 4 : 5, 6, lvl, Tables.ClericLevels);
                    Known(r, Tables.KnownLevels);
                    break;
            }
        }
    }

    /// <summary>Adds columns <paramref name="first"/> + 1.. of a gain table (8 bytes a level) for the levels
    /// <paramref name="from"/>..<paramref name="to"/>.</summary>
    private void AddColumns(KrynnRecord r, F list, int table, int first, int count, int from, sbyte to)
    {
        for (int j = from; j <= to; j++)
            for (int m = 1; m <= count; m++)
                r[list + m - 1] += D(table + Tables.SlotLevels * j + first + m);
    }

    /// <summary><c>tpov_00e5:0b3d</c>: level row + race row + (the first five) Dexterity row; no item counts.</summary>
    private void DkkThiefSkills(KrynnRecord r)
    {
        int row = FaithfulThiefRaceRows ? S(r[F.Race]) : ThiefRaceRow(S(r[F.Race]));
        for (int i = 1; i <= 8; i++)
        {
            int v = D(Tables.ThiefBase + 8 * S(r[F.Levels + 6]) + i) + S(D(Tables.ThiefRace + 8 * row + i));
            if (i < 6)
                v += S(D(Tables.ThiefDex + 5 * r[F.Abilities + 3] + i));
            r[F.ThiefSkills + i - 1] = (byte)(FaithfulThiefWrap ? v : Math.Max(0, v));
        }
    }
}
