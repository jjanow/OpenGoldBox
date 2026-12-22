using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls out of SotSB's temple entries (unit <c>tpov_006c</c>): the Client draws and runs them, the oracle
/// test logs them as <c>sotsb_temple_oracle.py</c> traps them.</summary>
public interface ISotsbTempleCalls
{
    /// <summary><c>tpov_0151:28c8</c>: the member carries an effect of this id.</summary>
    bool HasEffect(EclCharacter c, byte id);
    /// <summary><c>tpov_0145:00a6</c>(nil, id, creature): the first effect of the id goes, its handler run;
    /// <paramref name="locked"/> is DS:87DC (1 around the removals that must not re-add, as Curse's lock).</summary>
    void RemoveEffect(EclCharacter c, byte id, bool locked);
    /// <summary><c>tpov_0145:16c0</c>(kind, creature): the ability recalculation of one kind (0, 1, 2).</summary>
    void Abilities(EclCharacter c, int kind);
    /// <summary><c>tpov_0151:2141</c>: the stat recalculation (<see cref="SotsbRecalc"/>).</summary>
    void Recalculate(EclCharacter c);
    /// <summary><c>tpov_0113:376b</c> with DS:8C67 = the member: Remove Curse's spell routine.</summary>
    void RemoveCurse(EclCharacter c);
    /// <summary><c>tpov_0151:173f</c>(1, row, text, creature): the member's name and a text in the text box, a pause.</summary>
    void Message(EclCharacter c, SotsbTemple.Said text, int row);
}

/// <summary>
/// Secret of the Silver Blades v1.30's temple (<c>tpov_006c</c>, docs/re/sotsb-town.md section 5), ported whole. Unlike PoR's
/// and Curse's it is **free**: no prices, no pay question, no "cure anyway" question; eleven rows (the cures, then
/// Exit). Confirmed under emulation: <c>tools/scripts/sotsb_temple_oracle.py</c>, <c>SotsbTempleProgramTests</c>.
/// </summary>
public sealed class SotsbTemple(Func<int, int> random, ISotsbTempleCalls calls)
{
    /// <summary>
    /// [Test seam] The program's way where the engine fixes original bugs (docs/re/original-bugs.md, as Curse's
    /// <see cref="CotabVenues"/>): Heal's amount wraps near full HP (fixed: no less than 0); Heal's disease removals run
    /// without the effect lock (fixed: locked, as the disease entry); Raise Dead keeps the permanent Constitution
    /// (fixed: it drops by one with the current one); Raise Dead's max HP rule (fixed: <see cref="RaiseDeadMaxHp"/>).
    /// The oracle test sets it.
    /// </summary>
    public bool AsProgram { get; init; }

    /// <summary>The ability recalculation's class table DS:4CA9 (<see cref="SotsbAbilities"/>), for the fixed Raise
    /// Dead's max HP; null: max HP is left as it is.</summary>
    public byte[]? ClassLevels { get; init; }

    /// <summary>The rows of the heal list <c>tpov_006c:09c5</c> (names DS:0123 + 41·k, k = 1..11).</summary>
    public enum Cure
    {
        Blindness = 0, Disease = 1, CureLight = 2, CureSerious = 3, CureCritical = 4, Heal = 5, Poison = 6,
        RaiseDead = 7, RemoveCurse = 8, StoneToFlesh = 9, Exit = 10,
    }

    /// <summary>The texts the entries show (CS strings of <c>tpov_006c</c>; DS:0142 "is cured").</summary>
    public enum Said
    {
        NotBlind, CanSee, NotDiseased, Cured, Healed, MustBeRaised, Stonemason, NotHere, NoNeed, FullyHealed,
        NotDead, CannotBeRaised, Resurrected, NoLongerPoisoned, NotPoisoned, CurseLifted, NotCursed, StoneCured,
        NotStoned,
    }

    /// <summary>The program's row count with Exit; the list shows only the first ten (<c>tpov_016b:18f5(list, 10)</c>, DOSBox-X s156):
    /// row 10's branch is never reached.</summary>
    public const int Rows = 11;

    /// <summary>The four disease effects DS:1B3E–1B41 (the disease entry and Heal read DS:1B3D + k, k = 1..4).</summary>
    public static readonly byte[] Diseases = [0x1F, 0x22, 0x2B, 0x2C];

    private static readonly CreatureRef Hp = CreatureField.Hp, HpMax = CreatureField.HpMax, Status = CreatureField.Status,
        InPlay = CreatureField.InPlay, Race = CreatureField.Race, Con = CreatureField.Abilities + 4,
        ConPermanent = CreatureField.AbilitiesPermanent + 4, HpRolled = CreatureField.HpRolled,
        Levels = CreatureField.Levels, LevelAtChange = CreatureField.LevelAtChange;

    /// <summary>The dice <c>tpov_0145:11c6</c>(sides, count): count draws of Random(sides) + 1.</summary>
    private int Dice(int sides, int count)
    {
        int n = 0;
        for (int i = 0; i < count; i++)
            n += random(sides) + 1;
        return n;
    }

    /// <summary>Runs the row's entry on the member (Exit: nothing).</summary>
    public void Run(Cure cure, EclCharacter c)
    {
        switch (cure)
        {
            case Cure.Blindness: Blindness(c); break;
            case Cure.Disease: Disease(c); break;
            case Cure.CureLight: Heal(c, 1); break;
            case Cure.CureSerious: Heal(c, 2); break;
            case Cure.CureCritical: Heal(c, 3); break;
            case Cure.Heal: Heal(c, 4); break;
            case Cure.Poison: Poison(c); break;
            case Cure.RaiseDead: RaiseDead(c); break;
            case Cure.RemoveCurse: RemoveCurse(c); break;
            case Cure.StoneToFlesh: StoneToFlesh(c); break;
        }
    }

    /// <summary>
    /// The 1992 temple's REPAIR on SotSB's records (backlog step 18b merge step 8; docs/re/rules-1992.md section 1): free,
    /// every member at once, PoD's steps with SotSB's own entries: blindness 0x21 and the four diseases removed where
    /// present (the ability recalculation 0 after the diseases), poisoned (0x37): the poison entry, dead (status 6):
    /// Raise Dead's entry, stoned (7): Stone to Flesh's, then HP := max HP where <paramref name="rule"/> restores it and
    /// an unconscious member (4) back in play. The entries say their own lines. PoD's Restoration step is left out:
    /// SotSB's temple has no such entry.
    /// </summary>
    public void Repair(IEnumerable<EclCharacter> party, Shell.Rules1992.RepairRule rule)
    {
        foreach (var c in party)
        {
            if (calls.HasEffect(c, 0x21))
                calls.RemoveEffect(c, 0x21, false);
            if (Diseases.Any(d => calls.HasEffect(c, d)))
            {
                foreach (var d in Diseases)
                    calls.RemoveEffect(c, d, true);
                calls.Abilities(c, 0);
            }
            if (calls.HasEffect(c, 0x37))
                Poison(c);
            if (c[Status] == 6)
                RaiseDead(c);
            if (c[Status] == 7)
                StoneToFlesh(c);
            if (rule.RestoresHp(c[Status]))
                c.Hp = c.HpMax;
            if (c[Status] == 4)
            {
                c[Status] = 0;
                c[InPlay] = 1;
            }
        }
    }

    /// <summary><c>:0016</c>: effect 0x21 removed (no lock): "can see!" on row 10, else "is not blind".</summary>
    public void Blindness(EclCharacter c)
    {
        if (calls.HasEffect(c, 0x21))
        {
            calls.RemoveEffect(c, 0x21, false);
            calls.Message(c, Said.CanSee, 10);
        }
        else
            calls.Message(c, Said.NotBlind, 10);
    }

    /// <summary><c>:00a3</c>: with any of the four diseases, every one of them removed under the lock, then the ability
    /// recalculation 0: "is cured"; else "is not Diseased".</summary>
    public void Disease(EclCharacter c)
    {
        if (!Diseases.Any(d => calls.HasEffect(c, d)))
        {
            calls.Message(c, Said.NotDiseased, 0);
            return;
        }
        foreach (var d in Diseases)
            calls.RemoveEffect(c, d, true);
        calls.Abilities(c, 0);
        calls.Message(c, Said.Cured, 0);
    }

    /// <summary>
    /// <c>:0201(kind)</c>: the cure-wounds rows (1d8, 2d8 + 1, 3d8 + 3) and Heal (4: up to max HP − 1d4, then blindness
    /// 0x21, feeblemind 0x44 and the four diseases removed). Dead (6), stoned (7) and gone (8) members get their line and
    /// no heal; a member at full HP rolls nothing ("has no need of healing"). Heal's removals show "is cured" first, and
    /// below full HP turn the line into "is fully healed"; the ability recalculations 1 and 2 follow. Then the heal
    /// <c>tpov_0145:21bf</c> with flag 0 (<see cref="EffectHandlers.SotsbRestoreHitPoints"/>), unless at full HP.
    /// </summary>
    public void Heal(EclCharacter c, int kind)
    {
        var said = Said.Healed;
        bool full = false, removed = false;
        int amount = 0;
        if (c[Status] == 6)
        {
            kind = 0;
            said = Said.MustBeRaised;
        }
        if (c[Status] == 7)
        {
            kind = 0;
            said = Said.Stonemason;
        }
        if (c[Status] == 8)
        {
            kind = 0;
            said = Said.NotHere;
        }
        if (c.Hp == c.HpMax)
        {
            full = true;
            said = Said.NoNeed;
        }
        switch (kind)
        {
            case 1 when !full: amount = Dice(8, 1); break;
            case 2 when !full: amount = Dice(8, 2) + 1; break;
            case 3 when !full: amount = Dice(8, 3) + 3; break;
            case 4:
                if (!full)
                {
                    int left = c.HpMax - c.Hp - (byte)Dice(4, 1);
                    amount = AsProgram ? (byte)left : Math.Max(0, left);
                }
                foreach (var id in (byte[])[0x21, 0x44, .. Diseases])
                    if (calls.HasEffect(c, id))
                    {
                        calls.RemoveEffect(c, id, !AsProgram && Diseases.Contains(id));
                        removed = true;
                    }
                if (removed)
                    calls.Message(c, Said.Cured, 0);
                if (!full && removed)
                    said = Said.FullyHealed;
                calls.Abilities(c, 1);
                calls.Abilities(c, 2);
                break;
        }
        // kind 0 (dead, stoned, gone) heals with an amount the program never set (a stack byte); the heal refuses those
        // statuses (6, 7, 8 are outside its set), so it changes nothing
        if (!full && kind != 0)
            HealHp(c, AsProgram ? (byte)amount : amount, AsProgram);
        calls.Message(c, said, 0);
    }

    /// <summary><c>tpov_0145:21bf</c>(0, amount, c), the heal on SotSB's offsets. The program adds in a byte (original
    /// bug "Heal past 255", fixed: the engine adds in int); <paramref name="asProgram"/> keeps the wrap.</summary>
    private static void HealHp(EclCharacter c, int amount, bool asProgram)
    {
        if (!EffectHandlers.HealableStatus.Contains(c[Status]))
            return;
        c.Hp = asProgram ? (byte)(c.Hp + amount) : c.Hp + amount;
        if (c.Hp > c.HpMax)
            c.Hp = c.HpMax;
        if (c[InPlay] == 0)
        {
            if (c[Status] == 5)
                c[Status] = 4;
            if (c[Status] == 4)
            {
                c[Status] = 0;
                c[InPlay] = 1;
            }
        }
    }

    /// <summary>
    /// <c>:04c7</c>: only a dead member (6); an elf (race 1) "cannot be raised". Otherwise "is ressurected": effect 0x37
    /// removed under the lock, HP 1, status 0, in play 1, the current Constitution (0x19) − 1 when above 0; then, for a
    /// Constitution above 13, the max HP above the rolled HP (0x70 − 0x131, 0 when not above) is divided by the sum over
    /// the class levels 0x111–0x118 (eight bytes: the eighth is the first old level, the program's) of (Con − 14) × level
    /// for classes 2–4 and level (Con below 16) or 2 × level for the others, and taken off max HP unless the Constitution
    /// is above 16, the class-2 level is 0 or less and that level is not above 0xEF; the stat recalculation follows
    /// (read again s171, sotsb13). The rule is PoR's and Curse's: it matches no rule of the game. <b>Original bug, fixed
    /// as Curse's (user, s61):</b> max HP loses what the lost point gave by SotSB's own Constitution rule
    /// (<see cref="RaiseDeadMaxHp"/>); <see cref="AsProgram"/> keeps the program's rule.
    /// </summary>
    public void RaiseDead(EclCharacter c)
    {
        if (c[Status] != 6)
        {
            calls.Message(c, Said.NotDead, 0);
            return;
        }
        if (c[Race] == 1)
        {
            calls.Message(c, Said.CannotBeRaised, 0);
            return;
        }
        calls.RemoveEffect(c, 0x37, true);
        c.Hp = 1;
        c[Status] = 0;
        c[InPlay] = 1;
        byte oldCon = c[Con];
        if (c[Con] != 0)
            c[Con]--;
        if (!AsProgram && c[ConPermanent] != 0)
            c[ConPermanent]--; // original bug fixed: the program keeps the permanent score (a later recalculation gives the point back)
        if (!AsProgram)
        {
            RaiseDeadMaxHp(c, oldCon, ClassLevels);
            if (c[Con] > 13)
                calls.Recalculate(c);
            calls.Message(c, Said.Resurrected, 0);
            return;
        }
        byte bonus = c.HpRolled < c.HpMax ? (byte)(c.HpMax - c.HpRolled) : (byte)0;
        if (c[Con] > 13)
        {
            byte sum = 0;
            int levels = c.OffsetOf(Levels);
            for (int i = 0; i <= 7; i++)
            {
                sbyte lvl = (sbyte)c[levels + i];
                if (lvl <= 0)
                    continue;
                if (i is 2 or 3 or 4)
                    sum = (byte)(sum + (sbyte)(c[Con] - 14) * lvl);
                else if (c[Con] < 16)
                    sum = (byte)(sum + lvl);
                else
                    sum = (byte)(sum + lvl * 2);
            }
            if (sum != 0)
                bonus = (byte)(bonus / sum);
            sbyte fighter = (sbyte)c[levels + 2];
            if (c[Con] < 17 || fighter > 0 || (sbyte)c[LevelAtChange] < fighter)
                c.HpMax = (byte)(c.HpMax - bonus);
            calls.Recalculate(c);
        }
        calls.Message(c, Said.Resurrected, 0);
    }

    /// <summary>
    /// The fixed Raise Dead's max HP (temple and camp FIX): max HP loses what the point from <paramref name="oldCon"/> to
    /// the current Constitution gave by SotSB's own rule (<see cref="SotsbAbilities.ConstitutionHitPoints"/>, the
    /// class table DS:4CA9), never below 1. Without the table (or with no class level) max HP is left as it is.
    /// </summary>
    internal static void RaiseDeadMaxHp(EclCharacter c, byte oldCon, byte[]? classLevels)
    {
        if (SotsbAbilities.ConstitutionHitPoints(c, oldCon, classLevels) is { } before
            && SotsbAbilities.ConstitutionHitPoints(c, c[Con], classLevels) is { } after && before > after)
            c.HpMax = Math.Max(1, c.HpMax - (before - after));
    }

    /// <summary><c>:0732</c>: with effect 0x37, HP 0 becomes 1, then 0x37, 0x16 and 0x0F removed under the lock, in play
    /// 1, status 0: "is no longer poisoned"; else "is not poisoned".</summary>
    public void Poison(EclCharacter c)
    {
        if (!calls.HasEffect(c, 0x37))
        {
            calls.Message(c, Said.NotPoisoned, 0);
            return;
        }
        if (c.Hp == 0)
            c.Hp = 1;
        calls.RemoveEffect(c, 0x37, true);
        calls.RemoveEffect(c, 0x16, true);
        calls.RemoveEffect(c, 0x0F, true);
        c[InPlay] = 1;
        c[Status] = 0;
        calls.Message(c, Said.NoLongerPoisoned, 0);
    }

    /// <summary><c>:0846</c>: a cursed item (+0x36 set) or effect 0x24: Remove Curse's spell routine
    /// <c>tpov_0113:376b</c> on the member, "rejoices. The curse has been lifted!"; else "is not cursed".</summary>
    public void RemoveCurse(EclCharacter c)
    {
        if (!c.Items.Any(it => it.Length > 0x36 && it[0x36] != 0) && !calls.HasEffect(c, 0x24))
        {
            calls.Message(c, Said.NotCursed, 0);
            return;
        }
        calls.RemoveCurse(c);
        calls.Message(c, Said.CurseLifted, 0);
    }

    /// <summary><c>:092b</c>: a stoned member (7) gets status 0, in play 1, HP 1.</summary>
    public void StoneToFlesh(EclCharacter c)
    {
        if (c[Status] == 7)
        {
            c[Status] = 0;
            c[InPlay] = 1;
            c.Hp = 1;
            calls.Message(c, Said.StoneCured, 0);
        }
        else
            calls.Message(c, Said.NotStoned, 0);
    }
}
