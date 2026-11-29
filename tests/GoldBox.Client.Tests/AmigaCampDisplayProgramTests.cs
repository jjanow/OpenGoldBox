using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The Amiga camp's Display (hunk 1 +0x42C6) against the program: the fixture <c>amiga-v1.0/camp_display.json</c>
/// (private, from <c>tools/scripts/por_amiga_campdisplay_oracle.py</c>: Display run whole under unicorn's m68k on
/// made-up parties with its nested append +0x426A inside, the window hunk 25 +0x19F4 and the list routine hunk 13
/// +0x2B76 trapped and every node's text and flag +0x29 logged). The Client's <see cref="CampScreens.Display"/> under the
/// Amiga pages builds its list for the same members from the game's own texts and spell table: each row's text (in the
/// case the Amiga draws: the stored bytes), which rows are labels, the title and the list position are compared.
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class AmigaCampDisplayProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "amiga-v1.0", "camp_display.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture amiga-v1.0/camp_display.json";
            else if (TestRig.PorDir() is null)
                Skip = "needs GOLDBOX_POR_DIR";
        }
    }

    [OracleFact]
    public void The_Amiga_Display_lists_what_the_Amiga_program_lists()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var dir = new PorGameDirectory(TestRig.PorDir()!);
        var res = ClientResources.Load(dir);
        var text = new GameText(dir.Program());
        var table = PorSpellData.Spells(PorProgram.Open(dir)!)!;
        int n = 0, rows = 0;
        var fails = new List<string>();
        bool was = AmigaView.On;
        try
        {
            AmigaView.On = true;
            foreach (var c in root.GetProperty("display").EnumerateArray())
            {
                var party = new EclParty();
                party.Members.AddRange(c.GetProperty("party").EnumerateArray().Select(CampDisplayProgramTests.Member));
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
                var log = c.GetProperty("log").EnumerateArray().ToList();
                var nodes = log.Single(x => x.TryGetProperty("list", out _)).GetProperty("list")
                    .EnumerateArray().Select(x => (Text: x[0].GetString()!, Flag: x[1].GetInt32())).ToList();
                var call = log.Single(x => x.TryGetProperty("call", out var k) && k.GetString() == "list");
                var window = log.Single(x => x.TryGetProperty("call", out var k) && k.GetString() == "window");
                Assert.NotNull(shown);
                string where = $"case {n}";
                if (window.GetProperty("title").GetString() != shown!.Spell!.Title)
                    fails.Add($"{where}: title '{window.GetProperty("title").GetString()}', Client '{shown.Spell.Title}'");
                // The Amiga list routine's own label pen 26 (hunk 13 +0x309C) is DOS colour 13's.
                if (shown.Spell.LabelColour != 13)
                    fails.Add($"{where}: label colour {shown.Spell.LabelColour}");
                if (call.GetProperty("position").GetInt32() != shown.Selected)
                    fails.Add($"{where}: position {call.GetProperty("position").GetInt32()}, Client {shown.Selected}");
                if (nodes.Count != shown.Rows.Count)
                    fails.Add($"{where}: {nodes.Count} nodes, {shown.Rows.Count} rows");
                else
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        if (!string.Equals(nodes[i].Text, shown.Rows[i], StringComparison.Ordinal))
                            fails.Add($"{where} row {i}: program '{nodes[i].Text}', Client '{shown.Rows[i]}'");
                        if ((nodes[i].Flag == 1) != shown.Labels.Contains(i))
                            fails.Add($"{where} row {i}: label {nodes[i].Flag}");
                        rows++;
                    }
                n++;
            }
        }
        finally
        {
            AmigaView.On = was;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences: " + string.Join("; ", fails.Take(12)));
        Assert.True(n >= 300 && rows > 2000, $"{n} cases, {rows} rows");
    }
}
