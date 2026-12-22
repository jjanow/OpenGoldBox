using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

/// <summary>What the party tools work on: the running game's party and the program's tables (docs/party-tools.md).</summary>
public sealed partial class PartyToolsContext
{
    public required Func<EclParty?> Party { get; init; }
    public required ClientSettings Settings { get; init; }
    /// <summary>The training hall's tables (experience, hall bits, hit dice, level stats); null = no level tools.</summary>
    public TrainingTables? Training { get; init; }
    /// <summary>The ITEMS table for the stat recalculation START 0x1758 after a change; null = weight and count only.</summary>
    public BaseItemTable? ItemTypes { get; init; }
    /// <summary>The game's generator (hit dice of a level up).</summary>
    public Func<ushort, ushort> Random { get; init; } = _ => 0;
    /// <summary>The effect engine out of combat (the rest's heal 0x2C647, Restoration's level seams) for a party.</summary>
    public Func<EclParty, EffectHandlers>? Effects { get; init; }
    /// <summary>The spell table (Restoration through <see cref="FightSpells"/>); null = no fix drain.</summary>
    public SpellTable? Spells { get; init; }
    public Func<int, string?> SpellName { get; init; } = _ => null;
    public RaceHackStore Races { get; init; } = new();
    /// <summary>Called after each tool: the party list takes the members' new values (it shows them as last drawn).</summary>
    public Action Changed { get; init; } = () => { };

    /// <summary>A Curse of the Azure Bonds game (docs/party-tools.md "On Curse"): the tools run Curse's routines (its
    /// training, class recalculation, Restoration, item recalculation); PoR's class conversions are not offered.</summary>
    public bool Cotab { get; init; }
    /// <summary>Curse's program with its training tables (<c>--cotab DIR</c>; a module carries no hit dice, class bits nor
    /// Constitution table): LEVEL UP on Curse. Null = no level up on Curse.</summary>
    public GoldBox.Characters.CotabProgram? CotabHall { get; init; }
    /// <summary>Curse's record recalculation after an item change (<c>tpov_00ed:0c20</c>, the kit's); null = PoR's START
    /// 0x1758 (<see cref="ItemTypes"/>).</summary>
    public Action<EclCharacter>? Recalculate { get; init; }
    /// <summary>Curse's class recalculation <c>tpov_00fe:03c6</c> (THAC0, saves, spell slots, thief skills): FIX STATS on Curse.</summary>
    public Action<EclCharacter>? ClassRecalc { get; init; }
    /// <summary>Curse's experience table DS:4293 (its Restoration, FIX DRAIN on Curse); null = no fix drain on Curse.</summary>
    public byte[]? CotabExperienceRows { get; init; }

    /// <summary>A Secret of the Silver Blades game (docs/party-tools.md "On SotSB"): the tools run SotSB's routines (its
    /// training, class recalculation <see cref="ClassRecalc"/>, stat recalculation <see cref="Recalculate"/>, heal); no
    /// FIX DRAIN (SotSB has no Restoration) and no class conversion.</summary>
    public bool Sotsb { get; init; }
    /// <summary>SotSB's training routine <c>tpov_00ef:4a8e</c> on the program's data segment (the start menu's, from the
    /// game folder's START.EXE or a module's rebuilt one): LEVEL UP on SotSB. Null = no level up on SotSB.</summary>
    public SotsbTraining? SotsbHall { get; init; }

    /// <summary>The context of the running game of <paramref name="player"/> (its party, tables, generator, camp effects).
    /// <paramref name="cotabProgram"/>: Curse's program (<c>--cotab DIR</c>), for LEVEL UP on a Curse game;
    /// <paramref name="sotsbTraining"/>: SotSB's training (the start menu's hooks), for LEVEL UP on a SotSB game.</summary>
    public static PartyToolsContext For(ClientPlayer player, ClientSettings settings, RaceHackStore races,
        GoldBox.Characters.CotabProgram? cotabProgram = null, SotsbTraining? sotsbTraining = null)
    {
        var kit = player.Game()?.Kit;
        var running = player.Game();
        // CoK's kit has Curse's shape (Program = Cotab): its game decides, and none of Curse's routines run on it.
        bool cok = running is { Content.Game: var gc } && (gc == GoldBox.Data.Games.GameProfiles.Cok || gc == GoldBox.Data.Games.GameProfiles.Dkk);
        bool cotab = !cok && kit is { Program: FightProgram.Cotab, Sotsb: false };
        bool sotsb = running is { Content.Game: var gp } && gp == GoldBox.Data.Games.GameProfiles.Sotsb;
        return new()
        {
            Party = () => player.Game()?.Memory.Party,
            Settings = settings,
            Training = cotab || sotsb || cok ? null : player.Resources.Training, // PoR's hall tables: never on a later game's record
            ItemTypes = player.Resources.ItemTypes,
            Random = n => player.Game() is { } g ? g.Rng.Next(n) : (ushort)0,
            Effects = player.CampEffects,
            Spells = cotab ? kit!.Spells : sotsb || cok ? null : player.Resources.Spells, // SotSB, CoK: no Restoration, no FIX DRAIN
            SpellName = sotsb ? SotsbSpellNames(running!.Content) ?? player.Resources.SpellName : player.Resources.SpellName,
            Races = races,
            Changed = player.RefreshRoster,
            Cok = cok,
            CokRecalcs = cok ? kit?.CokRecalc : null,
            CokHall = cok ? kit?.CokTraining : null,
            Cotab = cotab,
            CotabHall = cotab && cotabProgram is { HasCreationTables: true } ? cotabProgram : null,
            // SotSB: its stat recalculation tpov_0151:2141 (the VM's, from the folder's program or the module's rules
            // files); without it the record is kept as it is (PoR's START 0x1758 would write PoR's offsets).
            Recalculate = cotab ? kit!.Recalculate
                : sotsb ? running!.Vm.SotsbStatRecalc ?? (_ => { })
                : null,
            // SotSB: its class recalculation tpov_0164:0366 (the VM's: it reads the equipment table the stat pass filled)
            ClassRecalc = cotab ? kit!.CotabClassRecalc : sotsb ? running!.Vm.SotsbClassRecalc : null,
            CotabExperienceRows = cotab ? kit!.CotabExperienceRows : null,
            Sotsb = sotsb,
            SotsbHall = sotsb && running!.Vm.SotsbClassRecalc is not null ? sotsbTraining : null,
        };
    }

    /// <summary>SotSB's spell names (DS:348B + 35·id, 117 spells) for the learn page: a module's, else the game folder's
    /// program; null when neither has them (PoR's 56 names would be wrong).</summary>
    private static Func<int, string?>? SotsbSpellNames(GoldBox.Data.Games.IGameContent content)
    {
        var names = content.ModuleSpellNames()
            ?? (content is GoldBox.Data.Por.DaxGameDirectory d ? GoldBox.Data.Sotsb.SotsbProgram.Open(d)?.SpellNames() : null);
        return names is { Count: > 0 } n ? id => id >= 1 && id <= n.Count && n[id - 1] is { Length: > 0 } s ? s : null : null;
    }
}

/// <summary>
/// PARTY TOOLS (the Gold Box Companion's party care, GBC.txt section 2; docs/party-tools.md), opened from the
/// controls screen while exploring when any tool is on in OPTIONS > CHEATS: level up without a hall, fix stats,
/// encamp-fix (and fix drain), race hack / restore races, PoR class conversions, inventory copy. Not a screen of the
/// original program. Keyboard, mouse and pad each work it: up / down (keys, d-pad, stick, hover) pick a row, Confirm or a
/// click chooses, Cancel or a right click goes back.
/// </summary>
public sealed partial class PartyToolsScreen : IScreen
{
    private readonly TextFont _font;
    private readonly IScreenHost _host;
    private readonly PartyToolsContext _x;

    private sealed record Page(string Title, IReadOnlyList<string> Lines, IReadOnlyList<(string Label, Action Run)> Rows);

    private readonly Stack<Page> _pages = new();
    private int _selected, _top;
    private string _note = "";

    /// <summary>Spells still to choose after a level up (member, the list of that level).</summary>
    private readonly Queue<(EclCharacter Who, IReadOnlyList<int> List)> _learn = new();

    private const int FirstRow = 3, LastRow = 20;

    public PartyToolsScreen(TextFont font, IScreenHost host, PartyToolsContext context)
    {
        _font = font;
        _host = host;
        _x = context;
        _pages.Push(Main());
    }

    private Page Current => _pages.Peek();

    /// <summary>The selected row's label and the note (tests).</summary>
    public string SelectedLabel => Current.Rows[_selected].Label;
    public string Note => _note;
    public IReadOnlyList<string> RowLabels => [.. Current.Rows.Select(r => r.Label)];

    private IReadOnlyList<EclCharacter> Members => _x.Party()?.Members ?? [];

    private static string N(int v) => v.ToString(CultureInfo.InvariantCulture);

    private Page Main()
    {
        var s = _x.Settings;
        var rows = new List<(string, Action)>();
        if (s.ToolLevelUp && (PodLevelUpOn || CokLevelUpOn || _x.Training is not null || _x.CotabHall is not null || (_x.SotsbHall is not null && _x.ClassRecalc is not null)))
            rows.Add(("LEVEL UP", () => Open(PickMember("LEVEL UP WHOM?", LevelUp))));
        if (s.ToolFixStats && (_x.Pod ? _x.PodRecalcs is not null : _x.Cok ? _x.CokRecalcs is not null : _x.Cotab || _x.Sotsb ? _x.ClassRecalc is not null : _x.Training is not null))
            rows.Add(("FIX STATS (THE PARTY)", FixStats));
        if (s.ToolEncampFix && (_x.Effects is not null || _x.Pod))
            rows.Add((FixDrainOn ? "ENCAMP-FIX AND FIX DRAIN" : "ENCAMP-FIX (THE PARTY)", EncampFix));
        if (s.ToolRaceHack)
        {
            rows.Add(("RACE HACK (THE PARTY)", RaceHack));
            if (_x.Races.Any)
                rows.Add(("RESTORE RACES", RestoreRaces));
        }
        if (s.ToolClassConversion && _x.Training is not null && !_x.Cotab && !_x.Sotsb && !_x.Cok) // PoR's (GBC 2.31) only
            rows.Add(("CLASS CONVERSION", () => Open(PickMember("CONVERT WHOM?", c => Open(ConvertPage(c))))));
        if (s.ToolInventoryCopy)
            rows.Add(("INVENTORY COPY", () => Open(PickMember("COPY WHOSE ITEMS?", from =>
                Open(PickMember($"COPY {from.NameInText.ToUpperInvariant()}'S ITEMS TO?", to => Copy(from, to), except: from))))));
        rows.Add(("BACK", Back));
        return new Page("PARTY TOOLS (CHEATS)", rows.Count == 1 ? ["NO TOOL IS ON: OPTIONS > CHEATS."] : [], rows);
    }

    /// <summary>FIX DRAIN runs with ENCAMP-FIX: on, with a Restoration to run (not on SotSB and CoK, which have none: a drained
    /// level comes back by training, as in the program; docs/party-tools.md sections 6b and 6d).</summary>
    private bool FixDrainOn => _x.Settings.ToolFixDrain && !_x.Sotsb && !_x.Cok && (!_x.Pod || PodFixDrainOn);

    private Page PickMember(string title, Action<EclCharacter> then, EclCharacter? except = null)
    {
        var rows = new List<(string, Action)>();
        foreach (var c in Members)
            if (!ReferenceEquals(c, except))
            {
                var who = c;
                rows.Add((MemberRow(c), () => then(who)));
            }
        rows.Add(("BACK", Back));
        return new Page(title, [], rows);
    }

    private static string MemberRow(EclCharacter c)
    {
        var lv = new List<string>();
        int classes = c.Layout?.Slot(CreatureField.Levels)?.Count ?? 8; // SotSB: seven (no monk), the old levels after them
        for (int k = 0; k < classes; k++)
            if ((sbyte)c[PartyTools.Levels + k] > 0)
                lv.Add(N((sbyte)c[PartyTools.Levels + k]));
        return $"{Fit(c.Name.ToUpperInvariant(), 13),-14}{Fit("L" + string.Join("/", lv), 9),-10}HP {N(c.Hp)}/{N(c.HpMax)}";
    }

    private void Recalc(EclCharacter c)
    {
        if (PodRecalc(c) || CokRecalculate(c))
            return;
        if (_x.Recalculate is { } cotab)
            cotab(c);
        else if (_x.ItemTypes is { } items)
            StatRecalc.Recalculate(c, items);
        else
        {
            Carrying.RecalculateWeight(c);
            c[StatRecalc.ItemCount] = (byte)Math.Min(c.Items.Count, 255);
        }
    }

    // ---- Tools --------------------------------------------------------------------------------------------------------

    private void LevelUp(EclCharacter c)
    {
        var held = new List<int>();
        int Learn(IReadOnlyList<int> list)
        {
            int first = list[0];
            _learn.Enqueue((c, [.. held, .. list])); // the spells held for earlier levels are still to choose
            held.Add(first);
            return first;
        }
        int n = _x.Pod ? PodLevelUp(c, Learn)
            : _x.Cok ? CokLevelUp(c, Learn)
            : _x.CotabHall is { } ds
            ? GoldBox.Characters.CotabPartyTools.LevelUp(c, ds, _x.Random, Learn, GoldBox.Characters.CotabTraining.Fixes.Fixed)
            : _x.SotsbHall is { } tr
                ? SotsbPartyTools.LevelUp(c, tr, _x.ClassRecalc!, m => _x.Random((ushort)m), Learn)
                : PartyTools.LevelUp(c, _x.Training!, _x.Random, Learn);
        foreach (int s in held)
            SetKnown(c, s, 0); // the level-up wrote the first of each list; the player's choices go in their place
        Recalc(c);
        _x.Changed();
        Back();
        _note = n == 0
            ? (c[PartyTools.Status] != 0 ? $"{c.NameInText.ToUpperInvariant()} IS NOT OKAY." : $"{c.NameInText.ToUpperInvariant()} CANNOT RISE YET.")
            : $"{c.NameInText.ToUpperInvariant()} TRAINED {N(n)} TIME{(n == 1 ? "" : "S")}.";
        NextLearn();
    }

    /// <summary>The level-up's spell choices, one page each (the hall's Learn list repeats until one is chosen).</summary>
    private void NextLearn()
    {
        if (!_learn.TryPeek(out var l))
            return;
        var rows = new List<(string, Action)>();
        foreach (int spell in l.List)
        {
            if (l.Who[CreatureField.SpellsKnown + spell] != 0)
                continue; // chosen for an earlier level
            int s = spell;
            rows.Add(($"{N(s),3} {(_x.SpellName(s) ?? "SPELL").Trim().ToUpperInvariant()}", () =>
            {
                _learn.Dequeue();
                SetKnown(l.Who, s, 1);
                _pages.Pop();
                _note = $"{l.Who.NameInText.ToUpperInvariant()} LEARNED {_x.SpellName(s)?.Trim().ToUpperInvariant() ?? $"SPELL {N(s)}"}.";
                NextLearn();
            }));
        }
        Open(new Page($"{l.Who.NameInText.ToUpperInvariant()}: LEARN WHICH SPELL?", [], rows) { });
    }

    private void FixStats()
    {
        foreach (var c in Members)
        {
            if (_x.Pod || _x.Cok)
            {
                Recalc(c); // PoD, CoK: stat, class, stat (PodPartyTools.FixStats, CokPartyTools.Recalculate)
                continue;
            }
            if (_x.Cotab || _x.Sotsb)
                _x.ClassRecalc!(c); // Curse's tpov_00fe:03c6 / SotSB's tpov_0164:0366, as after their level changes
            else
                PartyTools.FixStats(c, _x.Training!.Levels);
            Recalc(c);
        }
        _x.Changed();
        _note = "THAC0, SAVES AND SPELL SLOTS FIXED.";
    }

    private void EncampFix()
    {
        if (_x.Pod)
        {
            PodEncampFix();
            _x.Changed();
            return;
        }
        if (_x.Party() is not { } party || _x.Effects is not { } make)
            return;
        var effects = make(party);
        FightSpells? spells = FixDrainOn && _x.Spells is { } table && (!_x.Cotab || _x.CotabExperienceRows is not null)
            ? new FightSpells(table, effects, _x.Random) { Cotab = _x.Cotab, CotabExperienceRows = _x.CotabExperienceRows }
            : null;
        int healed = 0, restored = 0;
        foreach (var c in party.Members)
        {
            if (spells is not null)
                restored += _x.Cotab ? PartyTools.CotabFixDrain(c, spells) : PartyTools.FixDrain(c, spells);
            healed += PartyTools.EncampFix(c, m => effects.RestoreHitPoints(m, 1, false));
            Recalc(c);
        }
        _x.Changed();
        _note = restored > 0 ? $"{N(healed)} HP HEALED, {N(restored)} LEVELS RESTORED." : $"{N(healed)} HP HEALED.";
    }

    private void RaceHack()
    {
        if (_x.Party() is not { } party)
            return;
        int n = _x.Races.Hack(party);
        RacesChanged(party);
        _x.Changed();
        _pages.Pop();
        _pages.Push(Main());
        _note = n == 0 ? "NO DEMI-HUMAN TO CHANGE." : $"{N(n)} MEMBERS ARE HUMAN NOW.";
    }

    private void RestoreRaces()
    {
        if (_x.Party() is not { } party)
            return;
        int n = _x.Races.Restore(party);
        RacesChanged(party);
        _x.Changed();
        _pages.Pop();
        _pages.Push(Main());
        _selected = 0;
        _note = $"{N(n)} RACES RESTORED.";
    }

    private static readonly string[] ClassNames = ["CLERIC", "DRUID", "FIGHTER", "PALADIN", "RANGER", "MAGIC-USER", "THIEF", "MONK"];

    private Page ConvertPage(EclCharacter c)
    {
        var rows = new List<(string, Action)>();
        var lines = new List<string>();
        foreach (var (from, to) in PartyTools.Conversions)
        {
            var why = PartyTools.CanConvert(c, from, to, _x.Training!.Data);
            if (why == PartyTools.ConvertRefusal.None)
                rows.Add(($"{ClassNames[from]} TO {ClassNames[to]}", () =>
                {
                    PartyTools.ConvertClass(c, from, to, _x.Training!.Levels);
                    Recalc(c);
                    _x.Changed();
                    _pages.Pop();
                    _pages.Pop();
                    _selected = 0;
                    _note = $"{c.NameInText.ToUpperInvariant()} IS A {ClassNames[to]} NOW.";
                }));
            else if (c[PartyTools.ClassByte] == from)
                lines.Add($"{ClassNames[to]}: " + why switch
                {
                    PartyTools.ConvertRefusal.NotLevelOne => "LEVEL 1 ONLY",
                    PartyTools.ConvertRefusal.Abilities => "ABILITIES TOO LOW",
                    PartyTools.ConvertRefusal.Alignment => "ALIGNMENT NOT ALLOWED",
                    _ => "SINGLE CLASS ONLY",
                });
        }
        if (rows.Count == 0 && lines.Count == 0)
            lines.Add("ONLY A LEVEL 1 FIGHTER OR THIEF.");
        lines.Add("ITEMS ARE NOT CHECKED (GBC: NONE).");
        rows.Add(("BACK", Back));
        return new Page("CONVERT " + c.Name.ToUpperInvariant(), lines, rows);
    }

    private void Copy(EclCharacter from, EclCharacter to)
    {
        int n = PartyTools.CopyInventory(from, to);
        Recalc(to);
        _x.Changed();
        _pages.Pop();
        _pages.Pop();
        _selected = 0;
        _note = $"{N(n)} ITEMS COPIED TO {to.NameInText.ToUpperInvariant()}.";
    }

    // ---- Paging and input (as the character manager) ------------------------------------------------------------------

    private void Open(Page p)
    {
        _pages.Push(p);
        _selected = 0;
        _top = 0;
    }

    private void Back()
    {
        if (_learn.Count > 0 && _pages.Count > 1 && Current.Title.EndsWith("LEARN WHICH SPELL?", StringComparison.Ordinal))
            return; // the hall's Learn list has no way out: a spell must be chosen
        if (_pages.Count == 1)
        {
            _host.Pop();
            return;
        }
        _pages.Pop();
        _selected = 0;
        _top = 0;
    }

    private int ListTop => FirstRow + (Current.Lines.Count == 0 ? 0 : Math.Min(Current.Lines.Count, 8) + 1);
    private int Visible => Math.Max(1, LastRow - ListTop + 1 - (Scrolls ? 1 : 0));
    private bool Scrolls => Current.Rows.Count > LastRow - ListTop + 1;
    private int MoreRow => ListTop + Visible;

    private int? RowOf(int i)
    {
        int l = i - _top;
        return l >= 0 && l < Visible ? ListTop + l : null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (Scrolls && click.Y / 8 == MoreRow)
        {
            _top = _top + Visible >= Current.Rows.Count ? 0 : Math.Min(_top + Visible, Current.Rows.Count - Visible);
            return null;
        }
        for (int i = 0; i < Current.Rows.Count; i++)
            if (RowOf(i) is { } r && click.Y / 8 == r)
            {
                _selected = i;
                return GameAction.Confirm;
            }
        return null;
    }

    public void Hover(int x, int y)
    {
        for (int i = 0; i < Current.Rows.Count; i++)
            if (RowOf(i) is { } r && y / 8 == r)
                _selected = i;
    }

    public void Update(ActionInput input)
    {
        int n = Current.Rows.Count;
        if (input.Pressed(GameAction.MenuUp))
            _selected = (_selected + n - 1) % n;
        if (input.Pressed(GameAction.MenuDown))
            _selected = (_selected + 1) % n;
        if (_selected < _top)
            _top = _selected;
        else if (_selected >= _top + Visible)
            _top = _selected - Visible + 1;
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            Back();
            return;
        }
        if (input.Pressed(GameAction.Confirm))
        {
            _note = "";
            Current.Rows[_selected].Run();
            input.Swallow();
        }
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        var p = Current;
        Chrome.Text(f, _font, 2, 1, Fit(p.Title, 36), Chrome.White);
        int row = FirstRow;
        foreach (var line in p.Lines.Take(8))
            Chrome.Text(f, _font, 2, row++, Fit(line, 36), Chrome.Green);
        for (int i = 0; i < p.Rows.Count; i++)
            if (RowOf(i) is { } r)
                Chrome.Text(f, _font, 2, r, Fit(p.Rows[i].Label, 36), i == _selected ? Chrome.White : Chrome.Cyan);
        if (RowOf(_selected) is { } sel)
            Chrome.Text(f, _font, 1, sel, ">", Chrome.Yellow);
        if (Scrolls)
            Chrome.Text(f, _font, 2, MoreRow, $"MORE ({_top + 1}-{Math.Min(_top + Visible, p.Rows.Count)} OF {p.Rows.Count})", Chrome.Grey);
        var b = input.Bindings;
        string help = input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Gamepad)} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
            InputDevice.Mouse => "CLICK TO CHOOSE  RIGHT CLICK: BACK",
            _ => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Keyboard)} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
        };
        Chrome.Text(f, _font, 2, 22, Fit(help, 37), Chrome.Grey);
        if (_note.Length > 0)
            Chrome.Text(f, _font, 2, 23, Fit(_note, 37), Chrome.Yellow);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}
