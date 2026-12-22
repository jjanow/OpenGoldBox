using System.Text;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Data.Games;

namespace GoldBox.Client.Tests;

/// <summary>
/// CoK's camp Display <c>tpov_009a:17ae</c> against the program (<c>tools/scripts/cok_campmagic_oracle.py</c>, kind
/// display): the Client's own screen lists the same rows and labels, with CoK's names from the player's files.
/// </summary>
public sealed class CokCampDisplayProgramTests
{
    private static string? File_
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (Path.Combine(d.FullName, "tests/fixtures-private/cok/program-v1.2/campmagic.json") is var p && File.Exists(p))
                    return p;
            return null;
        }
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture campmagic.json";
            else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GOLDBOX_COK_DIR")))
                Skip = "needs GOLDBOX_COK_DIR";
        }
    }

    [OracleFact]
    public void Display_lists_what_the_program_lists()
    {
        var dir = new CokGameDirectory(Environment.GetEnvironmentVariable("GOLDBOX_COK_DIR")!);
        var res = ClientResources.Load(dir);
        var table = CokFight.Kit(dir)!.Spells;
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, rows = 0;
        foreach (var t in doc.RootElement.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == "display"))
        {
            n++;
            var party = new EclParty();
            foreach (var (rec, fx) in t.GetProperty("recs").EnumerateArray().Zip(t.GetProperty("effects").EnumerateArray()))
            {
                var c = new EclCharacter(Convert.FromHexString(rec.GetString()!), CreatureLayout.Cok.RecordSize, CreatureLayout.Cok);
                c.Name = Encoding.Latin1.GetString(c.Record, 1, c[0]);
                foreach (var e in fx.EnumerateArray())
                    c.Effects.Add([e[0].GetByte(), (byte)e[1].GetInt32(), (byte)(e[1].GetInt32() >> 8), 0, 0, 0, 0, 0, 0]);
                party.Members.Add(c);
            }
            party.CurrentIndex = 0;
            ListRequest? shown = null;
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = party };
            var state = new CampState();
            var spells = new CampSpells(table, CokSpellLists.IsScroll) { Cok = true };
            CampScreens.Display(new CampContext
            {
                Trade = new TradeContext
                {
                    Dialog = new Dialog(r =>
                    {
                        shown = r as ListRequest ?? throw new InvalidOperationException($"unexpected {r}");
                        return new ListAnswer(-1, 0);
                    }, new TextWindow()),
                    Text = res.Texts, Party = party, Pool = new uint[7], Treasure = [], Random = _ => 0, Memory = memory,
                    Cotab = true, CokItemRules = true,
                },
                State = state, Spells = spells, Memory = memory, Resources = res,
                Rest = new CampRest(memory, state, spells, _ => 0, (_, _) => { }, _ => false),
            });
            var nodes = t.GetProperty("log").EnumerateArray().Single(x => x[0].GetString() == "window")[1]
                .EnumerateArray().Select(x => (Text: x[0].GetString()!, Label: x[1].GetInt32() == 1)).ToList();
            string want = string.Join("/", nodes.Select(x => x.Text.ToUpperInvariant() + (x.Label ? "*" : "")));
            string have = string.Join("/", shown!.Rows.Select((r, i) => r.ToUpperInvariant() + (shown.Labels.Contains(i) ? "*" : "")));
            rows += nodes.Count;
            if (want != have)
                fails.Add($"{n}: program {want}\n  Client {have}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(6)));
        Assert.True(n >= 200 && rows > 2000, $"{n} cases, {rows} rows");
    }
}
