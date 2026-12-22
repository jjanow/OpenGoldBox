using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights v1.10's side of Create (<c>tpov_0061:05c7</c>) and the starting kit (<c>:4bea</c>), docs/re/dkk-party.md
/// section 3. Oracle: <c>tools/scripts/dkk_party_oracle.py</c> (create.json), DkkPartyProgramTests.
/// </summary>
public sealed partial class CokCharacterCreation
{
    /// <summary>The experience a new character has: one class, two, three.</summary>
    public const int DkkXpOne = 210_003, DkkXpTwo = 105_002, DkkXpThree = 70_001;

    /// <summary>A new character's steel pieces (Create rolls none).</summary>
    public const int DkkSteel = 500;

    /// <summary>The kits (<c>:4bea</c>): item template ids, + 4 x row (1 knight, 2 fighter / ranger / paladin, 3 thief, 4 cleric,
    /// 5 mage) + 1..4, 0 none; and the first item of a thief who is a cleric too.</summary>
    public const int DkkKits = 0x058B, DkkClericThiefItem = 0x059C;

    /// <summary>The new cleric's first spells, + 1..10 (ending at 0).</summary>
    public const int DkkClericSpells = 0x81E3;

    /// <summary>The bytes of an item template (ITEM0.DAX block 1): the item record from + 0x2E.</summary>
    public const int DkkTemplateSize = 17;

    /// <summary>The game's item templates by id (from 1; ITEM0.DAX block 1 or <c>records/itemTemplates.json</c>), for the starting
    /// kit; null leaves a new character without one.</summary>
    public Func<int, byte[]?>? ItemTemplate { get; init; }

    private bool IsDkk => Tables.Layout == CreatureLayout.Dkk;

    /// <summary>The class codes without a caster part: fighter, thief, fighter / thief.</summary>
    private static bool DkkCasts(int code) => code is not (2 or 6 or 14);

    /// <summary>The levels and experience of class <paramref name="code"/>, the paladin's and ranger's effects and the caster part.</summary>
    private void DkkClass(int code)
    {
        KrynnRecord r = Record;
        DkkRecord.SetCaster(Record, DkkCasts(code));
        ReadOnlySpan<byte> held = code switch
        {
            >= 0 and <= 7 => [(byte)code],
            8 => [0, 2],
            9 => [0, 2, 5],
            10 => [0, 4],
            11 => [0, 5],
            12 => [0, 6],
            13 => [2, 5],
            14 => [2, 6],
            15 => [2, 5, 6],
            16 => [5, 6],
            _ => [],
        };
        foreach (byte k in held)
            r[F.Levels + k] = code == 4 ? (byte)2 : (byte)1;
        r.Xp = held.Length switch { 1 => DkkXpOne, 2 => DkkXpTwo, 3 => DkkXpThree, _ => 0 };
        if (code is 4 or 10)
            AddEffect(Character, 0x69);
        if (code == 3)
            AddEffect(Character, 0x2D);
        if (code == 7)
            r[F.KnightOrder] = 1;
    }

    /// <summary>The roll's gifts: the cleric's and mage's first slots and spells, 500 steel.</summary>
    private int DkkGifts()
    {
        KrynnRecord r = Record;
        int held = 0;
        for (int k = 0; k < 8; k++)
        {
            if (S(r[F.Levels + k]) <= 0)
                continue;
            held++;
            if (k == 0)
            {
                r[F.ClericSlots] = (byte)(S(r[F.Deity]) < 5 ? 1 : 2);
                _recalc.ClericWisdom(r);
                for (int j = 1; j < 11 && D(DkkClericSpells + j) is var id and not 0; j++)
                    r[F.SpellsKnown + id] = 1;
            }
            else if (k == 5)
            {
                r[F.MageSlots] = 1;
                foreach (byte id in (ReadOnlySpan<byte>)[0x0A, 0x0B, 0x0C, 0x0F, 0x10, 0x12, 0x13])
                    r[F.SpellsKnown + id] = 1;
            }
        }
        r.SetWord(F.Steel, DkkSteel);
        return held;
    }

    /// <summary>
    /// <c>:4bea</c>: the kit of the first of knight, fighter / ranger / paladin, thief, cleric, mage held. Each item goes to the
    /// head of the list, readied (template 0x5B as its own byte says); then the statistics, and the item count 3 whatever the kit held.
    /// </summary>
    private void DkkKit()
    {
        KrynnRecord r = Record;
        bool Has(int k) => S(Get(F.Levels + k)) > 0;
        int row = Has(7) ? 1 : Has(2) || Has(4) || Has(3) ? 2 : Has(6) ? 3 : Has(0) ? 4 : Has(5) ? 5 : 0;
        if (row == 0 || ItemTemplate is null)
            return;
        for (int d = 1; d <= 4; d++)
        {
            int id = row == 3 && d == 1 && Has(0) ? D(DkkClericThiefItem) : D(DkkKits + 4 * row + d);
            if (id == 0 || ItemTemplate(id) is not { Length: >= DkkTemplateSize } t || t[0] == 0xFF)
                continue;
            var item = new byte[EclCharacter.ItemRecordSize];
            t.AsSpan(0, DkkTemplateSize).CopyTo(item.AsSpan(0x2E));
            item[0x35] &= 0xF8;
            if (id != 0x5B) // that one keeps the template's own byte
                item[0x34] = 1;
            Character.Items.Insert(0, item);
        }
        _recalc.Stat(Character);
        r[F.ItemCount] = 3;
    }
}
