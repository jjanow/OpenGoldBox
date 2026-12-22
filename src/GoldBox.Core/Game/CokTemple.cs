using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The calls out of CoK's temple entries (GAME.OVR unit <c>tpov_0044</c>). Display calls are the Client's; the effect
/// calls are seams to CoK's effect engine (units <c>tpov_00db</c> / <c>tpov_00e6</c> / <c>tpov_00ba</c>, other lanes),
/// as <c>cok_temple_oracle.py</c> traps them.
/// </summary>
public interface ICokTempleCalls
{
    /// <summary><c>tpov_00e6:1883</c>(pause, 0, text, member): the member's name and a text; pause false for the
    /// condition-absent text (<c>:0045</c>), true for the cured text after payment.</summary>
    void MemberMessage(EclCharacter c, CokTemple.Cure cure, bool paid, bool refused);
    /// <summary><c>tpov_00fd:177f</c>: the yes / no question; true for Y.</summary>
    bool YesNo(CokTemple.Asked question, CokTemple.Cure cure);
    /// <summary><c>tpov_00e6:196a</c>: the text box cleared.</summary>
    void ClearBox();
    /// <summary><c>root:56bc</c>: the price line (the cure's name, the price in steel).</summary>
    void PriceText(CokTemple.Cure cure, ushort price);
    /// <summary><c>tpov_00e6:1827</c>: the not-enough-money message.</summary>
    void NoMoney();
    /// <summary><c>tpov_00e6:2447</c>(var node, id, member): whether the member has effect <paramref name="id"/>.</summary>
    bool HasEffect(EclCharacter c, byte id);
    /// <summary><c>tpov_00db:01e9</c>(0, 0, id, member) with the effect lock DS:6B38 as given.</summary>
    void RemoveEffect(EclCharacter c, byte id, bool locked);
    /// <summary><c>tpov_00db:1743</c>(n, member): an ability recalculation (0 Strength after the disease cure, 1 Intelligence and 2 Wisdom after Heal).</summary>
    void Recalculate(EclCharacter c, int which);
    /// <summary><c>tpov_00db:21ea</c>(0, n, member): hit points restored. The program's amount is a byte; the fixed
    /// Heal's can be above 255 on a member with more hit points (int HP, backlog step 20).</summary>
    void RestoreHitPoints(EclCharacter c, int amount);
    /// <summary><c>tpov_00ba:35f5</c> with DS:6FEB := the member: the Remove Curse spell routine.</summary>
    void RemoveCurse(EclCharacter c);
    /// <summary><c>tpov_00db:1216</c>(sides, count): the dice.</summary>
    byte Dice(int sides, int count);
}

/// <summary>
/// Champions of Krynn v1.2's temple heal entries (GAME.OVR <c>tpov_0044</c>, docs/re/cok-items.md section 7). The
/// shape is Curse's (<see cref="CotabVenues"/>) on CoK's record (status 0x188, in play 0x189, HP 0x197, max HP 0x62,
/// rolled HP 0x11B, Constitution 0x19, levels 0xF9..0x100, race 0x5A), prices half of Curse's in steel, the effect
/// lock DS:6B38, and two changes: Raise Dead refuses a member of race 0 or 1 (signed byte below 2, with its own text)
/// and the poison cure sets HP 1 when 0 and puts the member back in play (status 0). Confirmed under emulation:
/// <c>tools/scripts/cok_temple_oracle.py</c>, <c>CokTempleProgramTests</c>. Original bugs fixed (docs/re/original-bugs.md;
/// <see cref="AsProgram"/> keeps the program's way): Heal removes the diseases
/// without the lock; Raise Dead keeps the permanent Constitution and takes max HP by PoR's rule (see RaiseDead); a pool worth more than 65535 steel keeps only 16 bits after paying (<see cref="CokShop.Pay"/>).
/// </summary>
public sealed class CokTemple(ICokTempleCalls calls)
{
    /// <summary>The ten heal rows (<c>tpov_0044:0be1</c>; the list's row k calls the entry below).</summary>
    public enum Cure
    {
        Blindness = 0, Disease = 1, CureLight = 2, CureSerious = 3, CureCritical = 4, Heal = 5, Poison = 6,
        RaiseDead = 7, RemoveCurse = 8, StoneToFlesh = 9,
    }

    /// <summary>The yes / no questions.</summary>
    public enum Asked { CureAnyway, Pay }

    /// <summary>DS:01C6..01CB, read through DS:01C5 + k (k = 1..6): the six diseases (the same ids as Curse's).</summary>
    public static readonly byte[] Diseases = [0x1F, 0x22, 0x2B, 0x2C, 0x32, 0x39];

    public const int Status = 0x188, InPlay = 0x189, Hp = 0x197, HpMax = 0x62, HpRolled = 0x11B, Con = 0x19,
        ConPermanent = 0x18, Levels = 0xF9, LevelAtChange = 0xD7, Race = 0x5A, ItemCursed = 0x36;

    /// <summary>[Test seam] The program's way for the bugs fixed here (see the class summary).</summary>
    public bool AsProgram { get; init; }

    /// <summary>CoK's class table DS:3903 (<see cref="CokAbilities.ClassLevels"/>) for the fixed Raise Dead's max HP;
    /// null (a module without it): max HP is left as it is (rule (b)).</summary>
    public byte[]? ClassLevels { get; init; }

    /// <summary>Prices in steel (the immediates the entries pass to <c>:00f2</c>).</summary>
    public static ushort Price(Cure cure) => cure switch
    {
        Cure.Blindness or Cure.Disease or Cure.Poison => 500,
        Cure.CureLight => 50,
        Cure.CureSerious => 175,
        Cure.CureCritical => 300,
        Cure.Heal => 2500,
        Cure.RaiseDead => 2750,
        Cure.RemoveCurse => 1750,
        Cure.StoneToFlesh => 1000,
        _ => throw new ArgumentOutOfRangeException(nameof(cure)),
    };

    /// <summary>
    /// The entry's test before the questions: blindness 0x21; any disease; poison 0x37; Raise Dead status 6 or 1 and
    /// race (signed) 2 or more; Remove Curse an item with cursed 0x36 set, else effect 0x24; Stone to Flesh status 7.
    /// The wound cures and Heal have none.
    /// </summary>
    public bool Applies(Cure cure, EclCharacter c) => cure switch
    {
        Cure.Blindness => calls.HasEffect(c, 0x21),
        Cure.Disease => Diseases.Select(d => calls.HasEffect(c, d)).ToArray().Any(x => x),
        Cure.Poison => calls.HasEffect(c, 0x37),
        Cure.RaiseDead => Dead(c) && !RaceRefused(c),
        Cure.RemoveCurse => c.Items.Any(i => i[ItemCursed] != 0) || calls.HasEffect(c, 0x24),
        Cure.StoneToFlesh => c.Record[Status] == 7,
        _ => true,
    };

    private static bool Dead(EclCharacter c) => c.Record[Status] is 6 or 1;
    private static bool RaceRefused(EclCharacter c) => (sbyte)c.Record[Race] < 2;

    /// <summary>
    /// One heal entry on the current member <paramref name="c"/>. Without the condition: <c>:0045</c> (the text, the
    /// cure-anyway question, the box cleared); Raise Dead shows its race text when the race refuses. On yes (or with the
    /// condition) the pay question <c>:00f2</c> (<see cref="Pay"/>); once paid, the effect. Returns whether it was paid.
    /// </summary>
    public bool Run(Cure cure, EclCharacter c, uint[] pool)
    {
        var r = c.Record;
        bool applies = Applies(cure, c);
        if (cure is not (Cure.CureLight or Cure.CureSerious or Cure.CureCritical or Cure.Heal) && !applies)
        {
            calls.MemberMessage(c, cure, false, cure == Cure.RaiseDead && RaceRefused(c));
            bool anyway = calls.YesNo(Asked.CureAnyway, cure);
            calls.ClearBox();
            if (!anyway)
                return false;
        }
        if (!Pay(cure, c, pool))
            return false;
        switch (cure)
        {
            case Cure.Blindness: // :027f, no lock
                calls.RemoveEffect(c, 0x21, false);
                break;
            case Cure.Disease: // :0323: lock, the six, the recalculation (0), unlock
                foreach (var d in Diseases)
                    calls.RemoveEffect(c, d, true);
                calls.Recalculate(c, 0);
                break;
            case Cure.CureLight: // :044c(1..3): 1d8, 2d8 + 1, 3d8 + 3
                calls.RestoreHitPoints(c, calls.Dice(8, 1));
                break;
            case Cure.CureSerious:
                calls.RestoreHitPoints(c, (byte)(calls.Dice(8, 2) + 1));
                break;
            case Cure.CureCritical:
                calls.RestoreHitPoints(c, (byte)(calls.Dice(8, 3) + 3));
                break;
            case Cure.Heal:
                Heal(c);
                break;
            case Cure.Poison: // :0924
                if (applies)
                    CurePoison(c);
                break;
            case Cure.RaiseDead:
                if (applies)
                    RaiseDead(c);
                break;
            case Cure.RemoveCurse: // :0a44: DS:6FEB := the member, tpov_00ba:35f5
                calls.RemoveCurse(c);
                break;
            case Cure.StoneToFlesh: // :0b32
                if (r[Status] == 7)
                    StoneToFlesh(c);
                break;
        }
        return true;
    }

    /// <summary>The poison entry's effect (<c>:0924</c>, poisoned): HP 1 when 0; 0x37, 0x16, 0x0F removed under the
    /// lock; in play 1, status 0.</summary>
    private void CurePoison(EclCharacter c)
    {
        if (c.Hp == 0)
            c.Hp = 1;
        calls.RemoveEffect(c, 0x37, true);
        calls.RemoveEffect(c, 0x16, true);
        calls.RemoveEffect(c, 0x0F, true);
        c.Record[InPlay] = 1;
        c.Record[Status] = 0;
    }

    /// <summary>Stone to Flesh's effect (<c>:0b32</c>, status 7): status 0, in play 1, HP 1.</summary>
    private static void StoneToFlesh(EclCharacter c)
    {
        c.Record[Status] = 0;
        c.Record[InPlay] = 1;
        c.Hp = 1;
    }

    /// <summary>
    /// The 1992 temple's REPAIR on CoK's records (backlog step 18b merge step 8; docs/re/rules-1992.md section 1; CoK's
    /// program has no REPAIR): free, every member at once, PoD's steps with CoK's own entries (no payment, no question,
    /// no message): blindness 0x21 removed (<c>:027f</c>); any of the six diseases: all six under the lock and the
    /// recalculation 0 (<c>:0323</c>); poisoned (0x37): the poison entry's effect (<c>:0924</c>); dead (status 6 or 1)
    /// and of a race Raise Dead takes (0x5A signed 2 or more): Raise Dead's effect (<c>:0688</c>); stoned (7): Stone to
    /// Flesh's (<c>:0b32</c>); then HP := max HP where <paramref name="rule"/> restores it (int HP) and an unconscious
    /// member (4) back in play. PoD's Restoration step has no CoK temple entry (ten heal rows, none restores levels).
    /// </summary>
    public void Repair(IEnumerable<EclCharacter> party, Shell.Rules1992.RepairRule rule)
    {
        foreach (var c in party)
        {
            var r = c.Record;
            if (Applies(Cure.Blindness, c))
                calls.RemoveEffect(c, 0x21, false);
            if (Applies(Cure.Disease, c))
            {
                foreach (var d in Diseases)
                    calls.RemoveEffect(c, d, true);
                calls.Recalculate(c, 0);
            }
            if (Applies(Cure.Poison, c))
                CurePoison(c);
            if (Applies(Cure.RaiseDead, c))
                RaiseDead(c);
            if (r[Status] == 7)
                StoneToFlesh(c);
            if (rule.RestoresHp(r[Status]))
                c.Hp = c.HpMax;
            if (r[Status] == 4)
            {
                r[Status] = 0;
                r[InPlay] = 1;
            }
        }
    }

    /// <summary>
    /// The pay question <c>tpov_0044:00f2</c>: the price line, the yes / no question; on yes <see cref="CokShop.Pay"/>
    /// (else the not-enough-money message and the answer becomes no). Paid: the box cleared and the cured text.
    /// </summary>
    public bool Pay(Cure cure, EclCharacter c, uint[] pool)
    {
        ushort price = Price(cure);
        calls.PriceText(cure, price);
        if (!calls.YesNo(Asked.Pay, cure))
            return false;
        if (CokShop.Pay(c, pool, price, AsProgram) == CokShop.Payer.None)
        {
            calls.NoMoney();
            return false;
        }
        calls.ClearBox();
        calls.MemberMessage(c, cure, true, false);
        return true;
    }

    /// <summary>
    /// Heal (<c>:044c(4)</c>): HP restored by max HP − HP − 1d4, then blindness 0x21, the six diseases and 0x44
    /// removed, recalculations 1 and 2. The amount is 0 when HP + 1d4 is above max HP (CoK checks; Curse's wraps); the
    /// program's is a byte of the record bytes, ours an int of the int HP (no wrap above 255).
    /// <b>Original bug, fixed (as Curse's):</b> the diseases go without the lock DS:6B38 the disease entry sets; here
    /// under it (<see cref="AsProgram"/> keeps the program's way).
    /// </summary>
    private void Heal(EclCharacter c)
    {
        var r = c.Record;
        byte d = calls.Dice(4, 1);
        int amount = AsProgram
            ? (r[HpMax] < r[Hp] + d ? (byte)0 : (byte)(r[HpMax] - r[Hp] - d))
            : Math.Max(0, c.HpMax - c.Hp - d);
        calls.RestoreHitPoints(c, amount);
        calls.RemoveEffect(c, 0x21, false);
        foreach (var x in Diseases)
            calls.RemoveEffect(c, x, !AsProgram);
        calls.RemoveEffect(c, 0x44, false);
        calls.Recalculate(c, 1);
        calls.Recalculate(c, 2);
    }

    /// <summary>
    /// Raise Dead (<c>:0688</c>) after payment, Curse's <c>:0636</c> on CoK's record: lock, 0x20 and 0x37 removed,
    /// unlock; HP 1, status 0, in play 1; Constitution 0x19 − 1 when above 0. Max HP: d = max HP − rolled HP (0 when
    /// not above); from Constitution 14 up s = Σ over levels &gt; 0 (index 2: (Con − 14) × level, else level, × 2 from
    /// Con 16), bytes; d div s when s ≠ 0; max HP − d when Con &lt; 17, the index-2 level is above 0, or 0xD7 is below
    /// it. <b>Original bugs, fixed as Curse's (user s105 / s61, <see cref="CotabVenues"/>; docs/re/original-bugs.md CoK
    /// section; <see cref="AsProgram"/> keeps the program's way):</b> the permanent Constitution 0x18 − 1 too, when
    /// above 0 (the program keeps it, so the next recalculation <c>tpov_00db:1743</c>(4) gives the point and its hit
    /// points back), and max HP loses what the lost point gave by CoK's own Constitution rule
    /// (<see cref="CokAbilities.ConstitutionHitPoints"/> at the old minus at the new Constitution), never below 1; without
    /// the class table (<see cref="ClassLevels"/>) max HP is left as it is (rule (b)).
    /// </summary>
    private void RaiseDead(EclCharacter c)
    {
        var r = c.Record;
        calls.RemoveEffect(c, 0x20, true);
        calls.RemoveEffect(c, 0x37, true);
        c.Hp = 1;
        r[Status] = 0;
        r[InPlay] = 1;
        byte oldCon = r[Con];
        if (r[Con] != 0)
            r[Con]--;
        byte con = r[Con];
        if (!AsProgram)
        {
            if (r[ConPermanent] != 0)
                r[ConPermanent]--;
            if (CokAbilities.ConstitutionHitPoints(c, oldCon, ClassLevels) is { } before
                && CokAbilities.ConstitutionHitPoints(c, con, ClassLevels) is { } after && before > after)
                c.HpMax = Math.Max(1, c.HpMax - (before - after));
            return;
        }
        byte d = r[HpRolled] < r[HpMax] ? (byte)(r[HpMax] - r[HpRolled]) : (byte)0;
        if (con <= 0x0D)
            return;
        byte s = 0;
        for (int k = 0; k < 8; k++)
        {
            sbyte lv = (sbyte)r[Levels + k];
            if (lv <= 0)
                continue;
            if (k == 2)
                s = (byte)(s + (con - 0x0E) * r[Levels + 2]);
            else if (con < 0x10)
                s = (byte)(s + lv);
            else
                s = (byte)(s + lv * 2);
        }
        if (s != 0)
            d = (byte)(d / s);
        if (con < 0x11 || (sbyte)r[Levels + 2] > 0 || (sbyte)r[LevelAtChange] < (sbyte)r[Levels + 2])
            r[HpMax] = (byte)(r[HpMax] - d);
    }
}
