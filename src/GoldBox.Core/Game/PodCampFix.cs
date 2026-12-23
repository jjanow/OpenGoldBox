using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's own FIX on PoD's records (<c>tpov_006b:26f2</c> and its nested routines; read in
/// docs/re/cotab-fix.md "PoD's FIX", ported in docs/re/pod-camp.md section 6). Two rounds: the first heals from the
/// okay clerics' cure slots and casts the curing spells, the second casts the curing spells still needed. The
/// routines of other units are seams. The program's faults are fixed (docs/re/original-bugs.md, "Pools of Darkness
/// (camp FIX)"); <see cref="AsProgram"/> keeps them (the oracle's comparison).
/// </summary>
public sealed class PodCampFix(PodCampRest rest)
{
    public PodCampRest Rest { get; } = rest;

    /// <summary>Keep the program's faults (pool kept at the capacity, the blindness cure on the current character and
    /// never spent, the remove-curse routine for the curse, the second round's Raise Dead count cleared).</summary>
    public bool AsProgram { get; init; }

    // PoD record offsets (docs/re/cotab-fix.md "PoD's FIX").
    private const int Wisdom = 0x15, Constitution = 0x19, Race = 0xAD, HpMax = 0xB2, Known = 0xB2, HpRolled = 0x17C,
        Levels = 0x151, Highest = 0x15F, Status = 0x1ED, InPlay = 0x1EE, Hp = 0x1FC;

    private const int ClericSlot = 0x17C, Druid2 = 0x187, Mage3 = 0x191, Mage4 = 0x192, Mage6 = 0x194;

    /// <summary>Spell ids (PoD's spell-name table).</summary>
    public const byte CureLight = 3, Heal = 36, CureBlindness = 37, RemoveCurse = 43, CureSerious = 58,
        NeutralizePoison = 67, CureCritical = 71, RaiseDead = 75, MageRemoveCurse = 89, Restoration = 0x66,
        Resurrection = 105, StoneToFlesh = 113;

    /// <summary>Effects: blind 0x21, accursed 0x24, poisoned 0x37, slow poison 0x0F / 0x16, enfeebled 0x44.</summary>
    public const byte Blind = 0x21, Accursed = 0x24, Poisoned = 0x37, SlowPoison1 = 0x0F, SlowPoison2 = 0x16, Enfeebled = 0x44;

    /// <summary>FIX's seven member messages (texts at <c>tpov_006b:203f</c>..<c>:20ba</c>).</summary>
    public enum Message { Healed, Flesh, PoisonCured, Resurrected, Raised, CurseLifted, SightRestored }

    /// <summary>PoD <c>tpov_00ec:27c1</c>(member, effect): the member has the effect.</summary>
    public Func<EclCharacter, byte, bool> HasEffect { get; init; } = (c, id) => c.HasEffect(id);

    /// <summary>PoD <c>tpov_00e2:0104</c>(nil, effect, member): the first record of the effect removed; the flag is
    /// DS:A7DB (set around the poison removals): while set, PoD tpov_007c @00a0 (the add-effect step of the effect
    /// handlers) adds nothing and returns 0, so a removal handler cannot put an effect back (read s176).</summary>
    public Action<EclCharacter, byte, bool> RemoveEffect { get; init; } = (c, id, _) =>
    {
        int i = c.Effects.FindIndex(e => e[0] == id);
        if (i >= 0)
            c.Effects.RemoveAt(i);
    };

    /// <summary>The spell dispatcher [DS:ACD6] with DS:AD3B = member and DS:A7D5 = 0x66 (Restoration).</summary>
    public Action<EclCharacter> CastRestoration { get; init; } = _ => { };

    /// <summary>Told true before and false after each of FIX's two rests (Dark Queen 0x47280: green fire does not burn in them).</summary>
    public Action<bool> Quiet { get; init; } = _ => { };

    /// <summary>PoD <c>tpov_00bb:3336</c> on DS:AD3B = member (the Remove Curse spell's routine).</summary>
    public Action<EclCharacter> RemoveCurseRoutine { get; init; } = _ => { };

    /// <summary>PoD <c>tpov_00e2:186e</c>(member, k), called with k = 1 then 2 after Heal (a recalculation: PodRecalc.Abilities, wired in PodHostScreens.Temple.cs).</summary>
    public Action<EclCharacter, int> Recalc { get; init; } = (_, _) => { };

    /// <summary>A member message (its name and text, <c>tpov_00ec:1b08</c>(1, 10): the pause).</summary>
    public Action<EclCharacter, Message> Said { get; init; } = (_, _) => { };

    /// <summary>PoD <c>tpov_00e2:212c</c>(0, n, member): heals n HP; true when it took.</summary>
    public Func<EclCharacter, int, bool> HealHp { get; init; } = (_, _) => false;

    /// <summary>PoD <c>tpov_00e2:1374</c>(count, sides).</summary>
    public Func<int, int, int> Dice { get; init; } = (_, _) => 1;

    /// <summary>The party list and the screen redrawn (<c>tpov_00ec:07c0</c>, <c>:301c</c>).</summary>
    public Action Redraw { get; init; } = () => { };

    /// <summary>The current character DS:9CEE (the program's blindness cure lands there).</summary>
    public Func<EclCharacter?> Current { get; init; } = () => null;

    /// <summary>The frame words of 26f2 (named by what they count).</summary>
    public sealed class Counts
    {
        public int Pool, Dice1, Dice4, Dice5, Dice6;
        public int Resurrection, RaiseDead, RemoveCurse, CureBlindness, Heal, NeutralizePoison, StoneToFlesh, Restoration;
        public int NeedDead, NeedCursed, NeedBlind, NeedEnfeebled, NeedPoisoned, NeedStoned, NeedDrained;
    }

    private IList<EclCharacter> Party => Rest.Memory.Party?.Members ?? [];

    /// <summary>PoD <c>tpov_006b:187f</c>(member): okay = status 0x1ED is 0.</summary>
    public static bool Okay(EclCharacter c) => c.PoolsRecord[Status] == 0;

    private static byte Slot(EclCharacter c, int level) => c.PoolsRecord[ClericSlot + level];

    private static bool Knows(EclCharacter c, int spell) => c.PoolsRecord[Known + spell] != 0;

    /// <summary>
    /// PoD <c>tpov_006b:26f2</c>(var interrupted). Nothing when the area forbids magic (global byte 1) or the missing HP
    /// sum (<see cref="Missing"/>) is 0. Else the capacity and counts (<see cref="Capacity"/>), the rest time kept and
    /// set (<see cref="RestTime"/>), the rest without display and with DS:AE64 (<see cref="PodCampRest.Fix"/>);
    /// interrupted: true. Else the dice, the cures, the HP, the redraw, the rest time back; the second round: needs,
    /// spells and time, the rest (interrupted: true, the rest time not put back), the cures, the redraw, the rest time
    /// back. Returns whether a rest was interrupted.
    /// </summary>
    public bool Run(ICampRestUi ui)
    {
        if (Rest.Memory.PodGlobals[1] != 0)
            return false;
        var n = new Counts();
        if (Missing() == 0)
            return false;
        Capacity(n);
        var kept = (ushort[])Rest.State.RestTime.Clone();
        RestTime(n);
        if (QuietRest(ui))
            return true;
        if (!AsProgram)
            n.Pool = 0; // fixed: the pool starts at 0 before the dice
        RollDice(n);
        Cures(n);
        HandOut(n);
        Redraw();
        kept.CopyTo(Rest.State.RestTime, 0);
        Needs(n);
        SecondRound(n);
        if (QuietRest(ui))
            return true;
        Cures(n);
        Redraw();
        kept.CopyTo(Rest.State.RestTime, 0);
        return false;
    }

    private bool QuietRest(ICampRestUi ui)
    {
        Rest.Fix = true;
        Quiet(true);
        try
        {
            return Rest.Run(ui, display: false);
        }
        finally
        {
            Quiet(false);
            Rest.Fix = false;
        }
    }

    /// <summary>PoD <c>tpov_006b:1b34</c>: Σ (max HP − HP) over the party, 16-bit signed (no status test).</summary>
    public short Missing()
    {
        short sum = 0;
        foreach (var c in Party)
            sum += (short)(c.HpMax - c.Hp);
        return sum;
    }

    /// <summary>
    /// PoD <c>tpov_006b:189f</c>: per okay member, the capacity (added to the pool) 9 per level 1 slot when it knows
    /// Cure Light Wounds, 17 per level 4 (Cure Serious), 27 per level 5 (Cure Critical), 50 per level 6 (Heal, which also
    /// counts the level 6 slots as Heals); the counts from the slots of each known spell's level: Neutralize Poison (4),
    /// Raise Dead (5), Remove Curse (3, and the magic-user's level 3 for 89), Stone to Flesh (magic-user 6), Cure
    /// Blindness (3), Resurrection (6).
    /// </summary>
    public void Capacity(Counts n)
    {
        int cap = 0;
        foreach (var c in Party)
        {
            if (!Okay(c))
                continue;
            PodRecordView r = c.Record;
            if (Knows(c, CureLight))
                cap += Slot(c, 1) * 9;
            if (Knows(c, CureSerious))
                cap += Slot(c, 4) * 17;
            if (Knows(c, CureCritical))
                cap += Slot(c, 5) * 27;
            if (Knows(c, Heal))
            {
                cap += Slot(c, 6) * 50;
                n.Heal += Slot(c, 6);
            }
            if (Knows(c, NeutralizePoison))
                n.NeutralizePoison += Slot(c, 4);
            if (Knows(c, RaiseDead))
                n.RaiseDead += Slot(c, 5);
            if (Knows(c, RemoveCurse))
                n.RemoveCurse += Slot(c, 3);
            if (Knows(c, MageRemoveCurse))
                n.RemoveCurse += r[r.IsDqk ? Mage4 : Mage3]; // Dark Queen's spell 89 is a level 4 mage spell
            if (Knows(c, StoneToFlesh))
                n.StoneToFlesh += r[Mage6];
            if (Knows(c, CureBlindness))
                n.CureBlindness += Slot(c, 3);
            if (Knows(c, Resurrection))
                n.Resurrection += Slot(c, r.IsDqk ? 7 : 6); // level 7 in Dark Queen (original-bugs.md)
        }
        n.Pool = (ushort)(n.Pool + cap);
    }

    /// <summary>
    /// PoD <c>tpov_006b:1b93</c>: per okay member with Wisdom above 3 the dice counts (level 1 + druid level 2, 4, 5, 6)
    /// and its minutes (15, 30, 60, 75, 90 per slot); a member that does not qualify keeps the minutes of the one before
    /// (the program's locals; with the maximum taken this changes nothing). The longest minutes, divided by (pool div
    /// missing) when the missing HP (unsigned) are below the pool, go into hours, ten minutes and minutes.
    /// </summary>
    public void RestTime(Counts n)
    {
        n.Dice1 = n.Dice4 = n.Dice5 = n.Dice6 = 0;
        ushort a = 0, b = 0, cc = 0, d = 0, e = 0, most = 0;
        foreach (var c in Party)
        {
            PodRecordView r = c.Record;
            if (Okay(c) && r[Wisdom] > 3)
            {
                n.Dice1 += Slot(c, 1);
                a = (ushort)(Slot(c, 1) * 15);
                n.Dice1 += r[Druid2];
                b = (ushort)(r[Druid2] * 30);
                n.Dice4 += Slot(c, 4);
                cc = (ushort)(Slot(c, 4) * 60);
                n.Dice5 += Slot(c, 5);
                d = (ushort)(Slot(c, 5) * 75);
                n.Dice6 += Slot(c, 6);
                e = (ushort)(Slot(c, 6) * 90);
            }
            ushort sum = (ushort)(a + b + cc + d + e);
            if (sum > most)
                most = sum;
        }
        ushort missing = (ushort)Missing();
        if (missing < (ushort)n.Pool)
            most = (ushort)(most / ((ushort)n.Pool / missing));
        SetRestTime(most);
    }

    private void SetRestTime(ushort minutes)
    {
        var t = Rest.State.RestTime;
        t[CampTime.Hours] = (ushort)(minutes / 60);
        t[CampTime.TenMinutes] = (ushort)(minutes % 60 / 10);
        t[CampTime.Minutes] = (ushort)(minutes % 10);
    }

    /// <summary>PoD <c>tpov_006b:1a4e</c>: 1d8 per level 1 count, 2d8+1 per level 4, 3d8+3 per level 5, 4d8+3 per level 6,
    /// added to the pool (each roll's low byte; the loop counts are bytes).</summary>
    public void RollDice(Counts n)
    {
        int sum = 0;
        void Roll(int count, int dice, int plus)
        {
            byte k = (byte)count;
            for (int i = 1; k != 0 && i <= k; i++)
                sum += (byte)Dice(dice, 8) + plus;
        }
        Roll(n.Dice1, 1, 0);
        Roll(n.Dice4, 2, 1);
        Roll(n.Dice5, 3, 3);
        Roll(n.Dice6, 4, 3);
        n.Pool = (ushort)(n.Pool + sum);
    }

    /// <summary>PoD <c>tpov_006b:1f85</c>: per member below its maximum, n = min(missing, pool); n &gt; 0 and the heal took
    /// (and n ≤ pool): pool − n.</summary>
    public void HandOut(Counts n)
    {
        foreach (var c in Party)
        {
            PodRecordView r = c.Record;
            if (c.Hp >= c.HpMax)
                continue;
            int k = c.HpMax - c.Hp;
            if ((ushort)n.Pool < k)
                k = (ushort)n.Pool;
            if (k != 0 && HealHp(c, k) && k <= (ushort)n.Pool)
                n.Pool -= k;
        }
    }

    /// <summary>PoD <c>tpov_006b:1807</c>(member): Σ (highest − current level) over the seven classes where the current is
    /// below (a byte).</summary>
    public static byte Drained(EclCharacter c)
    {
        byte sum = 0;
        for (int i = 0; i < 7; i++)
            if (c.PoolsRecord[Levels + i] < c.PoolsRecord[Highest + i])
                sum += (byte)(c.PoolsRecord[Highest + i] - c.PoolsRecord[Levels + i]);
        return sum;
    }

    /// <summary>PoD <c>tpov_006b:25bd</c>: the needs over every member (no status test): drained levels, dead (status 6)
    /// with race byte above 0 (signed), stoned (7), accursed, poisoned, enfeebled (else blind).</summary>
    public void Needs(Counts n)
    {
        n.NeedDrained = n.NeedDead = n.NeedCursed = n.NeedBlind = n.NeedEnfeebled = n.NeedPoisoned = n.NeedStoned = 0;
        foreach (var c in Party)
        {
            PodRecordView r = c.Record;
            n.NeedDrained += Drained(c);
            if (r[Status] == 6 && !r.IsElfOrBelow)
                n.NeedDead++;
            if (r[Status] == 7 && !(r.IsDqk && DqkItems.Statue(c)))
                n.NeedStoned++;
            if (HasEffect(c, Accursed))
                n.NeedCursed++;
            if (HasEffect(c, Poisoned))
                n.NeedPoisoned++;
            if (HasEffect(c, Enfeebled))
                n.NeedEnfeebled++;
            else if (HasEffect(c, Blind))
                n.NeedBlind++;
        }
    }

    /// <summary>
    /// PoD <c>tpov_006b:1d63</c>: per okay member, added to what is left with no known-spell test: Restoration and
    /// Resurrection += level 7 slots, Heal += 6, Stone to Flesh += magic-user 6, Raise Dead += 5, Neutralize Poison += 4,
    /// Remove Curse += magic-user 4 + level 3, Cure Blindness += 3. Minutes Σ weight × min(need, spells): drained 105,
    /// dead / Resurrection 105, enfeebled 90, stoned 90; with no Resurrection, dead / Raise Dead 75 (the program then
    /// clears the Raise Dead count: fixed, the count is kept); poisoned 60, blind 45, cursed 45.
    /// </summary>
    public void SecondRound(Counts n)
    {
        foreach (var c in Party)
        {
            if (!Okay(c))
                continue;
            PodRecordView r = c.Record;
            n.Restoration += Slot(c, 7);
            n.Resurrection += Slot(c, 7);
            n.Heal += Slot(c, 6);
            n.StoneToFlesh += r[Mage6];
            n.RaiseDead += Slot(c, 5);
            n.NeutralizePoison += Slot(c, 4);
            n.RemoveCurse += r[Mage4];
            n.RemoveCurse += Slot(c, 3);
            n.CureBlindness += Slot(c, 3);
        }
        static int Min(int a, int b) => Math.Min((ushort)a, (ushort)b); // PoD tpov_00aa:3c48: unsigned words (jae)
        int t = Min(n.NeedStoned, n.StoneToFlesh) * 90 + Min(n.NeedEnfeebled, n.Heal) * 90 +
                Min(n.NeedDead, n.Resurrection) * 105 + Min(n.NeedDrained, n.Restoration) * 105;
        if ((ushort)n.Resurrection == 0)
        {
            t += Min(n.NeedDead, n.RaiseDead) * 75;
            if (AsProgram)
                n.RaiseDead = 0;
        }
        t += Min(n.NeedPoisoned, n.NeutralizePoison) * 60 + Min(n.NeedBlind, n.CureBlindness) * 45 +
             Min(n.NeedCursed, n.RemoveCurse) * 45;
        SetRestTime((ushort)t);
    }

    /// <summary>
    /// PoD <c>tpov_006b:20c8</c>: per member in party order (docs/re/cotab-fix.md "PoD's FIX" step 7): (a) Restorations
    /// while drained; (b) Heal on the enfeebled (0x44 off, blindness off, healed message, Recalc 1 and 2); (c) Stone to
    /// Flesh on status 7; (d) Neutralize Poison on the poisoned (HP 0 → 1, 0x37, 0x16, 0x0F off); (e) Resurrection, else
    /// Raise Dead (Constitution − 1 and the HP loss) on the dead with a race byte; (f) Remove Curse on the accursed;
    /// (g) unless (b) ran, Cure Blindness on the blind. Each count above 0 (unsigned) and spent per cure.
    /// </summary>
    public void Cures(Counts n)
    {
        foreach (var c in Party)
        {
            PodRecordView r = c.Record;
            bool healed = false;
            while (Drained(c) > 0 && (ushort)n.Restoration > 0)
            {
                CastRestoration(c);
                n.Restoration--;
            }
            if ((ushort)n.Heal > 0 && HasEffect(c, Enfeebled))
            {
                RemoveEffect(c, Enfeebled, false);
                if (HasEffect(c, Blind))
                    RemoveEffect(c, Blind, false);
                healed = true;
                Said(c, Message.Healed);
                n.Heal--;
                Recalc(c, 1);
                Recalc(c, 2);
            }
            if ((ushort)n.StoneToFlesh > 0 && r[Status] == 7 && !(r.IsDqk && DqkItems.Statue(c)))
            {
                r[Status] = 0;
                r[InPlay] = 1;
                c.Hp = 1;
                Said(c, Message.Flesh);
                n.StoneToFlesh--;
            }
            if ((ushort)n.NeutralizePoison > 0 && HasEffect(c, Poisoned))
            {
                if (c.Hp == 0)
                    c.Hp = 1;
                RemoveEffect(c, Poisoned, true);
                RemoveEffect(c, SlowPoison2, true);
                RemoveEffect(c, SlowPoison1, true);
                r[InPlay] = 1;
                r[Status] = 0;
                Said(c, Message.PoisonCured);
                n.NeutralizePoison--;
            }
            if (((ushort)n.Resurrection > 0 || (ushort)n.RaiseDead > 0) && r[Status] == 6 && !r.IsElf)
            {
                RemoveEffect(c, Poisoned, true);
                c.Hp = 1;
                r[Status] = 0;
                r[InPlay] = 1;
                if ((ushort)n.Resurrection > 0)
                {
                    n.RaiseDead = 0;
                    Said(c, Message.Resurrected);
                    n.Resurrection--;
                }
                else
                {
                    Raise(c);
                    Said(c, Message.Raised);
                    n.RaiseDead--;
                }
            }
            if ((ushort)n.RemoveCurse > 0 && HasEffect(c, Accursed))
            {
                if (AsProgram)
                    RemoveCurseRoutine(c);
                else
                    RemoveEffect(c, Accursed, false); // fixed: the curse it looked for
                Said(c, Message.CurseLifted);
                n.RemoveCurse--;
            }
            if (!healed && (ushort)n.CureBlindness > 0 && HasEffect(c, Blind))
            {
                var who = AsProgram ? Current() : c; // fixed: the blind member, not DS:9CEE
                if (who is not null)
                {
                    RemoveEffect(who, Blind, false);
                    Said(who, Message.SightRestored);
                }
                if (!AsProgram)
                    n.CureBlindness--; // fixed: one cure per spell
            }
        }
    }

    /// <summary>
    /// Raise Dead's cost (<c>tpov_006b:2388</c>..<c>:24c1</c>): Constitution − 1 when above 0; then from Constitution 14
    /// on: d = max HP − rolled HP (0 unless above), divided by the level sum when that is above 0 (fighter, paladin and
    /// ranger levels, classes 2..4, × (Con − 14); others × 2 from Con 16, × 1 below; byte arithmetic); max HP − d when
    /// Con is below 17 or a class 2, 3 or 4 level is set.
    /// </summary>
    private static void Raise(EclCharacter c)
    {
        PodRecordView r = c.Record;
        if (r[Constitution] > 0)
            r[Constitution]--;
        int d = Math.Max(0, c.HpMax - c.HpRolled);
        if (r[Constitution] < 14)
            return;
        byte sum = 0;
        for (int i = 0; i < 7; i++)
        {
            byte lv = r[Levels + i];
            if (lv == 0)
                continue;
            if (i is 2 or 3 or 4 || (i == 1 && r.IsDqk)) // the Dark Queen's knight too
                sum += (byte)(lv * (r[Constitution] - 14));
            else if (r[Constitution] > 15)
                sum += (byte)(lv * 2);
            else
                sum += lv;
        }
        if (sum > 0)
            d /= sum;
        if (r[Constitution] < 17 || r[Levels + 2] > 0 || r[Levels + 4] > 0 || r[Levels + 3] > 0 || (r.IsDqk && r[Levels + 1] > 0))
            c.HpMax -= d;
    }
}
