using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's effect engine against the program (<c>tools/scripts/sotsb_handler_oracle.py</c>, private fixture
/// <c>sotsb/program-v1.30/handlers.json</c>, docs/re/sotsb-party.md section 6): the trigger classes of tpov_0145:0466, the aura
/// set of tpov_0145:0287, the empty table entries, and every class-12 handler called directly on made-up creatures.
/// </summary>
public class SotsbEffectHandlerTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "handlers.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/handlers.json";
        }
    }

    private static JsonElement Root() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;

    [OracleFact]
    public void Classes_match_tpov_0145_0466()
    {
        var classes = Root().GetProperty("classes");
        for (int cls = 0; cls < 256; cls++)
        {
            string want = "";
            if (classes.TryGetProperty(cls.ToString(), out var ids))
            {
                var all = ids.EnumerateArray().Select(x => x.GetInt32()).ToList();
                Assert.Equal(EffectHandlers.SotsbResistClasses.Contains(cls), all.Count > 0 && all[0] == -1);
                want = string.Join(",", all.Where(x => x >= 0));
            }
            var got = EffectHandlers.SotsbClasses.TryGetValue(cls, out var g) ? string.Join(",", g) : "";
            Assert.True(want == got, $"class {cls}: want {want}, got {got}");
        }
    }

    [OracleFact]
    public void Aura_set_and_empty_entries_match_the_table()
    {
        var root = Root();
        Assert.Equal(root.GetProperty("auraSet").EnumerateArray().Select(x => (byte)x.GetInt32()),
            EffectHandlers.SotsbAuraEffects.Order());
        var table = root.GetProperty("table");
        string[] empty = ["tpov_00a4:38ff", "tpov_00a4:05a3", "tpov_00a4:05cc", "tpov_00a4:065c", "tpov_00a4:16b3",
            "tpov_00a4:1927", "tpov_00a4:243b", "tpov_00a4:24f7"];
        var emptyIds = table.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String &&
            empty.Contains(p.Value.GetString())).Select(p => byte.Parse(p.Name)).Order();
        Assert.Equal(EffectHandlers.SotsbEmptyHandlers, emptyIds);
        // ids 1..113 and 120 are set; the class lists only name set ids
        var unset = table.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Null).Select(p => int.Parse(p.Name));
        Assert.Equal(Enumerable.Range(114, 6).Concat(Enumerable.Range(121, 20)), unset);
        Assert.Equal("tpov_00a4:3908", root.GetProperty("override").GetString());
    }

    [OracleFact]
    public void Class_12_handlers_match_the_program()
    {
        var cases = Root().GetProperty("cases").EnumerateArray().ToList();
        Assert.NotEmpty(cases);
        int n = 0, residue = 0, conBonus = 0, doubled = 0;
        foreach (var k in cases)
        {
            byte id = (byte)k.GetProperty("id").GetInt32();
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("creature").GetString()!), Rec);
            var cur = new EclCharacter(Convert.FromHexString(k.GetProperty("current").GetString()!), Rec);
            var node = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var cells = k.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            var want = k.GetProperty("cellsAfter").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            // Constitution outside 4..20 with save type 0, 2 or 4: handler 0x5E adds stack residue in the program (rule (b))
            if (id == 94 && cells[9] is 0 or 2 or 4 && c[0x19] is < 4 or > 20)
            {
                residue++;
                continue;
            }
            var fx = new EffectHandlers(_ => 0) { Sotsb = true, CurrentCharacter = () => cur, List = () => [c, cur] };
            var f = new FightState();
            fx.Trigger(0, c, f); // class 0 runs nothing: attaches the cells
            fx.Cells.SaveRoll = cells[0];
            fx.Cells.PendingEffect = cells[1];
            f.PendingDamage = cells[2];
            f.DamageFlags = cells[3];
            f.RateX2 = cells[4];
            fx.Cells.Spell = cells[6];
            f.DamageDice = cells[7];
            f.AttackRoll = (sbyte)cells[8];
            fx.Cells.SaveType = cells[9];
            fx.Cells.SaveSucceeded = cells[10];
            var before = (byte[])c.Record.Clone();
            fx.CallHandler(id, c, node, false);
            byte[] got = [fx.Cells.SaveRoll, fx.Cells.PendingEffect, checked((byte)f.PendingDamage), f.DamageFlags, f.RateX2, cells[5],
                fx.Cells.Spell, f.DamageDice, (byte)f.AttackRoll, fx.Cells.SaveType, fx.Cells.SaveSucceeded];
            Assert.True(want.SequenceEqual(got), $"handler {id}: cells want {string.Join(",", want)} got {string.Join(",", got)}");
            var changed = k.GetProperty("changed").EnumerateArray().ToDictionary(x => x[0].GetInt32(), x => (byte)x[1].GetInt32());
            for (int i = 0; i < Rec; i++)
                Assert.True((changed.TryGetValue(i, out var v) ? v : before[i]) == c[i], $"handler {id}: byte 0x{i:X}");
            Assert.Empty(fx.Diagnostics);
            if (id == 94 && want[0] != cells[0])
                conBonus++;
            if (id is 50 or 54 && want[2] != cells[2])
                doubled++;
            n++;
        }
        Assert.True(n >= 900, $"{n} cases ({residue} residue cases skipped)");
        // the branches the cases must reach: 0x5E's Constitution bands, 0x32 / 0x36's doubling after a failed save
        Assert.True(conBonus >= 10 && doubled >= 10, $"0x5E bonus {conBonus}, 0x32 / 0x36 doubled {doubled}");
    }

    /// <summary>The handlers of <c>EffectHandlers.SotsbMore.cs</c> (the "more" cases: carrier with its effect list and
    /// combat record, current character with its weapon, other creature; the dice answered from the case).</summary>
    [OracleFact]
    public void Other_class_handlers_match_the_program()
    {
        var root = Root();
        var itemBytes = Convert.FromHexString(root.GetProperty("items").GetString()!);
        var spells = Convert.FromHexString(root.GetProperty("spells").GetString()!);
        var seen = new HashSet<int>();
        int n = 0, branches = 0;
        foreach (var k in root.GetProperty("more").EnumerateArray())
        {
            byte id = (byte)k.GetProperty("id").GetInt32();
            bool same = k.GetProperty("same").GetInt32() == 1;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("creature").GetString()!), Rec);
            var u = same ? c : new EclCharacter(Convert.FromHexString(k.GetProperty("current").GetString()!), Rec);
            var o = new EclCharacter(Convert.FromHexString(k.GetProperty("other").GetString()!), Rec);
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add(Convert.FromHexString(e.GetString()!));
            var node = k.TryGetProperty("item", out var itemRec) ? Convert.FromHexString(itemRec.GetString()!)
                : c.Effects[k.GetProperty("node").GetInt32()];
            foreach (var it in k.GetProperty("items").EnumerateArray())
                u.Items.Add(Convert.FromHexString(it.GetString()!));
            var dice = new Queue<int>(k.GetProperty("dice").EnumerateArray().Select(x => x.GetInt32()));
            int rolls = 0;
            var items = new BaseItemTable((byte[])itemBytes.Clone());
            if (k.TryGetProperty("itemPatch", out var patch)) // ITEMS byte 7 bit 7 set for one 0x5A case (none has it)
                items.Set(patch[0].GetInt32(), 7, (byte)patch[1].GetInt32());
            if (k.TryGetProperty("otherEffects", out var oef))
                foreach (var e in oef.EnumerateArray())
                    o.Effects.Add(Convert.FromHexString(e.GetString()!));
            var fx = new EffectHandlers(_ => { rolls++; return (ushort)(dice.Dequeue() - 1); })
            {
                Sotsb = true, CurrentCharacter = () => u, List = () => same ? [c, o] : [c, u, o], Items = items, HealWrapsAsProgram = true,
                SotsbSpellTable = spells,
                InCombat = k.TryGetProperty("mode", out var mode) && mode.GetInt32() == 5,
            };
            var calls = new OracleCalls(k, c, u, o, dice, () => rolls++);
            fx.SotsbCalls = calls;
            fx.Event += (who, e) =>
            {
                if (e is EffectEvent.Silenced or EffectEvent.Ages) // tpov_0151:173f(1, 10, text, creature)
                    calls.Log.Add($"line,1,10,{calls.Who(who)}");
            };
            var f = new FightState();
            fx.Trigger(0, c, f);
            var rec = f.Record(c);
            Convert.FromHexString(k.GetProperty("combat").GetString()!).CopyTo(rec.Bytes, 0);
            rec.Other = o;
            var curBytes = Convert.FromHexString(k.GetProperty("currentCombat").GetString()!);
            if (!same)
            {
                curBytes.CopyTo(f.Record(u).Bytes, 0);
                f.Record(u).Other = c;
            }
            curBytes.CopyTo(f.Record(o).Bytes, 0); // the oracle gives the other creature the same bytes
            f.Record(o).Other = c;
            var cells = k.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            fx.Cells.SaveRoll = cells[0];
            fx.Cells.PendingEffect = cells[1];
            f.PendingDamage = cells[2];
            f.DamageFlags = cells[3];
            f.RateX2 = cells[4];
            fx.SotsbRate2 = cells[5];
            fx.Cells.Spell = cells[6];
            f.DamageDice = cells[7];
            f.TargetBlocked = cells[9];
            fx.Cells.Lock = cells[10];
            fx.Cells.MultiTarget = cells[11];
            f.AttackRoll = (sbyte)cells[13];
            f.HitsMade[1] = cells[14];
            f.HitsMade[2] = cells[15];
            f.Morale = cells[16];
            fx.Cells.SaveType = cells[17];
            fx.Cells.SaveSucceeded = cells[18];
            f.RoundCounter = cells[19]; // DS:8DC7
            fx.SotsbCell7D44 = cells[20];
            byte[] cb = (byte[])c.Record.Clone(), ub = (byte[])u.Record.Clone(), ob = (byte[])o.Record.Clone();
            fx.CallHandler(id, c, node, k.GetProperty("removed").GetInt32() == 1);
            if (fx.Diagnostics.Any(d => d.Contains("stack residue")))
                continue; // 0x61 with Constitution outside 4..20: the program adds an unset local (rule (b) stack residue)
            var res = k.GetProperty("result");
            var want = res.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            byte[] got = [fx.Cells.SaveRoll, fx.Cells.PendingEffect, checked((byte)f.PendingDamage), f.DamageFlags, f.RateX2,
                fx.SotsbRate2, fx.Cells.Spell, f.DamageDice, cells[8], f.TargetBlocked, fx.Cells.Lock,
                fx.Cells.MultiTarget, cells[12], (byte)f.AttackRoll, f.HitsMade[1], f.HitsMade[2], f.Morale,
                fx.Cells.SaveType, fx.Cells.SaveSucceeded, f.RoundCounter, fx.SotsbCell7D44];
            string at = $"handler 0x{id:X2} case {n}";
            Assert.True(want.SequenceEqual(got), $"{at}: cells want {string.Join(",", want)} got {string.Join(",", got)}");
            Changed(res.GetProperty("creature"), cb, c, at + " carrier");
            Changed(res.GetProperty("other"), ob, o, at + " other");
            if (!same)
                Changed(res.GetProperty("current"), ub, u, at + " current");
            var wantRec = Convert.FromHexString(res.GetProperty("combat").GetString()!);
            for (int i = 0; i < CombatRecord.Size; i++)
                if (i is < 0x0A or > 0x0D)
                    Assert.True(wantRec[i] == rec[i], $"{at}: combat record +0x{i:X}");
            Assert.Equal(res.GetProperty("combatOther").GetInt32() == 1, ReferenceEquals(rec.Other, o));
            Assert.True(res.GetProperty("otherCell").GetInt32() ==
                (ReferenceEquals(fx.Cells.Other, o) ? 1 : fx.Cells.Other is null ? 0 : -1),
                $"{at}: DS:87E3");
            var effects = res.GetProperty("effects").EnumerateArray().Select(x => x.GetString()!).ToList();
            Assert.Equal(effects.Count, c.Effects.Count);
            for (int i = 0; i < effects.Count; i++)
                Assert.True(effects[i] == Convert.ToHexString(c.Effects[i], 0, 5).ToLowerInvariant(), $"{at}: effect {i}");
            var log = res.GetProperty("log").EnumerateArray().ToList();
            Assert.Equal(log.Count(x => x[0].GetString() == "dice"), rolls);
            var wantLog = log.Where(x => x[0].GetString() != "dice").Select(x => string.Join(",",
                x.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString())));
            Assert.True(wantLog.SequenceEqual(calls.Log),
                $"{at}: call-outs want [{string.Join(" | ", wantLog)}] got [{string.Join(" | ", calls.Log)}]");
            if (res.TryGetProperty("otherEffects", out var oefAfter))
            {
                var oe = oefAfter.EnumerateArray().Select(x => x.GetString()!).ToList();
                Assert.Equal(oe.Count, o.Effects.Count);
                for (int i = 0; i < oe.Count; i++)
                    Assert.True(oe[i] == Convert.ToHexString(o.Effects[i], 0, 5).ToLowerInvariant(), $"{at}: other's effect {i}");
                foreach (var (key, who) in new[] { ("currentCombat", u), ("otherCombat", o) })
                {
                    if (key == "currentCombat" && same)
                        continue;
                    var wr = Convert.FromHexString(res.GetProperty(key).GetString()!);
                    var r = f.Record(who);
                    for (int i = 0; i < CombatRecord.Size; i++)
                        if (i is < 0x0A or > 0x0D)
                            Assert.True(wr[i] == r[i], $"{at}: {key} +0x{i:X}");
                    Assert.True((res.GetProperty(key + "Other").GetInt32() == 1) == ReferenceEquals(r.Other, c), $"{at}: {key} other");
                }
            }
            Assert.Empty(fx.Diagnostics);
            if (!want.SequenceEqual(cells) || res.GetProperty("creature").GetArrayLength() > 0)
                branches++;
            seen.Add(id);
            n++;
        }
        Assert.Equal(EffectHandlers.SotsbMoreHandlers.Concat(EffectHandlers.SotsbCalloutHandlers).Order(),
            seen.Select(x => (byte)x).Order());
        Assert.True(n >= 3000 && branches >= 500, $"{n} cases, {branches} with a change");
    }

    /// <summary>The effect add with its message tpov_0145:20c8 (<see cref="EffectHandlers.SotsbAddEffectWithMessage"/>)
    /// on a creature with no class-9 effect: the oracle's line, record add, message and clear against Core's events and
    /// list.</summary>
    [OracleFact]
    public void Effect_add_with_message_matches_tpov_0145_20c8()
    {
        int n = 0, added = 0, extended = 0, unaffected = 0;
        foreach (var k in Root().GetProperty("addmsg").EnumerateArray())
        {
            var c = new EclCharacter(new byte[Rec], Rec);
            foreach (var e in k.GetProperty("effects").EnumerateArray())
            {
                var b = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(e.GetString()!).CopyTo(b, 0);
                c.Effects.Add(b);
            }
            var fx = new EffectHandlers(_ => 0) { Sotsb = true, CurrentCharacter = () => c, List = () => [c] };
            var got = new List<string>();
            fx.Event += (_, e) =>
            {
                if (e == EffectEvent.Unaffected)
                    got.Add("line");
                else if (e == EffectEvent.EffectGained)
                    got.AddRange(["msg", "clear"]);
            };
            fx.Trigger(0, c, new FightState());
            int count = c.Effects.Count;
            int I(string p) => k.GetProperty(p).GetInt32();
            fx.SotsbAddEffectWithMessage(c, (byte)I("id"), (ushort)I("minutes"), (byte)I("param"), I("onRemove") != 0,
                I("saved") != 0, I("negates") == 1, I("text") != 0 ? "x" : null);
            var res = k.GetProperty("result");
            var log = res.GetProperty("log").EnumerateArray().ToList();
            if (c.Effects.Count > count)
            {
                var r = c.Effects[^1];
                got.Insert(0, $"add,{r[0]},{r[1] | r[2] << 8},{r[3]},{r[4]},0");
                c.Effects.RemoveAt(c.Effects.Count - 1);
                added++;
            }
            var want = log.Select(x => x[0].GetString() == "add"
                ? $"add,{x[1].GetInt32()},{x[2].GetInt32()},{x[3].GetInt32()},{x[4].GetInt32()},{x[5].GetInt32()}"
                : x[0].GetString()!).ToList();
            Assert.True(want.SequenceEqual(got), $"case {n}: want [{string.Join(" | ", want)}] got [{string.Join(" | ", got)}]");
            Assert.Equal(res.GetProperty("pending").GetInt32(), fx.Cells.PendingEffect);
            var effects = res.GetProperty("effects").EnumerateArray().Select(x => x.GetString()!).ToList();
            for (int i = 0; i < effects.Count; i++)
            {
                string g = Convert.ToHexString(c.Effects[i], 0, 5).ToLowerInvariant();
                if (g != k.GetProperty("effects")[i].GetString())
                    extended++;
                Assert.True(effects[i] == g, $"case {n}: effect {i}");
            }
            if (want.Contains("line"))
                unaffected++;
            Assert.Empty(fx.Diagnostics);
            n++;
        }
        Assert.True(n >= 500 && added >= 50 && extended >= 10 && unaffected >= 50,
            $"{n} cases: {added} added, {extended} extended, {unaffected} unaffected");
    }

    /// <summary>The oracle's trapped call-outs: each logged as the oracle logs it (creatures as 0 carrier, 1 current
    /// character, 2 other creature, -1 nil), the saves and distances answered from the case, several dice from its
    /// dice list.</summary>
    private sealed class OracleCalls(JsonElement k, EclCharacter c, EclCharacter u, EclCharacter o, Queue<int> dice,
        Action rolled) : ISotsbEffectCalls
    {
        private readonly Queue<int> _saves = new(k.TryGetProperty("saves", out var s) ? s.EnumerateArray().Select(x => x.GetInt32()) : []);
        private readonly Queue<int> _dists = new(k.TryGetProperty("dists", out var d) ? d.EnumerateArray().Select(x => x.GetInt32()) : []);
        public List<string> Log { get; } = [];

        public int Who(EclCharacter? x) =>
            x is null ? -1 : ReferenceEquals(x, c) ? 0 : ReferenceEquals(x, u) ? 1 : ReferenceEquals(x, o) ? 2 : -2;

        private int NodeAt(byte[]? node) =>
            node is null ? -1 : c.Effects.FindIndex(e => ReferenceEquals(e, node)) is var i and >= 0 ? i : -2;

        private static int B(bool b) => b ? 1 : 0;

        public bool Save(EclCharacter x, int type, int modifier)
        {
            Log.Add($"save,{type},{(byte)modifier},{Who(x)}");
            return (_saves.Count > 0 ? _saves.Dequeue() : 0) != 0;
        }

        public void Remove(EclCharacter x, byte id, byte[]? node) => Log.Add($"remove,{id},{Who(x)},{NodeAt(node)}");
        public void Status(EclCharacter x, byte status, string text) => Log.Add($"status,{status},{Who(x)}");
        public void Add(EclCharacter x, byte id, ushort minutes, byte param, bool onRemove) =>
            Log.Add($"add,{id},{minutes},{param},{B(onRemove)},{Who(x)}");
        public void AddWithMessage(EclCharacter x, byte id, ushort minutes, byte param, bool onRemove, bool saved,
            bool negates, string text) =>
            Log.Add($"addmsg,{id},{minutes},{param},{B(onRemove)},{B(saved)},{B(negates)},{Who(x)}");
        public void Damage(EclCharacter x, int damage, byte reduction, bool saved) =>
            Log.Add($"damage,{damage},{reduction},{B(saved)},{Who(x)}");
        public void Line(EclCharacter x, string text, int row, bool pause) => Log.Add($"line,{B(pause)},{row},{Who(x)}");
        public void Message(EclCharacter x, string text, bool flag) => Log.Add($"msg,{B(flag)},{Who(x)}");
        public void ClearMessage() => Log.Add("clear");

        public int Distance(EclCharacter a, EclCharacter b)
        {
            Log.Add($"dist,{Who(a)},{Who(b)}");
            return _dists.Count > 0 ? _dists.Dequeue() : 0;
        }

        public void Recalculate(EclCharacter x) => Log.Add($"recalc,{Who(x)}");
        public void Redisplay(EclCharacter x) => Log.Add($"redisplay,{Who(x)}");
        public void Teams() => Log.Add("teams");
        public void CallHandler(byte id, EclCharacter x, byte[]? node, bool removed) =>
            Log.Add($"call,{id},{Who(x)},{B(removed)}");

        public byte Roll(int count, int sides)
        {
            rolled();
            return (byte)dice.Dequeue();
        }

        public EclCharacter? NearestFoe(EclCharacter x)
        {
            Log.Add("foe");
            return o;
        }

        public void Missile(EclCharacter from, EclCharacter to, int picture)
        {
        }

        private readonly Queue<int> _picks = new(k.TryGetProperty("picks", out var p) ? p.EnumerateArray().Select(x => x.GetInt32()) : []);

        private readonly Queue<int> _dirs = new(k.TryGetProperty("dirs", out var dd) ? dd.EnumerateArray().Select(x => x.GetInt32()) : []);

        public int Direction(EclCharacter from, EclCharacter to)
        {
            Log.Add($"dir,{Who(from)},{Who(to)}");
            return _dirs.Count > 0 ? _dirs.Dequeue() : 0;
        }

        public void Face(EclCharacter x, int direction) => Log.Add($"face,{Who(x)},{direction}");

        private readonly Queue<int> _heals = new(k.TryGetProperty("heals", out var hh) ? hh.EnumerateArray().Select(x => x.GetInt32()) : []);

        public void Panel(EclCharacter x, bool current) => Log.Add($"panel,{Who(x)},{B(current)}");

        public bool Heal(EclCharacter x, byte amount, bool onlyBelowMaximum)
        {
            Log.Add($"heal,{amount},{B(onlyBelowMaximum)},{Who(x)}");
            return (_heals.Count > 0 ? _heals.Dequeue() : 0) != 0;
        }

        public void Healed(EclCharacter x) => Log.Add($"healed,{Who(x)}");
        public void LoseSpell(EclCharacter x, byte spell) => Log.Add($"losespell,{spell},{Who(x)}");

        public bool Pick(EclCharacter x, byte spell, out EclCharacter? target)
        {
            Log.Add($"pick,{spell}");
            target = o;
            return (_picks.Count > 0 ? _picks.Dequeue() : 0) != 0;
        }
    }

    /// <summary>The magic resistance tpov_0145:01e1 with the casting level tpov_0151:2e86, run through class 6.</summary>
    [OracleFact]
    public void Magic_resistance_matches_tpov_0145_01e1()
    {
        var root = Root();
        var spells = Convert.FromHexString(root.GetProperty("spells").GetString()!);
        int n = 0, resisted = 0, rolled = 0, residue = 0;
        foreach (var k in root.GetProperty("resist").EnumerateArray())
        {
            bool same = k.GetProperty("same").GetInt32() == 1;
            var c = new EclCharacter(new byte[Rec], Rec);
            var u = same ? c : new EclCharacter(new byte[Rec], Rec);
            Convert.FromHexString(k.GetProperty("levels").GetString()!).CopyTo(u.Record, 0x111);
            u.Record[0x6B] = (byte)k.GetProperty("race").GetInt32();
            u.Record[0xEF] = (byte)k.GetProperty("levelAtChange").GetInt32();
            c.Record[0x1A5] = (byte)k.GetProperty("creature").GetInt32();
            var dice = new Queue<int>(k.GetProperty("dice").EnumerateArray().Select(x => x.GetInt32()));
            int rolls = dice.Count;
            var fx = new EffectHandlers(_ => (ushort)(dice.Dequeue() - 1))
            {
                Sotsb = true, CurrentCharacter = () => u, List = () => [c], SotsbSpellTable = spells,
            };
            var f = new FightState();
            fx.Trigger(0, c, f);
            var cells = k.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            fx.Cells.PendingEffect = cells[0];
            f.PendingDamage = cells[1];
            f.DamageFlags = cells[2];
            fx.Cells.Spell = cells[3];
            fx.SotsbCell8D99 = cells[4];
            fx.Trigger(9, c, f); // class 9: the resistance, then its ids (none on the creature)
            if (fx.Diagnostics.Any(d => d.Contains("stack residue")))
            {
                residue++; // a spell past 0x75 whose class byte is not 0, 1, 3 or 4: the level is stack residue (rule (b))
                continue;
            }
            var want = k.GetProperty("cellsAfter").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            byte[] got = [fx.Cells.PendingEffect, checked((byte)f.PendingDamage), f.DamageFlags, fx.Cells.Spell, fx.SotsbCell8D99];
            Assert.True(want.SequenceEqual(got), $"case {n}: want {string.Join(",", want)} got {string.Join(",", got)}");
            Assert.Empty(dice);
            Assert.Empty(fx.Diagnostics);
            if (!want.SequenceEqual(cells))
                resisted++;
            if (rolls > 0)
                rolled++;
            n++;
        }
        Assert.True(n >= 500 && resisted >= 50 && rolled >= 200, $"{n} cases, {resisted} resisted, {rolled} rolled, {residue} residue");
    }

    private static void Changed(JsonElement changes, byte[] before, EclCharacter c, string at)
    {
        var changed = changes.EnumerateArray().ToDictionary(x => x[0].GetInt32(), x => (byte)x[1].GetInt32());
        for (int i = 0; i < Rec; i++)
        {
            if (i is >= 0xFB and < 0xFF or >= 0x1A1 and < 0x1A5 or >= 0x165 and < 0x199)
                continue;
            Assert.True((changed.TryGetValue(i, out var v) ? v : before[i]) == c[i], $"{at}: byte 0x{i:X}");
        }
    }

    [Fact]
    public void Damage_save_runs_the_sotsb_class_12_handlers_through_the_vm()
    {
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Sotsb13), new ScriptedEclHost());
        Assert.True(vm.Effects.Sotsb);
        var c = new EclCharacter(new byte[Rec], Rec);
        EffectHandlers.AddEffect(c, 78, 10, 0, false); // tpov_00a4:2674: save + 1
        Assert.Equal(8, vm.PartyRules.SotsbEffectTrigger!(c, 12, 7));
        Assert.Equal(7, vm.PartyRules.SotsbEffectTrigger!(new EclCharacter(new byte[Rec], Rec), 12, 7));
    }

    /// <summary>Original bugs (original-bugs.md "SotSB effect 0x5E" / "0x61"): below Constitution 4 (3 is a legal score)
    /// the Constitution save bonus adds an unset local in the program; the engine adds nothing and says so. At 4 the
    /// first band's +1.</summary>
    [Theory]
    [InlineData(0x5E, 0)]
    [InlineData(0x61, 2)]
    public void The_constitution_save_bonus_adds_nothing_at_constitution_3(byte id, byte saveType)
    {
        foreach (var (con, want) in new[] { (3, 10), (4, 11) })
        {
            var c = new EclCharacter(new byte[Rec], Rec);
            c[0x19] = (byte)con;
            var fx = new EffectHandlers(_ => 0) { Sotsb = true, CurrentCharacter = () => c, List = () => [c] };
            fx.Trigger(0, c, new FightState()); // attaches the cells
            fx.Cells.SaveRoll = 10;
            fx.Cells.SaveType = saveType;
            fx.CallHandler(id, c, [id, 0, 0, 0, 0, 0, 0, 0, 0], false);
            Assert.Equal(want, fx.Cells.SaveRoll);
            Assert.Equal(con == 3, fx.Diagnostics.Any(d => d.Contains("stack residue")));
        }
    }

    /// <summary>Original bug (original-bugs.md "SotSB: DAMAGE outside a fight reads the last fight's cells"): DAMAGE's
    /// class-12 run (<see cref="EffectHandlers.EclTrigger"/>) sees fresh fight cells, not the element mask a fight left:
    /// effect 0x0D (save + 1 unless element bit 3) gives its +1 although the last fight's mask had bit 3.</summary>
    [Fact]
    public void Damage_outside_a_fight_runs_the_save_effects_on_fresh_cells()
    {
        var c = new EclCharacter(new byte[Rec], Rec);
        c.Effects.Add([0x0D, 0, 0, 0, 0, 0, 0, 0, 0]);
        var fx = new EffectHandlers(_ => 0) { Sotsb = true, CurrentCharacter = () => c, List = () => [c] };
        fx.Trigger(0, c, new FightState { DamageFlags = 8 }); // a fight's leftover element mask (DS:87D5)
        Assert.Equal(11, fx.EclTrigger(c, 12, 10));
    }
}
