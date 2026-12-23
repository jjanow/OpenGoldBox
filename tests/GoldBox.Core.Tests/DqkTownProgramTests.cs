using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen's camp and item rules against her program (tools/scripts/dqk_town_oracle.py, fixture dqk/program-v1.1/town.json).</summary>
public sealed class DqkTownProgramTests
{
    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "program-v1.1", "town.json") is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class TownFactAttribute : FactAttribute
    {
        public TownFactAttribute()
        {
            if (DqkData.Dir is null)
                Skip = DqkData.SkipReason;
            else if (Fixture() is null)
                Skip = "needs the private fixture dqk/program-v1.1/town.json";
        }
    }

    private static readonly Lazy<JsonElement> Cases = new(() => JsonDocument.Parse(File.ReadAllText(Fixture()!)).RootElement);

    private static readonly Lazy<byte[]> Segment = new(() => DqkRules.SegmentOf(new DqkGameDirectory(DqkData.Dir!))!);

    internal static byte Ds(int at) => Segment.Value[at & 0xFFFF];

    private static int SpellClass(int s) => Ds(PodRecalc.Spells + s * 16);

    private static int SpellLevel(int s) => Ds(PodRecalc.Spells + s * 16 + 1);

    private static EclCharacter Person(JsonElement x) =>
        new(Convert.FromHexString(x.GetProperty("rec").GetString()!)[..DqkRecord.Size], DqkRecord.Size, CreatureLayout.Dqk);

    [TownFact]
    public void Slots_left_are_the_programs()
    {
        foreach (var x in Cases.Value.GetProperty("slots").EnumerateArray())
            Assert.Equal((x.GetProperty("rec").GetString(), x.GetProperty("left").GetInt32()), (x.GetProperty("rec").GetString(),
                DqkCamp.SlotsLeft(Person(x), x.GetProperty("cls").GetInt32(), x.GetProperty("level").GetInt32(), SpellClass, SpellLevel, out _)));
    }

    [TownFact]
    public void Who_casts_what_is_the_programs()
    {
        int can = 0;
        foreach (var x in Cases.Value.GetProperty("casts").EnumerateArray())
        {
            int spell = x.GetProperty("spell").GetInt32();
            bool mine = FightSpells.PodCanCast((byte)SpellClass(spell), Person(x), x.GetProperty("scroll").GetInt32() != 0, x.GetProperty("mode").GetInt32() == 5);
            Assert.True(mine == (x.GetProperty("can").GetInt32() != 0), $"spell {spell} class {SpellClass(spell)}: {mine}, {x}");
            can += mine ? 1 : 0;
        }
        Assert.True(can > 50);
    }

    [TownFact]
    public void Memorised_spells_sort_as_the_programs()
    {
        foreach (var x in Cases.Value.GetProperty("sorts").EnumerateArray())
        {
            var c = new EclCharacter(new byte[DqkRecord.Size], DqkRecord.Size, CreatureLayout.Dqk);
            PodRecordView r = c.Record;
            var before = Convert.FromHexString(x.GetProperty("before").GetString()!);
            for (int i = 0; i < before.Length; i++)
                r[DqkCamp.Memorised + i] = before[i];
            PodCampMagic.SortMemorised(c);
            Assert.Equal(x.GetProperty("after").GetString(), Convert.ToHexString([.. Enumerable.Range(0, before.Length).Select(i => r[DqkCamp.Memorised + i])]).ToLowerInvariant());
        }
    }

    [TownFact]
    public void Ready_answers_as_the_program()
    {
        foreach (var x in Cases.Value.GetProperty("ready").EnumerateArray())
        {
            int B(string k) => x.GetProperty(k).GetInt32();
            var c = Person(x);
            var item = new byte[EclCharacter.ItemRecordSize];
            (item[0x2E], item[0x35], item[0x36], item[0x34], item[0x3E]) = ((byte)B("type"), (byte)B("robe"), (byte)B("cursed"), (byte)B("readied"), (byte)B("magic"));
            var equipment = new byte[]?[13];
            foreach (var k in x.GetProperty("worn").EnumerateArray())
                equipment[k.GetInt32()] = new byte[EclCharacter.ItemRecordSize];
            var handled = new List<int>();
            var result = PodReady.Ready(c, item, equipment, (t, b) => Ds(PodRecalc.ItemTable + t * 16 + b), 2, (on, _) => handled.Add(on ? 1 : 0));
            string text = result.Message switch
            {
                PodReady.Message.Cursed => "It's Cursed!",
                PodReady.Message.ThiefLevel => "Thief Level Too Low",
                PodReady.Message.KenderOnly => "Usable Only By Kender",
                PodReady.Message.WrongClass => "Wrong Class",
                PodReady.Message.WrongOrder => "Wrong Magical Order",
                PodReady.Message.HandsFull => "Your hands are full!",
                PodReady.Message.AlreadyUsing => "slot",
                _ => "",
            };
            Assert.True(x.GetProperty("text").GetString() == text, $"{text}: {x}");
            Assert.Equal(B("after"), item[0x34]);
            Assert.Equal(x.GetProperty("handler").EnumerateArray().Select(h => h.GetInt32()), handled);
        }
    }

    /// <summary>The scroll's bytes are the program's; its spells may differ (the robe of the next spell is asked there: mended).</summary>
    [TownFact]
    public void Random_scroll_has_the_programs_bytes()
    {
        int same = 0;
        foreach (var x in Cases.Value.GetProperty("scrolls").EnumerateArray())
        {
            var random = new TurboPascalRandom(x.GetProperty("seed").GetUInt32());
            var file = Convert.FromHexString(x.GetProperty("template").GetString()!);
            var theirs = DqkRecord.TemplateFromFile(file);
            var ours = DqkItems.RandomScroll(n => random.Next((ushort)n) + 1, Ds);
            Assert.Equal(theirs[..14], ours[..14]);
            same += theirs[14] == ours[14] ? 1 : 0;
        }
        Assert.InRange(same, 5, 39);
    }
}
