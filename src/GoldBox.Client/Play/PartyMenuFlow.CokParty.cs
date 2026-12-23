using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;

namespace GoldBox.Client.Play;

/// <summary>
/// Champions of Krynn's Train (<c>tpov_00a4:4d9e</c>) and K (<c>tpov_00a4:5812</c> / <c>:567f</c>) on the start menu
/// (<see cref="CokTraining"/>, docs/re/cok-party.md). Their tables are the program's data segment
/// (<see cref="FightKit.CokTraining"/>), from the game folder or the imported module: without them they are refused.
/// The hall's messages (<c>root:5d01</c>: the game speed's pause, 0.4 s at speed 4) stand long enough to read
/// (<see cref="ShellTiming.ShellNote"/>); a key ends them.
/// </summary>
public sealed partial class PartyMenuFlow
{
    private CokTraining? CokTrainer() => _cokGame?.Kit?.CokTraining ?? Cok?.Program?.Invoke()?.Training;

    private string CokClassName(CokTraining tr, int cls) => (tr.ClassName(cls) ?? $"CLASS {cls}").ToUpperInvariant();

    /// <summary>
    /// Train: the member pick (<c>tpov_00a8:36cc</c>), then <see cref="CokTraining.Begin"/> with the hall's byte
    /// (<see cref="CokStartMenu.HallCell"/>); a refusal on the bottom line in colour 14 (root:5d01), else the page
    /// "NAME will become:" with the trained levels, the question, "Congratulations...", <see cref="CokTraining.LevelUp"/>
    /// and, when it offers one, the learn list (<see cref="CokTraining.Learnable"/>) until a spell is picked.
    /// </summary>
    /// <param name="debug">DS:7140 (J with the debug word): <see cref="CokTraining.Begin"/>'s.</param>
    private void CokTrain(bool debug)
    {
        if (CokTrainer() is not { } tr || Trainer() is not { } h)
        {
            _notice = "TRAIN " + SotsbNeedsProgram;
            return;
        }
        if (!SotsbPickCharacter() || Party.Current is not { } c || _cokGame is null)
            return;
        byte hall = (byte)(_cokGame.Memory.Read(CokStartMenu.HallCell) & 0xFF);
        int counted = Visit.Counted(c);
        var plan = tr.Begin(c, hall, creating: false, debug, counted);
        if (plan.Refusal != CokTraining.Refusal.None)
        {
            HallScreens.Message(h, h.Text[plan.Refusal switch
            {
                CokTraining.Refusal.Status => "Hall.NotConscious",
                CokTraining.Refusal.WrongHall => "Hall.WrongClass",
                _ => "Hall.NotEnoughXp",
            }], 14, cotab: true, atLeast: ShellTiming.ShellNote);
            return;
        }
        if (!plan.Trains)
            return; // nothing trainable (DS:713F): the program returns without a word
        var page = new List<(int, int, string, byte)>
        {
            (4, 4, c.Name.ToUpperInvariant(), 11),
            ((c.Record[0] + 4) & 0xFF, 4, h.Text["Hall.WillBecome"].ToUpperInvariant(), 10),
        };
        int row = 4;
        foreach (var (cls, level) in tr.Lines(c.Record, plan.Trained))
        {
            row++;
            string words = (row == 5 ? h.Text["Hall.ALevel"] : h.Text["Hall.AndALevel"]).ToUpperInvariant();
            page.Add((6, row, words + level.ToString(System.Globalization.CultureInfo.InvariantCulture) + " "
                + CokClassName(tr, cls), 10));
        }
        h.State.Page = page;
        try
        {
            if (!h.YesNo(h.Text["Hall.WishToTrain"].ToUpperInvariant()))
                return;
            HallScreens.Message(h, h.Text["Hall.Congratulations"], 10, cotab: true, atLeast: ShellTiming.ShellNote);
        }
        finally
        {
            h.State.Page = null;
        }
        Visit.Cut(c, plan.Cap);
        // tpov_00db:1216(sides, count): the sum of count dice of the given sides
        bool learns = tr.LevelUp(c, plan.Trained, creating: false, (sides, count) =>
        {
            int sum = 0;
            for (int k = 0; k < count; k++)
                sum += Random.Next((ushort)Math.Max(sides, 1)) + 1;
            return sum;
        });
        Visit.Done(c, plan.Cap, debug ? int.MaxValue : counted);
        if (!learns)
            return;
        while (tr.Learnable(c.Record) is { Count: > 0 } list)
        {
            int s = HallScreens.Learn(h, c, list, tr.SpellLevel, null, null, h.Text["Hall.ToChooseFrom"], noTitleRule: true);
            if (s > 0)
            {
                CokTraining.Learn(c, s);
                break;
            }
        }
    }

    /// <summary>
    /// K (<c>tpov_00a4:5812</c>): the member pick, then <see cref="CokTraining.Knight"/>'s page: the name (row 3), "is
    /// petitioning to become a" (row 5), the next order (row 7), the answer (row 9; when the order takes the knight its
    /// name again on row 11), all in colour 10, and the menu Change / Exit then (<c>:567f</c>,
    /// <see cref="CokTraining.Advance"/>), else Exit. Someone who is no knight, or of the last order, gets no page.
    /// </summary>
    private void CokKnight()
    {
        if (CokTrainer() is not { } tr || Trainer() is not { } h)
        {
            _notice = "K " + SotsbNeedsProgram;
            return;
        }
        if (!SotsbPickCharacter() || Party.Current is not { } c)
            return;
        byte order = c[GoldBox.Core.Ecl.CreatureField.KnightOrder];
        var standing = tr.Knight(c.Record);
        if (standing == CokTraining.Knighthood.None)
            return;
        bool offer = standing == CokTraining.Knighthood.Qualifies;
        h.State.Page = CokKnightPage(c.Name, order, standing, k => KT(k));
        try
        {
            while (true)
            {
                Highlight.Index = 0;
                var a = ask(new ChoiceRequest(null, offer ? ["CHANGE", "EXIT"] : ["EXIT"], false, offer ? 1 : 0));
                if (offer && a is 0)
                {
                    tr.Advance(c);
                    return;
                }
                if (a is not null || !offer)
                    return;
            }
        }
        finally
        {
            h.State.Page = null;
        }
    }

    /// <summary>K's page (column, row, text, colour) for a knight of <paramref name="order"/> (record 0x5C: 1 Crown,
    /// 2 Sword); plain words where the module's texts lack a line (imported before s227).</summary>
    internal static List<(int, int, string, byte)> CokKnightPage(string name, byte order, CokTraining.Knighthood standing,
        Func<string, string?> text)
    {
        string T(string key, string plain) => (text(key) ?? plain).ToUpperInvariant();
        bool crown = order == 1;
        int centre = crown ? 0x13 : 0x14, n = name.Length;
        var page = new List<(int, int, string, byte)>
        {
            (0x13 - (n >> 1), 3, name.ToUpperInvariant(), 10),
            (7, 5, T("KnightPetitions", "seeks to become a"), 10),
            (10, 7, T("KnightOfThe", "Knight of the ") + (crown ? T("KnightSword", "Sword") : T("KnightRose", "Rose")), 10),
        };
        switch (standing)
        {
            case CokTraining.Knighthood.TooLow:
                page.Add((centre - ((n + 0x15) >> 1), 9, name.ToUpperInvariant()
                    + (crown ? T("KnightInexperienced", " needs more experience.") : T("KnightInexperiencedSword", " needs more experience")), 10));
                break;
            case CokTraining.Knighthood.Abilities:
                page.Add((centre - ((n + 0x12) >> 1), 9, name.ToUpperInvariant() + T("KnightNotQualified", " lacks the abilities."), 10));
                break;
            default:
                page.Add((0x13 - ((n + 0xD) >> 1), 9, name.ToUpperInvariant() + T("KnightMayBecome", " can become a"), 10));
                page.Add((10, 11, crown ? T("KnightOfTheSword", "Knight of the Sword") : T("KnightOfTheRose", "Knight of the Rose"), 10));
                break;
        }
        return page;
    }
}
