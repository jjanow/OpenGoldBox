using GoldBox.Core.Game;

namespace GoldBox.Core.Ecl;

/// <summary>
/// CoK's LOADMON (<c>tpov_003e:0465</c>) and CLRMON (<c>tpov_003e:12fe</c>) on top of the shared encounter host
/// (docs/re/cok-ecl.md sections 7.12 and 7.14). The steps are Curse's (<see cref="EncounterHost.LoadMonster"/>: the cap
/// of 63, count 0 read as 1, the CPIC icon into the next slot, copies with their lists reversed, the slot on +0x137);
/// CoK adds the undead count DS:8859 and reads its difficulty word $4CF4 as 1–5 (SotSB's is 0–4) with SotSB's scaling
/// (<see cref="DifficultyRules.ScaleMonster"/>, the same HP · (n + 1) &gt;&gt; 2 on +0x197 / +0x62 when +0x18A = 1).
/// Checked against the program by <c>tools/scripts/cok_ecl_monster_oracle.py</c> (CokEclMonsterProgramTests).
/// </summary>
public sealed class CokEclMonsters(EncounterHost host)
{
    /// <summary>The record byte LOADMON counts (CoK +0xDA, the undead turn index; cok-records.md).</summary>
    public static readonly CreatureField Undead = CreatureField.UndeadTurnIndex;

    public EncounterHost Host { get; } = host;

    /// <summary>DS:8859: how many LOADMONs since the last CLRMON loaded an undead monster (one per LOADMON, not per
    /// copy; read by turning, <c>tpov_0088:1518</c>).</summary>
    public int UndeadCount { get; set; }

    /// <summary>
    /// The difficulty word $4CF4 (globals +0x3E8; tpov_009a:2272's menu writes 1–5) as the shared level: 1 Novice ..
    /// 5 Champion. 0 and anything above 5 scale nothing in the program (LOADMON tests 1–5); they map outside the
    /// five levels, which <see cref="DifficultyRules.ScaleMonster"/> leaves alone.
    /// </summary>
    public static DifficultyLevel Level(ushort word) => (DifficultyLevel)(word - 1);

    /// <summary>LOADMON v1 monster, v2 count, v3 picture: the shared load, then DS:8859 += 1 when the loaded record
    /// has +0xDA ≠ 0 (nothing when the cap of 63 stopped the load).</summary>
    public void LoadMonster(ushort monster, ushort count, ushort picture)
    {
        int before = Host.State.Monsters.Count;
        Host.LoadMonsterShared(monster, count, picture);
        if (Host.State.Monsters.Count > before && Host.State.Monsters[before][CreatureField.UndeadTurnIndex] != 0)
            UndeadCount = (UndeadCount + 1) & 0xFF; // a byte in the program
    }

    /// <summary>CLRMON: DS:4B43 (the script PC) += 1 (the VM steps past the opcode), DS:8859 := 0, the monster count, loaded flag, icon slot (8),
    /// money (DS:6B0C, 0x1C bytes) and the treasure list cleared.</summary>
    public void ClearMonsters()
    {
        Host.State.Clear();
        UndeadCount = 0;
    }

    /// <summary>The record size CoK's loader allocates (GetMem 0x199, <c>tpov_004e:0437</c>).</summary>
    public const int RecordSize = 0x199;

    /// <summary>
    /// CoK's monster loader <c>tpov_004e:0437</c> → <c>tpov_009e:161b</c>(record, id) (Curse's <c>tpov_00a1:329c</c>
    /// with CoK's offsets, read s220): the MON block (disk DS:5782) copied as 0x199 bytes (a missing block: a message
    /// and the program quits, <c>root:6140</c>; null here), the list pointers +0x143/+0x145, +0xE3/+0xE5 and
    /// +0x17F..+0x186 zeroed, then with DS:5884 = 1 the SPC block as 9-byte effects (next +5) and the ITM block as
    /// 0x3F-byte items (next +0x2A). No rolls. <paramref name="layout"/>: CoK's when not given. <paramref name="monster"/> is the content's record and its item and
    /// effect lists (<see cref="IEncounterData.Monster"/>). HP (+0x197 current, +0x62 maximum) is stored as the block
    /// has it.
    /// </summary>
    public static EclCharacter? Load(MonsterData? monster, CreatureLayout? layout = null)
    {
        if (monster?.Record is not { Length: > 0 } block)
            return null;
        // (b) heap residue: a block shorter than 0x199 bytes makes the program copy past its end; zero here.
        layout ??= CreatureLayout.Cok;
        var record = new byte[layout.RecordSize];
        block.AsSpan(0, Math.Min(block.Length, record.Length)).CopyTo(record);
        foreach (var pointer in (CreatureField[])[CreatureField.ItemListPointer, CreatureField.EffectListPointer, CreatureField.NextPointer, CreatureField.CombatPointer])
            Array.Clear(record, layout.Offset(pointer), 4);
        var c = new EclCharacter(record, record.Length, layout);
        c.Effects.AddRange(Chain(monster.Effects, EclCharacter.EffectRecordSize, 5));
        c.Items.AddRange(Chain(monster.Items, EclCharacter.ItemRecordSize, 0x2A));
        return c;
    }

    /// <summary>The loader's chain: the block's bytes cut into records of <paramref name="size"/> (a partial last one
    /// zero-filled, (b) heap residue), each next pointer (4 bytes at <paramref name="link"/>) zeroed.</summary>
    private static IEnumerable<byte[]> Chain(IReadOnlyList<byte[]> parts, int size, int link)
    {
        var bytes = parts.SelectMany(p => p).ToArray();
        for (int o = 0; o < bytes.Length; o += size)
        {
            var r = new byte[size];
            bytes.AsSpan(o, Math.Min(size, bytes.Length - o)).CopyTo(r);
            r.AsSpan(link, 4).Clear();
            yield return r;
        }
    }
}
