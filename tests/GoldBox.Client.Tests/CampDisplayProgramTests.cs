using System.Text;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// Camp Display 0x187ED against the program: the fixture <c>program-v1.3/camp_display.json</c> (private, from
/// <c>tools/scripts/por_campdisplay_oracle.py</c>: Display run whole on made-up parties with its nested list append
/// 0x18668 inside, the list window 0x2D669 trapped and every node's text and flag +0x29 logged). The Client's
/// <see cref="CampScreens.Display"/> builds its list for the same members from the game's own texts and spell table:
/// each row's text and which rows are labels are compared with the program's nodes.
/// </summary>
public class CampDisplayProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "camp_display.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/camp_display.json";
            else if (TestRig.PorDir() is null)
                Skip = "needs GOLDBOX_POR_DIR";
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);

    internal static EclCharacter Member(JsonElement spec)
    {
        var c = new EclCharacter();
        if (spec.TryGetProperty("bytes", out var b))
            foreach (var p in b.EnumerateObject())
                c[int.Parse(p.Name, System.Globalization.CultureInfo.InvariantCulture)] = (byte)p.Value.GetInt32();
        int n = c[0];
        c.Name = Encoding.Latin1.GetString(c.Record, 1, n);
        if (spec.TryGetProperty("effects", out var fx))
            foreach (var e in fx.EnumerateArray())
            {
                int mins = e[1].GetInt32();
                c.Effects.Add([(byte)e[0].GetInt32(), (byte)mins, (byte)(mins >> 8), 0, 0, 0, 0, 0, 0]);
            }
        return c;
    }

    [OracleFact]
    public void Display_0x187ED_lists_what_the_program_lists()
    {
        var dir = new PorGameDirectory(TestRig.PorDir()!);
        var program = dir.Program();
        var res = ClientResources.Load(dir);
        var text = new GameText(program);
        var table = PorSpellData.Spells(PorProgram.Open(dir)!)!;
        int n = 0, rows = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("display").EnumerateArray())
        {
            var party = new EclParty();
            party.Members.AddRange(c.GetProperty("party").EnumerateArray().Select(Member));
            party.CurrentIndex = 0;
            ListRequest? shown = null;
            var memory = new EclMemory { Party = party };
            var state = new CampState();
            var spells = new CampSpells(table, _ => false);
            var camp = new CampContext
            {
                Trade = new TradeContext
                {
                    Dialog = new Dialog(r =>
                    {
                        shown = r as ListRequest ?? throw new InvalidOperationException($"unexpected {r}");
                        return new ListAnswer(-1, 0);
                    }, new TextWindow()),
                    Text = text,
                    Party = party,
                    Pool = new uint[7],
                    Treasure = [],
                    Random = _ => 0,
                    Memory = memory,
                },
                State = state,
                Spells = spells,
                Rest = new CampRest(memory, state, spells, _ => 0, (_, _) => { }, _ => false),
                Memory = memory,
                Resources = res,
            };
            CampScreens.Display(camp);
            var nodes = c.GetProperty("log").EnumerateArray().Single(x => x.TryGetProperty("list", out _)).GetProperty("list")
                .EnumerateArray().Select(x => (Text: x[0].GetString()!, Flag: x[2].GetInt32())).ToList();
            Assert.NotNull(shown);
            string where = $"case {n}";
            if (nodes.Count != shown!.Rows.Count)
                fails.Add($"{where}: {nodes.Count} nodes, {shown.Rows.Count} rows");
            else
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (!string.Equals(nodes[i].Text, shown.Rows[i], StringComparison.OrdinalIgnoreCase))
                        fails.Add($"{where} row {i}: program '{nodes[i].Text}', Client '{shown.Rows[i]}'");
                    if ((nodes[i].Flag == 1) != shown.Labels.Contains(i))
                        fails.Add($"{where} row {i}: label {nodes[i].Flag}");
                    rows++;
                }
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences: " + string.Join("; ", fails.Take(12)));
        Assert.True(n >= 300 && rows > 2000, $"{n} cases, {rows} rows");
    }

    /// <summary>
    /// The rest-time line 0x243BC against the program (kind "draw": 0x243BC run with its two-digit helper 0x24331 inside,
    /// every START 0x76B6 logged): <see cref="CampScreens.RestUi.Draw"/> on the same rest time and highlight puts each
    /// drawn string in the same cells and colours of row 17. The Client also blanks row 17 first; 0x243BC does not
    /// (whether its callers do is not checked here).
    /// </summary>
    [OracleFact]
    public void The_rest_time_line_0x243BC_draws_what_the_program_draws()
    {
        var dir = new PorGameDirectory(TestRig.PorDir()!);
        var text = new GameText(dir.Program());
        int n = 0, cells = 0;
        foreach (var c in Root.Value.GetProperty("draw").EnumerateArray())
        {
            var state = new CampState();
            var t = c.GetProperty("restTime").EnumerateArray().Select(x => (ushort)x.GetInt32()).ToArray();
            t.CopyTo(state.RestTime, 0);
            var memory = new EclMemory { Party = new EclParty() };
            var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false);
            var w = new TextWindow();
            var camp = new CampContext
            {
                Trade = new TradeContext
                {
                    Dialog = new Dialog(_ => null, w),
                    Text = text,
                    Party = memory.Party,
                    Pool = new uint[7],
                    Treasure = [],
                    Random = _ => 0,
                    Memory = memory,
                },
                State = state,
                Spells = spells,
                Rest = new CampRest(memory, state, spells, _ => 0, (_, _) => { }, _ => false),
                Memory = memory,
            };
            int h = c.GetProperty("highlight").GetInt32();
            new CampScreens.RestUi(camp).Draw(h == 0xFF ? -1 : h);
            foreach (var x in c.GetProperty("log").EnumerateArray())
            {
                var d = x.GetProperty("text");
                int col = d[0].GetInt32(), row = d[1].GetInt32();
                byte colour = (byte)d[2].GetInt32();
                string s = d[3].GetString()!;
                for (int i = 0; i < s.Length; i++)
                {
                    var (ch, cc) = w.Cell(row, col + i);
                    Assert.True(char.ToUpperInvariant(s[i]) == char.ToUpperInvariant(ch) && cc == colour,
                        $"case {n} (highlight {h}): row {row} col {col + i} '{s[i]}' colour {colour}, Client '{ch}' {cc}");
                    cells++;
                }
            }
            n++;
        }
        Assert.True(n >= 300 && cells > 5000, $"{n} cases, {cells} cells");
    }
}
