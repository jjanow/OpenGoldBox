using GoldBox.Core.Ecl;

namespace GoldBox.Characters;

/// <summary>
/// The Dark Queen of Krynn DOS v1.1 (docs/re/dqk-ecl.md sections 2 and 6): the 414-byte record with a C-string name, seven level slots, one
/// bit per known spell and 137 memorised ones. Items and effects are the engine's 63 and 9 bytes (<see cref="DqkRecord"/>). The class codes are
/// Pool of Radiance's but for 1, the knight (the shipped party has 1, 9-13; the others by that rule <c>[?]</c>).
/// </summary>
public sealed class DqkCharacterCodec() : KrynnCharacterCodec(CreatureLayout.Dqk, "The Dark Queen of Krynn")
{
    public const int RecordSize = DqkRecord.Size, SpellIds = DqkRecord.KnownSpellBytes * 8;
    public const string FormatId = "dqk-dos", TableId = "dqk";

    private const int Knight = 1;

    /// <summary>The level slots 0xA5-0xAB.</summary>
    public static IReadOnlyList<string> LevelSlots { get; } = ["cleric", "knight", "fighter", "paladin", "ranger", "magic-user", "thief"];

    public override string Format => FormatId;
    public override string Table => TableId;

    /// <summary>The create routine is unread <c>[?]</c>: zeros, in play.</summary>
    protected override byte[] NewRecord()
    {
        var r = new byte[RecordSize];
        r[CreatureLayout.Dqk.Offset(CreatureField.InPlay)] = 1;
        return r;
    }

    protected override IReadOnlyList<string> ClassesOf(int code) => code == Knight ? ["knight"] : PorCharacterCodec.ClassesOf(code);

    protected override byte ClassCode(IReadOnlyCollection<string> classes) =>
        classes.Count == 1 && classes.Contains("knight") ? (byte)Knight
        : classes.Contains("druid") || classes.Contains("monk") ? throw new FormatException("The Dark Queen of Krynn has no druids or monks")
        : PorCharacterCodec.ClassCode(classes);

    protected override int LevelSlot(string cls)
    {
        for (int i = 0; i < LevelSlots.Count; i++)
            if (LevelSlots[i] == cls)
                return i;
        return -1;
    }

    protected override string NameIn(byte[] record) => DqkRecord.Name(record);

    protected override void PutName(byte[] record, string name)
    {
        if (name != DqkRecord.Name(record))
            DqkRecord.SetName(record, name);
    }

    /// <summary>A scroll bundle's scrolls stand behind it in the list and hang off it in the program: counted once, as the
    /// program's recount does (0x0A7C2 walks the member's list alone).</summary>
    protected override int ItemCount(CharacterDocument c)
    {
        int count = 0;
        for (int i = 0; i < c.Items.Count; i++, count++)
            if (c.Items[i].Type == GoldBox.Data.Dqk.DqkSave.ScrollBundle)
                i += c.Items[i].Count;
        return count;
    }

    // Spell n is bit n - 1.
    protected override int SpellCount => SpellIds;

    protected override bool Knows(byte[] record, int spell) => (record[DqkRecord.KnownSpells + (spell - 1) / 8] >> (spell - 1) % 8 & 1) != 0;

    protected override void SetKnown(byte[] record, int spell, bool known)
    {
        ref byte b = ref record[DqkRecord.KnownSpells + (spell - 1) / 8];
        int bit = 1 << (spell - 1) % 8;
        b = (byte)(known ? b | bit : b & ~bit);
    }
}
