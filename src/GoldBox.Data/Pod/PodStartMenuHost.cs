using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>What the start menu needs from the Client beyond the player: the slot load and save, the roster folders.</summary>
public sealed record PodStartFiles(IPodRoster Roster, Action<PodGame>? Load = null, Action<PodGame>? Save = null);

/// <summary>
/// The start menu (PoD <c>tpov_0075:011f</c>, lane M2's <see cref="PodStartMenuLoop"/>) on a <see cref="PodGame"/>
/// (docs/re/pod-explore.md section 6a): the list as a vertical menu of the program's names (<c>PartyMsg.MenuEntry*</c>,
/// DS:11B9 + 0x2A·k), the questions as Yes / No menus, the commands: Create <see cref="PodCharacterCreation"/>, Drop
/// <see cref="PodDrop"/>, Train <see cref="PodTraining"/>, Add <see cref="PodAdd"/> (with <see cref="PodSotsbImport"/>
/// and <see cref="PodJoin"/>), Remove (<see cref="PodPartyList.Remove"/>), View (the View hook), Load / Save (the Client's
/// slot), Begin, Exit, Modify (<c>tpov_0075:2668</c>, <c>PodStartMenuHost.Modify.cs</c>), the class change
/// (<c>tpov_0102:0e0c</c>, <c>PodStartMenuHost.ClassChange.cs</c>), the icon editor in Create. The program's DS (<see cref="PodProgram"/>) is needed for Create
/// and Train.
/// </summary>
public sealed partial class PodStartMenuHost : IPodStartMenuCalls
{
    // The PoD routines this host stands for (one per line, for the routine ledger's status pass):
    // PoD tpov_0075:011f the party menu (on PodStartMenuLoop)
    // PoD tpov_00aa:3594 the one-line gate (Gate)
    // PoD tpov_0108:2254 the yes / no question (Ask)
    // PoD tpov_0108:1d45 the list window (Pick)
    // PoD tpov_006e:0ad8 the roster writer (WriteOut)

    private readonly PodGame _g;
    private readonly PodStartFiles _files;
    private readonly PodProgram? _program;
    private readonly IReadOnlyDictionary<string, string>? _texts;
    private byte _ae83 = 1;

    /// <summary>The thirteen names in command order (k): MenuEntry0..10, the input entry (k = 11), MenuEntry11 (k = 12).</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>Exit to DOS was answered: the program's end (root:6700(0)).</summary>
    public bool Quitted { get; private set; }

    public PodStartMenuHost(PodGame g, PodStartFiles files, PodProgram? program)
    {
        _g = g;
        _files = files;
        _program = program;
        _texts = g.Content.ModuleTexts();
        var names = new List<string>();
        for (int k = 0; k < PodStartMenu.Count; k++)
        {
            string key = k < 11 ? $"PartyMsg.MenuEntry{k}" : k == 11 ? "PartyMsg.SotsbMenuEntryInput" : "PartyMsg.MenuEntry11";
            names.Add(T(key, ((PodMenuEntry)k).ToString()));
        }
        Names = names;
    }

    private string T(string key, string fallback) => _texts?.GetValueOrDefault(key) is { Length: > 0 } t ? t : fallback;
    private IPodPlayer P => _g.Player;
    private EclParty Party => _g.Memory.Party ??= new EclParty();
    private Span<byte> Globals => _g.Memory.PodGlobals;

    /// <summary>The menu run until Begin or Exit (PoD <c>tpov_0075:011f</c>): the loop's DS cells are the VM's game mode
    /// (DS:880C) and previous mode (DS:880D), written back after each pass. True when the party set out (Begin).</summary>
    public bool Run()
    {
        var m = _g.Memory;
        // The loop reads the global bytes 0x23 / 0x2F and Begin writes 0x2F: a copy kept in step with the live area
        // around each pass (the commands write the live one).
        var globals = new byte[Globals.Length];
        var loop = new PodStartMenuLoop(this, globals, Names)
        {
            D880C = m.GameMode,
            D880D = m.PreviousGameMode,
            D880E = _g.Vm.NewGameAlternate,
        };
        loop.Enter();
        m.GameMode = loop.D880C;
        m.PreviousGameMode = loop.D880D;
        while (true)
        {
            // DS:880C / 880D are the VM's; the loop's copies follow them, and what the loop writes itself (Begin, the
            // start-over) goes back. The commands' own writes (Load's tpov_006e:203e) stay.
            Globals.CopyTo(globals);
            byte c = loop.D880C = m.GameMode, d = loop.D880D = m.PreviousGameMode;
            int loadsBefore = _g.Loads, secretBefore = _g.SecretLoads;
            var r = loop.Pass();
            Globals[PodStartMenu.TrainGlobal] = globals[PodStartMenu.TrainGlobal];
            if (_g.Loads != loadsBefore || _g.SecretLoads != secretBefore)
            {
                // A load in this pass (read s187, tpov_006e:203e): DS:8811 := (DS:AE83 = 1) (:2352-:235c: 1 for Pools,
                // 0 for Secret; the game's Loaded, which the area loop's entry tpov_0040:2a30 reads as DS:8811) and
                // DS:880C := 0 (:2818). A Pools load takes DS:880D and DS:880C from the .PTY (:23b7, :23d1) first; Begin's
                // DS:880C := DS:880D then takes the saved previous mode, and with DS:8811 set picks its start by that
                // mode. A Secret load (PodSecretLoad) reads no modes: Begin starts a new game with its party (s188).
                _g.Memory.GameMode = 0;
                loop.D8811 = _g.Loaded;
            }
            else
            {
                // A game loaded before the menu (--save, the Client's start) still takes Begin's mode (s186 lane R2:
                // the training hall's Begin left mode 0, the start menu's screen, over the script).
                if (loop.D880C != c)
                    _g.Memory.GameMode = loop.D880C;
                if (loop.D880D != d)
                    _g.Memory.PreviousGameMode = loop.D880D;
            }
            if (r == PodStartMenuLoop.Result.Begun)
                return true;
            if (r == PodStartMenuLoop.Result.Quit)
                return false;
        }
    }

    // ---- IPodStartMenuCalls ----------------------------------------------------------------------------------------
    public bool HasCurrent => Party.Current is not null;
    public bool HasParty => Party.Members.Count > 0;
    public byte CurrentNpcByte => Party.Current?[0x147] ?? 0;
    public void Frame() => P.ClearText();
    public void PartyRedraw() { }
    public void BuildList(int count) { }
    public void Window(int kind) { }
    public void FreeList() { }

    public string? Pick(IReadOnlyList<string> names, ref int position)
    {
        if (names.Count == 0)
            return null;
        // tpov_0075:02b0: tpov_0108:1d45(DS:278C "", DS:2B8D "Select", 9, 0xC, 0x26, 0x16, ..., exit 0, last 0), on the
        // screen root:14f4(1) cleared and framed (Frame) with the party list tpov_00ec:07c0 (s186 lane R2: the prompt is
        // DS:278C's empty string, the menu row reads "SELECT" once as DOSBox-X's start-menu/menu_empty shows)
        // the list opens on the kept position [bp-0x20] (s187: DOSBox-X lights the row last picked, e.g. Load Saved Game's
        // row 2 again after the load; the Client lit row 0)
        P.SetListWindow(new PodListWindowSpec(T("Pick.Select", "Select").Trim(), 9, 0xC, 0x26, 0x16, true, Row: position));
        int i = P.Menu("", names, true);
        position = Math.Clamp(i, 0, names.Count - 1);
        return names[position];
    }

    public void Run(PodMenuEntry entry)
    {
        switch (entry)
        {
            case PodMenuEntry.Create: Create(); break;
            case PodMenuEntry.Drop: PodDrop.Run(new DropCalls(this)); break;
            case PodMenuEntry.Train: Train(); break;
            case PodMenuEntry.Add: Add(); break;
            case PodMenuEntry.View:
                if (_g.Hooks.View is { } v)
                    v(_g);
                else
                    P.Refused("VIEW");
                break;
            case PodMenuEntry.Modify: Modify(); break; // PodStartMenuHost.Modify.cs (lane W3)
            case PodMenuEntry.InitializeInput: break;              // tpov_0075:4e86: the input drivers, a machine setting (N)
        }
    }

    /// <summary>
    /// PoD <c>tpov_00aa:3594</c> (read s186): the one-line gate before a command on the current member. DS:C5C3 := 1
    /// around it; each round the word table reset (<c>tpov_0108:00cb</c>(1)) and the menu <c>tpov_0108:1009</c> with
    /// the prompt DS:2859 and the one word DS:2B8D ("Select"), keypad on. An extended answer: Escape ends it (no); any
    /// other goes to the member keys <c>tpov_00aa:2f7b</c> (the current member's portrait taken down and put back
    /// around it, the Client's) and the menu again. Select goes on (yes).
    /// </summary>
    public bool Gate()
    {
        string prompt = T("PartyMsg.SotsbPickCharacter", "Pick Character ");                       // DS:2859
        string select = _program is { } p ? PodTownScreens.Text(a => p.Program.Ds[a & 0xFFFF], 0x2B8D) : "Select"; // DS:2B8D
        while (true)
        {
            var (a, ext) = P.MemberKeyMenu(prompt, [select]);
            if (!ext)
                return a == 0;
            if (a == 0x1B)
                return false;
            PodMemberKeys.ApplyCode(Party, a);
        }
    }

    public bool HasEffect(byte id) => Party.Current?.HasEffect(id) == true;
    public void RemoveEffect(byte id)
    {
        if (Party.Current is { } c && c.Effects.FirstOrDefault(e => e[0] == id) is { } e)
            _g.ExpireEffect(c, e);
    }
    public void AddEffect(byte id)
    {
        if (Party.Current is { } c)
            EffectHandlers.AddEffect(c, id, 0, 0xFF, false); // tpov_00e2:13e5(0, 0xFF, 0, id, record)
    }

    public void WriteOut()
    {
        if (Party.Current is { } c)
            _files.Roster.Write(c);
    }

    public void RemoveCurrent(bool keepCount, bool freeIcon) => PodPartyList.Remove(Party, Globals, keepCount, freeIcon);

    public void Load()
    {
        if (_files.Load is { } load)
            load(_g);
        else
            P.Refused("LOAD");
    }

    public void Save()
    {
        if (_files.Save is { } save)
            save(_g);
        else
            P.Refused("SAVE");
    }

    public void Start(PodBeginStart start) { } // root:1557 / root:153b: the Client draws its own frame
    public void Begun() => P.ClearText();      // tpov_0108:167d
    public void PositionLine() { }              // tpov_00ec:301c: the Client's status line

    public bool Ask(int text, bool yes)
    {
        string q = text == PodStartMenuLoop.UnsavedText ? T("PodStart.Unsaved", "game not saved. quit anyway? ")
            : T("PartyMsg.QuitToDos", "Quit to DOS ");
        var words = T("CombatMsg.YesNo", "Yes No").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // tpov_0075:05cf / :05f3: tpov_0108:2254(text, DS:5363), No lit; 2254 hands the text to the menu tpov_0108:1009 as
        // its prompt (row 24 before the words; DOSBox-X s187), not the text window: the start menu's list stays under it
        bool answeredYes = PodHostScreens.YesNo(P, q, 1, words);
        return yes ? answeredYes : !answeredYes;
    }

    /// <summary>PoD's yes / no <c>tpov_0108:2254</c>(question, lit) with the caller's lit word (0 Yes DS:5362, 1 No
    /// DS:5363; Escape asks again); true for Yes. The callers (Drop <c>tpov_0075:241b</c> / <c>:243d</c>, Create's
    /// <c>:208d</c> / <c>:2171</c>, the hall's <c>:4c78</c>) hand 2254 the question itself: it is the menu's prompt on row
    /// 24 (s187, read at <c>:23f3</c>–<c>:241b</c>), not a text-window line.</summary>
    private bool YesNo(string question, byte lit)
    {
        var words = T("CombatMsg.YesNo", "Yes No").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return PodHostScreens.YesNo(P, question, lit, words);
    }

    public void Quit()
    {
        Quitted = true;
        _g.Vm.GameEnded = true; // root:6700(0): the program halts
    }

    public void NewGame() => PodStart.Apply(_g.Vm, PodStartKind.Reset); // tpov_0079:08a7

    // ---- Drop ------------------------------------------------------------------------------------------------------
    private sealed class DropCalls(PodStartMenuHost h) : IPodDropCalls
    {
        public bool HasCurrent => h.HasCurrent;
        public byte InPlay => h.Party.Current?[0x1EE] ?? 0;
        public bool Gate() => h.Gate();
        private string Name => h.Party.Current?.Name ?? "";

        public bool Ask(PodDropText text) => h.YesNo(text == PodDropText.Question
            ? h.T("PartyMsg.Drop", "Drop ") + Name + h.T("PartyMsg.Forever", " forever?")
            : h.T("PartyMsg.AreYouSure", "Are you sure?"), 1); // tpov_0075:241b / :243d: DS:5363, No lit

        public void Say(PodDropText text)
        {
            string s = text switch
            {
                PodDropText.Dumped => h.T("PartyMsg.YouDump", "You dump ") + Name + h.T("PartyMsg.OutBack", " out back."),
                PodDropText.Farewell => Name + h.T("PartyMsg.BidsFarewell", " bids you farewell."),
                _ => Name + h.T("PartyMsg.SighOfRelief", " breathes a sigh of relief."),
            };
            h.P.Print(s, true);
            h.P.WaitKey();
        }

        public void Erase() => h._files.Roster.Erase(Name);
        public void RemoveCurrent() => PodPartyList.Remove(h.Party, h.Globals, false, true);
        public void PartyRedraw() { }
    }

    // ---- Add -------------------------------------------------------------------------------------------------------
    /// <summary>Add on a copy of the global area (PodAdd takes an array): the party size 0x1F written back.</summary>
    private void Add()
    {
        var globals = Globals.ToArray();
        PodAdd.Run(new AddCalls(this, globals), Party, globals, ref _ae83);
        Globals[PodJoin.PartySizeGlobal] = globals[PodJoin.PartySizeGlobal];
    }

    private sealed class AddCalls(PodStartMenuHost h, byte[] globals) : IPodAddCalls
    {
        public void ClearWindow() => h.P.ClearText();
        public void Window(int kind) { }

        public (int Answer, bool Extended) Source()
        {
            var words = h.T("PodStart.AddSources", "Pools Secret Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return (h.P.Menu(h.T("PodStart.AddFrom", "add from where? "), words, false), false);
        }

        public IReadOnlyList<PodAdd.Entry> List(byte mode) =>
            PodAdd.Scan(mode, h._files.Roster.Files(mode), h.Party.Members.Select(m => m.Name));

        public (int Answer, bool Extended, int Index) Pick(IReadOnlyList<string> names, int index)
        {
            var rows = names.ToList();
            rows.Add(h.T("Pick.Exit", "Exit").Trim()); // the list's Escape (answer 1)
            // tpov_0075:3595: tpov_0108:1d45(DS:1C81, DS:2E44 "Add", 1, 2, 0x26, 0x16, ..., exit 1, last 0)
            h.P.SetListWindow(new PodListWindowSpec(h.T("PodStart.AddWord", "Add").Trim(), 1, 2, 0x26, 0x16, false));
            int i = h.P.Menu(h.T("PodStart.AddPrompt", "add a character: "), rows, true);
            return i >= names.Count ? (1, false, index) : (0, false, i);
        }

        public void Picked() => h.P.ClearText();
        public EclCharacter Load(string file, byte mode) =>
            PodRosterFolder.Load(h._files.Roster, file, mode, h._g.Recalc?.ImportRecalcs(h._g.PartyModifier));
        public void Join(EclCharacter c) => PodJoin.Join(h.Party, c, globals, h._g.Recalc is { } r ? r.Class : null);
        public void TooManyRangers()
        {
            h.P.Print(h.T("PartyMsg.AddRangers", "too many rangers"), true);
            h.P.WaitKey();
        }
        public void Free(EclCharacter c) { }
        public void FreeList() { }
    }

    // ---- Train -----------------------------------------------------------------------------------------------------
    private void Train()
    {
        if (_program is null || Party.Current is not { } c || _g.Recalc is not { } recalc)
        {
            P.Refused("TRAIN");
            return;
        }
        new PodTraining(_program.Program.Ds).Train(c, false, n => _g.Rng.Next((ushort)n), recalc.Class, new TrainCalls(this, recalc));
    }

    private sealed class TrainCalls(PodStartMenuHost h, PodRecalc recalc) : IPodTrainingCalls
    {
        public bool Gate() => h.Gate();

        public void Refused(PodTraining.Refusal why)
        {
            // root:54b0(text, 14, 0) on the bottom row for global byte 0x11 × 100 ms (DOSBox-X menu-widgets/
            // train_refusal; s186 lane R2: it was the text window and a key wait). The program leaves the list up under
            // it; the Client draws the frame and party only while no list is asked [?]
            h.P.BottomLine(why == PodTraining.Refusal.NotConscious ? h.T("Hall.NotConscious", "not conscious")
                : h.T("Hall.NotEnoughXp", "not enough experience"), 14, PodBottomLine.DelayMs(h.Globals[0x11]));
        }

        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines)
        {
            h.P.Print(c.Name + h.T("Hall.WillBecome", " will become:"), true);
            foreach (var (cls, level) in lines)
            {
                h.P.PrintReturn();
                h.P.Print(h.T("Hall.ALevel", "a level ") + level + " " + h.T($"PartyMsg.Class{cls}", cls.ToString()), false);
            }
            h.P.PrintReturn();
            return h.YesNo(h.T("Hall.WishToTrain", "Do you wish to train?"), 0); // tpov_0075:4c78: DS:5362, Yes lit
        }

        public void Congratulated()
        {
            h.P.Print(h.T("Hall.Congratulations", "Congratulations"), true);
            h.P.WaitKey();
        }

        public (int Spell, bool More) Learn(EclCharacter c)
        {
            var list = PodPartyTools.Learnable(c.Record, recalc);
            if (list.Count == 0)
                return (0, false);
            var names = h._program?.SpellNames();
            var rows = list.Select(s => names is not null && s - 1 >= 0 && s - 1 < names.Count ? names[s - 1] : $"SPELL {s}").ToList();
            int i = h.P.Menu(h.T("Hall.Learn", "Learn"), rows, true);
            return (list[Math.Clamp(i, 0, list.Count - 1)], true);
        }

        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);
        public void AddEffect(EclCharacter c, byte id) => EffectHandlers.AddEffect(c, id, 0, 0xFF, false);
    }

    // ---- Create ----------------------------------------------------------------------------------------------------
    /// <summary>
    /// Create (PoD <c>tpov_0075:06df</c>, lane M's <see cref="PodCharacterCreation"/>): race, gender, class, alignment
    /// lists (Exit at the end of each frees the record), the roll with the reroll question, the name, the icon
    /// defaults and the icon editor (<see cref="PodHostScreens.IconEditor"/>), Keep, the save question; Yes: <see cref="PodCharacterCreation.Finish"/>
    /// with ITEM0's templates and the roster write.
    /// </summary>
    private void Create()
    {
        if (_program is null || _g.Recalc is not { } recalc)
        {
            P.Refused("CREATE");
            return;
        }
        var ds = _program.Program.Ds.ToArray();
        byte saved = Globals[PodStartMenu.TrainGlobal];
        Globals[PodStartMenu.TrainGlobal] = 0xFF; // tpov_0075:1f10–1f3c: held while Create trains
        try
        {
            var cc = new PodCharacterCreation(ds, n => _g.Rng.Next((ushort)n), new CreationRules(recalc, new PodLevelStats(ds)));
            string exit = T("Pick.Exit", "Exit").Trim();
            int? List(string promptKey, string fallback, IReadOnlyList<string> rows)
            {
                var all = rows.Append(exit).ToList();
                int i = P.Menu(T(promptKey, fallback), all, true);
                return i >= rows.Count ? null : i;
            }
            string Nm(int table, int size, int i) => PodCharacterCreation.Name(ds, table, size, i) ?? i.ToString();
            if (List("PartyMsg.PickRace", "Pick Race", Enumerable.Range(0, PodCharacterCreation.RaceCount)
                    .Select(i => Nm(PodCharacterCreation.RaceNames, 9, i)).ToList()) is not { } race)
                return;
            cc.PickRace(race);
            if (List("PartyMsg.PickGender", "Pick Gender", [Nm(PodCharacterCreation.GenderNames, 7, 0), Nm(PodCharacterCreation.GenderNames, 7, 1)]) is not { } gender)
                return;
            cc.PickGender(gender);
            var classes = cc.ClassChoices();
            if (List("PartyMsg.PickClass", "Pick Class", classes.Select(k => Nm(PodCharacterCreation.ClassNames, 27, k)).ToList()) is not { } cls)
                return;
            cc.PickClass(classes[cls]);
            var aligns = cc.AlignmentChoices();
            if (List("PartyMsg.PickAlignment", "Pick Alignment", aligns.Select(k => Nm(PodCharacterCreation.AlignmentNames, 17, k)).ToList()) is not { } al)
                return;
            cc.PickAlignment(aligns[al]);
            do
            {
                cc.Roll();
                P.Print(cc.LevelLine(), true);
            }
            while (YesNo(T("PartyMsg.Reroll", "Reroll stats? "), 0)); // tpov_0075:208d: DS:5362, Yes lit
            string name;
            do
            {
                P.Print(T("PartyMsg.CharacterName", "Character name: "), true);
                name = P.InputString();
                if (name.Length > 15)
                    name = name[..15];
            }
            while (!PodCharacterCreation.NameAccepted(name));
            cc.SetName(name);
            PodHostScreens.IconEditor(_g, cc.Character); // PoD tpov_0075:3d36 (lane W3)
            cc.Keep();
            if (!YesNo(T("PartyMsg.SaveCharacter", "Save ") + name + T("PartyMsg.SaveCharacterEnd", "?"), 0)) // tpov_0075:2171: DS:5362, Yes lit
                return;
            cc.Finish(Templates());
            _files.Roster.Write(cc.Character);
        }
        finally
        {
            Globals[PodStartMenu.TrainGlobal] = saved;
        }
    }

    private List<byte[]> Templates()
    {
        var list = new List<byte[]>();
        for (int id = 1; id < 255 && _g.ItemTemplate((byte)id) is { } t; id++)
            list.Add(t);
        return list;
    }

    private sealed class CreationRules(PodRecalc recalc, PodLevelStats stats) : IPodCreationRules
    {
        public void AddEffect(EclCharacter c, byte id) => EffectHandlers.AddEffect(c, id, 0, 0xFF, false);
        public void ThiefSkills(EclCharacter c) => recalc.ThiefSkills(c.Record);
        public void Saves(EclCharacter c) => recalc.SavesOf(c.Record, c.Items);
        public void ClericSlots(EclCharacter c) => stats.ClericSlots(c.Record);
        public void ClassRecalc(EclCharacter c) => recalc.Class(c);
        public void Page(EclCharacter c) { }
        public void AbilityRolled(EclCharacter c, int ability) { }
        public void ItemsGiven(EclCharacter c) => recalc.Stat(c, 0);
    }
}
