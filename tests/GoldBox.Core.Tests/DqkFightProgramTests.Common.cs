using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

// The rules every part of the game shares and the level drain (tools/scripts/dqk_common_oracle.py, private fixture
// dqk/program-v1.1/common.json.gz; the routine ledger's Common rules and Levels), on the same made-up fights.
public sealed partial class DqkFightProgramTests
{
    private static string? CommonFixture => Fixture is null ? null : Path.Combine(Path.GetDirectoryName(Fixture)!, "common.json.gz");

    public sealed class CommonFactAttribute : FactAttribute
    {
        public CommonFactAttribute()
        {
            if (CommonFixture is null || !File.Exists(CommonFixture))
                Skip = "needs the private fixture dqk/program-v1.1/common.json.gz";
            else if (DqkData.Dir is null)
                Skip = DqkData.SkipReason;
        }
    }

    private static readonly Lazy<Dictionary<string, List<JsonElement>>> CommonCases = new(() =>
    {
        using var file = new GZipStream(File.OpenRead(CommonFixture!), CompressionMode.Decompress);
        return JsonDocument.Parse(file).RootElement.GetProperty("cases").EnumerateArray()
            .GroupBy(k => k.GetProperty("kind").GetString()!).ToDictionary(g => g.Key, g => g.ToList());
    });

    private static void Common(string kind, Func<Scene, string> one, Func<JsonElement, string>? want = null) =>
        Each(kind, s => one(More(s)), want, from: CommonCases);

    private static EffectHandlers Handlers(Scene s) => (EffectHandlers)s.Fight.Effects;

    /// <summary>What a case of this oracle adds to the scene: bytes of records and of the game's area, effects, items, the fight's cells.</summary>
    private static Scene More(Scene s)
    {
        var k = s.Case;
        foreach (var p in k.GetProperty("pokes").EnumerateArray())
            s.All[p[0].GetInt32()].PoolsRecord.Bytes[p[1].GetInt32()] = p[2].GetByte();
        foreach (var p in k.GetProperty("globals").EnumerateArray())
            s.Fight.Memory.PodGlobals[p[0].GetInt32() - 1] = p[1].GetByte();
        int i = 0;
        foreach (var own in k.GetProperty("fx").EnumerateArray())
        {
            var c = s.All[i++];
            if (own.ValueKind == JsonValueKind.Null)
                continue;
            c.Effects.Clear();
            foreach (var e in own.EnumerateArray())
                c.Effects.Add([e[0].GetByte(), (byte)e[1].GetInt32(), (byte)(e[1].GetInt32() >> 8), e[2].GetByte(), e[3].GetByte(), 0, 0, 0, 0]);
        }
        i = 0;
        foreach (var own in k.GetProperty("more").EnumerateArray())
        {
            var c = s.All[i++];
            if (own.ValueKind == JsonValueKind.Null)
                continue;
            c.Items.Clear();
            foreach (var item in own.EnumerateArray())
            {
                c.Items.Add(Ours(item[0]));
                c.Items.AddRange(item[1].EnumerateArray().Select(Ours));
            }
        }
        var h = Handlers(s);
        var st = s.Fight.State;
        h.PodUseFightState(st);
        h.UsePodCombatView();
        h.PodEngine!.Mode = 5; // as PodHostScreens.WireEffects
        if (k.TryGetProperty("other", out var other))
            s.Fight.Record(s.Me).Other = other.GetInt32() < 0 ? null : s.All[other.GetInt32()];
        if (k.TryGetProperty("current", out var current))
            st.Current = s.All[current.GetInt32()];
        if (k.TryGetProperty("cells2", out var cells))
        {
            byte V(string n) => cells.GetProperty(n).GetByte();
            (h.Cells.PendingEffect, h.Cells.SaveRoll, h.Cells.Spell, h.Cells.SaveSucceeded) = (V("pending"), V("roll"), V("spell"), 0);
            (st.DamageFlags, st.AttackRoll, st.DamageDice, st.HitsMade[1]) = (V("element"), (sbyte)V("attack"), V("dice"), 3);
            h.SetPodDamage(st, V("damage"));
        }
        return s;
    }

    private static byte[] Ours(JsonElement hex)
    {
        var b = Convert.FromHexString(hex.GetString()!);
        var i = Scene.Item(b);
        (i[PodItems.Value], i[PodItems.Value + 1]) = (b[0x2E], b[0x2F]);
        return i;
    }

    private static string CellsAfter(Scene s)
    {
        var (h, st) = (Handlers(s), s.Fight.State);
        return J(h.Cells.PendingEffect, st.DamageFlags, h.PodDamage(st), h.Cells.SaveRoll, (byte)st.AttackRoll, st.HitsMade[1]);
    }

    /// <summary>The handlers written down, with the roll changed as the oracle's ROLLS do.</summary>
    private static List<string> Written(Scene s)
    {
        var calls = new List<string>();
        Handlers(s).PodHandler = (id, c, node, removed) =>
        {
            calls.Add(J(id, s.All.IndexOf(c), node?[3] ?? 0, removed ? 1 : 0));
            int more = id switch { 1 => 2, 2 => -5, 26 => -30, 25 => -4, 69 => 3, 37 => -128, 207 => 5, _ => 0 };
            s.Fight.State.AttackRoll = (sbyte)(byte)(s.Fight.State.AttackRoll + more);
        };
        return calls;
    }

    private static string Nodes(EclCharacter c) => J(c.Effects.Select(e => J(e[0], e[1] | e[2] << 8, e[3], e[4])));
    private static string Standing(EclCharacter c) =>
        J(c[FightRules.Status], c[FightRules.Hostile], c[FightRules.InPlay], c.PoolsRecord.Bytes[0x198]);
    private static string Everyone(Scene s) => J(s.All.Select(Standing));

    /// <summary>0x07202's class 14 asks 152; the port may ask 151 there instead (the user's answer, s236), so that class passes with either.</summary>
    [CommonFact]
    public void Trigger_classes_07202()
    {
        Common("trigger", s =>
        {
            Handlers(s).InCombat = s.Int("mode") == 5;
            Handlers(s).DqkAuraksAsProgram = true; // play runs 151 where the program lists 152 (original-bugs.md)
            var calls = Written(s);
            Handlers(s).Trigger(s.Int("cls"), s.Me, s.Fight.State);
            return $"[{J(calls)},{CellsAfter(s)}]";
        }, k => k.GetProperty("out").GetRawText());
    }

    [CommonFact]
    public void A_scripts_attack_on_a_member_083D0() => Common("member", s =>
    {
        var calls = Written(s);
        bool hit = Handlers(s).PodWeaponRoll(s.Me, (byte)s.Int("bonus"));
        return $"[{J(calls)},{(hit ? 1 : 0)},{(hit && Handlers(s).PodWeaponRollHigh ? 1 : 0)},{(byte)s.Fight.State.AttackRoll}]";
    }, k =>
    {
        var o = k.GetProperty("out"); // the high mark after a miss: nobody reads it
        return $"[{o[0].GetRawText()},{o[1]},{(o[1].GetInt32() != 0 ? o[2].GetInt32() : 0)},{o[3]}]";
    });

    [CommonFact]
    public void The_attack_roll_08461() => Common("strike", s =>
    {
        var calls = Written(s);
        s.Fight.PodHighRoll = s.Int("high") != 0;
        bool hit = s.Fight.AttackRollPod(s.Me, s.Last, (byte)s.Int("ac"));
        return $"[{J(calls)},{(hit ? 1 : 0)},{(s.Fight.PodHighRoll ? 1 : 0)},{(byte)s.Fight.State.AttackRoll},{Nodes(s.Me)},{Nodes(s.Last)}]";
    });

    [CommonFact]
    public void Out_of_the_fight_08759() => Common("away", s =>
    {
        Handlers(s).PodHandler = (_, _, _, _) => { };
        ((FightMoves)s.Fight.Moves!).PutOutOfPlay(s.Fight, s.Me, (CreatureStatus)s.Int("status"));
        var r = s.Fight.Record(s.Me);
        var sizes = J([.. Enumerable.Range(1, s.All.Count).Select(k => (int)s.Map.SlotSize(k))]);
        var there = J([.. s.Case.GetProperty("places").EnumerateArray().Select(p => (int)s.Map.SlotAt(p[0].GetInt32(), p[1].GetInt32()))]);
        return $"[{Everyone(s)},{Nodes(s.Me)},{sizes},{J(r[0], r[3], r[6], r[7])},{there}]";
    });

    /// <summary>Both copies of the list: the engine's own (damage outside the attack) and the attack's.</summary>
    [CommonFact]
    public void Effects_that_end_with_the_fall_08856()
    {
        Common("fall", s =>
        {
            var calls = Written(s);
            Fight.PodDropEffects(s.Me, s.Fight.Effects);
            return $"[{J(calls)},{Nodes(s.Me)},{Standing(s.Me)}]";
        });
        Common("fall", s =>
        {
            var calls = Written(s);
            Handlers(s).RemoveEffectsHp0(s.Me);
            return $"[{J(calls)},{Nodes(s.Me)},{Standing(s.Me)}]";
        });
    }

    private static void Clouds(Scene s)
    {
        foreach (var b in s.Case.GetProperty("bodies").EnumerateArray())
            s.Map.Bodies.Add(new CombatMap.Body(s.All[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), b[3].GetByte()));
        foreach (var c in s.Case.GetProperty("clouds").EnumerateArray())
        {
            var cloud = new CotabCloud { Caster = s.Me, X = c[0].GetInt32(), Y = c[1].GetInt32(), PodRounds = c[2].GetByte(), PodTerrain = c[3].GetByte() };
            for (int i = 1; i <= 9; i++)
                (cloud.Under[i], cloud.Used[i]) = (c[4][i - 1].GetByte(), c[5][i - 1].GetInt32() != 0);
            s.Map.PodClouds.Add(cloud);
        }
        Array.Fill(s.Map.Arena.Bytes, (byte)0x17, CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
        foreach (var c in s.Case.GetProperty("cells").EnumerateArray())
            s.Map.Arena[c[0].GetInt32() % 50, c[0].GetInt32() / 50] = c[1].GetByte();
    }

    private static string CloudsAfter(Scene s) => $"{J(s.Map.PodClouds.Select(c =>
        $"[{s.All.IndexOf(c.Caster)},{c.X},{c.Y},{c.PodRounds},{c.PodTerrain},{J([.. c.Under[1..].Select((g, i) => c.Used[i + 1] ? g : 0)])},{J([.. c.Used[1..].Select(u => u ? 1 : 0)])}]"))},{Cells(s, 0x17)}";

    /// <summary>With the lines: blades, then acid or the air.</summary>
    [CommonFact]
    public void Clouds_end_09507() => Common("clouds", s =>
    {
        Clouds(s);
        var said = new List<string>();
        Handlers(s).Event += (_, e) => said.Add(e switch
        {
            EffectEvent.BladesEnd => "blades",
            EffectEvent.AcidDrains => "acid",
            EffectEvent.AirClears => "air",
            _ => e.ToString(),
        });
        Handlers(s).PodEndClouds((byte)s.Int("flag"));
        return $"[{CloudsAfter(s)},{J(said)}]";
    }, k =>
    {
        var o = k.GetProperty("out");
        var said = o[2].EnumerateArray().Select(t => t.GetString()!).Select(t => t.Contains("blade") ? "blades" : t.Contains("acid") ? "acid" : "air");
        return $"[{o[0].GetRawText()},{o[1].GetRawText()},{J(said)}]";
    });

    [CommonFact]
    public void A_kapaks_acid_50A0E() => Common("pool", s =>
    {
        Clouds(s);
        foreach (var at in s.Case.GetProperty("at").EnumerateArray())
            Handlers(s).DqkAcidPool(at[0].GetInt32(), at[1].GetInt32(), s.Last);
        return $"[{CloudsAfter(s)}]";
    });

    [CommonFact]
    public void Helpless_0A5F9() => Common("helpless", s => FightRules.IsHelpless(s.Me) ? "1" : "0");

    private static PodRecalc Faithful(bool water = false) => new(Kit.Value.PodRecalc!.Segment(), PodTables.Dqk) { FaithfulConEffect = true, FaithfulAttackRate = true, ThiefDexAsProgram = true, UnderWater = () => water };

    [CommonFact]
    public void Weapons_and_armour_worn_0A7C2() => Common("gear", s =>
    {
        Faithful(s.Fight.Memory.PodGlobals[0x3B] != 0).Stat(s.Me, (sbyte)s.Fight.Memory.PodGlobals[0x1B]);
        return Record(s.Me);
    });

    private static string Record(EclCharacter c) => $"\"{Convert.ToHexStringLower(c.PoolsRecord.Bytes.AsSpan(0x44, DqkRecord.Size - 0x44))}\"";

    [CommonFact]
    public void Strength_and_dexterity_0ACA4() => Common("numbers", s => J(s.Case.GetProperty("out").EnumerateArray().Select(o =>
    {
        var (b, r) = (s.Me.PoolsRecord.Bytes, s.Me.Record);
        (b[0x79], b[0x84], b[0x7F]) = (o[0].GetByte(), o[1].GetByte(), o[2].GetByte());
        return J(b[0x79], b[0x84], b[0x7F], (byte)SotsbRecalc.DexMissile(b[0x7F]), (byte)PodRecalc.StrengthCode(r), (byte)PodRecalc.StrHit(r),
            (byte)PodRecalc.StrDamage(r), (ushort)PodShop.Allowance(s.Me));
    })));

    [CommonFact]
    public void Handlers_over_the_shared_helpers_53775() => Common("effect", s =>
    {
        var h = Handlers(s);
        s.Fight.State.TargetBlocked = 0;
        h.DqkUnit!.Faithful = true; // 173 gives 8 for its 1d8 (original-bugs.md)
        h.PodRun((byte)s.Int("id"), s.Me, s.Me.Effects[0], s.Int("removed") != 0);
        return $"[{Everyone(s)},{J(s.All.Select(Nodes))},{CellsAfter(s)},{s.Fight.State.TargetBlocked}]";
    });

    /// <summary>0x4F66D and 0x4F41D through a drainer's blow, with the program's own numbers for the hit points the port mends.</summary>
    [CommonFact]
    public void Levels_drained_4F66D() => Common("drain", s =>
    {
        Convert.FromHexString(s.Case.GetProperty("record").GetString()!).CopyTo(s.Last.PoolsRecord.Bytes, 0x44);
        var h = Handlers(s);
        var ds = Kit.Value.PodRecalc!.Segment();
        var training = new PodTraining(ds, PodTables.Dqk) { ByteHp = true, FaithfulConDivision = true, CutBeforeQuestion = true, FaithfulReadyFlag = true };
        h.PodSeams.LevelLost = (c, mask, count, raise) => training.HitPointsLower(c, count, mask, n => s.Next((ushort)n),
            r => new PodModify(c, ds, new QuietModify()) { FaithfulFighterHp = true, FaithfulKnightHp = true, FaithfulConDivision = true }.MaxHp(r));
        h.PodSeams.ClassRecalc = Faithful().Class;
        FightSpells.PodWireEffects(h, Kit.Value.PodRecalc!, training);
        s.Seed = s.Case.GetProperty("seed").GetUInt32();
        h.PodRun((byte)s.Int("id"), s.Me, s.Me.Effects[0], false);
        return NoLevelLeft($"[{Record(s.Last)},{Nodes(s.Last)}]");
    }, k => NoLevelLeft(k.GetProperty("out").GetRawText()));

    /// <summary>The second level taken from who had one: the program reads his experience before its table (original-bugs.md), the port has 0.</summary>
    private static string NoLevelLeft(string text)
    {
        string At(int from, int to) => text[(2 + 2 * (from - 0x44))..(2 + 2 * (to - 0x44))];
        return At(0xA5, 0xAC).Trim('0') == "" && At(0x44, 0x48) == "00000040" ? text[..2] + "00000000" + text[10..] : text;
    }

    private sealed class QuietModify : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
    }

    /// <summary>A list as the oracle writes it: 0x28..0x38 of each item, and what its scrolls are.</summary>
    private static string Pack(EclCharacter c) => J(DqkBundles.Top(c.Items).Select(i =>
        $"[\"{Hers(i)}\",{J(DqkBundles.Scrolls(c.Items, i).Select(s => $"\"{Hers(s)}\""))}]"));

    private static string Hers(byte[] i)
    {
        byte[] b = [i[0x2E], i[0x2F], i[0x30], i[0x31], i[0x37], i[0x38], i[PodItems.Value], i[PodItems.Value + 1], i[0x32], i[0x33], i[0x34], 0, i[0x36], i[0x39], i[0x3C], i[0x3D], i[0x3E]];
        return Convert.ToHexStringLower(b);
    }

    private sealed class UseCalls(Scene s, List<string> calls) : IPodUseCalls
    {
        public bool IsScroll(byte[] item) => PodScroll.IsScroll(s.Me, item);
        public byte PickScrollSpell(byte[] item)
        {
            calls.Add($"[\"pick\",{(DqkBundles.IsBundle(item) ? 7 : 2)}]");
            return (byte)s.Int("pick");
        }
        public void FightRedraw() { }
        public void ItemMessage(EclCharacter user, byte[] item, bool inFight) { }
        public bool Cast(byte spell, byte ai)
        {
            calls.Add($"[\"cast\",{spell},{ai}]");
            return s.Int("cast") != 0;
        }
        public byte D100() => (byte)(s.Next(100) + 1);
        public void Oops(EclCharacter user) { }
        public bool FightAfterCast(EclCharacter user)
        {
            FightRules.EndActions(s.Fight.Record(user));
            return true;
        }
        public void SpendScroll(EclCharacter user, byte[] item, byte spell) => PodScroll.Spend(user, item, spell);
        public void RemoveItem(EclCharacter user, byte[] item) => DqkBundles.Remove(user, item);
        public byte PowerSpell(byte power) => DqkCamp.PowerSpell(power, s.Fight.Memory.PodGlobals[0x3B] != 0);
    }

    private static byte[] Chosen(Scene s) => DqkBundles.Top(s.Me.Items).ElementAt(s.Int("item"));

    [CommonFact]
    public void An_item_used_5ED25() => Common("use", s =>
    {
        var calls = new List<string>();
        bool done = PodUse.Use(s.Me, Chosen(s), s.Int("done") != 0, (byte)s.Int("mode"), Faithful().D, new UseCalls(s, calls), out _);
        var r = s.Fight.Record(s.Me);
        return $"[{J(calls)},{(done ? 1 : 0)},{Pack(s.Me)},{J(r[0], r[3], r[6], r[7])}]";
    });

    [CommonFact]
    public void An_item_let_go_5D950() => Common("letgo", s =>
    {
        var may = DqkItems.CanLetGo(s.Me, Chosen(s));
        bool asks = may == PodItems.LetGo.Asks;
        return J(may == PodItems.LetGo.Free || asks && s.Int("answer") != 0 ? 1 : 0, asks ? 1 : 0, may == PodItems.LetGo.Free || asks ? 0 : 1);
    }, k =>
    {
        // Mended (original-bugs.md): the program looks for the scribe's marks of a bundle's scrolls on the bundle itself, and never asks.
        var item = k.GetProperty("more")[0][k.GetProperty("item").GetInt32()];
        bool marked = item[1].EnumerateArray().Any(b => Convert.FromHexString(b.GetString()!)[0x36..0x39].Any(v => v >= 0x80));
        bool readied = Convert.FromHexString(item[0].GetString()!)[0x32] != 0;
        return marked && !readied ? J(k.GetProperty("answer").GetInt32(), 1, 0) : k.GetProperty("out").GetRawText();
    });

    private sealed class TradeCalls(Scene s) : IPodTradeCalls
    {
        public int Said;
        public EclCharacter? Pick(EclCharacter? start) => s.Int("pick") < 0 ? null : s.All[s.Int("pick")];
        public bool Overloaded(EclCharacter target, byte[] item)
        {
            PodShop.Recount(target);
            return PodShop.Refuses(target, item, stack: false);
        }
        public void SayOverloaded() => Said++;
        public void Give(EclCharacter target, byte[] item) => target.Items.AddRange(DqkItems.Copies(s.Me.Items, item));
        public void Remove(EclCharacter member, byte[] item) => DqkBundles.Remove(member, item);
        public void Recalculate(EclCharacter target) => PodShop.Recount(target);
    }

    [CommonFact]
    public void An_item_traded_5E808() => Common("trade", s =>
    {
        var calls = new TradeCalls(s);
        PodItemTrade.TradeItem(s.Me, Chosen(s), s.Me, calls);
        return $"[{Pack(s.Me)},{Pack(s.Last)},{calls.Said}]";
    });
}
