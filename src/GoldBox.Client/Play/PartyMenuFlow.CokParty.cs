using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;

namespace GoldBox.Client.Play;

/// <summary>
/// Champions of Krynn's Train (<c>tpov_00a4:4d9e</c>) and K (<c>tpov_00a4:5812</c> / <c>:567f</c>) on the start menu
/// (<see cref="CokTraining"/>, docs/re/cok-party.md). Their tables are the program's data segment
/// (<see cref="FightKit.CokTraining"/>): without the game folder's program they are refused.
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
    private void CokTrain()
    {
        if (CokTrainer() is not { } tr || Trainer() is not { } h)
        {
            _notice = "TRAIN " + SotsbNeedsProgram;
            return;
        }
        if (!SotsbPickCharacter() || Party.Current is not { } c || _cokGame is null)
            return;
        byte hall = (byte)(_cokGame.Memory.Read(CokStartMenu.HallCell) & 0xFF);
        var plan = tr.Begin(c, hall, creating: false);
        if (plan.Refusal != CokTraining.Refusal.None)
        {
            HallScreens.Message(h, h.Text[plan.Refusal switch
            {
                CokTraining.Refusal.Status => "Hall.NotConscious",
                CokTraining.Refusal.WrongHall => "Hall.WrongClass",
                _ => "Hall.NotEnoughXp",
            }], 14, cotab: true);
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
            HallScreens.Message(h, h.Text["Hall.Congratulations"], 10, cotab: true);
        }
        finally
        {
            h.State.Page = null;
        }
        // tpov_00db:1216(sides, count): the sum of count dice of the given sides
        bool learns = tr.LevelUp(c, plan.Trained, creating: false, (sides, count) =>
        {
            int sum = 0;
            for (int k = 0; k < count; k++)
                sum += Random.Next((ushort)Math.Max(sides, 1)) + 1;
            return sum;
        });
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
    /// K: the member pick, then <see cref="CokTraining.Knight"/>: a line for the knight's standing and the menu
    /// Change / Exit when the next order takes the knight (<c>:567f</c>, <see cref="CokTraining.Advance"/>), else Exit.
    /// The program's own lines (CS strings of <c>tpov_00a4</c>) are not read [?]: ours say the same in plain words.
    /// </summary>
    private void CokKnight()
    {
        if (CokTrainer() is not { } tr)
        {
            _notice = "K " + SotsbNeedsProgram;
            return;
        }
        if (!SotsbPickCharacter() || Party.Current is not { } c)
            return;
        var standing = tr.Knight(c.Record);
        if (standing == CokTraining.Knighthood.None)
            return;
        string name = c.Name.ToUpperInvariant();
        string line = standing switch
        {
            CokTraining.Knighthood.TooLow => name + " IS NOT YET READY FOR THE NEXT ORDER.",
            CokTraining.Knighthood.Abilities => name + " LACKS THE ABILITIES OF THE NEXT ORDER.",
            CokTraining.Knighthood.Qualifies => name + " MAY JOIN THE NEXT ORDER.",
            _ => name,
        };
        bool offer = standing == CokTraining.Knighthood.Qualifies;
        while (true)
        {
            Highlight.Index = 0;
            var a = ask(new ChoiceRequest(null, offer ? ["CHANGE", "EXIT"] : ["EXIT"], false, offer ? 1 : 0)
            {
                MenuPrompt = line + " ", MenuPromptColour = 15,
            });
            if (offer && a is 0)
            {
                tr.Advance(c);
                return;
            }
            if (a is not null || !offer)
                return;
        }
    }
}
