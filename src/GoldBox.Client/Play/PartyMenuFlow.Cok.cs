using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>What Champions of Krynn's start menu needs from the module (<see cref="CokModule"/>).</summary>
public sealed class CokMenuHooks
{
    /// <summary>The loader <c>tpov_009e:1b34</c> (<see cref="PorGame.LoadCokSave"/>): nothing runs.</summary>
    public required Func<char, PorGame> Load { get; init; }

    /// <summary>The writer <c>tpov_009e:22de</c> on the game: null, or the problem.</summary>
    public required Func<char, PorGame, string?> Save { get; init; }

    /// <summary>A new game's state with the menu's party (Add and Remove before any Load; null: they say so).</summary>
    public Func<EclParty, PorGame>? NewGame { get; init; }

    /// <summary>The roster folder (<c>NAME.WHO</c> / <c>.STF</c> / <c>.SFX</c>) Add lists and Remove writes.</summary>
    public string? RosterFolder { get; init; }

    /// <summary>PROGRAM 0 (<c>tpov_003e:3473</c> → <c>tpov_00a4:01b4</c>): set while the menu runs on the running game
    /// (a training hall: Train and K offered while $7EA8 is set); Begin then goes back to the running script.</summary>
    public PorGame? Hall { get; set; }

    /// <summary>The module's texts (<see cref="Data.Cok.CokTextCatalog"/>).</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>The game folder's program tables (Create, Modify, Train and K need its data segment, which a module's
    /// rules files do not carry: <c>CokFight.Kit</c>); null: no CoK folder.</summary>
    public Func<CokProgramTables?>? Program { get; init; }
}

/// <summary>CoK's program data segment and the routines on it (<see cref="CokRecalc"/>, <see cref="CokTraining"/>).</summary>
public sealed record CokProgramTables(byte[] Ds, CokRecalc Recalc, CokTraining Training);

/// <summary>
/// Champions of Krynn's start menu <c>tpov_00a4:01b4</c> (docs/re/cok-ecl.md section 7.13) on the shell's hall: the
/// enabled bytes (<see cref="CokStartMenu.Enabled"/>), Load (the loader), Save, View, Begin into the area loop and Exit.
/// Train <c>:4d9e</c> and K <c>:5812</c> are
/// <see cref="CokTrain"/> / <see cref="CokKnight"/>; Add <c>:37a2</c>, Remove and Drop <c>:2668</c> are
/// <see cref="CokAdd"/>, <see cref="CokRemove"/> and <see cref="CokDrop"/>; Create <c>:06dd</c> and Modify <c>:28fa</c> are
/// <see cref="CokCreate"/> and <see cref="CokModifyEntry"/>. I <c>:5cc7</c> is not read [?]: it says so. A new game starts from Add with no Load (<see cref="PorGame.CokNewGame"/>, the start-up's state) or a Load of a save whose $4BF2 is 0 (the shipped SAVGAMA.DAT); Begin's area loop then starts script 36.
/// </summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>Set: the menu is CoK's (<see cref="RunCok"/>).</summary>
    public CokMenuHooks? Cok { get; init; }

    private PorGame? _cokGame;
    private char _cokLoadedSlot = 'A';

    private void RunCok()
    {
        var hooks = Cok!;
        if (hooks.Hall is { } running)
        {
            // PROGRAM 0 (tpov_003e:3473): the same routine on the running game
            _cokGame = running;
            Party = running.Memory.Party ??= new EclParty();
            GameMemory = running.Memory;
        }
        // DS:4B49 kept in a local and set to 0 (the start-up tpov_0061:005b stores 4; CokGame() makes Add's new game at 0)
        byte modeAtEntry = hooks.Hall?.Memory.GameMode ?? 4;
        if (hooks.Hall is { } h0)
            h0.Memory.GameMode = 0;
        bool saved = false; // DS:5885
        bool[]? enabled = null;
        void NotRead(CokMenuEntry e) => _notice = texts.NotBuilt(e.ToString()); // the entry's routine not read [?]
        var rules = new HallRules
        {
            Before = () =>
            {
                // DS:7140 (the debug flag) is set to 0 at the routine's entry; J (the word compare) is not offered here.
                bool hall = (_cokGame?.Memory.Read(CokStartMenu.HallCell) ?? 0) != 0;
                enabled = CokStartMenu.Enabled(Party.Current is not null, hall, enabled);
            },
            Offered = e => CokItem(e) is { } k && enabled![(int)k],
            Picked = e =>
            {
                if (e is not { } h || CokItem(h) is not { } k)
                {
                    saved = false;
                    return;
                }
                if (CokStartMenu.ClearsSaved(CokStartMenu.Hotkeys[(int)k]))
                    saved = false;
            },
            Create = CokCreate,
            Delete = CokDrop,
            Modify = () => CokModifyEntry(),
            Train = CokTrain,
            ChangeClass = CokKnight,
            Add = CokAdd,
            Remove = CokRemove,
            View = () =>
            {
                // V: tpov_00a8:36cc then tpov_00a8:0d74 (the character view, docs/re/cok-view.md)
                if (_cokGame is not null)
                    GameMemory = _cokGame.Memory;
                View();
            },
            Load = () => CokLoad(hooks),
            Save = () =>
            {
                // S (tpov_009e:22de) when the party list is not empty; the writer sets DS:5885 := 1
                if (Party.Members.Count > 0)
                    saved = SaveMenu() || saved;
            },
            Begin = () =>
            {
                if (!CokStartMenu.BeginAllowed(Party.Members.Count, demo: false) || _cokGame is not { } g)
                    return false;
                // PROGRAM 0's menu after a Load: the loaded game entered as the start menu's Begin enters it (the running
                // script ends here; HallBeginLoadedException, SotSB's path: CoK's loader and entry are SotSB's)
                if (hooks.Hall is { } hallGame && !ReferenceEquals(g, hallGame))
                    throw new HallBeginLoadedException(g, modeAtEntry, _cokLoadedSlot, sotsb: true);
                g.Memory.GameMode = modeAtEntry; // DS:4B49 restored
                g.Memory.Write(CokStartMenu.HallCell, 0); // $7EA8 := 0 at the routine's end
                if (hooks.Hall is not null)
                    return true; // PROGRAM 0: back to the running script
                Started = g;
                g.RunSotsbBegin(); // after a Load the loaded game's entry; after Add with no Load CokNewGame's: script 36
                return true;
            },
            Exit = () =>
            {
                bool quit = YesNo(texts.QuitToDos);
                bool? unsaved = quit && CotabStartMenu.AsksQuitUnsaved(Party.Members.Count, saved)
                    ? YesNo("QUIT UNSAVED? ") : null;
                switch (CotabStartMenu.Exit(quit, Party.Members.Count, saved, unsaved))
                {
                    case CotabExit.Quit:
                        Quit?.Invoke();
                        return true;
                    case CotabExit.SaveAndStay:
                        saved = SaveMenu() || saved;
                        break;
                }
                return false;
            },
            MemberKey = code =>
            {
                if (Party.Current is null)
                    return;
                PartySelection.SelectSotsb(Party, code == ChoiceRequest.NextMember ? PartySelection.SotsbDown : PartySelection.SotsbUp);
            },
            HiddenKey = () => saved = false,
        };
        RunHall(rules);
    }

    /// <summary>CoK's start-menu entry of a hall entry (DELETE is its Drop, CHANGE CLASS its K). I has no hall entry [?].</summary>
    internal static CokMenuEntry? CokItem(HallEntry e) => e switch
    {
        HallEntry.Create => CokMenuEntry.Create,
        HallEntry.Delete => CokMenuEntry.Drop,
        HallEntry.Modify => CokMenuEntry.Modify,
        HallEntry.Train => CokMenuEntry.Train,
        HallEntry.ChangeClass => CokMenuEntry.K,
        HallEntry.View => CokMenuEntry.View,
        HallEntry.Add => CokMenuEntry.Add,
        HallEntry.Remove => CokMenuEntry.Remove,
        HallEntry.Load => CokMenuEntry.Load,
        HallEntry.Save => CokMenuEntry.Save,
        HallEntry.Begin => CokMenuEntry.Begin,
        HallEntry.Exit => CokMenuEntry.Exit,
        _ => null,
    };

    /// <summary>L <c>tpov_009e:1b34</c>: the slot, the loaded game's party in the menu; Begin enters it.</summary>
    private void CokLoad(CokMenuHooks hooks)
    {
        if (PickSlot() is not { } slot)
            return;
        PorGame g;
        try
        {
            g = hooks.Load(slot);
        }
        catch (Exception e) when (e is FormatException or IOException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine($"load {slot}: {e.Message}");
            _notice = texts.CouldNotLoad(slot);
            return;
        }
        _cokGame = g;
        _cokLoadedSlot = slot;
        Party.Members.Clear();
        if (g.Memory.Party is { } p)
            Party.Members.AddRange(p.Members);
        Party.CurrentIndex = Party.Members.Count > 0 ? 0 : -1;
        g.Memory.Party = Party;
        GameMemory = g.Memory;
    }
}
