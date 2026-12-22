using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;

namespace GoldBox.Client.Tests;

/// <summary>
/// Death Knights' camp Display <c>tpov_0057:15aa</c> against the program (tools/scripts/dkk_items_oracle.py, list "display"):
/// every effect id, eight to a member, and a member without effects. And the party panel's labels by its own ids.
/// </summary>
public sealed class DkkCampDisplayProgramTests
{
    private static string? File_
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (Path.Combine(d.FullName, "tests/fixtures-private/dkk/program-v1.10/items.json") is var p && File.Exists(p))
                    return p;
            return null;
        }
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture dkk/program-v1.10/items.json";
            else if (!DkkData.Present)
                Skip = "needs GOLDBOX_DKK_DIR";
        }
    }

    [OracleFact]
    public void Display_lists_what_the_program_lists()
    {
        var dir = new DkkGameDirectory(DkkData.Dir!);
        var res = ClientResources.Load(dir);
        var table = DkkFight.Kit(dir)!.Spells;
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var t in doc.RootElement.GetProperty("display").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(new byte[CreatureLayout.Dkk.RecordSize], CreatureLayout.Dkk.RecordSize, CreatureLayout.Dkk) { Name = "NAME" };
            foreach (var e in t.GetProperty("effects").EnumerateArray())
                c.Effects.Add([e.GetByte(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var party = new EclParty { Members = { c }, CurrentIndex = 0 };
            ListRequest? shown = null;
            var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = party };
            var state = new CampState();
            var spells = new CampSpells(table, _ => false) { Cok = true, Dkk = true };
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
            string want = string.Join("/", t.GetProperty("rows").EnumerateArray().Select(x => x[0].GetString()!.ToUpperInvariant() + (x[1].GetInt32() == 1 ? "*" : "")));
            string have = string.Join("/", shown!.Rows.Select((r, i) => r.ToUpperInvariant() + (shown.Labels.Contains(i) || r == " " ? "*" : "")));
            if (want != have)
                fails.Add($"{n}: program {want}\n  Client {have}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(12)));
        Assert.Equal(33, n);
    }

    /// <summary>The character page <c>tpov_0092:006e</c> (with :06cc, :0751, :0aae, :05ff): every value the program writes.</summary>
    [OracleFact]
    public void The_character_page_shows_what_the_program_shows()
    {
        var dir = new DkkGameDirectory(DkkData.Dir!);
        var res = ClientResources.Load(dir);
        var names = PartyMenuFlow.DkkProgramTables(dir) is { } t ? PartyMenuFlow.CokNames(t.Ds, t.Recalc.Tables) : null;
        Assert.NotNull(names);
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("sheet").EnumerateArray())
        {
            n++;
            var texts = k.GetProperty("texts").EnumerateArray()
                .Select(x => (Row: x[0].GetInt32(), Col: x[1].GetInt32(), Text: x[3].GetString()!.Trim().ToUpperInvariant())).ToList();
            string At(int row, int from, int to) => string.Join(" ", texts.Where(x => x.Row == row && x.Col >= from && x.Col < to).Select(x => x.Text));
            // The record after the page: it recalculates the movement 0xD7 (our recalculation runs before the page).
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("after").GetString()!), CreatureLayout.Dkk.RecordSize, CreatureLayout.Dkk);
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add([e.GetByte(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var s = SheetRules.Por(res, c, null, null, _ => "", null, names);
            void Same(string what, string want, object have)
            {
                if (want != have.ToString())
                    fails.Add($"{n} {what}: program '{want}', Client '{have}'");
            }
            Same("status", At(1, 27, 40), s.Status);
            Same("gender", At(3, 1, 8), s.Gender);
            Same("age", At(3, 8, 20), s.Age + " YEARS");
            Same("alignment", At(4, 1, 20), s.Alignment);
            Same("race", At(4, 20, 40), s.Race);
            // A made-up mage without a robe gets the empty name's blank from the program; no created or trained mage is without.
            Same("class", At(5, 1, 40).Replace("  ", " ").Replace("/ ", "/"), s.Class.Trim().Replace("  ", " "));
            Same("levels", At(7, 7, 20), s.Levels);
            Same("experience", At(7, 20, 40), "EXPERIENCE " + s.Experience);
            for (int i = 0; i < 6; i++)
            {
                var a = s.Abilities[i];
                Same("ability " + i, At(9 + i, 5, 7), a.Value);
                Same("mark " + i, At(9 + i, 12, 13), a.Changed ? "*" : "");
            }
            var coins = texts.Where(x => x.Row is >= 9 and < 17 && x.Col >= 20).Select(x => x.Text);
            Same("money", string.Join(" ", coins), string.Join(" ", s.Money.Select(m => m.Coin + " " + m.Amount)));
            Same("hit points", string.Concat(texts.Where(x => x.Row == 3 && x.Col > 30).Select(x => x.Text)), s.Hp + "/" + s.HpMax);
            Same("armour class", At(17, 13, 20), s.ArmourClass);
            Same("encumbrance", At(17, 33, 40), s.Encumbrance);
            Same("thac0", At(18, 10, 20), s.Thac0);
            Same("movement", At(18, 30, 40), s.Movement);
            Same("damage", At(19, 11, 40), s.Damage.ToUpperInvariant());
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n}:\n" + string.Join("\n", fails.Take(25)));
        Assert.Equal(200, n);
    }

    /// <summary>The panel reads Death Knights' ids: these mean something else in Champions, or nothing.</summary>
    [Fact]
    public void The_panel_labels_follow_the_games_own_effect_ids()
    {
        var t = EffectLabels.DkkTable(null, null);
        Assert.Equal(("NEEDS +3 WEAP.", true), (t[66].Name, t[66].Resist));
        Assert.Equal("AC-4, NO SAVES", t[57].Name);
        Assert.Equal("HEALED TODAY", t[109].Name);
        Assert.All(t.Keys, id => Assert.InRange(id, (byte)1, (byte)(EffectHandlers.DkkHandlers.Length - 1)));
    }
}
