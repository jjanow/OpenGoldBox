using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The camp's Rest for preparation 0x17FAB against the program: the fixture <c>program-v1.3/camp_display.json</c>
/// (private, from <c>tools/scripts/por_campdisplay_oracle.py</c>, kind "prep": 0x17FAB run whole with the preparation
/// time 0x17831 inside and the rest loop 0x24A66 trapped). <see cref="CampRest.RestForPreparation"/> runs on the same
/// party with the rest-time menu answered Leave: the rest time it hands the rest (DS:6DC2..6DCF), each member's base
/// hours (0x2C), the interrupted flag and the rest time after (cleared) are compared.
/// </summary>
public class CampRestProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "por", "program-v1.3", "camp_display.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/por/program-v1.3/camp_display.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement);

    private static int[] Ints(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetInt32())];

    private sealed class Ui(CampState state) : ICampRestUi
    {
        public ushort[]? Handed;
        public bool ChooseRestTime(RestTimeMenu menu)
        {
            Handed = (ushort[])state.RestTime.Clone();
            return false;
        }
        public bool StopAsked() => throw new InvalidOperationException();
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone) { }
        public void Memorised(EclCharacter c, int spell) { }
        public void Scribed(EclCharacter c, int spell) { }
        public void Interrupted() { }
    }

    [OracleFact]
    public void Rest_for_preparation_0x17FAB_matches_RestForPreparation()
    {
        var dir = PorData.Open();
        var table = PorSpellData.Spells(PorProgram.Open(dir)!)!;
        var items = BaseItemTable.FromItemsFile(File.ReadAllBytes(dir.Find("ITEMS")!));
        int n = 0, timed = 0;
        foreach (var c in Root.Value.GetProperty("prep").EnumerateArray())
        {
            var memory = new EclMemory { Party = new EclParty() };
            foreach (var s in c.GetProperty("party").EnumerateArray())
            {
                var ch = new EclCharacter();
                foreach (var p in s.GetProperty("bytes").EnumerateObject())
                    ch[int.Parse(p.Name, System.Globalization.CultureInfo.InvariantCulture)] = (byte)p.Value.GetInt32();
                foreach (var it in s.GetProperty("items").EnumerateArray())
                    ch.Items.Add(Convert.FromHexString(it.GetString()!));
                memory.Party.Members.Add(ch);
            }
            var log = c.GetProperty("log").EnumerateArray().ToList();
            var handed = Ints(log.Single(x => x.TryGetProperty("rest", out _)).GetProperty("rest"));
            var state = new CampState { Camping = true };
            // the cells 0x17FAB does not write keep what they held: the program's values at the rest
            for (int i = 0; i < state.RestTime.Length; i++)
                state.RestTime[i] = i is CampTime.Minutes or CampTime.TenMinutes or CampTime.Hours ? (ushort)7 : (ushort)handed[i];
            var spells = new CampSpells(table, it => items[it[0x2E], BaseItemTable.Slot] is > 10 and < 14);
            var rest = new CampRest(memory, state, spells, _ => 0, (_, _) => { }, _ => false);
            var ui = new Ui(state);
            bool interrupted = rest.RestForPreparation(ui);
            string where = $"case {n}";
            Assert.True(ui.Handed is not null, $"{where}: no rest");
            Assert.True(handed.SequenceEqual(ui.Handed!.Select(x => (int)x)), $"{where}: rest time {string.Join(",", handed)}, engine {string.Join(",", ui.Handed!)}");
            Assert.Equal(Ints(c.GetProperty("prepHours")), memory.Party.Members.Select(m => (int)m[0x2C]));
            Assert.Equal(Ints(c.GetProperty("restTimeAfter")), state.RestTime.Select(x => (int)x));
            // the flag is the rest loop's answer (trapped in the program; Leave here)
            if (c.GetProperty("interrupted").GetInt32() == 0)
                Assert.True(c.GetProperty("flag").GetInt32() == (interrupted ? 1 : 0), $"{where}: flag");
            else
                Assert.Equal(1, c.GetProperty("flag").GetInt32());
            if (handed.Any(x => x != 0))
                timed++;
            n++;
        }
        Assert.True(n >= 300 && timed > 150, $"{n} cases, {timed} with a rest time");
    }
}
