using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3: the ageing test at a fight's end, <c>tpov_0089:0387</c> (read s156, lane X;
/// docs/re/sotsb-party.md §6 "DS:7D44"). The fight loop <c>tpov_0089:011d</c> runs it after the last round when DS:7D44
/// ("an age changed": Haste <c>tpov_00a4:1002</c> and the clock's year carry <c>tpov_010c:0240</c> set it) is not 0, and
/// it clears the cell at its end. For each creature of the list DS:7D3C (next at 0x19D) whose status 0x1A6 is below 6
/// (a signed byte): by race 0x6B (1..6; any other race nothing) the age word 0x6E against two limits
/// (<see cref="Limits"/>): from the first, below the second, the line "is looking very old" (row 10, with the pause);
/// from the second on, it dies of age: three pages in the text box (root:1ee9(0x15, 0x26, 0x0E, 0x17) clears it; each page ends with
/// "press enter"), the status 8 with "dies from age" (<c>tpov_0145:0000</c>) between the second and third. The third page
/// counts the witnesses, the creatures in play (0x1A7 = 1) with status 0 on side 0x1A8 ≠ 1: none, one (named) or more
/// (the dead one named). <b>Original bug, fixed:</b> the witness count is a local the routine only increments, never
/// sets first (stack residue: which page shows depends on what the stack held); here it starts at 0
/// (docs/re/original-bugs.md).
/// </summary>
public static class SotsbAging
{
    /// <summary>By race 1..6: the age (word 0x6E) from which the warning shows, and the age from which the creature dies
    /// (the program's compares at <c>tpov_0089:0387</c>: above Warn − 1, at least Dies).</summary>
    public static readonly IReadOnlyDictionary<int, (ushort Warn, ushort Dies)> Limits = new Dictionary<int, (ushort, ushort)>
    {
        [1] = (0x637, 0x641), [2] = (0x13C, 0x146), [3] = (0x204, 0x20E),
        [4] = (0x2E5, 0x2EF), [5] = (0xBE, 0xC8), [6] = (0x6F, 0x79),
    };

    /// <summary>The routine's own strings (CS of <c>tpov_0089</c>; <c>SotsbTextCatalog</c>).</summary>
    public const string Warning = "Msg.SotsbAgeWarning", Strain = "Msg.SotsbAgeStrain", StrainEnd = "Msg.SotsbAgeStrainEnd",
        He = "Msg.SotsbAgeHe", She = "Msg.SotsbAgeShe", Crumples = "Msg.SotsbAgeCrumples", Dies = "Msg.SotsbAgeDies",
        NoWitness = "Msg.SotsbAgeNoWitness", Weeps = "Msg.SotsbAgeWeeps", Grief = "Msg.SotsbAgeGrief", Body = "Msg.SotsbAgeBody",
        // the row-24 prompt after each page (root:5e1d with DS:0B54, colour 13)
        Continue = "Msg.SotsbAgeContinue";

    /// <summary>
    /// Where a page shows (read s157 from <c>tpov_0089:0387</c>'s pushes): <c>root:1ee9</c> blanks columns 23–38, rows
    /// 14–21 of the fight's panel, <c>root:58b9</c> word-wraps the page into that box (its clear flag 1) in colour 15
    /// (the first two pages) or 14 (the witnesses' page), then <c>root:5e1d</c> writes <see cref="Continue"/> on row 24
    /// at column 0 in colour 13 and waits for a key.
    /// </summary>
    public const int BoxLeft = 23, BoxTop = 14, BoxRight = 38, BoxBottom = 21;

    /// <summary>The page colours: white for the first two pages, yellow for the witnesses', magenta the prompt.</summary>
    public const byte PageColour = 15, WitnessColour = 14, PromptColour = 13;

    /// <summary>What a creature's age does at the fight's end.</summary>
    public enum Verdict { None, Warning, Dies }

    /// <summary>The age test of one creature (status, race and age as the routine reads them).</summary>
    public static Verdict Test(EclCharacter c)
    {
        if ((sbyte)c[CreatureField.Status] >= 6 || !Limits.TryGetValue(c[CreatureField.Race], out var l))
            return Verdict.None;
        ushort age = c.Word(CreatureField.Age);
        return age >= l.Dies ? Verdict.Dies : age >= l.Warn ? Verdict.Warning : Verdict.None;
    }

    /// <summary>
    /// <c>tpov_0089:0387</c> on <paramref name="list"/>: the warning through <paramref name="x"/>'s line, the death's
    /// status through its <see cref="ISotsbEffectCalls.Status"/>; each page goes to <paramref name="page"/> as its parts
    /// in order (a string is a catalogue key, a creature stands for its name).
    /// </summary>
    public static void AfterFight(IReadOnlyList<EclCharacter> list, ISotsbEffectCalls x, Action<IReadOnlyList<object>>? page,
        Func<EclCharacter, Verdict>? test = null)
    {
        foreach (var c in list.ToArray())
        {
            switch ((test ?? Test)(c)) // PoD tpov_005f:03e1 passes its own test (PodAging)
            {
                case Verdict.Warning:
                    x.Line(c, Warning, 10, true);
                    break;
                case Verdict.Dies:
                    page?.Invoke([Strain, c, StrainEnd]);
                    page?.Invoke([c[CreatureField.Gender] == 0 ? He : She, Crumples]);
                    x.Status(c, 8, Dies);
                    int count = 0; // the program never sets it first (original bug, fixed)
                    EclCharacter? witness = null;
                    foreach (var w in list)
                        if (w[CreatureField.InPlay] == 1 && w[CreatureField.Status] == 0 && w[CreatureField.Hostile] != 1)
                        {
                            count++;
                            witness = w;
                        }
                    page?.Invoke(count switch
                    {
                        0 => [NoWitness],
                        1 => [witness!, Weeps],
                        _ => [Grief, c, Body],
                    });
                    break;
            }
        }
    }
}
