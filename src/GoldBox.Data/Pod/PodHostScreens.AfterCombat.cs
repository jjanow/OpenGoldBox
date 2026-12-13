using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>DS:C57B, the experience share kept between fights (not saved), per game.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PodGame, System.Runtime.CompilerServices.StrongBox<int>> Shares = new();

    /// <summary>The after-combat state of the last fight (the tests and the Client's smoke checks), or null.</summary>
    public static PodAfterCombatState? LastAfterCombat { get; private set; }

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
        PodAfterCombat.Run(party, c => fight?.Record(c), () => g.Memory.PodGlobals, state, new AfterCombatPlayer(g));
        share.Value = state.Share;
        g.Memory.TypesText = state.TypesText != 0;
        vm.PodMonsters.Clear();
        LastAfterCombat = state;
        return state;
    }

    /// <summary>
    /// The after-combat step's calls on the game: PoD's effect removal <c>tpov_00e2:0104</c> (the game's engine), the
    /// stat recalculation <c>tpov_00ec:0ebf</c> (lane R's), the can-train byte <c>tpov_00ec:38fa</c> (lane's
    /// <see cref="PodTraining.CanTrain"/>), money Pool / Share / Take (<see cref="PodMoney"/>), an item taken by the current
    /// member (<see cref="PodTreasureMaker.TakeItem"/>'s copy step), the screens as the player's text and menus. Not
    /// ported `[?]`: item naming <c>tpov_00ec:0484</c>, detect magic, View, moving the current member, the defeat
    /// screen's texts (the module's keys stand in).
    /// </summary>
    private sealed class AfterCombatPlayer(PodGame g) : IPodAfterCombatCalls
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
        public void NameItem(byte[] item, EclCharacter? owner) { }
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
        public void PartyGoneScreen()
        {
            P.Print(T("Msg.PartyKilled", "THE PARTY IS DEAD"), true);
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
        public PodMenuPick LootMenu(ReadOnlySpan<bool> offered, ref byte cursor)
        {
            if (Chooser is null)
                return new PodMenuPick(5, false); // headless (no Client): the loot is left (View is not ported, a fixed answer would loop)
            var words = T("Menu.Loot", "View Take Pool Share Detect Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length != 6)
                words = ["VIEW", "TAKE", "POOL", "SHARE", "DETECT", "EXIT"];
            var codes = new List<byte>();
            for (byte k = 0; k < 6; k++)
                if (offered[k])
                    codes.Add(k);
            if (codes.Count == 0)
                return new PodMenuPick(5, false);
            int i = P.Menu(null, [.. codes.Select(k => words[k])], false);
            return new PodMenuPick(codes[Math.Clamp(i, 0, codes.Count - 1)], false);
        }
        public void MarkCurrent(bool on) { }
        public void MoveCurrent(byte key) { }
        public void View() { }
        public void PoolMoney() => PodMoney.Pool(g.Memory.Party?.Members ?? [], g.Vm.PodTreasureMoney);
        public void ShareMoney() =>
            PodMoney.Share(g.Memory.Party?.Members ?? [], g.Vm.PodTreasureMoney, PodShop.Allowance);
        public void DetectMagic(byte spell) { }
        public bool AskLeave() => Chooser is null || P.Menu(T("Msg.ClaimTreasure", "LEAVE THE TREASURE?"), ["YES", "NO"], false) == 0;
        public void ClearAsk() { }
        public PodMenuPick TakeMenu()
        {
            var words = T("Menu.LootTake", "Money Items Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length != 3)
                words = ["MONEY", "ITEMS", "EXIT"];
            return new PodMenuPick((byte)Math.Clamp((int)P.Menu(null, words, false), 0, 2), false);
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
        public bool PickTreasureItem(IReadOnlyList<byte[]> pool, ref int cursor)
        {
            var rows = pool.Select(ItemName).ToList();
            rows.Add(T("Pick.Exit", "Exit").Trim());
            int i = P.Menu(T("Msg.TakePrompt", "Take: "), rows, true);
            if (i >= pool.Count)
                return true;
            cursor = i;
            return false;
        }
        public bool GiveItem(byte[] item) =>
            g.Memory.Party?.Current is { } who && PodShop.Copy(who, item, PodShop.Recount);
        public void End() { }
    }
}
