using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// The shell's training hall (<see cref="ShellHall"/>, backlog step 18b merge step 11) on the party menu screen: one list
/// CREATE ADD REMOVE MODIFY TRAIN (HUMAN CHANGE CLASS) VIEW DELETE LOAD SAVE BEGIN EXIT for PoR, Curse and SotSB, each
/// game's rules (<see cref="HallRules"/>: the enabled entries, the saved flag, the routines) built by its flow.
/// </summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>The raw answer of the last hall list (the hidden key's kind: <see cref="PasswordAnswer"/> or
    /// <see cref="CotabAmigaFreeTraining"/>).</summary>
    private object? _hallAnswer;

    private object? Ask(PlayerRequest r) => ask(r);

    /// <summary>The hall run on this flow's screen: the list asked as a <see cref="PartyMenuRequest"/>.</summary>
    private HallEnd RunHall(HallRules rules)
    {
        Visit = new(KeepTrainingExperience);
        return ShellHall.Run(Ui, rules, HallWords);
    }

    /// <summary>The hall's words: the shell's, but Champions names its class change "Knight Change Classes" (its key is
    /// K, <see cref="CokStartMenu.Hotkeys"/>; the menu takes an entry's first letter).</summary>
    private IReadOnlyList<string> HallWords => Cok is null ? ShellHall.Words : CokHallWords;

    private static readonly IReadOnlyList<string> CokHallWords =
        [.. ShellHall.Words.Select((w, i) => i == (int)HallEntry.ChangeClass ? "KNIGHT CHANGE CLASSES" : w)];

    /// <summary>The shell's questions on this flow's screen.</summary>
    private IShellUi Ui => _ui ??= new FlowUi(this);
    private IShellUi? _ui;

    /// <summary>The PoR party menu's command of a hall entry (DELETE is its Drop; no HUMAN CHANGE CLASS).</summary>
    internal static PartyMenuItem? PorItem(HallEntry e) => e switch
    {
        HallEntry.Create => PartyMenuItem.Create,
        HallEntry.Delete => PartyMenuItem.Drop,
        HallEntry.Modify => PartyMenuItem.Modify,
        HallEntry.Train => PartyMenuItem.Train,
        HallEntry.View => PartyMenuItem.View,
        HallEntry.Add => PartyMenuItem.Add,
        HallEntry.Remove => PartyMenuItem.Remove,
        HallEntry.Load => PartyMenuItem.Load,
        HallEntry.Save => PartyMenuItem.Save,
        HallEntry.Begin => PartyMenuItem.Begin,
        HallEntry.Exit => PartyMenuItem.Exit,
        _ => null,
    };

    /// <summary>
    /// The hall's list as the party menu screen asks it: the shell's words with their entries, the prompt (or an entry's
    /// notice in its place), the member keys and the hidden J. Answers: the row; Home / End (and the Amiga keypad 7 / 1)
    /// <see cref="ShellMenuKeys.Member"/>(<see cref="ChoiceRequest.PreviousMember"/> / <see cref="ChoiceRequest.NextMember"/>);
    /// J <see cref="ShellMenuKeys.HiddenAnswer"/>; Escape and a letter no shown entry has null.
    /// </summary>
    private sealed class FlowUi(PartyMenuFlow flow) : IShellUi
    {
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys)
        {
            var shown = items.Select(w => (w, (HallEntry)Math.Max(0, IndexOf(flow.HallWords, w)))).ToList();
            var a = flow.Ask(new PartyMenuRequest(shown) { Prompt = prompt ?? ShellHall.Prompt, Notice = flow._notice, Lit = keys.Lit });
            flow._notice = null;
            flow._hallAnswer = a;
            if (a is int i && i >= 0 && i < items.Count)
                return i;
            if (a is int m && keys.Members && m is ChoiceRequest.PreviousMember or ChoiceRequest.NextMember)
                return ShellMenuKeys.Member(m);
            if (keys.Hidden && a is char)
                return ShellMenuKeys.HiddenAnswer;
            return null;
        }

        private static int IndexOf(IReadOnlyList<string> words, string word)
        {
            for (int i = 0; i < words.Count; i++)
                if (words[i] == word)
                    return i;
            return -1;
        }

        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => VerticalMenu(prompt, items, new ShellMenuKeys());
        public void Print(string text, bool clearFirst) => throw new NotSupportedException("not asked by the hall or the character pages");
        public void WaitKey() => throw new NotSupportedException("not asked by the hall or the character pages");
        public void Pause(int milliseconds) => throw new NotSupportedException("not asked by the hall or the character pages");
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new NotSupportedException("not asked by the hall or the character pages");
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) =>
            throw new NotSupportedException("not asked by the hall or the character pages");
        public int? ChooseMember(string prompt) => throw new NotSupportedException("not asked by the hall or the character pages");
        public long? Amount(string prompt, long max) => throw new NotSupportedException("not asked by the hall or the character pages");
        public bool YesNo(string prompt) => flow.YesNo(prompt);
        public string InputText(string prompt, int maxLength) => flow.Ask(new TextRequest(prompt, false, maxLength)) as string ?? "";

        public int? PickPage(string title, IReadOnlyList<string> rows) => CharacterPages.Pick(flow.Ask, title, rows);
        public ShellListAnswer? RosterPage(ShellListPage page) => CharacterPages.Roster(flow.Ask, flow.Highlight, page);
        public bool SheetQuestion(EclCharacter member, ShellSheet sheet, string question) =>
            CharacterPages.SheetQuestion(flow.Ask, member, sheet, question);
        public ShellModifyAnswer ModifyPage(ShellModifyPage page) => CharacterPages.Modify(flow.Ask, page);
        public int? IconMenu(ShellIconPage page) => CharacterPages.Icon(flow.Ask, page);
        public bool IconQuestion(ShellIconPage page, string question) => CharacterPages.IconQuestion(flow.Ask, page, question);
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException("not asked by the hall or the character pages");
    }

    /// <summary>The session's save sections: what is kept by member name follows a rename.</summary>
    public GoldBox.Data.Module.QolSaveSections? Qol { get; init; }

    private bool CanRename() => Party.Current is { } c && PartyMenu.IsPlayerCharacter(c);

    /// <summary>NEW NAME (ours, <see cref="ShellRename"/>) on the game's own roster files.</summary>
    public void Rename()
    {
        if (Party.Current is not { } c)
            return;
        Func<string, string> stem = Cotab is null && Sotsb is null && Cok is null ? PorRoster.Stem
            : GoldBox.Data.Module.Cotab.CotabSaveGame.RosterStem;
        _notice = ShellRename.Run(Ui, new RenameRules
        {
            Who = c,
            Party = Party.Members,
            Stem = stem,
            InRoster = name => Cotab is { } curse ? CotabRosterFiles.Exists(curse.RosterFolder, stem(name))
                : (Sotsb?.RosterFolder ?? Cok?.RosterFolder) is { } folder
                    ? File.Exists(Path.Combine(folder, stem(name) + (IsDkk ? GoldBox.Data.Module.Dkk.DkkSaveGame.RosterExtension : ".WHO")))
                : Cok is null && roster?.Holds(name, c.Name) == true,
            Renamed = (old, now) => Qol?.MemberRenamed(old, now),
        }) ?? _notice;
    }

    /// <summary>
    /// PoR's party menu (GAME.OVR 0x19AE0) as the shell's hall's rules: the enabled bytes <see cref="PartyMenu.Enabled"/>
    /// (Train with the debug flag DS:470C or the hall mask $6DA8), DS:557D cleared by every answer but SAVE and EXIT
    /// (0x19CB3: Escape and a hidden entry's letter too), Home / End the member (0x23819), J the program's word
    /// (0x19E2C), and the routines of the menu.
    /// </summary>
    private HallRules PorHallRules() => new()
    {
        Before = () => _enabled = PartyMenu.Enabled(Party.Current is not null, trainOn: DebugFlag || HallMask > 0, _enabled),
        Offered = e => PorItem(e) is { } i && _enabled![(int)i],
        Picked = e =>
        {
            if (e is not (HallEntry.Save or HallEntry.Exit))
                _saved = false;
            if (e is { } h && PorItem(h) is { } item)
                Highlight.Chosen((int)item);
        },
        Create = Create,
        Delete = Drop,
        View = View,
        Modify = () =>
        {
            Modify();
            // The refusal goes through the message routine START 0x7DF8: the bottom line in yellow for game speed ×
            // 225 ms, then the menu's prompt again without a key (DOSBox-X s25).
            if (_notice is { } refusal && Trainer() is { } h)
            {
                _notice = null;
                HallScreens.Message(h, refusal, 14);
            }
        },
        Train = () =>
        {
            if (Trainer() is { } trainer)
                HallScreens.Train(trainer, DebugFlag);
        },
        CanRename = CanRename,
        Rename = Rename,
        Add = Add,
        Remove = Remove,
        Load = Load,
        Save = () =>
        {
            if (Party.Members.Count > 0)
                _saved = SaveMenu();
        },
        Begin = () =>
        {
            if (Party.Members.Count == 0 || (_loaded ?? NewGame?.Invoke(Party, Random.Seed)) is not { } g)
                return false;
            // A save loaded here with interface state 0 goes on from its memory, with the menu's party and generator
            // (one generator in the program).
            if (_loaded is not null)
                g.Rng.Seed = Random.Seed;
            Started = g;
            g.RunNewGameEntry(Party);
            return true;
        },
        Exit = () =>
        {
            if (!YesNo(texts.QuitToDos)) // the Amiga names the Workbench (s48 fix)
                return false;
            // 0x19E0E: with a party, the save (slot menu, Escape asks again) until one is written, unless one was since
            // the last other key (DS:557D); then the quit 0899:0000.
            while (!_saved && Party.Members.Count > 0 && SaveGame is not null)
                _saved = SaveMenu();
            Quit?.Invoke();
            return true;
        },
        Ended = () => Started is not null ? HallEnd.Begun : null,
        MemberKey = code => PartyMenu.Select(Party, code == ChoiceRequest.NextMember ? 1 : -1),
        HiddenKey = () =>
        {
            // Not an entry: no prompt, no echo; the word's message when it matches. A key other than E and S, so DS:557D
            // is cleared first (0x19CB3).
            _saved = false;
            if (Trainer() is { } h && HallScreens.Password(h))
                DebugFlag = true;
        },
    };
}
