using GoldBox.Client.Input;
using GoldBox.Core.Explore;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// What the import found wrong with the player's game folder (files missing, so parts cannot be played), shown once, over the
/// game's first screen, in the run that imported it. Any key, button or click goes on to the game.
/// </summary>
public sealed class ImportNoticeScreen(TextFont font, string game, IReadOnlyList<string> warnings, IScreenHost host) : IScreen
{
    private const int Width = Chrome.Columns - 2, First = 5, Last = 20;

    /// <summary>The lines shown, cut to the page with a count of the warnings left out.</summary>
    public IReadOnlyList<string> Lines { get; } = Page(warnings);

    private static List<string> Page(IReadOnlyList<string> warnings)
    {
        var o = new List<string>();
        for (int i = 0; i < warnings.Count; i++)
        {
            var lines = ScreenText.Wrap(warnings[i].ToUpperInvariant(), Width);
            bool last = i == warnings.Count - 1;
            if (o.Count + lines.Count > Last - First + (last ? 1 : 0))
            {
                o.Add($"AND {warnings.Count - i} MORE");
                break;
            }
            o.AddRange(lines);
        }
        return o;
    }

    private bool _done;

    public GameAction? MapClick(ScreenClick click)
    {
        Leave();
        return null;
    }

    public void Update(ActionInput input)
    {
        if (input.NewInput is not null || input.Clicks.Count > 0)
            Leave();
    }

    private void Leave()
    {
        if (_done)
            return;
        _done = true;
        host.Pop();
    }

    public void Draw(IndexedFrame frame, ActionInput input)
    {
        frame.Clear(0);
        Chrome.Text(frame, font, 1, 1, game.ToUpperInvariant(), Chrome.White);
        Chrome.Text(frame, font, 1, 3, "PROBLEMS WITH THE GAME FOLDER:", Chrome.LightRed);
        for (int i = 0; i < Lines.Count; i++)
            Chrome.Text(frame, font, 1, First + i, Lines[i], Chrome.Yellow);
        Chrome.Text(frame, font, 1, 22, "FIX THE FOLDER AND START AGAIN, OR", Chrome.Grey);
        Chrome.Text(frame, font, 1, 23, "PRESS ANY KEY TO PLAY WITHOUT THEM.", Chrome.Grey);
    }
}
