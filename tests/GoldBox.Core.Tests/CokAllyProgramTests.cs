using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's attack-ally check <c>tpov_0088:2f12</c> (<see cref="FightMenu.CanAttack"/>, Curse's port with CoK's one
/// new test, <see cref="FightMenu.CokAllyKept"/>) against the program itself: the private fixture
/// <c>cok/program-v1.2/ally.json</c> (tools/scripts/cok_ally_oracle.py, 600 cases on 2..7 random CoK records). The
/// question answers from the case; checked: the answer, whether the question was asked, every record byte, the combat
/// records (+0x0A, the last defender, as <see cref="CombatRecord.Other"/>), the attacked-allies word (area +0x666).
/// </summary>
public class CokAllyProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "ally.json");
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
                Skip = "needs the private fixture cok/program-v1.2/ally.json";
        }
    }

    private sealed class NoGeometry : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        public int Distance(EclCharacter a, EclCharacter b) => 1;
    }

    private sealed class Chooser(int answer) : IFightMenuChooser
    {
        public int Asked;
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public AimKey ChooseAim(FightMenu menu, AimView view) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
        {
            Asked++;
            return answer == 'Y';
        }
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
        public void Notice(FightNotice notice, EclCharacter? who) { }
    }

    [OracleFact]
    public void Attack_ally_check_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var bad = new List<string>();
        int n = 0, asked = 0, kept = 0;
        var marker = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var recs = c.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToList();
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(recs);
            EncounterHost.WriteCell(memory, EncounterHost.AttackedAllies, (ushort)c.GetProperty("cell").GetInt32());
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 256]), _ => 0,
                new EndActionsController(), new NoGeometry())
            { Program = FightProgram.Cotab, Cok = true };
            var combat = c.GetProperty("combat").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            for (int i = 0; i < recs.Count; i++)
            {
                combat[i].CopyTo(fight.Record(recs[i]).Bytes, 0);
                fight.Record(recs[i]).Other = marker;
            }
            var chooser = new Chooser(c.GetProperty("answer").GetInt32());
            bool got = new FightMenu(fight, recs[0], chooser).CanAttack(recs[c.GetProperty("defender").GetInt32()]);

            var fails = new List<string>();
            if ((got ? 1 : 0) != c.GetProperty("al").GetInt32())
                fails.Add($"answer {got}");
            bool wantAsked = c.GetProperty("log").GetArrayLength() > 0;
            if ((chooser.Asked > 0) != wantAsked)
                fails.Add($"asked {chooser.Asked}");
            asked += wantAsked ? 1 : 0;
            if (EncounterHost.ReadCell(memory, EncounterHost.AttackedAllies) != c.GetProperty("cellAfter").GetInt32())
                fails.Add($"cell {EncounterHost.ReadCell(memory, EncounterHost.AttackedAllies)} want {c.GetProperty("cellAfter").GetInt32()}");
            var after = c.GetProperty("recsAfter").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            var combatAfter = c.GetProperty("combatAfter").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            for (int i = 0; i < recs.Count; i++)
            {
                for (int k = 0; k < 0x199; k++)
                    if (k is < 0x17F or > 0x186 && recs[i].Record[k] != after[i][k])
                        fails.Add($"record {i} +0x{k:X}: {recs[i].Record[k]:X2} want {after[i][k]:X2}");
                var bytes = fight.Record(recs[i]).Bytes;
                for (int k = 0; k < 0x16; k++)
                    if (k is < 0x0A or > 0x0D && bytes[k] != combatAfter[i][k])
                        fails.Add($"combat {i} +0x{k:X}");
                bool cleared = combatAfter[i].AsSpan(0x0A, 4).IndexOfAnyExcept((byte)0) < 0
                    && combat[i].AsSpan(0x0A, 4).IndexOfAnyExcept((byte)0) >= 0;
                if (cleared != (fight.Record(recs[i]).Other is null))
                    fails.Add($"combat {i} +0x0A cleared {!cleared}");
                if (wantAsked && got && combat[i][0] >= 0 && recs[i].Record[0xE7] == FightMenu.CokAllyKept && recs[i].Record[0x188] == 0)
                    kept++;
            }
            if (fails.Count > 0)
                bad.Add($"case {n}: {string.Join("; ", fails)}");
        }
        Assert.True(n >= 600 && asked > 100 && kept > 10, $"cases too narrow: {n} {asked} {kept}");
        Assert.True(bad.Count == 0, $"{bad.Count} of {n} differ:\n{string.Join("\n", bad.Take(12))}");
    }
}
