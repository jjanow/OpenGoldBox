using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>What the camp screens work on: the trade context (dialog, texts, party), Core's camp rules and state, the
/// game's memory, and the Client's save and quit.</summary>
public sealed class CampContext
{
    public required TradeContext Trade { get; init; }
    public required CampState State { get; init; }
    public required CampSpells Spells { get; init; }
    public required CampRest Rest { get; init; }
    public required EclMemory Memory { get; init; }
    public CampCast? Cast { get; init; }
    /// <summary>CoK's Memorize rules (tpov_009a: slots, the knight's count, the moons' bonus spells); null on the other games.</summary>
    public CokCampSpells? CokSpells { get; init; }
    /// <summary>The game's rules profile (<see cref="GoldBox.Data.Games.GameProfile.Rules"/>): CoK's "cok-1.2" gets MOONS
    /// (<see cref="CokMoonsShell"/>).</summary>
    public string? RulesProfile { get; init; }
    /// <summary>The 1992 features the module allows (step 18c): FIX and Alter's LEVEL are left out where it forbids them.</summary>
    public GoldBox.Data.Module.ModuleFeatures Features { get; init; } = GoldBox.Data.Module.ModuleFeatures.All;
    public ClientResources Resources { get; init; } = new();
    /// <summary>Writes save slot A..J; returns null when written, else what went wrong.</summary>
    public Func<char, string?>? Save { get; init; }
    /// <summary>The SAVES options (docs/saves-qol.md): with its page on, Save picks the slot there; null: the program's menu.</summary>
    public SaveBook? Saves { get; init; }
    /// <summary>Quit to DOS (closes the Client).</summary>
    public Action? Quit { get; init; }
    /// <summary>The icon editor 0x1D1AC on a character (Alter Icon), or null when the Client has none.</summary>
    public Action<EclCharacter>? EditIcon { get; init; }
    /// <summary>The camp's effect engine (the rest's effect timeout and healing, Cast), whose handler messages the camp
    /// shows (<see cref="OutsideEffectMessages"/>); null in tests that need none.</summary>
    public EffectHandlers? Effects { get; init; }
    /// <summary>The sound cues (CreatureDowned's body cue outside a fight), or null for none.</summary>
    public Action<GoldBox.Core.Sound.SoundCue>? Cue { get; init; }
    /// <summary>
    /// START 0x3379 for the interface state when Cast runs outside the camp (the command line's C, DS:49F3 = 3 or 4):
    /// its redraws (0x17D96, the target pick's 0x27AFA) draw the exploring screen, not the camp's. Null in the camp.
    /// </summary>
    public Action? InterfaceRedraw { get; init; }

    /// <summary>
    /// Curse's Cast <c>tpov_009d:04d5</c> (s116): its own steps where PoR's 0x17CD2 differs. The shared menu cell
    /// DS:72AE := 1 on entry (the command line comes back with its first word lit when no list was drawn); over the
    /// spell list the cast clears (1, 17)–(38, 22) through <c>root:17fd</c> with no frame (PoR draws the box's frame,
    /// 03F1:0000); the no-spells message (<c>tpov_00ed:1788</c>, mode 1) leaves row 24 as it was. False: PoR's.
    /// </summary>
    public bool CotabCast { get; init; }

    /// <summary>Curse: Alter's Pics runs Curse's menu <c>tpov_009d:1d38</c> on the pictures / animation bytes DS:4FD7 /
    /// 4FD8 (<see cref="EclMemory.CotabPicturesOn"/>, <see cref="CampScreens.CotabPictures"/>); false: PoR's.</summary>
    public bool CotabPics { get; init; }

    /// <summary>SotSB's camp (<c>tpov_00e1</c>, docs/re/sotsb-town.md section 2): its lines with no prompts, Fix, the save count,
    /// Alter's Level and the refusals of the screens not read (<see cref="Refuse"/>). False: PoR's or Curse's.</summary>
    public bool Sotsb { get; init; }

    /// <summary>The member keys are Up / Down (SotSB's pick <c>tpov_0100:39ae</c>, CoK's <c>tpov_00a8:3334</c>), and
    /// Order's Place moves on them too (SotSB <c>tpov_00e1:1ad8</c>, CoK <c>tpov_009a:1fc1</c>).</summary>
    public bool ArrowMembers => Sotsb || Trade.CokItemRules;

    /// <summary>A refused SotSB sub-screen (<see cref="ClientPlayer.Refused"/>); null outside SotSB.</summary>
    public Action<string>? Refuse { get; init; }

    /// <summary>SotSB's camp S before the writer (<c>tpov_00e1:30df</c>: the save word $4C3C + 1); null elsewhere.</summary>
    public Action? SaveCount { get; init; }

    /// <summary>
    /// The camp's LOAD (the 1992 games', DQK; <see cref="ShellCamp"/>): picks a save and hands the game over; true when
    /// the camp ends with it: the save list, then the running game ends and the screen loads the save
    /// (<see cref="HallLoadException"/>, as the training hall's Load). Null: no LOAD.
    /// </summary>
    public Func<CampContext, bool>? Load { get; init; }

    /// <summary>A save written in this camp (the Amiga's saved flag A4 −0x2d93, <c>h0:27e30</c> sets it; the shell's LOAD
    /// asks first while it is clear); clear at the camp's entry.</summary>
    public bool Saved { get; set; }

    /// <summary>Curse's Cast sets the shared menu cell to the first entry (DS:72AE := 1); null when nothing keeps it.</summary>
    public Action? MenuCellFirst { get; init; }

    /// <summary>The shared menu highlight (DS:6B2B / Curse's DS:72AE), or null when the host has none (tests): Curse's
    /// camp sets it to the first entry before View, Magic, Rest and Alter.</summary>
    public MenuHighlight? Highlight { get; init; }

    /// <summary>Clears row 24 when the camp ends; null in tests.</summary>
    public Action? RowCleared { get; init; }
    /// <summary>Called with the entry Magic (0x18C22) is about to run ("cast", "memorize", "scribe", "display", "rest"),
    /// for the dispatch check against the program (CampMenuProgramTests); null in play.</summary>
    public Action<string>? MagicEntry { get; set; }

    /// <summary>The camp-care options (FIX, spell sets, rest re-memorising; docs/qol-plan.md lane A); all off = PoR.</summary>
    public CampCareOptions Care { get; init; } = new();

    /// <summary>The camp's FIX rule for PoR and Curse (Curse's, <see cref="GoldBox.Core.Game.CampFix"/>); SotSB's is
    /// <see cref="SotsbRandom"/>'s (<see cref="CampCare.FixRulesOf"/>); null without one.</summary>
    public GoldBox.Core.Game.CampFix? Fix { get; init; }

    /// <summary>Gateway's FIX (<c>tpov_00ac:28fd</c>); null: another game.</summary>
    public GoldBox.Core.Game.GtsfCampFix? GtsfFix { get; init; }

    /// <summary>The game's Random(n) for SotSB's camp Fix (<see cref="GoldBox.Core.Game.SotsbCampFix"/>); null: no Fix.</summary>
    public Func<int, int>? SotsbRandom { get; init; }

    /// <summary>The game's Random(n) for Death Knights' FIX (<see cref="GoldBox.Core.Game.DkkCampFix"/>); null: another game.</summary>
    public Func<ushort, ushort>? DkkRandom { get; init; }

    /// <summary>The handler messages outside a fight on the camp's text window; <paramref name="resting"/> is DS:6DDA.
    /// Each holds <see cref="ShellTiming.Message"/>.</summary>
    public OutsideEffectMessages OutsideMessages(bool resting) =>
        new(Dialog.Text, Dialog.Ask, () => Memory.GameSpeed, Resources.CombatTexts, () => resting, Cue, BoxBeforeMessage,
            Trade.HoldRosterName, Trade.RosterDrawn);

    /// <summary>The box before a message: START 0x16EC's frame; SotSB's line routine <c>tpov_0151:173f</c> outside a
    /// fight blanks (1, 17)–(38, 22) and draws no frame, so a spell list stays under it (DOSBox-X s158: Read Magic from a
    /// scroll), and holds <c>root:5ff7</c> (Curse's).</summary>
    internal void BoxBeforeMessage()
    {
        if (!Sotsb)
            Trade.FrameTextBox(true);
        else if (LastPage is { } page)
            Trade.ShowPageCleared(page);
    }

    public Dialog Dialog => Trade.Dialog;
    public GameText Text => Trade.Text;
    public EclParty Party => Trade.Party;

    /// <summary>The spell list page last asked (null when the last list was empty).</summary>
    internal ListRequest? LastPage { get; set; }

    /// <summary>[Test seam] The camp Cast menu's sub-routines as the oracle traps them (0x17CD2): the check 0x17B9D
    /// (true: allowed), the spell page 0x239D6 (the spell, 0 for none, and whether the list had any) and the cast
    /// 0x27C38 (the member and the spell). Null: the Client's own.</summary>
    internal Func<bool>? CastCheck { get; init; }

    /// <inheritdoc cref="CastCheck"/>
    internal Func<(int Spell, bool NotEmpty)>? CastPage { get; init; }

    /// <inheritdoc cref="CastCheck"/>
    internal Action<EclCharacter, int>? CastSpell { get; init; }
}

/// <summary>Where a spell list was left: the highlighted row and the window's top (the caller's position word, DS:6B29).</summary>
public sealed class ListPlace
{
    public int Row { get; set; }
    public int Top { get; set; }
}

/// <summary>The spell list 0x239D6 → 0x270A2 → the list routine 0x2D669 (P, s30; combat-menu.md "Spell lists' Next / Prev").</summary>
public static class SpellLists
{
    /// <summary>The window's first row (0x270A2 passes y0 = 5).</summary>
    public const int FirstRow = 5;

    /// <summary>
    /// The window: rows 5–22 (y1 = 0x16), Memorize's rows 5–15 (y1 = 0x0F, 0x2713C); the Next / Prev words before the
    /// Exit (or, in Learn, which has no Exit, after its word). The list routine's own words (GAME.OVR 0x2D657 / 0x2D65D)
    /// read the same as the aim menu's first two, which the Client already has from the program (<see cref="CombatMsg.AimNextPrevManual"/>).
    /// </summary>
    public static ListPaging Paging(CombatText text, bool memorize, int wordsAt)
    {
        var w = text.Words(CombatMsg.AimNextPrevManual);
        return new ListPaging(w.ElementAtOrDefault(0) ?? "NEXT", w.ElementAtOrDefault(1) ?? "PREV", memorize ? 11 : 18, wordsAt);
    }

    /// <summary>
    /// The list's screen for <paramref name="who"/> (<see cref="SpellPageLayout"/>): the name in its colour (START
    /// 0x23B6), "Spells " + <paramref name="list"/>'s words (0x239CE + 0x23973–0x239BF) as the title, the choose-spell
    /// prompt (0x27053) when <paramref name="prompt"/> (actions 1–4), Memorize's slot lines in <paramref name="box"/>.
    /// </summary>
    public static SpellPageLayout Layout(EclCharacter who, GameText text, Msg list, bool prompt, IReadOnlyList<WindowLine>? box = null) =>
        new(who.Name.ToUpperInvariant(), CombatChooser.NameColour(who), (text[Msg.SpellsWord] + text[list]).ToUpperInvariant())
        {
            Prompt = prompt ? text[Msg.ChooseSpell].TrimEnd().ToUpperInvariant() + " " : null,
            Box = box,
        };

    /// <summary>
    /// 0x239D6's rows for <paramref name="who"/>: list <paramref name="kind"/> (or a scroll's spells, kind 2, when
    /// <paramref name="scroll"/> is given; SotSB <c>tpov_0113:0b3e</c> mode 7 for a bundle, 2 for another scroll), and the
    /// list's words (in memory, in the spell book, ...).
    /// </summary>
    public static (List<CampSpellRow> Rows, Msg Suffix) Rows(ClientResources res, CampSpells spells, EclCharacter who,
        CampSpells.ListKind kind, byte[]? scroll = null)
    {
        var list = scroll is not null
            ? spells.SotsbCastable is not null
                ? spells.SotsbScrollList(who, SotsbItemHandler.ScrollListKind(scroll), scroll, res.ItemSlot, inFight: false)
                : spells.Cok
                    ? CokSpellLists.Scrolls(2, who, spells.Table, scroll, res.ItemSlot)
                    : CampSpells.ScrollList(spells.Table, who, scroll, res.ItemSlot(scroll), spells.CotabCastable is not null, spells.Gtsf)
            : spells.List(who, kind, it => res.ItemSlot(it));
        Msg suffix = scroll is not null
            ? spells.SotsbCastable is not null && SotsbItemHandler.ScrollListKind(scroll) == 7 ? Msg.SotsbInBundle : Msg.OnScroll
            : kind switch
        {
            CampSpells.ListKind.InMemory => Msg.InMemory,
            CampSpells.ListKind.SpellBook => Msg.InSpellBook,
            CampSpells.ListKind.OnScrolls => Msg.OnScrolls,
            CampSpells.ListKind.ToMemorise => Msg.ToBeMemorised,
            _ => Msg.ToBeScribed,
        };
        return (list, suffix);
    }

    /// <summary>
    /// The camp's spell list on the shell's list page (<see cref="ShellMagic"/>'s spell list, backlog step 18b merge step
    /// 9, as PoD's lists): the title "NAME Spells " + the list's words, the level headings, the action's word
    /// (<paramref name="action"/>: Cast, Memorize, Scribe; null only looks), the notes under the list (Memorize's slots
    /// left), opening on <paramref name="place"/>'s row and keeping it. Returns the spell picked (0: none) and whether the
    /// list had rows.
    /// </summary>
    public static (int Spell, bool NotEmpty) Choose(IShellUi ui, GameText text, ClientResources res, CampSpells spells,
        EclCharacter who, CampSpells.ListKind kind, Msg? action, ListPlace? place = null, IReadOnlyList<string>? notes = null,
        byte[]? scroll = null)
    {
        var (list, suffix) = Rows(res, spells, who, kind, scroll);
        if (list.Count == 0)
            return (0, false);
        var act = action switch
        {
            Msg.CastAction => ShellMagic.ListAction.Cast,
            Msg.MemoriseAction => ShellMagic.ListAction.Memorize,
            Msg.ScribeAction => ShellMagic.ListAction.Scribe,
            _ => ShellMagic.ListAction.Show,
        };
        int row = place?.Row ?? 0;
        var picked = ShellMagic.ChooseSpell(ui, list, id => SpellName(res, id), act,
            who.NameInText.ToUpperInvariant() + " " + (text[Msg.SpellsWord] + text[suffix]).Trim(),
            l => (res.LevelName(l) ?? $"LEVEL {l.ToString(CultureInfo.InvariantCulture)}").ToUpperInvariant(), ref row, notes);
        if (place is not null)
            place.Row = row;
        return (picked is int i ? list[i].Spell : 0, true);
    }

    /// <summary>A spell's name as the lists show it (the program's, else a placeholder).</summary>
    public static string SpellName(ClientResources res, int spell) =>
        (res.SpellName(spell) ?? $"SPELL {spell.ToString(CultureInfo.InvariantCulture)}").ToUpperInvariant();

    /// <summary>
    /// View's Spells (0x21D05: 0x239D6 kind 0, action 0, the position word −1) for the current member: the memorised
    /// list with only Exit (and Next / Prev); nothing changes. Every caller of 0x21AED runs the same call (the camp,
    /// shop, temple, loot menu, command line and the party menu, 0x19D23).
    /// </summary>
    public static void ShowMemorised(Dialog dialog, GameText text, ClientResources res, CampSpells spells, EclCharacter? who)
    {
        if (who is not null)
            Choose(dialog, text, res, spells, who, CampSpells.ListKind.InMemory, null);
    }

    /// <summary>
    /// Memorize's slot lines (0x17DD5, read s33; D s33): per class (cleric, magic-user) and level 1–3 the free slots
    /// (0x17A8D, a byte) through Str, at most two characters, blank where the slot byte is 0; a class with any slot byte
    /// counts. With one, START 0x16EC(member, "can memorize:", 10, 0) in the camp's text box: the box's frame drawn
    /// again, rows 17–22 cleared, the name on row 18, the words from row 19 (green); then each counting class on its own
    /// row from 20 (CS:057E / CS:0591 at column 1, green) with its numbers at columns 20, 23, 26.
    /// </summary>
    public static IReadOnlyList<WindowLine> SlotBox(EclCharacter who, GameText text, Func<int, int, int> slotsLeft)
    {
        var lines = new List<WindowLine>
        {
            new(1, 18, who.Name.ToUpperInvariant(), CombatChooser.NameColour(who)),
            new(1, 19, text[Msg.CanMemorise].Trim().ToUpperInvariant()) { Glyphs = true }, // printed (Amiga hunk 13 +0x4A70 → the text routine)
        };
        int row = 20;
        bool cotab = CampSpells.CotabSlots(who); // Curse tpov_009d:05d4: cleric, druid, magic-user rows, levels 1–5
        int levels = cotab ? 5 : 3;
        for (int cls = 0; cls <= (cotab ? 2 : 1); cls++)
        {
            if (!Enumerable.Range(1, levels).Any(l => CampSpells.SlotsFor(who, cls, l) != 0))
                continue;
            lines.Add(new(1, row, text[ClassHeading(cotab, cls)].TrimEnd().ToUpperInvariant().PadLeft(18)));
            for (int l = 1; l <= levels; l++)
            {
                if (CampSpells.SlotsFor(who, cls, l) == 0)
                    continue;
                // PoR prints 0x17A8D's byte; Curse passes :028e's word to tpov_00ed:10cc, which formats its low byte
                // unsigned (s116, under unicorn: a count of −1 shows "25", the first two characters of "255")
                string n = ((byte)slotsLeft(l, cls)).ToString(CultureInfo.InvariantCulture);
                lines.Add(new(20 + 3 * (l - 1), row, n.Length > 2 ? n[..2] : n));
            }
            row++;
        }
        return lines;
    }

    /// <summary>
    /// CoK's slot box (<c>tpov_009a:0b24</c>, on <see cref="CokCampSpells"/>): the name on row 18, no "can memorize" words,
    /// and the class rows from row 18 too, so the first heading (18 columns) covers the name: cleric, druid, the special spells'
    /// count (class 2, one number), magic-user, then the moons' bonus when there is one. A class row holds the slots left
    /// at levels 1–5 (1–8 in Death Knights), three columns apart from column 20, blank where the slot byte is 0.
    /// </summary>
    public static IReadOnlyList<WindowLine> CokSlotBox(EclCharacter who, GameText text, CokCampSpells cok, EclMemory memory)
    {
        var lines = new List<WindowLine> { new(1, 18, who.Name.ToUpperInvariant(), CombatChooser.NameColour(who)) };
        int row = 18;
        string Number(int n) => n.ToString(CultureInfo.InvariantCulture) is var s && s.Length > 2 ? s[..2] : s;
        void Heading(Msg key) => lines.Add(new(1, row, text[key].TrimEnd().ToUpperInvariant().PadLeft(18)));
        for (int cls = 0; cls <= CokCampSpells.MageClass; cls++)
        {
            if (cls == CokCampSpells.SpecialClass)
            {
                if ((sbyte)who[CokCampSpells.ClericLevel] <= 0 || who[CokCampSpells.Deity] == 6)
                    continue;
                Heading(Msg.CokSpecialSpells);
                lines.Add(new(20, row++, Number(cok.SlotsLeft(who, cls, 1, out _) ?? 0)));
                continue;
            }
            if (!Enumerable.Range(1, CokCampSpells.Levels(who)).Any(l => CokCampSpells.SlotByte(who, cls, l) != 0))
                continue;
            Heading(cls switch { 0 => Msg.ClericSpells, 1 => Msg.DruidSpells, _ => Msg.MageSpells });
            for (int l = 1; l <= CokCampSpells.Levels(who); l++)
                if (CokCampSpells.SlotByte(who, cls, l) != 0)
                    lines.Add(new(20 + 3 * (l - 1), row, Number(cok.SlotsLeft(who, cls, l, out _) ?? 0)));
            row++;
        }
        if (cok.MoonBonus(who, memory) is not 0 and var bonus)
        {
            Heading(Msg.CokBonusSpells);
            lines.Add(new(20, row, Number(bonus)));
        }
        return lines;
    }

    /// <summary>The slot row's heading: PoR cleric / magic-user; Curse cleric / druid / magic-user (CS:059B, :05AE, :05C1).</summary>
    public static Msg ClassHeading(bool cotab, int cls) =>
        cls == 0 ? Msg.ClericSpells : cotab && cls == 1 ? Msg.DruidSpells : Msg.MageSpells;
}

/// <summary>
/// The camp (GAME.OVR 0x196A0) and its menus as the program runs them (docs/re/camp.md): Save 0x1FD3E, View, Magic
/// 0x18C22 (Cast 0x17CD2, Memorize 0x1813B, Scribe 0x1838C, Display 0x187ED, Rest 0x17FAB), Rest 0x17FAB → 0x24A66,
/// Alter 0x1948A (Order 0x18FB1, Drop 0x19116, Speed 0x192C8, Icon 0x1D1AC, Pics). The rules are Core's (<see cref="CampRest"/>,
/// <see cref="CampSpells"/>, <see cref="CampParty"/>, <see cref="CampCast"/>); texts are the program's
/// (<see cref="GameText"/>). The screen layout is the explore frame's (text window, bottom-line menus, full-screen
/// lists); DOSBox-X s173 (camp.md "Camp screens and messages"): every frame of a walk through Alter, Speed, Pics, Drop,
/// Magic, Display and Save equals the program's but for the campfire picture's animation phase.
/// </summary>
public static class CampScreens
{
    /// <summary>The target pick's answer to Escape (<see cref="PickTarget"/>; the program's menu answers 0).</summary>
    internal const int Escaped = MemberPick.Escaped;

    // ---- Menu lines ----------------------------------------------------------------------------------------------

    /// <summary>
    /// A menu line as the program's menu routine (0x2CC8C) reads it: every capital letter or digit starts an item and
    /// is its hotkey; words with none belong to the item before. Items upper case.
    /// </summary>
    /// <summary>
    /// Each item's column in <paramref name="line"/> as <see cref="ParseMenu"/> splits it (the menu routine draws the line
    /// with its own spaces), or null when every item is one space after the one before.
    /// </summary>
    public static IReadOnlyList<int>? MenuColumns(string line)
    {
        var cols = new List<int>();
        bool spaced = false;
        int at = 0, end = -1;
        foreach (var w in line.Split(' '))
        {
            if (w.Length > 0)
            {
                bool starts = w.IndexOfAny("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".ToCharArray()) >= 0 || cols.Count == 0;
                if (starts)
                {
                    if (cols.Count > 0 && at - end > 1)
                        spaced = true;
                    cols.Add(at);
                }
                end = at + w.Length;
            }
            at += w.Length + 1;
        }
        return spaced ? cols : null;
    }

    public static (List<string> Items, string Hotkeys) ParseMenu(string line)
    {
        var items = new List<string>();
        var keys = new System.Text.StringBuilder();
        foreach (var w in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int k = w.IndexOfAny("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".ToCharArray());
            if (k < 0 && items.Count > 0)
                items[^1] += " " + w.ToUpperInvariant();
            else
            {
                items.Add(w.ToUpperInvariant());
                keys.Append(k < 0 ? char.ToUpperInvariant(w[0]) : w[k]);
            }
        }
        return (items, keys.ToString());
    }

    /// <summary>A bottom-line menu from a program line; the answer is the hotkey of the chosen item, '\0' on cancel.</summary>
    internal static char Menu(CampContext c, string line, string? prompt, bool partySelect = true,
        int? up = null, int? down = null, Action? selectMember = null, IReadOnlyList<int>? columns = null, int selected = 0)
    {
        var (items, keys) = ParseMenu(line);
        while (true)
        {
            int i = c.Dialog.Ask(new ChoiceRequest(null, items, false, items.Count - 1)
            {
                MenuPrompt = prompt?.TrimEnd(),
                PartySelect = partySelect,
                ExtendedKeysPickFirst = partySelect && selectMember is null, // camp, Magic, Alter (user s50)
                Hotkeys = keys,
                UpAnswer = up,
                DownAnswer = down,
                Animates = true, // the camp unit's menus pass 1 (0x18C73, 0x194D0, 0x19750, …)
                Columns = columns,
                Selected = selected,
                // SotSB's camp menus (the camp tpov_00e1:30df, Alter :2054, :1757) pass every extended key to its member
                // pick tpov_0100:39ae: Up / Down the previous / next member, any other the head.
            }.SotsbMembers(c.ArrowMembers && partySelect && selectMember is null && up is null && down is null)) is int a ? a : items.Count - 1;
            if (i is ChoiceRequest.PreviousMember or ChoiceRequest.NextMember or ChoiceRequest.FirstMember || i <= TradeContext.MemberPick)
            {
                if (selectMember is null)
                    c.Trade.SelectMember(i);
                else
                    selectMember();
                // the extended key answered: the caller's loop asks again (0x23819, then the party list redrawn)
                return i == ChoiceRequest.PreviousMember ? '<' : i == ChoiceRequest.NextMember ? '>' : '=';
            }
            if (i >= 0 && i < items.Count)
                return keys[i];
            return '\0';
        }
    }

    /// <summary>A character's message (the program's PrintCreatureMessage): name and text in the text window, a key when asked.</summary>
    /// <summary>
    /// The camp's member messages are START 0x16EC(member, text, 10, pause) (the refusals 0x17CAC, Order 0x19095, Drop
    /// 0x19195 / 0x191E7 / 0x1920B, the scroll and memorise ones): the same layout as <see cref="EffectMessage"/> (name on
    /// row 18, the text typed from row 19), and the pause flag is PauseOnly, the game-speed delay, not a key (D s39: Drop's
    /// relief message cleared 0.9 s after it was typed at speed 4).
    /// </summary>
    private static void Say(CampContext c, EclCharacter who, string text, bool pause = true, bool keepRow24 = false) =>
        PanelMessage(c, who, text.ToUpperInvariant(), pause, keepRow24);

    /// <summary>Gateway's camp (<c>tpov_00ac:2b28</c>) tells in place of the camp line that the mission is done ($4D02), or
    /// which of the ring ($4C21) and the four statuettes ($4C27) the party holds. False: neither, or another game.</summary>
    internal static bool GtsfMissionItems(TextWindow window, GameText text, EclMemory memory)
    {
        if (!GoldBox.Core.Ecl.Profiles.EclProfiles.IsGtsf(memory.Profile))
            return false;
        int Cell(int cell) => memory.Cells4900[cell - 0x4B00];
        if (Cell(0x4D02) != 0)
        {
            window.Put(17, 1, text[Msg.GtsfMissionDone], 10);
            return true;
        }
        int ring = Cell(0x4C21), statuettes = Cell(0x4C27);
        if (ring == 0 && statuettes == 0)
            return false;
        window.Put(17, 1, text[Msg.GtsfMissionItems], 10);
        if (ring != 0)
            window.Put(18, 11, text[Msg.GtsfRing], 15);
        Msg[] names = [Msg.GtsfStatuetteEast, Msg.GtsfStatuetteWest, Msg.GtsfStatuetteNorth, Msg.GtsfStatuetteSouth];
        for (int i = 0; i < names.Length; i++)
            if ((statuettes >> i & 1) != 0)
                window.Put(19 + i, 11, text[names[i]], 15);
        return true;
    }

    // ---- Camp (0x196A0) ------------------------------------------------------------------------------------------

    /// <summary>
    /// The camp: the entry of 0x196A0 (DS:6DD8 and the rest time cleared, the camp message in the text window, the party's
    /// scroll marks reset), then the shell's camp (<see cref="ShellCamp"/>, backlog step 18b merge step 6: SAVE LOAD VIEW
    /// MAGIC REST ALTER FIX EXIT, the member keys) with this game's rules (<see cref="CampRulesOf"/>). On the way out the
    /// pending activities and the remembered target (DS:6DB5) are cleared. Returns whether a rest was interrupted.
    /// </summary>
    public static bool Camp(CampContext c)
    {
        c.State.HealTicks = 0;
        Array.Clear(c.State.RestTime);
        c.State.Camping = true;
        c.Saved = false;
        c.Dialog.Text.Clear();
        c.Trade.FrameTextBox(false); // START 0x27D9 on entry (0x196C7)
        c.Trade.RosterDrawn(); // its case 2 draws the party list (00BA:286A; D s39: a held name shows cyan again)
        if (!GtsfMissionItems(c.Dialog.Text, c.Text, c.Memory))
            c.Dialog.Text.Put(18, 1, c.Text[Msg.MakesCamp], 10);   // column 1, row 18 (0x196A0)
        CampCare.ResetParty(c); // PoD tpov_006b:0221 on every game (scrolls only; the rest re-memorises)
        bool interrupted = false;
        try
        {
            interrupted = ShellCamp.Run(c.Dialog, CampRulesOf(c));
            return interrupted;
        }
        finally
        {
            // An interrupted rest: the area's encamp path redraws the screen (0x3B3B, START 0x27D9 with the area's state),
            // the party list with it; a plain Exit redraws only the view (0x3B48), so a held name stays (D s39).
            if (interrupted)
                c.Trade.RosterDrawn();
            CampCare.ResetParty(c);
            if (c.Cast is { } cast)
                cast.Remembered = null;
            c.State.Camping = false;
            c.Dialog.Text.Clear();
            c.Trade.FrameTextBox(false);
            c.RowCleared?.Invoke(); // the camp's line goes, so a script's text is not typed over it
        }
    }

    /// <summary>
    /// The camp's commands on the Client (PoR, Curse, SotSB): Save (SotSB counts its saves, $4C3C + 1) then the quit
    /// question; LOAD (<see cref="CampContext.Load"/>); View (SotSB's way out clears the text window, DOSBox-X s156);
    /// the shell's Magic, Rest, Alter and FIX on the game's rules.
    /// </summary>
    public static CampRules CampRulesOf(CampContext c) => new()
    {
        Save = () =>
        {
            c.SaveCount?.Invoke();
            if (Save(c))
                c.Saved = true;
            if (c.Dialog.YesNo(c.Text[Msg.QuitToDos], 14)) // 0x19791: prompt colour 14
                c.Quit?.Invoke();
        },
        Load = c.Load is { } load ? () => load(c) : null,
        Saved = () => c.Saved,
        View = () =>
        {
            CharacterView.Run(c.Trade, Venue.Camp);
            if (c.Sotsb)
                c.Dialog.Text.Clear(); // tpov_0151:3031's layout root:1c69 clears (1, 1)–(38, 22)
        },
        Magic = () => Magic(c),
        Rest = () => Rest(c),
        Alter = () => Alter(c),
        Fix = c.Features.CampFix && CampCare.FixOffered(c) ? () => CampCare.Fix(c) : null, // features.campFix (step 18c)
        RestOffered = () => CampRest.RestOffered(c.Memory), // the 1992 rule on the game's cells (step 18e)
        MemberKey = i => c.Trade.SelectMember(i),
    };

    /// <summary>The camp's LOAD on PoR, Curse and SotSB DOS: the save list (the shell's load page); a pick ends the running
    /// game, and the screen loads it (<see cref="HallLoadException"/>). False when nothing was picked.</summary>
    public static bool LoadFromCamp(CampContext c)
    {
        if (c.Saves is not { } book || SavePages.PickLoad(book, c.Dialog.Ask) is not { } slot)
            return false;
        throw new HallLoadException(slot);
    }

    // ---- Save (0x1FD3E) --------------------------------------------------------------------------------------------

    /// <summary>The slot menu A..J (Escape gives up); then the save is written (0x1FD3E). True when it was written
    /// (DS:557D := 1 at 0x2028F).</summary>
    public static bool Save(CampContext c)
    {
        char slot;
        if (c.Saves is { } book)
        {
            // QoL save list page (docs/saves-qol.md), in place of the program's slot menu
            if (SavePages.PickSave(book, c.Dialog.Ask) is not { } picked)
                return false;
            slot = picked;
        }
        else
        {
            var (items, keys) = ParseMenu(c.Text.Original(Msg.SaveSlots));
            int i = c.Dialog.Ask(new ChoiceRequest(null, items, false, -1)
            {
                MenuPrompt = c.Text[Msg.SaveWhich].TrimEnd(),
                Hotkeys = keys,
                Animates = c.State.Camping, // 0x1FD7B: DS:49F3 = 2
            }) is int a ? a : -1;
            if (i < 0 || i >= items.Count || keys[i] is < 'A' or > 'J')
                return false;
            slot = keys[i];
        }
        bool keepsText = c.Trade.Cotab || c.Sotsb; // SotSB's writer tpov_00f8:2fab: as Curse's (display; not compared on a frame)
        if (!keepsText)
            c.Dialog.Show(c.Text[Msg.Saving]);
        bool written = true;
        if (c.Save?.Invoke(slot) is { } problem)
        {
            c.Dialog.Say(problem.ToUpperInvariant(), colour: 14);
            written = false;
        }
        else if (keepsText)
            return true;
        c.Dialog.Text.Clear();
        return written;
    }

    // ---- Rest (0x17FAB, 0x24A66) -----------------------------------------------------------------------------------

    /// <summary>The camp's (and Magic's) Rest: <see cref="CampRest.RestForPreparation"/> with the screens below.</summary>
    public static bool Rest(CampContext c)
    {
        // The rest's effect timeout (handlers 22, 57, … through 0x2AF10) and healing (0x2C647 → handler 0x4E → 0x2C753)
        // show their handler messages while the loop runs: DS:6DDA = 1, so START 0x16EC uses rows 18–22 (s30).
        var shown = c.OutsideMessages(resting: true);
        void OnEffect(EclCharacter t, EffectEvent e) => shown.Show(t, e, c.Effects);
        if (c.Effects is { } fx)
            fx.Event += OnEffect;
        c.Trade.HoldPositionLine(true);
        try
        {
            bool interrupted = c.Rest.RestForPreparation(new RestUi(c));
            c.Dialog.Text.Clear();
            return interrupted;
        }
        finally
        {
            c.Trade.HoldPositionLine(false); // 0x1804A: the position line drawn again after the rest
            if (c.Effects is { } fx2)
                fx2.Event -= OnEffect;
        }
    }

    /// <summary>The rest loop's screens: the rest-time line and menu, the key poll, the messages.</summary>
    public sealed class RestUi(CampContext c) : ICampRestUi
    {
        /// <summary>How long a key poll waits: none, one Client update (the program checks the keyboard at every tick,
        /// 0x24B1D, so a key stops the rest at the next tick, not up to four later).</summary>
        public static readonly TimeSpan Poll = TimeSpan.Zero;

        /// <summary>0x243BC: the label at column 1, row 17, then days, hours and minutes, the highlighted one white.</summary>
        public void Draw(int highlight)
        {
            var t = c.Dialog.Text;
            t.ClearRow(17);
            var r = c.State.RestTime;
            // The Amiga draws the label's bytes as they are (hunk 1 +0x2F54: the same "Rest Time:" as DOS, pen 28).
            t.Put(17, 1, c.Text[Msg.RestTime], 10);
            int x = 11;
            for (int i = CampTime.Days; i >= CampTime.Hours; i--)
            {
                t.Put(17, x + 1, Two(r[i]), (byte)(highlight == i ? 15 : 10));
                t.Put(17, x + 3, ":", 10);
                x += 3;
            }
            t.Put(17, x + 1, Two(10 * r[CampTime.TenMinutes] + r[CampTime.Minutes]), (byte)(highlight == CampTime.TenMinutes ? 15 : 10));
        }

        /// <summary>0x24331 (<see cref="CampTime.TwoDigits"/>) on the value's low byte, as the program pushes it: days and
        /// hours from their words, minutes = 10 × ten-minutes + minutes (DS:6DC6, DS:6DC4).</summary>
        private static string Two(int v) => CampTime.TwoDigits((byte)v);

        /// <summary>
        /// The rest-time menu's words and hotkeys, in the order every game's line has them (<see cref="ShellRest.Roles"/>).
        /// DOS (0x244A5, "Rest   daYs Hours Mins Inc Dec   Exit"): each word hot on its capital (Y days, I inc, D dec).
        /// Curse's line (CS:070A "Rest Days Hours Mins Add Subtract Exit") the same way.
        /// </summary>
        public static (List<string> Items, string Keys) RestMenu(string line) => ParseMenu(line);

        /// <summary>The shell's rest-time menu (<see cref="ShellRest"/>) on the game's words, the rest-time line
        /// (<see cref="Draw"/>) in the text window.</summary>
        public bool ChooseRestTime(RestTimeMenu menu)
        {
            c.Dialog.Text.Clear();
            var (items, keys) = RestMenu(c.Text.Original(Msg.RestMenu));
            return ShellRest.ChooseRestTime(c.Dialog, menu, Draw, items, keys);
        }

        private bool _lineDrawn;

        public bool StopAsked()
        {
            // The program checks the keyboard every tick (0x24B1D, START keypressed) and has no wait in the loop
            // (PoR 0x24A66, Curse tpov_00b6:0cef): at DOSBox-X's 3000 cycles a tick is 3 ms on both, so every rest-time
            // line (each 5th tick) falls on a screen refresh of its own (Curse s122: a day's 57 lines in 0.86 s; PoR
            // s125: nine lines 13–25 ms apart, 48 ticks in 0.16 s, before an encounter ended the rest). So the rest
            // takes a Client frame only for a tick that follows a drawn line (user, s123, for Curse; PoR brought to
            // it s125; was a frame a tick, 4.8 s a day); a key pressed meanwhile is answered there, at most four
            // ticks late (12 ms of the program's time). A whole day, s127: 288 ticks in 0.72 s in DOSBox-X (44 of the
            // 57 lines reach the screen), 57 frames here. The Amiga's loop (hunk 1 +0x34BA, read s127) has no wait
            // either: no Delay, no WaitTOF, the key check a GetMsg, the line plain Move / SetAPen / Text calls; its
            // pace is the machine's, so it takes the same frame a line (was a frame a tick).
            if (!_lineDrawn)
                return false;
            _lineDrawn = false;
            if (c.Dialog.Ask(new DelayRequest(Poll) { ReportInput = true }) is not true)
                return false;
            Draw(0);
            return c.Dialog.YesNo(c.Text[Msg.StopResting]);
        }

        public void ShowRestTime()
        {
            Draw(0);
            _lineDrawn = true;
        }

        public void PartyHealed(bool anyone) => PartyHealed(anyone, true);

        /// <summary>The heal message; Curse's FIX rest (display flag 0, tpov_00b6:08a1) does not draw the rest time first.</summary>
        public void PartyHealed(bool anyone, bool showRestTime)
        {
            if (showRestTime)
                Draw(0);
            if (anyone)
                c.Trade.RosterDrawn(); // 0x2463D redraws the party list when anyone healed
            if (c.CotabCast)
            {
                // Curse (tpov_00b6:08a1): the line at (1, 19) in colour 10, the party list when anyone healed, then
                // root:57f9 (speed × 100 ms, no key) and tpov_00ed:186f's clear.
                c.Dialog.Text.Put(19, 1, c.Text[Msg.PartyHealed], 10);
                Hold();
            }
            else
            {
                // PoR DOS (0x2463D, read s127): the line, the party list, PauseOnly (START 0x7E4E), START 0x2383: no
                // key (DOSBox-X: the line stood 0.90 s at speed 4 after a whole day's rest).
                c.Dialog.Text.Put(19, 1, c.Text[Msg.PartyHealed], 10);
                Hold();
            }
            ClearMessages();
        }

        public void Memorised(EclCharacter who, int spell) => SpellMessage(who, Msg.HasMemorised, spell);
        public void Scribed(EclCharacter who, int spell) => SpellMessage(who, Msg.HasScribed, spell);

        /// <summary>The rest lines' hold, no key: Curse's <c>root:57f9</c>, Delay(DS:4FC2 × 100 ms) (s117); PoR's
        /// PauseOnly, START 0x7E4E, Delay(DS:49E2 × 225 ms) (s127: the heal line 0x2463D, the finishes' message
        /// 0x2A332 outside a fight, the interruption in 0x24A66 all call it and read no key).</summary>
        private void Hold()
        {
            var hold = ShellTiming.Message(c.Memory.GameSpeed);
            if (hold is { Ticks: > 0 } wait)
                c.Dialog.Ask(new DelayRequest(wait));
        }

        /// <summary>The out-of-combat spell message (PrintCastSpellMsg): name and text on row 19, the spell on row 20, the
        /// game-speed hold (PoR 0x2A332's camp branch: PauseOnly, START 0x2383; no key).
        /// Curse's <c>tpov_00c2:648d</c> outside a fight (called by the rest's finishes <c>tpov_00b6:0960</c> /
        /// <c>:0a22</c> after the rest-time line <c>:0615</c>(0)): <c>root:17fd</c> clears (1, 18)–(38, 22), the name at
        /// (1, 19) in its colour (<c>tpov_00ed:18a2</c>), the text after it (column name length + 2) and the spell's
        /// name at (1, 20) in colour 10, then <c>root:57f9</c> (speed × 100 ms) and <c>tpov_00ed:186f</c>'s clear: no key
        /// (DOSBox-X s117, save A's Philippe: each line 0.39 s at speed 4). PoD's <c>tpov_00bb:6cf9</c> outside a fight
        /// is Curse's with its own constants (read s185): <c>root:1637</c>(1, 18, 38, 22), the name <c>tpov_00ec:1c22</c>
        /// at (1, 19), the text at name length + 2 and the spell's name DS:53CD + 0x23·spell at (1, 20) in colour 10, the
        /// pause <c>root:550a</c> (global byte 0x11 × 100 ms, no key) and the clear <c>tpov_00ec:1bef</c>.</summary>
        private void SpellMessage(EclCharacter who, Msg text, int spell)
        {
            Draw(0);
            ClearMessages();
            if (c.CotabCast)
            {
                var shown = who.NameInText.ToUpperInvariant();
                c.Dialog.Text.Put(19, 1, shown, CombatChooser.NameColour(who));
                c.Dialog.Text.Put(19, shown.Length + 2, c.Text[text], 10);
                c.Dialog.Text.Put(20, 1, SpellName(c, spell), 10);
                Hold();
                ClearMessages();
                return;
            }
            var name = who.NameInText.ToUpperInvariant();
            c.Dialog.Text.Put(19, 1, name, 11);
            c.Dialog.Text.Put(19, name.Length + 2, c.Text[text], 10);
            c.Dialog.Text.Put(20, 1, SpellName(c, spell), 10);
            Hold();
            ClearMessages();
        }

        public void Interrupted()
        {
            ClearMessages();
            Draw(0);
            if (c.CotabCast)
            {
                // Curse (tpov_00b6:0cef, 0x0e8a–0x0eb5): tpov_00ed:186f, the rest-time line, the text at (1, 19) in
                // colour 15, root:57f9 (speed × 100 ms, no key); the loop's end clears the box.
                c.Dialog.Text.Put(19, 1, c.Text[Msg.Interrupted], 15);
                Hold();
                return;
            }
            // PoR DOS (0x24A66's interruption): the line in white, PauseOnly, no key (DOSBox-X s125: 0.90 s at speed 4).
            c.Dialog.Text.Put(19, 1, c.Text[Msg.Interrupted], 15);
            Hold();
        }

        private void ClearMessages()
        {
            for (int r = 18; r <= 22; r++)
                c.Dialog.Text.ClearRow(r);
        }
    }

    // ---- Magic (0x18C22) -------------------------------------------------------------------------------------------

    /// <summary>
    /// Magic: the shell's (<see cref="ShellMagic"/>, CAST MEMORIZE SCRIBE DISPLAY REST EXIT, backlog step 18b merge step 4)
    /// on this camp's commands (<see cref="MagicRules"/>) until Exit, Escape or an interrupted rest (true). It replaces
    /// PoR's 0x18C22, Curse's and SotSB's <c>tpov_00e1:1757</c> loops (SotSB's lit word kept after a command is now the
    /// shell's on every game).
    /// </summary>
    public static bool Magic(CampContext c) => ShellMagic.Run(c.Dialog, MagicRulesOf(c));

    /// <summary>The shell's Magic on this camp: Cast (<see cref="CastMenu"/>), Memorize (<see cref="Memorise"/>), Scribe
    /// (<see cref="Scribe"/>), Display (<see cref="Display"/>), Rest (<see cref="Rest"/>), each reported to
    /// <see cref="CampContext.MagicEntry"/>; SotSB without its spell table refuses Cast and the lists; the member keys
    /// through <see cref="TradeContext.SelectMember"/>.</summary>
    public static MagicRules MagicRulesOf(CampContext c)
    {
        Action Entry(string name, Action<CampContext> run, string refusal) => () =>
        {
            if (c.Sotsb && c.Cast is null)
            {
                // SotSB's Memorize / Scribe / Display (tpov_00e1:0e3d, :10a7, :158d) are Curse's on its spell table
                // DS:449D; without the program's data the Client says so (its own notice, no original counterpart)
                c.Refuse?.Invoke(refusal);
                return;
            }
            c.MagicEntry?.Invoke(name);
            run(c);
        };
        const string lists = "the spell lists without SotSB's spell table";
        return new MagicRules
        {
            Cast = Entry("cast", CastMenu, "cast"),
            Memorize = Entry("memorize", c.Care.SpellSets() ? CampCare.MemorizeWithSets : Memorise, lists),
            Scribe = Entry("scribe", Scribe, lists),
            Display = Entry("display", Display, lists),
            Rest = () =>
            {
                c.MagicEntry?.Invoke("rest");
                return Rest(c);
            },
            RestOffered = () => CampRest.RestOffered(c.Memory),
            // CoK: MOONS (hotkey O), the moons' phases and what they do to the mages (CokMoonsShell, docs/re/cok-camp.md)
            Ruleset = CokMoonsShell.CampCommands(c.RulesProfile, c.Dialog, c.Memory),
            MemberKey = i => c.Trade.SelectMember(i),
        };
    }

    public static string SpellName(CampContext c, int spell) => SpellLists.SpellName(c.Resources, spell);

    /// <summary>The refusal of 0x17B9D as a message; true when the character may go on. Curse's
    /// <c>tpov_009d:03a0</c> shows it through <c>tpov_00ed:1788</c>(current, text, 10, mode 1): the speed × 100 ms
    /// hold, row 24 left as it was.</summary>
    private static bool Allowed(CampContext c, CampActivity a)
    {
        if (c.Party.Current is not { } who)
            return false;
        switch (CampSpells.Check(a, who, c.Memory))
        {
            case CampRefusal.NoMagicHere:
                Say(c, who, c.Text[Msg.NoMagicHere], keepRow24: c.CotabCast);
                return false;
            case CampRefusal.NoCondition:
                var what = a switch { CampActivity.Cast => Msg.CondCast, CampActivity.Memorise => Msg.CondMemorise, _ => Msg.CondScribe };
                Say(c, who, c.Text[Msg.NoCondition] + c.Text[what], keepRow24: c.CotabCast);
                return false;
            default:
                return true;
        }
    }

    /// <summary>
    /// The camp's spell list (<see cref="SpellLists.Choose"/>, the shell's list page) for the current member:
    /// <paramref name="action"/> null = display only. Returns the spell picked, 0 for none, and whether the list had rows.
    /// <paramref name="place"/> keeps the lit row between calls, as Memorize and Scribe keep their position word (0x181B3,
    /// 0x18404); Cast's list starts afresh (0x17CDC, 0x17D52). <paramref name="extra"/> goes under
    /// the list as notes.
    /// </summary>
    private static (int Spell, bool NotEmpty) SpellPage(CampContext c, CampSpells.ListKind kind, Msg? action,
        IReadOnlyList<ListLine>? extra = null, ListPlace? place = null, byte[]? scroll = null)
    {
        c.LastPage = null;
        if (c.Party.Current is not { } who)
            return (0, false);
        var notes = new List<string>();
        if (extra is not null)
            notes.AddRange(extra.Select(l => l.Text));
        var r = SpellLists.Choose(c.Dialog, c.Text, c.Resources, c.Spells, who, kind, action, place, notes, scroll);
        if (r.NotEmpty)
            c.LastPage = c.Dialog.LastShellPage; // the list stays under the messages that follow (the cast's, the slots')
        return r;
    }

    /// <summary>View's Spells (0x21AED → 0x239D6 kind 0, action 0): the current member's memorised list with only Exit
    /// (and Next / Prev); nothing changes.</summary>
    public static void ShowMemorised(CampContext c) => SpellPage(c, CampSpells.ListKind.InMemory, null);

    /// <summary>
    /// Cast (0x17CD2): the remembered target cleared; refused per 0x17B9D; else the memorised list (Cast) until none
    /// is chosen: each choice is cast (<see cref="CampCast"/>); an empty list gives the no-spells message.
    /// Curse (<c>tpov_009d:04d5</c>, <see cref="CampContext.CotabCast"/>): the message holds DS:4FC2 × 100 ms with no key
    /// (<c>tpov_00ed:1788</c> mode 1: <c>root:57f9</c>, then <c>:186f</c> clears it), row 24 as it was; at speed 4 a
    /// 0.4 s flash, so with nobody's spells memorised (save A) the command line's C looks like nothing (s116).
    /// </summary>
    public static void CastMenu(CampContext c)
    {
        if (c.Cast is { } cc)
            cc.Remembered = null;
        if (!(c.CastCheck?.Invoke() ?? Allowed(c, CampActivity.Cast)))
        {
            if (c.CotabCast)
                c.MenuCellFirst?.Invoke(); // DS:72AE := 1 comes before the check (tpov_009d:04ec, the check at :04f5)
            return;
        }
        bool drawn = false; // [bp−4]: a list was drawn or a spell cast → START 0x27D9 at the end (0x17D90)
        ListRequest? stale = null; // the page the last cast stood over (an empty list draws none over it)
        // Curse's tpov_009d:04d5 sets its position word to −1 once, before its loop, and hands it to every list
        // (tpov_00af:347c): after a cast the next list opens on the same row (DOSBox-X s131, the overland camp: Cure
        // Light Wounds cast, the list back with Cause Light Wounds lit in its place). PoR's 0x17CD2 resets it each time.
        var place = c.CotabCast ? new ListPlace() : null;
        while (c.Party.Current is { } who)
        {
            var (spell, notEmpty) = c.CastPage?.Invoke() ?? SpellPage(c, CampSpells.ListKind.InMemory, Msg.CastAction, place: place);
            drawn |= notEmpty;
            if (spell == 0)
            {
                if (!notEmpty)
                {
                    // An empty list draws nothing (0x239D6 returns before its window), so after a cast the message
                    // stands over the page left from that cast, its menu line kept on row 24 (DOSBox-X s66: the last
                    // spell cast, then the no-spells message over the stale list, then START 0x3379).
                    if (c.CotabCast)
                        c.Trade.ShowPageCleared(stale); // tpov_00ed:1788 blanks the box's rows, no frame
                    else
                        c.Trade.ShowPageUnder(stale);
                    try
                    {
                        Say(c, who, c.Text[Msg.NoSpellsMemorised], keepRow24: c.CotabCast);
                    }
                    finally
                    {
                        c.Trade.ShowPageUnder(null);
                    }
                }
                if (drawn)
                    Redrawn(c);
                else if (c.CotabCast)
                    c.MenuCellFirst?.Invoke(); // DS:72AE := 1 on entry, no list since to move it (tpov_009d:04ec)
                return;
            }
            // 0x17D15–0x17D52 (P, s30): the text box's frame (03F1:0000 around (1, 17)–(38, 22)) is drawn over the
            // spell list and its inside blanked (03F1:0137), the spell is cast (0x27C38) with its messages in the box,
            // then the position word goes back to −1, so the next list draws its page afresh (0x239D6 / 0x270A2 draw
            // the window and title only for a position below 0). Row 24 keeps the list's menu line (DOSBox-X s29).
            stale = c.LastPage;
            // Curse (tpov_009d:052d): root:17fd clears (1, 17)–(38, 22), no frame (DOSBox-X s116).
            if (c.CotabCast)
                c.Trade.ShowPageCleared(stale);
            else
                c.Trade.ShowPageUnder(stale);
            try
            {
                if (c.CastSpell is { } cast)
                    cast(who, spell);
                else
                    CastOne(c, who, spell);
            }
            finally
            {
                c.Trade.ShowPageUnder(null);
            }
        }
    }

    /// <summary>
    /// A one-member target outside a fight (0x27AA9, target type 2): START 0x27D9 redraws the camp screen (0x27AFA: the
    /// kept spell page goes, the party list is drawn), then START's member pick 0x37E8 (00BA:2C48) on DS:6DB5, the
    /// remembered target (the caster the first time, 0x27AB8). Each pass draws the party list with the pick lit
    /// (00BA:2CA1) and runs the menu "Cast Spell on whom" with Select / Exit (00BA:2C41, 2C19; keypad flag in the camp):
    /// End the next member, Home the one before (both wrap, 00BA:2D29 / 2D57), E (or Escape: 0) clears the pick
    /// (00BA:2DD6); Return, E and S end the loop (set 00BA:2C1F holds 0x0D, 0x1B, 'E', 'S'; the menu answers Escape with
    /// 0, not 0x1B, so Escape clears the pick and the loop goes on with nobody lit). DS:5D92 (the caster) is not changed.
    /// With no pick, Home walks to the member whose next pointer is nil, the last (00BA:2CBE); End reads the next
    /// pointer of a nil record (0000:0104, the INT 41h vector): no member, so nobody is lit, and a Select then would cast
    /// on that address (rule (b): a nil read of the vector table; the Client keeps no pick, so Select ends there like
    /// Exit). D s39: Brother Sean's Cure Light
    /// Wounds, End twice from himself to Phineas, S. D s41: Escape clears the lit name and stays in the menu; End after it
    /// lights nobody; Escape, Home lights Phineas (the last).
    /// </summary>
    internal static EclCharacter? PickTarget(CampContext c, EclCharacter? remembered)
    {
        c.Trade.ShowPageUnder(null);
        // From the Items page's Use the redraw replaces the page too (DOSBox-X s51, the command line's View → Items →
        // Use of a potion: the 3D screen and the party list with the pick lit, not the page): its text stops talking
        // over the page, and the page's overlay gives way to the venue's screen.
        c.Trade.TalkOverItemsPage(false);
        if (c.InterfaceRedraw is { } redraw)
            redraw(); // 0x27AFA outside the camp: START 0x3379 for DS:49F3 = 3 / 4
        c.Trade.FrameTextBox(false);
        return MemberPick.Run(c.Trade, c.Text[Msg.CastOnWhom], remembered, c.Resources.TargetMenu);
    }

    private static void CastOne(CampContext c, EclCharacter who, int spell)
    {
        c.Dialog.Text.Clear();
        if (c.Cast is not { } cast)
        {
            c.Dialog.Say("CASTING NEEDS THE SPELL TABLE.", colour: 14);
            return;
        }
        if (cast.TargetMode(spell) == 0)
        {
            c.Dialog.Text.Put(19, 1, SpellName(c, spell), 10);
            c.Dialog.Text.Put(20, 1, c.Text[Msg.CombatOnly], 10);
            if (c.Dialog.YesNo(c.Text[Msg.LoseIt], colours: VenueScreens.PayColours)) // 0x27CCA: 13, 15, 10 as the temple's pay question (read s46)
                cast.Lose(spell);
            c.Dialog.Text.Clear();
            return;
        }
        if (cast.Spells.Sotsb && !cast.Spells.Pod && cast.Spells.SotsbCannotCast(who))
        {
            // SotSB tpov_0113:1403: a caster with effect 0x44 casts nothing, with no message and nothing lost
            c.Dialog.Text.Clear();
            return;
        }
        if (!cast.Spells.ModelledHere(spell))
        {
            // The Client's own notice for a spell whose routine Core does not have: nothing is cast, the spell stays memorised.
            c.Dialog.Say(SpellName(c, spell) + ": NOT IN THIS BUILD YET.", colour: 14);
            return;
        }
        // "casts" and the spell name (PrintCastSpellMsg), then the target and the routine. DOSBox-X s29 (Brother Sean's
        // Bless in camp, speed 4): the name and the casts word on row 19, the spell name on row 20 (one row below the
        // effect messages' name row), drawn at once (not typed), then the game-speed pause (no key) and the rows
        // cleared; the effect messages follow. Read s49: 0x2A332 outside a fight clears (1, 18)–(38, 22), the name at
        // (1, 19), the word at column length + 2, the spell name at (1, 20) in colour 10, PauseOnly, START 0x2383.
        var name = who.NameInText.ToUpperInvariant();
        var w = c.Dialog.Text;
        // (1, 18)–(38, 22): row 17 is not blanked (START 0x4047 at 0x2A3C7; the cast message 0x2A332's camp branch, read; its fight branch run in MessageProgramTests).
        w.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);
        w.Put(TextWindow.Top + 2, TextWindow.Left, name, 11);
        w.Put(TextWindow.Top + 2, TextWindow.Left + name.Length + 1, c.Text[Msg.Casts].Trim(), 10);
        w.Put(TextWindow.Top + 3, TextWindow.Left, SpellName(c, spell), 10);
        if (ShellTiming.Message(c.Memory.GameSpeed) is { Ticks: > 0 } wait)
            c.Dialog.Ask(new DelayRequest(wait));
        w.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);
        WithCastMessages(c, cast, () => cast.Cast(spell, remembered => PickTarget(c, remembered)));
    }

    /// <summary>
    /// The cast's answers outside a fight (0x27C38's camp branch; Curse's <c>tpov_00c2:12e1</c>): a combat-only spell's
    /// two lines at rows 19 / 20 (the spell's name or the item's words) and the yes/no (0x27D30 / 0x27CCA: 13, 15, 10),
    /// the member pick (0x27AA9 mode 2), START 0x2383's clear at the end. The item use's, and on Curse the camp
    /// engine's <see cref="EffectHandlers.CampHooks"/> (the rays 0x57 cast from a handler outside a fight).
    /// </summary>
    internal static CampCast.Hooks CastHooks(CampContext c)
    {
        var w = c.Dialog.Text;
        bool CombatOnly(int spell, bool fromItem)
        {
            w.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
            w.Put(19, 1, fromItem ? c.Text[Msg.ThatItem] : SpellName(c, spell), 10);
            w.Put(20, 1, c.Text[fromItem ? Msg.CombatOnlyItem : Msg.CombatOnly], 10);
            // 0x27D30 / 0x27CCA: 13, 15, 10; SotSB's (tpov_0113:1403) the menu routine's usual colours (DOSBox-X s158:
            // words green, hotkeys white, the lit word inverse)
            bool yes = c.Dialog.YesNo(c.Text[fromItem ? Msg.UseIt : Msg.LoseIt], colours: c.Sotsb ? null : VenueScreens.PayColours);
            return yes;
        }
        return new CampCast.Hooks
        {
            CombatOnly = CombatOnly,
            PickMember = remembered => PickTarget(c, remembered),
            End = () => w.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom), // START 0x2383
        };
    }

    /// <summary>
    /// The Items page's Use outside a fight (0x222F0 with DS:49F3 = 2–4, read s49): an item not readied gets the
    /// must-be-readied message on row 24 (START 0x2233); a usable one (a scroll, or power 0x3D &gt; 0 with kind 0x3E
    /// &lt; 0x80) goes to the item use 0x22AC4 (<see cref="CampCast.UseItem"/>): a scroll's spell from its list (kind 2,
    /// action Cast); a power item's message (START 0x16EC with the uses-an-item words and no pause, the "Item:" label
    /// and the item's name through START 0xFE2 at row 22, PauseOnly, START 0x2383); the cast 0x27C38 with DS:6DBF = 1:
    /// a combat-only spell shows the item's two lines and asks "Use it?" (Yes spends the charge or the scroll's spell
    /// with no effect); else the target pick (0x27AA9) and the spell's routine with its messages (no cast message:
    /// the item use passes announce 0). START 0xFE2's placing (read s173): PoR DOS outside a fight draws no label, the
    /// name at row 22, column 1, colour 10; in a fight the label at (23, 0) and the name at (23, 5).
    /// D s49 (save A + a wand of magic missiles and a clerical scroll on Thrender, camp View → Items): the wand's
    /// "Use it?" Yes took a charge (20 → 19, saved to B), the page stayed with the wand lit; the scroll's Snake Charm
    /// gave the item's lines and No kept it; its Bless blessed the party and left the scroll with two spells.
    /// </summary>
    internal static void UseItem(CampContext c, EclCharacter who, byte[] item)
    {
        if (item[0x34] == 0)
        {
            CharacterView.RowMessage(c.Trade, c.Resources.CombatTexts[CombatMsg.MustBeReadied]);
            return;
        }
        if (c.Cast is not { } cast || c.Trade.ItemTypes is not { } types || !FightSpells.IsUsable(types, item))
            return;
        if (!ReferenceEquals(c.Party.Current, who))
            c.Party.SetCurrent(who);
        // DS:6DB5 (the remembered target) is not cleared by Use: only the Cast menu (0x17CE4), the camp's end
        // (0x197EA) and the start-up's 0x2A42B (0x2A448) clear it (and the engine when its member leaves the party,
        // an original bug fixed s51: SpellGlobals.MemberLeft). It lives on the game's spell globals
        // (SpellGlobals.Ds6DB5), so it carries over between the command line's View / Use calls and into the camp.
        var w = c.Dialog.Text;
        void ItemMessage(EclCharacter user, byte[] used)
        {
            // START 0x16EC outside a fight draws the text window's frame again (03F1:0000): over the Items page too, so
            // the box stays framed there with the item's lines and the combat-only lines after them (DOSBox-X s49; s60).
            c.Trade.FrameOverItemsPage(true);
            PanelMessage(c, user, c.Resources.CombatTexts[CombatMsg.UsesAnItem], pause: false);
            if (!c.CotabCast && !c.Sotsb)
                // PoR DOS 0x22AC4 outside a fight (read s173, 3886:1a8a): no label (the label at GAME.OVR 0x22ABE is
                // drawn only in a fight, at row 23 with the name from column 5); START 0xFE2(draw, row 22, column 1).
                w.Put(22, 1, c.Trade.ItemName(used), TextWindow.ScriptColour);
            else
            {
                string label = c.Resources.CombatTexts[CombatMsg.ItemLabel];
                w.Put(22, 1, label, TextWindow.ScriptColour);
                w.Put(22, 1 + label.Length, c.Trade.ItemName(used), TextWindow.ScriptColour);
            }
            if (ShellTiming.Message(c.Memory.GameSpeed) is { Ticks: > 0 } wait)
                c.Dialog.Ask(new DelayRequest(wait));
            w.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);
        }
        var hooks = CastHooks(c);
        int ScrollSpell()
        {
            // The scroll's list stays on the screen through the cast (D s49: the item's combat-only lines over it with
            // the question on row 24, no frame; Bless's effect messages in the text box, its frame drawn by START 0x16EC,
            // which ends the bare mode: TradeContext.FrameTextBox).
            int spell = SpellPage(c, CampSpells.ListKind.InMemory, Msg.CastAction, scroll: item).Spell;
            if (spell != 0)
                c.Trade.ShowPageBare(c.LastPage);
            return spell;
        }
        try
        {
            // SotSB tpov_0100:27b6: a scroll not read gives "NAME oops!" (tpov_0151:173f(1, DS:7DD5 + 1, CS:27B0))
            // (Curse tpov_00af:2478 and CoK tpov_00a8:24d7 the same)
            void ReadFailed(EclCharacter user) =>
                PanelMessage(c, user, c.Resources.CombatTexts[CombatMsg.SotsbScrollOops], pause: true);
            WithCastMessages(c, cast, () => _ = cast.Spells.Sotsb
                ? cast.UseItemSotsb(who, item, _ => ScrollSpell(), ItemMessage, ReadFailed, hooks)
                : cast.UseItem(types, item, ScrollSpell, ItemMessage, hooks, ReadFailed));
        }
        finally
        {
            c.Trade.ShowPageUnder(null);
            c.Trade.FrameOverItemsPage(false); // the page is drawn again whole when the use ends
        }
    }

    /// <summary>
    /// The loot menu's D (0x6605, DS:49F3 = 6): 0x27C38(spell, ai 0, announce 0, var done) for the current character's
    /// Detect Magic (<see cref="LootRules.Detect"/>): no cast message (announce 0), no pick (target mode 1, the caster),
    /// the memorised copy removed, the spell's routine 0x28101 with its effect message (0x2C540 → START 0x2B8B), and
    /// START 0x2383 at the end (rows 18–22 blanked). The loot menu then runs again without a redraw; the items' "* "
    /// marker shows wherever their names are composed next (Take's list 0x6092 and View's Items call START 0xFE2 on
    /// every pass).
    /// </summary>
    internal static void LootDetect(CampContext c, int spell)
    {
        if (c.Sotsb && c.Cast is null)
        {
            c.Refuse?.Invoke("cast"); // the loot's D casts through tpov_0113:1403 (lane U's)
            return;
        }
        if (c.Cast is not { } cast)
        {
            c.Dialog.Say("CASTING NEEDS THE SPELL TABLE.", colour: 14);
            return;
        }
        var w = c.Dialog.Text;
        var hooks = new CampCast.Hooks
        {
            PickMember = remembered => PickTarget(c, remembered),
            End = () => w.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom), // START 0x2383
        };
        WithCastMessages(c, cast, () => LootRules.Detect(cast, spell, hooks));
    }

    /// <summary>
    /// A spell routine run outside a fight with its messages shown as the program's (the routines' events through
    /// START 0x16EC's camp branch, 0x2C540's texts); what is not matched yet is listed in our words afterwards.
    /// </summary>
    private static void WithCastMessages(CampContext c, CampCast cast, Action run)
    {
        var heard = new List<string>();
        var shown = c.OutsideMessages(resting: false);
        void OnSpell(EclCharacter t, int s, EffectEvent e)
        {
            if (CombatText.SpellMessage(e) is { } message)
                shown.Message(t, c.Resources.CombatTexts[message.Text], true);
            else if (e == EffectEvent.Healed)
                shown.Healed(t); // the cures: PoR 0x28083 → START 0x2EEA (0x280B7), Curse tpov_00ed:24f7, CoK tpov_00e6:25f9
            else if (e == EffectEvent.SpellAborted && !c.CotabCast && !c.Sotsb)
            {
                // PoR 0x27C38 outside a fight: a pick that finds nobody ends the cast with no message (read s173)
            }
            else if (e == EffectEvent.Other && cast.Spells.Sotsb)
            {
                // SotSB's routine lines come with their text through SotsbMessage (tpov_0151:173f / :270f, s173).
            }
            else
                heard.Add(t.Name.ToUpperInvariant() + ": " + e.ToString().ToUpperInvariant());
        }
        void OnEffect(EclCharacter t, EffectEvent e)
        {
            // 0x2C540's text (START 0x2B8B) and its unaffected words (0x2C532) are shown where they happen.
            if (e != EffectEvent.HandlerLine && cast.Spells.Effects.EffectText is { } key)
                EffectMessage(c, t, Cut40(c.Resources.CombatTexts.Effect(key)));
            else if (e == EffectEvent.Unaffected)
                EffectMessage(c, t, c.Resources.CombatTexts[CombatMsg.Unaffected]);
            else if (shown.Show(t, e, cast.Spells.Effects))
            {
                // The handlers' own messages (0xECB3's callers and end, the revive 0x2C753, …): START 0x16EC's camp branch.
            }
            else if (e is EffectEvent.GoesDownDone or EffectEvent.DamageDone or EffectEvent.EffectGained)
            {
                // The end of 0x2C44A (pause and clear) carries no text of its own; an effect whose routine passes an empty
                // string (spell 28, CoK CS:2876) says nothing (0x2C540 shows only a non-empty text).
            }
            else
                heard.Add(t.Name.ToUpperInvariant() + ": " + e.ToString().ToUpperInvariant());
        }
        void OnSotsbMessage(EclCharacter t, int _, string key) =>
            shown.Message(t, c.Resources.CombatTexts.Effect(key), true);
        cast.Spells.Event += OnSpell;
        cast.Spells.SotsbMessage += OnSotsbMessage;
        cast.Spells.Effects.Event += OnEffect;
        // Curse: Fire Shield's letter menus and the miscast message (tpov_00c2:4c42, :12e1) outside a fight
        cast.Spells.CotabMenu = (_, q) => CotabSpellMenus.FireShield(q, c.Resources.CombatTexts,
            (prompt, words, cancel) => c.Dialog.Menu(words, prompt, cancel));
        cast.Spells.Miscast = (who, _) => shown.Message(who, c.Resources.CombatTexts.Effect(EffectTexts.CotabMiscasts), true);
        try
        {
            run();
        }
        finally
        {
            cast.Spells.Event -= OnSpell;
            cast.Spells.SotsbMessage -= OnSotsbMessage;
            cast.Spells.Effects.Event -= OnEffect;
            cast.Spells.CotabMenu = null;
            cast.Spells.Miscast = null;
        }
        // Events with no text of the program's yet are listed in our words. PoR's spell events have none left (s173:
        // CLW's START 0x2EEA, spells 58 / 62's START 0x2B8B, the routines' own lines); effect events that
        // OutsideEffectMessages.Show does not take still land here (not enumerated).
        if (heard.Count > 0)
        {
            c.Dialog.Text.Clear();
            foreach (var h in heard.Take(6))
            {
                c.Dialog.Show(h, clear: false);
                c.Dialog.Text.NewLine();
            }
            c.Dialog.WaitKey();
            c.Dialog.Text.Clear();
        }
    }

    /// <summary>
    /// An effect message outside a fight (read s27): 0x2C540 calls START 0x2B8B, whose out-of-fight branch (DS:49F3 ≠ 5)
    /// is START 0x16EC(creature, text, row 10, pause 1) (the unaffected words 0x2C532 go to START 0x16EC with the same
    /// arguments). Outside a fight START 0x16EC ignores the row: with DS:6DDA = 0 (no rest running) the text box's frame
    /// is drawn again (03F1:0000 around 1, 17–38, 22; the Client's frame is always there), (1, 17)–(38, 22) cleared, the
    /// name at (1, 18) (START 0x1816, the fight panel's name colours), the text word-wrapped into (1, 19)–(38, 22) in
    /// green (START 0x709:0x0768), then PauseOnly (DS:49E2 × 225 ms) and START 0x2383, which outside a fight clears
    /// (1, 18)–(38, 22). The text types out while DS:4A00 is set (after the start-up or a fight, no PRINT or ENCMENU
    /// since): the camp's text window is <see cref="ClientPlayer.Text"/>, which types by <see cref="GoldBox.Core.Ecl.EclMemory.TypesText"/>.
    /// </summary>
    /// <summary>START 0x2B8B copies its text into a string[40] before it looks at the fight flag (0x2B9B).</summary>
    private static string Cut40(string s) => s.Length > 40 ? s[..40] : s;

    internal static void EffectMessage(CampContext c, EclCharacter who, string text) => PanelMessage(c, who, text, true);

    /// <summary>START 0x16EC outside a fight with DS:6DDA = 0 (00BA:1765–00BA:17DA); see <see cref="EffectMessage"/>.</summary>
    /// <param name="keepRow24">The pause keeps row 24 as it was, the command line included (Curse's
    /// <c>tpov_00ed:1788</c> draws nothing there; DOSBox-X s116: the command line with CAST lit under the no-spells
    /// message).</param>
    private static void PanelMessage(CampContext c, EclCharacter who, string text, bool pause, bool keepRow24 = false)
    {
        c.BoxBeforeMessage(); // SotSB tpov_0151:173f: no frame
        var w = c.Dialog.Text;
        w.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
        w.Put(TextWindow.Top + 1, TextWindow.Left, who.Name.ToUpperInvariant(), CombatChooser.NameColour(who));
        w.PrintIn(TextWindow.Left, TextWindow.Top + 2, TextWindow.Right, TextWindow.Bottom, text, true, TextWindow.ScriptColour);
        if (!pause)
            return;
        if (ShellTiming.Message(c.Memory.GameSpeed) is { Ticks: > 0 } wait)
            c.Dialog.Ask(new DelayRequest(wait) { KeepCommandLine = keepRow24 });
        w.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);
    }

    /// <summary>
    /// Memorize (0x1813B): refused per 0x17B9D. The pending list first: Yes keeps it and ends, No clears it. Then while
    /// not done: no slots at all → the no-slots message; else the spell book (Memorize) with the free slots
    /// shown; a pick goes pending when a slot is left; none ends. When the book was shown, the pending list and the
    /// question again.
    /// </summary>
    public static void Memorise(CampContext c)
    {
        if (!Allowed(c, CampActivity.Memorise) || c.Party.Current is not { } who)
            return;
        // Curse tpov_009d:0972: DS:72AE := 1 once the check passed (a refusal jumps to the end before it), so the Magic
        // menu comes back with CAST lit after the no-slots message (DOSBox-X s134); Scribe has no such store.
        if (c.CotabCast)
            c.MenuCellFirst?.Invoke();
        bool done = false;
        var (_, pending) = SpellPage(c, CampSpells.ListKind.ToMemorise, null);
        bool drawn = pending; // [bp−3] (0x18170 / 0x181AF / 0x18212): a list page was drawn
        if (pending)
        {
            if (!PageQuestion(c, Msg.MemoriseThese))
                CampSpells.ResetMemorise(who);
            else
                done = true;
        }
        bool shown = false;
        var place = new ListPlace(); // 0x181B3: the position word −1 once, kept through the loop
        while (!done)
        {
            // CoK (s220 lane W): its slots, knight count and moons' bonus spells (CokCampSpells, tpov_009a)
            if (!(c.CokSpells is { } cokHas ? cokHas.HasSlots(who, c.Memory) : CampSpells.HasSlots(who)))
            {
                Say(c, who, c.Text[Msg.CannotMemorise]);
                break;
            }
            var box = c.CokSpells is { } cokBox ? SpellLists.CokSlotBox(who, c.Text, cokBox, c.Memory)
                : SpellLists.SlotBox(who, c.Text, (l, cls) => CampSpells.CotabSlots(who) ? c.Spells.SlotsLeftWord(who, l, cls) : c.Spells.SlotsLeft(who, l, cls));
            SlotMessage(c, box, shown ? c.LastPage : null);
            shown = drawn = true;
            var (spell, _) = SpellPage(c, CampSpells.ListKind.SpellBook, Msg.MemoriseAction, SlotLines(c, who, box), place);
            if (spell == 0)
                break;
            if (c.CokSpells is { } cokMark)
                cokMark.MarkMemorise(who, c.Memory, spell); // tpov_009a:1098
            else
                c.Spells.MarkMemorise(who, spell);
        }
        if (shown && SpellPage(c, CampSpells.ListKind.ToMemorise, null).NotEmpty && !PageQuestion(c, Msg.MemoriseTheseAgain))
            CampSpells.ResetMemorise(who);
        if (drawn)
            Redrawn(c);
    }

    /// <summary>
    /// 0x17DD5's message before each pass of the book (D s33): START 0x16EC's camp branch clears rows 17–22, puts the
    /// name on row 18 and types "can memorize:" from row 19 (while DS:4A00 is set), then the class lines go on at once
    /// (0x709:0x626). The first time over the camp screen (row 24 keeps the Magic menu); later over the book page, whose
    /// text box frame the routine draws again (<see cref="TradeContext.ShowPageUnder"/>).
    /// </summary>
    private static void SlotMessage(CampContext c, IReadOnlyList<WindowLine> box, ListRequest? page)
    {
        var w = c.Dialog.Text;
        if (page is not null)
            c.Trade.ShowPageUnder(page);
        c.Trade.FrameTextBox(true);
        try
        {
            w.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
            for (int i = 0; i < box.Count; i++)
            {
                var l = box[i];
                if (l.Glyphs) // the words through 0x77F8 (word-wrapped, typed); CoK's box has none
                    w.PrintIn(TextWindow.Left, l.Row, TextWindow.Right, TextWindow.Bottom, l.Text, true, l.Colour);
                else
                    w.Put(l.Row, l.Column, l.Text, l.Colour);
            }
        }
        finally
        {
            if (page is not null)
                c.Trade.ShowPageUnder(null);
        }
    }

    /// <summary>
    /// A keep question asked over the list page it follows (0x3C5:0x39 after 0x239D6; D s33: the page stays, the
    /// question on row 24).
    /// </summary>
    private static bool PageQuestion(CampContext c, Msg question)
    {
        c.Trade.ShowPageAlone(c.LastPage);
        try
        {
            // SotSB tpov_00e1:10a7 / :0e92: the verb (DS:0666 "Scribe", DS:065C "memorize") and " these spells?" (DS:03C8),
            // both questions the same; tpov_016b:1885(1, 15, 10, 14): Yes lit, the words straight after the prompt
            // (DOSBox-X s158)
            if (c.Sotsb)
                return c.Dialog.YesNo(c.Text[question is Msg.ScribeThese or Msg.ScribeTheseAgain ? Msg.SotsbScribeWord : Msg.SotsbMemorizeWord]
                    + c.Text[Msg.SotsbTheseSpells], 14, selected: 0, promptAsIs: true);
            return c.Dialog.YesNo(c.Text[question], 14); // 0x3C5:0x39 with 14, 10, 15 (0x18189, 0x182B8, Scribe's alike)
        }
        finally
        {
            c.Trade.ShowPageUnder(null);
        }
    }

    /// <summary>
    /// START 0x27D9 (the redraw for the interface state, here the camp's 2) at the end of Cast, Memorize and Scribe when
    /// a list page was drawn (0x17D96, 0x182E1, Scribe's end; D s33): the frames, the party list and the position
    /// line again, the text window empty (the picture comes back with the menu's animation).
    /// </summary>
    private static void Redrawn(CampContext c)
    {
        if (c.InterfaceRedraw is { } redraw)
        {
            redraw(); // outside the camp: START 0x3379 for DS:49F3 = 3 / 4
            return;
        }
        c.Dialog.Text.Clear();
        c.Trade.FrameTextBox(false);
        c.Trade.RosterDrawn(); // START 0x27D9's case 2 draws the party list (00BA:286A)
    }

    /// <summary>0x17DD5: its heading and, per class with slots, its free slots of levels 1–3 (blank without a slot).</summary>
    /// <remarks>CoK's come from its own box (<see cref="SpellLists.CokSlotBox"/>): its slot bytes and classes differ.</remarks>
    private static List<ListLine> SlotLines(CampContext c, EclCharacter who, IReadOnlyList<WindowLine> box)
    {
        var lines = new List<ListLine> { new(who.NameInText.ToUpperInvariant() + " " + c.Text[Msg.CanMemorise], 10, 1) };
        if (c.CokSpells is not null)
        {
            foreach (var row in box.Skip(1).GroupBy(l => l.Row).OrderBy(g => g.Key))
                lines.Add(new(row.Aggregate("", (s, l) => s.PadRight(l.Column - 1) + l.Text), 10, 1));
            return lines;
        }
        bool cotab = CampSpells.CotabSlots(who);
        for (int cls = 0; cls <= (cotab ? 2 : 1); cls++)
        {
            var s = new System.Text.StringBuilder(c.Text[SpellLists.ClassHeading(cotab, cls)].PadLeft(18));
            bool any = false;
            for (int l = 1; l <= (cotab ? 5 : 3); l++)
            {
                bool has = CampSpells.SlotsFor(who, cls, l) != 0;
                any |= has;
                string left = c.Spells.SlotsLeft(who, l, cls).ToString(CultureInfo.InvariantCulture); // the low byte (10cc)
                s.Append(' ').Append(has ? (left.Length > 2 ? left[..2] : left).PadLeft(2) : "  ");
            }
            if (any)
                lines.Add(new(s.ToString(), 10, 1));
        }
        return lines;
    }

    /// <summary>
    /// Scribe (0x1838C): refused per 0x17B9D. The pending scroll spells first (Yes keeps them and ends, No clears them);
    /// then the scroll spells (Scribe) until none is chosen: known / already pending / no slot → a message on the
    /// bottom line; else marked. An empty list gives the no-scrolls message. When shown, the pending list again.
    /// </summary>
    public static void Scribe(CampContext c)
    {
        if (!Allowed(c, CampActivity.Scribe) || c.Party.Current is not { } who)
            return;
        bool done = false;
        var (_, pending) = SpellPage(c, CampSpells.ListKind.ToScribe, null);
        bool drawn = pending;
        if (pending)
        {
            if (!PageQuestion(c, Msg.ScribeThese))
                c.Spells.ResetScribe(who);
            else
                done = true;
        }
        bool shown = false;
        var place = new ListPlace(); // 0x18404: the position word −1 once, kept through the loop
        while (!done)
        {
            var (spell, notEmpty) = SpellPage(c, CampSpells.ListKind.OnScrolls, Msg.ScribeAction, place: place);
            drawn |= notEmpty;
            if (spell == 0)
            {
                if (!notEmpty)
                    Say(c, who, c.Text[Msg.NoCopyableScrolls]);
                else
                    shown = true;
                break;
            }
            shown = true;
            switch (c.Spells.MarkScribe(who, spell))
            {
                case CampSpells.ScribeResult.AlreadyKnown:
                    ScribeMessage(c, c.Text[Msg.AlreadyKnow]);
                    break;
                case CampSpells.ScribeResult.AlreadyScribing:
                    ScribeMessage(c, c.Text[Msg.AlreadyScribing]);
                    break;
                case CampSpells.ScribeResult.NoSlot:
                    ScribeMessage(c, c.Text[Msg.CannotScribe]);
                    break;
            }
        }
        if (shown && SpellPage(c, CampSpells.ListKind.ToScribe, null).NotEmpty && !PageQuestion(c, Msg.ScribeTheseAgain))
            c.Spells.ResetScribe(who);
        if (drawn)
            Redrawn(c);
    }

    /// <summary>
    /// Scribe's refusals on the bottom line. PoR (0x18318, 0x18334, 0x18357): the text and a key. Curse
    /// (<c>tpov_009d:0bab</c> → <c>tpov_00ed:172c</c>): row 24 cleared, the text at column 0 in colour 10, the game-speed
    /// hold <c>root:57f9</c> (DS:4FC2 × 100 ms), row 24 cleared again; no key, the scroll list stays on screen and comes
    /// back (DOSBox-X s132: a magic-user's scroll of a spell already known, the list back after a flash). SotSB the same
    /// (DOSBox-X s158: Enlarge on a scroll, known: row 24 green over the list, about 0.15 s, the list back).
    /// </summary>
    private static void ScribeMessage(CampContext c, string text)
    {
        if (!c.CotabCast && !c.Sotsb)
        {
            c.Dialog.WaitKey(text);
            return;
        }
        c.Trade.ShowPageAlone(c.LastPage); // the list as it stands, its rows unlit, no text box over it
        try
        {
            if (ShellTiming.Message(c.Memory.GameSpeed) is { Ticks: > 0 } hold)
                c.Dialog.Ask(new DelayRequest(hold) { BottomLine = (text, 10) });
        }
        finally
        {
            c.Trade.ShowPageUnder(null);
        }
    }

    /// <summary>
    /// Display (0x187ED, P s34): the list starts with an empty entry (" "), then per member the name (a label), its
    /// effects (<see cref="CampSpells.Display"/>, each after one space) or the none text, and an empty entry (" "). One full-screen window
    /// (START 03F1:02E8 with 1, 1, 38, 22, its title centred in white), then 0x2D669 with the window (1, 4)–(38, 22),
    /// colours 11 / 10 / 15, no prompt, no action word and Exit: the empty entry on row 4, the first name on row 5,
    /// " Exit" from column 1 (D: s33). Display only: any key that ends the list leaves. Each entry after the first is
    /// one call of the nested 0x18668 (the text's first 40 bytes, the label flag +0x29, appended at the tail; s51): every
    /// text here is shorter than 40 characters, so the list holds them whole.
    /// </summary>
    public static void Display(CampContext c)
    {
        // The empty entries and every effect row start with the one-space string CS:0EBE (" " + the text, 0x18AE7–0x18B0C;
        // run under emulation s64: por_campdisplay_oracle.py, CampDisplayProgramTests), so the effects stand one column
        // right of the names; the none text carries its own leading space. The Amiga's own Display (hunk 1 +0x42C6, its
        // append +0x426A; run under emulation s69: por_amiga_campdisplay_oracle.py, AmigaCampDisplayProgramTests) does
        // the same: the head and the blank entries are the character ' ', an effect row ' ' joined to its text, the none
        // text its own string with a leading space; its spell table, names and fixed texts are DOS's bytes.
        const string sp = " ";
        var rows = new List<string> { sp };
        var labels = new HashSet<int>();
        // SotSB's Display tpov_00e1:158d (read s173): every effect of the member's list named by the table DS:2227 +
        // 38·id (an empty name left out), else its own none line; root:19d0's frame and no title.
        bool sotsb = c.Trade.Sotsb && c.Text.HasSotsbDisplay;
        foreach (var m in c.Party.Members)
        {
            labels.Add(rows.Count);
            rows.Add(m.Name.ToUpperInvariant());
            if (sotsb)
            {
                int named = 0;
                foreach (var e in m.Effects)
                    if (c.Text.SotsbEffectName(e[0]) is { Length: > 0 } name)
                    {
                        rows.Add(sp + name);
                        named++;
                    }
                if (named == 0)
                    rows.Add(c.Text.SotsbNoEffects);
                rows.Add(sp);
                continue;
            }
            var lines = c.Spells.Display(m, c.Trade.Cotab);
            foreach (var l in lines)
                rows.Add(sp + (l.Spell > 0 ? SpellName(c, l.Spell)
                    : l.Funky ? c.Text[Msg.Funky] + l.EffectId.ToString(CultureInfo.InvariantCulture)
                    : c.Text.EffectLabel(l.EffectId) ?? $"EFFECT {l.EffectId.ToString(CultureInfo.InvariantCulture)}").ToUpperInvariant());
            if (lines.Count == 0)
                rows.Add(c.Text[Msg.NoSpellEffects].ToUpperInvariant());
            rows.Add(sp);
        }
        // the shell's DISPLAY (merge step 9): the rows on the shell's list page, the members' names as headings
        ShellMagic.Display(c.Dialog, c.Trade.Cotab || sotsb ? null : c.Text[Msg.DisplayTitle].ToUpperInvariant(), rows, labels);
        // At its end (read s66) the list is freed (03C5:0043), then START 0x3379 redraws the camp screen as Cast's end does: the text
        // box emptied, the party list and the picture drawn again (DOSBox-X s66: the camp's opening message gone and
        // the picture's next frame after Exit).
        Redrawn(c);
    }

    /// <summary>Display's list window (1, 4)–(38, 22): its first row and its rows.</summary>
    public const int DisplayFirstRow = 4, DisplayRows = 19;

    // ---- Alter (the shell's, backlog step 18b merge step 3) ----------------------------------------------------------

    /// <summary>
    /// Alter: the shell's (<see cref="ShellAlter"/>, ORDER DROP SPEED ICON LEVEL ANIM EXIT) on every game, with this
    /// camp's screens and the game's rules (<see cref="Rules"/>). It replaces PoR's and Curse's "Order Drop Speed Icon
    /// Pics Exit" (0x1948A, Curse's Pics <c>tpov_009d:1d38</c>) and SotSB's "Order Drop Speed Icon Level Exit"
    /// (<c>tpov_00e1:2054</c>).
    /// </summary>
    public static void Alter(CampContext c) => ShellAlter.Run(c.Dialog, Rules(c));

    /// <summary>The shell's Alter on this camp: Order (0x18FB1), Drop (0x19116), Speed on the memory's speed cell (the line
    /// <see cref="ShowSpeed"/>), Icon (<see cref="Icon"/>), Level (<see cref="CampCare.LevelRule"/>), Anim on the
    /// memory's animation byte, the member keys through <see cref="TradeContext.SelectMember"/>.</summary>
    public static AlterRules Rules(CampContext c) => new()
    {
        Order = () => Order(c),
        Drop = () => Drop(c),
        Icon = () => Icon(c),
        Speed = SpeedRule.Memory(c.Memory),
        ShowSpeed = speed => ShowSpeed(c, speed),
        Level = c.Features.DifficultyAllowed ? CampCare.LevelRule(c) : null, // features.difficulty.allowed (step 18c)
        Animation = AnimationRule.Memory(c.Memory),
        MemberKey = i => c.Trade.SelectMember(i),
    };

    /// <summary>
    /// Icon (0x1951F; Curse <c>tpov_009d:1dcd</c>; SotSB <c>tpov_00e1:2054</c>'s <c>tpov_00ef:3dfc</c>): the icon editor
    /// 0x1D1AC on the current member, then the party list drawn again (START 0x27D9).
    /// </summary>
    public static void Icon(CampContext c)
    {
        if (c.EditIcon is { } edit && c.Party.Current is { } who)
        {
            edit(who);
            // Curse tpov_009d:1dcd: the redraw tpov_00ed:2a29 after the editor leaves the text window empty
            // (DOSBox-X s122: the camp's first line is gone).
            if (c.Trade.Cotab || c.Sotsb)
                c.Dialog.Text.Clear();
        }
        else
            c.Dialog.Say("ICON: NOT IN THIS BUILD YET.", colour: 14);
        c.Trade.RosterDrawn(); // 0x19524: START 0x27D9 (case 2) draws the party list
    }

    /// <summary>
    /// Party order (0x18FB1): its prompt with Select / Exit, or Place / Exit. In Select mode Home / End pick the member;
    /// in Place mode Home moves it up (0x18CDA), End down (0x18E32). Enter, P or S switch the mode: into Place
    /// the selected message, back to Select the message is cleared.
    /// </summary>
    public static void Order(CampContext c)
    {
        var lines = c.Resources.OrderMenus ?? ["Select Exit", "Place Exit"];
        int mode = 0;
        while (true)
        {
            var (items, keys) = ParseMenu(lines[mode]);
            int i = c.Dialog.Ask(new ChoiceRequest(null, items, false, items.Count - 1)
            {
                MenuPrompt = c.Text[Msg.PartyOrder].TrimEnd(),
                PartySelect = true,
                ExtendedKeysPickFirst = mode == 0, // Select (user s50); Place: extended keys other than Home / End only redraw the list (0x19032–0x1904F, s60)
                Hotkeys = keys,
                Animates = true, // 0x19006
                // SotSB's Order tpov_00e1:1ad8 moves the member with Up / Down (0x48 / 0x50) where PoR and Curse test
                // Home / End (0x47 / 0x4F) (docs/re/sotsb-town.md section 2); CoK's tpov_009a:1fc1 too
                UpAnswer = c.ArrowMembers && mode == 1 ? ChoiceRequest.PreviousMember : null,
                DownAnswer = c.ArrowMembers && mode == 1 ? ChoiceRequest.NextMember : null,
                // Select (mode 0): tpov_00e1:1b55 passes every extended key to the member pick tpov_0100:39ae.
            }.SotsbMembers(c.ArrowMembers && mode == 0)) is int a ? a : items.Count - 1;
            if (i is ChoiceRequest.PreviousMember or ChoiceRequest.NextMember or ChoiceRequest.FirstMember || i <= TradeContext.MemberPick)
            {
                if (mode == 0)
                    c.Trade.SelectMember(i);
                else if (i == ChoiceRequest.PreviousMember)
                    CampParty.MoveUp(c.Party);
                else if (i == ChoiceRequest.NextMember)
                    CampParty.MoveDown(c.Party);
                else if (TradeContext.MemberPick - i is var m && m != c.Party.CurrentIndex)
                {
                    // The mouse (ours): a click on a name above the current member moves it up one, below down one.
                    if (m < c.Party.CurrentIndex)
                        CampParty.MoveUp(c.Party);
                    else
                        CampParty.MoveDown(c.Party);
                }
                c.Trade.RosterDrawn(); // 0x1902B / 0x1904F: the party list after Home / End in either mode
                continue;
            }
            char k = i >= 0 && i < keys.Length ? keys[i] : 'E';
            if (k is 'P' or 'S')
            {
                mode = mode == 0 ? 1 : 0;
                if (mode == 1 && c.Party.Current is { } who)
                    Say(c, who, c.Text[Msg.HasBeenSelected], pause: false);
                else
                    c.Dialog.Text.Clear();
                continue;
            }
            c.Dialog.Text.Clear();
            return;
        }
    }

    /// <summary>
    /// Drop (0x19116): the only member → the quit question (Yes quits). Else the leaving message and the drop question: Yes →
    /// the farewell (enabled, 0x10D ≠ 0) or the other message, and the member leaves (<see cref="CampParty.Drop"/>);
    /// No → the relief message.
    /// </summary>
    public static void Drop(CampContext c)
    {
        if (c.Party.Current is not { } who)
            return;
        if (c.Party.Members.Count == 1)
        {
            if (c.Dialog.YesNo(c.Text[Msg.QuitToDosDrop], 14))
                c.Quit?.Invoke();
            return;
        }
        Say(c, who, c.Text[Msg.WillBeGone], pause: false);
        if (c.Dialog.YesNo(c.Text[Msg.DropFromParty], 14)) // 0x1914E / 0x191A9: 14
        {
            Say(c, who, c.Text[CampParty.LeavesWillingly(who) ? Msg.BidsFarewell : Msg.DumpedInDitch]);
            CampParty.Drop(c.Party, c.Memory);
            c.Trade.RosterDrawn(); // 0x19234: the party list after the member left
        }
        else if (!c.Sotsb || CampParty.LeavesWillingly(who)) // SotSB tpov_00e1:1c53: only a member in play (0x1A7) sighs
            Say(c, who, c.Text[Msg.SighOfRelief]);
        c.Dialog.Text.Clear();
    }

    /// <summary>Speed (0x192C8; every game's): the shell's speed menu (<see cref="ShellAlter.Speed"/>) on the memory's speed
    /// cell, the speed line on row 18 (<see cref="ShowSpeed"/>).</summary>
    public static void Speed(CampContext c) => ShellAlter.Speed(c.Dialog, SpeedRule.Memory(c.Memory), speed => ShowSpeed(c, speed));

    /// <summary>The speed line on row 18 (0x192C8's): the program's words and the speed, in 10.</summary>
    public static void ShowSpeed(CampContext c, int speed)
    {
        c.Dialog.Text.Clear();
        c.Dialog.Text.Put(18, 1, c.Text[Msg.GameSpeedIs] + speed.ToString(CultureInfo.InvariantCulture) + c.Text[Msg.SpeedRange], 10);
    }
}
