using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

/// <summary>
/// Lane H3's item routines and pages on the host (s176 lane W3, docs/re/pod-explore.md section 6a): item names PoD
/// <c>tpov_00ec:0484</c> (<see cref="PodItemNames"/>) for every list, the View page PoD <c>tpov_00aa:0c9d</c> with the
/// character page PoD <c>tpov_00aa:0041</c> (<see cref="PodCharacterPage"/>, shown through <see cref="IPodPlayer.Page"/>),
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
        if (program is null)
            return;
        var ds = program.Program.Ds.ToArray();
        ItemName = it => PodItemNames.Compose(it, w => PodItemNames.Word(a => ds[a & 0xFFFF], w), detect: false);
        ItemNameColumn = it => PodItemNames.Compose(it, w => PodItemNames.Word(a => ds[a & 0xFFFF], w), detect: false, column: true);
        ItemNameDetect = (it, detect) => PodItemNames.Compose(it, w => PodItemNames.Word(a => ds[a & 0xFFFF], w), detect);
        AfterCombatProgramTexts = AfterCombatTextsOf(program); // the after-combat step's own texts (s183 lane X1)
        CastProgram = program; // the cast tpov_00bb:121c's texts and the spell names (s185 lane J)
        SpellNames = program.SpellNames();
        hooks.View ??= g => View(g, program);
        hooks.FightView ??= (g, c) => FightView(g, program, c);
        hooks.FightUse ??= (g, c) => FightItems(g, program, c);
    }

    /// <summary>A Pascal string of an overlay code segment (<paramref name="unit"/>: its file offset), or "" without GAME.OVR.</summary>
    internal static string Cs(PodProgram program, int unit, int at) =>
        program.Program.Overlay is { } o && unit + at < o.Length ? Encoding.Latin1.GetString(o, unit + at + 1, o[unit + at]) : "";

    /// <summary>PoD <c>tpov_00aa:0041</c>'s draw list for <paramref name="c"/> (empty without the recalculations or GAME.OVR).</summary>
    public static IReadOnlyList<PodCharacterPage.Draw> PageDraws(PodGame g, PodProgram program, EclCharacter c)
    {
        if (g.Recalc is not { } recalc || program.Program.Overlay is null)
            return [];
        return PodCharacterPage.Page(c, at => PodTownScreens.Text(recalc.D, at & 0xFFFF), at => Cs(program, Unit00aa, at),
            Cs(program, Unit00ec, 0xBA8), Cs(program, Unit00ec, 0xB1F), Cs(program, Unit00ec, 0x1C1F), g.Memory.GameMode,
            x =>
            {
                recalc.Stat(x, g.PartyModifier);
                return recalc.Equipment(x.Record);
            }, x => recalc.Movement(x.Record, x.Items, x.Effects, 0), ItemName);
    }

    /// <summary>
    /// The View page PoD <c>tpov_00aa:0c9d</c> on the current member (<see cref="PodViewLoops.View"/>, ported whole): the
    /// character page and the menu of <see cref="PodTownScreens.ViewEntries"/> (words DS:2D50); Items = the Items page
    /// (<see cref="ItemsPage"/>), Lay and Cure = <see cref="PodPaladin"/> (<see cref="PaladinEntry"/>), Trade =
    /// <see cref="PodCoinScreens.TradeMoney"/>, Deposit and Drop = <see cref="PodCoinScreens.DropMoney"/>
    /// (PodHostScreens.Coins.cs), Spells the memorised list (<c>tpov_00aa:30f3</c>(0, 0), its answer unused), Exit leaves. DS:82E2
    /// (<see cref="PodGame.LastTraded"/>) becomes the member, as the program sets it.
    /// </summary>
    public static void View(PodGame g, PodProgram program)
    {
        if (g.Memory.Party?.Current is not { } who)
            return;
        bool done = false;
        var last = g.LastTraded;
        try
        {
            // DS:82E2 := the member at the loop's start; Trade money and the Items page's Trade move it on
            g.LastTraded = who;
            PodViewLoops.View(who, g.Memory.GameMode, escapeLeaves: true, ref done, ref last, new ViewCalls(g, program, who));
        }
        finally
        {
            g.Player.Page([]);
        }
    }

    /// <summary>Raised with true before the fight's View page and false after it (the Client shows the page over the
    /// fight's screen while it is up).</summary>
    public static Action<bool>? FightPage { get; set; }

    /// <summary>
    /// The fight's View: PoD <c>tpov_005f:09c4</c>'s View word calls <c>tpov_00aa:0c9d</c>(var done) on the creature
    /// (<see cref="PodViewLoops.View"/>, ported whole) with the game mode DS:880C = 5, so Trade is not offered, Lay /
    /// Cure follow the fight's rules and leaving calls the fight's screen <c>tpov_0135:00e5</c> (the Client's combat
    /// screen draws itself again). The Items page in it offers Use when the creature's combat record byte 2 (item use
    /// allowed: 1 from the round start <c>tpov_00a1:0000</c> unless a special square is under it) is set, as the program's
    /// <c>tpov_00aa:1067</c> reads it (s186). Answers done.
    /// </summary>
    public static bool FightView(PodGame g, PodProgram program, EclCharacter who)
    {
        bool done = false;
        var last = g.LastTraded;
        byte mode = g.Memory.GameMode;
        FightPage?.Invoke(true);
        try
        {
            g.Memory.GameMode = 5;
            g.LastTraded = who;
            PodViewLoops.View(who, 5, escapeLeaves: true, ref done, ref last, new ViewCalls(g, program, who));
        }
        finally
        {
            g.Memory.GameMode = mode;
            g.Player.Page([]);
            FightPage?.Invoke(false);
        }
        return done;
    }

    /// <summary>
    /// The fight turn menu's Use (PoD <c>tpov_005f:09c4</c>: DS:AAE5 := 2, then the Items page <c>tpov_00aa:1067</c>(var
    /// done) with DS:880C = 5, s186): <see cref="ItemsPage(PodGame, EclCharacter, PodProgram?, ref bool, bool)"/> on the
    /// creature with its combat record's byte 2; an item's cast runs in the fight (<see cref="Fight.PodItemCast"/>).
    /// Answers done.
    /// </summary>
    public static bool FightItems(PodGame g, PodProgram program, EclCharacter who)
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

    private sealed class ViewCalls(PodGame g, PodProgram program, EclCharacter who) : IPodViewCalls
    {
        private readonly string[] words = PodTownScreens.Words(a => program.Program.Ds[a & 0xFFFF], PodTownScreens.ViewWords);
        public byte Lit { get; set; }

        public void Page() => g.Player.Page(PageDraws(g, program, who));

        public byte Menu(IReadOnlyList<int> entries)
        {
            int i = g.Player.Menu(null, entries.Select(k => k < words.Length ? words[k] : k.ToString()).ToList(), false);
            return (byte)entries[Math.Clamp(i, 0, entries.Count - 1)];
        }

        public void ItemsPage(ref bool done) =>
            PodHostScreens.ItemsPage(g, who, program, ref done, g.Memory.GameMode == 5 && FightItemUse(who));
        /// <summary>PoD <c>tpov_00aa:0c9d</c>'s Spells: the spell list <c>tpov_00aa:30f3</c>(0, 0, var index = −1, var
        /// more), the memorised spells (its answer unused; s186: before, refused).</summary>
        public void Spells()
        {
            int index = -1;
            new MagicUi(g).List(0, 0, ref index);
        }

        public void TradeMoney() => TradeMoneyEntry(g, who, program); // PodHostScreens.Coins.cs

        public void DropMoney() => DropMoneyEntry(g, who, program);
        public void Money() => Page(); // the money box is part of the page
        public void Lay(EclCharacter member) => PaladinEntry(g, member, false, program);
        public void Cure(EclCharacter member) => PaladinEntry(g, member, true, program);
        public void FightScreen() { }
        public void Clear() => g.Player.ClearText(); // tpov_00ec:2ed1; the page comes down when View returns
    }

    /// <summary>View's Lay (<c>tpov_00aa:3332</c>) or Cure (<c>tpov_00aa:3455</c>) for the paladin <paramref name="who"/>
    /// (<see cref="PodPaladin"/>): the pick, the entry, its line with a key wait.</summary>
    private static void PaladinEntry(PodGame g, EclCharacter who, bool cure, PodProgram program)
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
        g.Player.Print(named.Name + Say(program, at, fallback), true);
        g.Player.WaitKey();
    }

    private sealed class PaladinCalls(PodGame g, PodProgram program) : IPodPaladinCalls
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
        public bool Heal(EclCharacter target, byte amount) => PodRecalc.Heal(target.Record, amount, false, g.Memory.GameMode == 5);

        public void HpLine(EclCharacter target) { } // the page is drawn again when the entry ends

        public bool CureAnyway(EclCharacter target) =>
            YesNo(g, target.Name + " " + Say(program, 0x341A, "is not diseased") + " " + Say(program, 0x342A, "cure anyway: "), 1); // tpov_00aa:34df: DS:5363, No lit

        public bool HasEffect(EclCharacter c, byte id) => c.Effects.Any(e => e[0] == id);

        public void RemoveEffectLocked(EclCharacter c, byte id) => TempleRemoveEffect(g, c, id, locked: true);

        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            EffectHandlers.AddEffect(c, id, minutes, param, onRemove);
    }

    /// <summary>The Items page's Trade (entry 2): PoD <c>tpov_00aa:1a95</c> (<see cref="PodViewScreens.TradeItem"/>).</summary>
    private static void TradeEntry(PodGame g, EclCharacter who, byte[] item, PodProgram? program)
    {
        var members = g.Memory.Party?.Members ?? [];
        var start = g.LastTraded is { } last && members.Contains(last) ? last : who;
        g.LastTraded = PodViewScreens.TradeItem(who, item, start, new TradeCalls(g, program, members));
    }

    private sealed class TradeCalls(PodGame g, PodProgram? program, IReadOnlyList<EclCharacter> members) : IPodTradeCalls
    {
        public EclCharacter? Pick(EclCharacter? start) => // tpov_00aa:1ac7: (prompt, 1, 1, var)
            PickMember(g, Say(program, PodViewScreens.CsTradeWithWhom, "Trade with Whom?"), start, PodPickArgs.Target);

        public bool Overloaded(EclCharacter target, byte[] item)
        {
            PodShop.Recount(target); // the carry test runs after tpov_00ec:0ebf
            return PodShop.Refuses(target, item, stack: false);
        }

        public void SayOverloaded()
        {
            g.Player.Print(Say(program, PodViewScreens.CsOverloaded, "Overloaded"), true);
            g.Player.WaitKey();
        }

        public void Give(EclCharacter target, byte[] item)
        {
            var copy = item.ToArray();
            copy[0x2A] = copy[0x2B] = copy[0x2C] = copy[0x2D] = 0; // the link +0x2A cleared
            target.Items.Add(copy);
        }

        public void Remove(EclCharacter member, byte[] item) => member.Items.Remove(item);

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
                _ => Say(program, CsHandsFull, "Your hands are full!"),
            };
            MessageRow(g, line); // tpov_00ec:1aac over the Items page
        }
        recalc.Stat(who, g.PartyModifier);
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
            g.Effects.ItemFlag = 1; // DS:AE80
            g.Effects.PodRun(item[0x3D], who, item, removed); // PoD tpov_00e2:00bd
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
        public bool IsScroll(byte[] item) => PodScroll.IsScroll(item);

        /// <summary>
        /// PoD <c>tpov_00aa:30f3</c>(kind 2, action 1, var more, var index = −1) with DS:AB3A = the scroll (read s186): the
        /// rows <c>tpov_00bb:09de</c>(2) (<see cref="PodScrollLists.One"/>), none → 0; else the spell menu
        /// <c>tpov_00bb:0123</c>(1) as the shell's spell list (<see cref="ShellMagic.ChooseSpell"/>: CAST), the spell picked
        /// or 0. Before s186 a stand-in menu ("Cast" as its prompt) whose answer was not the program's.
        /// </summary>
        public byte PickScrollSpell(byte[] item)
        {
            SpellNames ??= g.Content.ModuleSpellNames();
            var rows = PodScrollLists.One(item, who, g.SpellLevel, _ => 0, (c, id) => c.HasEffect(id),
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
            g.Player.Print(user.Name + Say(program, CsUses, " uses ") + ItemName(item), true);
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
            g.Player.Print(user.Name + Say(program, CsOops, " oops"), true);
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
        public void RemoveItem(EclCharacter user, byte[] item) => user.Items.Remove(item);
    }
}
