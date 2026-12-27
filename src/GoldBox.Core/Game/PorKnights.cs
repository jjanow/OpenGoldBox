using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Paladins and rangers in Pool of Radiance (ours, option PALADINS AND RANGERS; docs/party-tools.md section 3, POR-Q2). The program
/// knows both classes (names, ability minimums, alignments, hit dice, gold, THAC0, saves) but offers them to no race and
/// gives them no experience table. What it has is used as it stands; what it lacks is taken from Curse of the Azure Bonds, the
/// game these characters go on to. The option decides only what Create offers: a character who has the class trains, fights and
/// transfers the same with it off.
/// </summary>
public static class PorKnights
{
    public const int Fighter = 2, Paladin = 3, Ranger = 4;

    /// <summary>Protection from Evil, the paladin's lasting effect (Curse's creation <c>tpov_00a7:0a9c</c> adds the same id).</summary>
    public const byte PaladinEffect = 8;

    /// <summary>Curse's lasting effect of a ranger: damage plus the level against giants. The id means something else in PoR, so there the
    /// class level alone counts (<see cref="GiantDamage"/>) and the effect is given on the way to Curse.</summary>
    public const byte CurseRangerEffect = 0x86;

    /// <summary>The marks Lay on Hands (a day) and Cure Disease (a week) leave: Curse's ids, past the end of PoR's handler table (1 to 139),
    /// so they never ask for a removal call.</summary>
    public const byte HealedToday = FightItemScreens.HealedToday, CuredThisWeek = FightItemScreens.CuredThisWeek;

    private static readonly AsyncLocal<Func<bool>?> Switch = new();

    /// <summary>Reads the option from now on; null: Create offers what the program does. As <see cref="RaceLimitCheat.IgnoreWhen"/>.</summary>
    public static void OfferWhen(Func<bool>? offer) => Switch.Value = offer;

    public static bool Offered => Switch.Value?.Invoke() ?? false;

    /// <summary>What the rules check adds to a class only this option offers.</summary>
    public const string AllowsIt = " (PALADINS AND RANGERS allows it)";

    /// <summary>The classes the option gives a race, as Curse does: a human both, a half-elf the ranger. Curse's cleric/ranger is left out.</summary>
    public static IReadOnlyList<int> ClassesOf(int race) => race switch { 7 => [Paladin, Ranger], 4 => [Ranger], _ => [] };

    /// <summary>The classes Create offers the race: the program's own, then the option's.</summary>
    public static IReadOnlyList<int> Offer(int race, IReadOnlyList<int> own) =>
        Offered ? [.. own, .. ClassesOf(race).Except(own)] : own;

    /// <summary>A character on PoR's record.</summary>
    public static bool IsPor(EclCharacter c) => c.Record.Length == EclCharacter.RecordSize;

    private static readonly AsyncLocal<bool> Program = new();

    /// <summary>The program's own behaviour, without anything of this class, until the result is disposed: for the tests that compare
    /// with the program, whose made-up records have paladin and ranger levels.</summary>
    public static IDisposable AsProgram()
    {
        Program.Value = true;
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        public void Dispose() => Program.Value = false;
    }

    /// <summary>The rules of this class hold (<see cref="AsProgram"/>).</summary>
    internal static bool Ours => !Program.Value;

    /// <summary>The level; for a paladin or ranger 0 under <see cref="AsProgram"/>.</summary>
    private static sbyte Level(EclCharacter c, int cls) =>
        cls is Paladin or Ranger && !Ours ? (sbyte)0 : (sbyte)c[CreatureField.Levels + cls];

    /// <summary>A class that fights as a fighter: exceptional Strength, the higher Constitution bonus.</summary>
    public static bool Martial(EclCharacter c) => Level(c, Fighter) > 0 || Level(c, Paladin) > 0 || Level(c, Ranger) > 0;

    /// <summary>The class code gets the fighter's Constitution bonus above 16 (Curse: 2, 3 and 4).</summary>
    public static bool HardyClass(int code) => code is Fighter or Paladin or Ranger;

    /// <summary>Three attacks in two rounds: a paladin above level 6, a ranger above 7 (Curse's class recalculation).</summary>
    public static bool ThreeInTwo(int cls, int level) => (cls == Paladin && level > 6) || (cls == Ranger && level > 7);

    /// <summary>Gives a paladin the lasting Protection from Evil, once.</summary>
    public static void GiveEffects(EclCharacter c)
    {
        if (Level(c, Paladin) > 0 && !c.Effects.Any(e => e[0] == PaladinEffect && e[1] == 0 && e[2] == 0))
            EffectHandlers.AddEffect(c, PaladinEffect, 0, 0xFF, false);
    }

    // ---- fights -------------------------------------------------------------------------------------------------------

    /// <summary>The level a member turns undead at: the cleric's, or the paladin's less 2 when that is higher (Gateway's rule
    /// <c>tpov_0097:145f</c>; Curse's paladin does not turn).</summary>
    public static sbyte TurnLevel(EclCharacter c)
    {
        sbyte cleric = Level(c, 0), paladin = (sbyte)(Level(c, Paladin) - 2);
        return paladin > 0 && paladin > cleric ? paladin : cleric;
    }

    /// <summary>The ranger's bonus damage against <paramref name="target"/>: the level when the target is of the giant kind. Curse flags
    /// its monsters one by one (bugbear, ogre, ettin, troll); PoR's records have no such flag, so its own creature types stand in (ours):
    /// 1 (kobold, goblin, orc, gnoll, bugbear, ogre, ettin), 2 (hill and fire giant) and 10 (troll).</summary>
    public static int GiantDamage(EclCharacter c, EclCharacter? target) =>
        Level(c, Ranger) is > 0 and var level && target?[CreatureField.CreatureType] is 1 or 2 or 10 ? level : 0;

    // ---- the paladin's View commands ----------------------------------------------------------------------------------

    private static bool Able(EclCharacter c, byte context) =>
        Level(c, Paladin) > 0 && context != FightItemScreens.InFight && c[FightRules.Status] == 0;

    /// <summary>Lay on Hands is offered: a paladin on their feet, outside a fight, not used in the last day.</summary>
    public static bool HealShown(EclCharacter c, byte context) =>
        Able(c, context) && EffectHandlers.FindEffect(c, HealedToday) is null;

    /// <summary>Cures a week: one, and one more from level 6 (Curse's (level - 1) div 5 + 1). PoR's record has no count, so the
    /// marks of the cures done in the last week are counted.</summary>
    public static int CuresLeft(EclCharacter c) =>
        Level(c, Paladin) <= 0 ? 0 : (Level(c, Paladin) - 1) / 5 + 1 - c.Effects.Count(e => e[0] == CuredThisWeek);

    public static bool CureShown(EclCharacter c, byte context) => Able(c, context) && CuresLeft(c) > 0;

    /// <summary>A PoR effect file (9 bytes each) for the DOS game: without the marks of HEAL and CURE, commands it does not have and ids
    /// its program has no entry for.</summary>
    public static byte[] ForDos(byte[] effects) =>
        [.. effects.Chunk(EclCharacter.EffectRecordSize).Where(e => e.Length < EclCharacter.EffectRecordSize || e[0] is not (HealedToday or CuredThisWeek)).SelectMany(e => e)];

    // ---- the party ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// Curse's rules of company (<see cref="CotabStartMenu.AddTest"/>) for a character about to join: no paladin with an evil
    /// member, no evil character with a paladin, three rangers at most. Null: welcome.
    /// </summary>
    public static AddRefusal? Refuses(IReadOnlyList<EclCharacter> party, EclCharacter c)
    {
        static bool Evil(EclCharacter m) => m[CreatureField.Alignment] is 2 or 5 or 8;
        if (Level(c, Paladin) > 0 && party.Any(Evil))
            return AddRefusal.SecondOfKind;
        if (Level(c, Ranger) > 0 && party.Count(m => Level(m, Ranger) > 0) >= 3)
            return AddRefusal.TooMany;
        return Evil(c) && party.Any(m => Level(m, Paladin) > 0) ? AddRefusal.Conflict : null;
    }

    // ---- the tables ---------------------------------------------------------------------------------------------------

    /// <summary>The highest level: PoR's fighter's. Curse's ranger gets a druid's first spells at this level; PoR's has none, and the way to
    /// Curse works the slots out anew.</summary>
    public const int TopLevel = 8;

    /// <summary>Experience for levels 2 to 8: the printed AD&amp;D rules' figures. Curse's table (DS:4293) has the same.</summary>
    private static readonly int[] PaladinXp = [2751, 5501, 12001, 24001, 45001, 95001, 175001],
        RangerXp = [2251, 4501, 10001, 20001, 40001, 90001, 150001];

    /// <summary>
    /// A copy of PoR v1.3's data segment with the cells of the two classes that the program leaves empty or lets run
    /// wild: experience (−1 in the program), the paladin's saves (the fighter's less 2, as Curse's), a ranger's alignments
    /// (only the good ones; the program lists all nine), what a ranger may use (its own bit 0x80 is on no item: the fighter's with it)
    /// and a half-elf ranger's starting age (none: the fighter's). A cell a module has filled is left alone.
    /// </summary>
    public static byte[] Extend(byte[] data, int experience = 0x409B, int saves = 0x426E)
    {
        var d = (byte[])data.Clone();
        bool In(int at, int n) => at >= 0 && at + n <= d.Length;
        void Xp(int cls, int[] steps)
        {
            for (int k = 0; k < steps.Length; k++)
            {
                int at = experience + cls * 0x38 + (k + 2) * 4;
                if (In(at, 4) && BitConverter.ToInt32(d, at) <= 0)
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(d.AsSpan(at), steps[k]);
            }
        }
        Xp(Paladin, PaladinXp);
        Xp(Ranger, RangerXp);
        for (int level = 1; level <= TopLevel; level++)
            for (int s = 0; s < 5; s++)
            {
                int own = saves + Paladin * 0x2D + level * 5 + s, fighter = saves + Fighter * 0x2D + level * 5 + s;
                if (In(own, 1) && d[own] == d[fighter] && d[own] > 2)
                    d[own] -= 2;
            }
        int align = CreationTables.AlignmentsByClass + 10 * Ranger;
        if (In(align, 10) && d[align] == 9)
        {
            d[align] = 3;
            (d[align + 1], d[align + 2], d[align + 3]) = (0, 3, 6);
        }
        if (In(CreationTables.Usability, 8) && d[CreationTables.Usability + Ranger] == 0x80)
            d[CreationTables.Usability + Ranger] |= d[CreationTables.Usability + Fighter];
        int age = CreationTables.StartingAge + 4 * 0x1C;
        if (In(age, 0x1C) && d[age + Ranger * 4] == 0 && d[age + Ranger * 4 + 1] == 0)
            d.AsSpan(age + Fighter * 4, 4).CopyTo(d.AsSpan(age + Ranger * 4));
        return d;
    }
}
