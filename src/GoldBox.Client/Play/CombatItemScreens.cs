using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// A character screen a fight opens over the whole frame: View (GAME.OVR 0x21AED), Items (0x21F32, also the menu's
/// Use) and the money drop (0x234E1). Fixed texts, an optional list of rows, the menu on row 24
/// (<see cref="PageRequest"/>). The logic thread fills it; the combat screen draws it while it is set.
/// </summary>
public sealed class CombatPage
{
    /// <summary>Fixed texts: column, row, text, EGA colour.</summary>
    public List<(int Col, int Row, string Text, byte Colour)> Texts { get; } = [];
    /// <summary>The braid's horizontal lines (rows); columns 0 and 39 always. DOSBox-X: Items 0, 2, 23; View 0, 23.</summary>
    public IReadOnlyList<int> FrameRows { get; init; } = [0, 23];
    /// <summary>
    /// The combat palette (EGA 0 and 8 swapped) stays on: the Items screen opened by the menu's Use is dark grey; View
    /// restores the normal palette on entry (0x21AFB → 0x3083F) and swaps again on exit (0x21D4A → 0x3081D), so View
    /// and its Items are black.
    /// </summary>
    public bool Grey { get; init; }
    /// <summary>The rows to pick from (none on the View page).</summary>
    public IReadOnlyList<string> Rows { get; init; } = [];
    public int RowCol { get; init; } = 1;
    public int FirstRow { get; init; } = 5;
    public int LastRow { get; init; } = 22;
    public int Selected { get; set; }
    /// <summary>The selected row is drawn white; false while a question is up (DOSBox-X: every row green then).</summary>
    public bool ShowSelection { get; set; } = true;
    /// <summary>The row for the Client's pad / mouse hint and number buttons (not the program's): a row the page leaves empty.</summary>
    public int HintRow { get; init; } = 22;
    /// <summary>Texts in an Amiga colour (<see cref="GoldBox.Core.Explore.TextFont.DrawAmiga"/>; the Amiga View page's
    /// hit points, <see cref="AmigaView"/>); empty otherwise.</summary>
    public List<(int Col, int Row, string Text, int AmigaColour)> AmigaTexts { get; } = [];
    /// <summary>The portrait window's head and body pictures (the Amiga View page, <see cref="AmigaView"/>), or null.</summary>
    public (int Head, int Body)? Portrait { get; init; }
    /// <summary>The box (1, 21)–(38, 22) as a text window drew it (0x21DAA's scribe warning: the name in its colour,
    /// the warning printed after it), drawn as its runs; null when none.</summary>
    public TextWindow? Box { get; set; }

    /// <summary>
    /// Under the Amiga pages, the list window's cells as the list routine drew them (<see cref="TextWindow.ListRows"/>),
    /// carried from the page before while the frame was not drawn again: its <see cref="TextWindow.FrameSpill"/> is the
    /// rows' pass-2 pixels left on the frame column x 312 (FS-UAE s71). Null under DOS art.
    /// </summary>
    public TextWindow? ListCells { get; set; }
}

/// <summary>The Items page of 0x21F32 (a fight's Use and every View's Items: the party menu, hall, camp, shop, temple,
/// loot) and its words.</summary>
public static class ItemsPages
{
    /// <summary>SotSB's vault (DS:67E7 = 8): the Items page's Drop word is " Deposit" (<c>tpov_0100:136a</c>). Set by
    /// <see cref="CharacterView.Items"/> around the vault's Items page (the logic thread's).</summary>
    [ThreadStatic] public static bool SotsbDeposit;

    /// <summary>The Items menu's words (0x21F32's strings, unit 0x2103A).</summary>
    public static string Word(CombatText text, ItemsEntry e) => e switch
    {
        ItemsEntry.Ready => text[CombatMsg.ItemsReady].Trim(),
        ItemsEntry.Use => text[CombatMsg.ItemsUse].Trim(),
        ItemsEntry.Trade => text[CombatMsg.ItemsTrade].Trim(),
        ItemsEntry.Drop => (SotsbDeposit ? text[CombatMsg.SotsbItemsDeposit] : text[CombatMsg.ItemsDrop]).Trim(),
        ItemsEntry.Halve => text[CombatMsg.ItemsHalve].Trim(),
        ItemsEntry.Join => text[CombatMsg.ItemsJoin].Trim(),
        ItemsEntry.Sell => text[CombatMsg.ItemsSell].Trim(),
        ItemsEntry.Id => text[CombatMsg.ItemsId].Trim(),
        // The list routine 0x2D669 appends " Exit" (CS:0D94 of its unit, GAME.OVR 0x2D663) when its flag [bp+0x12] is
        // set, as the Items call (0x222B7) and the coin list (0x2369D) set it; the same word as View's.
        _ => text[CombatMsg.ViewExit].Trim(),
    };

    /// <summary>
    /// The Items page (0x221DE–0x2229B), measured on DOSBox-X (s15, Darkstar's darts; s39 the camp's): braid on rows 0,
    /// 2 and 23 and columns 0 and 39; row 1 the name with "'S" in its colour (START 0x23B6) and the title (CS:0EB2)
    /// green at column (name length + 4) (0x2220B); row 3 the heading (CS:0EB8) white; the list window (1,5)–(38,22)
    /// (0x2229B): per item the readied word at column 2 and the item's name at column 7, the selected row white, the
    /// others green. The readied column is the naming routine's (image 0x0FE2 = root:0fe2 with show-ready, called per
    /// item at 0x221B6): the code-segment literals " Yes  " / " No   " (root:0fcd / 0fd4, read s173); the Client builds
    /// them from the yes/no menu's words ("Yes No", GAME.OVR 0x2D979), the same cells (DOS's glyphs upper case, the
    /// Amiga's as stored). The "'S" is the name routine's (root:23b6, the "START 0x1816" of older notes: START numbers here are
    /// root − 0xBA0), called with its flag 1 at 0x22206 (read s173), which adds the word just before the routine (CS:0x1813,
    /// read s52). SotSB (a 439-byte record): braid on rows 0 and 23 only (its page's frame
    /// FUN_0000_1ec1, the whole-screen one; DOSBox-X s158).
    /// </summary>
    /// <param name="listCells">The list window of the Items page before (<see cref="CombatPage.ListCells"/>) when the
    /// loop draws only the rows again: hunk 10 +0x5660 draws the frame on entry, after Trade and after a Use of a usable
    /// item (and once after start-up, flag hunk 32 +0x14E3), else only the list routine's rows; null = the frame drawn.</param>
    public static CombatPage Build(CombatText text, EclCharacter c, IReadOnlyList<byte[]> items, Func<byte[], string> itemName,
        int selected, bool grey, TextWindow? listCells = null, Func<byte[], char>? mark = null)
    {
        // Under the Amiga pages the program's own case (AmigaView.Case: its font's lower case differs).
        string T(CombatMsg m) => AmigaView.On ? text.Raw(m) : text[m];
        var yn = T(CombatMsg.YesNo).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string yes = yn.ElementAtOrDefault(0) ?? "YES", no = yn.ElementAtOrDefault(1) ?? "NO";
        // Ours, option WEAPON SETS: the set letter (M, S, F, B) in brackets after the name.
        string Mark(byte[] i) => mark?.Invoke(i) is char m && m != ' ' ? " (" + m + ")" : "";
        var rows = items.Select(i => " " + (i[CombatRules.ItemEquipped] != 0 ? yes : no).PadRight(5) + itemName(i) + Mark(i)).ToList();
        var page = new CombatPage
        {
            // SotSB's page tpov_0100:136a draws the whole-screen frame FUN_0000_1ec1: no braid on row 2 (DOSBox-X s158)
            FrameRows = c.Record.Length == EclCharacter.SotsbRecordSize ? [0, 23] : [0, 2, 23],
            Grey = grey,
            Rows = rows,
            RowCol = 1,
            FirstRow = 5,
            LastRow = 22,
            Selected = Math.Clamp(selected, 0, Math.Max(0, rows.Count - 1)),
        };
        if (AmigaView.On)
        {
            // The Amiga list routine's rows (hunk 13 +0x3006) in the window (1, 5)–(38, 22): a row reaching column 38
            // (the ready column and a 32-character name) leaves its pass-2 pixels on the frame when blanked.
            page.ListCells = listCells ?? new TextWindow(page.RowCol, page.FirstRow, TextWindow.Right, page.LastRow)
            {
                KeepsFrameSpill = true,
            };
            int top = Screens.PageChrome.PageTop(page);
            page.ListCells.ListRows([.. rows.Skip(top).Select(r => (r, TextWindow.ScriptColour))]); // green, colour 10
        }
        string name = AmigaView.Case(c.Name);
        page.Texts.Add((1, 1, name + AmigaView.Case("'s"), CombatSheet.NameColour(c)));
        page.Texts.Add((name.Length + 4, 1, T(CombatMsg.ItemsTitle).Trim(), 10));
        page.Texts.Add((1, 3, T(CombatMsg.ItemsHeading).Trim(), 15));
        if (mark is not null) // ours, option WEAPON SETS: the word a click steps the selected item's mark with
            page.Texts.Add((WeaponSetQol.SetsColumn, 3, WeaponSetQol.SetsWord, 11));
        return page;
    }
}

/// <summary>
/// The menu of a <see cref="CombatPage"/> on row 24: the prompt (colour 13, may be null) and the entries, the program's
/// menu routine style (highlighted entry white, the others with a white hotkey). The answer is a
/// <see cref="ListAnswer"/>: the entry and the selected row; <paramref name="CancelEntry"/> on Escape / B / right click.
/// </summary>
public sealed record PageRequest(IReadOnlyList<string> Entries, string? Prompt, int CancelEntry) : PlayerRequest
{
    /// <summary>The answer's action when a row itself was picked (<see cref="PickRows"/>).</summary>
    public const int RowPicked = -10;

    /// <summary>Return / A / a click on the selected row picks the row (the coin list), not the highlighted entry.</summary>
    public bool PickRows { get; init; }

    /// <summary>Ours, option WEAPON SETS: the Items page takes the mark keys (M, F, the pad's L3, a click on SETS).</summary>
    public bool WeaponMarks { get; init; }

    /// <summary>Ours, option WEAPON SETS: the fight's View page row of the other set's weapon (FIRE / MELEE, row 19); a
    /// click on it answers <see cref="WeaponSetQol.SwapSetAction"/> (that set readied, free as the in-fight Ready).
    /// Null: no such line.</summary>
    public int? SwapRow { get; init; }

    /// <summary>
    /// The menu is the program's menu routine 0x2CC8C called directly (View's): it opens on the shared cell
    /// (<see cref="MenuHighlight"/>). Otherwise the page is the item list routine 0x2D669 (the Items page, the coin
    /// list), which stores 1 in the cell on entry (0x2D6B9), so it opens on its first entry. Both leave the cell where
    /// their menu ends (0x2D669 runs its menu through 0x2CC8C).
    /// </summary>
    public bool SharedHighlight { get; init; }

    /// <summary>The entry lit when the page opens (0-based), when the program's cell holds one: SotSB's item list menu
    /// <c>tpov_016b:13ee</c> leaves DS:8A61 alone (PoR's 0x2D669 stores 1), so the turn menu's U (DS:8A61 = 2) opens on
    /// Use and the page reopens on the last entry taken. Null: the list routine's own start.</summary>
    public int? StartEntry { get; init; }
}

public sealed partial class CombatChooser
{
    /// <summary>The program's texts and item words (the Client's resources; our wordings until loaded).</summary>
    public Func<ClientResources> Resources { get; set; } = () => new ClientResources();

    /// <summary>The menu whose View / Use is open (the aim of an item's spell goes through it).</summary>
    private FightMenu? _menu;

    /// <summary>Tests: the menu whose View is open (set by the fight menu's choice in play).</summary>
    internal FightMenu? OpenMenu { set => _menu = value; }
    /// <summary>Items was opened from View (black page), not from the menu's Use (grey).</summary>
    private bool _fromView;

    /// <summary>SotSB: the Items page's lit entry (DS:8A61) where its last menu ended.</summary>
    private int _sotsbItemsLit;
    /// <summary>The Items list's row (DOSBox-X: it stays where it was between choices).</summary>
    private int _itemRow;
    /// <summary>The cast already announced by the spell list (skipped once by <see cref="Announce"/>).</summary>
    private (EclCharacter Caster, int Spell)? _announced;

    private bool Detect => View.Fight?.List.Any(m => m[FightRules.Hostile] == 0 && m.HasEffect(5)) ?? false;

    private string ItemName(byte[] item) =>
        AmigaView.Case(ItemNames.Compose(item, Resources().ItemWord, Detect, Resources().CotabItemNames, Resources().SotsbItemNames).Trim());

    private string SpellLabel(int spell) =>
        AmigaView.Case(SpellName(spell) ?? "SPELL " + spell.ToString(CultureInfo.InvariantCulture));   // the Amiga draws the stored case

    /// <summary>
    /// The memorised list (0x239D6 kind 0, as the camp's: camp.md "Spell lists"): each slot 0x17–0x2B with a byte
    /// 1..0x7F in slot order, every one (camp-only spells too: 0x14C0F refuses those after the pick), a level heading
    /// (a label) before a spell whose level differs from the one before. Ids: 0 on a heading.
    /// </summary>
    private (List<string> Rows, List<int> Ids, HashSet<int> Labels) MemorisedList(EclCharacter c, Fight? fight)
    {
        var table = (fight?.Spells as FightSpells)?.Table;
        var rows = new List<string>();
        var ids = new List<int>();
        var labels = new HashSet<int>();
        int last = 0;
        for (int i = 0; i < FightItemScreens.SpellSlots; i++)
        {
            int s = c[FightItemScreens.Spells + i];
            if (s is 0 or >= 0x80)
                continue;
            int level = table is { } t && s <= 67 ? t[s].Level : 0;
            if (level != last)
            {
                labels.Add(rows.Count);
                rows.Add(AmigaView.Case(Resources().LevelName(level) ?? "LEVEL " + level.ToString(CultureInfo.InvariantCulture)));
                ids.Add(0);
                last = level;
            }
            rows.Add("  " + SpellLabel(s));
            ids.Add(s);
        }
        return (rows, ids, labels);
    }

    /// <summary>
    /// Curse's Cast list (<c>tpov_00af:347c</c> → <c>tpov_00c2:0a74</c> mode 0, docs/re/cotab-spells.md section 4): the rows of
    /// <see cref="FightSpells.CotabCastList"/> (castable memorised spells by level, each once), each built by the row
    /// routine <c>:05b9</c> as "  " (CS:05B1) + the spell's name (DS:27BF + 41·id) and, for a count above 1, " (" (CS:05B4)
    /// + the count + ")" (CS:05B7); then the heading pass (<see cref="FightSpells.CotabListHeadings(IReadOnlyList{int})"/>,
    /// the headings DS:0877 + 41·level). Ids: 0 on a heading.
    /// </summary>
    private (List<string> Rows, List<int> Ids, HashSet<int> Labels) CotabCastRows(EclCharacter c, FightSpells spells)
    {
        var list = spells.CotabCastList(c, spells.InCombat);
        var headings = spells.CotabListHeadings([.. list.Select(r => r.Id)]);
        var rows = new List<string>();
        var ids = new List<int>();
        var labels = new HashSet<int>();
        int h = 0;
        for (int i = 0; i < list.Count; i++)
        {
            for (; h < headings.Count && headings[h].Before == i; h++)
            {
                labels.Add(rows.Count);
                int level = headings[h].Level;
                rows.Add(AmigaView.Case(Resources().LevelName(level) ?? "LEVEL " + level.ToString(CultureInfo.InvariantCulture)));
                ids.Add(0);
            }
            var (id, count) = list[i];
            rows.Add("  " + SpellLabel(id) + (count > 1 ? " (" + count.ToString(CultureInfo.InvariantCulture) + ")" : ""));
            ids.Add(id);
        }
        return (rows, ids, labels);
    }

    /// <summary>The spell list's paging (0x270A2: rows 5–22) for a menu line of <paramref name="actions"/> ending in Exit.</summary>
    private ListPaging SpellPaging(int actions) => SpellLists.Paging(Text, memorize: false, wordsAt: actions - 1);

    // ---- Messages of the fight (display hooks) ----------------------------------------------------------------------

    /// <summary>
    /// The cast message (0x27D48 → 0x2A332, read s18, s19): in a fight, START 0x16EC writes the caster and the "casts a
    /// spell" words into the panel from row 10 with its pause (pause flag 1 at 0x2A36B) and clears them; then row 23 is
    /// cleared and "Spell:" with the spell's name is written there in green (it stays while the spell's results are
    /// shown; DOSBox-X s18: the AI's Hold Person and Magic Missile). PoD's announce <c>tpov_00bb:6cf9</c>(caster, text,
    /// spell) in a fight (DS:880C = 5) is the same: <c>tpov_00ec:1b08</c>(caster, CS:6CE4 "Casts a Spell", pause 1, row 10)
    /// (its text argument unused there), row 23 cleared (<c>root:1637</c>(0, 23, 39, 23)), "Spell:" (CS:6CF2) and the
    /// name DS:53CD + 0x23·spell at (0, 23) in colour 10 (<c>root:4b44</c>), no pause (read s185).
    /// </summary>
    private void SayCast(EclCharacter caster, int spell)
    {
        View.StatusLine = null;
        Say(caster, Text[CombatMsg.CastsASpell]);
        View.StatusLine = Text[CombatMsg.SpellLabel].Trim() + SpellLabel(spell);
    }

    /// <summary><see cref="FightSpells.Announce"/>: every cast not from an item (the AI's included).</summary>
    private void Announce(EclCharacter caster, int spell)
    {
        if (_announced is { } a && ReferenceEquals(a.Caster, caster) && a.Spell == spell)
        {
            _announced = null;
            return;
        }
        SayCast(caster, spell);
    }

    /// <summary>
    /// <see cref="FightSpells.ItemUsed"/> (0x22B58–0x22BF2 in a fight): the panel message (START 0x16EC from row 10:
    /// the user and the uses-an-item words, pause flag 0), then row 23 "Item:" in green with the item's name at column 5
    /// (0x76B6, 0x0FE2), then the pause (0x7E4E) and the message rows cleared (START 0x2383). The label stays on row 23
    /// through the cast that follows, until the cast's end clears the row (as the spell label; DOSBox-X s69: the AI's
    /// wand, the label drawn after the words and kept through the damage and image messages).
    /// START 0x16EC = root:228c (read s173): in a fight the rows (23, row)–(38, 21) blanked, the name alone at (23, row)
    /// (root:23b6, flag 0), the words word-wrapped by root:77f8 into (23, row + 1)–(38, 21) in colour 10, then with the
    /// pause flag PauseOnly and the clear; as <c>PrintCreatureMessage</c> does.
    /// </summary>
    private void ItemUsed(EclCharacter user, byte[] item)
    {
        View.Page = null;
        View.Mode = CombatMode.Watch;
        PrintCreatureMessage(user, Text[CombatMsg.UsesAnItem], CombatView.MessageTop, false);
        View.StatusLine = Text[CombatMsg.ItemLabel] + ItemName(item);
        Pause(MessageMs);
        ClearMessageWindow();
    }

    /// <summary>The AI's cast begins, or a spell routine shows a direct or animated creature message.</summary>
    internal void SpellEvent(EclCharacter who, int spell, EffectEvent e)
    {
        if (e == EffectEvent.SpellAborted)
        {
            // PoR DOS 0x27EF2 (read s173): the player's yes and an AI / Quick caster's failed pick both show 0x27C2A
            // through START 0x2233 (see ConfirmAbortSpell)
            if (PorDos)
                PageSay(Text[CombatMsg.SpellAborted].Trim());
            return;
        }
        if (View.Fight?.Spells is FightSpells { PodLineText: { } podLine } podSpells)
        {
            // a PoD spell routine's own line tpov_00ec:1b08(creature, text, 10, pause) (s188 lane T)
            HandlerMessage(who, Text.Effect(podLine), CombatView.MessageTop, podSpells.PodLinePause);
            return;
        }
        if (e == EffectEvent.BeginsCasting)
        {
            Say(who, Text[CombatMsg.BeginsCasting]);
            return;
        }
        if (e == EffectEvent.SpellTeleported)
        {
            // Curse's Dimension Door tpov_00c2:4931: the caster placed, ScrollView(its square, delta 0, centre)
            // (tpov_0121:09dd), then tpov_00ed:1788(caster, CS:4927, row 10, pause 1)
            if (View.Fight?.Map is { } m)
            {
                var (x, y) = m.Position(who);
                View.Scroll(x, y, 0);
            }
            Say(who, Text.Effect(EffectTexts.CotabTeleports));
            return;
        }
        if (e == EffectEvent.SpellDeadlyCloudFormed && View.Fight?.Spells is FightSpells ck)
        {
            // Curse's Cloud Kill tpov_00c2:4f95: the cells already hold 0x1C; tpov_00ed:1788(caster, CS:4F7B, row 10,
            // pause 0) over the ground the screen still shows, then ScrollView(aim, 255, centre) draws the cloud, the
            // game-speed delay (root:57f9) and the clear (tpov_00ed:186f)
            CloudMessage(who, Text.Effect(EffectTexts.CotabDeadlyCloud), ck.Effects.CotabClouds2.LastOrDefault(),
                CotabCloud.Cells2, ck.Aim);
            return;
        }
        if (e == EffectEvent.Healed && spell == 3)
        {
            Say(who, HealedWords(who)); // Cure Light Wounds 0x28083 → START 0x2EEA (0x280B7): no list in a fight
            return;
        }
        if (CombatText.SpellMessage(e) is not { } message)
            return;
        string text = Text[message.Text];
        if (message.Animated)
            ShowHit(who, text, effect: true);
        else if (e == EffectEvent.SpellCloudFormed && View.Fight?.Spells is FightSpells { Cotab: true } sc)
            // Curse's Stinking Cloud tpov_00c2:27eb prints CS:27D3 (GAME.OVR 0x30788): Curse's catalogue gives that string PoR's
            // key CombatMsg.SpellCloudFormed (the same job, its own bytes), so the line is Curse's own.
            CloudMessage(who, text, sc.Effects.CotabClouds.LastOrDefault(), CotabCloud.Cells1, sc.Aim);
        else if (e == EffectEvent.SpellCloudFormed && View.Fight?.Spells is FightSpells spells)
        {
            View.Page = null;
            View.Mode = CombatMode.Watch;
            // 0x28EEC: the message comes before the map's redraw (0x28EFF), so the screen still shows the ground the
            // cloud covered while it types (DOSBox-X s69: Darkstar's cloud on Bakshi's square).
            // A cell already held keeps what the screen shows (s71). In PoR none is held here: handler 40 runs only at
            // a cloud's time-out, whose round redraw follows, and 0x28B29 adds its record with the plain add 0x2BD3C, so
            // a second cloud of the same caster leaves the first standing (s72, DOSBox-X: a cell of the older cloud
            // under the new one shows the cloud through the message, as here).
            if (spells.Effects.Clouds.LastOrDefault() is { } cloud)
                foreach (int i in Enumerable.Range(1, 4).Where(i => cloud.Used[i]))
                    (View.HeldGround ??= []).TryAdd(cloud.Cell(i), cloud.Shown[i]);
            PrintCreatureMessage(who, text, CombatView.MessageTop, false);
            View.HeldGround = null;
            View.Scroll(spells.Aim.X, spells.Aim.Y, 255);
            Pause(MessageMs);
            ClearMessageWindow();
        }
        else
            Say(who, text);
    }

    /// <summary>
    /// Curse's cloud lines (Stinking Cloud, Cloud Kill): the line under the caster's name from row 10 with no pause while
    /// the cloud's cells still show the ground they had (<see cref="CotabCloud.Shown"/>), then the view rebuilt on the
    /// aimed square (ScrollView(aim, 255, centre)), the game-speed pause and rows 10–21 cleared.
    /// </summary>
    private void CloudMessage(EclCharacter who, string text, CotabCloud? cloud, int[] cells, (int X, int Y) aim)
    {
        View.Page = null;
        View.Mode = CombatMode.Watch;
        if (cloud is not null)
            for (int i = 1; i < cells.Length; i++)
                if (cloud.Used[i])
                    (View.HeldGround ??= []).TryAdd(cloud.Cell(cells, i), cloud.Shown[i]);
        PrintCreatureMessage(who, text, CombatView.MessageTop, false);
        View.HeldGround = null;
        View.Scroll(aim.X, aim.Y, 255);
        Pause(MessageMs);
        ClearMessageWindow();
    }

    /// <summary>
    /// The monster AI's messages (0xABC0–0xBC8C). The key check's (0xBB81): Alt-M's (0xBBD7 / 0xBBED) and Alt-X's
    /// (0x1638E) go through START 0x1693 on row 24. The others are START 0x16EC(creature, text, row 10, pause 1): the
    /// name, the text typed from row 11, the game-speed pause, rows 10–21 cleared: the panic message (0xACC1) and the
    /// forced flee (0xBCF0). The surrender goes through the status change 0x2BDF0, which first scrolls the view to the
    /// creature with delta 3 and no cursor box (0x319D2(creature, 3, 0) at 0x2BE31), then shows the same message.
    /// </summary>
    internal void AiSays(EclCharacter who, AiMessage m)
    {
        if (m is AiMessage.QuickMagicOn or AiMessage.QuickMagicOff or AiMessage.GodsIntervene)
        {
            PageSay(Text[m switch
            {
                AiMessage.QuickMagicOn => CombatMsg.AiMagicOn,
                AiMessage.QuickMagicOff => CombatMsg.AiMagicOff,
                _ => CombatMsg.GodsIntervene,
            }]);
            return;
        }
        var word = m switch
        {
            AiMessage.FleesInPanic => CombatMsg.FleesInPanic,
            AiMessage.GodsIntervene => CombatMsg.GodsIntervene,
            AiMessage.ForcedToFlee => CombatMsg.ForcedToFlee,
            AiMessage.Surrenders => CombatMsg.Surrenders,
            AiMessage.Bandaged => CombatMsg.IsBandaged, // Curse tpov_00ed:335f: the bandaged creature, row 10
            AiMessage.QuickMagicOn => CombatMsg.AiMagicOn,
            _ => CombatMsg.AiMagicOff,
        };
        if (m == AiMessage.Surrenders)
            StatusChangeScroll(who);
        Say(who, Text[word]);
    }

    /// <summary>0x2BDF0's first step (0x2BE31): 0x319D2(creature, 3, 0), ScrollView on its square, delta 3, cursor off.</summary>
    private void StatusChangeScroll(EclCharacter who)
    {
        if (Square(who) is { } p)
            View.Scroll(p.X, p.Y, 3);
    }

    // ---- IItemScreenChooser: View (0x21AED) -------------------------------------------------------------------------

    /// <summary>
    /// The View page (0x21084, <see cref="CombatSheet"/>): braid on rows 0 and 23, black, the program's layout, and the
    /// menu "View:" with the program's entries on row 24.
    /// </summary>
    private CombatPage ViewPage(EclCharacter c)
    {
        // The sheet leaves rows 13–14, 16 and 19 empty: the Client's hint goes on 19, or on 16 when the WEAPON SETS
        // line (the other set's weapon) takes 19.
        // Under the Amiga art the Amiga's page (AmigaView: name row, hit points' colours, the portrait window).
        byte[]? weapon = null, armour = null;
        if (View.Fight is { } fight)
        {
            var eq = FightRules.Equipment(c, fight.Items);
            weapon = eq[FightRules.SlotWeapon];
            armour = eq[FightRules.SlotBodyArmour];
        }
        var spare = WeaponSetQol.Spare(c, weapon, View.Fight?.Items);
        _viewSwapRow = spare is null ? null : CombatSheet.SpareRow;
        var page = new CombatPage { FrameRows = [0, 23], HintRow = spare is null ? 19 : 16, Portrait = AmigaView.Portrait(c, PortraitsOn()) };
        page.Texts.AddRange(AmigaView.Sheet(CombatSheet.Build(Resources(), c, weapon, armour,
            i => AmigaView.Case(ItemNames.Compose(i, Resources().ItemWord, Detect, Resources().CotabItemNames, Resources().SotsbItemNames).Trim()),
            spare), c, page.AmigaTexts));
        return page;
    }

    /// <summary>The row of the View page's WEAPON SETS line drawn last (null: none).</summary>
    private int? _viewSwapRow;

    private string ViewWord(ViewEntry e) => e == ViewEntry.Rename ? AmigaView.RenameWord ?? "RENAME" : Text[e switch
    {
        ViewEntry.Items => CombatMsg.ViewItems,
        ViewEntry.Spells => CombatMsg.ViewSpells,
        ViewEntry.Trade => CombatMsg.ViewTrade,
        ViewEntry.Drop => CombatMsg.ViewDrop,
        ViewEntry.Heal => CombatMsg.ViewHeal,
        ViewEntry.Cure => CombatMsg.ViewCure,
        _ => CombatMsg.ViewExit,
    }].Trim();

    /// <summary>The portraits flag (DS:49F5 bit 0; the Amiga's hunk 32 +0xBC) for the Amiga View page's portrait.</summary>
    public Func<bool> PortraitsOn { get; set; } = () => false;

    /// <summary>
    /// The View page drawn last and the choice made on it: after Drop the View loop does not draw the page again, it
    /// clears and rewrites the money lines only (0x21547: the box (12, 7)–(26, 14)), so the other texts keep the values
    /// they had (FightItemScreens.RedrawsViewPage).
    /// </summary>
    private (EclCharacter C, CombatPage Page, ViewEntry Pick)? _lastView;

    /// <summary>The money box 0x21547 clears before it writes the money lines (columns 12–26, rows 7–14).</summary>
    private static bool InMoneyBox(int col, int row) => col is >= 12 and <= 26 && row is >= 7 and <= 14;

    /// <summary>The View page after a choice that does not redraw it: the old texts, the money lines new.</summary>
    private CombatPage MoneyRedrawn(EclCharacter c, CombatPage old)
    {
        var page = new CombatPage { FrameRows = old.FrameRows, HintRow = old.HintRow, Portrait = old.Portrait };
        page.AmigaTexts.AddRange(old.AmigaTexts);
        page.Texts.AddRange(old.Texts.Where(t => !InMoneyBox(t.Col, t.Row)));
        page.Texts.AddRange(ViewPage(c).Texts.Where(t => InMoneyBox(t.Col, t.Row)));
        return page;
    }

    public ViewEntry ChooseView(EclCharacter c, IReadOnlyList<ViewEntry> entries)
    {
        _fromView = true;
        _itemRow = 0;
        bool redraw = !(_lastView is { } last && ReferenceEquals(last.C, c) && !FightItemScreens.RedrawsViewPage(last.Pick));
        while (true)
        {
            View.Page = redraw || _lastView is not { } prev ? ViewPage(c) : prev.Pick == ViewEntry.Drop ? MoneyRedrawn(c, prev.Page) : prev.Page;
            redraw = true;
            View.Mode = CombatMode.Page;
            var shownEntries = AmigaView.Entries(entries, c);
            int exit = shownEntries.Count - 1;
            // Curse's View (tpov_00af:0b70) has an empty prompt (tpov_00af:0b04, length 0).
            string prompt = View.Fight?.Program == FightProgram.Cotab ? "" : Text[CombatMsg.ViewPrompt].Trim();
            var a = Ask(new PageRequest([.. shownEntries.Select(ViewWord)], prompt, exit) { SharedHighlight = true, SwapRow = _viewSwapRow }) as ListAnswer;
            if (a is { Action: WeaponSetQol.SwapSetAction })
            {
                // Ours, option WEAPON SETS: a click on the other set's line readies that set (the swap FIRE and Aim
                // make, free as the in-fight Ready); the page is drawn again with the sets changed over.
                SwapSets(c);
                _lastView = null;
                continue;
            }
            var pick = a is { Action: >= 0 } && a.Action < shownEntries.Count ? shownEntries[a.Action] : ViewEntry.Exit;
            _lastView = pick == ViewEntry.Exit ? null : (c, View.Page!, pick);
            if (pick == ViewEntry.Rename)
            {
                // The Amiga's Rename (AmigaView): the requester, then the same page (R draws nothing again).
                if (Ask(new TextRequest(AmigaView.RenamePrompt(c), false, AmigaView.RenameLength) { KeepsCase = true }) is string name)
                    c.Name = name;
                redraw = false;
                continue;
            }
            if (pick != ViewEntry.Spells)
                return pick;
            // Spells (0x239D6 in show mode): the memorised list; nothing changes, the View menu comes back. S is a
            // redraw key: the page is drawn again, with its recalculation (0x21642 → START 0x1758).
            ShowMemorised(c);
            View.Fight?.RecalculateStats(c);
        }
    }

    /// <summary>
    /// Ours, option WEAPON SETS: the set not in hand readied (the missile set when the melee set is in hand, else the
    /// melee set), through the fight menu's <see cref="WeaponSets"/> (its refusals are Ready's own messages).
    /// </summary>
    private void SwapSets(EclCharacter c)
    {
        if (View.Fight is not { } fight || _menu?.WeaponSets is not { } ws)
            return;
        if (WeaponSets.MissileInHand(fight.Items, c))
            ws.ReadyMelee(fight, c);
        else
            ws.ReadyMissile(fight, c);
    }

    /// <summary>
    /// The memorised spells (0x239D6 kind 0, action 0: no prompt, no action word) as a list page: the memorised list
    /// in the list routine's window with Next / Prev and Exit (P, s30), on the list's own screen (no prompt: the menu
    /// line starts with " Next" / " Exit" at column 1; D s33).
    /// </summary>
    private void ShowMemorised(EclCharacter c)
    {
        // Curse: tpov_00af:347c(kind 0) → tpov_00c2:0a74(0), the Cast list's rows (CotabCastRows).
        var (rows, _, labels) = View.Fight?.Spells is FightSpells { Cotab: true } cotab
            ? CotabCastRows(c, cotab)
            : MemorisedList(c, View.Fight);
        View.Page = null;
        View.Mode = CombatMode.Spell;
        Ask(new ListRequest([new ListLine(Name(c), NameColour(c))], rows, [ViewWord(ViewEntry.Exit)], 0, FirstRow: SpellLists.FirstRow)
        {
            Labels = labels,
            Paging = SpellPaging(1),
            Spell = SpellLists.Layout(c, Resources().Texts, Msg.InMemory, prompt: false),
        });
    }

    // ---- Items (0x21F32) --------------------------------------------------------------------------------------------

    private string ItemsWord(ItemsEntry e) => ItemsPages.Word(Text, e);

    /// <summary>The Items page shown last (its list cells are carried while it is still the page on screen).</summary>
    private CombatPage? _itemsShown;

    // The loop of hunk 10 +0x5660 draws only the rows again while the page stays up (Ready, Drop, Halve, Join); after
    // Exit, the use of a usable item or anything that put another page up, the frame is drawn again.
    private CombatPage ItemsPage(EclCharacter c, IReadOnlyList<byte[]> items) =>
        ItemsPages.Build(Text, c, items, ItemName, _itemRow, grey: !_fromView,
            View.Page is { } shown && ReferenceEquals(shown, _itemsShown) ? shown.ListCells : null,
            WeaponSetQol.On ? it => WeaponSetQol.MarkLetter(c, it, View.Fight?.Items) : null);

    public ItemChoice ChooseItem(EclCharacter c, IReadOnlyList<ItemsEntry> entries, IReadOnlyList<byte[]> items)
    {
        int exit = entries.Count - 1;
        ListAnswer? a;
        while (true)
        {
            bool entering = _itemsShown is null;
            var page = _itemsShown = ItemsPage(c, items);
            View.Page = page;
            View.Mode = CombatMode.Page;
            // SotSB (tpov_00c9 turn menu U: DS:8A61 = 2; View's I leaves 1): the shared cell, not reset by 13ee
            int? start = View.Fight?.Sotsb == true ? entering ? (_fromView ? 0 : 1) : _sotsbItemsLit : null;
            a = Ask(new PageRequest([.. entries.Select(ItemsWord)], null, exit) { WeaponMarks = WeaponSetQol.On, StartEntry = start }) as ListAnswer;
            if (a is { Action: >= 0 })
                _sotsbItemsLit = a.Action;
            // Ours, option WEAPON SETS: a mark (M, F, L3, a click on SETS) changes no rule byte; the page again.
            if (a is null || !WeaponSetQol.IsMarkAction(a.Action))
                break;
            _itemRow = a.Row;
            if (a.Row >= 0 && a.Row < items.Count && View.Fight is { } wf)
                WeaponSetQol.Apply(c, items[a.Row], a.Action, wf.Items);
        }
        if (a is null || a.Action < 0 || a.Action >= entries.Count)
        {
            _itemsShown = null; // the next visit draws the frame again
            return new ItemChoice(ItemsEntry.Exit, null);
        }
        _itemRow = a.Row;
        var item = a.Row >= 0 && a.Row < items.Count ? items[a.Row] : null;
        // hunk 10 +0x5660 draws the frame again after Exit and after the Use of a readied usable item.
        if (entries[a.Action] == ItemsEntry.Exit || entries[a.Action] == ItemsEntry.Use && item is not null
            && item[CombatRules.ItemEquipped] != 0 && (View.Fight is not { } f || FightSpells.IsUsable(f.Items, item)))
            _itemsShown = null;
        return new ItemChoice(entries[a.Action], item);
    }

    /// <summary>
    /// "Drop it?" (0x223C6–0x22419): the warning naming the item (lost for good) printed in the box from row 21 in colour
    /// 14 (the Amiga page's pen 24: FS-UAE s69), the question on row 24 (DOSBox-X: No highlighted, every list row green
    /// while it is up).
    /// </summary>
    public bool ConfirmDrop(EclCharacter c, byte[] item)
    {
        var page = View.Page;
        if (page is not null)
        {
            // START 0x77F8 in the box (1, 21)–(38, 22), as the camp's page (CharacterView): printed, its word wrap, typed
            // per character while DS:4A00 is set (DOSBox-X s69: the fight's Drop types it as the panel's texts do).
            var box = new TextWindow { Typed = TypeDelay, WordTyped = WordDelay };
            page.Box = box;
            page.ShowSelection = false;
            box.PrintIn(1, 21, 38, 22, Text[CombatMsg.Your] + ItemName(item) + " " + Text[CombatMsg.GoneForever].Trim(), true,
                AmigaView.ItemBoxPen is int pen ? (byte)pen : (byte)14);
        }
        bool yes = AskYesNo(Text[CombatMsg.DropIt], 1);
        if (page is not null)
        {
            page.Box = null;
            page.ShowSelection = true;
        }
        return yes;
    }

    /// <summary>
    /// 0x21E70 (in 0x21DAA, the routine the camp's Items page runs too: <see cref="CharacterView"/>): the scroll was to be
    /// scribed from: the name in its colour at (1, 21) (START 0x23B6), the warning printed in the box (1, 21)–(38, 22)
    /// from column name length + 2 in colour 14 (the Amiga page's pen 24), the question on row 24. FS-UAE s69: the
    /// fight's Drop of such a scroll shows it so on the Amiga (name green, the warning red after two blanks); s42 saw the
    /// same in DOSBox-X from the shop's Sell.
    /// </summary>
    public bool ConfirmLoseScroll(EclCharacter c, byte[] scroll)
    {
        var page = View.Page;
        if (page is not null)
        {
            // The name at once (START 0x23B6), the warning through START 0x77F8: typed per character while DS:4A00 is set
            // (DOSBox-X s69, Darkstar's flagged scroll in save D's goblin fight).
            var box = new TextWindow { Typed = TypeDelay, WordTyped = WordDelay };
            page.Box = box;
            page.ShowSelection = false;
            string name = Name(c);
            box.Put(21, 1, name, NameColour(c));
            box.MoveTo(1 + name.Length + 1, 21);
            box.PrintIn(1, 21, 38, 22, Text[CombatMsg.ScribeWarning], false, AmigaView.ItemBoxPen is int pen ? (byte)pen : (byte)14);
        }
        bool yes = AskYesNo(Text[CombatMsg.OkayToLose], 1);
        if (page is not null)
        {
            page.Box = null;
            page.ShowSelection = true;
        }
        return yes;
    }

    /// <summary>The yes/no menu (0x2D979 words) on row 24 with <paramref name="prompt"/>, the screen staying as it is.</summary>
    private bool AskYesNo(string prompt, int highlighted)
    {
        var words = Text.Words(CombatMsg.YesNo);
        if (words.Count < 2)
            words = ["YES", "NO"];
        var mode = View.Mode;
        var r = Ask(new ChoiceRequest(null, words, false, 1) { MenuPrompt = prompt, Selected = highlighted });
        View.Mode = mode;
        return r is 0;
    }

    /// <summary>
    /// A message of the item screens: the program's message routine (START 0x1693: row 24 cleared, the text in green
    /// at column 0, the pause 0x709:0xDBE, row 24 cleared). Ready's (0x2250A) and Halve's (0x228CC) refusals use the
    /// same routine (read s51); Trade, Sell and Id are never offered in a fight.
    /// </summary>
    public void Notice(ItemNotice notice, EclCharacter c, byte[]? item)
    {
        string text = notice switch
        {
            ItemNotice.MustBeReadied => Text[CombatMsg.MustBeReadied],
            ItemNotice.MustBeUnreadied => Text[CombatMsg.MustBeUnreadied],
            ItemNotice.CannotHalve => Text[CombatMsg.CannotHalve],
            ItemNotice.Cursed => Text[CombatMsg.Cursed],
            ItemNotice.WrongClass => Text[CombatMsg.WrongClass],
            ItemNotice.SlotTaken => Text[CombatMsg.AlreadyUsing] + (item is null ? "" : ItemName(item)), // the item in the slot (0x226C4)
            ItemNotice.HandsFull => Text[CombatMsg.HandsFull],
            _ => "NOT IN THIS BUILD YET",
        };
        PageSay(text.Trim());
    }

    /// <summary>START 0x1693 (0x2233): row 24 cleared, the text in green at column 0, the game-speed pause, row 24 cleared.</summary>
    private void PageSay(string text, int? holdMs = null)
    {
        View.MovePrompt = null; // row 24 is cleared, so an AI move prompt there goes
        View.PageMessage = text;
        if (Pauses)
            Ask(new DelayRequest(TimeSpan.FromMilliseconds(holdMs ?? MessageMs)));
        View.PageMessage = null;
    }

    // ---- Drop money (0x234E1) ---------------------------------------------------------------------------------------

    /// <summary>
    /// The coin pick (a coin-type prompt in colour 13, then Exit; DOSBox-X: the sheet's money lines are the list, the
    /// picked one white, the others green) and the amount (an amount question naming the coin, in green on row 24,
    /// digits typed after it). The list rows are the page's money lines (<see cref="CombatSheet.MoneyLine"/>: kinds 6
    /// down to 0; names DS:0FFA + 11·kind). The input 0x24F1D (camp.md "Trade"): digits up to the count held, an empty
    /// answer or Escape 0, which drops nothing, and the coin list comes back.
    /// </summary>
    public (int Kind, ushort Amount)? ChooseCoins(EclCharacter c, IReadOnlyList<int> kinds)
    {
        var r = Resources();
        // The coin pick draws only its list over the page on screen: the View page as View last drew it (its other
        // texts keep their values; DOSBox-X s69: the encumbrance stays as it was after a drop, back on the coin list).
        var page = _lastView is { } lv && ReferenceEquals(lv.C, c) ? lv.Page : ViewPage(c);
        var order = CombatSheet.MoneyKinds(c).Where(kinds.Contains).ToList();
        int width = order.Count == 0 ? 0 : order.Max(k => CombatSheet.CoinName(r, k).Length);
        var coinPage = new CombatPage
        {
            FrameRows = [0, 23],
            HintRow = 19,
            Portrait = page.Portrait,
            // Each row: the name right-aligned to end at column 19, a space, the amount from column 21.
            Rows = [.. order.Select(k => CombatSheet.CoinName(r, k).PadLeft(width) + " " +
                                         FightItemScreens.Coins(c, k).ToString(CultureInfo.InvariantCulture))],
            RowCol = CombatSheet.MoneyNameEnd + 1 - width,
            FirstRow = CombatSheet.MoneyFirstRow,
            LastRow = Math.Max(CombatSheet.MoneyFirstRow, CombatSheet.MoneyFirstRow + order.Count - 1),
        };
        // The sheet without its money lines (the list draws them). Under the Amiga pages the page's own additions stay
        // (FS-UAE s69: the portrait window and the hit points' pen under the coin pick and the amount requester).
        // (The kept page may show a coin kind the drop just emptied: the whole money box 0x21547 clears goes.)
        bool MoneyLine(int col, int row) => InMoneyBox(col, row);
        coinPage.Texts.AddRange(page.Texts.Where(t => !MoneyLine(t.Col, t.Row)));
        coinPage.AmigaTexts.AddRange(page.AmigaTexts.Where(t => !MoneyLine(t.Col, t.Row)));
        View.Page = coinPage;
        View.Mode = CombatMode.Page;
        var a = Ask(new PageRequest([Text[CombatMsg.ViewExit].Trim()], Text[CombatMsg.SelectCoin].Trim() + " ", 0) { PickRows = true }) as ListAnswer;
        if (a is null || a.Action != PageRequest.RowPicked || a.Row < 0 || a.Row >= order.Count)
            return null;
        int kind = CombatSheet.PickedCoin(r, order[a.Row]); // 0x234E1 → 0x2581C
        coinPage.Selected = a.Row;
        string prompt = AmigaView.AmountPrompt(GameText.Cat(GameText.Cat(Text[CombatMsg.HowMuch], CombatSheet.AmountCoinName(r, kind)), Text[CombatMsg.WillYouDrop]));
        var typed = AmigaView.Number(Ask, new TextRequest(prompt, true, AmigaView.AmountLength(AmigaView.On)) { Maximum = FightItemScreens.Coins(c, kind) });
        ushort amount = ushort.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (ushort)0;
        return (kind, amount);
    }

    // ---- Use: scrolls and the aim -----------------------------------------------------------------------------------

    /// <summary>
    /// A scroll's spells: 0x22AC4 → 0x239D6 (kind 2, action 1 Cast; P s30, s38): the list of
    /// <see cref="CampSpells.ScrollList"/> (the scroll identifies itself first; a hidden one lists nothing and the list
    /// returns at once), level headings, a byte above 0x7F marked pending, on the list's own screen as the fight's Cast
    /// (title "Spells on Scroll", the choose-spell prompt, Cast and Exit on row 24, the combat palette; D s38).
    /// </summary>
    public int ChooseScrollSpell(EclCharacter c, byte[] scroll)
    {
        if (((View.Fight?.Spells as FightSpells)?.Table ?? Resources().Spells) is not { } table)
            return 0;
        // Curse: :0912's identification (the dual-class cleric). Curse's item use tpov_00af:2478 lists the scroll through
        // tpov_00af:347c(kind 2, page 1) at :24b9 (DS:72B6 := the scroll) → :0a74 mode 2 → :0912(0).
        // SotSB (tpov_0100:27b6 → tpov_0100:3b5a): tpov_0113:0b3e mode 7 for a bundle, 2 for another scroll, with
        // DS:67E7 = 5 (SotsbScrolls)
        var list = View.Fight?.Spells is FightSpells { Sotsb: true }
            ? CampSpells.SotsbScrollList(table, c, SotsbItemHandler.ScrollListKind(scroll), scroll, Resources().ItemSlot, inFight: true)
            : CampSpells.ScrollList(table, c, scroll, Resources().ItemSlot(scroll), View.Fight?.Spells is FightSpells { Cotab: true });
        if (list.Count == 0)
            return 0;
        var rows = new List<string>();
        var ids = new List<int>();
        var labels = new HashSet<int>();
        foreach (var r in list)
        {
            if (r.HeadingLevel is { } l)
            {
                labels.Add(rows.Count);
                rows.Add(AmigaView.Case(Resources().LevelName(l) ?? "LEVEL " + l.ToString(CultureInfo.InvariantCulture)));
                ids.Add(0);
            }
            rows.Add((r.Pending ? " *" : "  ") + SpellLabel(r.Spell));
            ids.Add(r.Spell);
        }
        var page = View.Page;
        View.Page = null;
        View.Mode = CombatMode.Spell;
        string cast = Word(FightCommand.Cast), exit = Text.Words(CombatMsg.AimCenterExit).ElementAtOrDefault(1) ?? "EXIT";
        var a = Ask(new ListRequest([new ListLine(Name(c), NameColour(c))], rows, [cast, exit], 1, FirstRow: SpellLists.FirstRow)
        {
            RowActions = new HashSet<int> { 0 },
            Labels = labels,
            Paging = SpellPaging(2),
            Spell = SpellLists.Layout(c, Resources().Texts,
                View.Fight?.Spells is FightSpells { Sotsb: true } && SotsbItemHandler.ScrollListKind(scroll) == 7 ? Msg.SotsbInBundle : Msg.OnScroll,
                prompt: true),
            Grey = true,
        }) as ListAnswer;
        View.Page = page;
        View.Mode = CombatMode.Page;
        return a is { Action: 0 } && a.Row >= 0 && a.Row < ids.Count ? ids[a.Row] : 0;
    }

    /// <summary>
    /// The player's aim for an item's spell (0x14611 with ai = 0 → Aim 0x15D53, attack mode 0): the menu's own spell
    /// aim (<see cref="FightMenu.AimSpell"/>) on the combat map. Null when nothing was picked.
    /// </summary>
    public (IReadOnlyList<EclCharacter> Targets, (int X, int Y)? Square)? AimItem(Fight fight, EclCharacter user, int spell)
    {
        if (_menu is not { } menu || !ReferenceEquals(menu.Creature, user))
            return null;
        View.Page = null;
        View.Mode = CombatMode.Menu;
        var (picked, targets, square) = menu.AimSpell(spell);
        return picked ? (targets, square) : null;
    }
}
