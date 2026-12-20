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
    /// <summary>The record byte LOADMON counts (+0xDA, the undead turn index; cok-records.md).</summary>
    public const int Undead = 0xDA;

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
        Host.LoadMonster(monster, count, picture);
        if (Host.State.Monsters.Count > before && Host.State.Monsters[before][Undead] != 0)
            UndeadCount = (UndeadCount + 1) & 0xFF; // a byte in the program
    }

    /// <summary>CLRMON: DS:4B43 (the script PC) += 1 (the VM steps past the opcode), DS:8859 := 0, the monster count, loaded flag, icon slot (8),
    /// money (DS:6B0C, 0x1C bytes) and the treasure list cleared.</summary>
    public void ClearMonsters()
    {
        Host.ClearMonsters();
        UndeadCount = 0;
    }
}
