using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Pod;

/// <summary>
/// What the PoD game host asks of the player's side (the Client): the text window, menus, keys, the member pick and the
/// refusal of a screen whose program data the module lacks. Called on the game's logic thread; every call may wait for the player.
/// </summary>
/// <remarks>The shell's questions (<see cref="IShellUi"/>, backlog step 18b merge step 1) come with it: PRINT / PRINTCLR is
/// <see cref="IShellUi.Print"/>, the program's pauses (DELAY 600 ms, <c>tpov_0040:176a</c>; the notices: the delay factor
/// $0012 × 100 ms) <see cref="IShellUi.Pause"/>, the JOURNAL handler's key wait and the "press a key" waits (PoD's
/// <c>WaitKey</c>) <see cref="IShellUi.WaitKey"/>; the others are answered through the PoD calls below.</remarks>
public interface IPodPlayer : IShellUi
{
    /// <summary>A line break in the text window.</summary>
    void PrintReturn();
    /// <summary>CLEARTEXT / the box cleared (PoD's <c>tpov_0108:167d</c>).</summary>
    void ClearText();
    /// <summary>A menu: horizontal on the bottom row, or vertical in the text window with <paramref name="prompt"/>.</summary>
    ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical);
    /// <summary>INPUTNUMBER.</summary>
    int InputNumber();
    /// <summary>The amount question PoD <c>tpov_00b5:019b</c>(max, prompt, colour) (<see cref="PodAmountInput"/>: the
    /// prompt on row 24, digits clamped to the maximum, Escape 0). The default, for scripted players, is
    /// <see cref="InputNumber"/> clamped to 0..max; the Client runs the program's key loop.</summary>
    long InputAmount(string prompt, long max, byte colour) => Math.Clamp((long)InputNumber(), 0, Math.Max(0, max));
    /// <summary>INPUTSTR (cut to 40 by the VM).</summary>
    string InputString();
    /// <summary>A party member picked (index), or null (test players' scripted answer; the program's pick is
    /// <see cref="PickMember(string, IReadOnlyList{string}, Core.Explore.PodPickArgs)"/>).</summary>
    int? PickMember(string prompt);
    /// <summary>The member pick <c>tpov_00ec:3497</c> (<see cref="Core.Explore.PodMemberPick"/>): <paramref name="prompt"/>
    /// with one space, the <paramref name="words"/> (Select, Exit), started and answered as <paramref name="args"/> say.
    /// Default: <see cref="PickMember(string)"/>.</summary>
    int? PickMember(string prompt, IReadOnlyList<string> words, Core.Explore.PodPickArgs args) => PickMember(prompt);
    /// <summary>
    /// A screen the PoD host cannot run (a module without the game's program, or a hook left unset): the bottom row says
    /// "<paramref name="what"/>: NO PROGRAM DATA" and waits for a key (<see cref="PodHooks"/>).
    /// </summary>
    void Refused(string what);

    /// <summary>PoD root:6977 (keypressed) in a loop that does not wait for keys (the rest): true when a key is waiting
    /// (read and dropped). Default: none.</summary>
    bool KeyWaiting() => false;

    /// <summary>A VACE animation of the module (<c>art/dos/vace/</c>: "intro", "ending"; <see cref="PodVacePlayer"/>) played
    /// to its end (keys go to <see cref="PodVacePlayer.Key"/>). Default: not shown.</summary>
    void Animation(string id) { }

    /// <summary>The introduction's pages (<see cref="PodIntro"/>: TITLE blocks 1–3 on their waits, a key ends a wait) shown
    /// to the end. Default: not shown.</summary>
    void Introduction(PodIntro intro) { }

    /// <summary>A full-screen text page (PoD's character page <c>tpov_00aa:0041</c>, the engine's page <see cref="PodPageDraw.Of"/>) shown
    /// until the next call; an empty list takes it down. Default: not shown (s176 lane W3).</summary>
    void Page(IReadOnlyList<PodPageDraw> draws) { }

    /// <summary>The party is destroyed: the end's page comes next.</summary>
    void PartyGone() { }

    /// <summary>The horizontal menu <c>tpov_0108:1009</c> that also hands back an extended key (DS:AAE6: Up, Down, Home,
    /// Escape, ...): (word, false) or (scan code, true). Default: <see cref="Menu"/>'s word.</summary>
    (int Answer, bool Extended) KeyMenu(string? prompt, IReadOnlyList<string> words) => (Menu(prompt, words, false), false);

    /// <summary>A key menu whose extended keys go to the member keys <c>tpov_00aa:2f7b</c> (the camp, Magic, Alter,
    /// Difficulty, the temple, the shops, the loot menu): as <see cref="KeyMenu"/>, the front end also handing its member
    /// keys back as Up / Down (0x48 / 0x50) and a click on party member k as
    /// <see cref="Core.Explore.PodMemberKeys.Click"/> + k. Default: <see cref="KeyMenu"/>.</summary>
    (int Answer, bool Extended) MemberKeyMenu(string? prompt, IReadOnlyList<string> words) => KeyMenu(prompt, words);

    /// <summary>DS:AAE5, the lit entry of the next menu or list (<c>tpov_0108:1009</c> / <c>:1d45</c>), as the program sets
    /// it before the call (e.g. <c>tpov_004f:0e4b</c>'s 1 before the take list). Default: ignored.</summary>
    void SetMenuLit(byte lit) { }

    /// <summary>PoD <c>root:54b0</c>(text, ink, 0): row 24 blanked, the text at column 0 in <paramref name="ink"/>, the delay
    /// <c>root:550a</c> (<paramref name="milliseconds"/>: global byte 0x11 × 100), the row blanked (<see cref="PodBottomLine"/>).
    /// Default: the text window and a key wait.</summary>
    void BottomLine(string text, byte ink, int milliseconds)
    {
        Print(text, true);
        WaitKey();
    }

    /// <summary>DS:AAE5 as the last menu left it (the lit entry when it answered), or null (default: not tracked).</summary>
    byte? LastMenuLit() => null;

    /// <summary>One raw key (root:6887's ReadKey): the ASCII byte, and the scan code when it is 0. Default: Escape.</summary>
    (byte Ascii, byte Scan) ReadKey() => (0x1B, 0);

    /// <summary>The window, word and screen of the next vertical list (<c>tpov_0108:1d45</c>'s left, top, right, bottom and
    /// words, as its caller passes them), set before <see cref="Menu"/>. Default: ignored (the text window and "Select"). Only
    /// the default <see cref="IShellUi.VerticalMenu(string?, IReadOnlyList{string}, ShellMenuKeys)"/> sets it (and only
    /// the default ListPage paths call <see cref="ListKeys"/>): the Client answers the shell's lists itself (s211 lane E),
    /// so both model PoD's widget for the test players.</summary>
    void SetListWindow(PodListWindowSpec spec) { }

    /// <summary>
    /// PoD's list <c>tpov_0108:1d45</c> with the caller's own word table (<paramref name="spec"/>'s
    /// <see cref="PodListWindowSpec.Shown"/> and <see cref="PodListWindowSpec.Last"/>, set by <c>tpov_0108:00ab</c> before
    /// it) and the Exit word added: the key (a word's index; 0x1B for Escape and Exit) and the row under the lit row (null:
    /// none). Default: the vertical list, then the words (with Exit) as a horizontal menu.
    /// </summary>
    (byte Key, int? Row) ListKeys(string? prompt, IReadOnlyList<string> rows, PodListWindowSpec spec)
    {
        int i = Menu(prompt, [.. rows, "Exit"], true);
        if (i < 0 || i >= rows.Count)
            return (0x1B, null);
        var words = spec.Word.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var shown = spec.Shown ?? [0];
        var offered = shown.Select(k => k < words.Length ? words[k] : k.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        int j = Menu(null, [.. offered, "Exit"], false);
        return j >= 0 && j < offered.Count ? ((byte)shown[j], i) : ((byte)0x1B, null);
    }

    /// <summary>The text window's print <c>root:4c88</c> in <paramref name="colour"/> (the callers that pass their own, e.g.
    /// <c>tpov_004f:107c</c>'s DS:2525 in 10 and DS:254E in 15). Default: <see cref="Print"/>.</summary>
    void PrintIn(string text, bool clearFirst, byte colour) => Print(text, clearFirst);

    /// <summary>A line of a script's DAMAGE in 15 on a row of its own, a full text window waiting for a key and cleared first
    /// (<c>tpov_0055:157f</c>, 0x41810). Default: a new row, then <see cref="PrintIn"/>.</summary>
    void HitLine(string line)
    {
        PrintReturn();
        PrintIn(line, false, 15);
    }

    /// <summary>Root <c>4b44</c>-style positioned text in the text window: <paramref name="text"/> at
    /// (<paramref name="column"/>, <paramref name="row"/>) in <paramref name="colour"/>. Default: <see cref="Print"/>.</summary>
    void PrintAt(int column, int row, string text, byte colour) => Print(text, false);

    /// <summary><see cref="PrintAt"/> set at once, never typed out: a line drawn again and again (the rest time).</summary>
    void PutAt(int column, int row, string text, byte colour) => PrintAt(column, row, text, colour);

    /// <summary>The text window cleared from <paramref name="row"/> (0x11..0x16) down, the rows above kept (PoD
    /// <c>tpov_00ec:1b08</c>'s out-of-fight clear, root 4201:0217(1, row, 0x26, 0x16)). Default: <see cref="ClearText"/>.</summary>
    void ClearFrom(int row) => ClearText();

    /// <summary>A picture in the view window (PIC block <paramref name="block"/>'s frame 0 at (24, 24), its colours into the
    /// DAC: <c>tpov_0111:01f1</c>("PIC", block, 0), <c>tpov_0111:00a8</c>(0, 1, 3, 3)) until the next call; null takes it
    /// down (the 3D view again). <paramref name="script"/>: put up by ECL PICTURE (taken down also when the program's
    /// picture flag DS:C584 is cleared: the script init, EXIT, COMBAT, the area loop). Default: not shown.</summary>
    void ViewPicture(int? block, bool script = false) { }

    /// <summary>ECL PICTURE's outdoor picture <paramref name="v"/> (0xF0..0xFE: BIGPIC1 block v on the full screen,
    /// <c>tpov_0111:0b1c</c>(v) and <c>:0baf</c>) until the next PICTURE or the program's picture flag DS:C584 goes; null
    /// takes it down. Default: not shown.</summary>
    void OutdoorPicture(int? v) { }

    /// <summary>An encounter's sprite over the 3D view, its frame counted from 1 (null: gone). Default: not shown.</summary>
    void ViewSprite((int Sprite, int Frame)? sprite) { }

    // ---- The shell's questions (IShellUi) on PoD's calls -----------------------------------------------------------

    /// <summary>PoD's menu line (<see cref="Menu"/>, horizontal): its Escape answers the Exit word, so never null.</summary>
    int? IShellUi.MenuLine(string? prompt, IReadOnlyList<string> words) =>
        words.Count == 0 ? null : Menu(prompt, PodWords(words), false);

    /// <summary>The shell's words as PoD's menu widget reads them (<c>tpov_0108:0e07</c> takes every capital as a word's
    /// hotkey, so "CAST" would fall apart into letters, s185 lane H): an all-capital word in the program's case, its first
    /// letter capital ("Cast"); other words as they are.</summary>
    static IReadOnlyList<string> PodWords(IReadOnlyList<string> words) =>
        [.. words.Select(w => w.Length > 1 && !w.Any(char.IsLower) ? char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant() : w)];

    /// <summary>PoD's key menu (<see cref="KeyMenu"/>) with the menu's own key answers: the lit word (or the Confirm word)
    /// lit first (<see cref="SetMenuLit"/>, so Return picks it), the extended keys Up (0x48), Down (0x50), Left (0x4B) and
    /// Right (0x4D) answered by <paramref name="keys"/>; with <see cref="ShellMenuKeys.Members"/> the member key menu
    /// (<see cref="MemberKeyMenu"/>), whose other extended keys answer <see cref="ShellMenuKeys.Member"/>(scan code);
    /// Escape and any other extended key answer null.</summary>
    int? IShellUi.MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
    {
        if (words.Count == 0)
            return null;
        if ((keys.Lit ?? keys.Confirm) is int lit and >= 0 && lit < words.Count)
            SetMenuLit((byte)lit);
        var (a, ext) = keys.Members ? MemberKeyMenu(prompt, PodWords(words)) : KeyMenu(prompt, PodWords(words));
        if (!ext)
            return a >= 0 && a < words.Count ? a : null;
        int? own = a switch { 0x48 => keys.Up, 0x50 => keys.Down, 0x4B => keys.Left, 0x4D => keys.Right, _ => null };
        // The member keys (tpov_00aa:2f7b: Up / Down, Home / End, a click on the party list) go back as member answers.
        return own ?? (keys.Members && a != 0x1B ? ShellMenuKeys.Member(a) : null);
    }

    /// <summary>PoD's vertical menu (<see cref="Menu"/>).</summary>
    int? IShellUi.VerticalMenu(string? prompt, IReadOnlyList<string> items) =>
        items.Count == 0 ? null : Menu(prompt, items, true);

    /// <summary>The training hall's list (the shell's <c>ShellHall</c>): PoD's list window <c>tpov_0108:1d45</c> in the
    /// party menu's rectangle (column 9, rows 12..0x16, right 0x26, the outer frame, the word "Select") opened on the lit
    /// row, then <see cref="Menu"/>. The member keys are the commands' gate's (PoD <c>tpov_00aa:3594</c>).</summary>
    int? IShellUi.VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys)
    {
        if (items.Count == 0)
            return null;
        SetListWindow(new PodListWindowSpec("Select", 9, 0xC, 0x26, 0x16, true, Row: keys.Lit ?? 0));
        int i = Menu("", items, true);
        return i >= 0 && i < items.Count ? i : null;
    }

    /// <summary>PoD's list <c>tpov_0108:1d45</c> (<see cref="ListKeys"/>) in the text window's rectangle with the outer
    /// frame, the words as its word table (Exit added): the word, or null on Escape and Exit.</summary>
    ShellListAnswer? IShellUi.ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words)
    {
        if (rows.Count == 0 || words.Count == 0)
            return null;
        var shown = Enumerable.Range(0, words.Count).ToList();
        var (key, row) = ListKeys(prompt, rows,
            new PodListWindowSpec(string.Join(' ', PodWords(words)), 1, 1, 0x26, 0x16, true, shown, (byte)(words.Count - 1)));
        return key < words.Count ? new ShellListAnswer(key, row) : null;
    }

    /// <summary>The shell's list page with its member's heading (the Items page, merge step 9): the outer frame, the member's
    /// name at (1, 1) in its colour and the title after it in 10 (<see cref="Page"/>), then PoD's list in (1, 5)..(38, 22)
    /// with the words as its word table (Exit added), opening on the page's row with its word lit; without a member the
    /// plain list page. The word, or null on Escape and Exit.</summary>
    ShellListAnswer? IShellUi.ListPage(ShellListPage page)
    {
        var self = (IShellUi)this;
        if (page.Words.Count == 0)
        {
            // a page only looked at (DISPLAY, View's SPELLS): the rows on the full-screen page until a key
            self.TextPage([.. page.Prompt is { Length: > 0 } t ? new[] { t } : [], .. page.Rows]);
            return null;
        }
        if (page.Member is not { } c)
            return self.ListPage(page.Prompt, page.Rows, page.Words);
        if (page.Rows.Count == 0 || page.Words.Count == 0)
            return null;
        var heading = new List<PodPageDraw> { PodPageDraw.OuterFrame };
        PodPageDraw.Name(heading, c, 1, 1, false, 0, "");
        if (page.Prompt is { Length: > 0 } title)
            heading.Add(new(c.Name.Length + 4, 1, 10, PodWords([title])[0]));
        Page(heading);
        if (page.Lit is int lit and >= 0 && lit < page.Words.Count)
            SetMenuLit((byte)lit);
        var shown = Enumerable.Range(0, page.Words.Count).ToList();
        var (key, row) = ListKeys(null, page.Rows,
            new PodListWindowSpec(string.Join(' ', PodWords(page.Words)), 1, 5, 0x26, 0x16, false, shown,
                (byte)(page.Words.Count - 1), page.Row));
        return key < page.Words.Count ? new ShellListAnswer(key, row) : null;
    }

    /// <summary>The engine's character page (<see cref="ShellSheetPage"/>) on PoD's full-screen page (<see cref="Page"/>),
    /// then the key menu under it with the lit word; Escape leaves, other extended keys are ignored.</summary>
    int? IShellUi.SheetMenu(EclCharacter member, ShellSheet sheet, IReadOnlyList<string> words, ShellMenuKeys keys)
    {
        Page(PodPageDraw.Of(ShellSheetPage.Cells(sheet)));
        if (keys.Lit is int lit and >= 0 && lit < words.Count)
            SetMenuLit((byte)lit);
        while (true)
        {
            // tpov_00aa:0c9d's loop: a word, or Escape (DS:AAE6 set: Exit); any other extended key does nothing
            var (a, ext) = KeyMenu(null, PodWords(words));
            if (!ext)
                return a >= 0 && a < words.Count ? a : null;
            if (a == 0x1B)
                return null;
        }
    }

    /// <summary>PoD's member pick (<see cref="PickMember(string)"/>, as WHO runs it).</summary>
    int? IShellUi.ChooseMember(string prompt) => PickMember(prompt);

    /// <summary>PoD's amount question <c>tpov_00b5:019b</c> (<see cref="InputAmount"/>, in colour 10 as the coin screens
    /// ask it): Escape answers 0, so never null.</summary>
    long? IShellUi.Amount(string prompt, long max) => InputAmount(prompt, max, 10);

    /// <summary>A Yes / No menu line under the question (<see cref="Menu"/>): true on Yes.</summary>
    bool IShellUi.YesNo(string prompt) => Menu(prompt, ["Yes", "No"], false) == 0;

    /// <summary>INPUTSTR (<see cref="InputString"/>) after the prompt in the text window, cut to
    /// <paramref name="maxLength"/>.</summary>
    string IShellUi.InputText(string prompt, int maxLength)
    {
        if (prompt.Length > 0)
            Print(prompt, false);
        var s = InputString();
        return s.Length > maxLength ? s[..Math.Max(0, maxLength)] : s;
    }

    /// <summary>The lines on PoD's full-screen page (<see cref="Page"/>: the outer frame, a line per row from row 1 in
    /// colour 10) until a key, then the page taken down.</summary>
    void IShellUi.TextPage(IReadOnlyList<string> lines)
    {
        Page([PodPageDraw.OuterFrame, .. lines.Select((l, i) => new PodPageDraw(1, 1 + i, 10, l))]);
        WaitKey();
        Page([]);
    }
}

/// <summary>
/// A vertical list's window as its caller hands it to PoD <c>tpov_0108:1d45</c>: the menu word (DS:30C9 "Take", DS:2B8D
/// "Select"), the rectangle (left, top, right, bottom in cells), and whether the caller drew PoD <c>root:14f4</c> first (the
/// screen above row 23 cleared, the outer frame: the list stands alone on the screen). <paramref name="Shown"/>: the
/// caller's word table (the word index of each slot, <c>tpov_0108:00ab</c>), <paramref name="Word"/> then being the whole
/// word line; <paramref name="Last"/> the last word index (the widget's Next / Prev / Exit follow it). Null: the one word.
/// <paramref name="Row"/>: the lit row the list opens on (the caller's var index, <c>[bp+0xA]</c> of <c>:1d45</c>; s187:
/// the Items page keeps it between asks).
/// </summary>
public sealed record PodListWindowSpec(string Word, int Left, int Top, int Right, int Bottom, bool OuterFrame,
    IReadOnlyList<int>? Shown = null, byte Last = 0, int Row = 0);

/// <summary>
/// The PoD host's entry points for the screens other lanes build (G6, s176): each null hook refuses its screen with a
/// "NO PROGRAM DATA" line (<see cref="IPodPlayer.Refused"/>). Set them once at start-up (docs/re/pod-explore.md section 6).
/// </summary>
public sealed class PodHooks
{
    /// <summary>COMBAT's fight (<c>tpov_005f:010e</c>, PoD): the monsters LOADMON put on the list fight the party.</summary>
    public Action<PodGame>? Fight { get; set; }
    /// <summary>COMBAT with global byte 0x13 = 1: the temple screen (the byte cleared by the VM).</summary>
    public Action<PodGame>? Temple { get; set; }
    /// <summary>COMBAT with global byte 0x30 = 1: the vault (VAULTx.DAT, <see cref="PodVault"/>).</summary>
    public Action<PodGame>? Vault { get; set; }
    /// <summary>COMBAT after TREASURE: the treasure screen (take, share).</summary>
    public Action<PodGame>? Treasure { get; set; }
    /// <summary>SHOP (opcode 0x3C, PoD <c>tpov_0040</c>'s handler): set 1–11's stock ids, from DS:0017.. by DS:0001+s /
    /// DS:000C+s (the shops lane reads the tables); the VM puts the items on the treasure list.</summary>
    public Func<PodGame, byte, IReadOnlyList<byte>>? ShopStock { get; set; }
    /// <summary>SHOP's screen for set <c>s</c> (the stock already on the treasure list).</summary>
    public Action<PodGame, byte>? Shop { get; set; }
    /// <summary>The camp (<c>tpov_0040:1ec2</c>'s menu, also PROGRAM 9): returns true when the rest was interrupted
    /// (vector 3 then runs).</summary>
    public Func<PodGame, bool>? Camp { get; set; }

    /// <summary>The camp's LOAD (the shell's, the 1992 games'): picks a save and hands the game over; true when the camp ends
    /// with it. Null: no LOAD on the camp line.</summary>
    public Func<PodGame, bool>? CampLoad { get; set; }
    /// <summary>WAITKEY's word DS:0E34 ("~Press button or enter to continue", the '~' dropped) from the program, or null
    /// (the player's own key wait).</summary>
    public string? KeyWaitWord { get; set; }
    /// <summary>PROGRAM 0: the start / character menu <c>tpov_0075:011f</c>.</summary>
    public Action<PodGame>? StartMenu { get; set; }
    /// <summary>SOUND (opcode 0x1E as PoD reads it, <c>tpov_0040:24cd</c>): music (true, n) or an effect (false, 2–14);
    /// also the step sound (DS:3DFE, <c>tpov_0068:00a4</c>): (false, 0).</summary>
    public Action<bool, byte>? Sound { get; set; }
    /// <summary>A song stopped (PoD <c>root:5a98</c> at the top of each main-loop pass, <c>root:5a1b</c> after the demo's
    /// introduction): the sound unit's stop.</summary>
    public Action? StopMusic { get; set; }
    /// <summary>A program sound site where PoD Amiga plays another word: (DOS effect, Amiga word)
    /// (<see cref="GoldBox.Core.Sound.PodSoundUnit.PlayEffect(int, int)"/>).</summary>
    public Action<int, int>? EffectOrAmiga { get; set; }
    /// <summary>A sound only PoD Amiga's program plays (<see cref="GoldBox.Core.Sound.PodSoundUnit.AmigaOnly"/>).</summary>
    public Action<int>? AmigaOnly { get; set; }
    /// <summary>CAST from the command line (word 2, <c>tpov_006b:04f2</c>).</summary>
    public Action<PodGame>? Cast { get; set; }
    /// <summary>SAVE from the adventure menu (the shell's, MC's SAVE): the camp's Save (<c>tpov_006e:2989</c>: the slot menu,
    /// then the writer); null: no SAVE on the line.</summary>
    public Action<PodGame>? Save { get; set; }
    /// <summary>VIEW from the command line (word 3, <c>tpov_00aa:0c9d</c>): the current member's page.</summary>
    public Action<PodGame>? View { get; set; }
    /// <summary>The fight turn menu's View (<c>tpov_005f:09c4</c> calls <c>tpov_00aa:0c9d</c>(var done) with DS:880C = 5)
    /// on the creature: answers done.</summary>
    public Func<PodGame, GoldBox.Core.Ecl.EclCharacter, bool>? FightView { get; set; }
    /// <summary>The fight turn menu's Use (<c>tpov_005f:09c4</c> calls the Items page <c>tpov_00aa:1067</c>(var done) with
    /// DS:880C = 5) on the creature: answers done.</summary>
    public Func<PodGame, GoldBox.Core.Ecl.EclCharacter, bool>? FightUse { get; set; }
    /// <summary>An effect's end (<c>tpov_00e2:0104</c>, the spells' removal); null takes it off the list only.</summary>
    public Action<EclCharacter, byte[]>? EffectExpired { get; set; }
    /// <summary>PROGRAM 1's save to slot Z before the program quits (the host writes it when set).</summary>
    public Action<PodGame>? AutoSave { get; set; }
}

/// <summary>
/// Pools of Darkness on the game host (PLAN step 3, G6): the VM <c>ecl-pod-1.10</c> on <see cref="PodGameHost"/>, the
/// area loop (<see cref="PodAreaLoop"/>), the loaded map (LOADFILES), the game clock (<see cref="PodExplore.AdvanceClock"/>)
/// and the save load / write (<see cref="PodSaveGame"/>, <see cref="PodEngineSave"/>). The screens are the Client's;
/// the host reaches them through <see cref="PodHooks"/>.
/// </summary>
public sealed partial class PodGame
{
    public IGameContent Content { get; }
    public IPodPlayer Player { get; }
    public PodHooks Hooks { get; }
    public EclMemory Memory { get; }
    public EclVm Vm { get; }
    public PodAreaLoop Loop { get; }
    public TurboPascalRandom Rng { get; }

    /// <summary>The step sound's effect: the word DS:3DFE (10).</summary>
    public const byte StepEffect = 10;

    /// <summary>The effect engine outside a fight: PoD's handler unit <c>tpov_007c</c> (<see cref="EffectHandlers.UsePodEngine"/>)
    /// with PoD's rolls; an effect's end goes through its removal <c>tpov_00e2:0104</c> (docs/re/pod-explore.md "Host wiring").</summary>
    public EffectHandlers Effects { get; }

    /// <summary>The handler unit on <see cref="Effects"/> (its host inputs: party, current member, tables).</summary>
    public PodEffects EffectUnit { get; }

    /// <summary>The camp's state (rest time, DS:82E6's effect flags): the one store the clock <c>tpov_00b2:02e7</c> uses
    /// from CLOCK, the area loop and the camp (<see cref="EclMemory.PodCamp"/>).</summary>
    public CampState Camp { get; } = new();

    /// <summary>The camp's rest made last (<see cref="PodHostScreens.NewRest"/>): its DS:AE7D (<see cref="PodCampRest.Resting"/>)
    /// moves the out-of-fight message line down a row while the rest loop runs.</summary>
    public PodCampRest? Rest { get; set; }

    /// <summary>The member last traded with (PoD DS:82E2, Trade's pick starts there; <c>tpov_00aa:1a95</c>).</summary>
    public EclCharacter? LastTraded { get; set; }

    /// <summary>DS:9CFE: a clock carry passed a year (<see cref="EclMemory.PodYearCarried"/>; the after-fight ageing reads it).</summary>
    public bool YearCarried
    {
        get => Memory.PodYearCarried;
        set => Memory.PodYearCarried = value;
    }

    private FightKit? _kit;
    private bool _kitTried;

    /// <summary>The fight kit: a game folder's from its program (<see cref="PodFight.Kit(PodProgram, BaseItemTable)"/>), a
    /// module's from its rules (<see cref="PodFight.Kit(PorRulesSet, BaseItemTable, byte[])"/>: the turn-undead table from
    /// <c>rules/turnUndead.json</c>, the recalculation on the content's segment), or null.</summary>
    public FightKit? Kit
    {
        get
        {
            if (!_kitTried)
            {
                _kitTried = true;
                // GameModule.RulesTables answers Curse and SotSB only: PoD's rules files are read here.
                // A game folder (s214): no rules files, so the kit is built from its program (GAME.EXE's data segment,
                // ITEMS) as PodFight.Kit(PodProgram, BaseItemTable) does; the folder answered no RulesTables, so a
                // PodGame on an installed folder had no kit and every fight was refused.
                if (IsDqk)
                    _kit = DqkKit(); // PodGame.Dqk.cs
                else if (Content is GoldBox.Data.Por.DaxGameDirectory dir && Content.Game == GameProfiles.Pod && PodProgram.Open(dir.Root) is { } program
                    && Content.ItemTypes() is { } folderItems)
                    _kit = PodFight.Kit(program, folderItems);
                var rules = _kit is not null ? null
                    : Content.RulesTables() ?? (Content is GameModule gm ? PorRulesTables.Read(gm.Modules) : null);
                if (!IsDqk && Content.ItemTypes() is { } items && rules is not null)
                    // the recalculation on the content's segment (a folder's program DS, a module's rebuilt one: s185)
                    try { _kit = PodFight.Kit(rules, items, PodProgram.SegmentFor(Content)); } catch (RulesTablesException) { _kit = null; }
                if (_kit is not null)
                    EffectUnit.SpellTable = _kit.SotsbSpellBytes; // DS:6518.. (the handlers' spell table)
            }
            return _kit;
        }
    }

    /// <summary>PoD's record recalculations (lane R's <see cref="PodRecalc"/>: <c>tpov_00ec:0ebf</c>, <c>tpov_0102:02f5</c>,
    /// the heal <c>tpov_00e2:212c</c>) on the program's data segment, or null (a module without the program: the screens
    /// that need them refuse). The content's own (below) unless <see cref="UseRecalc"/> gave one.</summary>
    private PodRecalc? _recalcGiven;

    /// <summary>The party modifier global byte 0x1B (signed) the stat recalculation takes.</summary>
    public sbyte PartyModifier => (sbyte)Memory.PodGlobals[0x1B];

    /// <summary>Hands the recalculations to the game and its effect engine's seams (the stat and class recalculations).</summary>
    public void UseRecalc(PodRecalc? recalc)
    {
        _recalcGiven = recalc;
        if (IsDqk && recalc is not null)
            WireDqkRecalc(recalc); // the Client gives its own: without this nobody was slowed under water
        Effects.PodRecalcs = Recalc;
        Effects.PodSeams.Recalc = recalc is null ? null : c => recalc.Stat(c, PartyModifier);
        Effects.PodSeams.ClassRecalc = recalc is null ? null : recalc.Class;
        if (recalc is not null)
            FightSpells.PodWireEffects(Effects, recalc); // the heal, abilities pass, item add, level experience (lane E3)
    }

    private List<byte[]>? _templates;

    /// <summary>
    /// TREASURE's and SHOP's item template (PoD <c>tpov_0040:13e0</c> / <c>:251f</c>): the 17 bytes at DS:9CFF + (id − 1)
    /// × 17, ITEM0's block 1 (<c>records/itemTemplates.json</c>); null for id 0 (the bytes before the table: machine artifact, s193); id 255
    /// (the random scroll <c>tpov_0055:1abe</c>: <see cref="PodTreasureMaker.RandomItem"/>) or a module without the file.
    /// </summary>
    public byte[]? ItemTemplate(byte id)
    {
        if (id == 0)
            return null;
        if (id == 255 && IsDqk)
            return Recalc is { } tables ? DqkItems.RandomScroll(n => FightRules.Dice(r => Rng.Next(r), 1, (byte)n), tables.D) : null;
        if (id == 255) // the random scroll tpov_0055:1abe (lane H2's PodTreasureMaker); each spell is the dice
            // tpov_00e2:1374 pushed (1, 0x7E) = 1d126 on the game's Random, re-rolled until the class byte is 2 (read s215)
            return PodTreasureMaker.RandomItem(() => FightRules.Dice(r => Rng.Next(r), 1, 0x7E), s => (byte)SpellClass(s));
        _templates ??= Content is GameModule gm && gm.Modules.File(PodImporter.ItemTemplatesPath) is { } f
            ? PorModuleCodec.Records(ModuleJson.Read<RecordListDocument>(f)) : [];
        return id - 1 < _templates.Count ? _templates[id - 1] : null;
    }

    /// <summary>The combat icon (CPIC block) LOADMON put in each icon slot (the slot's picture), for the fight's drawing.</summary>
    public Dictionary<int, byte> CombatPictures { get; } = [];

    /// <summary>
    /// LOADMON's loader PoD <c>tpov_0055:0367</c>: a 0x1FE-byte record from <c>tpov_006e:1aa3(record, 0, id)</c>
    /// (<see cref="PodNpcLoader.Load"/> with the pool flag 0: the items from GetMem) on the content's MON1 blocks, the
    /// class bits DS:6DB2 from <see cref="Recalc"/>; the picture is noted for slot <paramref name="iconSlot"/>. Null: no
    /// record (the program halts on "Unable to load monster"). Confirmed: PodMonsterLoaderProgramTests (400 cases).
    /// </summary>
    public EclCharacter? LoadMonster(byte id, byte picture, int iconSlot)
    {
        var rec = IsDqk ? DqkCreature(id) : PodNpcLoader.Load(Content.Monster(1, id), Recalc is { } r ? r.D : null, pool: false);
        if (rec is not null)
            CombatPictures[iconSlot] = picture;
        return rec;
    }

    /// <summary>The spell table's casting-class byte (DS:6518 + 16 · id; 0 without the kit).</summary>
    public int SpellClass(int id) => Kit?.Spells[id].CastClass ?? 0;

    /// <summary>The spell table's level byte (DS:651B + 16 · id; 0 without the kit).</summary>
    public int SpellLevel(int id) => Kit?.Spells[id].Level ?? 0;

    /// <summary>The GEO block loaded (global byte 0x12's map), or null in the overland / before LOADFILES.</summary>
    public AreaMap? Map => Loop.Map;

    /// <summary>The wall set LOADFILES loaded last (DS:A9F8, <see cref="EclMemory.PodWallSet"/>); the view's.</summary>
    public int WallSet => Memory.PodWallSet;

    /// <summary>The game was loaded from a save: <see cref="Begin"/> enters the area loop as a load.</summary>
    public bool Loaded { get; private set; }

    /// <summary>How many saves were loaded into this game (each <see cref="LoadOriginal"/>).</summary>
    public int Loads { get; private set; }

    /// <summary>How many Load > Secret imports ran in this game (<see cref="PodSecretLoad"/>).</summary>
    public int SecretLoads { get; private set; }

    /// <summary>A Load > Secret (PoD <c>tpov_006e:203e</c>, DS:AE83 = 0) ran: DS:8811 := 0 (<c>:2352</c>), so the game is
    /// not a loaded one: the area loop's entry starts it as a new game with the imported party.</summary>
    internal void SecretLoaded()
    {
        Loaded = false;
        SecretLoads++;
        NewAdventure();
    }

    /// <summary>
    /// The party's vault now (<see cref="PodVault"/>'s file), or null while it was never used. It belongs to the save: a
    /// load brings its own, <see cref="Save"/> writes it, a new adventure has none. (The program keeps one
    /// <c>VAULTx.DAT</c> per slot with <c>tmpVault.dat</c> as the working copy, renamed at the save:
    /// <see cref="PodVault.SaveStep"/>; the same result, and it holds for any number of slots.)
    /// </summary>
    public byte[]? VaultFile { get; set; }

    /// <summary>A new adventure after another one (the area loop ended, a Silver Blades party loaded): nothing of the one
    /// before carries over into the vault or the player's save sections.</summary>
    public void NewAdventure()
    {
        VaultFile = null;
        Qol?.Reset();
    }

    /// <summary>The slot letter of the save loaded (the vault's slot, DS:D925), or null.</summary>
    public char? Slot { get; private set; }

    /// <summary>PoD's recalculations on this content (<see cref="PodProgram.RecalcFor(Games.IGameContent)"/>: the folder's
    /// program or the module's rules files), or null when they are not there (the load keeps the bytes as read).</summary>
    public Core.Game.PodRecalc? Recalc => _recalcGiven ?? _recalc.Value;

    private readonly Lazy<Core.Game.PodRecalc?> _recalc;

    /// <summary>PROGRAM 1 / 2 ended the game (the program quits to DOS).</summary>
    public bool Quit => Vm.GameEnded;

    public PodGame(IGameContent content, IPodPlayer player, uint seed, PodHooks? hooks = null)
    {
        Content = content;
        _recalc = new(() =>
        {
            var recalc = PodProgram.RecalcFor(content);
            if (IsDqk && recalc is not null)
                WireDqkRecalc(recalc);
            return recalc;
        });
        Player = player;
        Hooks = hooks ?? new PodHooks();
        Rng = new TurboPascalRandom(seed);
        Memory = new EclMemory(profile: IsDqk ? EclProfiles.Dqk11 : EclProfiles.Pod110);
        Memory.PodCamp = Camp;
        Effects = new EffectHandlers(r => r == 0 ? (ushort)0 : Rng.Next(r)) { PodRolls = true, Dqk = IsDqk, Session = Memory };
        EffectUnit = Effects.UsePodEngine();
        EffectUnit.Party = () => Memory.Party?.Members ?? [];
        EffectUnit.ItemsOf = c => c.Items;
        Effects.CurrentCharacter = () => Memory.Party?.Current;
        Effects.PodRecalcs = Recalc; // lane R's recalculations for the handlers and the effect removal (s176 merge)
        Effects.PodRecalculate = (flag, c) => Recalc?.Abilities(c, (byte)flag); // PoD tpov_00e2:186e for the spell routines (s176 W3)
        Vm = new EclVm(Memory, new PodGameHost(this)) { Scripts = content, PodRecalcSource = () => Recalc };
        Vm.PodUnready = (m, it) => PodHostScreens.RobUnready(this, m, it); // ROB's unready tpov_00aa:1845 with its handler (s215 W4)
        Loop = new PodAreaLoop(Vm) { EffectExpired = (c, e) => ExpireEffect(c, e) };
        // The 3D move's step sound: the word DS:3DFE = effect 10 (ZOUNDS block 9) through root:5a00 (PoD tpov_0068:00ab,
        // docs/re/sound.md section 11.3).
        Loop.Stepped += k =>
        {
            if (k == PodStepKind.Moved3D)
                Hooks.Sound?.Invoke(false, StepEffect);
        };
        // The script switch tpov_0040:2960: DS:A9F7 := tpov_012a:06bc(x, y) on the map loaded (PoD).
        Vm.ScriptSwitchEventByte = _ => Map is { } map
            ? PodExplore.EventByte(map, Vm.CurrentScript, (sbyte)Memory.Position.X, (sbyte)Memory.Position.Y)
            : Memory.Position.EventByte;
    }

    /// <summary>An effect's end (<c>tpov_00e2:0104</c>): the hook when set, else the engine's removal with PoD's handler.</summary>
    public void ExpireEffect(EclCharacter who, byte[] effect)
    {
        if (Hooks.EffectExpired is { } h)
            h(who, effect);
        else
            Effects.RemoveEffect(who, effect[0], effect);
    }

    /// <summary>The clock <c>tpov_00b2:02e7</c>(unit, count) on the game (<see cref="PodClock.Advance"/>); true when a year carried.</summary>
    public bool AdvanceClock(int unit, int count) => PodClock.Advance(Memory, Camp, unit, count, ExpireEffect);

    // PoD tpov_006e:239d the save loader's steps after the bytes (LoadOriginal); PoD tpov_006e:2989 the writer (Save)
    /// <summary>A GEO block as PoD's loader reads it (size 0x402, planes from offset 2, the prefix ignored): the
    /// module's map, or null.</summary>
    public AreaMap? LoadMap(int id) => Content.LoadMap(0, id) ?? Content.LoadMap(1, id);

    /// <summary>PoD <c>tpov_012a:1150(id)</c>, Load3DMap: the map (<see cref="LoadMap"/>) into the area loop and the
    /// global area's byte +0xC5 := id (<see cref="PodMap3D"/>).</summary>
    public void Load3DMap(int id)
    {
        Loop.Map = LoadMap(id);
        if (IsDqk)
        {
            var dqk = Loop.Map;
            Memory.DqkMapSize = dqk is null ? (16, 16) : (dqk.Width, dqk.Height);
            Memory.DqkBackdropBits = dqk is null ? null : dqk.BackdropBits;
        }
        if (Loop.Map is not null)
            PodMap3D.MarkLoaded(Memory.PodGlobals, id);
    }

    /// <summary>
    /// The loader <c>tpov_006e:203e</c> / <c>:239d</c> (PoD) up to the area loop on <paramref name="files"/> (name →
    /// bytes: the <c>.PTY</c> and the members' <c>.SAV</c> / <c>.THG</c> / <c>.EFX</c>): the global area, position,
    /// modes and wall set; the members joined in order (the items 63 bytes each, the effects 9); in 3D with DS:A9F8 &gt; 0
    /// the map global byte 0x12 reloaded. Nothing runs (<see cref="Begin"/>).
    /// </summary>
    public void LoadOriginal(byte[] pty, Func<string, byte[]?> files, char? letter = null)
    {
        if (IsDqk)
        {
            LoadDqk(Dqk.DqkSave.Read(pty), letter is { } l ? files(Dqk.DqkVault.FileName(l)) : null, letter);
            return;
        }
        var sg = new PodSaveGame(pty);
        var m = Memory;
        sg.Globals.CopyTo(m.PodGlobals);
        m.ForgetWideHpBytes();
        var p = sg.Position;
        m.Position.X = p[0];
        m.Position.Y = p[1];
        m.Position.Facing = p[2];
        m.Position.WallAhead = p[3];
        m.Position.EventByte = p[4];
        m.PreviousGameMode = sg.PreviousMode;
        m.GameMode = sg.Mode;
        m.PodWallSet = (ushort)sg.WallSetBlock;
        var party = new EclParty();
        foreach (var f in sg.ReadMembers(files))
            party.Members.Add(PodMemberLoad.Member(f, Recalc, (sbyte)m.PodGlobals[0x1B])); // PoD tpov_006e:10ba per member
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1;
        m.Party = party;
        var load = sg.Load(letter ?? sg.PartyFileStems.FirstOrDefault()?.ElementAtOrDefault(6) ?? 'A');
        Slot = load.VaultSlot;
        VaultFile = files(PodVault.FileName(load.VaultSlot));
        if (load.ReloadsWallSet)
            Load3DMap(m.PodGlobals[0x12]); // PoD tpov_012a:1150
        Loaded = true;
        Loads++;
    }

    /// <summary>An engine save (<c>saves/x.json</c>) for <c>ecl-pod-1.10</c>: its original files rebuilt
    /// (<see cref="PodEngineSave.ToOriginalFiles"/>), then <see cref="LoadOriginal"/>.</summary>
    public void LoadEngineSave(EngineSaveDocument save)
    {
        if (IsDqk)
        {
            LoadDqkEngineSave(save);
            return;
        }
        // an extra slot's or an autosave's save names no slot: read as slot A's
        var files = PodEngineSave.ToOriginalFiles(save, save.Pod?.Slot is null ? 'A' : null);
        var pty = files[0].Bytes;
        byte[]? Read(string name) => files.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)).Bytes;
        LoadOriginal(pty, Read, PodSaveGame.SlotOfFile(files[0].Name));
        SavedHitPoints.Restore(save, Memory.Party?.Members); // HP above 255 (the files hold 255)
        Qol?.Restore(save);
    }

    /// <summary>Opens a save: an engine save (.json) or an original <c>SAVGAMx.PTY</c> (its members' files beside it).</summary>
    public void LoadSave(string path)
    {
        if (PorEngineSave.IsEngineSave(path))
        {
            LoadEngineSave(PorEngineSave.Read(path));
            return;
        }
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        byte[]? Read(string name) => Directory.EnumerateFiles(dir)
            .FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) is { } f ? File.ReadAllBytes(f) : null;
        LoadOriginal(File.ReadAllBytes(path), Read, IsDqk ? Path.GetFileNameWithoutExtension(path).LastOrDefault('A') : PodSaveGame.SlotOfFile(Path.GetFileName(path)));
        Qol?.Reset(); // an original save has no sections
    }

    /// <summary>The area loop's entry (<c>tpov_0040:2a30</c> steps 1–7): a load or a new game (script 16).</summary>
    public EclRunResult Begin()
    {
        var r = Loop.Begin(Loaded && !_jumped);
        Loaded = _jumped = false;
        return r;
    }

    private bool _jumped;

    /// <summary>
    /// The debugging jump (<c>--area N --at X,Y,F</c>), after a load that brought the party: <see cref="Begin"/> enters script
    /// <paramref name="script"/> as the program enters one, on this square. What the scripts before it would have set is not there.
    /// </summary>
    public void JumpTo(int script, int x, int y, int facing)
    {
        var g = Memory.PodGlobals;
        g[ScriptByte] = (byte)script;
        if (IsDqk && script == DqkOverlandScript)
        {
            // As her script 5 does with a place's square: it keeps the square on the whole map, which is two pictures, one
            // below the other.
            (g[DqkOverlandSquare], g[DqkOverlandSquare + 1]) = ((byte)x, (byte)y);
            (g[DqkOverlandPictureByte], y) = y >= DqkOverlandRows ? ((byte)241, y - DqkOverlandRows) : ((byte)240, y);
        }
        else
        {
            // A script that finds itself in the cell of the script before loads nothing: a save's map is in memory.
            void FromElsewhere()
            {
                Memory.ScriptInitialised -= FromElsewhere;
                Memory.PodGlobals[ScriptByte] = 0;
            }
            Memory.ScriptInitialised += FromElsewhere;
        }
        (g[PodExplore.OverlandXByte], g[PodExplore.OverlandYByte]) = ((byte)x, (byte)y);
        var p = Memory.Position;
        (p.X, p.Y, p.Facing) = ((byte)x, (byte)y, (byte)facing);
        Loaded = _jumped = true;
    }

    /// <summary>The global byte of the running script.</summary>
    private const int ScriptByte = 0x15;

    /// <summary>The Dark Queen's wilderness: its script, the cell $003E with its picture, the script's own cells $0111 and $0112 with
    /// the square, and the rows of one picture.</summary>
    private const int DqkOverlandScript = 5, DqkOverlandPictureByte = 0x3D, DqkOverlandSquare = 0x110, DqkOverlandRows = 15;

    /// <summary>
    /// The save writer <c>tpov_006e:2989</c> (PoD, <see cref="PodSaveGame.Build"/>) on this game as an engine save for
    /// slot <paramref name="letter"/>, the vault with it: write it with <see cref="ModuleJson.Write"/>. The player's
    /// sections (<see cref="Qol"/>) are the caller's to attach. Nothing of the game is changed or shared.
    /// </summary>
    public EngineSaveDocument Save(char letter)
    {
        if (IsDqk)
            return SaveDqk(letter);
        var m = Memory;
        var p = m.Position;
        byte[] pos = [p.X, p.Y, p.Facing, p.WallAhead, p.EventByte];
        var files = PodSaveGame.Build(m.PodGlobals.ToArray(), pos, m.PreviousGameMode, m.GameMode, (short)m.PodWallSet, 0,
            m.Party?.Members ?? [], letter);
        string vault = PodVault.FileName(letter);
        return SavedHitPoints.Attach(PodEngineSave.FromOriginal(files.Pty, n => n == vault ? VaultFile : files.Read(n),
            PorEngineSave.Identity(Content), letter, new SourceRef { Container = files.SaveName }), m.Party?.Members); // HP above 255
    }
}
