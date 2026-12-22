namespace GoldBox.Core.Ecl;

/// <summary>
/// PoD <c>tpov_0055:1740</c>: COMBAT's set-up of the terrain's extra fighters (docs/re/pod-explore.md section 13),
/// called by COMBAT <c>tpov_0040:11fd</c> whenever monsters are present (DS:C58A), after <c>tpov_0111:096e</c> and
/// before the fight. t := the global byte 0x39 ($003A); the monster DS:08D8[t] is loaded (<c>tpov_0055:0367</c>: its
/// record with its own item and effect lists), its status 0x1ED := 9 (a fighter held off the map until spell 126
/// <c>tpov_00bb:62b4</c> brings it in) and its byte 0x147 |= 0x32 (every MON1CHA record has 0x80 or 0xB2 there, so 0xB2:
/// computer-run, morale 0x32, which the morale test <c>tpov_0062:11e7</c> doubles to 100), the combat icon DS:08DD[t] into slot DS:B029 (<c>tpov_013e:0182</c>(picture, slot)), 0x19C := DS:B029; the
/// record goes on the end of the party list (DS:9CF2, next at 0x1E3), DS:C595 + 1. Then while fewer than ten and
/// DS:C595 &lt; 63: a copy (GetMem 0x1FE, the whole record moved) whose item list (63-byte items) and effect list
/// (9-byte records) are copied from the first's by putting each new copy at the head: <b>the copies' lists come out in
/// the reverse order</b>; appended, DS:C595 + 1. DS:B029 + 1 once at the end, the current member DS:9CEE restored. No
/// difficulty scaling, no undead count, DS:C58A untouched (unlike LOADMON). Confirmed under emulation
/// (<c>tools/scripts/pod_fight_setup_oracle.py</c>).
/// </summary>
public static class PodFightSetUp
{
    // PoD tpov_0055:1740 COMBAT's terrain fighters (Run)

    /// <summary>DS:08D8: the monster per terrain ($003A 0–4).</summary>
    public static readonly byte[] Monsters = [0x3B, 0x06, 0x02, 0x08, 0x3B];

    /// <summary>DS:08DD: the combat icon per terrain.</summary>
    public static readonly byte[] Pictures = [0x3B, 0x06, 0x02, 0x08, 0x3B];

    /// <summary>Dark Queen DS:75AA (words): the monster per terrain ($003A 0-6); DS:75B8 has the same numbers as pictures.</summary>
    public static readonly byte[] DqkMonsters = [20, 20, 42, 17, 61, 21, 7];

    /// <summary>Dark Queen: the terrain whose fighters are the enemy's (0x41AF8); the others join the party's side.</summary>
    public const int DqkHostileTerrain = 5;

    public const int TerrainGlobal = 0x39, Status = 0x1ED, Npc = 0x147, IconSlot = 0x19C;

    /// <summary>The most fighters the routine adds (the counter's bound, 10).</summary>
    public const int MaxFighters = 10;

    /// <param name="party">The party list (the records are appended to it).</param>
    /// <param name="terrain">The global byte 0x39. Past 4 the tables run into the next DS bytes (machine artifact, s193): nothing added.</param>
    /// <param name="loaded">DS:C595.</param>
    /// <param name="slot">DS:B029.</param>
    /// <param name="load">The loader <c>tpov_0055:0367</c> and the icon <c>tpov_013e:0182</c>: (monster, picture,
    /// slot) → its record (with its <see cref="EclCharacter.Items"/> and <see cref="EclCharacter.Effects"/>).</param>
    /// <returns>The records added, in list order (none when the loader gives none).</returns>
    public static List<EclCharacter> Run(EclParty party, byte terrain, ref int loaded, ref int slot,
        Func<byte, byte, int, EclCharacter?> load, Action<string>? diag = null, bool dqk = false)
    {
        var added = new List<EclCharacter>();
        byte[] monsters = dqk ? DqkMonsters : Monsters, pictures = dqk ? DqkMonsters : Pictures;
        int most = dqk ? 50 : 63;
        if (terrain >= monsters.Length)
        {
            diag?.Invoke($"PoD tpov_0055:1740: terrain {terrain} past the DS:08D8 table (machine artifact); no fighters added");
            return added;
        }
        var saved = party.Current;
        var rec = load(monsters[terrain], pictures[terrain], slot);
        if (rec is null)
        {
            diag?.Invoke($"PoD tpov_0055:1740: the host loaded no monster {monsters[terrain]}; no fighters added");
            return added;
        }
        rec[CreatureField.Status] = 9;
        rec[CreatureField.Npc] |= 0x32;
        rec[CreatureField.IconOrder] = (byte)slot;
        if (dqk)
            rec[CreatureField.Hostile] = (byte)(terrain == DqkHostileTerrain ? 1 : 0); // 0x419CE: Pools keeps the record's
        party.Members.Add(rec);
        added.Add(rec);
        loaded = (byte)(loaded + 1); // DS:C595 is a byte: 255 wraps to 0 and the copies go on
        for (int k = 2; k <= MaxFighters && loaded < most; k++)
        {
            var copy = new EclCharacter(rec.Record, rec.Record.Length, rec.Layout);
            copy.CopyHpFrom(rec);
            for (int i = rec.Items.Count - 1; i >= 0; i--)
                copy.Items.Add((byte[])rec.Items[i].Clone());
            for (int i = rec.Effects.Count - 1; i >= 0; i--)
                copy.Effects.Add((byte[])rec.Effects[i].Clone());
            party.Members.Add(copy);
            added.Add(copy);
            loaded = (byte)(loaded + 1);
        }
        slot = (byte)(slot + 1);
        party.SetCurrent(saved);
        return added;
    }
}
