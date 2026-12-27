using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The Dark Queen of Krynn v1.1's spell unit over Pools' routines (docs/re/dqk-routine-ledger.md "Spells"; addresses are file
// offsets in DQK.EXE). The table entry is always Dark Queen's own (Table[spell]); only the routine is looked up under Pools'
// number. Pinned by tools/scripts/dqk_spell_oracle.py (DqkSpellProgramTests).
public sealed partial class FightSpells
{
    /// <summary>Dark Queen's spells (set by the fight kit and the camp); implies <see cref="Pod"/>.</summary>
    public bool Dqk { get; init; }

    /// <summary>The last id of the spell table DS:27E9 (138 to 140 have no name).</summary>
    public const int DqkLastId = 140;

    /// <summary>Pools' item powers that moved to make room for the deities' spells: Dark Queen's id, Pools' id.</summary>
    public static readonly IReadOnlyDictionary<int, int> DqkMoved = new Dictionary<int, int>
    {
        [127] = 57, [128] = 59, [129] = 60, [130] = 61, [131] = 62, [132] = 63, [133] = 64, [134] = 65, [135] = 95, [136] = 97, [137] = 99,
    };

    /// <summary>The deities' spells (casting class 3) and the spell whose routine each one shares.</summary>
    public static readonly IReadOnlyDictionary<int, int> DqkDeitySpells = new Dictionary<int, int>
    {
        [57] = 6, [59] = 25, [60] = 5, [61] = 43, [62] = 1, [63] = 10, [64] = 9,
    };

    /// <summary>Powers only Dark Queen has: 138 a breath of 1d6 + 9 on the creature last struck, 139 a gaze to stone, 140 the user
    /// turns to stone.</summary>
    public static readonly IReadOnlySet<int> DqkOwn = new HashSet<int> { 138, 139, 140 };

    /// <summary>Pools' ids no routine answers to in Dark Queen.</summary>
    public static readonly IReadOnlySet<int> DqkUnused = new HashSet<int> { 65, 95, 97, 99 };

    /// <summary>The program has a routine for <paramref name="spell"/>: all of 1 to 140 but <see cref="DqkUnused"/>.</summary>
    public static bool DqkModelled(int spell) => spell is >= 1 and <= DqkLastId && !DqkUnused.Contains(spell);

    /// <summary>Pools' number of <paramref name="spell"/>'s routine: the id itself outside Dark Queen; -1 for one that isn't
    /// Pools'. Every test of a Pools id by number goes through this.</summary>
    internal int PodId(int spell) => !Dqk ? spell
        : DqkMoved.TryGetValue(spell, out int old) ? old
        : spell is >= 0 and <= PodLastId && !DqkDeitySpells.ContainsKey(spell) && !DqkUnused.Contains(spell) ? spell : -1;

    private EclMemory? DqkMemory => _fight?.Memory ?? PodMemory;

    /// <summary>Global byte 0x3C: the party is under water.</summary>
    private bool DqkUnderWater => Dqk && DqkMemory is { } m && m.PodGlobals.Length > 0x3B && m.PodGlobals[0x3B] != 0;

    /// <summary>The routine of <paramref name="spell"/> where it is not Pools' as it stands; false: Pools' runs.</summary>
    private bool DqkRoutine(int spell, EclCharacter caster)
    {
        switch (spell)
        {
            case 9 or 64 or 74 or 118 or 124 when DqkUnderWater: // 0x558A6, 0x57817, 0x58D96, 0x59259
                DqkNothingUnderWater(spell, caster);
                return true;
            case 3: // 0x557B8
                DqkCure(spell, 1, 0, Targets.Count > 0);
                return true;
            case 40: // 0x56728: the disease works at once
                Resolve(spell, 0, true, 0, 0, caster);
                if (First is { } sick && EffectHandlers.FindEffect(sick, 0x22) is { } ill)
                    Effects.CallHandler(0x22, sick, ill, false);
                return true;
            case 58: // 0x572EE
                DqkCure(spell, 2, 1, Targets.Count > 0);
                return true;
            case 71: // 0x57733: the god's die is rolled with nobody to heal
                DqkCure(spell, 3, 3, true);
                return true;
            case 51 when DqkUnderWater: // 0x57183: a burst round the aim
                DqkFireball(spell, caster);
                return true;
            case 55 or 86 or 121 when First is { } t && EffectHandlers.FindEffect(t, DqkFreeAction) is not null: // 0x571D1, 0x57EAF, 0x58F4C
                return true;
            case 87 when DqkUnderWater: // 0x57FBB: 1d10, not 3d10
                PodA7DC = 1;
                Resolve(spell, 0, false, PodDamageDice(1, 10), 8, caster);
                return true;
            case 127: // 0x572B9, the potion of speed: a slowness ends, else the resolution
                if (First is not { } fast || !PodRemoveWithLine(fast, 0x2A, spell))
                    Resolve(spell, 0, false, 0, 0, caster);
                return true;
            case 138:
                DqkBreathOnStruck(caster);
                return true;
            case 139:
                DqkStoneGaze(caster, spell);
                return true;
            case 140:
                DqkTurnsToStone(Current ?? caster, spell);
                return true;
        }
        if (DqkDeitySpells.TryGetValue(spell, out int shared))
        {
            PodRoutineAt(PodRoutines[shared], spell, caster);
            return true;
        }
        if (PodId(spell) >= 0)
            return false;
        Diag($"Dark Queen spell {spell}: no routine in the program");
        return true;
    }

    /// <summary>0x5B73B: the burst at the aim after the flight, by spell: rings and picture set. The program's sets are 2 higher: it
    /// loads COMSPR i into slot i + 0x0F (0x4BE70), Pools into i + 0x0D, so they are the same pictures and stand here under Pools' numbers.</summary>
    private (byte Rings, byte Set)? DqkCastBurst(int spell) => spell switch
    {
        0x22 => (1, 0x19),
        0x5B => (1, 0x1A),
        0x2F or 0x73 => (DqkMemory is { } m && m.PodGlobals.Length > 0x21 && m.PodGlobals[0x21] != 0 ? (byte)3 : (byte)2, 0x17),
        0x85 => (2, 0x17),
        0x57 => (DqkUnderWater ? (byte)3 : (byte)2, 0x18),
        0x33 when DqkUnderWater => (2, 0x12), // with the bolt's own sound
        _ => null,
    };

    /// <summary>The effect that keeps slowing, fumbling, dancing and holding off its carrier.</summary>
    private const byte DqkFreeAction = 0x96;

    /// <summary>"No effect under water" (0x0B11C, DS:87C9): the routine ends there.</summary>
    private void DqkNothingUnderWater(int spell, EclCharacter caster) => DqkSay(caster, spell, EffectEvent.Other, NoEffectUnderWater, true);

    /// <summary>The cures: a caster whose god is number 4 (record 0x19B) heals 1d8 more, rolled first; then
    /// <paramref name="dice"/>d8 + <paramref name="bonus"/>.</summary>
    private void DqkCure(int spell, int dice, int bonus, bool godFirst)
    {
        int more = godFirst && Current?[CreatureField.Deity] == 4 ? Dice(1, 8) : 0;
        if (Targets.Count == 0)
            return;
        byte amount = (byte)(Dice(dice, 8) + bonus + more);
        if (First is { } t && PodHealCall(t, amount, 0))
            Event?.Invoke(t, spell, EffectEvent.Healed);
    }

    /// <summary>
    /// 0x56BD9, fireball (47, 115, the wand 133) and a lightning bolt under water (51). Under water fire does nothing; the
    /// lightning there takes everybody within 2 squares of the aim (0x30177). Elsewhere the pick's list stands, outdoors
    /// too, where Pools searches again. (level)d6, or (1d3 x 2 + 1)d6 for the wand, + level for 115; element 9.
    /// </summary>
    private void DqkFireball(int spell, EclCharacter caster)
    {
        bool water = DqkUnderWater;
        if (water && spell != 51)
        {
            DqkNothingUnderWater(spell, caster);
            return;
        }
        PodA7DC = 1;
        byte level = spell == 133 ? (byte)(Dice(1, 3) * 2 + 1) : CasterLevel(spell);
        if (water && _fight?.Geometry is CombatMap map)
        {
            map.PodAreaSearch((sbyte)(byte)Aim.X, (sbyte)(byte)Aim.Y, 2, 0xFF, 1);
            Targets.Clear();
            Targets.AddRange(map.TargetCreatures());
        }
        ushort damage = (ushort)(PodDamageDice(level, 6) + (spell == 0x73 ? level : 0));
        PodResolve(spell, 0, false, damage, 9, caster);
    }

    /// <summary>0x5B3D9: no die is rolled for a target of status 10 (it counts as saved), nor for a carrier of 0x96 against the
    /// slowing spell 55.</summary>
    private bool DqkNoSave(EclCharacter t) => Dqk
        && (t.Pools[0x1ED] == 10 || (Effects.Cells.Spell == 0x37 && EffectHandlers.FindEffect(t, DqkFreeAction) is not null));

    /// <summary>0x5C0ED: a carrier of 0x96 counts as saved against the holding spells 23, 49 and 94 (the die is rolled).</summary>
    private bool DqkHoldFails(EclCharacter t, int spell) =>
        Dqk && spell is 0x17 or 0x31 or 0x5E && EffectHandlers.FindEffect(t, DqkFreeAction) is not null;

    /// <summary>0x56480, past Pools' two diseases: 0xB9, and 0xD7 with its other half 0xAC.</summary>
    private bool DqkCureRot(EclCharacter t, int spell)
    {
        bool cured = PodRemoveWithLine(t, 0xB9, spell);
        if (PodRemoveWithLine(t, 0xD7, spell))
        {
            Effects.RemoveEffect(t, 0xAC);
            cured = true;
        }
        return cured;
    }

    /// <summary>0x5655F, Heal's first half: 0xB9 with a line of its own, then the cure of disease and its line.</summary>
    private void DqkHealDisease(EclCharacter t, int spell)
    {
        if (PodRemoveWithLine(t, 0xB9, spell))
            DqkSay(t, spell, EffectEvent.Other, DiseaseGone, true);
        if (PodCureDisease(t, spell))
            DqkSay(t, spell, EffectEvent.Other, Cured, true);
    }

    /// <summary>0x598A7 (138): 1d6 + 9 with no save on the creature the caster's combat record names (+0x0B). The program first
    /// rolls 1d6 and adds the Strength bonus for a number it never uses; the die stays for the draws' order.</summary>
    private void DqkBreathOnStruck(EclCharacter caster)
    {
        if (!InCombat || F.Record(Current ?? caster).Other is not { } other)
            return;
        _ = Dice(1, 6);
        Effects.PodNonWeaponDamage(other, (ushort)(PodDamageDice(1, 6) + 9), 0, false);
    }

    /// <summary>0x59910 (139): one carrying a mirror (0x48) sends the gaze back to the caster. A failed save (type 1) and
    /// neither 0x7E nor 0x4F: stone.</summary>
    private void DqkStoneGaze(EclCharacter caster, int spell)
    {
        if (First is not { } t)
            return;
        var cur = Current ?? caster;
        if (EffectHandlers.FindEffect(t, 0x48) is not null)
        {
            DqkSay(t, spell, EffectEvent.Other, Reflected, false);
            if (F.Flight is { } fly && _fight?.Geometry is CombatMap map && map.OnMap(cur) && map.OnMap(t))
            {
                var (fx, fy) = map.Position(t);
                var (tx, ty) = map.Position(cur);
                fly(FlightAnimation.Spell(fx, fy, tx, ty));
            }
            t = cur;
        }
        if (!Effects.SavingThrow(t, 1, 0) && EffectHandlers.FindEffect(t, 0x7E) is null && EffectHandlers.FindEffect(t, 0x4F) is null)
            Effects.PodInflictStatus(t, 7, EffectEvent.Stoned, DqkKey(StoneLine));
    }

    /// <summary>0x59A29 (140): the user is stone at once. No class 13, so nothing that watches for a death answers.</summary>
    private void DqkTurnsToStone(EclCharacter c, int spell)
    {
        if (InCombat)
            DqkSay(c, spell, EffectEvent.Other, StoneLine, true);
        if (c.Pools[0x1ED] is 6 or 7 or 8)
            return;
        c.Pools[0x1ED] = 7;
        c.Pools[0x1EE] = 0;
        c.Hp = 0;
        Effects.RemoveEffectsHp0(c);
        if (c.Pools[0x1EE] == 0 && c.Pools[0x1ED] != 10)
            Effects.LeaveMap?.Invoke(c);
    }

    // ---- The draconians' blasts -------------------------------------------------------------------------------------

    /// <summary>
    /// 0x5A2EC, after a routine and at the end of a cast in a fight, and after each resolution: the waiting blasts
    /// (<see cref="EffectHandlers.DqkWaitingBlasts"/>), each kind unless it is running already, so one blast can set off another
    /// kind but not its own again, nor one before it in the same pass (that one goes off after the rest).
    /// </summary>
    public void DqkBlasts()
    {
        if (!Dqk)
            return;
        var running = Effects.DqkBlastRunning;
        for (int kind = 0; kind < 3; kind++)
        {
            var waiting = Effects.DqkWaitingBlasts[kind];
            if (running[kind])
                continue;
            // An empty kind runs too, as the program's: it is shut while the others go off (its own run, s252: Chained_death_blasts).
            running[kind] = true;
            F.DamageFlags = 0;
            for (int i = 0; i < waiting.Count; i++) // the count is read again each time: one may join while they go off
            {
                DqkBlast(kind, waiting[i]);
                waiting[i].Pools[0x1EE] = 0;
                waiting[i].Pools[0x1ED] = 6;
                Effects.LeaveMap?.Invoke(waiting[i]);
            }
            waiting.Clear();
            DqkBlasts();
            running[kind] = false;
        }
    }

    /// <summary>0x097A8: 1d6 on everybody within 1 square whose status is not 10, no save. 0x0993F: spell 87's routine on
    /// everybody within its area (2). 0x09A8B: the dead one casts spell 124 from its own square.</summary>
    private void DqkBlast(int kind, EclCharacter dead)
    {
        if (_fight?.Geometry is not CombatMap map || !map.OnMap(dead))
            return;
        var (x, y) = map.Position(dead);
        DqkSay(dead, 0, EffectEvent.Other, kind == 0 ? ExplodesStop : Explodes, true);
        int spell = kind == 1 ? 0x57 : 0x7C;
        map.PodAreaSearch(x, y, kind == 0 ? 1 : Table[spell].Area & 7, 0xFF, kind == 0 ? map.IconSize(dead) : 1);
        var near = map.TargetCreatures();
        if (kind == 0)
        {
            foreach (var t in near.Skip(1).ToList()) // the first is the dead one itself
                if (t.Pools[0x1ED] != 10)
                    Effects.PodNonWeaponDamage(t, PodDamageDice(1, 6), 0, false);
            return;
        }
        var current = F.Current;
        Aim = (x, y); // the aim and the spell stay as the blast sets them
        Targets.Clear();
        Targets.AddRange(near);
        Effects.Cells.Spell = (byte)spell;
        if (kind == 2)
            F.Current = dead;
        else
            PodBurstAt(2, 0x18, x, y); // hers 0x1A
        try
        {
            if (kind == 2)
                PodRoutine(spell, dead);
            else if (!DqkRoutine(spell, dead)) // called without 0x5C495, so no further blasts of its own
                PodRoutineAt(PodRoutines[PodId(spell)], spell, dead);
        }
        finally
        {
            F.Current = current;
        }
    }

    /// <summary>A handler's burst (0x249BF) on the creature's own square.</summary>
    internal void DqkBurst(EclCharacter c, byte rings, byte set, CombatMap map)
    {
        var (x, y) = map.Position(c);
        PodBurstAt(rings, set, x, y);
    }

    // ---- Who casts what, and at what level ------------------------------------------------------------------------------

    /// <summary>
    /// 0x0B4E0(spell, cap): 6 for one with no cleric or mage level, a ranger below 8 and a knight below 9; else 0 and 3 the
    /// higher of cleric and knight; 1 ranger - 7; 2 the higher of mage (one less with the robe's moon new, one more with it full
    /// and a mage of 6 up) and ranger - 8; 4 (item powers) 12. From an item 6, but for 4. With <paramref name="cap"/> at most 31.
    /// </summary>
    internal static byte DqkCasterLevel(EclCharacter? cur, byte castClass, bool usingItem, bool cap, EclMemory? memory)
    {
        sbyte level = 0;
        if (cur is not null)
        {
            sbyte L(int k) => (sbyte)PodClassLevel(cur, k);
            if (L(0) == 0 && L(5) == 0 && (byte)L(4) < 8 && (byte)L(1) < 9)
                level = 6;
            else
                switch (castClass)
                {
                    case 0 or 3 or 255: // 255, the reversed prayers: the program leaves its level unset (stack residue); a cleric's here
                        level = Math.Max(L(0), L(1));
                        break;
                    case 1:
                        level = (sbyte)Math.Max(L(4) - 7, 0);
                        break;
                    case 2:
                        int moon = EffectHandlers.DqkMoon(cur, memory) switch { 0 => -1, 2 when L(5) > 5 => 1, _ => 0 };
                        level = (sbyte)Math.Max(L(5) + moon, L(4) - 8);
                        break;
                    case 4:
                        level = 12;
                        break;
                }
        }
        if (usingItem && castClass != 4)
            level = 6;
        return (byte)(cap ? Math.Min(level, (sbyte)31) : level);
    }

    /// <summary>The casting level of <paramref name="spell"/> for <paramref name="cur"/>, Pools' or Dark Queen's.</summary>
    private byte PodLevelOf(EclCharacter? cur, int spell, bool cap) =>
        Dqk ? DqkCasterLevel(cur, Table[spell].CastClass, UsingItem, cap, DqkMemory)
            : PodCasterLevel(cur, Table[spell].CastClass, UsingItem, cap);

    // ---- Texts ----------------------------------------------------------------------------------------------------------

    /// <summary>The catalogue key of her text at <paramref name="places"/> in the data segment (DqkTextCatalog.Spells.cs).</summary>
    private static string DqkKey(string places) => string.Join(SotsbEffectTexts.Join, places.Split('+').Select(p => PodEffectTexts.Key("dqk:" + p)));

    private void DqkSay(EclCharacter c, int spell, EffectEvent e, string places, bool pause)
    {
        (PodLineText, PodLinePause) = (DqkKey(places), pause);
        try
        {
            Event?.Invoke(c, spell, e);
        }
        finally
        {
            PodLineText = null;
        }
    }

    /// <summary>The healed line; hers is passed by the routine itself for 36, 131 and 137.</summary>
    private void PodHealedLine(EclCharacter t, int spell)
    {
        if (Dqk && spell is (36 or 131 or 137))
            DqkSay(t, spell, EffectEvent.Healed, IsHealed, false);
        else
            Event?.Invoke(t, spell, EffectEvent.Healed);
    }

    private static string? DqkSpellText(int spell) => DqkSpellLines.TryGetValue(spell, out var places) ? DqkKey(places) : null;

    /// <summary>Her text for a line of Pools' routines, by Pools' address; null: she has none of her own.</summary>
    private static string? DqkLine(string address) => DqkLines.TryGetValue(address, out var places) ? DqkKey(places) : null;

    /// <summary>The text each spell's routine passes to the effect add: places in the data segment, joined where the program puts a
    /// name into "is %s". A spell left out passes none.</summary>
    public static readonly IReadOnlyDictionary<int, string> DqkSpellLines = new Dictionary<int, string>
    {
        [1] = "8798+693f", [2] = "8798+6947", [5] = "879e", [6] = "87aa", [7] = "87aa", [8] = "87b7", [10] = "87f6", [11] = "879e", [14] = "881e",
        [16] = "87aa", [17] = "87aa", [18] = "879e", [19] = "882a", [21] = "8836", [22] = "879e", [23] = "8843", [24] = "884b", [25] = "885d",
        [26] = "879e", [27] = "8798+69d2", [29] = "879e", [30] = "8869", [31] = "8876", [32] = "8882", [33] = "8890", [38] = "88f2",
        [40] = "8798+6abc", [42] = "88fb", [44] = "8929", [45] = "893a", [48] = "8946", [49] = "8843", [50] = "8869", [52] = "87aa", [53] = "87aa",
        [54] = "87aa", [55] = "8950", [57] = "87aa", [59] = "885d", [60] = "879e", [62] = "8798+693f", [63] = "87f6", [69] = "87aa", [73] = "879e",
        [77] = "879e", [78] = "89c8", [79] = "89d5", [80] = "8869", [81] = "87f6", [82] = "89e4", [84] = "89fa", [85] = "8a0a", [86] = "8a17",
        [88] = "87aa", [90] = "8a2b", [94] = "8843", [96] = "8798+69d2", [108] = "8843", [109] = "8a0a", [112] = "87aa", [116] = "8798+6a73",
        [117] = "8798+6cf6", [118] = "8ab3", [119] = "87aa", [120] = "87f6", [121] = "8ac7", [122] = "87aa", [123] = "8ade", [127] = "895a",
        [130] = "8964",
    };

    /// <summary>Her text for each line of Pools' routines, by Pools' address.</summary>
    public static readonly IReadOnlyDictionary<string, string> DqkLines = new Dictionary<string, string>
    {
        ["ds:4025+tpov_00bb:2f02"] = "88b2", ["tpov_00bb:41c7"] = "89b5", ["tpov_00bb:4284"] = "89bf", ["tpov_00e2:1602"] = "0117",
        ["ds:4025+ds:456d"] = "8798+6abc", ["tpov_00bb:3d3a"] = "8971", ["tpov_00bb:3d4e"] = "8985", ["ds:4025+tpov_00bb:4cd9+ds:4203"] = "8a38+69d2",
        ["tpov_00bb:5127"] = "8a42", ["ds:4025+tpov_00bb:51c5"] = "8a4f", ["tpov_00bb:5377"] = "8a5e", ["ds:4025+tpov_00bb:55f9"] = "8a8a",
        ["tpov_00bb:6175"] = "89bf", ["tpov_00bb:54bd"] = "8a69", ["ds:4025+tpov_00bb:57a2"] = "8aa0",
    };

    /// <summary>The lines only her routines have.</summary>
    public static readonly IReadOnlyList<string> DqkOwnLines =
        [NoEffectUnderWater, DiseaseGone, Cured, BlindnessGone, IntellectBack, Reflected, StoneLine, Explodes, ExplodesStop, IsHealed, FumbleSaved];

    private const string NoEffectUnderWater = "87c9", DiseaseGone = "889c", Cured = "88b2", BlindnessGone = "88bb", IntellectBack = "88ce",
        Reflected = "8b0a", StoneLine = "8aa0", Explodes = "0212", ExplodesStop = "0208", IsHealed = "88e0", FumbleSaved = "8a21";
}
