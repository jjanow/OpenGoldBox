using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// Lane H2's town screens on the host (s176 lane W2, docs/re/pod-explore.md section 6a, pod-town.md sections 7–10): the
/// temple (<see cref="PodTemple"/>), the treasure screen (<see cref="PodTreasureMaker.TakeItem"/>, <see cref="PodMoney.Take"/>),
/// the Items page entries (<see cref="PodItems"/>: Halve, Join, Sell, Id) and the shop's Take, Pool, Share and Appraise
/// (<see cref="PodMoney"/>, <see cref="PodItems.Appraise"/>). The screens' drawing is the Client's; the menus are the
/// player's.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>The temple's words (PoD <c>tpov_004c:0b3c</c>, DS:316D): Heal 0, View 1, Repair 2, Exit 3.</summary>
    public static readonly string[] TempleWords = ["HEAL", "VIEW", "REPAIR", "EXIT"];

    /// <summary>The Items page's entries (PoD <c>tpov_00aa:1067</c>): the ones wired here are Halve, Join, Sell (in a shop), Id
    /// (in a shop), Ready, Use, Trade; Drop is not ported [?].</summary>
    public static readonly string[] ItemsWords = ["READY", "USE", "TRADE", "DROP", "HALVE", "JOIN", "SELL", "ID", "EXIT"];

    /// <summary>The town hooks of this file (a hook already set stays): the temple, and COMBAT's treasure path: PoD
    /// <c>tpov_0040:11fd</c> with no fight runs the step after combat <c>tpov_004f:145f</c> (<see cref="AfterCombat"/>).</summary>
    public static void AttachTemple(PodHooks hooks, PodProgram? program)
    {
        hooks.Temple ??= g => Temple(g, program);
        hooks.Treasure ??= g => AfterCombat(g, null); // PoD tpov_0040:11fd with no fight (DS:C58A = 0): tpov_004f:145f
    }

    private static string[] Words(PodGame g, string key, string[] fallback)
    {
        var w = Text(g, key, "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return w.Length == fallback.Length ? w : fallback;
    }

    /// <summary>The question in the text window, then PoD's yes / no <c>tpov_0108:2254</c> (<see cref="YesNo(IPodPlayer, string?, byte, IReadOnlyList{string})"/>)
    /// with the caller's lit word (0 Yes DS:5362, 1 No DS:5363); true for Yes.</summary>
    private static bool YesNo(PodGame g, string question, byte lit)
    {
        g.Player.Print(question, true);
        return YesNo(g.Player, null, lit, YesNoWords(g));
    }

    /// <summary>The yes / no line's words (DS:2B64 "Yes No").</summary>
    internal static string[] YesNoWords(PodGame g) =>
        Text(g, "CombatMsg.YesNo", "Yes No").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static int Dice(PodGame g, int sides, int count)
    {
        int t = 0;
        for (int i = 0; i < count; i++)
            t += g.Rng.Next((ushort)sides) + 1;
        return (byte)t;
    }

    // ---- Temple ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// The temple PoD <c>tpov_004c:0b3c</c> (COMBAT with $0014 = 1): DS:880C := 1, the pool cleared, the menu Heal View
    /// Repair Exit on the current member; Heal's list (<c>:062e</c>, eleven spell names, DS:08CC..) runs
    /// <see cref="PodTemple.Run"/>, Repair <see cref="PodTemple.Repair"/>. Free. The calls out: the heal
    /// <see cref="PodTemple.HealRoutine"/>, Restoration <see cref="PodRestoration.Restore(EclCharacter, PodTraining, PodRecalc)"/>;
    /// the recalculation <c>tpov_00e2:186e</c> (<see cref="PodRecalc.Abilities(EclCharacter, byte)"/>), Raise Dead /
    /// Resurrection and Remove Curse <c>tpov_00bb:3336</c> through <see cref="TempleRoutine"/>.
    /// </summary>
    public static void Temple(PodGame g, PodProgram? program = null)
    {
        var p = g.Player;
        var m = g.Memory;
        byte mode = m.GameMode;
        m.GameMode = 1;
        Array.Clear(g.Vm.PodTreasureMoney);
        var training = program is not null ? new PodTraining(program.Program.Ds) : null;
        var temple = new PodTemple
        {
            Dice = (sides, count) => Dice(g, sides, count),
            HealHp = (c, n) => PodTemple.HealRoutine(c, 0, n, m.GameMode),
            CastSpell = (c, spell) =>
            {
                if (spell == 0x66 && training is not null && g.Recalc is { } r)
                    PodRestoration.Restore(c, training, r);
                else if (spell != 0x66)
                    TempleRoutine(g, c, spell); // 0x4B Raise Dead, 0x69 Resurrection (PodHostScreens.TempleSpells.cs)
            },
            RemoveCurseRoutine = c => TempleRoutine(g, c, RemoveCurseSpell),
            Recalc = (c, k) => g.Recalc?.Abilities(c, (byte)k),
            RemoveEffect = (c, id, locked) => TempleRemoveEffect(g, c, id, locked),
            Ask = (c, t) => YesNo(g, c.Name + " " + TempleText(t), 1), // tpov_004c:0000: DS:5363, No lit
            Say = (c, t) =>
            {
                p.Print(c.Name + " " + TempleText(t), true);
                p.WaitKey();
            },
        };
        var words = Words(g, "PodTemple.Menu", TempleWords);
        var spellNames = program?.SpellNames();
        while (true)
        {
            // tpov_004c:0b3c: Up / Down the member (tpov_00aa:2f7b), Escape = Exit
            var (code, ext) = MemberPick(p, words, [0, 1, 2, 3]);
            if (ext)
            {
                if (code == 0x1B)
                    break;
                MemberKey(g, code);
                continue;
            }
            if (code == 3)
                break;
            if (m.Party?.Current is not { } who)
                continue;
            switch (code)
            {
                case 0:
                {
                    var rows = PodTemple.RowSpells.Select(s => spellNames is not null && s - 1 < spellNames.Count ? spellNames[s - 1] : $"SPELL {s}").ToList();
                    rows.Add(Text(g, "Pick.Exit", "Exit").Trim());
                    p.Print($"{who.Name} {who[CreatureField.Hp]}/{who[CreatureField.HpMax]}", true);
                    // tpov_004c:0836: tpov_0108:1d45(DS:278C "", DS:3144 "Heal", 2, 3, 0x26, 0xF, ..., exit 1, last 0)
                    p.SetListWindow(new PodListWindowSpec(Text(g, "PodTemple.Heal", "Heal").Trim(), 2, 3, 0x26, 0xF, false));
                    int row = p.Menu(null, rows, true);
                    if (row < PodTemple.RowSpells.Length)
                        temple.Run((PodTemple.Cure)row, who);
                    break;
                }
                case 1:
                    if (g.Hooks.View is { } v)
                        v(g);
                    else
                        p.Refused("VIEW");
                    break;
                case 2:
                    temple.Repair(m.Party.Members);
                    break;
            }
        }
        m.GameMode = mode;
        p.ClearText();
    }

    /// <summary>The temple's lines: their DS strings are not in the catalogue yet [?], so the text's name stands in.</summary>
    private static string TempleText(PodTemple.Text t) => t.ToString().ToUpperInvariant();

    // ---- Items page ------------------------------------------------------------------------------------------------

    /// <summary>
    /// The Items page (PoD <c>tpov_00aa:1067</c>, <see cref="PodViewLoops.ItemsPage"/>, ported whole) of
    /// <paramref name="who"/> in the game's mode (the shop is mode 1); <paramref name="done"/> is View's flag (a Use in a
    /// fight sets it). The heading (the outer frame, the name line, the title, "Ready Item") is the player's page; the
    /// list is PoD's widget <c>tpov_0108:1d45</c> in (1, 5)..(38, 22) with the entries' words
    /// (<see cref="PodTownScreens.ItemsEntries"/>) and Exit on the menu row (<see cref="IPodPlayer.ListKeys"/>, s186:
    /// before, a list then a second menu of the words). The entries: Ready and Use (<c>PodHostScreens.Items.cs</c>),
    /// Trade (<see cref="PodViewScreens.TradeItem"/>), Deposit into the vault's list and Drop (the box and "Lose it?"),
    /// Halve (<see cref="PodItems.Halve"/>), Join (<see cref="PodItems.Join"/>), Sell (<see cref="PodItems.Sell"/>, the
    /// question default Yes) and Id (<see cref="PodItems.Identify"/>, 20 platinum); the let-go test before Trade, Deposit,
    /// Drop and Sell (<see cref="PodItems.CanLetGo"/> with its lines, <c>tpov_00aa</c> CS:0F04 / 0F16 / 0F3C).
    /// <paramref name="fightFlag"/>: in a fight, the creature's combat record byte 2 (item use allowed).
    /// </summary>
    public static void ItemsPage(PodGame g, EclCharacter who, PodProgram? program, ref bool done, bool fightFlag = false)
    {
        var m = g.Memory;
        bool redrawAll = false;
        PodViewLoops.ItemsPage(who, m.GameMode, m.PodGlobals[1], m.PodGlobals[0x13], fightFlag, escapeLeaves: true,
            ref done, ref redrawAll, g.Vm.PodTreasureItems, ItemsTexts(program), new ItemsCalls(g, who, program));
    }

    /// <summary>The Items page without View's flag (the shop's View, the vault's Items); its heading taken down after it
    /// (View draws its own page again).</summary>
    public static void ItemsPage(PodGame g, EclCharacter who, PodProgram? program = null)
    {
        bool done = false;
        try
        {
            ItemsPage(g, who, program, ref done);
        }
        finally
        {
            g.Player.Page([]);
        }
    }

    /// <summary>The let-go test's lines, <c>tpov_00aa</c> CS:0F04 / 0F16 / 0F3C.</summary>
    public const int CsMustBeUnreadied = 0x0F04, CsGoingToScribe = 0x0F16, CsOkayToLose = 0x0F3C;

    /// <summary>The Items page's texts from the program, or the same words without it.</summary>
    public static PodItemsTexts ItemsTexts(PodProgram? program)
    {
        if (program is not null && program.Program.Overlay is not null)
        {
            var ds = program.Program.Ds.ToArray();
            return PodItemsTexts.Read(at => PodTownScreens.Text(a => ds[a & 0xFFFF], at), at => Cs(program, Unit00aa, at));
        }
        return new("Items", "Ready Item", "", "Ready Use Trade Deposit Drop Halve Join Sell Id", "Must be readied",
            "Your ", "will be gone forever", "Lose it? ", "Your ", "will be left in the vault");
    }

    private sealed class ItemsCalls(PodGame g, EclCharacter who, PodProgram? program) : IPodItemsCalls
    {
        private IPodPlayer P => g.Player;
        private IReadOnlyList<int> entries = [];
        private readonly PodItemsTexts t = ItemsTexts(program);

        private readonly List<PodCharacterPage.Draw> heading = [];

        public byte Lit { get; set; }
        public void Entries(IReadOnlyList<int> e) => entries = e;
        public string Name(byte[] item, bool column) => column && ItemNameColumn is { } withColumn ? withColumn(item) : ItemName(item);

        // the heading (s186): root 0142:01EF ((1, 1)..(38, 16) cleared, the outer frame), the name line tpov_00ec:1c22(1, 1,
        // 1), the title and "Ready Item"; the page shows it with the list's window (1, 5)..(38, 22) over it
        public void Cls()
        {
            if (g.Memory.GameMode == 5)
                FightPage?.Invoke(true); // over the fight's screen again after an item's cast (FightRedraw)
            heading.Clear();
            heading.Add(PodCharacterPage.Draw.OuterFrame);
            P.Page(heading);
        }

        public void NameLine(EclCharacter member)
        {
            heading.Add(new(1, 1, NameColour(g, member), member.Name));
            P.Page(heading);
        }

        public void Text(string text, byte x, byte y, byte colour)
        {
            heading.Add(new(x, y, colour, text));
            P.Page(heading);
        }

        /// <summary>PoD <c>tpov_00aa:1320</c>: the list <c>tpov_0108:1d45</c>(DS:278C "", DS:2DA1, 1, 5, 38, 22, the items, 1,
        /// 8, var redraw, var top, var picked) with the entries' word table and its own lit word (DS:AAE5).</summary>
        public (byte Key, int? Row) List(IReadOnlyList<string> rows, ref bool redraw, ref ushort top)
        {
            redraw = false;
            P.SetMenuLit(Lit);
            // the var index [bp-0xF] (s187): the list opens on the row last lit and hands back the row it leaves lit
            var r = P.ListKeys(null, rows, new PodListWindowSpec(t.Words, 1, 5, 0x26, 0x16, false, entries, 8, top));
            Lit = P.LastMenuLit() ?? Lit;
            if (r.Row is { } row)
                top = (ushort)row;
            return r;
        }

        public void Ready(byte[] item) => ReadyEntry(g, who, item, program); // PodHostScreens.Items.cs (lane W3)

        public void Message(string text) => MessageRow(g, text); // tpov_00ec:1aac over the Items page

        public bool IsScroll(byte[] item) => PodScroll.IsScroll(item);
        public void Use(byte[] item, ref bool done) => done = UseEntry(g, who, item, done, program);

        public bool LetGo(byte[] item)
        {
            switch (PodItems.CanLetGo(item, PodScroll.IsScroll(item)))
            {
                case PodItems.LetGo.Refused:
                    Message(Say(program, CsMustBeUnreadied, "Must be unreadied"));
                    return false;
                case PodItems.LetGo.Asks:
                    P.Print(who.Name + Say(program, CsGoingToScribe, " was going to scribe from that scroll"), true);
                    return YesNo(Say(program, CsOkayToLose, "is it Okay to lose it? "));
                default:
                    return true;
            }
        }

        public void TradeItem(byte[] item) => TradeEntry(g, who, item, program); // PodHostScreens.Items.cs
        public void Box(string text) => P.Print(text, true);
        public void Wait() => P.WaitKey();
        // the question after the box's line (the box stays: not cleared first)
        // tpov_00aa:1018 / :15be: tpov_0108:2254(prompt, DS:5363), No lit
        public bool YesNo(string prompt)
        {
            P.Print(prompt, false);
            return PodHostScreens.YesNo(P, null, 1, YesNoWords(g));
        }
        public void Remove(EclCharacter member, byte[] item) => member.Items.Remove(item);
        public void ClearBox() => P.ClearText();

        public void Halve(byte[] item)
        {
            if (!PodItems.Halve(who, item))
                P.Refused(PodHostScreens.Text(g, "CombatMsg.CannotHalve", "CANNOT HALVE"));
        }

        public void Join(byte[] item) => PodItems.Join(who, item);

        public void Sell(byte[] item)
        {
            ushort price = PodItems.SellPrice(item);
            if (!PodHostScreens.YesNo(g, PodHostScreens.Text(g, "Msg.IllGiveYou", "I'll give you ") + price + " " + PodHostScreens.Text(g, "PartyMsg.Coin0", "Platinum"), 0)) // tpov_00aa:23eb: DS:5362, Yes lit
                return;
            if (PodItems.Sell(who, g.Vm.PodTreasureMoney, item, PodShop.Allowance(who)))
            {
                P.Print(PodHostScreens.Text(g, "Msg.MoneyToPool", "OVERLOADED"), true);
                P.WaitKey();
            }
        }

        public void Id(byte[] item, ref bool redraw)
        {
            if (!PodHostScreens.YesNo(g, PodHostScreens.Text(g, "Msg.IdentifyDeal", "Is It a Deal? "), 0)) // tpov_00aa:25d5: DS:5362, Yes lit
                return;
            if (PodItems.Identify(who, g.Vm.PodTreasureMoney, item) == PodItems.IdResult.NotEnoughMoney)
                P.Refused(PodHostScreens.Text(g, "Msg.IdentifyNoMoney", "Not Enough Money"));
            redraw = true;
        }

        public void Recount(EclCharacter member)
        {
            if (g.Recalc is { } r)
                r.Stat(member, g.PartyModifier);
            PodShop.Recount(member);
        }
    }

    // ---- The shop's money entries ----------------------------------------------------------------------------------

    /// <summary>
    /// The shop's entries 1–5 (PoD <c>tpov_0052:071e</c>'s menu): View = the View page (<see cref="View"/>; the Items page
    /// alone without the program),
    /// Take = the coin list (<see cref="PodCoinScreens.Take"/>), Pool (<see cref="PodMoney.Pool"/>), Share
    /// (<see cref="PodMoney.Share"/>), Appraise (<see cref="PodItems.Appraise"/>: Gems / Jewelry, Keep or Sell).
    /// </summary>
    public static void ShopEntry(PodGame g, int code, PodProgram? program = null)
    {
        var p = g.Player;
        var pool = g.Vm.PodTreasureMoney;
        if (g.Memory.Party is not { Current: { } who } party)
            return;
        switch (code)
        {
            case 1:
                // PoD tpov_0052:071e's View is the View page tpov_00aa:0c9d (its Items page within); without the
                // program's texts the Items page alone
                if (program is not null)
                    View(g, program);
                else
                    ItemsPage(g, who, program);
                break;
            case 2:
                TakeEntry(g, who, program); // PodCoinScreens.Take, PodHostScreens.Coins.cs
                break;
            case 3:
                PodMoney.Pool(party.Members, pool);
                break;
            case 4:
                PodMoney.Share(party.Members, pool, PodShop.Allowance);
                break;
            case 5:
            {
                var kinds = new[] { Text(g, "Msg.CoinGems", "Gems").Trim(), Text(g, "Msg.CoinJewelry", "Jewelry").Trim(), Text(g, "Pick.Exit", "Exit").Trim() };
                while (true)
                {
                    int k = p.Menu(Text(g, "Msg.AppraisePrompt", "Appraise : "), kinds, false);
                    if (k == 2)
                        break;
                    var value = PodItems.Appraise(who, pool, k == 1, () => g.Rng.Next(100) + 1, r => g.Rng.Next(r),
                        (v, canKeep) =>
                        {
                            p.Print(Text(g, "Msg.LooksLike", "It looks like ") + v, true);
                            var sk = Text(g, "Menu.SellKeep", "Sell Keep").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                            return p.Menu(null, sk, false) == 1;
                        }, PodShop.Allowance(who), out bool toPool);
                    if (value is null)
                        break;
                    if (toPool)
                    {
                        p.Print(Text(g, "Msg.MoneyToPool", "OVERLOADED"), true);
                        p.WaitKey();
                    }
                }
                break;
            }
        }
    }
}
