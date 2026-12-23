using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>What the start menu needs from the Client beyond the player: the slot load and save, the roster folders, the
/// character manager's characters for Add (by the names in the party; null: no such source).</summary>
public sealed record PodStartFiles(IPodRoster Roster, Action<PodGame>? Load = null, Action<PodGame>? Save = null)
{
    public Func<IEnumerable<string>, IReadOnlyList<PodAddCharacter>>? Manager { get; init; }

    /// <summary>The members of Silver Blades' saved games (mode 0) Add lists after the Secret roster's files, by the names in
    /// the party (null: none). The program's Add scans only <c>*.who</c> (DS:92D4); its Load &gt; Secret imports a saved
    /// game's members with the same record load <c>tpov_006e:10ba</c>. Listing them in Add is the shell's (s211 lane G), as
    /// Curse's ADD lists Pool's saved games.</summary>
    public Func<IEnumerable<string>, IReadOnlyList<PodAddCharacter>>? SecretSaves { get; init; }

    /// <summary>Dark Queen's Add: Death Knights' characters (roster and saves; <see cref="DqkCharacterLoad.DeathKnights"/>), by the names in the party.</summary>
    public Func<IEnumerable<string>, IReadOnlyList<PodAddCharacter>>? DeathKnights { get; init; }
}

/// <summary>A character of the character manager as Add takes it: its files' bytes, PoD's (<paramref name="Mode"/> 1) or
/// Silver Blades' (0; DS:AE83). <paramref name="Moved"/>: in Dark Queen's form since the manager moved it from Death Knights, and in no game of hers yet.</summary>
public sealed record PodAddCharacter(string Name, string Note, byte Mode, byte[] Record, byte[] Items, byte[] Effects,
    GoldBox.Data.Module.SavedHitPoints? WideHp = null, bool Moved = false);

/// <summary>
/// Pools of Darkness's training hall and start menu (PoD <c>tpov_0075:011f</c>) on a <see cref="PodGame"/>: the shell's
/// hall (<see cref="ShellHall"/>, backlog step 18b merge step 11) with PoD's rules (<see cref="PodHall"/>), the questions
/// as Yes / No menus, the commands: Create <see cref="PodCharacterCreation"/>, Delete (PoD's Drop, <see cref="PodDrop"/>),
/// Train <see cref="PodTraining"/>, Add <see cref="PodAdd"/> (with <see cref="PodSotsbImport"/> and <see cref="PodJoin"/>),
/// Remove (<see cref="PodPartyList.Remove"/>), View (the View hook), Load / Save (the Client's slot), Begin, Exit, Modify
/// (<c>tpov_0075:2668</c>, <c>PodStartMenuHost.Modify.cs</c>), the class change (<c>tpov_0102:0e0c</c>,
/// <c>PodStartMenuHost.ClassChange.cs</c>), the shell's creation (<see cref="ShellCreate"/>). The program's DS
/// (<see cref="PodProgram"/>) is needed for Create and Train.
/// </summary>
public sealed partial class PodStartMenuHost : IPodHallCalls
{
    // The PoD routines this host stands for (one per line, for the routine ledger's status pass):
    // PoD tpov_0075:011f the party menu (the shell's hall on PodHall)
    // PoD tpov_00aa:3594 the one-line gate (Gate)
    // PoD tpov_0108:2254 the yes / no question (Ask)
    // PoD tpov_006e:0ad8 the roster writer (WriteOut)

    private readonly PodGame _g;
    private readonly TrainingVisit _visit; // one per opened menu
    private readonly PodStartFiles _files;
    private readonly PodProgram? _program;
    private readonly IReadOnlyDictionary<string, string>? _texts;

    /// <summary>Exit to DOS was answered: the program's end (root:6700(0)).</summary>
    public bool Quitted { get; private set; }

    public PodStartMenuHost(PodGame g, PodStartFiles files, PodProgram? program)
    {
        _g = g;
        _visit = new(() => g.KeepTrainingExperience?.Invoke() == true);
        _files = files;
        _program = program;
        _texts = g.Content.ModuleTexts();
    }

    private string T(string key, string fallback) => _texts?.GetValueOrDefault(key) is { Length: > 0 } t ? t : fallback;
    private IPodPlayer P => _g.Player;
    private EclParty Party => _g.Memory.Party ??= new EclParty();
    private Span<byte> Globals => _g.Memory.PodGlobals;

    /// <summary>
    /// The hall until Begin or Exit (PoD <c>tpov_0075:011f</c>): the rules' DS cells are the VM's game mode (DS:880C)
    /// and previous mode (DS:880D), read before each menu and written back after each entry. True when the party set out.
    /// </summary>
    public bool Run()
    {
        var m = _g.Memory;
        // The rules read the global bytes 0x23 / 0x2F and Begin writes 0x2F: a copy kept in step with the live area
        // around each entry (the commands write the live one).
        var globals = new byte[Globals.Length];
        var hall = new PodHall(this, globals)
        {
            D880C = m.GameMode,
            D880D = m.PreviousGameMode,
            D880E = _g.Vm.NewGameAlternate,
        };
        hall.Enter();
        m.GameMode = hall.D880C;
        m.PreviousGameMode = hall.D880D;
        var rules = hall.Rules(code => PodMemberKeys.ApplyCode(Party, code));
        byte c = 0, d = 0;
        int loadsBefore = 0, secretBefore = 0;
        bool saved = false;
        void Before()
        {
            // DS:880C / 880D are the VM's; the rules' copies follow them, and what the rules write themselves (Begin, the
            // start-over) goes back. The commands' own writes (Load's tpov_006e:203e) stay.
            Globals.CopyTo(globals);
            c = hall.D880C = m.GameMode;
            d = hall.D880D = m.PreviousGameMode;
            loadsBefore = _g.Loads;
            secretBefore = _g.SecretLoads;
        }
        void After()
        {
            Globals[PodStartMenu.TrainGlobal] = globals[PodStartMenu.TrainGlobal];
            if (_g.Loads != loadsBefore || _g.SecretLoads != secretBefore)
            {
                // A load (read s187, tpov_006e:203e): DS:8811 := (DS:AE83 = 1) (:2352-:235c: 1 for Pools, 0 for Secret;
                // the game's Loaded, which the area loop's entry tpov_0040:2a30 reads as DS:8811) and DS:880C := 0
                // (:2818). A Pools load takes DS:880D and DS:880C from the .PTY (:23b7, :23d1) first; Begin's
                // DS:880C := DS:880D then takes the saved previous mode, and with DS:8811 set picks its start by that
                // mode. A Secret load (PodSecretLoad) reads no modes: Begin starts a new game with its party (s188).
                m.GameMode = 0;
                hall.D8811 = _g.Loaded;
            }
            else
            {
                // A game loaded before the menu (--save, the Client's start) still takes Begin's mode (s186 lane R2:
                // the training hall's Begin left mode 0, the start menu's screen, over the script).
                if (hall.D880C != c)
                    m.GameMode = hall.D880C;
                if (hall.D880D != d)
                    m.PreviousGameMode = hall.D880D;
            }
        }
        var shell = new HallRules
        {
            Before = () =>
            {
                Before();
                rules.Before!();
                P.ClearText(); // root:14f4(1): the menu's frame
            },
            Offered = e => rules.Offered(e) || (e == HallEntry.Load && _g.IsDqk),
            Picked = e =>
            {
                saved = hall.Saved;
                rules.Picked!(e);
            },
            Create = Then(rules.Create!),
            Delete = Then(rules.Delete!),
            Modify = Then(rules.Modify!),
            CanRename = () => HasCurrent && CurrentNpcByte < 0x80,
            Rename = Then(Rename),
            Train = Then(rules.Train!),
            ChangeClass = Then(rules.ChangeClass!),
            View = Then(rules.View!),
            Add = Then(rules.Add!),
            Remove = Then(rules.Remove!),
            Load = Then(() =>
            {
                if (!_g.IsDqk || DqkMayLoad(saved))
                    rules.Load!();
            }),
            Save = Then(rules.Save!),
            Begin = () =>
            {
                bool left = rules.Begin!();
                After();
                if (left)
                    P.ClearText(); // tpov_0108:167d
                return left;
            },
            Exit = () =>
            {
                bool quit = rules.Exit!();
                After();
                return quit;
            },
            MemberKey = rules.MemberKey,
        };
        return ShellHall.Run(P, shell, _g.IsDqk ? DqkHallWords : null) == HallEnd.Begun;

        Action Then(Action a) => () =>
        {
            a();
            After();
        };
    }

    /// <summary>NEW NAME (ours, <see cref="ShellRename"/>) on PoD's roster files (<c>STEM.pc</c>).</summary>
    private void Rename()
    {
        if (Party.Current is not { } c)
            return;
        var note = ShellRename.Run(P, new RenameRules
        {
            Who = c,
            Party = Party.Members,
            Stem = PodSaveRules.RosterStem,
            InRoster = name => _files.Roster.Files(1).Any(f =>
                Path.GetFileNameWithoutExtension(f.File).Equals(PodSaveRules.RosterStem(name), StringComparison.OrdinalIgnoreCase)),
            Accepts = PodCharacterCreation.NameAccepted,
            Renamed = (old, now) => _g.Qol?.MemberRenamed(old, now),
        });
        if (note is not null)
            P.BottomLine(note, 14, PodBottomLine.DelayMs(Globals[0x11]));
    }

    // ---- IPodHallCalls ---------------------------------------------------------------------------------------------
    public bool HasCurrent => Party.Current is not null;
    public bool HasParty => Party.Members.Count > 0;
    public byte CurrentNpcByte => Party.Current?[0x147] ?? 0;

    public void Run(PodMenuEntry entry)
    {
        switch (entry)
        {
            case PodMenuEntry.Create: Create(); break;
            case PodMenuEntry.Drop: PodHostScreens.Drop(_g, Gate); break;
            case PodMenuEntry.Train: Train(); break;
            case PodMenuEntry.Add: Add(); break;
            case PodMenuEntry.View:
                if (_g.Hooks.View is { } v)
                    v(_g);
                else
                    P.Refused("VIEW");
                break;
            case PodMenuEntry.Modify: Modify(); break; // PodStartMenuHost.Modify.cs (lane W3)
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

    public bool Ask(int text, bool yes)
    {
        string q = text == PodHall.UnsavedText ? T("PodStart.Unsaved", "game not saved. quit anyway? ")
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

    /// <summary>The start menu's new game (<c>tpov_0079:08a7</c>): the program's reset (global 0x26 := 3, VETERAN), then
    /// the module's <c>difficulty.default</c> in global 0x26 (s207; VETERAN for the shipped game, so 3 stands).</summary>
    public void NewGame()
    {
        if (_g.IsDqk)
        {
            _g.NewDqk();
            return;
        }
        PodStart.Apply(_g.Vm, PodStartKind.Reset);
        DifficultyRule.Pod(_g.Memory).Set(Module.ModuleFeatures.Of(_g.Content).DefaultLevel);
    }

    // ---- Drop ------------------------------------------------------------------------------------------------------
    // ---- Add -------------------------------------------------------------------------------------------------------
    /// <summary>
    /// The shell's Add (<see cref="ShellAdd"/>) on PoD's rules (PoD <c>tpov_0075:34c0</c>; docs/re/pod-start-menu.md section
    /// 1.3): the scan <see cref="PodAdd.Scan"/> of PoD's roster (DS:AE83 = 1) and Silver Blades' (0), the manager's
    /// characters, the record load <c>tpov_006e:10ba</c>, the join test and join <see cref="PodAdd.Join"/>.
    /// </summary>
    private void Add()
    {
        if (_g.IsDqk)
        {
            DqkAdd();
            return;
        }
        var recalcs = _g.Recalc?.ImportRecalcs(_g.PartyModifier);
        IEnumerable<string> names = Party.Members.Select(m => m.Name);
        AddSource Roster(string name, byte mode) => new(name, () =>
            [.. PodAdd.Scan(mode, _files.Roster.Files(mode), names).Select(e => new AddRow(e.Display.TrimEnd(), "",
                () => PodRosterFolder.Load(_files.Roster, e.File, mode, recalcs)))]);
        AddRow Row(PodAddCharacter c) => new(c.Name, c.Note,
            () => PodRosterFolder.Load(c.Mode, c.Record, c.Items, c.Effects, recalcs, c.WideHp), Imported: c.Mode != 1);
        var secret = Roster(ShellAdd.Secret, 0);
        if (_files.SecretSaves is { } saves)
            secret = secret with { Rows = () => [.. Roster(ShellAdd.Secret, 0).Rows(), .. saves(names).Select(Row)] };
        List<AddSource> sources = [Roster(ShellAdd.Pools, 1), secret];
        if (_files.Manager is { } manager)
            sources.Add(new(ShellAdd.Manager, () => [.. manager(names).Select(Row)]));
        AddFrom(sources);
    }

    private void AddFrom(IReadOnlyList<AddSource> sources)
    {
        ShellAdd.Run(P, new AddRules
        {
            Sources = ShellAdd.Allowed(sources, Module.ModuleFeatures.Of(_g.Content).CharacterImport), // step 18c
            Join = c => PodAdd.Join(Party, c, Globals, _g.Recalc is { } r ? r.Class : null,
                T("PartyMsg.AddRangers", "too many rangers")),
            Say = text =>
            {
                P.Print(text, true);
                P.WaitKey();
            },
        });
    }

    // ---- Train -----------------------------------------------------------------------------------------------------
    private void Train()
    {
        if (TrainingOf() is not { } training || Party.Current is null || _g.Recalc is not { } recalc)
        {
            P.Refused("TRAIN");
            return;
        }
        if (!Gate() || Party.Current is not { } c) // the gate's member keys may light another member: he trains
            return;
        training.Train(c, false, n => _g.Rng.Next((ushort)n), recalc.Class, new TrainCalls(this, recalc), _visit);
    }

    private sealed class TrainCalls(PodStartMenuHost h, PodRecalc recalc) : IPodTrainingCalls
    {
        public bool Gate() => true; // asked before, in Train

        public void Refused(PodTraining.Refusal why)
        {
            // root:54b0(text, 14, 0) on the bottom row for global byte 0x11 × 100 ms (DOSBox-X menu-widgets/
            // train_refusal; s186 lane R2: it was the text window and a key wait). The program leaves the list up under
            // it; the Client draws the frame and party only while no list is asked (presentation, s193)
            h.P.BottomLine(why == PodTraining.Refusal.NotConscious ? h.T("Hall.NotConscious", "not conscious")
                : why == PodTraining.Refusal.NotTaught ? h.T("Hall.WrongClass", "we don't train that class here")
                : h.T("Hall.NotEnoughXp", "not enough experience"), 14, PodBottomLine.DelayMs(h.Globals[0x11]));
        }

        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines)
        {
            h.P.Print(c.NameInText + h.T("Hall.WillBecome", " will become:"), true);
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
            var names = h._program?.SpellNames() ?? h._g.Content.ModuleSpellNames();
            var rows = list.Select(s => names is not null && s - 1 >= 0 && s - 1 < names.Count ? names[s - 1] : $"SPELL {s}").ToList();
            int i = h.P.Menu(h.T("Hall.Learn", "Learn"), rows, true);
            return (list[Math.Clamp(i, 0, list.Count - 1)], true);
        }

        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);
        public void AddEffect(EclCharacter c, byte id) => EffectHandlers.AddEffect(c, id, 0, 0xFF, false);
    }

    // ---- Create ----------------------------------------------------------------------------------------------------
    /// <summary>
    /// Create (PoD <c>tpov_0075:06df</c>): the shell's creation (<see cref="ShellCreate"/>) on PoD's rules
    /// (<see cref="PodCharacterCreation"/>: its lists, its roll, the icon defaults with the name, Keep after the icon); on
    /// SAVE <see cref="PodCharacterCreation.Finish"/> with ITEM0's templates and the roster write.
    /// </summary>
    private void Create()
    {
        if (_g.IsDqk)
        {
            DqkCreate();
            return;
        }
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
            var cc = new PodCharacterCreation(ds, n => _g.Rng.Next((ushort)n), new CreationRules(recalc, new PodLevelStats(ds), () => _g.PartyModifier));
            string Nm(int table, int size, int i) => PodCharacterCreation.Name(ds, table, size, i) ?? i.ToString();
            IReadOnlyList<int> classes = [], alignments = [];
            ShellCreate.Run(P, new CreateRules
            {
                Races = [.. Enumerable.Range(0, PodCharacterCreation.RaceCount).Select(i => Nm(PodCharacterCreation.RaceNames, 9, i))],
                PickRace = cc.PickRace,
                Genders = [Nm(PodCharacterCreation.GenderNames, 7, 0), Nm(PodCharacterCreation.GenderNames, 7, 1)],
                PickGender = cc.PickGender,
                Classes = () => [.. (classes = [.. cc.ClassChoices()]).Select(k => Nm(PodCharacterCreation.ClassNames, 27, k))],
                PickClass = i => cc.PickClass(classes[i]),
                Alignments = () => [.. (alignments = [.. cc.AlignmentChoices()]).Select(k => Nm(PodCharacterCreation.AlignmentNames, 17, k))],
                PickAlignment = i => cc.PickAlignment(alignments[i]),
                Roll = cc.Roll,
                Character = () => cc.Character,
                // on a copy: the page's stat pass writes
                Sheet = c =>
                {
                    var copy = new EclCharacter([.. c.Record], c.Record.Length, c.Layout);
                    copy.CopyHpFrom(c);
                    return PageSheet(copy);
                },
                NameAccepted = PodCharacterCreation.NameAccepted,
                SetName = cc.SetName,
                IconDone = _ => cc.Keep(),
                Save = () =>
                {
                    cc.Finish(Templates());
                    _files.Roster.Write(cc.Character);
                },
            });
        }
        finally
        {
            Globals[PodStartMenu.TrainGlobal] = saved;
        }
    }

    private ShellSheet PageSheet(EclCharacter c) =>
        PodHostScreens.Sheet(_g, _program, c) ?? new ShellSheet { Name = c.Name };

    private List<byte[]> Templates()
    {
        var list = new List<byte[]>();
        for (int id = 1; id < 255 && _g.ItemTemplate((byte)id) is { } t; id++)
            list.Add(t);
        return list;
    }

    private sealed class CreationRules(PodRecalc recalc, PodLevelStats stats, Func<sbyte> partyModifier) : IPodCreationRules
    {
        public void AddEffect(EclCharacter c, byte id) => EffectHandlers.AddEffect(c, id, 0, 0xFF, false);
        public void ThiefSkills(EclCharacter c) => recalc.ThiefSkills(c.Record);
        public void Saves(EclCharacter c) => recalc.SavesOf(c.Record, c.Items);
        public void ClericSlots(EclCharacter c) => stats.ClericSlots(c.Record);
        public void ClassRecalc(EclCharacter c) => recalc.Class(c);
        // tpov_00aa @0041 → :0791 → tpov_00ec:0ebf(DS:9CEE): the page's only recalculation (s215 W3)
        public void Page(EclCharacter c) => recalc.Stat(c, partyModifier());
        public void AbilityRolled(EclCharacter c, int ability) { }
        public void ItemsGiven(EclCharacter c) => recalc.Stat(c, partyModifier());
    }
}
