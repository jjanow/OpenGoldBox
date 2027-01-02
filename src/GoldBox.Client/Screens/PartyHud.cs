using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

/// <summary>
/// QoL PARTY HUD (GBC's HUD, docs/info-panels.md; no original has it): a strip of the party beside the frame
/// (<see cref="GoldBoxGame.SidePanels"/>, before the automap). Per
/// member three rows: the name (cyan; white for the current member, light red out of play), a D when levels are drained,
/// the good effects' count ("+n", green) and the bad ones' ("-n", red; <see cref="EffectLabels.Count"/>); an HP bar (green, yellow under half, red
/// under a quarter) with HP / maximum; the experience still needed for the next level (TRAIN when there is enough,
/// MAX when no class can rise) and the level with the race's limit ("L5/7"). Read only, from the records as they are.
/// </summary>
public sealed class PartyHud(Func<TextFont?> font, Func<bool> on, Func<IReadOnlyList<EclCharacter>> members,
    Func<ClientResources?> resources, Func<EclCharacter?>? current = null)
{
    private IndexedFrame? _frame;

    /// <summary>The strip for <see cref="GoldBoxGame.SidePanels"/>: drawn now, or null while not <see cref="Shown"/>.</summary>
    public IndexedFrame? Picture()
    {
        if (!Shown)
            return null;
        _frame ??= new IndexedFrame(Width, Height);
        Draw(_frame);
        return _frame;
    }

    public const int Columns = 16, RowsPerMember = 3, MaxMembers = 8;

    public int Width => Columns * 8;
    public int Height => GoldBoxGame.FrameHeight;

    public bool Shown => on() && font() is not null && members().Count > 0;

    /// <summary>The party side: every member, without the fight's monsters (<see cref="EncounterState.NotParty"/>) and those a script has
    /// <paramref name="loaded"/> for it.</summary>
    public static IReadOnlyList<EclCharacter> PartySide(EclParty? party, Fight? fight, IReadOnlyCollection<EclCharacter>? loaded = null) =>
        party is null ? [] : [.. party.Members.Where(c => (fight is null || !fight.Encounter.NotParty.Contains(c)) && loaded?.Contains(c) != true).Take(MaxMembers)];

    /// <summary>
    /// The party of the screen in front: the party menu's (at the start-up menu or the one after a wipe, where the game
    /// in memory is none or a destroyed one) while that menu is open, else the game's party side.
    /// </summary>
    public static IReadOnlyList<EclCharacter> PartyShown(EclParty? menuParty, EclParty? gameParty, Fight? fight,
        IReadOnlyCollection<EclCharacter>? loaded = null) => menuParty is not null ? PartySide(menuParty, null) : PartySide(gameParty, fight, loaded);

    public void Draw(IndexedFrame f)
    {
        f.Clear(0);
        if (font() is not { } tf)
            return;
        var list = members();
        var t = resources()?.NextLevelOf;
        Chrome.Text(f, tf, 0, 0, "PARTY", Chrome.Grey);
        for (int i = 0; i < list.Count && i < MaxMembers; i++)
            DrawMember(f, tf, list[i], 1 + i * RowsPerMember, t, ReferenceEquals(list[i], current?.Invoke()));
    }

    private static string N(int v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>The HP bar's colour: green from half, yellow from a quarter, else red.</summary>
    public static byte BarColour(int hp, int max) =>
        max <= 0 || hp * 2 >= max ? Chrome.Green : hp * 4 >= max ? Chrome.Yellow : Chrome.LightRed;

    /// <summary>The XP line: "NEXT 1234" (experience still needed), "TRAIN", "MAX", or "" without the program's table.</summary>
    public static string XpText(EclCharacter c, Func<EclCharacter, NextLevel>? next)
    {
        if (next is null)
            return "";
        var n = next(c);
        return n.Needed switch { null => "MAX", <= 0 => "TRAIN", var v => "NEXT " + N(v.Value) };
    }

    /// <summary>The level text: "L5/7" (level / the race's limit), "L5", or "".</summary>
    public static string LevelText(EclCharacter c, Func<EclCharacter, NextLevel>? next)
    {
        if (next is null)
            return "";
        var n = next(c);
        return n.Class < 0 ? "" : n.Limit is { } lim ? $"L{N(n.Level)}/{N(lim)}" : $"L{N(n.Level)}";
    }

    private static void DrawMember(IndexedFrame f, TextFont tf, EclCharacter c, int row, Func<EclCharacter, NextLevel>? t, bool isCurrent)
    {
        byte nameColour = c[CreatureFacts.InPlay] == 0 ? Chrome.LightRed : isCurrent ? Chrome.White : Chrome.Cyan;
        Chrome.Text(f, tf, 0, row, TextCase.Name(Fit(c.Name, 11)), nameColour);
        if (CreatureFacts.Drained(c) > 0)
            Chrome.Text(f, tf, 11, row, "D", 13);
        var (good, bad) = EffectLabels.Count(c);
        if (good > 0)
            Chrome.Text(f, tf, 12, row, TextFont.Plus + N(Math.Min(good, 9)), Chrome.Green);
        if (bad > 0)
            Chrome.Text(f, tf, 14, row, "-" + N(Math.Min(bad, 9)), Chrome.LightRed);
        int hp = c.Hp, max = c.HpMax;
        int y = (row + 1) * 8;
        const int barWidth = 48;
        f.FillRect(0, y + 1, barWidth, 5, 8);
        int fill = max <= 0 ? 0 : Math.Clamp(hp * barWidth / max, hp > 0 ? 1 : 0, barWidth);
        f.FillRect(0, y + 1, fill, 5, BarColour(hp, max));
        Chrome.TextRight(f, tf, Columns - 1, row + 1, $"{N(hp)}/{N(max)}", hp < max ? Chrome.Yellow : Chrome.Green);
        string xp = XpText(c, t);
        Chrome.Text(f, tf, 0, row + 2, Fit(xp, Columns), xp == "TRAIN" ? Chrome.Yellow : Chrome.Grey);
        string lv = LevelText(c, t);
        if (lv.Length > 0 && xp.Length + lv.Length < Columns)
            Chrome.TextRight(f, tf, Columns - 1, row + 2, lv, Chrome.Grey);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

/// <summary>
/// The party HUD as a page over the screen (when the window has no room beside the frame, or to see more): per member
/// the name and class levels, HP, AC, experience, the experience still needed and the race's limit, the drained
/// levels and the effects by name (good green, bad red). Read only. Any action or click closes it.
/// </summary>
public sealed class PartyHudScreen(TextFont font, IScreenHost host, IReadOnlyList<EclCharacter> members, ClientResources resources) : IScreen
{
    private static string N(int v) => v.ToString(CultureInfo.InvariantCulture);

    public GameAction? MapClick(ScreenClick click) => GameAction.Cancel;

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.PartyInfo)
            || input.Pressed(GameAction.Controls))
            host.Pop();
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Text(f, font, 1, 0, "PARTY", Chrome.Grey);
        var t = resources.NextLevelOf;
        for (int i = 0; i < members.Count && i < PartyHud.MaxMembers; i++)
        {
            var c = members[i];
            int row = 1 + i * 3;
            Chrome.Text(f, font, 1, row, TextCase.Name(Fit(c.Name, 15)), c[CreatureFacts.InPlay] == 0 ? Chrome.LightRed : Chrome.Cyan);
            Chrome.Text(f, font, 17, row, Fit(CreatureFacts.LevelsText(c), 8), Chrome.White);
            int hp = c.Hp, max = c.HpMax;
            Chrome.Text(f, font, 26, row, $"HP {N(hp)}/{N(max)}", PartyHud.BarColour(hp, max));
            Chrome.Text(f, font, 1, row + 1, $"AC {CreatureFacts.SixtyMinus(c[CreatureFacts.Ac])}", Chrome.Green);
            Chrome.Text(f, font, 7, row + 1, Fit($"EXP {N(CreatureFacts.Experience(c))}", 13), Chrome.Green);
            string xp = PartyHud.XpText(c, t), lv = PartyHud.LevelText(c, t);
            Chrome.Text(f, font, 21, row + 1, Fit(xp == "MAX" ? "NO MORE LEVELS" : xp, 12), xp == "TRAIN" ? Chrome.Yellow : Chrome.Grey);
            Chrome.TextRight(f, font, 39, row + 1, lv, Chrome.Grey);
            int col = 2;
            if (CreatureFacts.Drained(c) is var d && d > 0)
            {
                string dt = $"DRAINED {N(d)}";
                Chrome.Text(f, font, col, row + 2, dt, 13);
                col += dt.Length + 1;
            }
            foreach (var e in c.Effects)
            {
                if (e.Length == 0)
                    continue;
                var (name, kind) = EffectLabels.Of(e[0]);
                if (col + name.Length > 39)
                {
                    Chrome.Text(f, font, Math.Min(col, 37), row + 2, "..", Chrome.Grey);
                    break;
                }
                Chrome.Text(f, font, col, row + 2, name, kind switch { EffectKind.Good => Chrome.Green, EffectKind.Bad => Chrome.LightRed, _ => Chrome.Grey });
                col += name.Length + 1;
            }
        }
        string help = input.LastDevice == InputDevice.Mouse ? "CLICK TO GO BACK"
            : $"{PromptLabels.For(input.Bindings, GameAction.Cancel, input.LastDevice)} BACK";
        Chrome.Text(f, font, 1, 24, help, Chrome.Grey);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}
