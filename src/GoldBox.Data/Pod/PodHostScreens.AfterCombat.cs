using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>DS:C57B, the experience share kept between fights (not saved), per game.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PodGame, System.Runtime.CompilerServices.StrongBox<int>> Shares = new();

    /// <summary>The after-combat state of the last fight (the tests and the Client's smoke checks), or null.</summary>
    public static PodAfterCombatState? LastAfterCombat { get; private set; }

    /// <summary>The unit <c>tpov_004f</c> in <c>GAME.OVR</c> (its CS strings: the take menu, the defeat screen).</summary>
    public const int Unit004f = 0x4509;

    /// <summary>
    /// The step's own texts as the program holds them (<see cref="AfterCombatTextsOf"/>): the loot menu's words DS:311B
    /// (<c>tpov_004f:107c</c>), the treasure-left lines DS:2525 / DS:254E, the take menu's prompt and words CS:0F5F /
    /// CS:0F66 (<c>:0f77</c>), the item list's heading and word DS:2AC0 / DS:30C9 (<c>:0d89</c>), the defeat lines
    /// CS:140E / CS:1445 (<c>:145f</c>). Null: the module's keys stand in.
    /// </summary>
    public sealed record AfterCombatTexts(string LootWords, string TreasureLeft, string ClaimIt, string TakePrompt,
        string TakeWords, string ListHeading, string ListWord, string Defeat, string PressKey);

    /// <summary>The texts of <see cref="AfterCombatTexts"/> from the program (null without it or without GAME.OVR).</summary>
    public static AfterCombatTexts? AfterCombatTextsOf(PodProgram? program)
    {
        if (program?.Program.Overlay is null)
            return null;
        var ds = program.Program.Ds.ToArray();
        string D(int at) => PodTownScreens.Text(a => ds[a & 0xFFFF], at);
        string C(int at) => Cs(program, Unit004f, at);
        return new(D(0x311B), D(0x2525), D(0x254E), C(0x0F5F), C(0x0F66), D(0x2AC0), D(0x30C9), C(0x140E), C(0x1445));
    }

    /// <summary>The after-combat texts of the program <see cref="AttachItems"/> saw (null: the module's keys).</summary>
    public static AfterCombatTexts? AfterCombatProgramTexts { get; set; }

    /// <summary>PoD <c>tpov_00ec:0484</c> with the party scan for effect 5 (detect magic) given: set by
    /// <see cref="AttachItems"/> with the program's word table; null: <see cref="ItemName"/> (no scan).</summary>
    public static Func<byte[], bool, string>? ItemNameDetect { get; set; }

    /// <summary>
    /// Whether the loot menu is shown: null (default) = only with the Client's chooser (<see cref="Chooser"/>). A headless
    /// player answering every menu with its first entry would pick View for ever, so without the chooser the loot is
    /// left at once (the summary still shown); tests that script the menu set it true.
    /// </summary>
    public static bool? ShowLoot { get; set; }

    /// <summary>
    /// COMBAT's step after the fight, PoD <c>tpov_004f:145f</c> (<see cref="PodAfterCombat"/>, docs/re/pod-after-combat.md):
    /// the results, the monsters off the list, the recalculations, the defeat screen or the summary and the loot menu,
    /// on the game's treasure pool (<see cref="EclVm.PodTreasureMoney"/> / <see cref="EclVm.PodTreasureItems"/>, DS:A7BE /
    /// A7CA) and the fight's combat records. The screens go to the player (<see cref="AfterCombatPlayer"/>).
    /// </summary>
    public static PodAfterCombatState AfterCombat(PodGame g, Fight? fight)
    {
        var vm = g.Vm;
        var party = g.Memory.Party ??= new EclParty();
        var state = new PodAfterCombatState
        {
            Money = vm.PodTreasureMoney,
            Items = vm.PodTreasureItems,
            Demo = 0,
            TypesText = g.Memory.TypesText ? (byte)1 : (byte)0,
            GameMode = g.Memory.GameMode,
        };
        var share = Shares.GetOrCreateValue(g);
        state.Share = share.Value;
        PodAfterCombat.Run(party, c => fight?.Record(c), () => g.Memory.PodGlobals, state, new AfterCombatPlayer(g, state, AfterCombatProgramTexts));
        share.Value = state.Share;
        g.Memory.TypesText = state.TypesText != 0;
        vm.PodMonsters.Clear();
        LastAfterCombat = state;
        return state;
    }

    /// <summary>
    /// The after-combat step's calls on the game: PoD's effect removal <c>tpov_00e2:0104</c> (the game's engine), the
    /// stat recalculation <c>tpov_00ec:0ebf</c> (lane R's), the can-train byte <c>tpov_00ec:38fa</c> (lane's
    /// <see cref="PodTraining.CanTrain"/>), item naming <c>tpov_00ec:0484</c> (<see cref="PodItemNames"/>, the party
    /// scanned for effect 5), money Pool / Share / Take (<see cref="PodMoney"/>), an item taken by the current member
    /// (<see cref="PodTreasureMaker.TakeItem"/>'s copy step), View <c>tpov_00aa:0c9d</c> (the View hook,
    /// <see cref="PodViewLoops.View"/>), Detect <c>tpov_00bb:121c</c>(var, 0, 0, spell) (<see cref="CampCast"/> on PoD's
    /// spells), the member keys <c>tpov_00aa:2f7b</c> (<see cref="PodMemberKeys"/>), the screens as the player's text
    /// and key menus with the program's texts (<see cref="AfterCombatTexts"/>; the module's keys without the program).
    /// </summary>
    private sealed class AfterCombatPlayer(PodGame g, PodAfterCombatState state, AfterCombatTexts? texts) : IPodAfterCombatCalls
    {
        private IPodPlayer P => g.Player;
        private PodTraining? _training;
        private bool _trainingTried;
        private string T(string key, string fallback) => Text(g, key, fallback);

        public void RemoveEffect(EclCharacter c, byte id)
        {
            if (EffectHandlers.FindEffect(c, id) is { } node)
                g.Effects.RemoveEffect(c, id, node);
        }

        /// <summary>PoD <c>tpov_00ec:0484</c>: the name built into the item's +0 (a Pascal string, 40 at most); "* " when
        /// a party member holds effect 5 (DS:9CF2's scan) and the item is magic or cursed.</summary>
        public void NameItem(byte[] item, EclCharacter? owner)
        {
            bool detect = g.Memory.Party?.Members.Any(c => EffectHandlers.FindEffect(c, 5) is not null) ?? false;
            string name = ItemNameDetect is { } f ? f(item, detect) : ItemName(item);
            var b = System.Text.Encoding.Latin1.GetBytes(name);
            int n = Math.Min(b.Length, 0x28);
            item[0] = (byte)n;
            Array.Copy(b, 0, item, 1, n);
        }

        public byte LevelCheck(EclCharacter c)
        {
            if (!_trainingTried)
            {
                _trainingTried = true;
                _training = PodProgram.TrainingFor(g.Content);
            }
            return _training is { } t ? (t.CanTrain(c.Record) ? (byte)1 : (byte)0) : c[PodRecord.CanTrain];
        }
        public void Recalculate(EclCharacter c) => g.Recalc?.Stat(c, g.PartyModifier);
        public void CreatureLeft(EclCharacter c, bool freeIcon, bool keepCount) { }
        public void FreeCombatRecord(EclCharacter c) { }
        public void ClearScreen() => P.ClearText();

        /// <summary>PoD <c>tpov_004f:145f</c>'s defeat: the screen cleared (0142:00d4(0)), CS:140E in the window
        /// (047f:0498(1, 0, 10, 0x16, 0x25, 5, 2)), CS:1445 on row 13 (047f:0b2e(0, 13)) and its key wait.</summary>
        public void PartyGoneScreen()
        {
            P.ClearText();
            P.Print(texts?.Defeat ?? T("Msg.PartyKilled", "THE PARTY IS DEAD"), true);
            P.PrintReturn();
            P.Print(texts?.PressKey ?? T("Msg.PressAnyKey", "PRESS A KEY"), false);
            P.WaitKey();
        }

        public void SummaryScreen(PodSummaryLine line, int share, bool experienceLines, PodSummaryLootLine loot)
        {
            P.Print(line switch
            {
                PodSummaryLine.NoMonsters => T("Msg.FoundTreasure", "TREASURE"),
                PodSummaryLine.Fled => T("Msg.PartyFled", "FLED"),
                PodSummaryLine.Lost => T("Msg.PodPartyLost", "LOST"),
                _ => T("Msg.PartyWon", "WON"),
            }, true);
            if (experienceLines)
            {
                P.PrintReturn();
                P.Print($"{T("Msg.PodShareEach", "EACH").TrimEnd()} {share} {T("Msg.ExperiencePoints", "XP").Trim()}", false);
            }
            if (loot != PodSummaryLootLine.None)
            {
                P.PrintReturn();
                P.Print(loot == PodSummaryLootLine.Treasure ? T("Msg.FoundTreasure", "TREASURE")
                    : T("Msg.PodNoTreasure", "NO TREASURE"), false);
            }
            P.WaitKey();
        }

        /// <summary>A key menu of <paramref name="words"/> restricted to <paramref name="codes"/>: the code picked, or an
        /// extended key (Escape, Up, Down) handed back as the program's DS:AAE6.</summary>
        private PodMenuPick KeyPick(string[] words, IReadOnlyList<byte> codes)
        {
            var (answer, ext) = P.KeyMenu(null, [.. codes.Select(k => k < words.Length ? words[k] : k.ToString(System.Globalization.CultureInfo.InvariantCulture))]);
            if (ext)
                return new PodMenuPick((byte)answer, true);
            return new PodMenuPick(codes[Math.Clamp(answer, 0, codes.Count - 1)], false);
        }

        private static string[] Words(string line, int n, string[] fallback)
        {
            var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return w.Length == n ? w : fallback;
        }

        public PodMenuPick LootMenu(ReadOnlySpan<bool> offered, ref byte cursor)
        {
            if (!(ShowLoot ?? Chooser is not null))
                return new PodMenuPick(0x1B, true); // headless: Escape, then leave (see ShowLoot)
            var words = Words(texts?.LootWords ?? T("Menu.Loot", "View Take Pool Share Detect Exit"), 6,
                ["VIEW", "TAKE", "POOL", "SHARE", "DETECT", "EXIT"]);
            var codes = new List<byte>();
            for (byte k = 0; k < 6; k++)
                if (offered[k])
                    codes.Add(k);
            P.SetMenuLit(cursor); // DS:AAE5 = the loop's cursor (tpov_004f:107c), read back after the menu
            var pick = KeyPick(words, codes);
            if (P.LastMenuLit() is { } lit)
                cursor = lit;
            return pick;
        }

        public void MarkCurrent(bool on) { } // the Client draws the party list and its current member itself
        public void MoveCurrent(byte key)
        {
            if (g.Memory.Party is { } party)
                PodMemberKeys.Apply(party, key);
        }

        /// <summary>PoD <c>tpov_00aa:0c9d</c> on the current member, with DS:880C as the step set it (6).</summary>
        public void View()
        {
            byte mode = g.Memory.GameMode;
            g.Memory.GameMode = state.GameMode;
            try
            {
                if (g.Hooks.View is { } view)
                    view(g);
                else
                    P.Refused("VIEW");
            }
            finally
            {
                g.Memory.GameMode = mode;
            }
        }

        public void PoolMoney() => PodMoney.Pool(g.Memory.Party?.Members ?? [], g.Vm.PodTreasureMoney);
        public void ShareMoney() =>
            PodMoney.Share(g.Memory.Party?.Members ?? [], g.Vm.PodTreasureMoney, PodShop.Allowance);

        /// <summary>PoD <c>tpov_00bb:121c</c>(var, 0, 0, spell) outside a fight (DS:880C = 6): <see cref="CampCast.Run"/>
        /// on PoD's spells (no announce, not an item; the pick <c>tpov_00bb:10e6</c>, the spell's routine), the current
        /// member casting.</summary>
        public void DetectMagic(byte spell) => LootCast(g, spell);

        /// <summary>Treasure left on Exit: DS:2525 and DS:254E in the box (047f:0498), then <c>tpov_0108:2254</c>(DS:278C,
        /// DS:5363 'N'): leave when the answer is No (the question asks whether to go back and claim it).</summary>
        public bool AskLeave()
        {
            if (!(ShowLoot ?? Chooser is not null))
                return true;
            P.Print(texts?.TreasureLeft ?? T("Msg.TreasureLeft", "THERE IS STILL TREASURE LEFT."), true);
            P.PrintReturn();
            P.Print(texts?.ClaimIt ?? T("Msg.ClaimTreasure", "DO YOU WANT TO GO BACK AND CLAIM IT?"), false);
            var yn = T("CombatMsg.YesNo", "Yes No").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return P.Menu(null, yn, false) == 1;
        }

        public void ClearAsk() => P.ClearText();

        public PodMenuPick TakeMenu()
        {
            P.Print(texts?.TakePrompt ?? T("Msg.TakePrompt", "Take: "), true);
            var words = Words(texts?.TakeWords ?? T("Menu.LootTake", "Money Items Exit"), 3, ["MONEY", "ITEMS", "EXIT"]);
            return KeyPick(words, [0, 1, 2]);
        }

        public void TakeMoney()
        {
            if (g.Memory.Party?.Current is not { } who)
                return;
            P.Print(T("Msg.TakePrompt", "Take: "), true);
            uint n = (uint)Math.Max(0, P.InputNumber());
            PodMoney.Take(who, g.Vm.PodTreasureMoney, 0, Math.Min(n, g.Vm.PodTreasureMoney[0]), PodShop.Allowance(who));
        }
        public void Redraw() { }
        public void RefreshCurrent() { }

        /// <summary>PoD <c>tpov_004f:0d89</c>'s list: the names <see cref="NameItem"/> left in the items' +0, the heading
        /// DS:2AC0, Exit last.</summary>
        public bool PickTreasureItem(IReadOnlyList<byte[]> pool, ref int cursor)
        {
            var rows = pool.Select(it => it[0] is > 0 and <= 0x28 ? System.Text.Encoding.Latin1.GetString(it, 1, it[0]) : ItemName(it)).ToList();
            rows.Add(T("Pick.Exit", "Exit").Trim());
            P.SetMenuLit(state.MenuCursor); // DS:AAE5 = 1, set by tpov_004f:0e4b before the list
            int i = P.Menu(texts?.ListHeading ?? T("Msg.TakePrompt", "Take: "), rows, true);
            if (i >= pool.Count)
                return true;
            cursor = i;
            return false;
        }
        public bool GiveItem(byte[] item) =>
            g.Memory.Party?.Current is { } who && PodShop.Copy(who, item, PodShop.Recount);
        public void End() { }
    }

    /// <summary>
    /// The loot menu's Detect: PoD <c>tpov_00bb:121c</c>(var done, 0, 0, spell) outside a fight on the current member
    /// (<see cref="CampCast.Run"/> with PoD's spells: the target mode byte (DS:6521 + 16·id) 0 asks "lose it" and casts
    /// nothing; else the pick <c>tpov_00bb:10e6</c>, the invisibility removed, the spell spent (<c>tpov_00ec:186d</c>,
    /// bit 7), DS:A7D5 = spell, its routine, DS:A7D5 = DS:A7DC = 0, <c>tpov_00ec:1bef</c>). The effect engine's camp
    /// settings are put back afterwards. Returns the outcome (null without the spell table or a current member).
    /// </summary>
    public static CampCast.Outcome? LootCast(PodGame g, int spell)
    {
        if (g.Kit is not { } kit || g.Memory.Party is not { } party || party.Current is null)
            return null;
        var fx = g.Effects;
        var (inCombat, campSpells, list, current) = (fx.InCombat, fx.CampSpells, fx.List, fx.CurrentCharacter);
        try
        {
            var spells = new FightSpells(kit.Spells, fx, r => r == 0 ? (ushort)0 : g.Rng.Next(r))
            {
                Pod = true,
                Cotab = true,
                PodMemory = g.Memory,
            };
            if (g.Recalc is { } recalc)
                spells.PodRecalc = (flag, c) => recalc.Abilities(c, (byte)flag);
            spells.Event += (c, _, ev) => TempleLine(g, c, ev);
            var cast = new CampCast(spells, party);
            bool done = false;
            return cast.Run(spell, announce: false, new CampCast.Hooks
            {
                CombatOnly = (_, _) => false, // [?] the "lose it" lines: the loot's spells 5, 0x0B, 0x4D all have mode 1
                PickMember = _ => party.Current,
            }, ref done);
        }
        finally
        {
            (fx.InCombat, fx.CampSpells, fx.List, fx.CurrentCharacter) = (inCombat, campSpells, list, current);
        }
    }
}
