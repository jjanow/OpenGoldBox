using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

/// <summary>
/// Lane H3's item routines and pages on the host (s176 lane W3, docs/re/pod-explore.md section 6a): item names PoD
/// <c>tpov_00ec:0484</c> (<see cref="PodItemNames"/>) for every list, the View page PoD <c>tpov_00aa:0c9d</c> with the
/// engine's character page (<see cref="PodSheet"/>, shown through <see cref="IPodPlayer.Page"/>),
/// the Items page's Ready PoD <c>tpov_00aa:1845</c> with its item handler PoD <c>tpov_00aa:1675</c>
/// (<see cref="PodReady"/>) and Use PoD <c>tpov_00aa:1e0a</c> (<see cref="PodUse"/>, the scroll helpers
/// <see cref="PodScroll"/>). The cast an item makes outside a fight is PoD <c>tpov_00bb:121c</c>
/// (<see cref="CastOutside(PodGame, int, bool, bool, Core.Game.CampCast.Hooks, ref bool)"/>); in a fight refused here.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>GAME.OVR file offsets of the code segments whose strings the pages draw: <c>tpov_00aa</c>, <c>tpov_00ec</c>.</summary>
    public const int Unit00aa = 0x23891, Unit00ec = 0x33E9E;

    /// <summary>The CS strings of <c>tpov_00aa</c> the Items page shows: Ready's refusals (<see cref="PodReady.Message"/>:
    /// cursed, wrong class, already using + the name, hands full), Use's "uses" words and the failed read.</summary>
    public const int CsCursed = 0x1808, CsWrongClass = 0x1815, CsAlreadyUsing = 0x1821, CsHandsFull = 0x1830,
        CsUses = 0x1DF1, CsOops = 0x1E04;

    /// <summary>The item hooks of this file (a hook already set stays): PoD's item names on every list, the View page; also
    /// the after-combat step's texts and detect-aware names (PodHostScreens.AfterCombat.cs).</summary>
    public static void AttachItems(PodHooks hooks, PodProgram? program)
    {
        hooks.Cast ??= Cast; // needs no program: the module has the spells' names
        hooks.View ??= g => View(g, program);
        hooks.FightView ??= (g, c) => FightView(g, program, c);
        hooks.FightUse ??= (g, c) => FightItems(g, program, c);
        if (program is null)
        {
            (CastProgram, SpellNames, AfterCombatProgramTexts) = (null, null, null); // not those of a game attached before
            AttachDqkStock(hooks);
            return;
        }
        ItemWordsFrom(w => PodItemNames.Word(a => program.Program.Ds[a & 0xFFFF], w));
        AfterCombatProgramTexts = AfterCombatTextsOf(program); // the after-combat step's own texts (s183 lane X1)
        CastProgram = program; // the cast tpov_00bb:121c's texts and the spell names (s185 lane J)
        SpellNames = program.SpellNames();
    }

    /// <summary>
    /// PoD's item naming <c>tpov_00ec:0484</c> (<see cref="PodItemNames.Compose"/>) on the item words <paramref name="word"/>
    /// for every list (<see cref="ItemName"/>, <see cref="ItemNameColumn"/>, <see cref="ItemNameDetect"/>): the program's
    /// table DS:333F (<see cref="AttachItems"/>) or a module's <c>Item.WordN</c> texts (<see cref="AttachItemWords"/>).
    /// </summary>
    private static void ItemWordsFrom(Func<int, string> word)
    {
        ItemName = it => PodItemNames.Compose(it, word, detect: false);
        ItemNameColumn = it => PodItemNames.Compose(it, word, detect: false, column: true);
        ItemNameDetect = (it, detect) => PodItemNames.Compose(it, word, detect);
    }

    /// <summary>
    /// The item names from a module's texts (the importer's <c>Item.WordN</c> keys, the program's DS:333F words) when the
    /// game folder's program is not known: without it every list named items by their type ("ITEM 30": the vault's Items
    /// list, backlog step 3's kept bug, fixed in merge step 8). Nothing changes when the module has no such words.
    /// </summary>
    public static void AttachItemWords(IReadOnlyDictionary<string, string>? texts)
    {
        if (texts is null || !texts.Keys.Any(k => k.StartsWith(Cotab.CotabTextCatalog.ItemWordKey, StringComparison.Ordinal)))
            return;
        ItemWordsFrom(w => texts.TryGetValue(Cotab.CotabTextCatalog.ItemWordKey + w, out var t) ? t : "");
    }

    /// <summary>A Pascal string of an overlay code segment (<paramref name="unit"/>: its file offset), or "" without GAME.OVR.</summary>
    internal static string Cs(PodProgram program, int unit, int at) =>
        program.Program.Overlay is { } o && unit + at < o.Length ? Encoding.Latin1.GetString(o, unit + at + 1, o[unit + at]) : "";

    /// <summary>The engine's character page of <paramref name="c"/> (<see cref="PodSheet"/>, laid out by
    /// <see cref="ShellSheetPage"/>) as drawing steps, <paramref name="field"/> lit (Modify); empty without the
    /// recalculations.</summary>
    public static IReadOnlyList<PodPageDraw> PageDraws(PodGame g, PodProgram program, EclCharacter c, int? field = null) =>
        Sheet(g, program, c) is { } s ? PodPageDraw.Of(ShellSheetPage.Cells(s, field)) : [];

    /// <summary>The engine's character page of <paramref name="c"/> by PoD's rule (<see cref="PodSheet.Of"/>): the stat
    /// pass first; null without the recalculations.</summary>
    public static ShellSheet? Sheet(PodGame g, PodProgram? program, EclCharacter c)
    {
        if (g.Recalc is not { } recalc)
            return null;
        // The module rebuilds the stat tables, but stores the sheet's names in its text catalogue.
        string Name(int at) => g.IsDqk || program is null ? ModuleSheetName(g, at) : PodTownScreens.Text(recalc.D, at & 0xFFFF);
        var sheet = PodSheet.Of(c, Name, g.Memory.GameMode,
            x =>
            {
                recalc.Stat(x, g.PartyModifier);
                return recalc.Equipment(x.Record);
            }, x => recalc.Movement(x.Record, x.Items, x.Effects, 0), ItemName);
        return g.IsDqk ? DqkSheet(g, c, sheet) : sheet;
    }

    /// <summary>
    /// View on the current member: the shell's View (<see cref="ShellView"/>, backlog step 18b merge step 9) with PoD's
    /// rules (<see cref="ViewRules"/> of <see cref="ViewRulesOf"/>). DS:82E2 (<see cref="PodGame.LastTraded"/>) becomes the
    /// member, as the program's <c>tpov_00aa:0c9d</c> sets it.
    /// </summary>
    public static void View(PodGame g, PodProgram? program)
    {
        if (g.Memory.Party?.Current is not { } who)
            return;
        try
        {
            g.LastTraded = who; // Trade money and the Items page's Trade move it on
            ShellView.Run(g.Player, ViewRulesOf(g, program, who));
        }
        finally
        {
            g.Player.Page([]);
        }
    }

    /// <summary>
    /// PoD's View rules (<c>tpov_00aa:0c9d</c>'s keys, <see cref="PodItemsRules.ViewKey"/>): the entries
    /// <see cref="PodTownScreens.ViewEntries"/> in the game mode (DEPOSIT for DROP in the vault, mode 10); ITEMS the Items
    /// page (<see cref="ItemsPage(PodGame, EclCharacter, PodProgram?, ref bool, bool)"/>, which may answer done in a
    /// fight), SPELLS the memorised spells on the shell's list page (<c>tpov_00aa:30f3</c>(0, 0), its answer unused),
    /// TRADE <see cref="PodCoinScreens.TradeMoney"/>, DROP / DEPOSIT <see cref="PodCoinScreens.DropMoney"/>, LAY and CURE
    /// <see cref="PodPaladin"/>; the page <see cref="PodSheet"/>.
    /// </summary>
    public static ViewRules ViewRulesOf(PodGame g, PodProgram? program, EclCharacter who) => new()
    {
        Member = who,
        Entries = c => PodItemsRules.ViewEntries(c, g.Memory.GameMode),
        Sheet = c => Sheet(g, program, c) ?? new ShellSheet { Name = c.Name },
        Word = e => e == ViewEntry.Drop && g.Memory.GameMode == 10 ? "DEPOSIT" : null,
        Command = (e, c) =>
        {
            bool done = false;
            switch (e)
            {
                case ViewEntry.Items:
                    ItemsPage(g, c, program, ref done, g.Memory.GameMode == 5 && FightItemUse(c));
                    break;
                case ViewEntry.Spells:
                    int index = -1;
                    new MagicUi(g).List(0, 0, ref index);
                    break;
                case ViewEntry.Trade:
                    TradeMoneyEntry(g, c, program); // PodHostScreens.Coins.cs
                    break;
                case ViewEntry.Drop:
                    DropMoneyEntry(g, c, program);
                    break;
                case ViewEntry.Heal:
                    PaladinEntry(g, c, false, program);
                    break;
                case ViewEntry.Cure:
                    PaladinEntry(g, c, true, program);
                    break;
            }
            return done;
        },
        Leave = _ => g.Player.ClearText(), // tpov_00ec:2ed1; the page comes down when View returns
    };

    /// <summary>Raised with true before the fight's View page and false after it (the Client shows the page over the
    /// fight's screen while it is up).</summary>
    public static Action<bool>? FightPage { get; set; }

    /// <summary>
    /// The fight's View: PoD <c>tpov_005f:09c4</c>'s View word runs View on the creature with the game mode DS:880C = 5, so
    /// Trade is not offered and Lay / Cure follow the fight's rules (the shell's View with PoD's rules). The Items page in
    /// it offers Use when the creature's combat record byte 2 (item use allowed: 1 from the round start
    /// <c>tpov_00a1:0000</c> unless a special square is under it) is set, as the program's <c>tpov_00aa:1067</c> reads it
    /// (s186). Answers done.
    /// </summary>
    public static bool FightView(PodGame g, PodProgram? program, EclCharacter who)
    {
        byte mode = g.Memory.GameMode;
        FightPage?.Invoke(true);
        try
        {
            g.Memory.GameMode = 5;
            g.LastTraded = who;
            return ShellView.Run(g.Player, ViewRulesOf(g, program, who));
        }
        finally
        {
            g.Memory.GameMode = mode;
            g.Player.Page([]);
            FightPage?.Invoke(false);
        }
    }

    /// <summary>
    /// The fight turn menu's Use (PoD <c>tpov_005f:09c4</c>: the Items page <c>tpov_00aa:1067</c>(var done) with DS:880C =
    /// 5, s186): <see cref="ItemsPage(PodGame, EclCharacter, PodProgram?, ref bool, bool)"/> on the creature with its
    /// combat record's byte 2; an item's cast runs in the fight (<see cref="Fight.PodItemCast"/>). Answers done.
    /// </summary>
    public static bool FightItems(PodGame g, PodProgram? program, EclCharacter who)
    {
        bool done = false;
        byte mode = g.Memory.GameMode;
        FightPage?.Invoke(true);
        try
        {
            g.Memory.GameMode = 5;
            ItemsPage(g, who, program, ref done, FightItemUse(who));
        }
        finally
        {
            g.Memory.GameMode = mode;
            g.Player.Page([]);
            FightPage?.Invoke(false);
        }
        return done;
    }

    /// <summary>The creature's combat record byte 2 (item use allowed) in the fight now running; false outside one.</summary>
    private static bool FightItemUse(EclCharacter who) =>
        LastFight is { } f && f.Record(who)[CombatRecord.ItemUseAllowed] != 0;

    /// <summary>View's Lay (<c>tpov_00aa:3332</c>) or Cure (<c>tpov_00aa:3455</c>) for the paladin <paramref name="who"/>
    /// (<see cref="PodPaladin"/>): the pick, the entry, its line with a key wait.</summary>
    private static void PaladinEntry(PodGame g, EclCharacter who, bool cure, PodProgram? program)
    {
        var calls = new PaladinCalls(g, program);
        var result = cure ? PodPaladin.Cure(who, calls) : PodPaladin.Lay(who, calls);
        (EclCharacter? named, int at, string fallback) = result switch
        {
            SotsbAbilityResult.Healed => (calls.Picked, PodPaladin.CsFeelsBetter, " feels better"),
            SotsbAbilityResult.Unaffected => (calls.Picked, PodPaladin.CsUnaffected, " is unaffected"),
            SotsbAbilityResult.Cured => (calls.Picked, PodPaladin.CsIsCured, " is cured"),
            SotsbAbilityResult.CuredHealthy => (who, PodPaladin.CsCuresHealthy, " cures the healthy"),
            _ => (null, 0, ""),
        };
        if (named is null)
            return;
        g.Player.Print(named.NameInText + Say(program, at, fallback), true);
        g.Player.WaitKey();
    }

    private sealed class PaladinCalls(PodGame g, PodProgram? program) : IPodPaladinCalls
    {
        public EclCharacter? Picked { get; private set; }

        public EclCharacter? Pick(bool cure)
        {
            // tpov_00aa:3365 / :3488: (prompt, 1, 0, var) from the first member DS:9CF2
            var members = g.Memory.Party?.Members ?? [];
            int? k = PickMember(g, Say(program, cure ? 0x340E : 0x3309, cure ? "Cure whom? " : "Heal whom? "), PodPickArgs.Paladin);
            return Picked = k is { } i ? members[i] : null;
        }

        // tpov_00e2:212c(target, amount, 0) outside a fight
        public bool Heal(EclCharacter target, byte amount) => PodRecalc.Heal(target, amount, false, g.Memory.GameMode == 5);

        public void HpLine(EclCharacter target) { } // the page is drawn again when the entry ends

        public bool CureAnyway(EclCharacter target) =>
            YesNo(g, target.NameInText + " " + Say(program, 0x341A, "is not diseased") + " " + Say(program, 0x342A, "cure anyway: "), 1); // tpov_00aa:34df: DS:5363, No lit

        public bool HasEffect(EclCharacter c, byte id) => c.Effects.Any(e => e[0] == id);

        public void RemoveEffectLocked(EclCharacter c, byte id) => TempleRemoveEffect(g, c, id, locked: true);

        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            EffectHandlers.AddEffect(c, id, minutes, param, onRemove);
    }

    /// <summary>The Items page's Trade (entry 2): PoD <c>tpov_00aa:1a95</c> (<see cref="PodItemTrade.TradeItem"/>).</summary>
    private static void TradeEntry(PodGame g, EclCharacter who, byte[] item, PodProgram? program)
    {
        var members = g.Memory.Party?.Members ?? [];
        var start = g.LastTraded is { } last && members.Contains(last) ? last : who;
        g.LastTraded = PodItemTrade.TradeItem(who, item, start, new TradeCalls(g, program, members));
    }

    private sealed class TradeCalls(PodGame g, PodProgram? program, IReadOnlyList<EclCharacter> members) : IPodTradeCalls
    {
        public EclCharacter? Pick(EclCharacter? start) => // tpov_00aa:1ac7: (prompt, 1, 1, var)
            PickMember(g, Say(program, PodItemTrade.CsTradeWithWhom, "Trade with Whom?"), start, PodPickArgs.Target);

        public bool Overloaded(EclCharacter target, byte[] item)
        {
            PodShop.Recount(target); // the carry test runs after tpov_00ec:0ebf
            return PodShop.Refuses(target, item, stack: false);
        }

        public void SayOverloaded()
        {
            g.Player.Print(Say(program, PodItemTrade.CsOverloaded, "Overloaded"), true);
            g.Player.WaitKey();
        }

        public void Give(EclCharacter target, byte[] item)
        {
            if (g.IsDqk)
            {
                target.Items.AddRange(DqkItems.Copies(members.FirstOrDefault(m => m.Items.Contains(item))?.Items ?? [item], item));
                return;
            }
            var copy = item.ToArray();
            copy[0x2A] = copy[0x2B] = copy[0x2C] = copy[0x2D] = 0; // the link +0x2A cleared
            target.Items.Add(copy);
        }

        public void Remove(EclCharacter member, byte[] item) => DqkBundles.Remove(member, item);

        public void Recalculate(EclCharacter target)
        {
            if (g.Recalc is { } r)
                r.Stat(target, g.PartyModifier);
            PodShop.Recount(target);
        }
    }

    /// <summary>The Items page's Ready (entry 0): PoD <c>tpov_00aa:1845</c> after a stat pass (the equipment slots),
    /// its refusal line, the stat pass again.</summary>
    private static void ReadyEntry(PodGame g, EclCharacter who, byte[] item, PodProgram? program)
    {
        if (g.Recalc is not { } recalc)
        {
            g.Player.Refused("READY");
            return;
        }
        recalc.Stat(who, g.PartyModifier);
        var result = PodReady.Ready(who, item, recalc.Equipment(who.Record), (t, b) => recalc.D(PodRecalc.ItemTable + t * 16 + b),
            g.Memory.GameMode, (readied, it) => PodReady.Handler(who, readied, it, recalc.D, new HandlerCalls(g, recalc, who)));
        if (result.Message != PodReady.Message.None)
        {
            string line = result.Message switch
            {
                PodReady.Message.Cursed => Say(program, CsCursed, "It's Cursed!"),
                PodReady.Message.WrongClass => Say(program, CsWrongClass, "Wrong Class"),
                PodReady.Message.AlreadyUsing => Say(program, CsAlreadyUsing, "already using ")
                    + (result.InTheWay is { } w ? ItemName(w) : ""),
                PodReady.Message.WrongOrder or PodReady.Message.KenderOnly or PodReady.Message.ThiefLevel => DqkRefusal(g, result.Message),
                _ => Say(program, CsHandsFull, "Your hands are full!"),
            };
            MessageRow(g, line); // tpov_00ec:1aac over the Items page
        }
        recalc.Stat(who, g.PartyModifier);
    }

    /// <summary>ROB's unready (<c>tpov_0055:1399</c> calls PoD <c>tpov_00aa:1845</c> on a readied item it takes): +0x34
    /// cleared and, for a kind +0x3E above 0x7F, the item handler <c>tpov_00aa:1675</c>, on the member robbed (the
    /// program works on DS:9CEE: original bug, fixed). No stat pass before or after: ROB has none. A cursed item (+0x36)
    /// keeps +0x34 and is taken all the same; the routine itself prints its "It's Cursed!" line, so ROB shows it too.</summary>
    internal static void RobUnready(PodGame g, EclCharacter who, byte[] item)
    {
        if (g.Recalc is not { } recalc)
        {
            item[0x34] = 0;
            return;
        }
        var result = PodReady.Ready(who, item, recalc.Equipment(who.Record), (t, b) => recalc.D(PodRecalc.ItemTable + t * 16 + b),
            g.Memory.GameMode, (readied, it) => PodReady.Handler(who, readied, it, recalc.D, new HandlerCalls(g, recalc, who)));
        if (result.Message == PodReady.Message.Cursed)
            MessageRow(g, Say(null, CsCursed, "It's Cursed!"));
    }

    /// <summary>
    /// PoD <c>tpov_00ec:1aac</c>(text) (read s186): row 24 blanked (root <c>0142:0217</c>(0, 0x18, 0x27, 0x18)), the text
    /// at column 0 of row 24 in colour 10 (root <c>047F:0354</c>), the game-speed delay <c>root:550a</c> (global byte 0x11
    /// × 100 ms), row 24 blanked again: no key wait, the page under it stays (s186: the Client waited for a key over a
    /// blanked Items page).
    /// </summary>
    public static void MessageRow(PodGame g, string text) =>
        g.Player.BottomLine(text.Trim(), 10, PodBottomLine.DelayMs(g.Memory.PodGlobals[0x11]));

    private static string Say(PodProgram? program, int at, string fallback) =>
        program is not null && Cs(program, Unit00aa, at) is { Length: > 0 } s ? s : fallback;

    private sealed class HandlerCalls(PodGame g, PodRecalc recalc, EclCharacter who) : IPodItemHandlerCalls
    {
        public void ItemEffect(byte[] record, byte[] item, bool removed)
        {
            if (g.IsDqk && !removed && item[0x3D] == DqkItems.StatueSpell)
            {
                DqkTurnsToStone(g, who);
                return;
            }
            g.Effects.PodRun(EffectHandlers.PodItemPower, who, item, removed); // DS:AE80 := 1 and PoD tpov_00e2:00bd
        }
        public void Strength(EclCharacter c) => recalc.Abilities(c, 0); // PoD tpov_00e2:186e(0)
        public void RemoveEffect(EclCharacter c, byte id) => recalc.RemoveEffect(c, id);
    }

    /// <summary>The Items page's Use (entry 1, the item readied): PoD <c>tpov_00aa:1e0a</c> (<see cref="PodUse.Use"/>) and
    /// the stat pass; returns View's done flag as Use leaves it.</summary>
    private static bool UseEntry(PodGame g, EclCharacter who, byte[] item, bool done, PodProgram? program)
    {
        if (g.Recalc is not { } recalc)
        {
            g.Player.Refused("USE");
            return done;
        }
        done = PodUse.Use(who, item, done, g.Memory.GameMode, recalc.D, new UseCalls(g, who, item, program), out _);
        recalc.Stat(who, g.PartyModifier);
        return done;
    }

    private sealed class UseCalls(PodGame g, EclCharacter who, byte[] item, PodProgram? program) : IPodUseCalls
    {
        public bool IsScroll(byte[] item) => PodScroll.IsScroll(who, item);

        public byte PowerSpell(byte power)
        {
            byte spell = DqkCamp.PowerSpell(power, g.Memory.PodGlobals[0x3B] != 0);
            if (spell == 0)
                MessageRow(g, PodHostScreens.Text(g, "CombatMsg.NothingHappens", "Nothing happens")); // 0x5ED25
            return spell;
        }

        /// <summary>
        /// PoD <c>tpov_00aa:30f3</c>(kind 2, action 1, var more, var index = −1) with DS:AB3A = the scroll (read s186): the
        /// rows <c>tpov_00bb:09de</c>(2) (<see cref="PodScrollLists.One"/>), none → 0; else the spell menu
        /// <c>tpov_00bb:0123</c>(1) as the shell's spell list (<see cref="ShellMagic.ChooseSpell"/>: CAST), the spell picked
        /// or 0. Before s186 a stand-in menu ("Cast" as its prompt) whose answer was not the program's.
        /// </summary>
        public byte PickScrollSpell(byte[] item)
        {
            SpellNames ??= g.Content.ModuleSpellNames();
            var rows = g.IsDqk ? DqkScrolls(g, DqkBundles.IsBundle(item) ? 7 : 2, who, item) : PodScrollLists.One(item, who, g.SpellLevel, _ => 0, (c, id) => c.HasEffect(id),
                c => FightSpells.PodClassLevel(c, 0));
            if (rows.Count == 0)
                return 0;
            return ShellMagic.ChooseSpell(g.Player, rows, SpellName, ShellMagic.ListAction.Cast) is int r ? (byte)rows[r].Spell : (byte)0;
        }

        /// <summary>PoD <c>tpov_00ec:324c</c> in a fight before the item's message: the fight's screen again (the page taken
        /// down, so the cast's aim shows over the fight; the Items page's heading puts it back).</summary>
        public void FightRedraw()
        {
            g.Player.Page([]);
            FightPage?.Invoke(false);
        }

        /// <summary>PoD <c>tpov_00aa:1e0a</c> at <c>:1ec7</c>–<c>:1f38</c> (read s187): <c>tpov_00ec:1b08</c>(name, " uses ",
        /// last 0: no delay of its own), the item's name, then root <c>047F:0D1A</c> (= <c>root:550a</c>, global byte 0x11
        /// × 100 ms) and <c>tpov_00ec:1bef</c>'s clear: a timed line, no key (the Client waited for a key before s187).</summary>
        public void ItemMessage(EclCharacter user, byte[] item, bool inFight)
        {
            g.Player.Print(user.NameInText + Say(program, CsUses, " uses ") + ItemName(item), true);
            TimedClear();
        }

        /// <summary>root <c>047F:0D1A</c> (<c>root:550a</c>: the game-speed delay, global byte 0x11 × 100 ms, no key) and
        /// <c>tpov_00ec:1bef</c> (the message window cleared).</summary>
        private void TimedClear()
        {
            g.Player.Pause(PodBottomLine.DelayMs(g.Memory.PodGlobals[0x11]));
            g.Player.ClearText();
        }

        /// <summary>PoD <c>tpov_00bb:121c</c>(spell, ai, 0, var done) with DS:AE61 = 1: outside a fight the item's cast
        /// (<see cref="CastOutside(PodGame, int, bool, bool, CampCast.Hooks, ref bool)"/>, no announce); in a fight the
        /// fight's cast on the turn menu's aim (<see cref="Fight.PodItemCast"/>, s186).</summary>
        public bool Cast(byte spell, byte ai)
        {
            if (g.Memory.GameMode == 5)
            {
                if (LastFight is { } f)
                    return f.PodItemCast(who, spell, ai != 0, item: true); // DS:AE61 := 1 before the cast, a scroll too
                g.Player.Refused("CAST");
                return false;
            }
            bool done = false;
            if (CastOutside(g, spell, announce: false, item: true, CampHooks(g), ref done) == CampCast.Outcome.NotModelled)
                g.Player.Refused("CAST " + SpellName(spell));
            return done;
        }

        public byte D100() => (byte)(g.Rng.Next(100) + 1);

        /// <summary>PoD <c>tpov_00aa:1fd9</c>: <c>tpov_00ec:1b08</c>(name, CS:1E04, DS:9D93 + 1, 1); its last argument 1 runs
        /// the delay root <c>047F:0D1A</c> and the clear <c>tpov_00ec:1bef</c> itself (<c>:1bda</c>–<c>:1be6</c>, read s187):
        /// timed, no key.</summary>
        public void Oops(EclCharacter user)
        {
            g.Player.Print(user.NameInText + Say(program, CsOops, " oops"), true);
            TimedClear();
        }

        /// <summary>PoD <c>tpov_00ec:2cf6</c>(record): the turn ends (<see cref="FightRules.EndActions"/>), answers 1.</summary>
        public bool FightAfterCast(EclCharacter user)
        {
            if (LastFight is { } f)
                FightRules.EndActions(f.Record(user));
            return true;
        }
        public void SpendScroll(EclCharacter user, byte[] item, byte spell) => PodScroll.Spend(user, item, spell);
        public void RemoveItem(EclCharacter user, byte[] item) => DqkBundles.Remove(user, item);
    }
}
