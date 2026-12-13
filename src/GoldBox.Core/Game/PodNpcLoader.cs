using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's monster loader and ADDNPC (docs/re/pod-characters.md section 3b).
/// <list type="bullet">
/// <item>PoD <c>tpov_006e:1aa3(record, pool, id)</c>: block <c>id</c> of <c>MON1CHA.dax</c> (the "1" is a constant), 0x1FE
/// bytes into the record (a missing block: "Unable to load monster" and the program halts), the list heads 0x1A7
/// (items), 0x143 (effects) and the pointers 0x1E3, 0x1E7 zeroed; then the same block of <c>MON1SPC</c> as a chain of
/// 9-byte effects (link +5 zeroed; a do-while: a block shorter than 9 still makes one), of <c>MON1ITM</c> as 17-byte
/// file records each copied to +0x2E of a 0x3F-byte item (link +0x2A and +0x29 zeroed; with the pool flag set the
/// nodes come from the item pool root:6a7f, whose free node is the last one when its type is 0, so a type-0 item is
/// overwritten by the next); DS:94D4 := 0; the key flush root:6a11 (host); the usability 0x17B := the sum of DS:6DB2[k]
/// over the classes k whose level 0x151 + k is above 0 (the old levels are not counted).</item>
/// <item>PoD <c>tpov_006e:1e05(id)</c>: with fewer than 8 members (global byte 0x1F) the record is loaded (pool flag 1),
/// joined (<see cref="PodJoin.Join"/>: an NPC from the file gets the class recalculation), 0x147 |= 0x80, 0x171 :=
/// id, then the portrait <c>CPIC</c> (host).</item>
/// <item>ADDNPC <c>tpov_0040:1c1b(id, morale)</c>: <c>:1e05</c>, then on the current member (DS:9CEE) 0x147 := (morale
/// &gt;&gt; 1) | 0x80 and the stat recalculation <c>tpov_00ec:0ebf</c> (<c>:1c6e</c>), then <c>tpov_00ec:07c0</c>
/// (host).</item>
/// </list>
/// </summary>
public static class PodNpcLoader
{
    public const int RecordSize = 0x1FE, ItemSize = 0x3F, FileItemSize = 0x11, EffectSize = 9;

    /// <summary>PoD DS:6DB2: the usability bit of class 0..6 (<see cref="PodRecalc.ClassItemBits"/>).</summary>
    public const int ClassBits = PodRecalc.ClassItemBits;

    /// <summary>
    /// PoD <c>tpov_006e:1aa3</c> on <paramref name="monster"/> (the content's <c>MON1</c> block; null: the program halts,
    /// here null) with the class bits of <paramref name="ds"/> (DS:6DB2; null: 0x17B left 0). Items and effects are
    /// passed as their file records (any split; joined and re-read in the loader's steps). A short last record reads
    /// past the block (rule (b) heap residue): zero here; a pool node's other bytes are zero.
    /// </summary>
    public static EclCharacter? Load(MonsterData? monster, Func<int, byte>? ds, bool pool = true)
    {
        if (monster?.Record is not { Length: > 0 } cha)
            return null;
        var r = new byte[RecordSize];
        cha.AsSpan(0, Math.Min(cha.Length, RecordSize)).CopyTo(r);
        foreach (int o in (int[])[0x1A7, 0x143, 0x1E3, 0x1E7])
            r.AsSpan(o, 4).Clear();
        var c = new EclCharacter(r, RecordSize, CreatureLayout.Pod);
        byte[] spc = [.. monster.Effects.SelectMany(e => e)];
        if (spc.Length > 0)
            for (int k = 0; k == 0 || k < spc.Length; k += EffectSize) // PoD :1c15-:1c71, a do-while
            {
                var e = new byte[EffectSize];
                spc.AsSpan(k, Math.Min(EffectSize, spc.Length - k)).CopyTo(e);
                e.AsSpan(5, 4).Clear();
                c.Effects.Add(e);
            }
        byte[] itm = [.. monster.Items.SelectMany(i => i)];
        if (itm.Length > 0)
            for (int k = 0; k == 0 || k < itm.Length; k += FileItemSize) // PoD :1d19-:1d9b
            {
                var it = new byte[ItemSize];
                itm.AsSpan(k, Math.Min(FileItemSize, itm.Length - k)).CopyTo(it.AsSpan(0x2E));
                if (pool && c.Items.Count > 0 && c.Items[^1][0x2E] == 0)
                    c.Items[^1] = it; // root:6a7f hands back the free node a type-0 item left
                else
                    c.Items.Add(it);
            }
        r = c.Record;
        r[0x17B] = 0; // PoD :1dbf-:1df8
        for (int k = 0; k < 7; k++)
            if (r[0x151 + k] > 0 && ds is not null)
                r[0x17B] = (byte)(r[0x17B] + ds(ClassBits + k));
        return c;
    }

    /// <summary>
    /// ADDNPC PoD <c>tpov_0040:1c1b(id, morale)</c> with <c>tpov_006e:1e05</c>: <paramref name="load"/> builds monster
    /// <paramref name="id"/> (<see cref="Load"/>; null: nothing joins); returns the NPC that joined, or null. The
    /// program, with eight members already (global 0x1F above 7), still writes 0x147 and runs the stat recalculation
    /// on the current member, which then counts as an NPC (original bug, docs/re/original-bugs.md): with
    /// <paramref name="faithful"/> false nothing happens then.
    /// </summary>
    public static EclCharacter? AddNpc(EclParty party, Span<byte> globals, byte id, byte morale,
        Func<byte, EclCharacter?> load, PodRecalc? recalc, bool faithful = false)
    {
        EclCharacter? npc = null;
        if (globals[0x1F] < 8)                                            // PoD tpov_006e:1e0b
        {
            npc = load(id);
            if (npc is not null)
            {
                PodJoin.Join(party, npc, globals, recalc is null ? null : (Action<EclCharacter>)recalc.Class);
                npc[0x147] |= 0x80;
                npc[0x171] = id;
            }
        }
        if (npc is null && !faithful)
            return null;
        if (party.Current is not { } cur)
            return npc;
        cur[0x147] = (byte)((morale >> 1) | 0x80);                       // PoD tpov_0040:1c4d-:1c61
        recalc?.Stat(cur, (sbyte)globals[0x1B]);                          // PoD tpov_0040:1c6e
        return npc;
    }
}
