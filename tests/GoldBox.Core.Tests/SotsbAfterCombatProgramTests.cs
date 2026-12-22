using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's after-combat step against the program itself: the private fixture <c>sotsb/program-v1.30/after.json</c>
/// (<c>tools/scripts/sotsb_after_oracle.py</c>, docs/re/sotsb-town.md §3) holds made-up lists run through
/// <c>tpov_0072:17b8</c>. <see cref="AfterCombat"/> on SotSB's profile, as <c>EncounterHost.AfterCombatStepCotab</c> runs
/// it, must leave the same records, list, pool, treasure, cells and flags and show the same summary.
/// </summary>
public class SotsbAfterCombatProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "after.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/after.json";
        }
    }

    private const int Rec = 0x1B7;

    private static bool PointerByte(int b) => b is >= 0xFB and < 0xFF or >= 0x161 and < 0x165 or >= 0x19D and < 0x1A5;

    private static string Item(byte[] b) => Convert.ToHexString(b, 0, 0x2A) + Convert.ToHexString(b, 0x2E, b.Length - 0x2E);
    private static string Item(string hex) => Item(Convert.FromHexString(hex));

    /// <summary>The summary's number goes through Str into a string[10] (<c>tpov_0072:0abd</c>): an eleven-character
    /// share (below −999,999,999, only from a wrapped pool) loses its last digit on screen.</summary>
    private static string Str10(int v) => v.ToString() is var t && t.Length > 10 ? t[..10] : t;

    [OracleFact]
    public void After_combat_matches_tpov_0072_17b8()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("after").EnumerateArray())
        {
            string what = $"case {n++}";
            var all = new List<EclCharacter>();
            var recs = k.GetProperty("records").EnumerateArray().ToList();
            var items = k.GetProperty("items").EnumerateArray().ToList();
            var effects = k.GetProperty("effects").EnumerateArray().ToList();
            for (int j = 0; j < recs.Count; j++)
            {
                var c = new EclCharacter(Convert.FromHexString(recs[j].GetString()!), Rec, CreatureLayout.Sotsb);
                foreach (var it in items[j].EnumerateArray())
                    c.Items.Add(Convert.FromHexString(it.GetString()!));
                foreach (var ef in effects[j].EnumerateArray())
                    c.Effects.Add(Convert.FromHexString(ef.GetString()!));
                all.Add(c);
            }
            var memory = new EclMemory(profile: EclProfiles.Sotsb13)
            {
                Party = new EclParty { CurrentIndex = k.GetProperty("currentBefore").GetInt32() },
                TypesText = k.GetProperty("dsBefore").GetProperty("67F8").GetInt32() != 0,
            };
            memory.Party.Members.AddRange(all);
            bool demo = k.GetProperty("demo").GetInt32() != 0;
            var state = new EncounterState
            {
                Duel = k.GetProperty("duel").GetInt32() != 0,
                CotabLastShare = k.GetProperty("share").GetInt32(),
            };
            int i = 0;
            foreach (var np in k.GetProperty("notParty").EnumerateArray())
            {
                if (np.GetInt32() == 1)
                    state.NotParty.Add(all[i]);
                i++;
            }
            foreach (var cell in k.GetProperty("cells").EnumerateObject())
                EncounterHost.WriteCell(memory, (ushort)(Convert.ToUInt16(cell.Name, 16) - 0x1100), (ushort)cell.Value.GetInt32());
            foreach (var cell in k.GetProperty("globals").EnumerateObject())
                memory.Cells4900[Convert.ToUInt16(cell.Name, 16) - 0x4B00] = (ushort)cell.Value.GetInt32();
            int p = 0;
            foreach (var v in k.GetProperty("pool").EnumerateArray())
                state.Money[p++] = v.GetUInt32();
            foreach (var t in k.GetProperty("treasure").EnumerateArray())
                state.TreasureItems.Add(Convert.FromHexString(t.GetString()!));
            int thrown = k.GetProperty("thrown").GetInt32();
            state.LastThrownItem = thrown >= 0 ? state.TreasureItems[thrown] : null;

            var log = new List<string>();
            var diag = new List<string>();
            var step = new AfterCombat(memory, state, _ => 0, diag)
            {
                Demo = demo,
                EndMindEffects = false, // the original's list, without our fix
                RemoveEffect = (c, id) =>
                {
                    int e = c.Effects.FindIndex(x => x[0] == id);
                    if (e < 0)
                        return;
                    log.Add($"remove {all.IndexOf(c)} {id}");
                    c.Effects.RemoveAt(e);
                },
                Recalculate = c => log.Add($"recalc {all.IndexOf(c)}"),
            };
            var outcome = step.Run();
            List<string>? lootTreasure = null;
            uint[]? lootPool = null;
            if (!demo)
            {
                if (!outcome.PartyDefeated || state.Duel)
                {
                    step.SotsbSweepAmmunition();
                    log.Add("npc " + string.Join(",", state.Money));
                    var shown = step.SotsbSummary(outcome);
                    string line = shown.Summary switch
                    {
                        AfterCombatSummary.PartyWon => "won",
                        AfterCombatSummary.PartyFled => "fled",
                        _ => "-",
                    };
                    bool found = state.Money.Any(v => v != 0) || state.TreasureItems.Count > 0;
                    log.Add($"summary {line} {(shown.ExperienceShown ? Str10(shown.ExperienceShare) : "x")} {(found ? "found" : "none")}");
                    if (found)
                    {
                        lootTreasure = state.TreasureItems.Select(Item).ToList();
                        lootPool = (uint[])state.Money.Clone();
                        log.Add("loot");
                    }
                }
                else
                    log.Add("destroyed");
                step.Finish(outcome);
                memory.Cells4900[AfterCombat.SotsbNoExperienceCell - 0x4B00] = 0; // as EncounterHost
            }

            var want = new List<string>();
            var wlog = k.GetProperty("log").EnumerateArray().ToList();
            string? line3 = null, line5 = null;
            for (int w = 0; w < wlog.Count; w++)
            {
                var e = wlog[w];
                switch (e[0].GetString())
                {
                    case "remove": want.Add($"remove {e[1].GetInt32()} {e[2].GetInt32()}"); break;
                    case "recalc": want.Add($"recalc {e[1].GetInt32()}"); break;
                    case "line": want.Add("destroyed"); w++; break;
                    case "npc": want.Add("npc " + string.Join(",", e[1].EnumerateArray().Select(v => v.GetUInt32()))); break;
                    case "text":
                    {
                        int row = e[3].GetInt32();
                        string s = e[5].GetString()!;
                        if (row == 3)
                            line3 = s.Contains("won") ? "won" : s.Contains("fled") ? "fled" : s;
                        else if (row == 5)
                            line5 = s[(s.LastIndexOf(' ') + 1)..];
                        else if (row == 10)
                            want.Add($"summary {line3 ?? "-"} {line5 ?? "x"} {(s.Contains(" no ") ? "none" : "found")}");
                        break;
                    }
                    case "loot": want.Add("loot"); break;
                }
            }
            if (!log.SequenceEqual(want))
                fails.Add($"{what}: log [{string.Join(", ", log)}] vs [{string.Join(", ", want)}]");

            var ds = k.GetProperty("ds");
            void Flag(string name, bool got)
            {
                if ((ds.GetProperty(name).GetInt32() != 0) != got)
                    fails.Add($"{what}: DS:{name} {got} vs {ds.GetProperty(name)}");
            }
            Flag("59C0", step.Flags.HostileFound);
            if (!demo)
            {
                Flag("67F5", outcome.PartyDefeated);
                Flag("59C1", step.Flags.Fled);
                Flag("A4C0", outcome.Won);
                Flag("67F8", memory.TypesText);
                if (ds.GetProperty("A4BB").GetInt32() != step.Flags.NotInPlay)
                    fails.Add($"{what}: DS:A4BB {step.Flags.NotInPlay} vs {ds.GetProperty("A4BB")}");
            }
            if (memory.GameMode != ds.GetProperty("67E7").GetInt32())
                fails.Add($"{what}: DS:67E7 {memory.GameMode} vs {ds.GetProperty("67E7")}");
            if (state.CotabLastShare != k.GetProperty("shareAfter").GetInt32())
                fails.Add($"{what}: DS:A4BC {state.CotabLastShare} vs {k.GetProperty("shareAfter")}");

            var left = memory.Party.Members.Select(c => all.IndexOf(c)).ToList();
            var wantLeft = k.GetProperty("left").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (!left.SequenceEqual(wantLeft))
            {
                fails.Add($"{what}: list [{string.Join(",", left)}] vs [{string.Join(",", wantLeft)}]");
                continue;
            }
            var afterRecs = k.GetProperty("after").EnumerateArray().ToList();
            var afterEffects = k.GetProperty("effectsAfter").EnumerateArray().ToList();
            for (int ci = 0; ci < left.Count; ci++)
            {
                var w = Convert.FromHexString(afterRecs[ci].GetString()!);
                var c = memory.Party.Members[ci];
                for (int b = 0; b < Rec; b++)
                    if (!PointerByte(b) && w[b] != c[b])
                        fails.Add($"{what} creature {left[ci]} +{b:X3}: {c[b]} vs {w[b]}");
                var we = afterEffects[ci].EnumerateArray().Select(x => x.GetString()!.ToUpperInvariant()[..10] + x.GetString()!.ToUpperInvariant()[18..]).ToList();
                var ge = c.Effects.Select(x => Convert.ToHexString(x, 0, 5) + Convert.ToHexString(x, 9, x.Length - 9)).ToList();
                if (!ge.SequenceEqual(we))
                    fails.Add($"{what} creature {left[ci]} effects [{string.Join(" ", ge)}] vs [{string.Join(" ", we)}]");
            }
            int cur = memory.Party.Current is { } x ? all.IndexOf(x) : -1;
            if (cur != k.GetProperty("current").GetInt32())
                fails.Add($"{what}: current {cur} vs {k.GetProperty("current")}");

            var wantPool = k.GetProperty("poolAfter").EnumerateArray().Select(v => v.GetUInt32()).ToList();
            if (!state.Money.SequenceEqual(wantPool))
                fails.Add($"{what}: pool {string.Join(",", state.Money)} vs {string.Join(",", wantPool)}");
            var wantT = k.GetProperty("treasureAfter").EnumerateArray().Select(t => Item(t.GetString()!)).ToList();
            var gotT = state.TreasureItems.Select(Item).ToList();
            if (!gotT.SequenceEqual(wantT))
                fails.Add($"{what}: treasure left [{gotT.Count}] vs [{wantT.Count}]");
            if (wlog.FirstOrDefault(e => e[0].GetString() == "loot") is { ValueKind: JsonValueKind.Array } loot)
            {
                var wt = loot[1].EnumerateArray().Select(t => Item(t.GetString()!)).ToList();
                if (lootTreasure is null || !lootTreasure.SequenceEqual(wt))
                    fails.Add($"{what}: loot treasure [{string.Join(" ", lootTreasure ?? [])}] vs [{string.Join(" ", wt)}]");
                var wp = loot[2].EnumerateArray().Select(v => v.GetUInt32()).ToList();
                if (lootPool is null || !lootPool.SequenceEqual(wp))
                    fails.Add($"{what}: loot pool {string.Join(",", lootPool ?? [])} vs {string.Join(",", wp)}");
            }
            foreach (var cell in k.GetProperty("cellsAfter").EnumerateObject())
            {
                ushort got = EncounterHost.ReadCell(memory, (ushort)(Convert.ToUInt16(cell.Name, 16) - 0x1100));
                if (got != cell.Value.GetInt32())
                    fails.Add($"{what}: ${cell.Name} {got} vs {cell.Value}");
            }
            foreach (var cell in k.GetProperty("globalsAfter").EnumerateObject())
            {
                ushort got = memory.Cells4900[Convert.ToUInt16(cell.Name, 16) - 0x4B00];
                if (got != cell.Value.GetInt32())
                    fails.Add($"{what}: ${cell.Name} {got} vs {cell.Value}");
            }
        }
        Assert.True(n >= 500, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }
}
