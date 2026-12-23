using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>An entry of the hall's menu: its text and hotkey (the first letter).</summary>
public sealed record HallMenuRow(string Text, char Key);

/// <summary>
/// The training hall's menu (GAME.OVR 0x19AE0): the shown entries as a vertical list (rows 12 on, column 2, the hotkey
/// letter white), the prompt on the bottom line. The answer is the chosen entry's hotkey (a <see cref="char"/>), or a
/// party selection (<see cref="ChoiceRequest.PreviousMember"/> / <see cref="ChoiceRequest.NextMember"/> /
/// <see cref="TradeContext.MemberPick"/> − index). The program has no highlight here (keys only); the Client's
/// highlight is for the pad and the mouse.
/// </summary>
public sealed record HallMenuRequest(IReadOnlyList<HallMenuRow> Entries, string Prompt) : PlayerRequest
{
    /// <summary>
    /// Opened while VM $4AFF was not 0 (the first hall menu after a Save or a Load) with a picture in the frame table:
    /// the menu routine draws the frames over the hall's page at cell (3, 3), one on every pass (0x2CD5D–0x2CDD6;
    /// <see cref="ClientPlayer.MenuAsked"/>, <see cref="HallState.PictureOver"/>).
    /// </summary>
    public bool EveryPass { get; init; }
}

/// <summary>What is left of a picture the hall's menu drew over the page (<see cref="HallState.PictureOver"/>).</summary>
public enum HallPicture
{
    /// <summary>None: the loop drew its page (the menu routine draws no picture with $4AFF = 0 and its flag 0).</summary>
    None,
    /// <summary>The whole picture at cell (3, 3), its last frame once the menu has ended.</summary>
    Whole,
    /// <summary>After a member pick: the party list drawn again over it (START 0x1307 blanks rows 4 to 4 + n).</summary>
    UnderList,
}

/// <summary>
/// What the hall screen shows while it is open (<see cref="ClientPlayer.Hall"/>): the party list and the menu, or a page
/// of lines (Train's "will become" list), and a message on the bottom line during a pause (START 0x7DF8 / 0x2233).
/// </summary>
public sealed class HallState
{
    public List<(int Col, int Row, string Text, byte Colour)>? Page { get; set; }
    public (string Text, byte Colour)? Message { get; set; }

    /// <summary>The ground colour of <see cref="Message"/>'s cells (Curse's root:579f takes a ground and a text colour:
    /// H's refusal is red on white, DOSBox-X s122); 0 = the black ground.</summary>
    public byte MessageGround { get; set; }
    /// <summary>Load brought a save of interface state ≠ 0: the menu ends at once (0x19D91 → 0x19E6C), as Begin does.</summary>
    public bool LeaveAfterLoad { get; set; }

    /// <summary>
    /// A picture the hall's menu drew over its page (DOSBox-X s43: after a Save, PICTURE 2's frames at cell (3, 3)):
    /// the menu routine draws the frame table whenever $4AFF ≠ 0 and a picture is loaded, whatever page is up
    /// (0x2CD5D–0x2CD9B). It stays until the loop draws its page again (its redraw flag [bp−0xF], set after every
    /// entry at 0x19E65 and tested at 0x19AFE); a member pick (0x19E69) draws only the party list over it.
    /// </summary>
    public HallPicture PictureOver { get; set; }
}

/// <summary>The hall's and the end game's own texts (catalogue keys <c>Hall.*</c> / <c>End.*</c>), with our wording when
/// the game files do not hold them.</summary>
public sealed class HallText(PorProgramData? program)
{
    private static readonly Dictionary<string, string> Ours = new()
    {
        ["Hall.ChooseFunction"] = "PICK ONE ",
        ["Hall.QuitToDos"] = "LEAVE THE GAME ",
        ["Hall.Understood"] = "AS YOU WISH.",
        ["Hall.NotConscious"] = "NOT AWAKE ENOUGH TO TRAIN",
        ["Hall.Costs"] = "A LEVEL COSTS 1000 GOLD.",
        ["Hall.WrongClass"] = "NO TEACHER HERE FOR THAT CLASS",
        ["Hall.NotEnoughXp"] = "TOO FEW EXPERIENCE POINTS",
        ["Hall.WillBecome"] = " RISES TO:",
        ["Hall.ALevel"] = "    LEVEL ",
        ["Hall.AndALevel"] = "AND LEVEL ",
        ["Hall.WishToTrain"] = "TRAIN NOW? ",
        ["Hall.Congratulations"] = "WELL DONE.",
        ["Hall.Learn"] = "LEARN",
        ["Hall.ToChooseFrom"] = "TO PICK FROM",
    };

    /// <summary>The menu entries' fallback words, in the program's order (Create … Exit).</summary>
    private static readonly string[] OurEntries =
        ["CREATE A CHARACTER", "DROP A CHARACTER", "MODIFY A CHARACTER", "TRAIN A CHARACTER", "VIEW A CHARACTER",
         "ADD TO THE PARTY", "REMOVE FROM THE PARTY", "LOAD A SAVED GAME", "SAVE THE GAME", "BEGIN THE ADVENTURE",
         "EXIT TO DOS"];

    public PorProgramData? Program { get; } = program;

    /// <summary>The text, original case (the program prints it as it is; the font has no lower case).</summary>
    public string this[string key] => Program?.Text(key) ?? (Ours.TryGetValue(key, out var s) ? s : key);

    /// <summary>An end-game line (End.0 … End.12), or our marker when the game files lack it.</summary>
    public string End(int n) => Program?.Text("End." + n.ToString(CultureInfo.InvariantCulture)) ?? $"(END TEXT {n})";

    /// <summary>
    /// A menu entry's text (DS:0619 + 42·i), or our words. Under the Amiga art the Amiga program's own table (hunk 11
    /// +0xD2, the same stride, copied by the one menu routine hunk 10 +0x64E that is both the start-up party menu and the
    /// hall of PROGRAM 0): its last entry names the Workbench, not DOS (FS-UAE s47).
    /// </summary>
    public string Entry(TrainingHall.Entry e) =>
        PorTrainingTables.MenuEntry(Program, e) ?? OurEntries[(int)e];
}

/// <summary>
/// The training hall, ECL PROGRAM 0 (GAME.OVR 0x19AE0), and Train Character (0x1C32D) on the logic thread
/// (docs/re/training.md). Rules are Core's <see cref="TrainingHall"/>; the other entries go to the screens that exist
/// (Save; View without a hook) or to <see cref="HallHooks"/> (character creation, the roster and View: the party menu's).
/// </summary>
public static class HallScreens
{
    /// <summary>
    /// PoR's training hall (PROGRAM 0, GAME.OVR 0x19AE0) in a running game, as the shell's hall (<see cref="ShellHall"/>,
    /// backlog step 18b merge step 11) with PoR's rules: DS:5376 (disk) := 3, the cheat flag DS:470C := 0; the entries
    /// offered by <see cref="TrainingHall.MenuFlags"/>; Home / End (and a click on a name) pick the member; DS:557D cleared
    /// by every answer but SAVE and EXIT; J the program's word. Begin returns; Exit asks the quit question; a Load that
    /// goes on in the loaded script ends the hall (<see cref="HallState.LeaveAfterLoad"/>).
    /// </summary>
    public static void Run(HallContext h)
    {
        var camp = h.Camp;
        h.Memory.Disk = 3;
        bool cheat = false;
        var hall = h.State;
        bool redraw = true; // [bp−0xF] (0x19AF0): the page is drawn before the next menu
        // DS:557D: a save written since the last key other than E and S. The camp's leaving (0x3B4D) and start-up clear it,
        // so it is 0 when the hall's PROGRAM 0 starts.
        bool saved = false;
        bool[] flags = [];
        HallEntry? last = null;
        Action Hook(HallEntry e, TrainingHall.Entry entry) => () =>
        {
            if (h.Hooks.For(entry) is not { } run)
            {
                Message(h.Trainer(), $"{ShellHall.Words[(int)e]}: NOT IN THIS BUILD YET.", 14);
                return;
            }
            // The roster entries move the party size $6E3E with the list (the join 0x1F42C adds one, 0x1CC10 takes one
            // off). Load brings the save's own $6E3E with its memory.
            int before = camp.Party.Members.Count;
            run();
            if (entry == TrainingHall.Entry.Load && hall.LeaveAfterLoad)
                return;
            int delta = camp.Party.Members.Count - before;
            if (delta != 0 && entry != TrainingHall.Entry.Load)
                h.Memory.Write(EclPartyRules.PartySizeCell, (ushort)(h.Memory.Read(EclPartyRules.PartySizeCell) + delta));
            if (h.Hooks.Notice?.Invoke() is { } note)
                Message(h.Trainer(), note, 14);
        };
        var rules = new HallRules
        {
            Before = () =>
            {
                if (redraw)
                    hall.PictureOver = HallPicture.None; // 0x19B07–0x19C4B: the window blanked, the list and the entries drawn
                redraw = true; // every entry, a hidden one too, ends at 0x19E65; only a member pick skips it (0x19E69)
                hall.Page = null;
                flags = TrainingHall.MenuFlags(camp.Party.Current is not null, h.Memory.Read(TrainingHall.HallMaskCell), cheat, h.Defaults);
            },
            Offered = e => PartyMenuFlow.PorItem(e) is { } i && flags[(int)i],
            // 0x19CB3: any key but E and S clears DS:557D (Home / End branch off before), a hidden entry's too
            Picked = e =>
            {
                last = e;
                if (e is not (HallEntry.Save or HallEntry.Exit))
                    saved = false;
            },
            Create = Hook(HallEntry.Create, TrainingHall.Entry.Create),
            Delete = Hook(HallEntry.Delete, TrainingHall.Entry.Drop),
            Modify = Hook(HallEntry.Modify, TrainingHall.Entry.Modify),
            CanRename = () => camp.Party.Current is { } c && PartyMenu.IsPlayerCharacter(c),
            Rename = h.Hooks.Rename is not { } rename ? null : () =>
            {
                rename();
                if (h.Hooks.Notice?.Invoke() is { } note)
                    Message(h.Trainer(), note, 14);
            },
            Add = Hook(HallEntry.Add, TrainingHall.Entry.Add),
            Remove = Hook(HallEntry.Remove, TrainingHall.Entry.Remove),
            Load = Hook(HallEntry.Load, TrainingHall.Entry.Load),
            Train = () => Train(h.Trainer(), cheat),
            View = () =>
            {
                // 0x21AED, the camp's View, with DS:49F3 = 0 (no Use on the items menu).
                if (h.Hooks.View is { } view)
                    view();
                else
                    CharacterView.Run(camp.Trade, Venue.PartyMenu);
            },
            Save = () => saved = CampScreens.Save(camp),
            Begin = () => true,
            Exit = () =>
            {
                if (!camp.Dialog.YesNo(h.Text["Hall.QuitToDos"].ToUpperInvariant(), 14)) // 0x19DF7: 14 (Amiga hunk 10 +0xA38: 24); Workbench under Amiga (s48 fix)
                    return false;
                // 0x19E0E: with a party, the save (slot menu, Escape asks again) until one is written, unless one was
                // since the last other key (DS:557D); then the quit 0899:0000.
                while (!saved && camp.Party.Members.Count > 0 && camp.Save is not null)
                    saved = CampScreens.Save(camp);
                camp.Quit?.Invoke();
                return false; // the quit ends the program; the hall stays up until it does
            },
            Ended = () => last == HallEntry.Load && hall.LeaveAfterLoad ? HallEnd.Begun : null,
            MemberKey = member =>
            {
                camp.Trade.SelectMember(member);
                if (hall.PictureOver != HallPicture.None)
                    hall.PictureOver = HallPicture.UnderList; // 0x19CAB: START 0x1307 over the picture (DOSBox-X s43)
                redraw = false;
            },
            HiddenKey = () =>
            {
                saved = false; // J is a key other than E and S (0x19CB3)
                if (Password(h.Trainer()))
                    cheat = true;
            },
        };
        ShellHall.Run(new HallList(camp.Dialog), rules);
    }

    /// <summary>
    /// The hall's list as the explore screen draws it (<see cref="HallMenuRequest"/>, over the hall's picture): the
    /// shell's words, their first letters as the hotkeys. Answers: the entry; a member pick
    /// <see cref="ShellMenuKeys.Member"/>(the request's member answer); J <see cref="ShellMenuKeys.HiddenAnswer"/>;
    /// Escape, space and a hidden entry's letter null (the menu routine returns only the hotkeys of its line DS:05F0, so
    /// other letters are asked again).
    /// </summary>
    /// <summary>The hall's list asked once (<see cref="HallMenuRequest"/>): the item's index, a member answer, the hidden key's
    /// answer, or null.</summary>
    internal static int? Menu(Dialog dialog, string? prompt, IReadOnlyList<string> items) =>
        new HallList(dialog).VerticalMenu(prompt, items, new ShellMenuKeys());

    private sealed class HallList(Dialog dialog) : IShellUi
    {
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys)
        {
            var rows = items.Select(w => new HallMenuRow(w.ToUpperInvariant(), w.Length > 0 ? w[0] : '?')).ToList();
            while (true)
            {
                var a = dialog.Ask(new HallMenuRequest(rows, prompt ?? ShellHall.Prompt));
                if (a is int member)
                    return ShellMenuKeys.Member(member);
                if (a is not char key)
                    continue;
                key = char.ToUpperInvariant(key);
                if (key == PasswordKey)
                    return ShellMenuKeys.HiddenAnswer;
                for (int i = 0; i < rows.Count; i++)
                    if (char.ToUpperInvariant(rows[i].Key) == key)
                        return i;
                if (PartyMenuFlow.MenuHotkeys.Contains(key) || key is ' ' or '\0')
                    return null;
            }
        }

        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => VerticalMenu(prompt, items, new ShellMenuKeys());
        public void Print(string text, bool clearFirst) => throw new NotSupportedException("the hall's list only");
        public void WaitKey() => throw new NotSupportedException("the hall's list only");
        public void Pause(int milliseconds) => throw new NotSupportedException("the hall's list only");
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => throw new NotSupportedException("the hall's list only");
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) =>
            throw new NotSupportedException("the hall's list only");
        public int? ChooseMember(string prompt) => throw new NotSupportedException("the hall's list only");
        public long? Amount(string prompt, long max) => throw new NotSupportedException("the hall's list only");
        public bool YesNo(string prompt) => throw new NotSupportedException("the hall's list only");
        public string InputText(string prompt, int maxLength) => throw new NotSupportedException("the hall's list only");
        public void TextPage(IReadOnlyList<string> lines) => throw new NotSupportedException("the hall's list only");
    }

    /// <summary>The hidden key (0x19E2C): not an entry, never shown.</summary>
    public const char PasswordKey = 'J';

    /// <summary>
    /// J (0x19E2C): the program's first command-line word (ParamStr(1), Turbo Pascal System 0AF8:16BC) compared, exactly
    /// and with case, with the word at 0x19AC2 (0AF8:0C10). Equal: the cheat flag DS:470C := 1 and the message at
    /// 0x19AC8 on the bottom line in green with its pause (START 0x2233). Not equal: nothing. No line is read. The word
    /// comes from the player's files only; without them J does nothing.
    /// </summary>
    public static bool Password(HallTrainer h)
    {
        if (!IsProgramWord(h.Text, h.ProgramWord()))
            return false;
        Message(h, h.Text["Hall.Understood"], 10);
        return true;
    }

    /// <summary>Whether ParamStr(1) of <paramref name="tail"/> is the program's debugging word (from the player's files only).</summary>
    public static bool IsProgramWord(HallText text, string? tail) =>
        text.Program?.Text("Hall.Password") is { Length: > 0 } word && ParamStr1(tail) == word;

    /// <summary>ParamStr(1) of a DOS command tail: its first word (words end at a space or a control character).</summary>
    public static string ParamStr1(string? tail)
    {
        if (tail is null)
            return "";
        int i = 0;
        while (i < tail.Length && tail[i] <= ' ')
            i++;
        int start = i;
        while (i < tail.Length && tail[i] > ' ')
            i++;
        return tail[start..i];
    }

    internal static TrainingHall.Entry? EntryOf(char key) => char.ToUpperInvariant(key) switch
    {
        'C' => TrainingHall.Entry.Create,
        'D' => TrainingHall.Entry.Drop,
        'M' => TrainingHall.Entry.Modify,
        'T' => TrainingHall.Entry.Train,
        'V' => TrainingHall.Entry.View,
        'A' => TrainingHall.Entry.Add,
        'R' => TrainingHall.Entry.Remove,
        'L' => TrainingHall.Entry.Load,
        'S' => TrainingHall.Entry.Save,
        'B' => TrainingHall.Entry.Begin,
        'E' => TrainingHall.Entry.Exit,
        _ => null,
    };

    /// <summary>A message on the bottom line for the program's Delay (START 0x7DF8: game speed × 225 ms).</summary>
    /// <para>Curse's root:579f (<paramref name="cotab"/>): the text in <paramref name="colour"/> on
    /// <paramref name="ground"/> for root:57f9's pause (speed × 100 ms), then the row cleared.</para>
    /// <para><paramref name="atLeast"/>: the shortest time it stands, whatever the speed (CoK's hall:
    /// <see cref="ShellTiming.ShellNote"/>).</para>
    public static void Message(HallTrainer h, string text, byte colour, byte ground = 0, bool cotab = false,
        TimeSpan atLeast = default)
    {
        h.State.Message = (text.ToUpperInvariant(), colour);
        h.State.MessageGround = ground;
        try
        {
            // The Amiga's timed message (hunk 25 +0xE10, the hall's refusals hunk 10 +0x24FC …): speed · 100 ms.
            var pause = ShellTiming.Message(h.GameSpeed);
            h.Ask(new DelayRequest(pause > atLeast ? pause : atLeast));
        }
        finally
        {
            h.State.Message = null;
            h.State.MessageGround = 0;
        }
    }

    /// <summary>
    /// Train Character (0x1C32D): the checks (<see cref="TrainingHall.Check"/>; a refusal is a bottom-line message in
    /// yellow); the page "NAME will become:" with one line per class raised (column 6, rows 5 on: "    a level N
    /// class", then "and a level …"), the question; on Yes "Congratulations..." (green) and the level-up
    /// (<see cref="TrainingHall.Train"/>), the Learn list for a magic-user level.
    /// </summary>
    public static void Train(HallTrainer h, bool cheat)
    {
        if (h.Party.Current is not { } c || h.Tables is not { } t)
        {
            Message(h, "TRAINING NEEDS THE GAME'S TABLES.", 14);
            return;
        }
        int counted = cheat ? int.MaxValue : h.Visit.Counted(c);
        var offer = TrainingHall.Check(c, h.HallMask, cheat, t, cheat ? null : counted);
        if (offer.Refused)
        {
            string key = offer.Refusal switch
            {
                TrainingRefusal.NotConscious => "Hall.NotConscious",
                TrainingRefusal.NoMoney => "Hall.Costs",
                TrainingRefusal.WrongClass => "Hall.WrongClass",
                _ => "Hall.NotEnoughXp",
            };
            Message(h, h.Text[key], 14);
            return;
        }
        string name = c.NameInText.ToUpperInvariant();
        var page = new List<(int, int, string, byte)>
        {
            (4, 4, name, Chrome11),
            (name.Length + 4, 4, h.Text["Hall.WillBecome"].ToUpperInvariant(), 10),
        };
        int row = 4;
        foreach (var (cls, level) in TrainingHall.Raised(c, offer.Train, t))
        {
            row++;
            string words = (row == 5 ? h.Text["Hall.ALevel"] : h.Text["Hall.AndALevel"]).ToUpperInvariant();
            string cname = (h.Resources.ClassName(cls) ?? $"CLASS {cls}").ToUpperInvariant();
            page.Add((6, row, words + level.ToString(CultureInfo.InvariantCulture) + " " + cname, 10));
        }
        h.State.Page = page;
        try
        {
            if (!h.YesNo(h.Text["Hall.WishToTrain"].ToUpperInvariant()))
                return;
            Message(h, h.Text["Hall.Congratulations"], 10);
        }
        finally
        {
            h.State.Page = null;
        }
        try
        {
            h.Visit.Cut(c, offer.Cap);
            TrainingHall.Train(c, offer.Train, cheat, t, h.Random, list => Learn(h, c, list));
            h.Visit.Done(c, offer.Cap, counted);
        }
        catch (ProgramHaltException e)
        {
            h.Halt?.Invoke(e);
            throw;
        }
    }

    private const byte Chrome11 = 11;

    /// <summary>
    /// The Learn list (0x239D6 mode 4): "NAME'S SPELLS TO CHOOSE FROM", level headings, the spells; the only action is
    /// Learn and the list comes back until a spell is chosen (Escape does not leave). The first highlighted row
    /// is the list routine's entry rule (row 0 a heading → the window's last row; DOSBox-X showed the last one).
    /// </summary>
    /// <remarks>Curse (<paramref name="cotabRows"/>, <c>tpov_00c2:0a74</c> mode 4 as <see cref="CotabSpellLists.Build"/>
    /// orders it, with its headings): the rows and headings come from that list, the title is "NAME Spells " + the
    /// list's words (<c>tpov_00af:347c</c> kind 4, "to Choose", <paramref name="cotabWord"/>) as the camp's lists.</remarks>
    internal static int Learn(HallTrainer h, EclCharacter who, IReadOnlyList<int> spells, Func<int, int>? levelOf = null,
        IReadOnlyList<CampSpellRow>? cotabRows = null, string? cotabWord = null, string? word = null, bool noTitleRule = false)
    {
        var rows = new List<string>();
        var ids = new List<int>();
        var labels = new HashSet<int>();
        int last = 0;
        if (cotabRows is not null)
        {
            foreach (var r in cotabRows)
            {
                if (r.HeadingLevel is { } l)
                {
                    labels.Add(rows.Count);
                    rows.Add((h.Resources.LevelName(l) ?? $"LEVEL {l.ToString(CultureInfo.InvariantCulture)}").ToUpperInvariant());
                    ids.Add(0);
                }
                rows.Add("  " + (h.Resources.SpellName(r.Spell) ?? $"SPELL {r.Spell.ToString(CultureInfo.InvariantCulture)}").ToUpperInvariant());
                ids.Add(r.Spell);
            }
            spells = [];
        }
        foreach (int s in spells)
        {
            int level = levelOf?.Invoke(s) ?? h.Resources.Spells?[s].Level ?? 0;
            if (level != last)
            {
                labels.Add(rows.Count);
                rows.Add((h.Resources.LevelName(level) ?? $"LEVEL {level}").ToUpperInvariant());
                ids.Add(0);
                last = level;
            }
            rows.Add("  " + (h.Resources.SpellName(s) ?? $"SPELL {s.ToString(CultureInfo.InvariantCulture)}").ToUpperInvariant());
            ids.Add(s);
        }
        word = cotabWord ?? word ?? h.Text["Hall.ToChooseFrom"];
        string title = cotabWord is not null
            ? who.NameInText.ToUpperInvariant() + " " + h.Resources.Texts[Msg.SpellsWord] + cotabWord
            : who.NameInText.ToUpperInvariant() + "'S " + h.Resources.Texts[Msg.SpellsWord] + word.ToUpperInvariant();
        int row = 0, top = 0; // 0x1C8EB: the position word −1 once; the loop (back to 0x1C8F0) keeps it
        while (true)
        {
            // 0x270A2 action 4 gives no Exit, so Next / Prev follow the Learn word. The first highlight comes from the
            // list routine's entry (P, s30): row 0 is a heading, so the highlight steps up past it and wraps to the
            // window's last row (or the list's), which is what DOSBox-X showed.
            var a = h.Ask(new ListRequest([new ListLine(title, 11, 1)], rows,
                [h.Text["Hall.Learn"].ToUpperInvariant()], null, FirstRow: SpellLists.FirstRow)
            {
                Labels = labels,
                RowActions = new HashSet<int> { 0 },
                Paging = SpellLists.Paging(h.Resources.CombatTexts, memorize: false, wordsAt: 1),
                Selected = row,
                Top = top,
                // the list's screen: "Spells " + the list's words for kind 4 (0x239A0), the choose-spell prompt (action 4)
                Spell = new SpellPageLayout(who.Name.ToUpperInvariant(), CombatChooser.NameColour(who),
                    (h.Resources.Texts[Msg.SpellsWord] + word).ToUpperInvariant())
                {
                    Prompt = h.Resources.Texts[Msg.ChooseSpell].TrimEnd().ToUpperInvariant() + " ",
                    NoTitleRule = noTitleRule,
                },
            }) as ListAnswer ?? new ListAnswer(-1, 0);
            (row, top) = (Math.Max(0, a.Row), a.Top);
            if (a.Action == 0 && a.Row >= 0 && a.Row < ids.Count && ids[a.Row] != 0)
                return ids[a.Row];
        }
    }

    // ---- End game (0x20941) ----------------------------------------------------------------------------------------

    /// <summary>
    /// The end game (<see cref="EndGame.Steps"/>): DS:49F3 := 7 while it runs (restored after), the lines in the text
    /// window, the FINAL pictures over the view and animations on the clock (pauses the player cannot skip in the
    /// program; Enter skips a frame here as for every Client delay). Under Best / Amiga, when the chosen art has the
    /// Amiga's blocks 2, 7 and 8 (<see cref="ClientPlayer.EndArt"/>), the Amiga program's own sequence plays instead
    /// (<see cref="EndGame.AmigaSteps"/>: those three blocks in the picture window, no arena), all from the Amiga art.
    /// </summary>
    public static void EndGameSequence(ClientPlayer player, TextWindow text, Func<PlayerRequest, object?> ask, EclMemory memory)
    {
        bool amiga = AmigaEndGame(player, memory.Disk);
        var scene = new EndScene(memory.Disk) { Amiga = amiga };
        player.Scene = scene;
        int speed = memory.GameSpeed;
        try
        {
            foreach (var step in amiga ? EndGame.AmigaSteps() : EndGame.Steps(memory.Read(0x6E3E), speed))
            {
                switch (step)
                {
                    case EndGameClearText:
                        // The Amiga blanks the box's cells only (hunk 25 +0x197A): a 38-character line's pass-2 pixels
                        // stay on the frame until the closing redraw (FS-UAE s69); DOS clears the box.
                        if (amiga)
                            text.Clear();
                        else
                            text.Clear();
                        break;
                    case EndGameLine l:
                        // Under the Amiga pages the program's own strings (no quotation marks; FS-UAE s68).
                        text.Put(l.Row, 1, player.Resources.HallTexts.End(l.Text).ToUpperInvariant(), 10);
                        break;
                    case EndGamePicture p:
                        scene.Layers.RemoveAll(x => x.Animation);
                        scene.Layers.Add(new EndLayer(p.Block, p.Column, p.Row, 0, false));
                        break;
                    case EndGameAnimation a:
                        Animate(scene, a, speed, ask, player);
                        break;
                    case EndGameKey k:
                        // QoL (the ending's pages wait for a key): the page prompt on row 24 until a key, a click or
                        // a pad button; the page's animation goes on looping on the screen's clock meanwhile.
                        if (k.Looping is { } la && (player.EndArtDelays?.Invoke(scene.Disk, la.Block) ?? []) is { Count: > 0 } ld
                            && scene.Layers.Count > 0 && scene.Layers[^1].Animation)
                            scene.Loop = new EndLoop([.. ld.Select(d => EndGame.FrameTime(speed, d))]);
                        try
                        {
                            ask(new KeyRequest { PagePrompt = true });
                        }
                        finally
                        {
                            scene.Loop = null;
                        }
                        break;
                    case EndGameFrames fr:
                        int count = player.EndArt?.Invoke(scene.Disk, fr.Block)?.Frames.Count ?? 0;
                        foreach (int f in EndGame.FrameOrder(fr, count))
                        {
                            // Each frame is drawn whole over the window (FINAL pictures get no mask: h25 +0x5C4).
                            var layer = new EndLayer(fr.Block, fr.Column, fr.Row, f, true);
                            if (scene.Layers.Count == 1)
                                scene.Layers[0] = layer;
                            else
                                scene.Layers.Add(layer);
                            ask(new DelayRequest(EndGame.AmigaFrameTime) { Animation = true });
                        }
                        break;
                }
            }
        }
        finally
        {
            player.Scene = null;
            text.Clear();
        }
    }

    /// <summary>
    /// True when the Amiga end game plays: <see cref="ClientPlayer.AmigaEndGame"/> is on and the chosen art gives the
    /// Amiga version of every block it draws (never a mix of DOS and Amiga blocks in one run).
    /// </summary>
    public static bool AmigaEndGame(ClientPlayer player, int disk) =>
        player.AmigaEndGame && player.EndArt is { } art
        && EndGame.AmigaBlocks.All(b => art(disk, b) is { Variant: not "dos", Frames.Count: > 0 });

    private static void Animate(EndScene scene, EndGameAnimation a, int speed, Func<PlayerRequest, object?> ask, ClientPlayer player)
    {
        var delays = player.EndArtDelays?.Invoke(scene.Disk, a.Block) ?? [];
        if (delays.Count == 0)
            return;
        var layer = new EndLayer(a.Block, a.Column, a.Row, 0, true);
        scene.Layers.RemoveAll(x => x.Animation);
        scene.Layers.Add(layer);
        for (int loop = 0; loop < a.Loops; loop++)
            for (int f = 0; f < delays.Count; f++)
            {
                scene.Layers[^1] = layer with { Frame = f };
                ask(new DelayRequest(EndGame.FrameTime(speed, delays[f])) { Chained = true });
            }
    }
}

/// <summary>A FINAL block on the end-game screen: its frame, its top-left cell, whether it is the running animation.</summary>
public sealed record EndLayer(int Block, int Column, int Row, int Frame, bool Animation);

/// <summary>The end-game pictures the screen draws over the view (cells of 8 pixels, clipped to the screen).</summary>
public sealed class EndScene(int disk)
{
    public int Disk { get; } = disk;
    /// <summary>The Amiga sequence: the layers are drawn from the chosen art with their own palette, in the picture window.</summary>
    public bool Amiga { get; init; }
    public List<EndLayer> Layers { get; } = [];

    /// <summary>
    /// QoL (the ending's pages wait for a key): while a page waits, its animation (the last layer) goes on looping on
    /// this clock, each frame held as in the program's loop; null: the layers' own frames.
    /// </summary>
    public volatile EndLoop? Loop;

    /// <summary>The frame of <paramref name="layer"/> to draw now: <see cref="Loop"/>'s for the running animation.</summary>
    public int FrameOf(EndLayer layer) =>
        Loop is { } loop && layer.Animation && Layers.Count > 0 && ReferenceEquals(layer, Layers[^1]) ? loop.Frame() : layer.Frame;
}

/// <summary>
/// An animation that loops while its page waits for a key: frame k stays <paramref name="Holds"/>[k], starting from the
/// first frame (the program's loop ended on the last one).
/// </summary>
public sealed record EndLoop(IReadOnlyList<TimeSpan> Holds)
{
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>The frame showing now.</summary>
    public int Frame() => FrameAt(_clock.Elapsed);

    /// <summary>The frame showing <paramref name="elapsed"/> after the wait began.</summary>
    public int FrameAt(TimeSpan elapsed)
    {
        long total = Holds.Sum(h => h.Ticks);
        if (total <= 0)
            return 0;
        long t = elapsed.Ticks % total;
        for (int k = 0; k < Holds.Count; k++)
        {
            if (t < Holds[k].Ticks)
                return k;
            t -= Holds[k].Ticks;
        }
        return Holds.Count - 1;
    }
}

/// <summary>What the hall screens work on.</summary>
public sealed class HallContext
{
    public required CampContext Camp { get; init; }
    public required HallState State { get; init; }
    public required HallText Text { get; init; }
    public required EclMemory Memory { get; init; }
    public TrainingTables? Tables { get; init; }
    public required Func<ushort, ushort> Random { get; init; }
    /// <summary>The DS flags of the Create, Add and Exit entries (null: all shown).</summary>
    public bool[]? Defaults { get; init; }
    public HallHooks Hooks { get; init; } = new();
    /// <summary>The word after START on the DOS command line (ParamStr(1)), or null (the hall's J).</summary>
    public Func<string?> ProgramWord { get; init; } = () => null;

    /// <summary>The visit this context stands for (one per PROGRAM 0).</summary>
    public TrainingVisit Visit { get; init; } = new(() => PartyQol.KeepTrainingExperience);

    /// <summary>What J, Train and the hall's messages work on: the game's party, its hall mask $6DA8 and speed.</summary>
    public HallTrainer Trainer() => new()
    {
        Ask = Camp.Dialog.Ask,
        State = State,
        Text = Text,
        Resources = Camp.Resources,
        Party = Camp.Party,
        Tables = Tables,
        HallMask = Memory.Read(TrainingHall.HallMaskCell),
        GameSpeed = Memory.GameSpeed,
        Random = Random,
        Halt = Camp.Trade.Halt,
        ProgramWord = ProgramWord,
        Visit = Visit,
        YesNo = q => Camp.Dialog.YesNo(q),
    };
}

/// <summary>
/// What the menu routine's J (0x19E2C), Train Character (0x1C32D) and the bottom-line message (START 0x7DF8) need: the
/// training hall's (<see cref="HallContext.Trainer"/>) or the start-up party menu's (<see cref="PartyMenuFlow"/>: the
/// same routine 0x19AE0 on the menu's party).
/// </summary>
public sealed class HallTrainer
{
    public required Func<PlayerRequest, object?> Ask { get; init; }
    public required HallState State { get; init; }
    public required HallText Text { get; init; }
    public required ClientResources Resources { get; init; }
    public required EclParty Party { get; init; }
    public TrainingTables? Tables { get; init; }
    /// <summary>VM $6DA8 (the hall's classes).</summary>
    public ushort HallMask { get; init; }
    /// <summary>DS:49E2 (the message's pause is speed × 225 ms).</summary>
    public byte GameSpeed { get; init; } = 1;
    public required Func<ushort, ushort> Random { get; init; }
    public Action<ProgramHaltException>? Halt { get; init; }
    public Func<string?> ProgramWord { get; init; } = () => null;
    /// <summary>This visit to the hall: who trained in it, and the option that keeps the experience above one level.</summary>
    public TrainingVisit Visit { get; init; } = new(() => PartyQol.KeepTrainingExperience);
    /// <summary>The program's yes/no (0x2D9A0: the highlight on No first) with this prompt: true on Yes.</summary>
    public required Func<string, bool> YesNo { get; init; }
}

/// <summary>
/// The entries this screen does not run itself, by the program's routine: Create 0x19EEB, Drop 0x1B8B6, Modify
/// 0x1BA1E, Add 0x1C9EC, Remove 0x1E684 + 0x1CC10, Load 0x1F5E8. Null = a notice. Load copies the save over the
/// running game (<see cref="Data.Por.PorGame.LoadInHall"/>): with interface state 0 the hall stays up with the save's
/// party; with any other it ends (<see cref="HallState.LeaveAfterLoad"/>, 0x19D91) and the running script goes on at
/// its PC in the loaded script area. <see cref="HallLoadException"/> is left for a hall without a game.
/// </summary>
public sealed class HallHooks
{
    public Action? Create { get; set; }
    public Action? Drop { get; set; }
    public Action? Modify { get; set; }
    /// <summary>NEW NAME (ours, <see cref="ShellRename"/>); null: the entry is not shown.</summary>
    public Action? Rename { get; set; }
    public Action? Add { get; set; }
    public Action? Remove { get; set; }
    public Action? Load { get; set; }
    /// <summary>View (0x21AED on the program's page: <see cref="PartyMenuFlow.View"/>); null: the camp's View as it is
    /// drawn in the camp.</summary>
    public Action? View { get; set; }
    /// <summary>A message an entry left for the bottom line, taken after each entry and drawn in yellow (Curse's and
    /// SotSB's; PoR's Drop shows its own timed message in the entry, <see cref="PartyMenuRequest.Notice"/>).</summary>
    public Func<string?>? Notice { get; set; }

    public Action? For(TrainingHall.Entry e) => e switch
    {
        TrainingHall.Entry.Create => Create,
        TrainingHall.Entry.Drop => Drop,
        TrainingHall.Entry.Modify => Modify,
        TrainingHall.Entry.Add => Add,
        TrainingHall.Entry.Remove => Remove,
        TrainingHall.Entry.Load => Load,
        _ => null,
    };
}

/// <summary>
/// Load in the training hall picked a save: the running game ends here (the program leaves the menu after a successful
/// load, 0x19D91, and its game loop 0x403E starts on the loaded state); the screen loads <see cref="Slot"/>.
/// </summary>
public sealed class HallLoadException(char slot) : Exception($"load save {slot}")
{
    public char Slot { get; } = slot;
}

/// <summary>
/// Curse: Begin in the training hall's menu (PROGRAM 0, <c>tpov_00a7:01cc</c>) after its Load (offered only with every
/// member removed; the loader <c>tpov_00a1:37b5</c> brings the save's memory areas, the script area with them, and
/// sets DS:4FDB). The program returns into the hall's script at its old code pointer over the loaded script area
/// (docs/re/cotab-start-menu.md section 7, original-bugs.md "A hall's Load runs on in the hall's script"). Here the running
/// script ends at this point and the loaded game is entered as the start menu's Begin enters it
/// (<see cref="Begin"/>); the screen hands over to <see cref="Game"/>.
/// </summary>
public sealed class HallBeginLoadedException(PorGame game, byte mode, char slot, bool sotsb = false)
    : Exception($"begin with loaded save {slot}")
{
    /// <summary>The game the hall's Load made (<see cref="PorGame.LoadCotabSave"/>), with the menu's party.</summary>
    public PorGame Game { get; } = game;
    /// <summary>DS:4FD3 at the menu's entry, which Begin puts back (OVR 0x2056A).</summary>
    public byte Mode { get; } = mode;
    public char Slot { get; } = slot;

    /// <summary>UI thread, the old script's thread ended: Begin on a new one (<see cref="PorGame.RunCotabBegin"/>: DS:4FD3
    /// back, $7EA8 = 0, the area loop's loaded-game entry), until it ends or waits for the player. Returns the fault
    /// that ended it, if any.</summary>
    public Exception? Begin(ScriptRunner runner)
    {
        var g = Game;
        byte mode = Mode;
        runner.Start(() =>
        {
            if (!sotsb)
            {
                g.RunCotabBegin(mode);
                return;
            }
            // SotSB's start menu Begin (PartyMenuFlow.Sotsb): DS:67E7 back, $7EA8 = 0, the area loop's entry
            g.Memory.GameMode = mode;
            g.Memory.Write(SotsbStartMenu.HallCell, 0);
            g.RunSotsbBegin();
        });
        return runner.Fault;
    }
}
