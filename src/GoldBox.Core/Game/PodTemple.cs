using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's temple (unit <c>tpov_004c</c>, reached by COMBAT with $0014 = 1; docs/re/pod-town.md
/// section 7), ported whole. Like SotSB's (<see cref="SotsbTemple"/>) it is <b>free</b>: no price, no pay question.
/// Unlike SotSB's, a cure the member does not need asks the "cast anyway" question (PoD <c>tpov_004c:0000</c>, default
/// No) and runs on Yes; the wound cures check nothing; the list has eleven rows (spell names); a fourth menu word,
/// Repair (<c>tpov_004c:0921</c>), restores the whole party. The routines of other units are seams (as
/// <see cref="PodCampFix"/>'s). Confirmed under emulation: <c>tools/scripts/pod_temple_oracle.py</c>,
/// <c>PodTempleProgramTests</c>.
/// </summary>
public sealed class PodTemple
{
    // PoD record offsets (pod-records.md; the same as PodCampFix's).
    private const int Race = 0xAD, HpMax = 0xB2, Stats = 0x151, StatsMax = 0x15F, Next = 0x1E3, Status = 0x1ED,
        InPlay = 0x1EE, Hp = 0x1FC;

    /// <summary>The top menu (PoD <c>tpov_004c:0b3c</c>): "Heal View Repair Exit".</summary>
    public enum MenuChoice { Heal, View, Repair, Exit }

    /// <summary>The heal list's rows (PoD <c>tpov_004c:062e</c>; each row is the name of spell DS:08CB + row, DS:08CC..08D6
    /// = 0x25 0x27 0x03 0x3A 0x47 0x24 0x43 0x4B 0x2B 0x71 0x66). The list holds eleven rows; the dispatch's twelfth
    /// value (Exit) cannot be picked (Escape leaves).</summary>
    public enum Cure
    {
        Blindness, Disease, CureLight, CureSerious, CureCritical, Heal, Poison, RaiseDead, RemoveCurse, StoneToFlesh,
        Restoration
    }

    /// <summary>The spell whose name each row shows (DS:08CC..08D6).</summary>
    public static readonly byte[] RowSpells = [0x25, 0x27, 0x03, 0x3A, 0x47, 0x24, 0x43, 0x4B, 0x2B, 0x71, 0x66];

    /// <summary>The four disease effects DS:4012..4015 (the same as SotSB's).</summary>
    public static readonly byte[] Diseases = [0x1F, 0x22, 0x2B, 0x2C];

    /// <summary>The texts the entries show (DS strings; the not-needed ones end in the "cast anyway" question).</summary>
    public enum Text
    {
        NotBlind, NotDiseased, Cured, NotPoisoned, CannotBeRaised, NotDead, Gone, NotCursed, NotStone, NotDrained,
        /// <summary>Dark Queen DS:82E4.</summary>
        DoesNotWork
    }

    /// <summary>PoD <c>tpov_00ec:27c1</c>(member, effect).</summary>
    public Func<EclCharacter, byte, bool> HasEffect { get; init; } = (c, id) => c.HasEffect(id);

    /// <summary>PoD <c>tpov_00e2:0104</c>(nil, effect, member); the flag is DS:A7DB (set around the disease and poison
    /// removals).</summary>
    public Action<EclCharacter, byte, bool> RemoveEffect { get; init; } = (c, id, _) =>
    {
        int i = c.Effects.FindIndex(e => e[0] == id);
        if (i >= 0)
            c.Effects.RemoveAt(i);
    };

    /// <summary>PoD <c>tpov_00e2:186e</c>(member, k): a recalculation of kind k.</summary>
    public Action<EclCharacter, int> Recalc { get; init; } = (_, _) => { };

    /// <summary>PoD <c>tpov_00e2:212c</c>(0, n, member): the heal.</summary>
    public Action<EclCharacter, int> HealHp { get; init; } = (_, _) => { };

    /// <summary>PoD <c>tpov_00e2:1374</c>(sides, count): count draws of Random(sides) + 1, a byte.</summary>
    public Func<int, int, int> Dice { get; init; } = (_, n) => n;

    /// <summary>A spell's routine through the dispatcher with DS:AD3B = member and DS:A7D5 = the spell (Raise Dead 0x4B by
    /// [DS:AC6A], Restoration 0x66 by [DS:ACD6], Resurrection 0x69 by [DS:ACE2]).</summary>
    public Action<EclCharacter, byte> CastSpell { get; init; } = (_, _) => { };

    /// <summary>PoD <c>tpov_00bb:3336</c> with DS:AD3B = member: Remove Curse's routine.</summary>
    public Action<EclCharacter> RemoveCurseRoutine { get; init; } = _ => { };

    /// <summary>PoD <c>tpov_004c:0000</c>: the member's name and the text, then the yes / no question (DS:2577, default No);
    /// true for Yes.</summary>
    public Func<EclCharacter, Text, bool> Ask { get; init; } = (_, _) => false;

    /// <summary>PoD <c>tpov_00ec:0084</c>(member, text, 0, 1): the member's line, no question.</summary>
    public Action<EclCharacter, Text> Say { get; init; } = (_, _) => { };

    /// <summary>Runs the heal list's row on the member (PoD <c>tpov_004c:062e</c>'s dispatch).</summary>
    public void Run(Cure cure, EclCharacter c)
    {
        switch (cure)
        {
            case Cure.Blindness: Blindness(c); break;
            case Cure.Disease: Disease(c); break;
            case Cure.CureLight: Wounds(c, 1); break;
            case Cure.CureSerious: Wounds(c, 2); break;
            case Cure.CureCritical: Wounds(c, 3); break;
            case Cure.Heal: Wounds(c, 4); break;
            case Cure.Poison: Poison(c); break;
            case Cure.RaiseDead: RaiseDead(c); break;
            case Cure.RemoveCurse: RemoveCurse(c); break;
            case Cure.StoneToFlesh: StoneToFlesh(c); break;
            case Cure.Restoration: Restoration(c); break;
        }
    }

    /// <summary>PoD <c>tpov_004c:0053</c>: without effect 0x21 the question; with it (or on Yes) 0x21 removed (flag 0).</summary>
    public void Blindness(EclCharacter c)
    {
        if (!HasEffect(c, PodCampFix.Blind) && !Ask(c, Text.NotBlind))
            return;
        RemoveEffect(c, PodCampFix.Blind, false);
    }

    /// <summary>PoD <c>tpov_004c:00c4</c>: with any of the four diseases, all four removed under the lock and the
    /// recalculation 0, "cured"; else "not diseased" (no question).</summary>
    public void Disease(EclCharacter c)
    {
        if (!DiseasesOf(c).Any(d => HasEffect(c, d)))
        {
            Say(c, Text.NotDiseased);
            return;
        }
        foreach (byte d in DiseasesOf(c))
            RemoveEffect(c, d, true);
        Recalc(c, 0);
        Say(c, Text.Cured);
    }

    /// <summary>Dark Queen 0x4CAA0's diseases.</summary>
    public static readonly byte[] DqkDiseases = [0x22, 0x2B, 0xAC, 0xD7, 0xB9, 0x2C, 0x03];

    /// <summary>The diseases of a member's game.</summary>
    public static byte[] DiseasesOf(EclCharacter c) => c.PoolsRecord.IsDqk ? DqkDiseases : Diseases;

    /// <summary>PoD <c>tpov_004c:0199</c>(kind): 1d8, 2d8 + 1, 3d8 + 3 (bytes) healed with no test of the member's state;
    /// Heal (4): max HP 0xB2 − HP 0x1FC − 1d4 (0 when HP + the roll is above max HP), then 0x21 and 0x44 removed and
    /// the recalculations 1 and 2.</summary>
    public void Wounds(EclCharacter c, int kind)
    {
        switch (kind)
        {
            case 1: HealHp(c, (byte)Dice(8, 1)); break;
            case 2: HealHp(c, (byte)(Dice(8, 2) + 1)); break;
            case 3: HealHp(c, (byte)(Dice(8, 3) + 3)); break;
            case 4:
                int roll = (byte)Dice(4, 1);
                int amount = c.HpMax < c.Hp + roll ? 0 : c.HpMax - c.Hp - roll; // the program's byte; int for wide HP
                HealHp(c, amount);
                RemoveEffect(c, PodCampFix.Blind, false);
                RemoveEffect(c, PodCampFix.Enfeebled, false);
                Recalc(c, 1);
                Recalc(c, 2);
                break;
        }
    }

    /// <summary>PoD <c>tpov_004c:02fd</c>: a member with status 6 or 1 and race byte 0xAD ≥ 1 (signed) gets Raise Dead's
    /// routine (0x4B). Otherwise the question: race below 1 "cannot be raised", else status other than 8 "not dead",
    /// else "gone"; a Yes changes nothing (the routine still needs the dead state).</summary>
    public void RaiseDead(EclCharacter c)
    {
        bool dead = c.Pools[Status] is 6 or 1, notGone = c.Pools[Status] != 8, noRace = c.Pools.IsElfOrBelow;
        bool yes = true;
        if (!dead || noRace)
            yes = Ask(c, noRace ? Text.CannotBeRaised : notGone ? Text.NotDead : Text.Gone);
        if (yes && dead && !noRace && notGone)
            CastSpell(c, PodCampFix.RaiseDead);
    }

    /// <summary>PoD <c>tpov_004c:03de</c>: with effect 0x37, HP 0 becomes 1, 0x37, 0x16, 0x0F removed under the lock, in
    /// play 1, status 0; without it the question, and nothing on Yes.</summary>
    public void Poison(EclCharacter c)
    {
        bool poisoned = HasEffect(c, PodCampFix.Poisoned);
        if (!poisoned)
        {
            Ask(c, Text.NotPoisoned);
            return;
        }
        CurePoison(c);
    }

    private void CurePoison(EclCharacter c)
    {
        if (c.Hp == 0)
            c.Hp = 1;
        RemoveEffect(c, PodCampFix.Poisoned, true);
        RemoveEffect(c, PodCampFix.SlowPoison2, true);
        RemoveEffect(c, PodCampFix.SlowPoison1, true);
        c.Pools[InPlay] = 1;
        c.Pools[Status] = 0;
    }

    /// <summary>PoD <c>tpov_004c:04b0</c>: a cursed item (+0x36 ≠ 0; the walk stops at the first) or effect 0x24 runs
    /// Remove Curse's routine; else the question, and the routine on Yes.</summary>
    public void RemoveCurse(EclCharacter c)
    {
        bool cursed = c.Items.Any(it => it[0x36] != 0);
        if (!cursed && !HasEffect(c, PodCampFix.Accursed) && !Ask(c, Text.NotCursed))
            return;
        RemoveCurseRoutine(c);
    }

    /// <summary>PoD <c>tpov_004c:054e</c>: status 7 becomes 0, in play 1, HP 1; else the question, and nothing on Yes.</summary>
    public void StoneToFlesh(EclCharacter c)
    {
        if (c.Pools[Status] != 7)
        {
            Ask(c, Text.NotStone);
            return;
        }
        if (c.PoolsRecord.IsDqk && DqkItems.Statue(c)) // 0x4CDD4: the item keeps him stone
        {
            Say(c, Text.DoesNotWork);
            return;
        }
        c.Pools[Status] = 0;
        c.Pools[InPlay] = 1;
        c.Hp = 1;
    }

    /// <summary>Any of the seven ability bytes 0x151.. below its maximum 0x15F.. (unsigned).</summary>
    private static bool Drained(EclCharacter c)
    {
        for (int k = 0; k <= 6; k++)
            if (c.Pools[Stats + k] < c.Pools[StatsMax + k])
                return true;
        return false;
    }

    /// <summary>PoD <c>tpov_004c:05a9</c>: a drained member (an ability below its maximum) gets Restoration's routine
    /// (0x66); else the question, and the routine on Yes.</summary>
    public void Restoration(EclCharacter c)
    {
        if (!Drained(c) && !Ask(c, Text.NotDrained))
            return;
        CastSpell(c, PodCampFix.Restoration);
    }

    /// <summary>The bound on Repair's Restoration loop. The program casts Restoration until no ability is below its maximum
    /// and would hang when the routine cannot raise one; the engine stops after this many casts (a machine artifact:
    /// the routine raises an ability each time it runs).</summary>
    public const int RestorationLimit = 64;

    /// <summary>
    /// Repair (PoD <c>tpov_004c:0921</c>), for each member of the party list (DS:9CF2, link +0x1E3): 0x44, 0x21 and the
    /// four diseases removed (flag 0); poisoned (0x37): the poison cure of <see cref="Poison"/>; status 6 and race byte
    /// ≠ 0: Resurrection's routine (0x69); status 7: status 0, in play 1 (HP left); Restoration's routine while an
    /// ability is below its maximum; the recalculations 0..5; HP := max HP unless status 8; status 4 becomes 0, in play 1.
    /// <paramref name="rule"/> picks the game's variant (<see cref="Shell.Rules1992.RepairRule"/>: TotSF also leaves a dead
    /// member's HP alone); null is PoD's.
    /// </summary>
    public void Repair(IEnumerable<EclCharacter> party, Shell.Rules1992.RepairRule? rule = null)
    {
        rule ??= Shell.Rules1992.RepairRule.Pod;
        foreach (EclCharacter c in party)
        {
            bool locked = c.PoolsRecord.IsDqk; // 0x4D1AA sets the lock DS:B184 around these too
            RemoveEffect(c, PodCampFix.Enfeebled, locked);
            RemoveEffect(c, PodCampFix.Blind, locked);
            foreach (byte d in DiseasesOf(c))
                RemoveEffect(c, d, locked);
            if (HasEffect(c, PodCampFix.Poisoned))
                CurePoison(c);
            if (c.Pools[Status] == 6 && !c.Pools.IsElf)
                CastSpell(c, PodCampFix.Resurrection);
            if (c.Pools[Status] == 7)
            {
                c.Pools[Status] = 0;
                c.Pools[InPlay] = 1;
            }
            for (int n = 0; n < RestorationLimit && Drained(c); n++)
                CastSpell(c, PodCampFix.Restoration);
            for (int k = 0; k <= 5; k++)
                Recalc(c, k);
            if (rule.RestoresHp(c.Pools[Status]))
                c.Hp = c.HpMax;
            if (c.Pools[Status] == 4)
            {
                c.Pools[Status] = 0;
                c.Pools[InPlay] = 1;
            }
        }
    }

    /// <summary>The statuses the heal works on (PoD <c>tpov_00e2:212c</c>'s set constant at CS:210C, 0x33: 0, 1, 4, 5).</summary>
    public static bool Healable(byte status) => status is 0 or 1 or 4 or 5;

    /// <summary>
    /// PoD <c>tpov_00e2:212c</c>(flag, amount, member): the heal. Only for a status in {0, 1, 4, 5}, and with
    /// <paramref name="flag"/> ≠ 0 only below max HP: HP 0x1FC + amount, at most max HP 0xB2; out of play (0x1EE = 0),
    /// status 5 becomes 4, and status 4 becomes 0 with in play 1 unless the screen DS:880C is 5 (the fight). Returns
    /// whether it healed. <b>Original bug, fixed</b> (docs/re/original-bugs.md): the program adds in a byte, so HP +
    /// amount above 255 wraps before the cap (a member at 250 of 255 HP healed by 10 drops to 4); the engine adds
    /// without the wrap. <paramref name="asProgram"/> keeps the wrap.
    /// </summary>
    public static bool HealRoutine(EclCharacter c, int flag, int amount, int screen, bool asProgram = false)
    {
        if (!Healable(c.Pools[Status]) || (flag != 0 && c.Hp >= c.HpMax) || (flag == 0 && EffectHandlers.DqkRefusesHeal(c)))
            return false;
        int hp = c.Hp + (asProgram ? (byte)amount : amount);
        if (asProgram)
            hp &= 0xFF;
        c.Hp = Math.Min(hp, c.HpMax);
        if (c.Pools[InPlay] == 0)
        {
            if (c.Pools[Status] == 5)
                c.Pools[Status] = 4;
            if (c.Pools[Status] == 4 && screen != 5)
            {
                c.Pools[Status] = 0;
                c.Pools[InPlay] = 1;
            }
        }
        return true;
    }
}
