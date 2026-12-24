namespace GoldBox.Core.Ecl;

public sealed partial class EclPartyRules
{
    /// <summary>
    /// Gateway's SPELL (<c>tpov_0040:3038</c>): (slot index, member index). Members in list order until a match: i = 0..0x50
    /// compares record 0x1E + i; the member index counts the members passed without a match (the last one's when
    /// nobody has it). No match: index 0xFF.
    /// </summary>
    public (byte Index, byte Member) GtsfSpell(int spell)
    {
        var members = Party.Members;
        for (int k = 0; k < members.Count; k++)
            for (int i = 0; i <= 0x50; i++)
                if (members[k][CreatureField.SpellsMemorised + i] == (byte)spell)
                    return ((byte)i, (byte)k);
        return (0xFF, (byte)Math.Max(members.Count - 1, 0));
    }

    /// <summary>
    /// Item match of FINDITEM and DESTROYITEMS (<c>tpov_0040:29bd</c>, <c>:361f</c>, matcher <c>:294f</c>): the type 0x2E unless
    /// <paramref name="type"/> is 0, and, unless <paramref name="name1"/> is 0, all three name parts: 0x31, 0x30 and 0x2F
    /// against operands 2, 3 and 4.
    /// </summary>
    public static bool GtsfItemMatches(byte[] item, byte type, byte name1, byte name2, byte name3) =>
        (type == 0 || item[0x2E] == type)
        && (name1 == 0 || (item[0x31] == name1 && item[0x30] == name2 && item[0x2F] == name3));

    /// <summary>The coin changes of <c>tpov_00cb:0000(3)</c> (DS:104C): so many of coin i make one of coin i + 1.</summary>
    private static ReadOnlySpan<ushort> GtsfCoinsUp => [10, 10, 2, 5];

    /// <summary>
    /// Gateway's CALL $080F and PROGRAM 6 (<c>tpov_00cb:0000(3)</c>): the character's coins changed up, copper first, each step's
    /// new coins counting for the next; the encumbrance (0x187) loses the coins given and gains the ones taken.
    /// </summary>
    public static void GtsfChangeCoins(EclCharacter c)
    {
        for (int i = 0; i < GtsfCoinsUp.Length; i++)
        {
            int from = 0xFB + 2 * i, rate = GtsfCoinsUp[i];
            while (c.Word(from) >= rate)
            {
                c.SetWord(from, (ushort)(c.Word(from) - rate));
                c.SetWord(from + 2, (ushort)(c.Word(from + 2) + 1));
                c.SetWord(0x187, (ushort)(c.Word(0x187) - rate + 1));
            }
        }
    }

    /// <summary>
    /// Gateway's PROGRAM 0x12 (<c>tpov_0040:33f9</c>): every list member not at full HP, or out of play, is put back in play (0x196)
    /// at full HP; the status byte 0x195 is not touched. True when there was one.
    /// </summary>
    public bool GtsfHealParty()
    {
        bool any = false;
        foreach (var m in Party.Members)
        {
            if (m.Hp == m.HpMax && m[0x196] != 0)
                continue;
            any = true;
            m[0x196] = 1;
            m.Hp = m.HpMax;
        }
        return any;
    }
}
