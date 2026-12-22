using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's effect handlers read last (s156, lane X; docs/re/sotsb-party.md section 6) against the program:
/// <c>tools/scripts/sotsb_handler_oracle.py GAMEDIR --late</c>, private fixture <c>sotsb/program-v1.30/handlers_late.json</c>.
/// Also the ageing test at a fight's end (<see cref="SotsbAging"/>) and the effect texts' catalogue keys.
/// </summary>
public class SotsbLateHandlerTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "handlers_late.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/handlers_late.json";
        }
    }

    private static JsonElement Root() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;

    /// <summary>Logs the call-outs as the oracle does (creatures: 0 the carrier, 1 the current character).</summary>
    internal sealed class LogCalls(EclCharacter c, EclCharacter? u = null) : ISotsbEffectCalls
    {
        public List<string> Log { get; } = [];
        public List<string> Texts { get; } = [];
        private int Who(EclCharacter? x) => x is null ? -1 : ReferenceEquals(x, c) ? 0 : ReferenceEquals(x, u) ? 1 : -2;
        public bool Save(EclCharacter x, int type, int modifier) => false;
        public void Remove(EclCharacter x, byte id, byte[]? node) => Log.Add($"remove,{id},{Who(x)}");
        public void Status(EclCharacter x, byte status, string text)
        {
            Log.Add($"status,{status},{Who(x)}");
            Texts.Add(text);
            x[CreatureField.Status] = status;
            x[CreatureField.InPlay] = 0;
        }
        public void Add(EclCharacter x, byte id, ushort minutes, byte param, bool onRemove) => Log.Add($"add,{id}");
        public void AddWithMessage(EclCharacter x, byte id, ushort minutes, byte param, bool onRemove, bool saved,
            bool negates, string text) => Log.Add($"addmsg,{id}");
        public void Damage(EclCharacter x, int damage, byte reduction, bool saved) => Log.Add($"damage,{damage}");
        public void Line(EclCharacter x, string text, int row, bool pause)
        {
            Log.Add($"line,{(pause ? 1 : 0)},{row},{Who(x)}");
            Texts.Add(text);
        }
        public void Message(EclCharacter x, string text, bool flag) => Log.Add("msg");
        public void ClearMessage() => Log.Add("clear");
        public int Distance(EclCharacter a, EclCharacter b) => 0;
        public void Recalculate(EclCharacter x) => Log.Add($"recalc,{Who(x)}");
        public void Redisplay(EclCharacter x) => Log.Add("redisplay");
        public void Teams() => Log.Add("teams");
        public void CallHandler(byte id, EclCharacter x, byte[]? node, bool removed) => Log.Add($"call,{id}");
        public byte Roll(int count, int sides) => 1;
        public EclCharacter? NearestFoe(EclCharacter x) => null;
        public void Missile(EclCharacter from, EclCharacter to, int picture) { }
        public bool Pick(EclCharacter x, byte spell, out EclCharacter? target)
        {
            target = null;
            return false;
        }
        public int Direction(EclCharacter from, EclCharacter to) => 0;
        public void Face(EclCharacter x, int direction) { }
        public void Panel(EclCharacter x, bool current) { }
        public bool Heal(EclCharacter x, byte amount, bool onlyBelowMaximum) => false;
        public void Healed(EclCharacter x) { }
        public void LoseSpell(EclCharacter x, byte spell) { }
    }

    private static string ItemKey(byte[] it) => Convert.ToHexString(it.AsSpan(0, 0x2A)).ToLowerInvariant()
        + Convert.ToHexString(it.AsSpan(0x2E)).ToLowerInvariant();

    private static (EclCharacter C, EffectHandlers Fx, LogCalls Calls) Hammer(JsonElement k, bool asProgram)
    {
        var rec = new byte[Rec];
        rec[0x160] = (byte)k.GetProperty("count").GetInt32();
        var c = new EclCharacter(rec, Rec);
        foreach (var it in k.GetProperty("items").EnumerateArray())
            c.Items.Add(Convert.FromHexString(it.GetString()!));
        var cur = new EclCharacter(new byte[Rec], Rec);
        var fx = new EffectHandlers(_ => 0) { Sotsb = true, CurrentCharacter = () => cur, List = () => [c, cur] };
        var calls = new LogCalls(c, cur);
        fx.SotsbCalls = calls;
        fx.SotsbHammerAsProgram = asProgram;
        fx.CallHandler(0x17, c, null, k.GetProperty("removed").GetInt32() != 0);
        return (c, fx, calls);
    }

    [OracleFact]
    public void Spiritual_hammer_handler_matches_the_program()
    {
        var cases = Root().GetProperty("hammer").EnumerateArray().ToList();
        Assert.Equal(400, cases.Count);
        int added = 0;
        foreach (var k in cases)
        {
            var (c, _, calls) = Hammer(k, asProgram: true);
            var res = k.GetProperty("result");
            var want = res.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(",", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString())));
            Assert.Equal(want, calls.Log);
            Assert.Equal(res.GetProperty("items").EnumerateArray().Select(x => x.GetString()), c.Items.Select(ItemKey));
            Assert.Equal(res.GetProperty("count").GetInt32(), c[CreatureField.ItemCount]);
            if (calls.Log.Count == 2)
                added++;
        }
        Assert.True(added > 50, $"{added} adds");
    }

    [OracleFact]
    public void Spiritual_hammer_is_readied_with_the_bug_fixed()
    {
        foreach (var k in Root().GetProperty("hammer").EnumerateArray())
        {
            var (c, _, calls) = Hammer(k, asProgram: false);
            if (calls.Log.Count != 2)
                continue;
            // no item table: the weapon slot reads empty, so the new hammer is readied
            var hammer = c.Items[^1];
            Assert.Equal(0x79, hammer[0x31]);
            Assert.Equal(1, hammer[ItemCommands.Readied]);
            Assert.Equal(SotsbEffectTexts.GainsItem17, calls.Texts.Single());
        }
    }

    [OracleFact]
    public void Non_weapon_damage_matches_the_program()
    {
        var cases = Root().GetProperty("damage").EnumerateArray().ToList();
        Assert.Equal(1200, cases.Count);
        int leaves = 0, lost = 0, notInPlay = 0;
        foreach (var k in cases)
        {
            var rec = new byte[Rec];
            var c = new EclCharacter(rec, Rec);
            c[CreatureField.Hp] = (byte)k.GetProperty("hp").GetInt32();
            c[CreatureField.Status] = (byte)k.GetProperty("status").GetInt32();
            c[CreatureField.InPlay] = (byte)k.GetProperty("inPlay").GetInt32();
            c[CreatureField.Hostile] = (byte)k.GetProperty("side").GetInt32();
            bool fight = k.GetProperty("mode").GetInt32() == 5;
            var log = new List<string>();
            var fx = new EffectHandlers(_ => 0) { Sotsb = true, CurrentCharacter = () => c, List = () => [c], InCombat = fight };
            fx.SpellLost = (x, s) => log.Add($"losespell,{s}");
            fx.LeaveMap = x => log.Add("leave");
            fx.Event += (x, e) =>
            {
                switch (e)
                {
                    case EffectEvent.NonWeaponDamage: log.Add("msg"); break;
                    case EffectEvent.CastingLost: log.Add("line"); break;
                    case EffectEvent.GoesDown: log.Add("line"); break;
                }
            };
            var f = new FightState();
            var teams = k.GetProperty("teams").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            f.TeamCount[0] = (byte)teams[0];
            f.TeamCount[1] = (byte)teams[1];
            var cr = Convert.FromHexString(k.GetProperty("combat").GetString()!);
            var r = f.Record(c);
            for (int i = 0; i < CombatRecord.Size; i++)
                r[i] = cr[i];
            fx.Trigger(0, c, f); // the fight state (no effects on the creature: nothing runs)
            fx.NonWeaponDamage(c, (byte)k.GetProperty("damage").GetInt32(), (byte)k.GetProperty("reduction").GetInt32(),
                k.GetProperty("saved").GetInt32() != 0);
            var res = k.GetProperty("result");
            var want = res.GetProperty("log").EnumerateArray()
                .Select(e => e[0].GetString()!)
                .Select((s, i) => s == "losespell" ? $"losespell,{res.GetProperty("log")[i][1].GetInt32()}" : s)
                .Where(s => s is "msg" or "line" or "leave" || s.StartsWith("losespell", StringComparison.Ordinal)).ToList();
            Assert.Equal(want, log);
            Assert.Equal(res.GetProperty("hp").GetInt32(), c[CreatureField.Hp]);
            Assert.Equal(res.GetProperty("status").GetInt32(), c[CreatureField.Status]);
            Assert.Equal(res.GetProperty("inPlay").GetInt32(), c[CreatureField.InPlay]);
            Assert.Equal(res.GetProperty("pending").GetInt32(), f.PendingDamage);
            var after = Convert.FromHexString(res.GetProperty("combat").GetString()!);
            foreach (int i in new[] { 0, 1, 3, 6, 7, 0x0E })
                Assert.True(after[i] == r[i], $"combat +{i:X}: want {after[i]}, got {r[i]}");
            if (fight)
                Assert.Equal(res.GetProperty("teams").EnumerateArray().Select(x => (byte)x.GetInt32()), f.TeamCount);
            leaves += log.Count(s => s == "leave");
            lost += log.Count(s => s.StartsWith("losespell", StringComparison.Ordinal));
            if (k.GetProperty("inPlay").GetInt32() == 0)
                notInPlay++;
        }
        Assert.True(leaves > 100 && lost > 100 && notInPlay > 100, $"{leaves} {lost} {notInPlay}");
    }

    [Fact]
    public void View_entries_follow_tpov_0100_0d0f()
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
        c[CreatureField.Money] = 5; // money
        c[CreatureField.Npc] = 0x80;
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Status] = 1; // Curse's Trade test takes status 1; SotSB's does not
        Assert.Equal([ViewEntry.Drop, ViewEntry.Exit], FightItemScreens.ViewEntriesSotsb(c, 0, false));
        c[CreatureField.SpellsMemorised + 0x4A] = 7;
        Assert.Contains(ViewEntry.Spells, FightItemScreens.ViewEntriesSotsb(c, 0, false));
        c[CreatureField.Npc] = 0;
        c[CreatureField.Status] = 0;
        c[CreatureField.Class] = 3; // a paladin
        c[CreatureField.CureDiseaseUses] = 1;
        Assert.Equal([ViewEntry.Spells, ViewEntry.Trade, ViewEntry.Drop, ViewEntry.Heal, ViewEntry.Cure, ViewEntry.Exit],
            FightItemScreens.ViewEntriesSotsb(c, 0, false));
        c.Effects.Add([FightItemScreens.SotsbHealedToday, 0, 0, 0, 0, 0, 0, 0, 0]);
        Assert.DoesNotContain(ViewEntry.Heal, FightItemScreens.ViewEntriesSotsb(c, 0, false));
        Assert.Equal([ViewEntry.Spells, ViewEntry.Drop, ViewEntry.Exit], FightItemScreens.ViewEntriesSotsb(c, 0, true));
    }

    [Fact]
    public void Items_entries_follow_tpov_0100_136a()
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Status] = 1;
        c[CreatureField.Npc] = 0x80;
        c[CreatureField.ItemCount] = 16;
        var m = new EclMemory();
        // mode 3: no Use (Curse's takes it); an NPC with status 1: no Trade, no Sell (Curse's deal test takes status 1)
        Assert.Equal([ItemsEntry.Ready, ItemsEntry.Drop, ItemsEntry.Join, ItemsEntry.Exit],
            FightItemScreens.ItemsEntriesSotsb(c, 3, null, m));
        Assert.Equal([ItemsEntry.Ready, ItemsEntry.Use, ItemsEntry.Drop, ItemsEntry.Join, ItemsEntry.Exit],
            FightItemScreens.ItemsEntriesSotsb(c, 4, null, m));
        c[CreatureField.Npc] = 0;
        c[CreatureField.ItemCount] = 3;
        Assert.Equal([ItemsEntry.Ready, ItemsEntry.Trade, ItemsEntry.Drop, ItemsEntry.Halve, ItemsEntry.Join, ItemsEntry.Sell,
            ItemsEntry.Id, ItemsEntry.Exit], FightItemScreens.ItemsEntriesSotsb(c, FightItemScreens.InShop, null, m));
        var rec = new CombatRecord();
        Assert.DoesNotContain(ItemsEntry.Use, FightItemScreens.ItemsEntriesSotsb(c, FightItemScreens.InFight, rec, m));
        rec[CombatRecord.ItemUseAllowed] = 1;
        Assert.Contains(ItemsEntry.Use, FightItemScreens.ItemsEntriesSotsb(c, FightItemScreens.InFight, rec, m));
    }

    private static EclCharacter Member(int race, ushort age, byte status = 0, byte inPlay = 1, byte side = 0, byte gender = 0)
    {
        var c = new EclCharacter(new byte[Rec], Rec);
        c[CreatureField.Race] = (byte)race;
        c.SetWord(CreatureField.Age, age);
        c[CreatureField.Status] = status;
        c[CreatureField.InPlay] = inPlay;
        c[CreatureField.Hostile] = side;
        c[CreatureField.Gender] = gender;
        return c;
    }

    [Theory]
    [InlineData(1, 0x636, SotsbAging.Verdict.None)]
    [InlineData(1, 0x637, SotsbAging.Verdict.Warning)]
    [InlineData(1, 0x640, SotsbAging.Verdict.Warning)]
    [InlineData(1, 0x641, SotsbAging.Verdict.Dies)]
    [InlineData(5, 0xBD, SotsbAging.Verdict.None)]
    [InlineData(5, 0xBE, SotsbAging.Verdict.Warning)]
    [InlineData(5, 0xC8, SotsbAging.Verdict.Dies)]
    [InlineData(6, 0x79, SotsbAging.Verdict.Dies)]
    [InlineData(0, 0xFFFF, SotsbAging.Verdict.None)]
    [InlineData(7, 0xFFFF, SotsbAging.Verdict.None)]
    public void Ageing_limits_by_race(int race, int age, SotsbAging.Verdict want) =>
        Assert.Equal(want, SotsbAging.Test(Member(race, (ushort)age)));

    [Fact]
    public void Ageing_skips_dead_and_stone_and_counts_witnesses()
    {
        Assert.Equal(SotsbAging.Verdict.None, SotsbAging.Test(Member(6, 0x100, status: 6)));
        Assert.Equal(SotsbAging.Verdict.Dies, SotsbAging.Test(Member(6, 0x100, status: 0x80))); // a signed byte
        var old = Member(6, 0x80, gender: 1);
        var friend = Member(1, 20);
        var foe = Member(1, 20, side: 1);
        var calls = new LogCalls(old, friend);
        var pages = new List<IReadOnlyList<object>>();
        SotsbAging.AfterFight([old, friend, foe], calls, pages.Add);
        Assert.Equal(["status,8,0"], calls.Log);
        Assert.Equal(3, pages.Count);
        Assert.Equal(SotsbAging.She, pages[1][0]);
        Assert.Equal([friend, SotsbAging.Weeps], pages[2]); // one witness: named
        var other = Member(1, 20);
        pages.Clear();
        SotsbAging.AfterFight([Member(6, 0x80), friend, other], new LogCalls(friend), pages.Add);
        Assert.Equal(SotsbAging.Grief, pages[2][0]);
        pages.Clear();
        SotsbAging.AfterFight([Member(6, 0x80), foe], new LogCalls(foe), pages.Add);
        Assert.Equal([SotsbAging.NoWitness], pages[2]);
    }

    [Fact]
    public void Ageing_warning_is_a_line_on_the_creature()
    {
        var hasted = Member(2, 0x13C);
        var calls = new LogCalls(hasted);
        var fx = new EffectHandlers(_ => 0) { Sotsb = true, List = () => [hasted] };
        fx.SotsbCalls = calls;
        fx.SotsbCell7D44 = 1;
        SotsbAging.AfterFight([hasted], fx.SotsbCalls, null);
        Assert.Equal(["line,1,10,0"], calls.Log);
        Assert.Equal(SotsbAging.Warning, calls.Texts.Single());
    }
}
