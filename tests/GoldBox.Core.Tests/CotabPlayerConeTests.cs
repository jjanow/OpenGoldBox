using System.Text.Json;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The cone's range word on the whole cast (docs/re/cotab-spells.md section 15 step 3): the oracle kind "playercone" of
/// <c>cotab/playercone-oracle.json</c> (<c>tools/scripts/cotab_spell_oracle.py --only playercone</c>) casts Fear (84),
/// Cone of Cold (92) and item power 98 through <c>tpov_00c2:12e1</c> with the fight's pick <c>tpov_008d:2231</c> and its
/// aim run for real (the player's Aim with scripted keys, or the computer's), the cast's flight too, and logs the word
/// the cone's sight walk reads. Core's model of that word (<see cref="FightSpells.CotabConeResidue"/>: the flight's
/// dead frame) gives the program's word, and the cone with it lists the program's targets.
/// </summary>
public partial class CotabSpellProgramTests
{
    private static readonly string? PlayerConeFile =
        CotabData.Fixtures is { } d ? Path.Combine(d, "playercone-oracle.json") : null;

    public sealed class PlayerConeFactAttribute : FactAttribute
    {
        public PlayerConeFactAttribute()
        {
            if (PlayerConeFile is null || !File.Exists(PlayerConeFile))
                Skip = "needs the private fixture cotab/playercone-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<(List<JsonElement> Cases, byte[] SideTables)> PlayerConeData = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(PlayerConeFile!));
        return (doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList(),
            Convert.FromHexString(doc.RootElement.GetProperty("sideTables").GetString()!));
    });

    private static List<JsonElement> PlayerCones => PlayerConeData.Value.Cases;

    [PlayerConeFact]
    public void Cone_range_word_on_the_whole_cast_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, own = 0, limited = 0, differ = 0, unsetDir = 0, unsetFixDiffers = 0;
        var perSpell = new SortedDictionary<int, int>();
        foreach (var k in PlayerCones)
        {
            var res = k.GetProperty("result");
            var log = res.GetProperty("log").EnumerateArray().ToList();
            if (log.FirstOrDefault(e => e[0].GetString() == "coneRange") is not { ValueKind: JsonValueKind.Array } word)
                continue; // the aim given up: no cone
            var coneAim = log.First(e => e[0].GetString() == "coneAim");
            (int X, int Y) aim = (coneAim[1].GetInt32(), coneAim[2].GetInt32());
            var places = k.GetProperty("places");
            if (aim == (places[0][0].GetInt32(), places[0][1].GetInt32()))
            {
                own++; // aimed at the caster's own square: the empty path's stack byte (section 15 step 2; rule (b) stack residue), not compared
                continue;
            }
            var r = Build(k, all => ConeMap(k, places, all));
            int sp = r.Spell;
            perSpell[sp] = perSpell.GetValueOrDefault(sp) + 1;
            r.Spells.CotabAsProgram = true;
            r.Spells.CotabConeSideData = PlayerConeData.Value.SideTables;
            Assert.True(r.Spells.Pick(r.Fight, r.Current, sp, [], aim));
            string what = $"case {n} spell {sp} ai {k.GetProperty("ai").GetInt32()} aim {aim}";
            ushort want = (ushort)word[1].GetInt32();
            if (r.Spells.CotabConeResidueAfterFlight(sp) != want)
                fails.Add($"{what}: range word {r.Spells.CotabConeResidueAfterFlight(sp)} vs {want}");
            if ((ushort)(want * 2 + 1) < 0x100)
                limited++;
            // the side direction's byte (the cone's BP − 0x76) as the flight left it, read with no creature on the
            // middle line (section 15 step 5)
            int wantDir = log.First(e => e[0].GetString() == "coneDir")[1].GetInt32();
            if (sp != 98 && r.Spells.CotabConeSideResidueAfterFlight(sp) != wantDir)
                fails.Add($"{what}: side direction byte {r.Spells.CotabConeSideResidueAfterFlight(sp)} vs {wantDir}");
            r.Effects.Cells.Spell = (byte)sp;
            r.Spells.RoutineAfterFlight(sp, r.Current);
            n++;
            string got = string.Join(" ", r.Spells.Targets.Select(t => r.All.IndexOf(t))),
                wantT = string.Join(" ", res.GetProperty("tlist").EnumerateArray().Select(x => x.GetInt32()));
            Assert.DoesNotContain(r.Spells.Diagnostics, d => d.Contains("direction is a stack byte"));
            if (got != wantT)
                fails.Add($"{what}: targets {got} vs {wantT}");
            // the fix: no range limit (the same cast with the word ignored)
            var f = Build(k, all => ConeMap(k, places, all));
            Assert.True(f.Spells.Pick(f.Fight, f.Current, sp, [], aim));
            f.Effects.Cells.Spell = (byte)sp;
            f.Spells.Routine(sp, f.Current);
            if (string.Join(" ", f.Spells.Targets.Select(t => f.All.IndexOf(t))) != got)
                differ++;
            // the same cast as the program runs it but for the side direction (the fix: the middle line's last step)
            var u = Build(k, all => ConeMap(k, places, all));
            u.Spells.CotabAsProgram = true;
            Assert.True(u.Spells.Pick(u.Fight, u.Current, sp, [], aim));
            u.Effects.Cells.Spell = (byte)sp;
            u.Spells.RoutineAfterFlight(sp, u.Current);
            if (u.Spells.Diagnostics.Any(d => d.Contains("direction is a stack byte")))
            {
                unsetDir++;
                if (string.Join(" ", u.Spells.Targets.Select(t => u.All.IndexOf(t))) != got)
                    unsetFixDiffers++;
            }
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}\n" + string.Join("\n", fails.Take(40)));
        Assert.All(new[] { 84, 92, 98 }, s => Assert.True(perSpell.GetValueOrDefault(s) >= 8, $"spell {s}: {perSpell.GetValueOrDefault(s)} cases"));
        Assert.True(limited > 0 && differ > 0, $"limited {limited}, differ with the fix {differ}");
        Assert.True(n >= 80, $"{n} cases ({own} aimed at the caster's square)");
        // The side lines' direction with no creature on the middle line (section 15 step 5): the program's stale byte is
        // modelled and every such case compared above; the fix (the middle line's last step) changes some of them.
        Assert.True(unsetDir >= 20 && unsetFixDiffers > 0, $"side direction unset in {unsetDir} cases, the fix differs in {unsetFixDiffers}");
    }

    private static readonly string? SelfConeFile =
        CotabData.Fixtures is { } d ? Path.Combine(d, "selfcone-oracle.json") : null;

    /// <summary>
    /// A cone aimed at the caster's own square (docs/re/cotab-spells.md section 15 step 2; oracle kind "selfcone", Aim >
    /// Manual with the cursor on the caster): the path is empty, so the program walks the aim on with the bytes of
    /// its unset path, which the cast's zero-step flight left as 8 (no step): the aim stays, the middle line is
    /// empty, and the side lines go from the caster to the side points of the stale direction byte.
    /// </summary>
    [Fact]
    public void Cone_aimed_at_the_casters_own_square_matches_the_program()
    {
        if (SelfConeFile is null || !File.Exists(SelfConeFile) || CotabData.Dir is null)
            return; // needs the private fixture cotab/selfcone-oracle.json and GOLDBOX_COTAB_DIR
        using var doc = JsonDocument.Parse(File.ReadAllText(SelfConeFile));
        byte[] sides = Convert.FromHexString(doc.RootElement.GetProperty("sideTables").GetString()!);
        byte[] dirs = Convert.FromHexString(doc.RootElement.GetProperty("dirTables").GetString()!);
        var fails = new List<string>();
        int n = 0, withTargets = 0, fixDiffers = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var res = k.GetProperty("result");
            var log = res.GetProperty("log").EnumerateArray().ToList();
            var word = log.First(e => e[0].GetString() == "coneRange");
            var coneAim = log.First(e => e[0].GetString() == "coneAim");
            (int X, int Y) aim = (coneAim[1].GetInt32(), coneAim[2].GetInt32());
            var places = k.GetProperty("places");
            Assert.Equal((places[0][0].GetInt32(), places[0][1].GetInt32()), aim);
            var r = Build(k, all => ConeMap(k, places, all));
            int sp = r.Spell;
            r.Spells.CotabAsProgram = true;
            r.Spells.CotabConeSideData = sides;
            r.Spells.CotabConeDirData = dirs;
            Assert.True(r.Spells.Pick(r.Fight, r.Current, sp, [], aim));
            string what = $"case {n} spell {sp} aim {aim}";
            if (r.Spells.CotabConeResidueAfterFlight(sp) != (ushort)word[1].GetInt32())
                fails.Add($"{what}: range word {r.Spells.CotabConeResidueAfterFlight(sp)} vs {word[1].GetInt32()}");
            int wantDir = log.First(e => e[0].GetString() == "coneDir")[1].GetInt32();
            if (sp != 98 && r.Spells.CotabConeSideResidueAfterFlight(sp) != wantDir)
                fails.Add($"{what}: side direction byte {r.Spells.CotabConeSideResidueAfterFlight(sp)} vs {wantDir}");
            r.Effects.Cells.Spell = (byte)sp;
            r.Spells.RoutineAfterFlight(sp, r.Current);
            n++;
            string got = string.Join(" ", r.Spells.Targets.Select(t => r.All.IndexOf(t))),
                wantT = string.Join(" ", res.GetProperty("tlist").EnumerateArray().Select(x => x.GetInt32()));
            if (got != wantT)
                fails.Add($"{what}: targets {got} vs {wantT}");
            if (wantT.Length > 0)
                withTargets++;
            // the fix: the same cast as the game plays it
            var f = Build(k, all => ConeMap(k, places, all));
            Assert.True(f.Spells.Pick(f.Fight, f.Current, sp, [], aim));
            f.Effects.Cells.Spell = (byte)sp;
            f.Spells.Routine(sp, f.Current);
            if (string.Join(" ", f.Spells.Targets.Select(t => f.All.IndexOf(t))) != wantT)
                fixDiffers++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 30 && withTargets > 0, $"{n} cases, {withTargets} with targets, the fix differs in {fixDiffers}");
        _selfConeFixDiffers = fixDiffers;
    }

    private static int _selfConeFixDiffers;
}
