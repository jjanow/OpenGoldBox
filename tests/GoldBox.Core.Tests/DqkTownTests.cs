using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen of Krynn's camp, items, shops, treasure and scripts on the hosted game (docs/re/dqk-party.md sections 5 to 8).</summary>
[Collection("PodHostScreens")]
public sealed class DqkTownTests(ITestOutputHelper output)
{
    private static string Module() => TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;

    private static PodGame Saved(IPodPlayer player)
    {
        var g = new PodGame(GameModule.OpenContent(Module()), player, 1);
        PodHostScreens.Attach(g.Hooks, null);
        PodHostScreens.AttachTown(g.Hooks, null);
        PodHostScreens.AttachItemWords(g.Content.ModuleTexts());
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        return g;
    }

    private static byte[] Item(PodGame g, byte id)
    {
        var item = new byte[EclCharacter.ItemRecordSize];
        g.ItemTemplate(id)!.AsSpan(0, 17).CopyTo(item.AsSpan(PodItems.Type));
        item[PodItems.Hidden] &= 0xF8;
        return item;
    }

    private static byte[] Scroll(params byte[] spells)
    {
        var it = new byte[EclCharacter.ItemRecordSize];
        (it[0x2E], it[0x2F], it[0x30], it[0x31], it[0x32], it[0x35], it[0x37]) = (0x27, (byte)(99 + spells.Length), 0x27, 0x89, 1, 0x20, 1);
        (it[PodItems.Value], it[PodItems.Value + 1]) = (0xB8, 0x0B);
        spells.CopyTo(it, 0x3C);
        return it;
    }

    private static byte[] Bundle(params byte[][] scrolls)
    {
        var b = new byte[EclCharacter.ItemRecordSize];
        (b[0x2E], b[0x39], b[0x30], b[0x37]) = (0x49, (byte)scrolls.Length, (byte)scrolls.Length, (byte)scrolls.Length);
        return b;
    }

    [DqkFact]
    public void The_party_and_its_slots()
    {
        var g = Saved(new PodGameTests.QueuePlayer());
        var magic = new PodCampMagic(g.SpellClass, g.SpellLevel);
        foreach (var c in g.Memory.Party!.Members)
        {
            PodRecordView r = c.Record;
            output.WriteLine($"{c.Name}: levels {string.Join(' ', Enumerable.Range(0, 7).Select(i => r[FightSpells.PodLevels + i]))}, robe {c[CreatureField.Robe]}, "
                + $"race {r[0xAD]}, items {string.Join(' ', c.Items.Select(i => $"{i[0x2E]:X2}{(i[0x34] != 0 ? "*" : "")}"))}, moon {DqkCamp.MoonBonus(c, g.Memory.PodGlobals, g.SpellClass, g.SpellLevel)}, deity {c[CreatureField.Deity]}, slots {string.Join(" ", Enumerable.Range(0, 27).Select(i => r[PodCampMagic.SlotBase + 1 + i]))}");
            for (int cls = 0; cls < 4; cls++)
                output.WriteLine($"  class {cls}: " + string.Join(' ', Enumerable.Range(1, 9).Select(l => $"{magic.SlotsLeft(c, cls, l, out int n)}/{n}")));
        }
        output.WriteLine($"scroll types {g.Recalc!.D(PodRecalc.ItemTable + 0x27 * 16)} {g.Recalc.D(PodRecalc.ItemTable + 0x28 * 16)} {g.Recalc.D(PodRecalc.ItemTable + 0x49 * 16)}");
        Assert.Equal(12, g.Recalc.D(PodRecalc.ItemTable + 0x28 * 16));
        Assert.NotEqual(12, g.Recalc.D(PodRecalc.ItemTable + 0x27 * 16));
    }

    [DqkFact]
    public void Shops_put_out_their_own_stock_and_scrolls_of_one_robe()
    {
        var g = Saved(new PodGameTests.QueuePlayer());
        for (byte set = 1; set <= 9; set++)
            Assert.All(g.Hooks.ShopStock!(g, set), id => Assert.NotNull(g.ItemTemplate(id)));
        Assert.Equal(45, g.Hooks.ShopStock!(g, 9).Count);
        var robes = new HashSet<byte>();
        for (int n = 0; n < 200; n++)
        {
            var t = g.ItemTemplate(255)!;
            int robe = t[7] == 0x20 ? 1 : 2;
                robes.Add(t[7]);
            for (int k = 14; k < 17; k++)
            {
                Assert.Equal(2, g.SpellClass(t[k]));
                Assert.True(g.SpellLevel(t[k]) == 1 || DqkItems.Learns(robe, t[k], g.Recalc!.D), $"spell {t[k]} for robe {robe}");
            }
        }
        Assert.Equal(2, robes.Count);
    }

    [DqkFact]
    public void A_bundle_halves_trades_and_loses_its_last_spell()
    {
        var g = Saved(new PodGameTests.QueuePlayer());
        var c = g.Memory.Party!.Members[0];
        c.Items.Clear();
        byte[] a = Scroll(15), b = Scroll(16, 17), d = Scroll(18), bundle = Bundle(a, b, d), sword = Item(g, 5);
        c.Items.AddRange([bundle, a, b, d, sword]);
        PodShop.Recount(c);
        Assert.Equal(2, c.PoolsRecord[0x1A6]);
        Assert.Equal([bundle, sword], DqkBundles.Listed(c));
        DqkBundles.SpendIn(c, b, 17);
        Assert.Equal(5, c.Items.Count);
        DqkBundles.SpendIn(c, b, 16);
        Assert.Equal([bundle, a, d, sword], c.Items);
        Assert.Equal(2, bundle[0x39]);
        Assert.True(PodItems.Halve(c, bundle));
        Assert.Equal([d, a, sword], c.Items);
        bundle = Bundle(a, d);
        c.Items.Clear();
        c.Items.AddRange([bundle, a, d, sword]);
        sword[0x34] = 1; // readied: sorted before the bundle, whose scrolls stay behind it
        Assert.True(PartyTools.SortItems(c, g.Content.ItemTypes()!));
        Assert.Equal([sword, bundle, a, d], c.Items);
        Assert.False(PartyTools.SortItems(c, g.Content.ItemTypes()!));
        sword[0x34] = 0;
        Assert.True(DqkItems.FitsVault([.. Enumerable.Repeat(sword, 47)], c, bundle));
        Assert.False(DqkItems.FitsVault([.. Enumerable.Repeat(sword, 48)], c, bundle));
        DqkBundles.Remove(c, bundle);
        Assert.Equal([sword], c.Items);
    }

    [DqkFact]
    public void The_town_screens_open_and_the_vault_keeps_its_items()
    {
        var player = new WanderingPlayer(0, leaves: true);
        var g = Saved(player);
        var c = g.Memory.Party!.Current!;
        g.Vm.PodTreasureMoney[0] = 77;
        g.VaultFile = new DqkVault(1234, 5, 6, [Item(g, 5), Item(g, 9)]).Write();
        g.Hooks.Vault!(g);
        var v = DqkVault.Read(g.VaultFile!);
        Assert.Equal((1234u, 5u, 6u, 2), (v.Steel, v.Gems, v.Jewelry, v.Items.Count));
        g.Hooks.View!(g);
        g.Hooks.Cast!(g);
        g.Hooks.Temple!(g);
        g.Hooks.Shop!(g, 1);
        Assert.Empty(player.RefusedWords);
        c.Items.Clear();
        c.Items.Add(Item(g, 5));
        Assert.Equal((ushort)((c.Items[0][0x3A] | c.Items[0][0x3B] << 8) / 2), PodItems.SellPrice(c.Items[0], true));
    }

    [DqkFact]
    public void Memorized_spells_are_learned_by_resting()
    {
        var g = Saved(new WanderingPlayer(0, leaves: true));
        var c = g.Memory.Party!.Members.First(m => m.Name.StartsWith("MAIG"));
        PodRecordView r = c.Record;
        for (int i = 0; i < DqkCamp.MemorisedCount; i++)
            r[DqkCamp.Memorised + i] = 0;
        Assert.Equal(2, DqkCamp.MoonBonus(c, g.Memory.PodGlobals, g.SpellClass, g.SpellLevel));
        Assert.Equal(3, new PodCampMagic(g.SpellClass, g.SpellLevel).SlotsLeft(c, 3, 1, out _)); // a cleric of Mishakal
        r[DqkCamp.Memorised] = 0x80 | 3; // Cure Light Wounds, being learned
        r[DqkCamp.Memorised + 1] = 0x80 | 15;
        var rest = PodHostScreens.NewRest(g);
        g.Memory.PodGlobals[0x15] = 4;
        g.Camp.RestTime[CampTime.Hours] = 9;
        rest.Run(new Quiet(), display: false);
        Assert.Equal((3, 15), ((int)Math.Min(r[DqkCamp.Memorised], r[DqkCamp.Memorised + 1]), (int)Math.Max(r[DqkCamp.Memorised], r[DqkCamp.Memorised + 1])));
    }

    /// <summary>Scribe (0x45613) from a bundle, the rest (0x4525C) and the scroll it leaves (0x59AEE): the spell is in the book, the bundle a single scroll.</summary>
    [DqkFact]
    public void A_spell_is_scribed_from_a_bundle_by_resting()
    {
        var g = Saved(new WanderingPlayer(0, leaves: true));
        var c = g.Memory.Party!.Members.First(m => m.Name.StartsWith("ALAR"));
        g.Memory.Party.SetCurrent(c);
        foreach (var m in g.Memory.Party.Members)
            for (int i = 0; i < DqkCamp.MemorisedCount; i++)
                m.Record[DqkCamp.Memorised + i] &= 0x7F; // nothing else to prepare
        byte[] a = Scroll(15), b = Scroll(16), bundle = Bundle(a, b);
        c.Items.Clear();
        c.Items.AddRange([bundle, a, b]);
        c.PoolsRecord[PodSpellLists.Book + 15] = 0;
        var ui = System.Reflection.DispatchProxy.Create<IPodMagicUi, DqkGateProgramTests.Answers>();
        var picks = new Queue<(int, bool)>([(0, false), (15, true), (0, true), (0, true)]); // no marks yet; the spell; done; the marks, kept
        ((DqkGateProgramTests.Answers)(object)ui).By["List"] = _ => picks.Dequeue();
        var magic = new PodCampMagic(g.SpellClass, g.SpellLevel) { Readable = _ => true };
        new PodCampSpells(g.Memory, magic, ui).RunScribe();
        Assert.Equal(0x80 | 15, a.Skip(PodCampMagic.ScrollBytes).Take(3).Max());
        magic.RestForPreparation(PodHostScreens.NewRest(g), new Quiet());
        Assert.NotEqual(0, c.PoolsRecord[PodSpellLists.Book + 15]);
        Assert.Same(b, Assert.Single(c.Items));
    }

    private sealed class Quiet : ICampRestUi
    {
        public bool ChooseRestTime(RestTimeMenu menu) => true;
        public bool StopAsked() => false;
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone) { }
        public void Memorised(EclCharacter c, int spell) { }
        public void Scribed(EclCharacter c, int spell) { }
        public void Interrupted() { }
    }

    [DqkFact]
    public void Fix_heals_and_lifts_what_her_slots_can()
    {
        var g = Saved(new WanderingPlayer(0, leaves: true));
        var members = g.Memory.Party!.Members;
        foreach (var c in members)
            c.Hp = 5;
        members[0].Pools[0x1ED] = 7;
        members[1].Pools[0x1ED] = 7;
        var statue = Item(g, 5);
        (statue[0x3D], statue[PodItems.Readied]) = (DqkItems.StatueSpell, 1);
        members[1].Items.Add(statue);
        var mage = members[4].Pools;
        mage[0x194] = 2; // two level 6 mage spells: Stone to Flesh
        var said = new List<string>();
        var fix = PodHostScreens.NewFix(g, PodHostScreens.NewRest(g), (c, m) => said.Add($"{c.Name} {m}"));
        fix.Run(new Quiet());
        output.WriteLine(string.Join(", ", said) + " | " + string.Join(' ', members.Select(m => $"{m.Hp}/{m.HpMax}")));
        Assert.Equal(0, members[0].Pools[0x1ED]);
        Assert.Equal(7, members[1].Pools[0x1ED]);
        Assert.True(members.Sum(m => m.Hp) > 60);
    }

    [DqkFact]
    public void The_ring_of_wizardry_doubles_the_fifth_and_forgets_them_again()
    {
        var g = Saved(new WanderingPlayer(0, leaves: true));
        var c = g.Memory.Party!.Members.First(m => m.Name.StartsWith("ALAR"));
        PodRecordView r = c.Record;
        int plain = r[PodReady.MageFifth];
        DqkItems.Wizardry(c, true, g.Recalc!.D);
        Assert.Equal(plain * 2, r[PodReady.MageFifth]);
        byte fifth = (byte)Enumerable.Range(1, 126).First(s => g.SpellClass(s) == 2 && g.SpellLevel(s) == 5);
        for (int i = 0; i < DqkCamp.MemorisedCount; i++)
            r[DqkCamp.Memorised + i] = i < plain * 2 ? fifth : (byte)0;
        DqkItems.Wizardry(c, false, g.Recalc.D);
        Assert.Equal(plain, r[PodReady.MageFifth]);
        Assert.Equal(plain, Enumerable.Range(0, DqkCamp.MemorisedCount).Count(i => r[DqkCamp.Memorised + i] == fifth));
    }

    [DqkFact]
    public void Items_are_readied_used_deposited_and_taken_on_the_live_screens()
    {
        var player = new WanderingPlayer(0, leaves: true);
        var g = Saved(player);
        var c = g.Memory.Party!.Members.First(m => m.Name.StartsWith("MAIG"));
        g.Memory.Party.SetCurrent(c);
        c.Items.Clear();
        byte[] a = Scroll(15), b = Scroll(16), bundle = Bundle(a, b);
        c.Items.AddRange([bundle, a, b]);
        var rows = DqkCamp.Scrolls(7, c, bundle, g.SpellClass, g.SpellLevel, _ => 11, (_, _) => false);
        Assert.Equal([15, 16], rows.Select(x => x.Spell));
        g.Memory.GameMode = 10;
        g.Vm.PodTreasureItems.Clear();
        var calls = new Deposits();
        PodItemsRules.Command(c, bundle, 3, 10, false, g.Vm.PodTreasureItems, PodItemsTexts.Plain, calls);
        Assert.Empty(c.Items);
        Assert.Equal(3, g.Vm.PodTreasureItems.Count);
        var file = new DqkVault(0, 0, 0, [.. g.Vm.PodTreasureItems]).Write();
        Assert.Equal(3, DqkVault.Read(file).Items.Count);
    }

    [DqkFact]
    public void A_paladin_lays_hands_once_a_day_and_ends_the_rot()
    {
        var g = Saved(new WanderingPlayer(0, leaves: true));
        var c = g.Memory.Party!.Members[0];
        PodRecordView r = c.Record;
        r[0xAE] = 3; // a paladin
        r[FightSpells.PodLevels + 3] = 9;
        Assert.True(PodTownScreens.CanLay(c, 2));
        c.Effects.Add([PodPaladin.DqkHealedToday, 0, 0, 0, 0, 0, 0, 0, 0]);
        Assert.False(PodTownScreens.CanLay(c, 2));
        Assert.Contains((byte)0xB9, PodTemple.DiseasesOf(c));
    }

    /// <summary>0x5E2A7 case 0 with effect 0x8C outside a fight (0x59A29): who readies the item turns to stone, and FIX leaves him so.</summary>
    [DqkFact]
    public void Readying_the_statue_item_turns_its_owner_to_stone()
    {
        var g = Saved(new WanderingPlayer(0, leaves: true));
        var c = g.Memory.Party!.Members.First(m => m.Items.Any(i => i[0x34] != 0 && i[0x36] == 0) && m.PoolsRecord[0x1ED] == 0);
        byte[] item = c.Items.First(i => i[0x34] != 0 && i[0x36] == 0);
        // the Items page's own entry (ItemsCalls.Ready of PodHostScreens.Temple.cs)
        var ready = typeof(PodHostScreens).GetMethod("ReadyEntry", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        ready.Invoke(null, [g, c, item, null]);
        Assert.Equal(0, item[0x34]);
        Assert.Equal(0, c.PoolsRecord[0x1ED]);
        (item[0x3D], item[0x3E]) = (DqkItems.StatueSpell, 0x80);
        g.Memory.GameMode = 2;
        ready.Invoke(null, [g, c, item, null]);
        Assert.NotEqual(0, item[0x34]);
        Assert.Equal((7, 0, 0), (c.PoolsRecord[0x1ED], c.PoolsRecord[0x1EE], c.Hp));
        Assert.True(DqkItems.Statue(c));
        var needs = new PodCampFix.Counts();
        new PodCampFix(PodHostScreens.NewRest(g)).Needs(needs);
        Assert.Equal(0, needs.NeedStoned);
    }

    /// <summary>The deposit's calls: everything may go, nothing is shown.</summary>
    private sealed class Deposits : IPodItemsCalls
    {
        public string Name(byte[] item) => "";
        public void Ready(byte[] item) { }
        public void Message(string text) { }
        public bool IsScroll(byte[] item) => false;
        public void Use(byte[] item, ref bool done) { }
        public bool LetGo(byte[] item) => true;
        public void TradeItem(byte[] item) { }
        public void Box(string text) { }
        public void Wait() { }
        public bool YesNo(string prompt) => true;
        public void Remove(EclCharacter member, byte[] item) => DqkBundles.Remove(member, item);
        public void ClearBox() { }
        public void Halve(byte[] item) { }
        public void Join(byte[] item) { }
        public void Sell(byte[] item) { }
        public void Id(byte[] item) { }
    }

    [DqkFact]
    public void A_new_game_has_the_moons_and_every_save_of_the_original_goes_round()
    {
        var g = Saved(new WanderingPlayer(0, leaves: true));
        g.NewDqk();
        Assert.Equal([2, 2, 2], g.Memory.PodGlobals.ToArray()[0x1F9..0x1FC]);
        Assert.Equal(0, g.Memory.PodGlobals[0x38]);
        string? dir = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && dir is null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "dosbox-v1.1", "saves") is var p && Directory.Exists(p))
                dir = p;
        int files = 0;
        foreach (char letter in dir is null ? "" : "BCDEF")
        {
            var bytes = File.ReadAllBytes(Path.Combine(dir!, $"SAVGAM{letter}.QSV"));
            g.LoadOriginal(bytes, _ => null, letter);
            var back = DqkEngineSave.ToOriginalFiles(g.Save(letter), letter).First(f => f.Name == $"SAVGAM{letter}.QSV").Bytes;
            var (was, now) = (DqkSave.Read(bytes), DqkSave.Read(back));
            Assert.Equal(was.GlobalBytes, now.GlobalBytes);
            Assert.Equal((was.Mode, was.WallSet, was.Word1035), (now.Mode, now.WallSet, now.Word1035));
            Assert.Equal(was.Position, now.Position);
            Assert.Equal(was.Members.Select(m => (m.Name, m.Hp, m.Items.Count)), now.Members.Select(m => (m.Name, m.Hp, m.Items.Count)));
            files++;
        }
        output.WriteLine($"{files} saves");
        Assert.True(dir is null || files == 5);
    }

    /// <summary>A player who picks another answer each time, so that a script's loops end; the menus are bounded.</summary>
    private sealed class WanderingPlayer(int seed, bool leaves = false) : IPodPlayer
    {
        private readonly PodGameTests.QueuePlayer _log = new();
        private int _n = seed, _menus;
        public void Print(string text, bool clearFirst) { }
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            if (++_menus > 400)
                throw new EndOfPlay();
            return (ushort)(items.Count == 0 ? 0 : leaves ? items.Count - 1 : _n++ % items.Count);
        }
        public int InputNumber() => _n++ % 3 == 2 ? 999 : _n % 7;
        public string InputString() => "X";
        public void WaitKey() { }
        public bool KeyWaiting() => false;
        public void BottomLine(string text, byte ink, int milliseconds) { }
        public int? PickMember(string prompt) => 0;
        public void Refused(string what) => RefusedWords.Add(what);
        public HashSet<string> RefusedWords { get; } = [];
        public (int Answer, bool Extended) MemberKeyMenu(string? prompt, IReadOnlyList<string> words) => (Menu(prompt, words, false), false);
        public (byte Key, int? Row) ListKeys(string? prompt, IReadOnlyList<string> rows, PodListWindowSpec spec) => _log.ListKeys(prompt, rows, spec);
        public void Page(IReadOnlyList<PodPageDraw> draws) { }
    }

    private sealed class EndOfPlay : Exception;

    private sealed class Sink(Action<EclTraceStep> step) : IEclTraceSink
    {
        public void Step(EclTraceStep s) => step(s);
        public void Event(string kind, IReadOnlyDictionary<string, string> fields) { }
    }

    [DqkFact]
    public void Every_vector_of_every_script_runs()
    {
        var found = new SortedDictionary<string, int>();
        int ran = 0, scripts = 0;
        var content = GameModule.OpenContent(Module());
        bool Exists(int id) => content.ScriptDisk(id) is not null;
        void Note(string s) => found[s] = found.GetValueOrDefault(s) + 1;
        var fight = PodHostScreens.RunFight;
        PodHostScreens.RunFight = f => f.State.RoundLimit = 0;
        var started = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            for (int id = 1; id < 256; id++)
            {
                if (!Exists(id))
                    continue;
                scripts++;
                for (int v = 0; v < 5; v++)
                    for (int seed = 0; seed < 2; seed++)
                    {
                        Assert.True(started.Elapsed < TimeSpan.FromMinutes(4), $"too long, at script {id}");
                        var player = new WanderingPlayer(seed);
                        var g = Saved(player);
                        var last = new Queue<string>();
                        g.Memory.PodGlobals[0x15] = 4; // the script he came from
                        g.Vm.LoadScript(id);
                        g.Vm.Trace = new Sink(step =>
                        {
                            last.Enqueue($"{step.Pc:X4}:{step.Op:X2}");
                            if (last.Count > 24)
                                last.Dequeue();
                            foreach (var d in step.Diagnostics) Note($"step 0x{step.Op:X2}: {d}");
                        });
                        try
                        {
                            var end = g.Vm.RunVector(v, 20_000);
                            ran++;
                            if (end.Reason is EclStopReason.UnhandledOpcode or EclStopReason.Fault or EclStopReason.Budget)
                                Note($"{end.Reason} {end.Message} (script {id} vector {v}) {(end.Reason == EclStopReason.Budget ? string.Join(' ', last) : "")}");
                        }
                        catch (EndOfPlay)
                        {
                            Note("menus without end");
                        }
                        catch (Exception e)
                        {
                            Note($"{e.GetType().Name} {e.Message.Split('\n')[0]} (script {id}) {e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("GoldBox."))?.Trim()}");
                        }
                        foreach (var d in g.Vm.Diagnostics)
                            Note("vm: " + d);
                        foreach (var r in player.RefusedWords)
                            Note("refused: " + r);
                    }
            }
        }
        finally
        {
            PodHostScreens.RunFight = fight;
        }
        output.WriteLine($"{scripts} scripts, {ran} runs, {started.Elapsed.TotalSeconds:F0} s");
        foreach (var (k, n) in found)
            output.WriteLine($"{n,5} {k}");
        Assert.True(scripts > 30, $"{scripts} scripts");
        // the start menu comes with the Client's flow; script 64 goes back to a script number the test did not set
        Assert.DoesNotContain(found.Keys, k => k.Contains("Exception") || k.Contains("nknown opcode") || k.Contains("not built") || (k.StartsWith("refused") && !k.EndsWith("START MENU")));
    }
}
