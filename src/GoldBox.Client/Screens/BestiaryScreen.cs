using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The monsters the party has fought (docs/journal.md "Bestiary"; ours, no original has it; Pool of Radiance only), by name; below the list the
/// chosen one's fight icon and the figures of the player's own monster record. Up / down, the wheel or the mouse choose, left / right page.
/// Cancel, Automap (which opened it), Journal, Controls or a right click go back to the journal.
/// </summary>
public sealed class BestiaryScreen(TextFont font, IScreenHost host, IReadOnlyList<BestiaryEntry> entries, CombatArt? art = null) : IScreen
{
    private const int FirstRow = 3, PageRows = 9, DetailRow = 13, HelpRow = 22, IconX = 16, FiguresColumn = 9;

    /// <summary>The icon's plate: the largest monster icon.</summary>
    private const int Plate = 48;

    private int _selected, _top;

    internal int Selected => _selected;

    private void Select(int row)
    {
        if (entries.Count == 0)
            return;
        _selected = Math.Clamp(row, 0, entries.Count - 1);
        _top = Math.Clamp(_top, Math.Max(0, _selected - PageRows + 1), _selected);
    }

    private int? RowAt(int y) => y / 8 - FirstRow is >= 0 and < PageRows and var l && _top + l < entries.Count ? _top + l : null;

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
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Automap) || input.Pressed(GameAction.Journal) || input.Pressed(GameAction.Controls))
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

    /// <summary>The lines beside the icon (29 letters at most), then those below it (36).</summary>
    internal static (IReadOnlyList<string> Beside, IReadOnlyList<string> Below) Figures(BestiaryEntry e) => (
        [
            $"AC {e.ArmourClass}  THAC0 {e.Thac0}  MOVE {e.Move}",
            $"HIT DICE {e.HitDice}  HIT POINTS {e.HitPoints}",
            .. e.Attacks.Select((a, i) => (i == 0 ? "ATTACKS " : "    AND ") + a),
            $"EXPERIENCE {e.Experience}",
        ],
        [
            $"SAVES: POISON {e.Saves[0]}  STONE {e.Saves[1]}  WAND {e.Saves[2]}",
            $"       BREATH {e.Saves[3]}  SPELL {e.Saves[4]}",
        ]);

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, "BESTIARY", Chrome.White);
        if (entries.Count == 0)
            Chrome.Text(f, font, 2, FirstRow, "NO MONSTER FOUGHT YET.", Chrome.Grey);
        else
        {
            Chrome.TextRight(f, font, 38, 1, entries.Count > PageRows
                ? $"{_top + 1}-{Math.Min(_top + PageRows, entries.Count)} OF {entries.Count}" : $"{entries.Count} MET", Chrome.Grey);
            for (int l = 0; l < PageRows && _top + l < entries.Count; l++)
            {
                bool chosen = _top + l == _selected;
                Chrome.Text(f, font, 2, FirstRow + l, entries[_top + l].Name, chosen ? Chrome.White : Chrome.Cyan);
                if (chosen)
                    Chrome.Text(f, font, 1, FirstRow + l, ">", Chrome.Yellow);
            }
            DrawChosen(f, entries[_selected]);
        }
        var b = input.Bindings;
        Chrome.Text(f, font, 2, HelpRow, input.LastDevice switch
        {
            InputDevice.Mouse => "POINT: CHOOSE  RIGHT CLICK: BACK",
            var d => $"{PromptLabels.For(b, GameAction.MenuUp, d)}/DOWN CHOOSE  {PromptLabels.For(b, GameAction.Cancel, d)} BACK",
        }, Chrome.Grey);
    }

    private void DrawChosen(IndexedFrame f, BestiaryEntry e)
    {
        int y = DetailRow * 8;
        if (art?.Monster(e.Met.Picture, false, e.Met.Disk) is { } icon)
        {
            f.FillRect(IconX, y, Plate, Plate, 8); // the fight's ground colour; there 0 and 8 trade places, so the icon's 8 is black
            var seen = icon with { Pixels = [.. icon.Pixels.Select(v => v == 8 ? (byte)0 : v)], Clear = icon.Clear ?? [.. icon.Pixels.Select(v => v == 0)] };
            CombatArt.Draw(f, seen, IconX + (Plate - icon.Width) / 2, y + (Plate - icon.Height) / 2, false, (IconX, y, IconX + Plate, y + Plate));
        }
        Chrome.Text(f, font, FiguresColumn, DetailRow, e.Name, Chrome.White);
        var (beside, below) = Figures(e);
        for (int i = 0; i < beside.Count; i++)
            Chrome.Text(f, font, FiguresColumn, DetailRow + 1 + i, beside[i], Chrome.Green);
        for (int i = 0; i < below.Count; i++)
            Chrome.Text(f, font, 2, DetailRow + 7 + i, below[i], Chrome.Green);
    }
}
