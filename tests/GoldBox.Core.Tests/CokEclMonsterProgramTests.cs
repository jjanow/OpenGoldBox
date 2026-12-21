using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's LOADMON (<c>tpov_003e:0465</c>), CLRMON (<c>:12fe</c>) and TREASURE (<c>:1d21</c>) run under emulation
/// (<c>tools/scripts/cok_ecl_monster_oracle.py</c>, private fixture program-v1.2/monster.json) replayed through
/// <see cref="EncounterHost"/>, <see cref="CokEclMonsters"/> and <see cref="CokEclTreasure"/>.
/// </summary>
public class CokEclMonsterProgramTests
{
    private const int Rec = 0x199, ItemSize = 0x3F;

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "monster.json");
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
                Skip = "needs the private fixture cok/program-v1.2/monster.json";
        }
    }

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);
    private static List<byte[]> Hexes(JsonElement e) => e.EnumerateArray().Select(Hex).ToList();
    private static ushort[] Words(JsonElement e) => e.EnumerateArray().Select(v => (ushort)v.GetInt32()).ToArray();

    /// <summary>The chain pointers the oracle zeroes (effects +0xE3, items +0x143, +0x17F), next pointers of a node.</summary>
    private static bool RecordPointer(int i) => i is >= 0xE3 and < 0xE7 or >= 0x143 and < 0x147 or >= 0x17F and < 0x183;

    private static string Show(byte[] b, Func<int, bool> skip) =>
        Convert.ToHexString(b.Select((x, i) => skip(i) ? (byte)0 : x).ToArray());

    private static string Item(byte[] b) => Show(b, i => i is >= 0x2A and < 0x2E);
    private static string Effect(byte[] b) => Show(b, i => i is >= 5 and < 9);

    [OracleFact]
    public void Monster_and_treasure_handlers_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, wraps = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string kind = c.GetProperty("kind").GetString()!;
            try
            {
                if (kind == "TREASURE")
                    Treasure(c, fails, n);
                else
                    wraps += Monsters(c, kind, fails, n);
            }
            catch (Exception ex)
            {
                fails.Add($"case {n} {kind}: {ex.GetType().Name} {ex.Message}");
            }
        }
        Assert.True(n >= 400, $"only {n} cases");
        // Every leaf of the type table was rolled (the fixture's k = 0xFE cases), so each boundary was replayed.
        var made = doc.RootElement.GetProperty("cases").EnumerateArray()
            .SelectMany(c => c.GetProperty("made").EnumerateArray().Select(t => t.GetInt32())).ToHashSet();
        Assert.Equal(38, made.Count);
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ ({wraps} HP wraps capped):\n" + string.Join("\n", fails.Take(20)));
    }

    private static int Monsters(JsonElement c, string kind, List<string> fails, int n)
    {
        var host = new EncounterHost(new EclMemory { Party = new EclParty() }, new ScriptedEclHost(), new ScriptedEncounterUi(),
            new RecordingCombatRunner());
        var st = host.State;
        st.MonsterCount = c.GetProperty("count").GetInt32();
        st.IconSlot = c.GetProperty("slot").GetInt32();
        st.MonstersLoaded = c.GetProperty("loaded").GetInt32() != 0;
        var money = c.GetProperty("money").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
        money.CopyTo(st.Money, 0);
        st.TreasureItems.AddRange(Hexes(c.GetProperty("treasure")));
        var m = new CokEclMonsters(host) { UndeadCount = c.GetProperty("undead").GetInt32() };
        int wraps = 0;
        if (kind == "CLRMON")
            m.ClearMonsters();
        else
        {
            ushort level = (ushort)c.GetProperty("level").GetInt32();
            host.Difficulty = () => CokEclMonsters.Level(level);
            var record = c.GetProperty("monster").GetString()!;
            var loads = new List<int>();
            host.MonsterLoader = id =>
            {
                loads.Add(id);
                if (record.Length == 0)
                    return null;
                var ch = new EclCharacter(Convert.FromHexString(record), Rec, CreatureLayout.Cok);
                ch.Items.AddRange(Hexes(c.GetProperty("monster_items")));
                ch.Effects.AddRange(Hexes(c.GetProperty("monster_effects")));
                return ch;
            };
            var v = Words(c.GetProperty("values"));
            m.LoadMonster(v[0], v[1], v[2]);
            // The loader gets the id's low byte (the program passes a byte; the port's loader takes the word).
            var wl = c.GetProperty("loads").EnumerateArray().Select(x => x.GetInt32());
            if (!loads.Select(x => x & 0xFF).SequenceEqual(wl))
                fails.Add($"case {n} {kind}: loads [{string.Join(",", loads)}], program [{string.Join(",", wl)}]");
            var want = c.GetProperty("appended").EnumerateArray().ToList();
            if (want.Count != st.Monsters.Count)
                fails.Add($"case {n} {kind}: {st.Monsters.Count} records, program {want.Count}");
            for (int k = 0; k < Math.Min(want.Count, st.Monsters.Count); k++)
            {
                var got = st.Monsters[k];
                var wr = Hex(want[k].GetProperty("record"));
                // The program keeps the low byte of the scaled HP; the port keeps the whole product (original-bugs.md,
                // SotSB "Scaled HP past 255"; wide HP). Where the product passes 255 the HP values are checked against that rule.
                var raw = Convert.FromHexString(record);
                int lvl = level - 1;
                bool wrap = raw[0x18A] == 1 && lvl is >= 0 and < 5
                    && (raw[0x197] * (lvl + 2) / 4 > 255 || raw[0x62] * (lvl + 2) / 4 > 255);
                Func<int, bool> skip = RecordPointer;
                if (wrap)
                {
                    wraps++;
                    skip = i => RecordPointer(i) || i is 0x197 or 0x62;
                    // Both scaled with no cap, then both 1 when either is 0 (the program's zero rule, kept).
                    bool zero = DifficultyRules.Scale(raw[0x197], lvl) == 0 || DifficultyRules.Scale(raw[0x62], lvl) == 0;
                    foreach (int o in new[] { 0x197, 0x62 })
                        if (wr[o] != DifficultyRules.ScaleAsProgram(raw[o], lvl) && wr[o] != 1
                            || (o == 0x197 ? got.Hp : got.HpMax) != (zero ? 1 : DifficultyRules.Scale(raw[o], lvl)))
                            fails.Add($"case {n}: copy {k} HP +{o:X} {(o == 0x197 ? got.Hp : got.HpMax)} (program {wr[o]}, raw {raw[o]})");
                }
                if (Show(got.Record, skip) != Show(wr, skip))
                    fails.Add($"case {n} {kind}: copy {k} record differs");
                var wi = Hexes(want[k].GetProperty("items")).Select(Item);
                if (!got.Items.Select(Item).SequenceEqual(wi))
                    fails.Add($"case {n} {kind}: copy {k} items differ");
                var we = Hexes(want[k].GetProperty("effects")).Select(Effect);
                if (!got.Effects.Select(Effect).SequenceEqual(we))
                    fails.Add($"case {n} {kind}: copy {k} effects differ");
            }
            var icons = c.GetProperty("icons").EnumerateArray()
                .Select(i => $"LoadCombatIcon {i[1].GetInt32()} {i[0].GetInt32()}").ToList();
            var ui = ((ScriptedEncounterUi)host.Ui).Calls.Where(s => s.StartsWith("LoadCombatIcon")).ToList();
            if (!ui.SequenceEqual(icons))
                fails.Add($"case {n} {kind}: icons [{string.Join(",", ui)}], program [{string.Join(",", icons)}]");
        }
        void Eq(string what, long got, long want)
        {
            if (got != want)
                fails.Add($"case {n} {kind}: {what} {got}, program {want}");
        }
        Eq("current restored", 1, c.GetProperty("current_restored").GetBoolean() ? 1 : 0);
        Eq("count", st.MonsterCount, c.GetProperty("count_after").GetInt32());
        Eq("slot", st.IconSlot, c.GetProperty("slot_after").GetInt32());
        Eq("loaded", st.MonstersLoaded ? 1 : 0, c.GetProperty("loaded_after").GetInt32());
        Eq("undead", m.UndeadCount, c.GetProperty("undead_after").GetInt32());
        var wm = c.GetProperty("money_after").EnumerateArray().Select(v => v.GetUInt32());
        if (!st.Money.SequenceEqual(wm))
            fails.Add($"case {n} {kind}: money differs");
        var wt = Hexes(c.GetProperty("treasure_after")).Select(Item);
        if (!st.TreasureItems.Select(Item).SequenceEqual(wt))
            fails.Add($"case {n} {kind}: treasure differs");
        return wraps;
    }

    private static void Treasure(JsonElement c, List<string> fails, int n)
    {
        var st = new EncounterState();
        c.GetProperty("money").EnumerateArray().Select(v => v.GetUInt32()).ToArray().CopyTo(st.Money, 0);
        st.TreasureItems.AddRange(Hexes(c.GetProperty("treasure")));
        var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        var made = new List<int>();
        var block = Hexes(c.GetProperty("block"));
        var blocks = new List<int>();
        bool ok = CokEclTreasure.Run(st, Words(c.GetProperty("values")),
            k => { blocks.Add(k); return block; },
            t =>
            {
                made.Add(t);
                return Enumerable.Range(0, ItemSize).Select(i => (byte)((t * 7 + i * 13 + made.Count) & 0xFF)).ToArray();
            },
            s => rng.Next((ushort)s));
        void Eq(string what, string got, string want)
        {
            if (got != want)
                fails.Add($"case {n} TREASURE: {what} {got}, program {want}");
        }
        Eq("halted", (!ok).ToString(), c.GetProperty("halted").GetBoolean().ToString());
        Eq("blocks", string.Join(",", blocks), string.Join(",", c.GetProperty("blocks").EnumerateArray().Select(v => v.GetInt32())));
        Eq("made", string.Join(",", made), string.Join(",", c.GetProperty("made").EnumerateArray().Select(v => v.GetInt32())));
        Eq("seed", rng.Seed.ToString(), c.GetProperty("seed_after").GetUInt32().ToString());
        Eq("money", string.Join(",", st.Money), string.Join(",", c.GetProperty("money_after").EnumerateArray().Select(v => v.GetUInt32())));
        var wt = Hexes(c.GetProperty("treasure_after")).Select(Item);
        if (!st.TreasureItems.Select(Item).SequenceEqual(wt))
            fails.Add($"case {n} TREASURE: treasure differs ({st.TreasureItems.Count} items, program {c.GetProperty("treasure_after").GetArrayLength()})");
    }

    [Fact]
    public void Difficulty_word_maps_one_to_five_onto_the_five_levels()
    {
        Assert.Equal(DifficultyLevel.Novice, CokEclMonsters.Level(1));
        Assert.Equal((DifficultyLevel)4, CokEclMonsters.Level(5));
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok);
        c.Record[0x18A] = 1;
        c.Record[0x197] = c.Record[0x62] = 40;
        DifficultyRules.ScaleMonster(c, CokEclMonsters.Level(0), DifficultyRecord.For(c));
        DifficultyRules.ScaleMonster(c, CokEclMonsters.Level(6), DifficultyRecord.For(c));
        Assert.Equal(40, c.Record[0x197]);
        DifficultyRules.ScaleMonster(c, CokEclMonsters.Level(5), DifficultyRecord.For(c));
        Assert.Equal(60, c.Record[0x197]); // 40 * 6 >> 2
        Assert.Equal(60, c.Record[0x62]);
    }

    [Fact]
    public void Load_copies_the_record_zeroes_its_pointers_and_splits_the_chains()
    {
        Assert.Null(CokEclMonsters.Load(null));

        var record = Enumerable.Repeat((byte)0xAA, 0x199).ToArray();
        var itemsPart = Enumerable.Repeat((byte)0xBB, 2 * 0x3F).ToArray();
        var effectsPart = Enumerable.Repeat((byte)0xCC, 9 + 5).ToArray();
        var monster = new MonsterData(record, new List<byte[]> { itemsPart }, new List<byte[]> { effectsPart });
        var result = CokEclMonsters.Load(monster);
        Assert.NotNull(result);
        Assert.Equal(CokEclMonsters.RecordSize, result.Record.Length);
        Assert.Same(CreatureLayout.Cok, result.Layout);
        Assert.Equal(0xAA, result.Record[0x10]);

        foreach (int o in new[] { 0x143, 0x145, 0xE3, 0xE5, 0x17F, 0x181, 0x183, 0x185 })
        {
            Assert.Equal(0, result.Record[o]);
            Assert.Equal(0, result.Record[o + 1]);
        }

        Assert.Equal(2, result.Items.Count);
        for (int i = 0; i < result.Items.Count; i++)
        {
            var it = result.Items[i];
            Assert.Equal(0x3F, it.Length);
            Assert.Equal(0xBB, it[0]);
            for (int j = 0x2A; j < 0x2E; j++)
                Assert.Equal(0, it[j]);
        }

        Assert.Equal(2, result.Effects.Count);
        for (int i = 0; i < result.Effects.Count; i++)
        {
            var ef = result.Effects[i];
            Assert.Equal(9, ef.Length);
            for (int j = 5; j < 9; j++)
                Assert.Equal(0, ef[j]);
        }
        Assert.Equal(0xCC, result.Effects[0][0]);
        Assert.Equal(0xCC, result.Effects[1][0]);
        for (int j = 0; j < 5; j++)
            Assert.Equal(0xCC, result.Effects[1][j]);

        var shortRecord = Enumerable.Repeat((byte)0xAA, 0x100).ToArray();
        var shortResult = CokEclMonsters.Load(new MonsterData(shortRecord, Array.Empty<byte[]>(), Array.Empty<byte[]>()));
        Assert.NotNull(shortResult);
        Assert.Equal(CokEclMonsters.RecordSize, shortResult.Record.Length);
        Assert.Equal(0, shortResult.Record[0x150]);
    }
}
