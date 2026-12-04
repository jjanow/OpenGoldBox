using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's after-combat step (unit <c>tpov_0045</c>, docs/re/cotab-after-combat.md) against the program itself: the
/// private fixture <c>cotab/after-oracle.json</c> (<c>tools/scripts/cotab_after_oracle.py</c>) runs the top
/// <c>:17a2</c> on made-up lists under emulation, with the results <c>:0556</c>, the share <c>:0037</c>, the award
/// <c>:036a</c>, the removal <c>:13c7</c>, the NPC share <c>:150e</c> and the summary <c>:0abc</c> for real and the
/// screens, the loot menu and the recalculation trapped. <see cref="AfterCombat"/> on a Curse memory, run as
/// <c>EncounterHost.AfterCombatStepCotab</c> runs it, must leave the same list, records, effects, pool, treasure,
/// cells and flags, and pick the same summary line and share.
/// </summary>
public class CotabAfterCombatProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "after-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/after-oracle.json";
        }
    }

    private const int Rec = 0x1A6;

    /// <summary>Pointer bytes the program keeps in the record (effects, item list, list link, combat record).</summary>
    private static bool PointerByte(int b) => b is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x151 or >= 0x189 and < 0x191;

    /// <summary>The summary's result line by its constant's GAME.OVR offset (unit <c>tpov_0045</c> + 0x9E2 ...).</summary>
    private static readonly Dictionary<AfterCombatSummary, int> Lines = new()
    {
        [AfterCombatSummary.PartyFled] = 0x665F, [AfterCombatSummary.Lost] = 0x6673, [AfterCombatSummary.WonDuel] = 0x668C,
        [AfterCombatSummary.PartyWon] = 0x66A3, [AfterCombatSummary.FoundTreasure] = 0x66B6,
    };

    private static string Item(byte[] b) => Convert.ToHexString(b, 0, 0x2A) + Convert.ToHexString(b, 0x2E, b.Length - 0x2E);
    private static string Item(string hex) => Item(Convert.FromHexString(hex));

    /// <summary>
    /// The original bug (docs/re/original-bugs.md): the party wins with every member animated, so the share's divisor
    /// $7F3E − DS:8B71 is 0 and the program halts with run-time error 200 (<c>cotab_after_oracle.py --divzero</c>). The
    /// engine's share is 0: no experience, the monsters still removed, the summary shows 0.
    /// </summary>
    [Fact]
    public void A_win_with_every_member_out_of_play_gives_share_0_instead_of_halting()
    {
        EclCharacter Make(CreatureStatus status, byte hostile)
        {
            var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cotab);
            c[CombatRules.Status] = (byte)status;
            c[CombatRules.InPlay] = 1;
            c[CombatRules.Hostile] = hostile;
            c.SetDWord(CombatRules.Experience, 500);
            return c;
        }
        var a = Make(CreatureStatus.Animated, 0);
        var b = Make(CreatureStatus.Animated, 0);
        var monster = Make(CreatureStatus.Dead, 1);
        monster.SetWord(CombatRules.XpBase, 300);
        monster[CombatRules.InPlay] = 0;
        var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange([a, b, monster]);
        var state = new EncounterState { CotabLastShare = 77 };
        state.NotParty.Add(monster);
        EncounterHost.WriteCell(memory, AfterCombat.PartySize, 2);
        var diag = new List<string>();
        var step = new AfterCombat(memory, state, _ => 0, diag);
        var outcome = step.Run();
        Assert.True(outcome.Won);
        Assert.Equal(2, step.Flags.NotInPlay);
        Assert.Equal(0, state.CotabLastShare);
        Assert.Equal(500u, a.DWord(CombatRules.Experience));
        Assert.Equal(500u, b.DWord(CombatRules.Experience));
        Assert.Equal([a, b], memory.Party.Members);
        Assert.Equal(1, EncounterHost.ReadCell(memory, AfterCombat.MonstersDefeated));
        Assert.Contains(diag, d => d.Contains("divides by 0"));
        var shown = step.CotabSummary(outcome);
        Assert.Equal(AfterCombatSummary.PartyWon, shown.Summary);
        Assert.Equal(0, shown.ExperienceShare);
    }

    /// <summary>
    /// Curse's loot menu <c>tpov_0045:10c3</c>: Detect is on the line when the current character has 5, 11 or 0x4D in
    /// one of its 84 memorised slots and is in play (+0x196 ≠ 0); PoR's walk (21 slots, 5 or 11) is unchanged.
    /// </summary>
    [Fact]
    public void Curse_loot_detect_reads_84_slots_three_ids_and_the_in_play_byte()
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cotab);
        c[CombatRules.InPlay] = 1;
        c[new CreatureRef(CreatureField.SpellsMemorised, 70)] = LootRules.CotabThirdDetect;
        Assert.Equal(0x4D, LootRules.DetectSpell(c, items: true));
        Assert.Equal(0, LootRules.DetectSpell(c, items: false));
        c[new CreatureRef(CreatureField.SpellsMemorised, 3)] = LootRules.MageDetect;
        Assert.Equal(LootRules.MageDetect, LootRules.DetectSpell(c, items: true)); // the first one found
        c[CombatRules.InPlay] = 0;
        Assert.Equal(0, LootRules.DetectSpell(c, items: true));
        var por = new EclCharacter(new byte[EclCharacter.RecordSize]);
        por[new CreatureRef(CreatureField.SpellsMemorised, 2)] = LootRules.CotabThirdDetect;
        Assert.Equal(0, LootRules.DetectSpell(por, items: true));
    }

    [OracleFact]
    public void After_combat_matches_tpov_0045_17a2()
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
                var c = new EclCharacter(Convert.FromHexString(recs[j].GetString()!), Rec, CreatureLayout.Cotab);
                foreach (var it in items[j].EnumerateArray())
                    c.Items.Add(Convert.FromHexString(it.GetString()!));
                foreach (var ef in effects[j].EnumerateArray())
                    c.Effects.Add(Convert.FromHexString(ef.GetString()!));
                all.Add(c);
            }
            var memory = new EclMemory(profile: EclProfiles.Cotab13)
            {
                Party = new EclParty { CurrentIndex = k.GetProperty("currentBefore").GetInt32() },
                TypesText = k.GetProperty("dsBefore").GetProperty("4FE2").GetInt32() != 0,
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
            int p = 0;
            foreach (var v in k.GetProperty("pool").EnumerateArray())
                state.Money[p++] = v.GetUInt32();
            foreach (var t in k.GetProperty("treasure").EnumerateArray())
                state.TreasureItems.Add(Convert.FromHexString(t.GetString()!));
            int thrown = k.GetProperty("thrown").GetInt32();
            state.LastThrownItem = thrown >= 0 ? state.TreasureItems[thrown] : null;

            // As EncounterHost.AfterCombatStepCotab, with the screens as log entries the oracle's traps write.
            var log = new List<string>();
            var diag = new List<string>();
            var step = new AfterCombat(memory, state, _ => 0, diag)
            {
                Demo = demo,
                RemoveEffect = (c, id) =>
                {
                    int e = c.Effects.FindIndex(x => x[0] == id);
                    if (e < 0)
                        return;
                    if (c.Effects[e][4] != 0)
                        log.Add($"handler {id} {all.IndexOf(c)}");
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
                    var npcs = FightRules.NpcTreasureShare(memory.Party.Members, state.Money);
                    if (npcs.Count > 0) // :150e's line by +0x119: his (0) or her
                        log.Add("npc " + string.Join(" ", npcs.Select(c => c[CreatureField.Gender] == 0 ? "m" : "f")));
                    var shown = step.CotabSummary(outcome);
                    log.Add($"summary {Lines[shown.Summary!.Value]:X} {shown.ExperienceShare}");
                    lootTreasure = state.TreasureItems.Select(Item).ToList();
                    lootPool = (uint[])state.Money.Clone();
                    log.Add("loot");
                }
                else
                    log.Add("destroyed");
                step.Finish(outcome);
            }

            var want = new List<string>();
            var wlog = k.GetProperty("log").EnumerateArray().ToList();
            for (int w = 0; w < wlog.Count; w++)
            {
                var e = wlog[w];
                switch (e[0].GetString())
                {
                    case "handler": want.Add($"handler {e[1].GetInt32()} {e[2].GetInt32()}"); break;
                    case "recalc": want.Add($"recalc {e[1].GetInt32()}"); break;
                    case "line" when w + 1 < wlog.Count && wlog[w + 1][0].GetString() == "line2": want.Add("destroyed"); w++; break;
                    case "line":
                    {
                        var sexes = new List<string>();
                        while (w < wlog.Count && wlog[w][0].GetString() == "line")
                        {
                            sexes.Add(wlog[w][2].GetString()!);
                            w++;
                        }
                        want.Add("npc " + string.Join(" ", sexes));
                        w--;
                        break;
                    }
                    case "text" when e[1].GetInt32() > 0 && w + 1 < wlog.Count && wlog[w + 1][0].GetString() == "shown":
                        want.Add($"summary {e[1].GetInt32():X} {wlog[w + 1][1].GetInt64()}");
                        break;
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
            Flag("4804", step.Flags.HostileFound);
            if (!demo)
            {
                Flag("4FE0", outcome.PartyDefeated);
                Flag("4805", step.Flags.Fled);
                Flag("8B76", outcome.Won);
                Flag("4FE2", memory.TypesText);
                if (ds.GetProperty("8B71").GetInt32() != step.Flags.NotInPlay)
                    fails.Add($"{what}: DS:8B71 {step.Flags.NotInPlay} vs {ds.GetProperty("8B71")}");
            }
            if (memory.GameMode != ds.GetProperty("4FD3").GetInt32())
                fails.Add($"{what}: DS:4FD3 {memory.GameMode} vs {ds.GetProperty("4FD3")}");
            if (state.CotabLastShare != k.GetProperty("shareAfter").GetInt32())
                fails.Add($"{what}: DS:8B72 {state.CotabLastShare} vs {k.GetProperty("shareAfter")}");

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
        }
        Assert.True(n >= 500, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }
}
