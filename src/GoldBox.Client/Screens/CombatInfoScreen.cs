using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

/// <summary>
/// QoL COMBAT INFO (GBC's combat view and creature hover, docs/info-panels.md; no original has it): a page over the
/// combat screen with two views. CREATURE: one creature's live record (side, race and class or hit dice, status, HP,
/// AC, THAC0, movement, attacks and damage, abilities, saving throws, resistances and effects with their minutes).
/// MAP: the whole 50 × 25 arena with every creature on it (party cyan, enemies red, helpless magenta, the selected one
/// white, the combat view's 7 × 7 window outlined) and a list of both sides with HP and held / asleep / helpless marks.
/// <para>
/// Read only: it reads the records and the combat map while the fight's logic is parked on its request (nothing answers
/// the request while the page is up, so the fight waits), and calls no rule, handler or recalculation. It never touches
/// the key buffer: the screen opens it before the combat screen reads keys (<see cref="InfoPanels"/>).
/// </para>
/// Keyboard / pad: left / right (or the member keys) the previous / next creature, up / down in the MAP list,
/// Confirm switches between the views, Cancel or the info key closes. Mouse: point at a creature on the map or in the
/// list to select it, click to show it, click the words on the bottom row, right click closes.
/// </summary>
public sealed class CombatInfoScreen : IScreen
{
    private const int MapCol = 1, MapRow = 1, Cell = 4, ListRow = 15, ListRows = 7, ListColumns = 2, ColumnWidth = 19,
        WordsRow = 23;
    private const byte PartyColour = Chrome.Cyan, EnemyColour = Chrome.LightRed, HelplessColour = 13, OutColour = 8;

    private readonly TextFont _font;
    private readonly IScreenHost _host;
    private readonly CombatView _view;
    private readonly ClientResources _res;
    private readonly List<EclCharacter> _list;
    private int _selected;
    private int _top;

    /// <summary>The page shows the MAP view (else the CREATURE view).</summary>
    public bool MapView { get; private set; }

    public CombatInfoScreen(TextFont font, IScreenHost host, CombatView view, ClientResources resources, EclCharacter? first = null)
    {
        _font = font;
        _host = host;
        _view = view;
        _res = resources;
        // The fight's list in its order (party first as the program builds it), a copy: the page never changes it.
        _list = [.. view.Fight?.List ?? []];
        _selected = first is not null && _list.IndexOf(first) is >= 0 and var i ? i : 0;
    }

    /// <summary>The creature the page shows, or null in a fight with nobody.</summary>
    public EclCharacter? Selected => _selected >= 0 && _selected < _list.Count ? _list[_selected] : null;

    /// <summary>
    /// The creature to open on: under the aim cursor while Aim or Manual is up (the program's own pick), else the one
    /// the status panel shows, else the one whose turn it is.
    /// </summary>
    public static EclCharacter? Opening(CombatView view)
    {
        if (view.Mode is CombatMode.Aim or CombatMode.Manual && view.Cursor is var (x, y) && view.Fight?.Map?.At(x, y) is { } at)
            return at;
        return view.Shown ?? view.Current;
    }

    private CombatMap? Map => _view.Fight?.Map as CombatMap;

    private bool IsEnemy(EclCharacter c) => c[CreatureFacts.Hostile] != 0;

    private void Step(int by)
    {
        if (_list.Count == 0)
            return;
        _selected = ((_selected + by) % _list.Count + _list.Count) % _list.Count;
        KeepInList();
    }

    private void KeepInList()
    {
        int page = ListRows * ListColumns;
        if (_selected < _top)
            _top = _selected / ListRows * ListRows;
        else if (_selected >= _top + page)
            _top = (_selected - page) / ListRows * ListRows + ListRows;
    }

    // ---- input ------------------------------------------------------------------------------------------------------

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.CombatInfo) || input.Pressed(GameAction.Controls))
        {
            _host.Pop();
            return;
        }
        if (input.Pressed(GameAction.Confirm))
            MapView = !MapView;
        if (input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.PreviousMember))
            Step(MapView ? -ListRows : -1);
        if (input.Pressed(GameAction.MenuRight) || input.Pressed(GameAction.NextMember))
            Step(MapView ? ListRows : 1);
        if (input.Pressed(GameAction.MenuUp))
            Step(-1);
        if (input.Pressed(GameAction.MenuDown))
            Step(1);
    }

    /// <summary>The list index under a frame pixel: a creature on the MAP view's arena or list, or null.</summary>
    private int? CreatureAt(int x, int y)
    {
        if (!MapView)
            return null;
        int ax = (x - MapCol * 8 - 4) / Cell, ay = (y - MapRow * 8 - 4) / Cell;
        if (x >= MapCol * 8 + 4 && y >= MapRow * 8 + 4 && CombatArena.InArena(ax, ay) && Map?.At(ax, ay) is { } c
            && _list.IndexOf(c) is >= 0 and var k)
            return k;
        int row = y / 8 - ListRow, col = (x / 8 - 1) / ColumnWidth;
        if (row >= 0 && row < ListRows && col is >= 0 and < ListColumns && _top + col * ListRows + row is var i && i < _list.Count)
            return i;
        return null;
    }

    private static readonly string[] Words = ["<PREV", "NEXT>", "MAP", "EXIT"];
    private const int WordsCol = 2;

    private int? WordAt(int col)
    {
        int c = WordsCol;
        for (int i = 0; i < Words.Length; i++)
        {
            string w = i == 2 && MapView ? "CREATURE" : Words[i];
            if (col >= c && col < c + w.Length)
                return i;
            c += w.Length + 2;
        }
        return null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (click.Y / 8 == WordsRow && WordAt(click.X / 8) is { } w)
        {
            switch (w)
            {
                case 0: Step(-1); break;
                case 1: Step(1); break;
                case 2: MapView = !MapView; break;
                default: return GameAction.Cancel;
            }
            return null;
        }
        if (CreatureAt(click.X, click.Y) is { } k)
        {
            _selected = k;
            MapView = false;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        if (CreatureAt(x, y) is { } k)
            _selected = k;
    }

    // ---- drawing ----------------------------------------------------------------------------------------------------

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        if (MapView)
            DrawMap(f);
        else
            DrawCreature(f);
        int c = WordsCol;
        for (int i = 0; i < Words.Length; i++)
        {
            string w = i == 2 && MapView ? "CREATURE" : Words[i];
            Chrome.Text(f, _font, c, WordsRow, w, Chrome.White);
            c += w.Length + 2;
        }
        var b = input.Bindings;
        string help = input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Gamepad)} VIEW  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK  DPAD PICK",
            InputDevice.Mouse => "POINT TO PICK, CLICK TO SHOW",
            _ => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Keyboard)} VIEW  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK  ARROWS PICK",
        };
        Chrome.Text(f, _font, 1, WordsRow + 1, Fit(help, 38), Chrome.Grey);
    }

    private string NameOf(EclCharacter c) => c.Name.Length > 0 ? c.Name : "?";

    private byte SideColour(EclCharacter c) =>
        c[CreatureFacts.InPlay] == 0 ? OutColour : FightRules.IsHelpless(c) ? HelplessColour : IsEnemy(c) ? EnemyColour : PartyColour;

    private static string N(int v) => v.ToString(CultureInfo.InvariantCulture);

    private void DrawCreature(IndexedFrame f)
    {
        Chrome.Text(f, _font, 1, 0, "COMBAT INFO", Chrome.Grey);
        if (Selected is not { } c)
        {
            Chrome.Text(f, _font, 1, 2, "NOBODY IN THIS FIGHT.", Chrome.Grey);
            return;
        }
        Chrome.Text(f, _font, 13, 0, $"{_selected + 1}/{_list.Count}", Chrome.Grey);
        Chrome.Text(f, _font, 1, 1, NameOf(c), SideColour(c));
        Chrome.Text(f, _font, 18, 1, IsEnemy(c) ? "ENEMY" : "PARTY SIDE", IsEnemy(c) ? EnemyColour : PartyColour);
        int row = 2;
        string who = CreatureFacts.IsNpc(c)
            ? $"HIT DICE {N(c[CreatureFacts.HitDice])}"
            : $"{Word(_res.Race(c[CreatureFacts.Race]))} {Word(_res.ClassName(c[CreatureFacts.Class]))} {CreatureFacts.LevelsText(c)}".Trim();
        Chrome.Text(f, _font, 1, row, Fit(who, 38), Chrome.White);
        row++;
        string status = Word(_res.StatusName(c[CreatureFacts.Status]));
        if (status.Length == 0)
            status = "STATUS " + N(c[CreatureFacts.Status]);
        Chrome.Text(f, _font, 1, row, Fit(status, 16), c[CreatureFacts.InPlay] == 0 ? Chrome.LightRed : Chrome.Green);
        char mark = CreatureFacts.Mark(c);
        if (mark != ' ')
            Chrome.Text(f, _font, 18, row, mark switch { 'H' => "HELD", 'S' => "ASLEEP", _ => "HELPLESS" }, HelplessColour);
        if (Map is { } m && m.OnMap(c) && m.Position(c) is var (px, py))
            Chrome.Text(f, _font, 30, row, $"AT {N(px)},{N(py)}", Chrome.Grey);
        row += 2;
        int hp = c[CreatureFacts.Hp], max = c[CreatureFacts.HpMax];
        Label(f, 1, row, "HP", $"{N(hp)}/{N(max)}", hp < max ? Chrome.Yellow : Chrome.Green);
        Label(f, 12, row, "AC", CreatureFacts.SixtyMinus(c[CreatureFacts.Ac]), Chrome.Green);
        Label(f, 19, row, "REAR", CreatureFacts.SixtyMinus(c[CreatureFacts.AcRear]), Chrome.Green);
        Label(f, 28, row, "THAC0", CreatureFacts.SixtyMinus(c[CreatureFacts.Thac0]), Chrome.Green);
        row++;
        Label(f, 1, row, "MOVE", N(c[CreatureFacts.Movement]), Chrome.Green);
        string attacks = AttacksText(c[CreatureFacts.AttacksBase]);
        if (c[CreatureFacts.AttacksBase + 1] > 0)
            attacks += "+" + AttacksText(c[CreatureFacts.AttacksBase + 1]);
        Label(f, 12, row, "ATT", attacks, Chrome.Green);
        Label(f, 23, row, "DMG", $"{N(c[CreatureFacts.DamageDice])}D{N(c[CreatureFacts.DamageSides])}{CreatureFacts.Signed((sbyte)c[CreatureFacts.DamageBonus])}", Chrome.Green);
        row += 2;
        // Abilities in two rows of three; the saving throws' targets under their names (the items' bonus 0x101 last).
        string[] abil = ["STR", "INT", "WIS", "DEX", "CON", "CHA"];
        for (int i = 0; i < 6; i++)
        {
            string v = i == 0 ? CreatureFacts.StrengthText(c) : N(c[CreatureFacts.Abilities + i]);
            Label(f, 1 + i % 3 * 11, row + i / 3, abil[i], v, Chrome.Green);
        }
        row += 3;
        var saves = CreatureFacts.SaveTargets(c);
        string[] saveNames = ["PARA", "PETR", "WAND", "BRTH", "SPEL"];
        Chrome.Text(f, _font, 1, row, "SAVE", Chrome.White);
        for (int i = 0; i < 5; i++)
        {
            Chrome.Text(f, _font, 7 + i * 5, row, saveNames[i], Chrome.Grey);
            Chrome.Text(f, _font, 7 + i * 5, row + 1, N(saves[i]), Chrome.Green);
        }
        if ((sbyte)c[CreatureFacts.SaveBonus] is var sb && sb != 0)
        {
            Chrome.Text(f, _font, 33, row, "ITEM", Chrome.Grey);
            Chrome.Text(f, _font, 33, row + 1, CreatureFacts.Signed(sb), Chrome.Yellow);
        }
        row += 3;
        var resist = c.Effects.Where(e => e.Length > 0 && EffectLabels.IsResistance(e[0])).ToList();
        var others = c.Effects.Where(e => e.Length > 0 && !EffectLabels.IsResistance(e[0])).ToList();
        if (resist.Count > 0)
        {
            Chrome.Text(f, _font, 1, row, "RESISTS", Chrome.White);
            row = EffectRows(f, row + 1, resist, 2);
        }
        Chrome.Text(f, _font, 1, row, "EFFECTS", Chrome.White);
        if (others.Count == 0)
            Chrome.Text(f, _font, 9, row, "NONE", Chrome.Grey);
        else
            EffectRows(f, row + 1, others, WordsRow - row - 1);
    }

    private static string AttacksText(byte x2) => x2 % 2 == 0 ? N(x2 / 2) : $"{N(x2 / 2)}.5";

    /// <summary>Effects in two columns from <paramref name="row"/>, at most <paramref name="rows"/> rows; returns the next row.</summary>
    private int EffectRows(IndexedFrame f, int row, List<byte[]> effects, int rows)
    {
        rows = Math.Max(1, rows);
        int shown = Math.Min(effects.Count, rows * 2);
        for (int i = 0; i < shown; i++)
        {
            var e = effects[i];
            var (name, kind) = EffectLabels.Of(e[0]);
            int minutes = e.Length > 2 ? e[1] | e[2] << 8 : 0;
            int col = i % 2 == 0 ? 1 : 20, r = row + i / 2;
            byte colour = kind switch { EffectKind.Good => Chrome.Green, EffectKind.Bad => Chrome.LightRed, _ => Chrome.Grey };
            if (i == shown - 1 && shown < effects.Count)
            {
                Chrome.Text(f, _font, col, r, $"+{N(effects.Count - shown + 1)} MORE", Chrome.Grey);
                break;
            }
            Chrome.Text(f, _font, col, r, Fit(name, 14), colour);
            Chrome.TextRight(f, _font, col + 18, r, minutes == 0 ? "-" : N(Math.Min(minutes, 9999)), Chrome.Grey);
        }
        return row + (shown + 1) / 2 + 1;
    }

    private void Label(IndexedFrame f, int col, int row, string label, string value, byte colour)
    {
        Chrome.Text(f, _font, col, row, label, Chrome.White);
        Chrome.Text(f, _font, col + label.Length + 1, row, value, colour);
    }

    private void DrawMap(IndexedFrame f)
    {
        int x0 = MapCol * 8 + 4, y0 = MapRow * 8 + 4;
        int w = CombatArena.Width * Cell, h = CombatArena.Height * Cell;
        f.FillRect(x0 - 1, y0 - 1, w + 2, h + 2, 8);
        f.FillRect(x0, y0, w, h, 0);
        // The combat screen's 7 × 7 window.
        Outline(f, x0 + _view.ViewX * Cell - 1, y0 + _view.ViewY * Cell - 1, CombatView.ViewSquares * Cell + 2, CombatView.ViewSquares * Cell + 2, 7);
        if (Map is { } m)
            for (int y = 0; y < CombatArena.Height; y++)
                for (int x = 0; x < CombatArena.Width; x++)
                    if (m.At(x, y) is { } c)
                        f.FillRect(x0 + x * Cell, y0 + y * Cell, Cell - 1, Cell - 1,
                            ReferenceEquals(c, Selected) ? Chrome.White : SideColour(c));
        // Beside the map: the selected creature in short.
        int sc = MapCol + (w + 8) / 8 + 1;
        if (Selected is { } s)
        {
            Chrome.Text(f, _font, sc, 1, Fit(NameOf(s), 39 - sc), SideColour(s));
            Chrome.Text(f, _font, sc, 2, $"HP {N(s[CreatureFacts.Hp])}/{N(s[CreatureFacts.HpMax])}", Chrome.Green);
            Chrome.Text(f, _font, sc, 3, $"AC {CreatureFacts.SixtyMinus(s[CreatureFacts.Ac])}", Chrome.Green);
            if (CreatureFacts.Mark(s) is var mk && mk != ' ')
                Chrome.Text(f, _font, sc, 4, mk switch { 'H' => "HELD", 'S' => "ASLEEP", _ => "HELPLESS" }, HelplessColour);
        }
        int party = _list.Count(c => !IsEnemy(c) && c[CreatureFacts.InPlay] != 0);
        int enemies = _list.Count(c => IsEnemy(c) && c[CreatureFacts.InPlay] != 0);
        Chrome.Text(f, _font, sc, 6, $"PARTY {N(party)}", PartyColour);
        Chrome.Text(f, _font, sc, 7, $"ENEMY {N(enemies)}", EnemyColour);
        Chrome.Text(f, _font, sc, 9, "H HELD", HelplessColour);
        Chrome.Text(f, _font, sc, 10, "S ASLEEP", HelplessColour);
        Chrome.Text(f, _font, sc, 11, "! HELPLESS", HelplessColour);
        // The list, two columns of seven, paged with the selection.
        for (int k = 0; k < ListRows * ListColumns && _top + k < _list.Count; k++)
        {
            var c = _list[_top + k];
            int col = 1 + k / ListRows * ColumnWidth, row = ListRow + k % ListRows;
            bool sel = _top + k == _selected;
            if (sel)
                Chrome.Text(f, _font, col, row, ">", Chrome.Yellow);
            Chrome.Text(f, _font, col + 1, row, Fit(NameOf(c), 10), sel ? Chrome.White : SideColour(c));
            Chrome.Text(f, _font, col + 12, row, N(c[CreatureFacts.Hp]), c[CreatureFacts.Hp] < c[CreatureFacts.HpMax] ? Chrome.Yellow : Chrome.Green);
            char mark = c[CreatureFacts.InPlay] == 0 ? '-' : CreatureFacts.Mark(c);
            if (mark != ' ')
                Chrome.Text(f, _font, col + 16, row, mark.ToString(), mark == '-' ? OutColour : HelplessColour);
        }
        if (_list.Count > ListRows * ListColumns)
            Chrome.Text(f, _font, 30, ListRow + ListRows, $"{N(_top + 1)}-{N(Math.Min(_top + ListRows * ListColumns, _list.Count))}/{N(_list.Count)}", Chrome.Grey);
    }

    private static void Outline(IndexedFrame f, int x, int y, int w, int h, byte colour)
    {
        f.FillRect(x, y, w, 1, colour);
        f.FillRect(x, y + h - 1, w, 1, colour);
        f.FillRect(x, y, 1, h, colour);
        f.FillRect(x + w - 1, y, 1, h, colour);
    }

    private static string Word(string? s) => s?.Trim() ?? "";

    private static string Fit(string s, int n) => s.Length > n ? s[..Math.Max(0, n)] : s;
}
