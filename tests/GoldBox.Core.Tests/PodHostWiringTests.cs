using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The PoD host's wiring of the lanes' Core ports (s176, docs/re/pod-explore.md "Host wiring"): the camp hook
/// (<see cref="PodHostScreens.Camp"/>: lane G's camp menu PoD tpov_006b:2829, Alter :172b, speed :15fa, difficulty :156e,
/// the rest for preparation :07c0 with the rest-time menu tpov_00b2:05f1 and the rest loop :0b81), the clock tpov_00b2:02e7
/// on one camp state from CLOCK, and DS:9CFE; the game's effect engine (PoD's handlers, PoD's rolls).
/// </summary>
[Collection("PodHostScreens")] // the static fight hooks (PodHostScreens.RunFight / StatRecalc / Chooser)
public class PodHostWiringTests
{
    private static PodGameTests.QueuePlayer Player(params ushort[] answers)
    {
        var p = new PodGameTests.QueuePlayer();
        foreach (var a in answers)
            p.Answers.Enqueue(a);
        return p;
    }

    /// <summary>The clock in minutes (counters 1..6 of global bytes 4..10).</summary>
    private static long Minutes(EclMemory m)
    {
        long t = 0, f = 1;
        for (int i = 1; i < 7; i++)
        {
            t += m.PodGlobals[PodClock.FirstGlobal + i] * f;
            f *= PodClock.Limits[i];
        }
        return t;
    }

    /// <summary>ROB's unready on the game (<c>tpov_0055:1399</c> → <c>tpov_00aa:1845</c>, s215 W4): a readied item of kind
    /// 0x89 taken from a member is unreadied and its handler <c>tpov_00aa:1675</c> (kind 9) removes effect 0x17 from that
    /// member, not only +0x34 cleared.</summary>
    [PodFact]
    public void Rob_unready_runs_the_item_handler_on_the_member()
    {
        var g = PodGameTests.ShippedA(Player());
        var who = g.Memory.Party!.Members[^1];
        var item = new byte[63];
        item[0x2E] = 5;
        item[0x34] = 1;
        item[0x3E] = 0x89;
        who.Items.Add(item);
        var effect = new byte[10];
        effect[0] = 0x17;
        who.Effects.Add(effect);
        Assert.NotNull(g.Vm.PodUnready);
        g.Vm.PodUnready!(who, item);
        Assert.Equal(0, item[0x34]);
        Assert.DoesNotContain(who.Effects, e => e[0] == 0x17);
    }

    /// <summary>ROB taking a cursed readied item (+0x36): PoD <c>tpov_00aa:1845</c> prints its "It's Cursed!" line itself,
    /// leaves +0x34 set, and ROB takes the item all the same.</summary>
    [PodFact]
    public void Rob_unready_of_a_cursed_item_shows_its_line()
    {
        var p = new PodGameTests.QueuePlayer();
        var g = PodGameTests.ShippedA(p);
        var who = g.Memory.Party!.Members[^1];
        var item = new byte[63];
        item[0x2E] = 5;
        item[0x34] = 1;
        item[0x36] = 1;
        who.Items.Add(item);
        g.Vm.PodUnready!(who, item);
        Assert.Equal(1, item[0x34]);
        Assert.Contains(p.Log, l => l.StartsWith("bottom It's Cursed!"));
    }

    /// <summary>Halve on a single item: PoD's line on the message row (<c>tpov_00aa:1b54</c> through <c>tpov_00ec:1aac</c>, no
    /// key), not the refusal of a screen without program data (s233).</summary>
    [PodFact]
    public void Halve_of_a_single_item_shows_its_line()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        var program = PodProgram.Open(PodData.Dir!);
        var who = g.Memory.Party!.Members[0];
        who.Items.Clear();
        var item = new byte[63];
        item[0x2E] = 5;
        who.Items.Add(item);
        int at = PodItemsRules.ItemsEntries(who, g.Memory.GameMode, g.Memory.PodGlobals[1], g.Memory.PodGlobals[0x13], false).ToList()
            .IndexOf(ItemsEntry.Halve);
        Assert.True(at >= 0);
        player.ListAnswers.Enqueue(((byte)at, 0));
        PodHostScreens.ItemsPage(g, who, program);
        Assert.Single(who.Items);
        Assert.Contains(player.Log, l => l.StartsWith("bottom ", StringComparison.Ordinal) && l.Contains("halve", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(player.Log, l => l.StartsWith("refused", StringComparison.Ordinal));
    }

    /// <summary>The camp's Alter DROP on PoD (backlog step 18b, leftover of merge step 3): offered with more than one
    /// member (<c>tpov_006b:172b</c>), PoD's Drop <c>tpov_0075:23ca</c> (<see cref="PodDrop"/>, its oracle in
    /// <c>PodAddTests</c>): the gate, both questions Yes, the current member out and the party size down; a No keeps it.</summary>
    [PodFact]
    public void Camp_alter_drop_runs_pods_drop()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        var party = g.Memory.Party!;
        int size = party.Members.Count;
        Assert.True(size > 1);
        byte count = g.Memory.PodGlobals[PodClock.PartySizeGlobal];
        var who = party.Current!;
        // camp ALTER (4); Alter DROP (1); the gate's Select (0); Drop forever? Yes (0); No (1): kept; Alter EXIT (6); camp EXIT (6)
        foreach (var a in new ushort[] { 4, 1, 0, 0, 1, 6, 6 })
            player.Answers.Enqueue(a);
        Assert.False(PodHostScreens.Camp(g));
        Assert.Equal(size, party.Members.Count);
        // again with both Yes
        foreach (var a in new ushort[] { 4, 1, 0, 0, 0, 6, 6 })
            player.Answers.Enqueue(a);
        Assert.False(PodHostScreens.Camp(g));
        Assert.Equal(size - 1, party.Members.Count);
        Assert.DoesNotContain(who, party.Members);
        Assert.Equal(count - 1, g.Memory.PodGlobals[PodClock.PartySizeGlobal]);
        Assert.DoesNotContain(player.Log, l => l.Contains("refused DROP", StringComparison.Ordinal));
        Assert.Empty(player.Answers);
    }

    [PodFact]
    public void Camp_alter_sets_the_speed_and_the_difficulty_and_leaves_the_mode()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        var m = g.Memory;
        byte speed = (byte)Math.Min(m.PodGlobals[PodGameSpeed.SpeedGlobal], (byte)8);
        m.PodGlobals[PodGameSpeed.SpeedGlobal] = speed;
        byte mode = m.GameMode;
        // camp ALTER (4); Alter SPEED (2); speed SLOWER then EXIT; Alter LEVEL (4) CHAMPION (4); Alter ANIM (5); Alter EXIT
        // (6, the shell's line); camp EXIT (6)
        ushort slower = (ushort)(speed > 0 ? 1 : 0);
        foreach (var a in new ushort[] { 4, 2, slower, 2, 4, 4, 5, 6, 6 })
            player.Answers.Enqueue(a);
        Assert.False(PodHostScreens.Camp(g));
        Assert.Equal(speed + 1, m.PodGlobals[PodGameSpeed.SpeedGlobal]);
        Assert.Equal(5, m.PodGlobals[PodDifficulty.DifficultyGlobal]);
        Assert.Equal(0, m.CotabAnimationOn); // ANIM: the view picture's colours stay still
        Assert.Equal(mode, m.GameMode);
        Assert.Contains("menu Order/Drop/Speed/Icon/Level/Anim/Exit", player.Log); // the shell's Alter
        Assert.Contains("menu Save/View/Magic/Rest/Alter/Fix/Exit", player.Log); // PodCamp.Menu, DS:32A5 (lane W2)
        Assert.Empty(player.Answers);
    }

    /// <summary>The module's <c>features</c> block on PoD's camp (step 18c, s207 lane D): an add-on with <c>campFix:
    /// false</c> over the imported PoD module leaves FIX off the camp line where REST is offered; without the block FIX is
    /// there. (Live, save A's Phlan is rest-certain on every load, so REST and FIX are both gone there either way.)</summary>
    [PodFact]
    public void Camp_fix_forbidden_by_the_module_leaves_fix_off_pods_camp_line()
    {
        var dir = new TempFolder().Path;
        var root = Path.Combine(dir, "nofix");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, GoldBox.Data.Module.ModuleManifest.FileName),
            "{ \"formatVersion\": \"0.2\", \"id\": \"nofix\", \"dependsOn\": [{ \"id\": \"pod\" }], \"features\": { \"campFix\": false } }");
        string pod = PodGameTests.Module();
        foreach (bool forbidden in new[] { false, true })
        {
            var player = Player();
            var content = forbidden
                ? GoldBox.Data.Module.GameModule.OpenContent(root, [Path.GetDirectoryName(pod)!])
                : GoldBox.Data.Module.GameModule.OpenContent(pod);
            Assert.Equal(!forbidden, GoldBox.Data.Module.ModuleFeatures.Of(content).CampFix);
            var g = new PodGame(content, player, 1);
            g.LoadSave(Path.Combine(pod, "saves", "a.json"));
            g.Memory.PodGlobals[PodClock.SafeTicksGlobal] = 0; // REST offered (not rest-certain)
            player.Answers.Enqueue((ushort)(forbidden ? 5 : 6)); // camp EXIT
            Assert.False(PodHostScreens.Camp(g));
            Assert.Contains(forbidden ? "menu Save/View/Magic/Rest/Alter/Exit" : "menu Save/View/Magic/Rest/Alter/Fix/Exit",
                player.Log);
            Assert.Empty(player.Answers);
        }
    }

    [PodFact]
    public void Camp_rest_runs_the_rest_time_menu_and_the_clock_on_the_camp_state()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        var m = g.Memory;
        m.PodGlobals[PodClock.SafeTicksGlobal] = 0; // no interruption roll
        var magic = new PodCampMagic(_ => 0, g.SpellLevel);
        int prep = m.Party!.Members.Max(magic.PrepMinutes);
        long before = Minutes(m);
        // camp REST (3); rest-time menu HOURS (2), ADD (4), REST (0); camp EXIT (6)
        foreach (var a in new ushort[] { 3, 2, 4, 0, 6 })
            player.Answers.Enqueue(a);
        Assert.False(PodHostScreens.Camp(g));
        long rested = (prep + 60 + 4) / 5 * 5;
        Assert.Equal(before + rested, Minutes(m));
        Assert.False(g.Camp.RestTimeLeft);
        Assert.Same(g.Camp, m.PodCamp);
        Assert.Contains(player.Log, l => l.StartsWith("menu Rest/", StringComparison.Ordinal) || l.StartsWith("menu REST/", StringComparison.Ordinal));
    }

    /// <summary>A key during the rest (PoD <c>tpov_00b2:0b81</c> at <c>:0c4a</c>-<c>:0c8f</c>: root:6977, then
    /// <c>tpov_0108:2254</c>("Stop Resting?", Yes lit)): Yes stops the rest short of its time, No rests on.</summary>
    [PodFact]
    public void Camp_rest_stops_on_a_key_and_a_yes()
    {
        foreach (bool yes in new[] { true, false })
        {
            var player = Player();
            var g = PodGameTests.ShippedA(player);
            var m = g.Memory;
            m.PodGlobals[PodClock.SafeTicksGlobal] = 0; // no interruption roll
            var magic = new PodCampMagic(_ => 0, g.SpellLevel);
            int prep = m.Party!.Members.Max(magic.PrepMinutes);
            long before = Minutes(m);
            int asked = yes ? 1 : 2; // an hour and the preparation: two drawn lines, so two asks
            for (int i = 0; i < asked; i++)
                player.KeysWaiting.Enqueue(true); // a key at the first polls after a drawn line
            // camp REST (3); rest-time menu HOURS (2), ADD (4), REST (0); Stop Resting? Yes (0) once / No (1) twice;
            // camp EXIT (6)
            foreach (var a in new ushort[] { 3, 2, 4, 0 })
                player.Answers.Enqueue(a);
            for (int i = 0; i < asked; i++)
                player.Answers.Enqueue((ushort)(yes ? 0 : 1));
            player.Answers.Enqueue(6);
            PodHostScreens.Camp(g);
            long rested = Minutes(m) - before;
            long full = (prep + 60 + 4) / 5 * 5;
            Assert.Equal(asked, player.Log.Count(l => l == "menu Yes/No"));
            Assert.Empty(player.Answers);
            if (yes)
                Assert.True(rested > 0 && rested < full, $"rested {rested} of {full}");
            else
                Assert.Equal(full, rested);
        }
    }

    [PodFact]
    public void Clock_carries_a_year_into_ds_9cfe_and_ages_the_party()
    {
        var g = PodGameTests.ShippedA(Player());
        var m = g.Memory;
        var ages = m.Party!.Members.Select(c => c.Word(GameClock.AgeOffset)).ToList();
        m.PodGlobals[PodClock.FirstGlobal + 6] = 99;
        Assert.False(g.YearCarried);
        g.Vm.Host.AdvanceClock(1, 6); // CLOCK 1 year (PoD tpov_0040:1b23 → tpov_00b2:02e7)
        Assert.True(g.YearCarried);
        Assert.True(m.PodYearCarried);
        Assert.Equal(ages.Select(a => (ushort)(a + 1)), m.Party.Members.Select(c => c.Word(GameClock.AgeOffset)));
    }

    [PodFact]
    public void The_game_runs_pods_effect_handlers_with_pods_rolls()
    {
        var g = PodGameTests.ShippedA(Player());
        Assert.True(g.Effects.PodRolls);
        Assert.Same(g.EffectUnit, g.Effects.PodEngine);
        Assert.NotNull(g.Kit);
        Assert.NotNull(g.EffectUnit.SpellTable);
        // An effect's end goes through the removal tpov_00e2:0104: the record leaves the list.
        var c = m(g).Party!.Members[0];
        var rec = new byte[] { 0x01, 5, 0, 0, 0, 0, 0, 0, 0 };
        c.Effects.Add(rec);
        g.ExpireEffect(c, rec);
        Assert.DoesNotContain(rec, c.Effects);
        static EclMemory m(PodGame g) => g.Memory;
    }
    private sealed class SoundLog : IPodSoundOutput
    {
        public List<string> Calls { get; } = [];
        public void LoadSong(int block) => Calls.Add($"load {block}");
        public void MusicCall(int function) => Calls.Add($"call {function}");
        public bool DigPakPresent => true;
        public void PlaySample(int block) => Calls.Add($"sample {block}");
    }

    /// <summary>SOUND (PoD tpov_0040:24cd) and the step's word DS:3DFE (PoD tpov_0068:00ab) on lane K's unit
    /// (root:5a31 / root:5a00): a song loads and starts; a step plays effect 10 = ZOUNDS block 9, stopping the song.</summary>
    [PodFact]
    public void Sound_hook_plays_songs_and_the_step_effect_on_the_sound_unit()
    {
        var player = Player(1); // No to the tour
        var g = PodGameTests.ShippedA(player);
        var log = new SoundLog();
        var unit = new PodSoundUnit(log) { Mode = 3 };
        PodHostScreens.AttachSound(g.Hooks, unit);
        g.Hooks.Sound!(true, 2);
        Assert.Equal(["load 2", "call 1"], log.Calls);
        g.Begin();
        log.Calls.Clear();
        for (int turn = 0; turn < 4 && g.Loop.LastStep != PodStepKind.Moved3D; turn++)
        {
            g.Loop.Execute(PodCommand.Forward);
            if (g.Loop.LastStep != PodStepKind.Moved3D)
                g.Loop.Execute(PodCommand.TurnRight);
        }
        Assert.Equal(PodStepKind.Moved3D, g.Loop.LastStep);
        Assert.Contains("sample 9", log.Calls);
        Assert.Equal(0, unit.MusicState); // any effect stops the song (root:5a00)
        unit.ToggleSound();
        Assert.Equal(5, unit.Mode);
        PodHostScreens.TitleMusic(unit); // refused in mode 5
        Assert.DoesNotContain("load 1", log.Calls);
    }
    /// <summary>The main program's song stop (PoD root:5a98 / root:5a1b) reaches the sound unit (function 3).</summary>
    [Fact]
    public void Stop_music_hook_stops_the_song_on_the_sound_unit()
    {
        var hooks = new PodHooks();
        var log = new SoundLog();
        var unit = new PodSoundUnit(log) { Mode = 3 };
        PodHostScreens.AttachSound(hooks, unit);
        hooks.Sound!(true, 2);
        hooks.StopMusic!();
        Assert.Equal(["load 2", "call 1", "call 3"], log.Calls);
        Assert.Equal(0, unit.MusicState);
    }

    /// <summary>
    /// DAMAGE's apply PoD tpov_0055:157f on the game host (s186): the line ("  " + name + the program's words) and the hit
    /// tpov_00ec:2851: a few points lower the HP; more than HP + 10 says "dies" and the member is dead (status 6, out of
    /// play); a member out of play is left alone. SETUPMON's distance tpov_0055:03d7 is at most 2.
    /// </summary>
    [PodFact]
    public void Damage_apply_prints_the_line_and_hits_through_the_programs_rules()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        g.Begin();
        IEclHost host = new PodGameHost(g);
        var party = g.Memory.Party!;
        var a = party.Members[0];
        var b = party.Members[1];
        byte hp = a[CreatureField.Hp];
        player.Log.Clear();
        host.PodApplyDamage(a, 1);
        Assert.Equal(hp - 1, a[CreatureField.Hp]);
        Assert.Contains(player.Log, l => l.StartsWith("print   " + a.Name, StringComparison.Ordinal) && l.Contains('1'));
        host.PodApplyDamage(b, b[CreatureField.Hp] + 11);
        Assert.Equal(0, b[CreatureField.InPlay]);
        Assert.Equal((byte)CreatureStatus.Dead, b[CreatureField.Status]);
        int lines = player.Log.Count;
        host.PodApplyDamage(b, 5); // out of play: nothing
        Assert.Equal(lines, player.Log.Count);
        Assert.InRange(host.PodDistanceAhead(), 0, 2);
    }

    /// <summary>SHOP's stock hook answers set 3 from GAME.EXE's tables (PoD tpov_0040:251f, lane H: 11 ids).</summary>
    [PodFact]
    public void Shop_stock_hook_reads_the_programs_sets()
    {
        var g = PodGameTests.ShippedA(Player());
        PodHostScreens.AttachTown(g.Hooks, PodProgram.Open(PodData.Dir!));
        Assert.Equal(11, g.Hooks.ShopStock!(g, 3).Count);
        Assert.NotNull(g.Hooks.Shop); // PodHostScreens.Shop with the program (the coin screens' texts)
    }

    /// <summary>Buy on the shop screen (lane H's PoD tpov_0052:0484 / :035e): the item copied, the price paid in
    /// platinum, and the carried weight 0x1E1 left as the copy step's recount had it (no recount after paying).</summary>
    [PodFact]
    public void Shop_buy_pays_and_does_not_recount_after_payment()
    {
        var player = Player(0, 5); // BUY; the line's EXIT (Buy View Pool Appraise Ammo Exit)
        player.ListAnswers.Enqueue((0, 0)); // Buy's list: the first row; then out of answers, Exit
        var g = PodGameTests.ShippedA(player);
        var who = g.Memory.Party!.Current!;
        var item = (byte[])who.Items[0].Clone();
        item[0x39] = 0; // not counted: no join
        g.Vm.PodTreasureItems.Add(item);
        g.Memory.PodGlobals[PodHostScreens.PriceClassGlobal] = 16;
        ushort price = PodShop.Price(item, 16);
        who.SetWord(PodShop.Platinum, (ushort)(price + 500));
        int count = who.Items.Count;
        PodHostScreens.Shop(g, 3);
        Assert.Equal(count + 1, who.Items.Count);
        Assert.Equal(500, who.Word(PodShop.Platinum));
        ushort weight = who.Word(PodShop.CarriedWeight);
        // the same member recounted with the platinum it had before paying gives the weight kept
        var before = new EclCharacter([.. who.Record], who.Record.Length);
        before.Items.AddRange(who.Items);
        before.SetWord(PodShop.Platinum, (ushort)(price + 500));
        PodShop.Recount(before);
        Assert.Equal(before.Word(PodShop.CarriedWeight), weight);
    }

    /// <summary>The vault (COMBAT with global byte 0x30, PoD tpov_0046:000e through <see cref="PodVaultLoops"/>): Items,
    /// an item deposited from the Items page, Exit; the game's vault holds it, the save
    /// keeps it, and a new adventure has none.</summary>
    [PodFact]
    public void Vault_deposits_an_item_and_the_save_keeps_it()
    {
        var player = new LabelPlayer();
        var g = new PodGame(GoldBox.Data.Module.GameModule.OpenContent(PodGameTests.Module()), player, 1);
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        var who = g.Memory.Party!.Current!;
        int at = who.Items.FindIndex(it => it[0x34] == 0 && !PodScrolls.Readable(it)); // not readied: may be let go
        var first = who.Items[at];
        player.Script("ITEMS", "#" + at, "Deposit", "Yes");
        int count = who.Items.Count;
        PodHostScreens.AttachTown(g.Hooks, null);
        g.Hooks.Vault!(g);
        // the words DS:3196 "View Pool ... Items Exit" (mixed case: each word one entry, s186)
        Assert.Contains(player.Menus, m => m.StartsWith("View/Pool/", StringComparison.Ordinal) && m.EndsWith("/Items/Exit", StringComparison.Ordinal));
        Assert.Equal(count - 1, who.Items.Count);
        var (_, items, _) = PodVault.Read(g.VaultFile!);
        Assert.Single(items);
        Assert.Equal(first.AsSpan(0x2E).ToArray(), items[0].AsSpan(0x2E).ToArray());
        Assert.Empty(g.Vm.PodTreasureItems);
        // an extra slot's save (no letter of its own) brings the same vault back
        var save = g.Save('C');
        var other = new PodGame(g.Content, player, 1);
        other.LoadEngineSave(save with { Pod = save.Pod! with { Slot = null } });
        Assert.Equal(g.VaultFile, other.VaultFile);
        other.NewAdventure();
        Assert.Null(other.VaultFile);
        // a second visit reads it back: TAKE is offered (the vault holds the item)
        player.Menus.Clear();
        g.Hooks.Vault!(g);
        Assert.StartsWith("View/Take/Pool/", player.Menus[0], StringComparison.Ordinal);
    }

    /// <summary>Answers menus by label (an item equal to it, case and spaces ignored, or "#n" for row n); out of labels,
    /// or with no match, the item "Exit" (else the last item).</summary>
    private sealed class LabelPlayer : IPodPlayer
    {
        private readonly Queue<string> _labels = new();
        public void Script(params string[] labels)
        {
            foreach (var l in labels)
                _labels.Enqueue(l);
        }
        public List<string> Menus { get; } = [];
        public void Print(string text, bool clearFirst) { }
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Menus.Add(string.Join("/", items));
            int exit = items.ToList().FindIndex(i => i.Trim().Equals("EXIT", StringComparison.OrdinalIgnoreCase));
            int fallback = exit >= 0 ? exit : items.Count - 1;
            if (_labels.Count == 0)
                return (ushort)fallback;
            string l = _labels.Peek();
            int k = l.StartsWith('#') ? int.Parse(l[1..], System.Globalization.CultureInfo.InvariantCulture)
                : items.ToList().FindIndex(i => i.Trim().Equals(l, StringComparison.OrdinalIgnoreCase));
            if (k < 0 || k >= items.Count)
                return (ushort)fallback;
            _labels.Dequeue();
            return (ushort)k;
        }
        public int InputNumber() => 0;
        public string InputString() => "";
        public void WaitKey() { }
        public int? PickMember(string prompt) => 0;
        public void Refused(string what) { }
    }

    private sealed class OutOfAnswers : Exception;

    /// <summary>Answers menus from a list and stops the game (an exception) when the list runs out.</summary>
    private sealed class ScriptPlayer(params ushort[] answers) : IPodPlayer
    {
        private readonly Queue<ushort> _answers = new(answers);
        public List<string> Menus { get; } = [];
        public List<string> Refusals { get; } = [];
        public void Print(string text, bool clearFirst) { }
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Menus.Add(string.Join("/", items));
            return _answers.Count > 0 ? _answers.Dequeue() : throw new OutOfAnswers();
        }
        public int InputNumber() => 0;
        public string InputString() => "";
        public void WaitKey() { }
        public int? PickMember(string prompt) => 0;
        public void Refused(string what) => Refusals.Add(what);
    }

    /// <summary>
    /// The bowyer end to end (DOSBox-X save shop, trace shop_buy: map 17, event 47, 0x3C set 3): Up onto the door, Yes,
    /// the shop lists set 3's eleven items from ITEM0's templates, Buy takes the first.
    /// </summary>
    [PodFact]
    public void Shop_save_lists_set_3_and_buys()
    {
        var pty = Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "shop", "SAVGAMA.PTY"));
        if (pty is null)
            return;
        var player = new ScriptPlayer(0, 0, 0, 0); // Yes, BUY, the first row and its word; then out of answers
        var g = new PodGame(GoldBox.Data.Module.GameModule.OpenContent(PodGameTests.Module()), player, 1);
        g.LoadOriginal(File.ReadAllBytes(pty), n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
        PodHostScreens.Attach(g.Hooks);
        PodHostScreens.AttachTown(g.Hooks, PodProgram.Open(PodData.Dir!));
        g.Begin();
        var who = g.Memory.Party!.Current!;
        int items = who.Items.Count;
        Assert.Throws<OutOfAnswers>(() => g.Loop.Execute(PodCommand.Forward));
        // Buy's list is shown again after the purchase (PoD tpov_0052:0484 loops until Exit)
        var lists = player.Menus.Where(m => m.EndsWith("/Exit", StringComparison.Ordinal) && !m.StartsWith("Buy", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(2, lists.Count);
        var list = lists[0];
        Assert.Equal(12, list.Split('/').Length); // 11 rows and Exit
        Assert.Equal(items + 1, who.Items.Count);
    }

    private static string? Fixture(string rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", rel);
            if (File.Exists(p))
                return p;
        }
        return null;
    }
    /// <summary>
    /// The fight hook (COMBAT, PoD tpov_005f:010e) on lanes C / D's kit: a made-up monster (a copy of a member, hostile)
    /// on the list is placed by the PoD start (FightPlacement.StartPod); the fight's effect engine is PoD's (handlers tpov_007c, rolls tpov_00e2:12c9).
    /// Without monsters the screen is refused.
    /// </summary>
    [PodFact]
    public void Fight_hook_runs_the_kit_with_pods_effects()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        PodHostScreens.Attach(g.Hooks);
        g.Hooks.Fight!(g);
        Assert.Contains("refused FIGHT", player.Log);
        var party = g.Memory.Party!;
        var src = party.Members[0];
        var monster = new EclCharacter([.. src.Record], src.Record.Length) { Name = "M" };
        monster[CreatureField.Hostile] = 1;
        party.Members.Add(monster);
        g.Vm.PodMonsters.Add(monster);
        var recalcs = new List<EclCharacter>();
        PodHostScreens.StatRecalc = recalcs.Add; // stand-in for tpov_00ec:0ebf (lane R)
        PodHostScreens.RunFight = _ => { }; // the start only (the rounds: PodFightHostingTests)
        try
        {
            g.Hooks.Fight!(g);
        }
        finally
        {
            PodHostScreens.StatRecalc = null;
            PodHostScreens.RunFight = null;
        }
        Assert.Contains(monster, recalcs);
        var fight = Assert.IsType<Fight>(PodHostScreens.LastFight);
        var fx = Assert.IsType<EffectHandlers>(fight.Effects);
        Assert.True(fx.PodRolls);
        Assert.NotNull(fx.PodEngine);
    }
    /// <summary>Lane G2's camp Magic menu (PoD tpov_006b:10ac) and Alter's Order (PoD tpov_006b:1445) from the camp hook:
    /// the Magic words offered and left; Order's two words (Select or Place, Exit; s186).</summary>
    [PodFact]
    public void Camp_magic_and_order_run_lane_g2s_menus()
    {
        // camp MAGIC (2), magic (the program's words DS:32CE, s185): the last word (Exit); camp ALTER (4), Alter ORDER (0),
        // Order SELECT (0), PLACE (0), EXIT (1), Alter EXIT (6, the shell's line), camp EXIT (6)
        var player = Player(2, 99, 4, 0, 0, 0, 1, 6, 6);
        var g = PodGameTests.ShippedA(player);
        Assert.False(PodHostScreens.Camp(g));
        Assert.Contains(player.Log, l => l.StartsWith("menu Cast/", StringComparison.Ordinal));
        int order = player.Log.IndexOf("menu Select/Exit");
        Assert.True(order >= 0);
        Assert.Equal("menu Place/Exit", player.Log.Skip(order + 1).First(l => l.StartsWith("menu", StringComparison.Ordinal)));
        Assert.Empty(player.Answers);
    }

    /// <summary>The Items page (the shell's, merge step 9) on PoD's list widget tpov_0108:1d45 in (1, 5)..(38, 22): the
    /// shell's words of the entries PoD offers (<see cref="PodTownScreens.ItemsEntries"/>) as its word table, under the
    /// member's heading; a word answers for the lit row.</summary>
    [PodFact]
    public void Items_page_lists_in_the_programs_window_with_its_words()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        var program = PodProgram.Open(PodData.Dir!);
        var who = g.Memory.Party!.Current!;
        var item = who.Items.First(i => i[0x34] != 0 && i[0x36] == 0);
        player.ListAnswers.Enqueue((0, who.Items.IndexOf(item))); // Ready on the item (unreadies it)
        PodHostScreens.ItemsPage(g, who, program);
        Assert.Equal(0, item[0x34]);
        Assert.Equal(2, player.Lists.Count); // the list again, then Exit (0x1B)
        var spec = player.Lists[0];
        var m = g.Memory;
        var offered = PodItemsRules.ItemsEntries(who, m.GameMode, m.PodGlobals[1], m.PodGlobals[0x13], false);
        Assert.Equal((1, 5, 0x26, 0x16, (byte)(offered.Count - 1)), (spec.Left, spec.Top, spec.Right, spec.Bottom, spec.Last));
        Assert.Equal(string.Join(" ", offered.Select(e => GoldBox.Core.Shell.ShellItems.Word(e)).Select(w => w[0] + w[1..].ToLowerInvariant())), spec.Word);
        Assert.Equal(Enumerable.Range(0, offered.Count), spec.Shown);
        Assert.Empty(player.PageShown); // taken down after the page (no View around it)
    }

    /// <summary>s187: the Items page keeps its lit row between asks (PoD tpov_00aa:1067's var index [bp-0xF], 0 at the
    /// page's start, passed to tpov_0108:1d45 each time): the first list opens on row 0, the next on the row last picked.</summary>
    [PodFact]
    public void Items_page_shows_the_list_again_on_the_row_last_picked()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        var program = PodProgram.Open(PodData.Dir!);
        var who = g.Memory.Party!.Current!;
        var item = who.Items.Last(i => i[0x34] != 0 && i[0x36] == 0);
        int row = who.Items.IndexOf(item);
        Assert.True(row > 0);
        player.ListAnswers.Enqueue((0, row)); // Ready on the item (unreadies it), then Exit
        PodHostScreens.ItemsPage(g, who, program);
        Assert.Equal(2, player.Lists.Count);
        Assert.Equal(0, player.Lists[0].Row);
        Assert.Equal(row, player.Lists[1].Row);
    }

    /// <summary>View's Spells (PoD tpov_00aa:0c9d → tpov_00aa:30f3(0, 0, −1)): the memorised spells' list, not refused
    /// (s186).</summary>
    [PodFact]
    public void View_spells_shows_the_memorised_list()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        var program = PodProgram.Open(PodData.Dir!)!;
        PodHostScreens.AttachItems(new PodHooks(), program);
        var party = g.Memory.Party!;
        var (who, spell) = party.Members.SelectMany(m => Enumerable.Range(1, FightSpells.PodLastId)
            .Where(id => FightSpells.PodCanCast(g.Kit!.Spells[id].CastClass, m, false, false)).Select(id => (m, id))).First();
        party.CurrentIndex = party.Members.IndexOf(who);
        for (int k = 0; k <= 0x8C; k++)
            who[0x1E + k] = 0;
        who[0x1E] = (byte)spell;
        var entries = PodTownScreens.ViewEntries(who, g.Memory.GameMode).ToList();
        Assert.Contains(1, entries);
        player.Answers.Enqueue((ushort)entries.IndexOf(1)); // Spells
        player.Answers.Enqueue(99);                         // the list: past the end
        player.Answers.Enqueue(99);                         // View: Exit
        PodHostScreens.View(g, program);
        Assert.DoesNotContain(player.Log, l => l.StartsWith("refused", StringComparison.Ordinal));
        // the shell's spell list (ShellMagic.ChooseSpell) on PoD's list window
        Assert.Contains(player.Log, l => l.StartsWith("list ", StringComparison.Ordinal) && l.Contains(PodHostScreens.SpellName(spell), StringComparison.Ordinal));
    }

    /// <summary>Alter's Order (PoD tpov_006b:1445, read s186): the prompt DS:29CA and words DS:2EE8; Up / Down go to the
    /// member keys until Select, then move the current member; the member message DS:20FD on Select.</summary>
    [PodFact]
    public void Order_moves_the_current_member_after_select()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        var party = g.Memory.Party!;
        Assert.True(party.Members.Count >= 3);
        party.CurrentIndex = 0;
        var first = party.Members[0];
        // Down (member keys: the second is current), Select, Up (it moves to the top), Place, Escape (extended)
        foreach (var k in new (int, bool)[] { (0x50, true), (0, false), (0x48, true), (0, false), (0x1B, true) })
            player.Keys.Enqueue(k);
        var second = party.Members[1];
        PodHostScreens.Order(g);
        Assert.Same(second, party.Members[0]);
        Assert.Same(first, party.Members[1]);
        Assert.Same(second, party.Current);
        var menus = player.Log.Where(l => l.StartsWith("keys", StringComparison.Ordinal)).ToList();
        Assert.Equal(["keys party order |Select/Exit", "keys party order |Select/Exit", "keys party order |Place/Exit",
            "keys party order |Place/Exit", "keys party order |Select/Exit"], menus);
        Assert.Contains("print has been selected", player.Log);
    }
    /// <summary>With the game folder's recalculations (lane R's PodRecalc: PoD tpov_00ec:0ebf) the fight hook starts the
    /// fight with no stand-in.</summary>
    [PodFact]
    public void Fight_starts_with_pods_recalculation()
    {
        var player = Player();
        var g = PodGameTests.ShippedA(player);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        Assert.NotNull(g.Recalc);
        PodHostScreens.Attach(g.Hooks);
        var party = g.Memory.Party!;
        var src = party.Members[0];
        var monster = new EclCharacter([.. src.Record], src.Record.Length) { Name = "M" };
        monster[CreatureField.Hostile] = 1;
        party.Members.Add(monster);
        g.Vm.PodMonsters.Add(monster);
        PodHostScreens.RunFight = _ => { };
        try
        {
            g.Hooks.Fight!(g);
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.DoesNotContain("refused FIGHT", player.Log);
        Assert.NotNull(PodHostScreens.LastFight);
    }
    /// <summary>TREASURE / SHOP's id 255: the random scroll PoD tpov_0055:1abe (lane H2's PodTreasureMaker) through the
    /// host's template; other ids from ITEM0's block 1.</summary>
    [PodFact]
    public void Item_templates_come_from_item0_and_255_is_a_random_scroll()
    {
        var g = PodGameTests.ShippedA(Player());
        var t = g.Vm.Host.PodItemTemplate(255)!;
        Assert.Equal(17, t.Length);
        Assert.Equal(0x27, t[0]);
        Assert.Equal(17, g.Vm.Host.PodItemTemplate(1)!.Length);
        Assert.Null(g.Vm.Host.PodItemTemplate(0));
    }

    /// <summary>PoD's rest-time menu is hot on each word's capital (menu routine tpov_0108:1009, pod-start-menu.md 9.2).</summary>
    [Fact]
    public void RestMenuWordsAreHotOnTheirCapitals()
    {
        Assert.Equal("RDHMASE", PodHostScreens.RestHotkeys(["Rest", "Days", "Hours", "Mins", "Add", "Subtract", "Exit"]));
        Assert.Equal("RYH", PodHostScreens.RestHotkeys(["Rest", "daYs", "hours"]));
    }
}
