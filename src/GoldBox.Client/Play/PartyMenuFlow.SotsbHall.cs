using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// Secret of the Silver Blades' Train (<c>tpov_00ef:4a8e</c>, <see cref="SotsbTraining"/>; docs/re/sotsb-town.md section 8) on
/// the start menu, which PROGRAM 0 runs as the training hall (<c>tpov_0050:3596</c>: DS:67F6 = 0, the start menu, DS:67F6
/// = 1). Its tables are the program's data segment (<see cref="SotsbMenuHooks.Training"/>): without the game folder's
/// program it is refused.
/// </summary>
public sealed partial class PartyMenuFlow
{
    private const string SotsbNeedsProgram = "NEEDS THE GAME FOLDER'S PROGRAM";

    /// <summary>
    /// Train: the gate <c>tpov_0100:40c8</c> (DS:67F7 = 0), then <see cref="SotsbTraining.Train"/> in the hall's mode with
    /// the hall's byte (the low byte of $7EA8, [DS:67CA] + 0x550) and DS:8DBC (free training: the J toggle under the Amiga
    /// keys, A4 −0x16cd);the refusals on the bottom line in colour 14, the page "NAME will become:", the question in colour 13,
    /// "Congratulations...", the learn list (<see cref="SotsbTraining.Learnable"/>) until a spell is picked.
    /// </summary>
    private bool SotsbTrain(bool freeTraining)
    {
        var hooks = Sotsb!;
        if (hooks.Training is not { } tr || hooks.Recalc is not { } recalc || Trainer() is not { } h)
        {
            _notice = SotsbEntry(SotsbMenuEntry.Train).Split(' ')[0] + " " + SotsbNeedsProgram;
            return false;
        }
        if (!SotsbPickCharacter() || Party.Current is not { } c)
            return false;
        var g = SotsbGame();
        byte hall = (byte)(g.Memory.Read(SotsbStartMenu.HallCell) & 0xFF);
        tr.Train(c, hall, freeTraining, creating: false, n => Random.Next((ushort)n), recalc.Class, new SotsbHallCalls(this, h, tr), Visit);
        return true; // the Amiga's h0:df16 ran (a refusal included): its menu steps to the next member (h0:18026)
    }

    /// <summary>
    /// H: the gate <c>tpov_0100:40c8</c>, then the class change <c>tpov_0164:0f49</c> (<see cref="SotsbClassChange"/>):
    /// not a human or already dual-classed, or no class qualifies: the name and <c>PartyMsg.ChangeNotQualified</c>
    /// (root:5f9d colours 15 / 4); else the list under <c>PartyMsg.ChangeHeading</c>, the change and the name,
    /// <c>PartyMsg.ChangeIsNow</c>, the class and <c>PartyMsg.ChangeIsNowEnd</c> (colour 10). On a change the start
    /// menu removes the effects 8 and 0x69 (<c>tpov_0151:28c8</c> / <c>tpov_0145:00a6</c>) and gives a paladin effect
    /// 8, a ranger 0x69 (<c>tpov_0145:1235</c>, permanent).
    /// </summary>
    private bool SotsbChangeClass()
    {
        // True when the program's routine ran (a refusal or no pick included): the Amiga's h0:3d0e8, then its menu steps
        // to the next member (h0:180ea).
        var hooks = Sotsb!;
        if (hooks.ChangeClass is not { } change || hooks.Recalc is not { } recalc)
        {
            _notice = SotsbEntry(SotsbMenuEntry.HumanChange).Split(' ')[0] + " " + SotsbNeedsProgram;
            return false;
        }
        if (!SotsbPickCharacter() || Party.Current is not { } c)
            return false;
        void Say(string text, byte colour, byte ground = 0)
        {
            if (Trainer() is { } h)
                HallScreens.Message(h, text, colour, ground, cotab: true);
            else
                _notice = text;
        }
        var choices = SotsbClassChange.MayChange(c.Record) ? change.Choices(c.Record) : [];
        if (choices.Count == 0)
        {
            Say(c.NameInText + (ST("ChangeNotQualified") ?? " DOES NOT QUALIFY."), 4, 15);
            return true;
        }
        string ClassName(int k) => ST($"Class{k}") ?? $"CLASS {k}";
        if (Ui.PickPage(ST("ChangeHeading") ?? "PICK NEW CLASS", [.. choices.Select(ClassName)]) is not { } row)
            return true;
        int cls = choices[row];
        var g = SotsbGame();
        foreach (var item in ItemCommands.TakenOffBy(c, () => SotsbClassChange.Change(c, cls, recalc.AfterClassChange, t => recalc.Items[t, 13])))
            g.Vm.SotsbItemHandler?.Invoke(c, item, true);
        Say(c.NameInText + (ST("ChangeIsNow") ?? " IS NOW A ") + ClassName(cls) + (ST("ChangeIsNowEnd") ?? "."), 10);
        var fx = g.OutsideEffects;
        foreach (byte id in (byte[])[8, 0x69])
            if (c.HasEffect(id))
            {
                if (fx is not null)
                    fx.RemoveEffect(c, id);
                else
                    c.Effects.RemoveAll(e => e.Length > 0 && e[0] == id);
            }
        if (cls == 3)
            EffectHandlers.AddEffect(c, 8, 0, 0xFF, false);
        else if (cls == 4)
            EffectHandlers.AddEffect(c, 0x69, 0, 0xFF, false);
        return true;
    }

    /// <summary>The hall's screens for <see cref="SotsbTraining"/>: Curse's hall screens (<see cref="HallScreens"/>) with
    /// SotSB's texts (the catalogue's <c>Hall.*</c> keys).</summary>
    private sealed class SotsbHallCalls(PartyMenuFlow flow, HallTrainer h, SotsbTraining tr) : ISotsbTrainingCalls
    {
        private string HT(string key) => flow.Sotsb!.Texts.TryGetValue(key, out var s) ? s : h.Text[key];

        public void Refused(SotsbTraining.Refusal why) => HallScreens.Message(h, HT(why switch
        {
            SotsbTraining.Refusal.NotConscious => "Hall.NotConscious",
            SotsbTraining.Refusal.WrongClass => "Hall.WrongClass",
            _ => "Hall.NotEnoughXp",
        }), 14);

        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines)
        {
            string name = c.NameInText.ToUpperInvariant();
            var page = new List<(int, int, string, byte)>
            {
                (4, 4, name, 11),
                ((c.Record[0] + 4) & 0xFF, 4, HT("Hall.WillBecome").ToUpperInvariant(), 10),
            };
            int row = 4;
            foreach (var (cls, level) in lines)
            {
                row++;
                string words = (row == 5 ? HT("Hall.ALevel") : HT("Hall.AndALevel")).ToUpperInvariant();
                page.Add((6, row, words + level.ToString(System.Globalization.CultureInfo.InvariantCulture) + " "
                    + (flow.ST($"Class{cls}") ?? $"CLASS {cls}").ToUpperInvariant(), 10));
            }
            h.State.Page = page;
            _page = page;
            try
            {
                return h.YesNo(HT("Hall.WishToTrain").ToUpperInvariant());
            }
            finally
            {
                h.State.Page = null;
            }
        }

        // The "will become" page: "Congratulations..." replaces the question on row 24 over it (DOSBox-X s173: the
        // page stays until the learn list's window or the start menu's redraw).
        private List<(int, int, string, byte)>? _page;

        public void Congratulated()
        {
            h.State.Page = _page;
            try
            {
                HallScreens.Message(h, HT("Hall.Congratulations"), 10);
            }
            finally
            {
                h.State.Page = null;
            }
            flow.Sotsb!.AmigaWord?.Invoke(17); // the Amiga port's track 3 after the message (h0:e5b0)
        }

        public (int Spell, bool More) Learn(EclCharacter c)
        {
            var list = tr.Learnable(c.Record);
            if (list.Count == 0)
                return (0, false);
            // tpov_0100:3b5a(.., 4, 4): the window root:1ec1 (no rule under the title) and kind 4's word "to Choose" (CS:3b32)
            int s = HallScreens.Learn(h, c, list, tr.SpellLevel, null, null, HT("Hall.ToChooseFrom"), noTitleRule: true);
            return (s, true);
        }

        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);

        // tpov_0145:1235(on removal 0, param 0xFF, minutes 0, id, creature)
        public void AddEffect(EclCharacter c, byte id) => EffectHandlers.AddEffect(c, id, 0, 0xFF, false);
    }
}
