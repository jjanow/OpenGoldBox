using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The after-combat step 0x6AA5 against the program itself (combat-format.md): the results 0x5A47 with the share 0x557E and
/// the award 0x58D3, the removal 0x672A, the NPC share 0x6866 and the cells the step clears, as
/// <c>EncounterHost.AfterCombatStep</c> runs them (<see cref="AfterCombat"/>, <see cref="FightRules.NpcTreasureShare"/>).
/// Fixture: <c>tools/scripts/por_after_oracle.py</c>, private <c>program-v1.3/after_combat.json</c>.
/// </summary>
public class AfterCombatProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "after_combat.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/after_combat.json";
        }
    }

    private static bool PointerByte(int b) => b is >= 0x7F and < 0x83 or >= 0xC8 and < 0x10C;

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!));
        foreach (var it in c.GetProperty("items").EnumerateArray())
            x.Items.Add(Convert.FromHexString(it.GetString()!));
        return x;
    }

    [OracleFact]
    public void After_combat_matches_0x6AA5()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("after").EnumerateArray())
        {
            string what = $"case {n++}";
            var list = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            var all = list.ToList();
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = k.GetProperty("currentBefore").GetInt32() } };
            memory.Party.Members.AddRange(list);
            var state = new EncounterState { Duel = k.GetProperty("duel").GetInt32() != 0 };
            int i = 0;
            foreach (var np in k.GetProperty("notParty").EnumerateArray())
                if (np.GetInt32() == 1)
                    state.NotParty.Add(all[i++]);
                else
                    i++;
            foreach (var cell in k.GetProperty("cells").EnumerateObject())
                memory.Write(Convert.ToUInt16(cell.Name, 16), (ushort)cell.Value.GetInt32());
            int p = 0;
            foreach (var v in k.GetProperty("pool").EnumerateArray())
                state.Money[p++] = v.GetUInt32();
            foreach (var t in k.GetProperty("treasure").EnumerateArray())
                state.TreasureItems.Add(Convert.FromHexString(t.GetString()!));
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var diag = new List<string>();
            var step = new AfterCombat(memory, state, rng.Next, diag);
            var outcome = step.Run();
            var log = new List<string>();
            if (!outcome.PartyDefeated || state.Duel)
            {
                FightRules.NpcTreasureShare(memory.Party.Members, state.Money);
                log.Add("summary");
                log.Add("loot");
            }
            // The treasure list as the loot step sees it (Finish frees it after the loot).
            var treasure = state.TreasureItems.Select(t => Convert.ToHexString(t, 0x2E, t.Length - 0x2E)).ToList();
            step.Finish(outcome);

            var want = k.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()!).Where(s => s != "npcMessage").ToList();
            if (!log.SequenceEqual(want))
                fails.Add($"{what}: steps [{string.Join(",", log)}] vs [{string.Join(",", want)}]");
            var ds = k.GetProperty("ds");
            if ((outcome.PartyDefeated ? 1 : 0) != ds.GetProperty("49FF").GetInt32())
                fails.Add($"{what}: DS:49FF {outcome.PartyDefeated} vs {ds.GetProperty("49FF")}");
            if (outcome.Won != (ds.GetProperty("84DA").GetInt32() != 0))
                fails.Add($"{what}: won {outcome.Won} vs {ds.GetProperty("84DA")}");
            if (outcome.Won && (uint)outcome.ExperienceShare != ds.GetProperty("84D6").GetUInt32())
                fails.Add($"{what}: share {outcome.ExperienceShare} vs {ds.GetProperty("84D6")}");
            var left = memory.Party.Members.Select(c => all.IndexOf(c)).ToList();
            var wantLeft = k.GetProperty("left").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (!left.SequenceEqual(wantLeft))
            {
                fails.Add($"{what}: list [{string.Join(",", left)}] vs [{string.Join(",", wantLeft)}]");
                continue;
            }
            int ci = 0;
            foreach (var a in k.GetProperty("after").EnumerateArray())
            {
                var w = Convert.FromHexString(a.GetString()!);
                var c = memory.Party.Members[ci];
                for (int b = 0; b < EclCharacter.RecordSize; b++)
                    if (!PointerByte(b) && w[b] != c[b])
                        fails.Add($"{what} creature {left[ci]} +{b:X2}: {c[b]} vs {w[b]}");
                ci++;
            }
            int cur = memory.Party.Current is { } x ? all.IndexOf(x) : -1;
            if (cur != k.GetProperty("current").GetInt32())
                fails.Add($"{what}: current {cur} vs {k.GetProperty("current")}");
            var wantPool = k.GetProperty("poolAfter").EnumerateArray().Select(v => v.GetUInt32()).ToList();
            if (!state.Money.SequenceEqual(wantPool))
                fails.Add($"{what}: pool {string.Join(",", state.Money)} vs {string.Join(",", wantPool)}");
            // The treasure list the loot menu sees (the program frees it after the loot, 0x6AEA); with a destroyed party
            // the list as it is left.
            var wantT = k.GetProperty("treasureAfter").EnumerateArray().Select(t => t.GetString()!.ToUpperInvariant()[(0x2E * 2)..]).ToList();
            if (k.GetProperty("log").EnumerateArray().FirstOrDefault(e => e[0].GetString() == "loot") is { ValueKind: JsonValueKind.Array } lootStep)
                wantT = lootStep[1].EnumerateArray().Select(t => t.GetString()!.ToUpperInvariant()[(0x2E * 2)..]).ToList();
            if (!treasure.SequenceEqual(wantT))
                fails.Add($"{what}: treasure [{string.Join(" ", treasure)}] vs [{string.Join(" ", wantT)}]");
            foreach (var cell in k.GetProperty("cellsAfter").EnumerateObject())
            {
                ushort a = Convert.ToUInt16(cell.Name, 16);
                if (memory.Read(a) != cell.Value.GetInt32())
                    fails.Add($"{what}: ${cell.Name} {memory.Read(a)} vs {cell.Value}");
            }
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: RandSeed {TurboPascalRandom.StepsBetween(k.GetProperty("seed").GetUInt32(), k.GetProperty("seedAfter").GetUInt32())} draws in the program, {rng.Draws} here");
        }
        Assert.True(n >= 200, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }

    /// <summary>
    /// The original bug (docs/re/original-bugs.md, as in Curse): the party wins with every member animated, so the
    /// share's divisor $6E3E − DS:84D5 is 0 and the long division in 0x557E halts with run-time error 200. The engine's
    /// share is 0: no experience, the step goes on.
    /// </summary>
    [Fact]
    public void A_win_with_every_member_out_of_play_gives_share_0_instead_of_halting()
    {
        EclCharacter Make(CreatureStatus status, byte hostile)
        {
            var c = new EclCharacter(new byte[0x11D]);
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
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange([a, b, monster]);
        var state = new EncounterState();
        state.NotParty.Add(monster);
        EncounterHost.WriteCell(memory, AfterCombat.PartySize, 2);
        var diag = new List<string>();
        var outcome = new AfterCombat(memory, state, _ => 0, diag).Run();
        Assert.True(outcome.Won);
        Assert.Equal(0, outcome.ExperienceShare);
        Assert.Equal(500u, a.DWord(CombatRules.Experience));
        Assert.Equal(500u, b.DWord(CombatRules.Experience));
        Assert.Contains(diag, d => d.Contains("divides by 0"));
    }
}
