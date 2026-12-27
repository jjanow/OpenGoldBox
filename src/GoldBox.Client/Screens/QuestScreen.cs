using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// The commissions the party was told of and how much of each block is cleared (docs/journal.md "Quests"; ours, no
/// original has it; Pool of Radiance only). Open ones first, then those to report, then the settled ones, then the
/// blocks. Up / down, the wheel or the mouse choose a row; the lines below say what is next. Cancel, View, Journal or a
/// right click go back to the journal.
/// </summary>
public sealed class QuestScreen(TextFont font, IScreenHost host, Func<IReadOnlyList<Quest>> quests, Func<IReadOnlyList<QuestBlock>> blocks) : IScreen
{
    private const int FirstRow = 3, PageRows = 15, NextRow = 19, HelpRow = 22, Width = 37;

    /// <summary>One line of the list.</summary>
    internal sealed record Row(string Left, string Right, string Next, byte Colour);

    /// <summary>Read once: the page stands over a waiting game.</summary>
    private readonly IReadOnlyList<Row> _rows = Rows(quests(), blocks());
    private int _selected, _top;

    internal IReadOnlyList<Row> List => _rows;
    internal int Selected => _selected;

    internal static IReadOnlyList<Row> Rows(IReadOnlyList<Quest> quests, IReadOnlyList<QuestBlock> blocks) =>
    [
        .. quests.OrderBy(q => q.State).Select(q => new Row(q.Title,
            q.State switch { QuestState.Report => "DONE", QuestState.Settled => "PAID", _ => q.Count?.ToString() ?? "" },
            q.State == QuestState.Settled ? "THIS ONE IS SETTLED." : q.Next,
            q.State switch { QuestState.Report => Chrome.Green, QuestState.Settled => Chrome.Grey, _ => Chrome.Cyan })),
        .. blocks.Select(b => new Row("BLOCK: " + b.Title, b.Count?.ToString() ?? "CLEARED",
            b.Count is null ? "THIS BLOCK IS CLEARED." : "SO MUCH OF THIS BLOCK IS CLEARED.", b.Count is null ? Chrome.Grey : Chrome.Cyan)),
    ];

    private void Select(int row)
    {
        if (_rows.Count == 0)
            return;
        _selected = Math.Clamp(row, 0, _rows.Count - 1);
        _top = Math.Clamp(_top, Math.Max(0, _selected - PageRows + 1), _selected);
    }

    private int? RowAt(int y) => y / 8 - FirstRow is >= 0 and < PageRows and var l && _top + l < _rows.Count ? _top + l : null;

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (RowAt(click.Y) is { } i)
            Select(i);
        return null;
    }

    public void Hover(int x, int y)
    {
        if (RowAt(y) is { } i)
            _selected = i;
    }

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.View) || input.Pressed(GameAction.Journal) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            Select(_selected - 1);
        if (input.Pressed(GameAction.MenuDown))
            Select(_selected + 1);
        if (input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.PreviousMember))
            Select(_selected - PageRows);
        if (input.Pressed(GameAction.MenuRight) || input.Pressed(GameAction.NextMember))
            Select(_selected + PageRows);
        if (input.WheelSteps != 0)
            Select(_selected - input.WheelSteps);
    }

    /// <summary>The words in lines of at most <see cref="Width"/> letters.</summary>
    internal static IReadOnlyList<string> Wrap(string text)
    {
        var lines = new List<string> { "" };
        foreach (string word in text.Split(' '))
            if (lines[^1].Length == 0)
                lines[^1] = word;
            else if (lines[^1].Length + 1 + word.Length <= Width)
                lines[^1] += " " + word;
            else
                lines.Add(word);
        return lines;
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, "QUESTS", Chrome.White);
        if (_rows.Count == 0)
        {
            Chrome.Text(f, font, 2, FirstRow, "NONE YET. THE COUNCIL'S CLERK HAS", Chrome.Grey);
            Chrome.Text(f, font, 2, FirstRow + 1, "COMMISSIONS TO GIVE.", Chrome.Grey);
        }
        else if (_rows.Count > PageRows)
            Chrome.TextRight(f, font, 37, 1, $"{_top + 1}-{Math.Min(_top + PageRows, _rows.Count)} OF {_rows.Count}", Chrome.Grey);
        for (int l = 0; l < PageRows && _top + l < _rows.Count; l++)
        {
            var row = _rows[_top + l];
            bool chosen = _top + l == _selected;
            byte colour = chosen ? Chrome.White : row.Colour;
            Chrome.Text(f, font, 2, FirstRow + l, row.Left, colour);
            Chrome.TextRight(f, font, 38, FirstRow + l, row.Right, colour);
            if (chosen)
                Chrome.Text(f, font, 1, FirstRow + l, ">", Chrome.Yellow);
        }
        if (_rows.Count > 0)
        {
            var next = Wrap(_rows[_selected].Next);
            for (int i = 0; i < next.Count && NextRow + i < HelpRow; i++)
                Chrome.Text(f, font, 2, NextRow + i, next[i], Chrome.Green);
        }
        var b = input.Bindings;
        Chrome.Text(f, font, 2, HelpRow, input.LastDevice switch
        {
            InputDevice.Mouse => "POINT: CHOOSE  RIGHT CLICK: BACK",
            var d => $"{PromptLabels.For(b, GameAction.MenuUp, d)}/DOWN CHOOSE  {PromptLabels.For(b, GameAction.Cancel, d)} BACK",
        }, Chrome.Grey);
    }
}

/// <summary>
/// The journal with a way to the quests and to the bestiary: its own screen and one line more at the bottom. The View key or button or a
/// click on that line's left half opens <see cref="QuestScreen"/>; the automap's key or button (M; not read in the journal otherwise) or a
/// click on its right half opens <see cref="BestiaryScreen"/>. Everything else is the journal's.
/// </summary>
public sealed class JournalWithQuests(IScreen journal, TextFont font, IScreenHost host, Func<QuestScreen> quests, Func<BestiaryScreen>? bestiary = null) : IScreen
{
    internal const int Line = 23, BestiaryColumn = 20;

    /// <summary><paramref name="journal"/> with the quests and monsters of the player's game, or as it is where there are none to read.</summary>
    public static IScreen Of(IScreen journal, TextFont font, IScreenHost host, QuestLog log, BestiaryLog? met = null, CombatArt? art = null) =>
        log.Game is null ? journal : new JournalWithQuests(journal, font, host, () =>
        {
            int Cell(int at) => log.Game?.Memory.Cell((ushort)at) ?? 0;
            return new QuestScreen(font, host, () => PorQuests.List(Cell, log.Told.Contains), () => PorQuests.Blocks(Cell));
        }, met is null ? null : () => new BestiaryScreen(font, host, met.Entries(), art));

    public GameAction? MapClick(ScreenClick click) => click.Right || click.Y / 8 != Line ? journal.MapClick(click)
        : bestiary is not null && click.X / 8 >= BestiaryColumn ? GameAction.Automap : GameAction.View;

    public void Hover(int x, int y) => journal.Hover(x, y);

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.View))
            host.Push(quests());
        else if (bestiary is not null && input.Pressed(GameAction.Automap))
            host.Push(bestiary());
        else
            journal.Update(input);
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        journal.Draw(f, input);
        void Way(int column, GameAction action, string name) => Chrome.Text(f, font, column, Line, (input.LastDevice == InputDevice.Mouse
            ? "CLICK:" : PromptLabels.For(input.Bindings, action, input.LastDevice)) + " " + name, Chrome.Green);
        Way(2, GameAction.View, "QUESTS");
        if (bestiary is not null)
            Way(BestiaryColumn, GameAction.Automap, "BESTIARY");
    }
}
