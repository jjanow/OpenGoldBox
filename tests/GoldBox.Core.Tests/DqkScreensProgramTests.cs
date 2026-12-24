using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen's spell and scroll lists, items page, shop list, temple, treasure, the step after a fight and Cast in camp against her
/// program (tools/scripts/dqk_screens_oracle.py, fixture dqk/program-v1.1/screens.json.gz).
/// </summary>
[Collection("PodHostScreens")]
public sealed class DqkScreensProgramTests
{
    private const string Where = "dqk/program-v1.1/screens.json.gz";

    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", Where) is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class ScreensFactAttribute : FactAttribute
    {
        public ScreensFactAttribute()
        {
            if (Fixture() is null || DqkData.Dir is null)
                Skip = "needs the private fixture " + Where + " and the player's files";
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() =>
    {
        using var z = new GZipStream(File.OpenRead(Fixture()!), CompressionMode.Decompress);
        return JsonDocument.Parse(z).RootElement;
    });

    private static readonly Lazy<PodGame> Game = new(() => Hosted(new PodGameTests.QueuePlayer()));

    private static PodGame Hosted(IPodPlayer player)
    {
        string module = TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;
        var g = new PodGame(GameModule.OpenContent(module), player, 1);
        PodHostScreens.Attach(g.Hooks, null);
        PodHostScreens.AttachTown(g.Hooks, null);
        PodHostScreens.AttachItemWords(g.Content.ModuleTexts());
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        return g;
    }

    private static void Each(string kind, int least, Action<JsonElement> check)
    {
        int n = 0;
        foreach (var x in Root.Value.GetProperty("cases").EnumerateArray())
            if (x.GetProperty("kind").GetString() == kind)
            {
                try
                {
                    check(x);
                }
                catch (Exception e) when (e is not Xunit.Sdk.XunitException { InnerException: not null })
                {
                    string raw = x.GetRawText();
                    Assert.Fail($"{kind} case {n}: {e.Message}\n{raw[..Math.Min(raw.Length, 3500)]}");
                }
                n++;
            }
        Assert.True(n >= least, $"{kind}: {n}");
    }

    private static int Int(JsonElement x, string name) => x.GetProperty(name).GetInt32();

    private static byte[] Item(JsonElement hex) => DqkRecord.ItemFromFile(Convert.FromHexString(hex.GetString()!));

    private static EclCharacter Member(JsonElement x)
    {
        var c = new EclCharacter(Convert.FromHexString(x.GetProperty("rec").GetString()!), DqkRecord.Size, CreatureLayout.Dqk);
        if (x.TryGetProperty("items", out var items))
            c.Items.AddRange(items.EnumerateArray().Select(Item));
        return c;
    }

    /// <summary>The program's calls but those named, as "name,argument,...".</summary>
    private static List<string> Calls(JsonElement x, params string[] without) => [.. x.GetProperty("calls").EnumerateArray()
        .Where(c => !without.Contains(c[0].GetString())).Select(c => string.Join(",", c.EnumerateArray().Select(v => v.ToString())))];

    private static int[] Menu(JsonElement x, int k) => [.. x.GetProperty("menus")[k].EnumerateArray().Select(v => v.GetInt32())];

    /// <summary>0x5AE19 with 0x5ABAB, 0x5ACDC, 0x5AD2A and 0x5C2EF: which spells each of the eight lists holds, in which order, how
    /// often, marked or not, under a new level's heading or not, from which scroll; and which scrolls it identifies.</summary>
    [ScreensFact]
    public void The_eight_spell_lists_5AE19()
    {
        var g = Game.Value;
        var kit = g.Kit!;
        Each("list", 600, x =>
        {
            var c = Member(x);
            int mode = Int(x, "mode");
            bool fight = Int(x, "game") == 5, read = x.GetProperty("read").GetBoolean();
            if (x.GetProperty("armour").GetBoolean())
                c.PoolsRecord[FightSpells.PodBodyArmour] = 1;
            byte[]? one = Int(x, "one") is >= 0 and var k ? c.Items[k] : null;
            var rows = mode switch
            {
                4 => [.. g.Recalc!.DqkLearnable(c.Record).Select(id => new CampSpellRow(id, false, null, null))],
                2 or 3 or 6 or 7 => DqkCamp.Scrolls(mode, c, one, g.SpellClass, g.SpellLevel, type => g.Recalc!.D(PodRecalc.ItemTable + type * 16),
                    (_, id) => read && id == 0x10, fight),
                _ => PodSpellLists.Build(mode, c, kit.Spells, id => FightSpells.PodCanCast(kit.Spells[id].CastClass, c, false, fight)),
            };
            // the learn list's order is by its table on both sides; its headings are the front end's (PodPartyTools.Learnable)
            Assert.Equal(
                x.GetProperty("rows").EnumerateArray().Select(r => string.Join(",", r.EnumerateArray().Take(mode == 4 ? 1 : 5))),
                rows.Select(r => mode == 4 ? $"{r.Spell}"
                    : $"{r.Spell},{Math.Max(1, r.Count)},{(r.Pending ? 1 : 0)},{(r.HeadingLevel is null ? 0 : 1)},{(r.Scroll is { } s ? c.Items.IndexOf(s) : -1)}"));
            Assert.Equal(x.GetProperty("hidden").EnumerateArray().Select(h => h.GetInt32()), c.Items.Select(i => (int)i[PodScrollLists.Hidden]));
        });
    }

    private sealed class ItemCalls(EclCharacter who, JsonElement x, List<string> log) : IPodItemsCalls
    {
        private int At(byte[] item) => who.Items.IndexOf(item);
        private bool Yes => Int(x, "yes") != 0;
        public string Name(byte[] item) => "";
        public void Ready(byte[] item) => log.Add($"ready,{At(item)}");
        public void Message(string text) => log.Add("line," + text);
        public bool IsScroll(byte[] item) => PodScroll.IsScroll(who, item);
        public void Use(byte[] item, ref bool done)
        {
            log.Add($"use,{At(item)}");
            done = Int(x, "done") != 0;
        }
        public bool VaultTakes(byte[] item)
        {
            var vault = Enumerable.Range(0, Int(x, "stored")).Select(_ => new byte[EclCharacter.ItemRecordSize]).ToList();
            return DqkItems.FitsVault(vault, who, item);
        }
        public bool LetGo(byte[] item)
        {
            switch (DqkItems.CanLetGo(who, item))
            {
                case PodItems.LetGo.Refused:
                    log.Add("line,Must be unreadied");
                    return false;
                case PodItems.LetGo.Asks:
                    log.Add("yes");
                    return Yes;
                default:
                    return true;
            }
        }
        public void TradeItem(byte[] item) => log.Add($"trade,{At(item)}");
        public void Box(string text) { }
        public void Wait() { }
        public bool YesNo(string prompt)
        {
            log.Add("yes");
            return Yes;
        }
        public void Remove(EclCharacter member, byte[] item) => log.Add($"remove,{At(item)}");
        public void ClearBox() { }
        public void Halve(byte[] item) => log.Add($"halve,{At(item)}");
        public void Join(byte[] item) => log.Add($"join,{At(item)}");
        public void Sell(byte[] item) => log.Add($"sell,{At(item)}");
        public void Id(byte[] item) => log.Add($"id,{At(item)}");
    }

    /// <summary>0x5DAF1 with 0x5D950: the words offered, what the picked one does to the picked item, and View's flag. A bundle holding a
    /// scroll marked for scribing is left out: the program never asks there (original-bugs.md), ours does.</summary>
    [ScreensFact]
    public void The_items_page_5DAF1()
    {
        int compared = 0;
        Each("items", 900, x =>
        {
            var c = Member(x);
            byte mode = (byte)Int(x, "game");
            var keys = PodTownScreens.ItemsEntries(c, mode, (byte)Int(x, "g2"), (byte)Int(x, "g14"), Int(x, "use") != 0);
            Assert.Equal(Menu(x, 0), keys.Append(9));
            int word = Int(x, "word");
            if (!keys.Contains(word))
                return;
            var item = c.Items[Int(x, "item")];
            if (DqkBundles.Scrolls(c.Items, item).Any(s => s.Skip(PodCampMagic.ScrollBytes).Take(3).Any(b => b > 0x80)))
                return;
            var log = new List<string>();
            bool done = PodItemsRules.Command(c, item, word, mode, false, [], PodItemsTexts.Plain, new ItemCalls(c, x, log));
            Assert.Equal(Calls(x, "stored", "stat", "end"), log);
            Assert.Equal(Int(x, "ret") != 0, done);
            compared++;
        });
        Assert.True(compared > 350, $"{compared}");
    }

    /// <summary>0x4B855: the price of each item in stock.</summary>
    [ScreensFact]
    public void The_shops_list_4B855() => Each("price", 10, x =>
    {
        int cls = Int(x, "cls");
        if (!PodShop.PriceClasses.Contains(cls))
            return; // the program shows what its stack holds (original-bugs.md)
        Assert.Equal(x.GetProperty("prices").EnumerateArray().Select(p => p.GetInt32()), x.GetProperty("items").EnumerateArray().Select(i =>
        {
            var item = Item(i);
            PodShop.BuyRow(item, "", cls);
            return (int)PodShop.Price(item, cls);
        }));
    });

    /// <summary>0x4CEC5: the temple's rows call the cure of the same place; 0x4C8B1 answers as the player does.</summary>
    [ScreensFact]
    public void The_temples_list_4CEC5()
    {
        string[] routines = ["4C8F5", "4C968", "4CA43,1", "4CA43,2", "4CA43,3", "4CA43,4", "4CC44", "4CB70", "4CD29", "4CDD4", "4CE4E"];
        Assert.Equal(routines.Length, Enum.GetValues<PodTemple.Cure>().Length);
        Each("temple", 12, x =>
        {
            int row = Int(x, "row");
            Assert.Equal(row < routines.Length ? routines[row] : "", string.Join(" ", Calls(x, "end")));
        });
        // what those routines do, row by row through PodTemple.Run, is DqkTownRulesProgramTests' (the same eleven in the same order)
        Each("anyway", 2, x =>
        {
            var c = Member(Root.Value.GetProperty("cases").EnumerateArray().First(k => k.GetProperty("kind").GetString() == "camp"));
            int asked = 0, removed = 0;
            new PodTemple
            {
                HasEffect = (_, _) => false,
                Ask = (_, t) =>
                {
                    Assert.Equal(PodTemple.Text.NotBlind, t);
                    asked++;
                    return Int(x, "yes") != 0;
                },
                RemoveEffect = (_, _, _) => removed++,
            }.Run(PodTemple.Cure.Blindness, c);
            Assert.Equal((1, Int(x, "ret")), (asked, removed));
        });
    }

    /// <summary>The temple on the live screen names her cures from the module, and the third row heals a wounded member.</summary>
    [ScreensFact]
    public void The_live_temple_names_her_cures()
    {
        var player = new PodGameTests.QueuePlayer();
        var g = Hosted(player);
        var names = g.Content.ModuleSpellNames()!;
        var c = g.Memory.Party!.Current!;
        c.Hp = 1;
        player.Answers.Enqueue(0); // HEAL, its third row, then out
        player.Answers.Enqueue(2);
        for (int i = 0; i < 6; i++)
            player.Answers.Enqueue(ushort.MaxValue);
        g.Hooks.Temple!(g);
        string all = string.Join("\n", player.Log);
        Assert.DoesNotContain("SPELL ", all);
        foreach (byte s in PodTemple.RowSpells)
            Assert.Contains(names[s - 1], all);
        Assert.True(c.Hp > 1, all);
    }

    /// <summary>
    /// 0x4B1B3 with 0x4B021, every answer of the program's player given to ours: the words by what lies there and who looks, Detect's
    /// spell, Take's own menu and what each word calls. The program puts Money before Items there, and with the money gone asks Items
    /// or Exit once more where the shell is back at the treasure's words (that answer is taken out).
    /// </summary>
    [ScreensFact]
    public void The_treasure_menu_4B1B3()
    {
        int compared = 0, takes = 0;
        Each("treasure", 400, x =>
        {
            var c = Member(x);
            bool money = Int(x, "money") != 0, pile = Int(x, "pile") != 0, gone = Int(x, "gone") != 0, unasked = false;
            var answers = new Queue<int>(x.GetProperty("answers").EnumerateArray().Select(v => v.GetInt32()));
            var log = new List<string>();
            var offered = new List<string>();
            var ui = new ScriptShell
            {
                OnMenuLine = (prompt, words, _) =>
                {
                    if (unasked)
                        return null;
                    int want = answers.Dequeue();
                    if (prompt == ShellTreasure.TakePrompt)
                    {
                        offered.Add("0,1,2");
                        if (want == 0 && gone)
                        {
                            offered.Add("0,1");
                            answers.Dequeue();
                        }
                        return (int)(want == 0 ? ShellTreasure.TakeEntry.Money : want == 1 ? ShellTreasure.TakeEntry.Items : ShellTreasure.TakeEntry.Exit);
                    }
                    var ids = words.Select(w => ShellTreasure.Words.ToList().IndexOf(w)).ToList();
                    offered.Add(string.Join(",", ids));
                    if (!unasked && !ids.Contains(want)) // the oracle answers with a word that is not there
                    {
                        unasked = true;
                        answers.Clear();
                    }
                    return ids.IndexOf(want) is >= 0 and var at ? at : null;
                },
                OnListPage = (_, _, _) =>
                {
                    log.Add("list");
                    pile &= !gone;
                    return null;
                },
                OnYesNo = _ =>
                {
                    log.Add("yes");
                    return false;
                },
            };
            ShellTreasure.Run(ui, new TreasureRules
            {
                Money = () => money,
                ItemCount = () => pile ? 1 : 0,
                ItemNames = () => ["item"],
                DetectSpell = () => PodAfterCombat.DetectSpell(c, pile),
                View = () => log.Add("view"),
                Pool = () => log.Add("pool"),
                Share = () => log.Add("share"),
                Detect = s => log.Add($"cast,{s}"),
                TakeMoney = () =>
                {
                    log.Add("money");
                    money &= !gone;
                },
                TakeItem = _ => "",
            });
            Assert.Equal(string.Join(",", Menu(x, 0)), offered[0]);
            var menus = x.GetProperty("menus").EnumerateArray().Select(m => string.Join(",", m.EnumerateArray().Select(v => v.ToString()))).ToList();
            if (unasked)
            {
                Assert.Equal(menus.Take(offered.Count), offered); // the program did not offer the word either
                return;
            }
            Assert.Equal(menus, offered);
            Assert.Equal(Calls(x, "member"), log);
            compared++;
            takes += Int(x, "word") == 1 ? 1 : 0;
        });
        Assert.True(compared > 200 && takes > 50, $"{compared}, {takes}");
    }

    private sealed class AfterCalls(List<string> log) : IPodAfterCombatCalls
    {
        public void RemoveEffect(EclCharacter c, byte id) { }
        public void NameItem(byte[] item, EclCharacter? owner) { }
        public byte LevelCheck(EclCharacter c) => 0;
        public void Recalculate(EclCharacter c) => log.Add("stat");
        public void CreatureLeft(EclCharacter c, bool freeIcon, bool keepCount) { }
        public void FreeCombatRecord(EclCharacter c) { }
        public void ClearScreen() { }
        public void PartyGoneScreen() => log.Add("gone");
        public void SummaryScreen(PodSummaryLine line, int share, bool experienceLines, PodSummaryLootLine loot) => log.Add("summary");
        public void Treasure(TreasureRules rules) => log.Add("menu");
        public void View() { }
        public void PoolMoney() { }
        public void ShareMoney() { }
        public void DetectMagic(byte spell) { }
        public void TakeMoney() { }
        public void Redraw() { }
        public void RefreshCurrent() { }
        public bool GiveItem(byte[] item) => false;
        public void End() => log.Add("end");
    }

    /// <summary>0x4B67C: the flags the scripts read, the mode, the game bytes cleared, and when the treasure menu comes.</summary>
    [ScreensFact]
    public void The_step_after_a_fight_4B67C() => Each("after", 60, x =>
    {
        bool gone = Int(x, "gone") != 0, fled = Int(x, "fled") != 0, money = Int(x, "money") != 0, pile = Int(x, "pile") != 0;
        var c = Member(Root.Value.GetProperty("cases").EnumerateArray().First(k => k.GetProperty("kind").GetString() == "camp"));
        PodRecordView r = c.PoolsRecord;
        (r[0x1ED], r[0x1EE]) = gone ? ((byte)6, (byte)0) : fled ? ((byte)3, (byte)0) : ((byte)0, (byte)1);
        var party = new EclParty { CurrentIndex = 0 };
        party.Members.Add(c);
        var bytes = new byte[0x400];
        Array.Fill(bytes, (byte)1, 0, 0x40);
        var st = new PodAfterCombatState { Dqk = true, GameMode = 5 };
        if (money)
            st.Money[0] = 7;
        if (pile)
            st.Items.Add(new byte[EclCharacter.ItemRecordSize]);
        var log = new List<string>();
        PodAfterCombat.Run(party, _ => null, () => bytes, st, new AfterCalls(log));
        Assert.Equal(gone, st.PartyGone != 0);
        if (!gone)
            Assert.Equal(fled, st.Fled != 0);
        Assert.Equal(x.GetProperty("flags").EnumerateArray().Select(f => f.GetInt32()), st.B01E.Take(4).Select(f => (int)f));
        Assert.Equal(Int(x, "mode"), st.GameMode);
        if (!fled) // a flight empties the pile in the summary 0x4AC3F, which the program's side stands in for
            Assert.Equal(Calls(x).Contains("menu"), log.Contains("menu"));
        // program byte k + 1 is ours k; the results and the summary own 0x15 and 0x20
        foreach (int k in x.GetProperty("cleared").EnumerateArray().Select(v => v.GetInt32()).Where(k => k is not (0x15 or 0x20) and > 0))
            Assert.True(bytes[k - 1] == 0, $"byte {k:X2} stays");
        foreach (int k in x.GetProperty("kept").EnumerateArray().Select(v => v.GetInt32()).Where(k => k is not (0x15 or 0x20) and > 0))
            Assert.True(bytes[k - 1] != 0, $"byte {k:X2} goes");
    });

    private sealed class MagicCalls(JsonElement x, List<string> log) : IPodMagicUi
    {
        private int _n;
        public (int Spell, bool More) List(int mode, int action, ref int index)
        {
            log.Add($"pick,{mode},{action}");
            var picks = x.GetProperty("picks");
            return _n < picks.GetArrayLength() && picks[_n++] is var p ? (p[0].GetInt32(), p[1].GetInt32() != 0) : (0, false);
        }
        public void ClearWindow() { }
        public void Cast(int spell) => log.Add($"cast,{spell}");
        public void MemberMessage(EclCharacter c, int text) => log.Add("say,has no spells memorized");
        public void Message(int text) { }
        public bool AskNo() => false;
        public void Redraw() { }
        public void SlotTable(IReadOnlyList<PodSlotRow> rows) { }
        public void DisplayList(IReadOnlyList<PodDisplayEntry> rows) { }
    }

    /// <summary>0x44E38 with 0x44D61: who may cast in camp, the spells cast one after another, and what is said else.</summary>
    [ScreensFact]
    public void Cast_in_camp_44E38() => Each("camp", 80, x =>
    {
        var c = Member(x);
        var m = new EclMemory(profile: EclProfiles.Dqk11) { Party = new EclParty { CurrentIndex = 0 } };
        m.Party.Members.Add(c);
        m.PodGlobals[1] = (byte)Int(x, "magic");
        var log = new List<string>();
        var spells = new PodCampSpells(m, new PodCampMagic(_ => 0, _ => 1), new MagicCalls(x, log))
        {
            Check = a =>
            {
                bool may = PodCampCheck.Allowed(m, c, a, out var why);
                if (!may)
                    log.Add(why == PodCampCheck.Refusal.NoMagicHere ? "say,cannot cast spells in this area" : "say,is in no condition to cast any spells");
                return may;
            },
        };
        spells.RunCast();
        Assert.Equal(Calls(x), log);
    });

    /// <summary>The live camp says why nobody casts there.</summary>
    [ScreensFact]
    public void The_live_camp_says_why_not()
    {
        var player = new PodGameTests.QueuePlayer();
        var g = Hosted(player);
        g.Memory.PodGlobals[1] = 1;
        player.Answers.Enqueue(0);
        for (int i = 0; i < 4; i++)
            player.Answers.Enqueue(ushort.MaxValue);
        PodHostScreens.Magic(g, null!, null!);
        Assert.Contains(player.Log, l => l.StartsWith("print ") && l.EndsWith(" cannot cast spells in this area"));
        g.Memory.PodGlobals[1] = 0;
        var c = g.Memory.Party!.Current!;
        c.Record[DqkRecord.Status] = 1;
        foreach (var (word, says) in new[] { (0, "cast any spells"), (1, "memorize spells"), (2, "scribe any scrolls") })
        {
            player.Log.Clear();
            player.Answers.Clear();
            player.Answers.Enqueue((ushort)word);
            for (int i = 0; i < 4; i++)
                player.Answers.Enqueue(ushort.MaxValue);
            PodHostScreens.Magic(g, null!, null!);
            Assert.Contains(player.Log, l => l.StartsWith("print ") && l.EndsWith(" is in no condition to " + says));
        }
    }

    /// <summary>
    /// DQK-B2: the scroll of Protection from Dragon Breath through a saved game. The program (0x35360, 0x3375D) gives every item back
    /// byte for byte and its armour sums are the same before and after; so does our file, and the member's armour does not move.
    /// </summary>
    [ScreensFact]
    public void The_dragon_breath_scroll_through_a_saved_game()
    {
        int bundles = 0;
        Each("saved", 60, x =>
        {
            var armour = x.GetProperty("armour");
            Assert.Equal(armour[0].GetRawText(), armour[1].GetRawText());
            var before = x.GetProperty("items").EnumerateArray().Select(i => i.GetString()!).ToList();
            var after = x.GetProperty("after").EnumerateArray().Select(i => i.GetString()!).ToList();
            if (Calls(x).Any(l => l.StartsWith("lost")))
                bundles++; // the program loses bundles at a load (original-bugs.md); ours stay
            else
                Assert.Equal(before, after);
        });
        Assert.True(bundles > 0);

        var g = Hosted(new PodGameTests.QueuePlayer());
        var c = g.Memory.Party!.Members[0];
        int Armour()
        {
            g.Recalc!.Stat(c, g.PartyModifier);
            return c[CreatureField.Ac];
        }
        c.Items.RemoveAll(i => i[PodItems.Type] == 0x26);
        int bare = Armour();
        foreach (string hex in new[] { "263931271900e204000101060000015f00", "263931270100e204050001060000018700" })
        {
            c.Items.Add(DqkRecord.ItemFromFile(Convert.FromHexString(hex)));
            Assert.NotEqual(0, c.Items[^1][PodItems.Readied]);
            Assert.Equal(bare, Armour());
            var json = JsonSerializer.Serialize(g.Save('A'), ModuleJson.Options); // the file's own text
            g.LoadEngineSave(JsonSerializer.Deserialize<EngineSaveDocument>(json, ModuleJson.Options)!);
            c = g.Memory.Party!.Members[0];
            Assert.Equal(hex, Convert.ToHexString(DqkRecord.TemplateToFile(c.Items[^1].AsSpan(PodRecord.ItemType, DqkRecord.FileItemSize))).ToLowerInvariant());
            Assert.Equal(bare, Armour());
            c.Items.RemoveAt(c.Items.Count - 1);
        }
    }
}
