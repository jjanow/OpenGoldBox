using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell.Rules1992;
using GoldBox.Data.Dqk;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen's FIX, temple, paladin, money, shop, items, script and map routines against her program
/// (tools/scripts/dqk_town_rules_oracle.py, fixture dqk/program-v1.1/town-rules.json.gz).
/// </summary>
public sealed class DqkTownRulesProgramTests
{
    private const string Where = "dqk/program-v1.1/town-rules.json.gz";

    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", Where) is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class RulesFactAttribute : FactAttribute
    {
        public RulesFactAttribute()
        {
            if (Fixture() is null)
                Skip = "needs the private fixture " + Where;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() =>
    {
        using var z = new GZipStream(File.OpenRead(Fixture()!), CompressionMode.Decompress);
        return JsonDocument.Parse(z).RootElement;
    });

    /// <summary>One case: the party of the engine, what the program answered, and the calls it made out of itself.</summary>
    private sealed class Case
    {
        public Case(JsonElement x)
        {
            X = x;
            foreach (var m in x.GetProperty("party").EnumerateArray())
            {
                var c = new EclCharacter(Convert.FromHexString(m.GetProperty("rec").GetString()!), DqkRecord.Size, CreatureLayout.Dqk);
                foreach (var e in m.GetProperty("fx").EnumerateArray())
                    c.Effects.Add([e.GetByte(), 0, 0, 0, 0, 0, 0, 0, 0]);
                foreach (var i in m.GetProperty("items").EnumerateArray())
                    c.Items.Add(DqkRecord.ItemFromFile(Convert.FromHexString(i.GetString()!)));
                Party.Members.Add(c);
                _before.Add([.. c.Record]);
            }
            Party.CurrentIndex = 0;
        }

        private readonly List<byte[]> _before = [];

        public JsonElement X { get; }
        public EclParty Party { get; } = new();
        public List<string> Calls { get; } = [];
        public EclCharacter this[int k] => Party.Members[k];
        public int Int(string name) => X.GetProperty(name).GetInt32();
        public int[] Ints(string name) => [.. X.GetProperty(name).EnumerateArray().Select(v => v.GetInt32())];
        public uint[] Pool() => [.. Ints("pool").Select(v => (uint)v)];
        public int Who(EclCharacter c) => Party.Members.IndexOf(c);
        public string Context => X.GetRawText()[..Math.Min(X.GetRawText().Length, 6000)];

        /// <summary>The program's calls of these names, as "name,argument,...".</summary>
        public List<string> Said(params string[] names) => [.. X.GetProperty("calls").EnumerateArray()
            .Where(c => names.Contains(c[0].GetString())).Select(c => string.Join(",", c.EnumerateArray().Select(v => v.ToString())))];

        public void Drop(EclCharacter c, byte id, bool locked)
        {
            Calls.Add($"remove,{Who(c)},{id},{(locked ? 1 : 0)}");
            int i = c.Effects.FindIndex(e => e[0] == id);
            if (i >= 0)
                c.Effects.RemoveAt(i);
        }

        public void Cast(EclCharacter c, int spell)
        {
            Calls.Add($"spell,{Who(c)},{spell}");
            for (int k = 0; spell == 0x66 && k < 7; k++)
                if (c.Record[0xA5 + k] < c.Record[0x9E + k])
                {
                    c.Record[0xA5 + k]++;
                    return;
                }
        }

        /// <summary>The party after is the program's: every changed byte (only the money where the stat pass 0x0A7C2 ran, whose oracle is party.json), effects, items.</summary>
        public void Same(bool recount = false)
        {
            int k = 0;
            foreach (var a in X.GetProperty("after").EnumerateArray())
            {
                var c = Party.Members[k];
                bool Counts(int i) => recount ? i is >= 0x4C and < 0x52 : i >= 0x40;
                var theirs = a.GetProperty("rec").EnumerateObject().Select(p => (At: int.Parse(p.Name), To: p.Value.GetInt32())).Where(p => Counts(p.At));
                var ours = Enumerable.Range(0, c.Record.Length).Where(i => c.Record[i] != _before[k][i] && Counts(i)).Select(i => (At: i, To: (int)c.Record[i]));
                Assert.True(theirs.Order().SequenceEqual(ours.Order()), $"member {k}: {string.Join(" ", theirs)} / ours {string.Join(" ", ours)}\n{Context}");
                Assert.True(a.GetProperty("fx").EnumerateArray().Select(e => (int)e.GetByte()).Order().SequenceEqual(c.Effects.Select(e => (int)e[0]).Order()), $"effects of {k}\n{Context}");
                Assert.Equal(a.GetProperty("items").EnumerateArray().Select(i => i.GetString()), DqkBundles.Listed(c).Select(Hex));
                k++;
            }
        }
    }

    private static string Hex(byte[] item) => Convert.ToHexString(DqkRecord.TemplateToFile(item.AsSpan(PodRecord.ItemType, DqkRecord.FileItemSize))).ToLowerInvariant();

    private static int Each(string kind, Action<Case> check)
    {
        int n = 0;
        foreach (var x in Root.Value.GetProperty("cases").EnumerateArray())
            if (x.GetProperty("kind").GetString() == kind)
            {
                check(new Case(x));
                n++;
            }
        Assert.True(n >= 40, $"{kind}: {n}");
        return n;
    }

    private static void Same(Case c, IEnumerable<int> ours) =>
        Assert.True(c.Ints("ret").SequenceEqual(ours), $"{string.Join(" ", c.Ints("ret"))} / ours {string.Join(" ", ours)}\n{c.Context}");

    private static Func<int, int, int> Dice(Case c)
    {
        var random = new TurboPascalRandom(c.X.GetProperty("seed").GetUInt32());
        return (count, sides) => Enumerable.Range(0, count).Sum(_ => random.Next((ushort)sides) + 1);
    }

    // ---- FIX

    private static (PodCampFix Fix, CampState State) Fix(Case c)
    {
        var memory = new EclMemory(profile: EclProfiles.Dqk11) { Party = c.Party };
        var state = new CampState();
        var fix = new PodCampFix(new PodCampRest(memory, state, _ => 1))
        {
            AsProgram = true,
            RemoveEffect = c.Drop,
            CastRestoration = m => c.Cast(m, 0x66),
            RemoveCurseRoutine = m => c.Calls.Add($"curse,{c.Who(m)}"),
            Recalc = (m, k) => c.Calls.Add($"recalc,{c.Who(m)},{k}"),
            Said = (m, t) => c.Calls.Add($"say,{c.Who(m)},{t switch
            {
                PodCampFix.Message.Healed => "is healed",
                PodCampFix.Message.Flesh => "is changed back to flesh",
                PodCampFix.Message.PoisonCured => "is detoxified",
                PodCampFix.Message.Resurrected => "has been resurrected",
                PodCampFix.Message.Raised => "has been raised from the dead",
                PodCampFix.Message.CurseLifted => "is relieved of a curse",
                _ => "regains sight",
            }}"),
            HealHp = (m, n) => PodTemple.HealRoutine(m, 0, n, 2, asProgram: true),
            Dice = c.X.TryGetProperty("seed", out _) ? Dice(c) : (_, _) => 1,
            Current = () => c.Party.Current,
        };
        return (fix, state);
    }

    private static int[] Time(CampState s) => [s.RestTime[CampTime.Hours], s.RestTime[CampTime.TenMinutes], s.RestTime[CampTime.Minutes]];

    [RulesFact]
    public void Fix_counts_its_spells_and_time_as_the_program()
    {
        Each("capacity", c =>
        {
            var a = c.Ints("arg");
            var n = new PodCampFix.Counts { Pool = a[0], Resurrection = a[1], CureBlindness = a[2], StoneToFlesh = a[3], RemoveCurse = a[4], RaiseDead = a[5], NeutralizePoison = a[6], Heal = a[7] };
            Fix(c).Fix.Capacity(n);
            Same(c, [n.Pool, n.Resurrection, n.CureBlindness, n.StoneToFlesh, n.RemoveCurse, n.RaiseDead, n.NeutralizePoison, n.Heal]);
        });
        Each("time", c =>
        {
            var n = new PodCampFix.Counts { Pool = c.Int("pool") };
            var (fix, state) = Fix(c);
            fix.RestTime(n);
            Same(c, [n.Dice6, n.Dice5, n.Dice4, n.Dice1, .. Time(state)]);
        });
        Each("dice", c =>
        {
            var a = c.Ints("arg");
            var n = new PodCampFix.Counts { Pool = c.Int("pool"), Dice6 = a[0], Dice5 = a[1], Dice4 = a[2], Dice1 = a[3] };
            Fix(c).Fix.RollDice(n);
            Same(c, [n.Pool]);
        });
        Each("needs", c =>
        {
            var n = new PodCampFix.Counts();
            Fix(c).Fix.Needs(n);
            Assert.Equal((n.NeedDead, n.NeedDrained), (c.Party.Members.Count(m => m.Record[0x64] == 6 && m.Record[0x58] > 1), c.Party.Members.Sum(m => PodCampFix.Drained(m))));
            n.NeedDead = n.NeedDrained = 0; // the program counts these in locals it never hands back (mended)
            Same(c, [n.NeedDead, n.NeedCursed, n.NeedBlind, n.NeedEnfeebled, n.NeedPoisoned, n.NeedStoned, n.NeedDrained]);
        });
        Each("second", c =>
        {
            int[] w = c.Ints("need"), h = c.Ints("have");
            var n = new PodCampFix.Counts
            {
                NeedCursed = w[0], NeedBlind = w[1], NeedPoisoned = w[2], NeedStoned = w[3], NeedEnfeebled = w[4], NeedDead = w[5], NeedDrained = w[6],
                CureBlindness = h[0], RemoveCurse = h[1], NeutralizePoison = h[2], RaiseDead = h[3], StoneToFlesh = h[4], Heal = h[5], Resurrection = h[6], Restoration = h[7],
            };
            var (fix, state) = Fix(c);
            fix.SecondRound(n);
            Same(c, [n.CureBlindness, n.RemoveCurse, n.NeutralizePoison, n.RaiseDead, n.StoneToFlesh, n.Heal, n.Resurrection, n.Restoration, .. Time(state)]);
        });
    }

    [RulesFact]
    public void Fix_cures_and_hands_out_as_the_program()
    {
        Each("cures", c =>
        {
            var h = c.Ints("have");
            var n = new PodCampFix.Counts
            {
                CureBlindness = h[0], RemoveCurse = h[1], RaiseDead = h[2], NeutralizePoison = h[3], StoneToFlesh = h[4], Heal = h[5], Restoration = h[6], Resurrection = h[7],
            };
            Fix(c).Fix.Cures(n);
            Same(c, [n.CureBlindness, n.RemoveCurse, n.RaiseDead, n.NeutralizePoison, n.StoneToFlesh, n.Heal, n.Restoration, n.Resurrection]);
            Assert.Equal(c.Said("remove", "spell", "curse", "recalc", "say"), c.Calls);
            c.Same();
        });
        Each("hand", c =>
        {
            var n = new PodCampFix.Counts { Pool = c.Int("pool") };
            Fix(c).Fix.HandOut(n);
            Same(c, [n.Pool]);
            c.Same();
        });
    }

    // ---- the temple and the paladin

    private static PodTemple Temple(Case c)
    {
        var dice = c.X.TryGetProperty("seed", out _) ? Dice(c) : null;
        return new PodTemple
        {
            RemoveEffect = c.Drop,
            Recalc = (m, k) => c.Calls.Add($"recalc,{c.Who(m)},{k}"),
            HealHp = (m, n) => PodTemple.HealRoutine(m, 0, n, 2, asProgram: true),
            Dice = (sides, count) => dice!(count, sides),
            CastSpell = (m, s) => c.Cast(m, s),
            RemoveCurseRoutine = m => c.Calls.Add($"curse,{c.Who(m)}"),
            Ask = (_, t) =>
            {
                c.Calls.Add("ask," + t switch
                {
                    PodTemple.Text.NotBlind => "is not blind.",
                    PodTemple.Text.NotPoisoned => "is not poisoned.",
                    PodTemple.Text.CannotBeRaised => "cannot be raised.",
                    PodTemple.Text.NotDead => "is not dead.",
                    PodTemple.Text.Gone => "is beyond our help",
                    PodTemple.Text.NotCursed => "is not cursed.",
                    PodTemple.Text.NotStone => "is not stoned.",
                    _ => "has no lost levels.",
                });
                return c.Int("answer") == 1;
            },
            Say = (_, t) => c.Calls.Add("said," + t),
        };
    }

    [RulesFact]
    public void The_temples_cures_are_the_programs()
    {
        int refused = 0;
        Each("temple", c =>
        {
            Temple(c).Run((PodTemple.Cure)c.Int("row"), c[0]);
            Assert.True(c.Said("ask", "remove", "spell", "curse", "recalc").SequenceEqual(c.Calls.Where(x => !x.StartsWith("said"))),
                $"{string.Join(" | ", c.Said("ask", "remove", "spell", "curse", "recalc"))} / ours {string.Join(" | ", c.Calls)}\n{c.Context}");
            c.Same();
            refused += c.Calls.Contains("said,DoesNotWork") ? 1 : 0;
            if (c.Int("row") is 1 or 9) // Blindness's No says what the stack holds
                Assert.Equal(c.Said("say").Count, c.Calls.Count(x => x.StartsWith("said")));
        });
        Assert.True(refused > 3);
        Each("repair", c =>
        {
            Temple(c).Repair(c.Party.Members, RepairRule.For(dqk: true));
            Assert.Equal(c.Said("remove", "spell", "recalc"), c.Calls);
            c.Same();
        });
    }

    private sealed class PaladinCalls(Case c) : IPodPaladinCalls
    {
        public EclCharacter? Pick(bool cure) => c[c.Party.Members.Count - 1];
        public bool Heal(EclCharacter target, byte amount) => PodRecalc.Heal(target, amount, false, false);
        public void HpLine(EclCharacter target) { }
        public bool CureAnyway(EclCharacter target) => c.Int("answer") == 1;
        public bool HasEffect(EclCharacter who, byte id) => who.HasEffect(id);
        public void RemoveEffectLocked(EclCharacter who, byte id) => c.Drop(who, id, true);

        public void AddEffect(EclCharacter who, byte id, ushort minutes, byte param, bool onRemove)
        {
            c.Calls.Add($"add,{c.Who(who)},{id},{minutes},{param},{(onRemove ? 1 : 0)}");
            who.Effects.Add([id, 0, 0, 0, 0, 0, 0, 0, 0]);
        }
    }

    [RulesFact]
    public void The_paladin_lays_on_hands_and_cures_as_the_program()
    {
        int rot = 0;
        Each("lay", c =>
        {
            rot += c[1].HasEffect(PodPaladin.DqkRot) ? 1 : 0;
            var r = PodPaladin.Lay(c[0], new PaladinCalls(c));
            Assert.Equal(c.Said("line").Single(), r == SotsbAbilityResult.Healed ? "line, feels better" : "line, is unaffected");
            Assert.Equal(c.Said("add"), c.Calls.Where(x => x.StartsWith("add")));
            c.Same();
        });
        Assert.True(rot > 0);
        Each("cure", c =>
        {
            if (PodTemple.DiseasesOf(c[1]).Any(c[1].HasEffect))
                return; // the program has lost its disease test: every target is healthy to it (mended)
            PodPaladin.Cure(c[0], new PaladinCalls(c));
            Assert.Equal(c.Said("add"), c.Calls);
            c.Same();
        });
        Each("canlay", c => Assert.True(c.Int("ret") != 0 == PodTownScreens.CanLay(c[0], 2), c.Context));
        Each("cancure", c => Assert.True(c.Int("ret") != 0 == PodTownScreens.CanCure(c[0], 2), c.Context));
    }

    // ---- money, the shop, the items page

    [RulesFact]
    public void Money_moves_as_in_the_program()
    {
        static int Can(EclCharacter c) => PodShop.Allowance(c);
        void Pooled(Case c, uint[] pool, params int[] more)
        {
            Same(c, [.. pool.Select(p => (int)p), .. more]);
            c.Same();
        }
        Each("add", c =>
        {
            var pool = c.Pool();
            PodMoney.AddPlatinum(c[0], pool, (ushort)c.Int("n"), Can(c[0]));
            Pooled(c, pool);
        });
        Each("pool", c =>
        {
            var pool = c.Pool();
            PodMoney.Pool(c.Party.Members, pool);
            Pooled(c, pool);
        });
        Each("share", c =>
        {
            var pool = c.Pool();
            bool left = PodMoney.Share(c.Party.Members, pool, Can);
            Pooled(c, pool, left ? 1 : 0);
        });
        Each("take", c =>
        {
            var pool = c.Pool();
            PodMoney.Take(c[0], pool, c.Int("coin"), (uint)c.Int("n"), Can(c[0]));
            Pooled(c, pool);
        });
        Each("trade", c =>
        {
            PodMoney.Trade(c[0], c[1], c.Int("coin"), (uint)c.Int("n"), Can(c[1]));
            c.Same();
        });
    }

    [RulesFact]
    public void The_shop_and_the_items_page_deal_as_the_program()
    {
        Each("buy", c =>
        {
            var pool = c.Pool();
            var item = DqkRecord.ItemFromFile(Convert.FromHexString(c.X.GetProperty("item").GetString()!));
            var r = PodShop.Buy(c[0], ref pool[0], PodShop.Price(item, c.Int("cls")), () => PodShop.Copy(c[0], item, PodShop.Recount, (m, i) => PodItems.Join(m, i)));
            Assert.Equal(r switch
            {
                PodShop.BuyResult.NotEnoughMoney => "line,not enough money.",
                PodShop.BuyResult.Refused => "line,OverLoaded",
                _ => item[0x39] == 0 ? "line, buys a  " : "line, buys  ",
            }, c.Said("line").Single());
            Same(c, pool.Select(p => (int)p));
            c.Same(recount: true);
        });
        Each("sell", c =>
        {
            var pool = c.Pool();
            if (c.Int("answer") == 1)
                PodItems.Sell(c[0], pool, c[0].Items[c.Int("at")], PodShop.Allowance(c[0]));
            Same(c, pool.Select(p => (int)p));
            c.Same();
        });
        Each("identify", c =>
        {
            var pool = c.Pool();
            if (c.Int("answer") == 1)
                PodItems.Identify(c[0], pool, c[0].Items[c.Int("at")]);
            Same(c, pool.Select(p => (int)p));
            c.Same();
        });
        Each("halve", c =>
        {
            PodItems.Halve(c[0], c[0].Items[c.Int("at")]);
            c.Same();
        });
        Each("join", c =>
        {
            PodItems.Join(c[0], c[0].Items[c.Int("at")]);
            c.Same();
        });
        Each("bundle", c =>
        {
            var items = c.X.GetProperty("items").EnumerateArray().Select(i => DqkRecord.ItemFromFile(Convert.FromHexString(i.GetString()!))).ToList();
            Assert.True(DqkBundles.Halve(items, items[0]));
            var ours = DqkBundles.Top(items).Select(t => string.Join(" ", DqkBundles.With(items, t).Select(Hex)));
            Assert.Equal(c.X.GetProperty("ret").EnumerateArray().Select(t => string.Join(" ", t.EnumerateArray().Select(i => i.GetString()))), ours);
        });
    }

    // ---- scripts

    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    /// <summary>The opcode with byte operands (then byte destinations at $0050, $0051) run on the case's party.</summary>
    private static EclVm Run(Case c, byte op, params byte[] operands)
    {
        var block = new List<byte>();
        int exit = 0x8014 + operands.Length + 1;
        for (int k = 0; k < 5; k++)
            block.AddRange(k is 2 or 3 ? [0x01, 0x01, (byte)exit, (byte)(exit >> 8)] : [0x01, 0x01, 0x14, 0x80]);
        block.AddRange([op, .. operands, 0x00]);
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Dqk11) { Party = c.Party }, new ScriptedEclHost()) { Scripts = new OneBlock([.. block]) };
        vm.LoadScript(1, 1);
        vm.RunVector(0);
        return vm;
    }

    [RulesFact]
    public void The_scripts_rob_search_destroy_and_award_as_the_program()
    {
        Each("rob", c =>
        {
            var a = c.Ints("arg");
            var d100 = Dice(c);
            foreach (var m in a[0] == 0 ? [c[0]] : c.Party.Members.ToList())
            {
                PodRob.Money(m, (byte)a[1]);
                PodRob.Items(m, (byte)a[2], () => d100(1, 100), (_, it) => it[0x34] = 0);
            }
            c.Same();
        });
        Each("spell", c =>
        {
            var vm = Run(c, EclOpcodes.Spell, 0x00, (byte)c.Ints("arg")[0], 0x01, 0x50, 0x00, 0x01, 0x51, 0x00);
            Assert.Equal(c.Said("write"), [$"write,{vm.Memory.ReadTyped(0x50, 0)}", $"write,{vm.Memory.ReadTyped(0x51, 0)}"]);
        });
        Each("destroy", c =>
        {
            Run(c, EclOpcodes.DestroyItems, 0x00, (byte)c.Ints("arg")[0]);
            c.Same(recount: true);
        });
        Each("award", c =>
        {
            var a = c.Ints("arg");
            Run(c, EclOpcodes.AddEp, 0x00, (byte)a[0], 0x02, (byte)a[1], (byte)(a[1] >> 8));
            foreach (var m in c.Party.Members)
                m.Record[DqkRecord.CanTrain] = m[CreatureField.InPlay] != 0 && (a[0] != 0 || m == c[0]) ? (byte)1 : (byte)0;
            c.Same();
        });
        Each("finditem", c => Flags(c, Run(c, EclOpcodes.FindItem, 0x00, (byte)c.Ints("arg")[0])));
        Each("findspecial", c => Flags(c, Run(c, EclOpcodes.FindSpecial, 0x00, (byte)c.Ints("arg")[0])));

        static void Flags(Case c, EclVm vm) => Same(c, [vm.Flags[EclVm.FlagEq] ? 1 : 0, vm.Flags[EclVm.FlagNe] ? 1 : 0]);
    }

    // ---- the rest for the spells, the party's order, FINDNPC

    private const byte FindNpc = 0x37;

    [RulesFact]
    public void The_rest_for_the_spells_the_order_and_findnpc_are_the_programs()
    {
        var ds = DqkTownProgramTests.Ds;
        var magic = new PodCampMagic(s => ds(PodRecalc.Spells + s * 16), s => ds(PodRecalc.Spells + s * 16 + 1)) { Readable = DqkBundles.Readable };
        Each("preptime", c =>
        {
            Same(c, [magic.PrepMinutes(c[0])]);
            c.Same();
        });
        Each("giveup", c =>
        {
            PodCampMagic.ClearPending(c[0]);
            magic.ClearScrollMarks(c[0]);
            c.Same();
        });
        Each("order", c =>
        {
            var before = c.Party.Members.ToList();
            var who = before[c.Int("who")];
            if (c.Int("down") != 0)
                PodCampOrder.MoveDown(c.Party.Members, who);
            else
                PodCampOrder.MoveUp(c.Party.Members, who);
            Same(c, c.Party.Members.Select(m => before.IndexOf(m)));
        });
        Each("findnpc", c =>
        {
            // the packed text: four characters of six bits in three bytes
            int bits = c.X.GetProperty("name").GetString()!.PadRight(4, '\0').Aggregate(0, (sum, ch) => sum << 6 | (ch & 0x3F));
            var vm = Run(c, FindNpc, 0x80, 3, (byte)(bits >> 16), (byte)(bits >> 8), (byte)bits, 0x01, 0x50, 0x00);
            Same(c, [vm.Memory.Read(0x0050) & 0xFF]);
        });
    }

    // ---- the map

    [RulesFact]
    public void The_maps_faces_steps_and_edges_are_the_programs()
    {
        foreach (var x in Root.Value.GetProperty("maps").EnumerateArray())
        {
            int w = x.GetProperty("w").GetInt32(), h = x.GetProperty("h").GetInt32();
            var map = new AreaMap(Convert.FromHexString(x.GetProperty("planes").GetString()!), w, h) { OneBitBarriers = true };
            foreach (var row in x.GetProperty("cases").EnumerateArray())
            {
                var v = row.EnumerateArray().Select(n => n.GetInt32()).ToArray();
                int script = v[0], px = v[1], py = v[2], f = v[3];
                Assert.True((v[4], v[5], v[6]) == (PodExplore.Passage(map, script, px, py, f), PodExplore.Wall(map, script, px, py, f), PodExplore.EventByte(map, script, px, py)),
                    $"{w}x{h}: {row} / ours {PodExplore.Passage(map, script, px, py, f)} {PodExplore.Wall(map, script, px, py, f)} {PodExplore.EventByte(map, script, px, py)}");
                for (int k = 0; k < 3; k++)
                {
                    int o = 7 + 8 * k;
                    var m = new EclMemory(profile: EclProfiles.Dqk11) { DqkMapSize = (w, h) };
                    (m.Position.X, m.Position.Y, m.Position.Facing) = ((byte)v[o], (byte)v[o + 1], (byte)f);
                    if (k == 0)
                    {
                        PodExplore.ForwardKey(m, map, script);
                        Assert.Equal(v[o + 7], m.PodGlobals[PodExplore.EdgeByte]);
                    }
                    else if (k == 2)
                    {
                        PodExplore.Move3D(m, map, script);
                        Assert.Equal((v[o + 5], v[o + 6]), (m.Position.WallAhead, m.Position.EventByte));
                    }
                    else
                        continue; // CALL 2's square below
                    Assert.Equal((v[o + 2], v[o + 3]), (m.Position.X, m.Position.Y));
                }
                var step = new EclMemory(profile: EclProfiles.Dqk11) { DqkMapSize = (w, h) };
                (step.Position.X, step.Position.Y, step.Position.Facing) = ((byte)v[15], (byte)v[16], (byte)f);
                Call2(step);
                Assert.Equal((v[17], v[18]), (step.Position.X, step.Position.Y));
            }
        }
        foreach (var row in Root.Value.GetProperty("over").EnumerateArray())
        {
            var v = row.EnumerateArray().Select(n => n.GetInt32()).ToArray();
            var m = new EclMemory(profile: EclProfiles.Dqk11);
            m.PodGlobals[PodExplore.OverlandXByte] = (byte)v[0];
            m.PodGlobals[PodExplore.OverlandYByte] = (byte)v[1];
            m.Position.Facing = (byte)v[2];
            PodExplore.OverlandMove(m);
            Assert.Equal((v[3], v[4], v[5], v[6]), (m.PodGlobals[PodExplore.OverlandXByte], m.PodGlobals[PodExplore.OverlandYByte], m.PodGlobals[PodExplore.FromXByte], m.PodGlobals[PodExplore.FromYByte]));
        }
    }

    private static void Call2(EclMemory m)
    {
        byte[] head = [0x01, 0x01, 0x14, 0x80, 0x01, 0x01, 0x14, 0x80, 0x01, 0x01, 0x18, 0x80, 0x01, 0x01, 0x18, 0x80, 0x01, 0x01, 0x14, 0x80];
        var at = (m.Position.X, m.Position.Y, m.Position.Facing);
        var vm = new EclVm(m, new ScriptedEclHost()) { Scripts = new OneBlock([.. head, EclOpcodes.Call, 0x01, 0x02, 0x00, 0x00]) };
        vm.LoadScript(1, 1);
        (m.Position.X, m.Position.Y, m.Position.Facing) = at;
        vm.RunVector(0);
    }
}
