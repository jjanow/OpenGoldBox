using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>The attack <c>tpov_0089:1954</c> and the sweep <c>:0eaf</c> against the program
/// (<c>tools/scripts/dkk_attack_oracle.py</c>, private fixture <c>dkk/program-v1.10/attack.json</c>).</summary>
public sealed partial class DkkFight2ProgramTests
{
    private static string? AttackFixture => Fixture is null ? null : Path.Combine(Path.GetDirectoryName(Fixture)!, "attack.json");

    public sealed class AttackFactAttribute : FactAttribute
    {
        public AttackFactAttribute() => Skip = File.Exists(AttackFixture) ? new OracleTheoryAttribute().Skip : "needs the private fixture dkk/program-v1.10/attack.json";
    }

    private static void EachAttack(string kind, Action<JsonElement, Action<string, object, object>> one)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(AttackFixture!));
        var fails = new List<(int Case, string Text)>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray().Where(e => e.GetProperty("kind").GetString() == kind))
        {
            int id = ++n;
            one(c, (what, got, want) =>
            {
                if (!Equals(got, want))
                    fails.Add((id, $"case {id} {what}:\n     {got}\n  vs {want}"));
            });
        }
        Assert.True(fails.Count == 0, $"{fails.Select(x => x.Case).Distinct().Count()} of {n} {kind} cases differ:\n" + string.Join("\n",
            fails.Take(int.TryParse(Environment.GetEnvironmentVariable("FAILS"), out int most) ? most : 14).Select(x => x.Text)));
        Assert.True(n >= 1000, $"{n} {kind} cases");
    }

    private static void CompareItems(Scene s, Action<string, object, object> check)
    {
        static string Hex(IEnumerable<byte[]> items) => string.Join(' ', items.Select(b =>
        {
            var x = (byte[])b.Clone();
            Array.Clear(x, 0x2A, 4); // the link
            return Convert.ToHexString(x).ToLowerInvariant();
        }));
        for (int i = 0; i < s.All.Count; i++)
        {
            check($"items {i}", Hex(s.All[i].Items), string.Join(' ', s.Case.GetProperty("itemsAfter")[i].EnumerateArray().Select(x => x.GetString())));
            if (s.Case.GetProperty("castersAfter")[i] is { ValueKind: JsonValueKind.String } after)
                check($"caster {i}", Convert.ToHexString(s.All[i].Record.AsSpan(DkkRecord.CharacterSize)),
                    Convert.ToHexString(Sparse(after, DkkRecord.Size - DkkRecord.CharacterSize)));
        }
        if (s.Case.TryGetProperty("floor", out var floor))
            check("on the ground", Hex(s.Fight.Encounter.TreasureItems), string.Join(' ', floor.EnumerateArray().Select(x => x.GetString())));
    }

    /// <summary>The attack whole: turning, missile, rolls, range, backstab, damage, the wound, the lost spell, the spent
    /// weapon, the body on the map (<c>tpov_0102:0fbd</c>).</summary>
    [AttackFact]
    public void The_attack_matches_tpov_0089_1954()
    {
        int hit = 0, down = 0, flown = 0, spells = 0, ground = 0;
        EachAttack("strike", (c, check) =>
        {
            var s = Build(c);
            s.Fight.MakeAttackSeam = null;
            s.Fight.AttackAmmoSeam = null;
            var def = s.All[Int(c, "other")];
            int ammo = Int(c, "ammo");
            var item = ammo < 0 ? null : s.Me.Items[ammo];
            // the free attacks (from behind) make no direction note
            var got = Int(c, "behind") != 0 ? s.Fight.MakeAttack(s.Me, def, true, item) : s.Fight.Attack(s.Me, def, false, item);
            check("done", got.ActionsDone ? 1 : 0, Int(c, "done"));
            check("attacks", $"{s.Fight.State.AttacksMade[1]} {s.Fight.State.AttacksMade[2]}", Entry(c.GetProperty("made")));
            check("hits", $"{s.Fight.State.HitsMade[1]} {s.Fight.State.HitsMade[2]}", Entry(c.GetProperty("hits")));
            check("sizes", string.Join(' ', Enumerable.Range(1, s.All.Count).Select(i => s.Map.SlotSize(i))), Entry(c.GetProperty("sizes")));
            check("bodies", string.Join("; ", s.Map.Bodies.Select(b => $"{s.All.IndexOf(b.Creature)} {b.X} {b.Y} {b.Terrain}")),
                string.Join("; ", c.GetProperty("bodiesAfter").EnumerateArray().Select(Entry)));
            CompareItems(s, check);
            Compare(s, check, e => !Is(e, "text", "drop", "panel"));
            hit += Ints(c, "hits").Sum() > 0 ? 1 : 0;
            down += s.Want.Any(l => l.StartsWith("drop")) ? 1 : 0;
            flown += s.Want.Any(l => l.StartsWith("fly")) ? 1 : 0;
            ground += c.GetProperty("floor").GetArrayLength() > 0 ? 1 : 0;
            spells += Enumerable.Range(0, s.All.Count).Any(i => Entry(c.GetProperty("casters")[i]) != Entry(c.GetProperty("castersAfter")[i])) ? 1 : 0;
        });
        Assert.True(hit > 200 && down > 100 && flown > 200 && ground > 5 && spells > 20, $"{hit} hit, {down} down, {flown} flown, {ground} on the ground, {spells} spells lost");
    }

    [AttackFact]
    public void The_sweep_matches_tpov_0089_0eaf()
    {
        int swept = 0;
        EachAttack("sweep", (c, check) =>
        {
            var s = Build(c);
            bool got = SweepAttack.Try(s.Fight, s.Me, s.All[Int(c, "other")]);
            check("swept", got ? 1 : 0, Int(c, "ax"));
            CompareItems(s, check);
            Compare(s, check, e => !Is(e, "text", "drop", "panel"));
            swept += got ? 1 : 0;
        });
        Assert.True(swept > 80, $"{swept} swept");
    }

    /// <summary>The kender's yell <c>tpov_00c5:0000</c>: who saves (type 4, no bonus) and who gets effect 0x5B.</summary>
    [AttackFact]
    public void The_yell_matches_tpov_00c5_0000()
    {
        int adds = 0;
        EachAttack("yell", (c, check) =>
        {
            var s = Build(c);
            var saves = Ints(c, "saves");
            var got = new List<string>();
            foreach (var x in Fight.CokYellTargets(s.All, s.Me, x =>
                     {
                         got.Add($"save {s.All.IndexOf(x)} 4 0");
                         return saves[s.All.IndexOf(x)] != 0;
                     }))
                got.Add($"add {s.All.IndexOf(x)} {Fight.CokYellEffect} 0 255 0 0 0"); // Fight.CokYell's arguments
            check("yell", string.Join("; ", got), string.Join("; ", s.Want));
            check("yeller", 0, Int(c, "yellerAfter"));
            adds += got.Count(x => x.StartsWith("add"));
        });
        Assert.True(adds > 200, $"{adds} taunted");
    }

    /// <summary>The missile <c>tpov_0089:28a0</c>: pictures, sounds and hold for each item type in each direction.</summary>
    [AttackFact]
    public void The_missile_matches_tpov_0089_28a0()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(AttackFixture!));
        GoldBox.Core.Sound.SoundCue[] sounds = [GoldBox.Core.Sound.SoundCue.MissileIn, GoldBox.Core.Sound.SoundCue.Miss, GoldBox.Core.Sound.SoundCue.MissileOut]; // DS:4318, 4312, 430C (docs/re/sound.md)
        const int firstCell = 0x0D; // the icon cell of COMSPR block 0
        int n = 0;
        foreach (var m in doc.RootElement.GetProperty("missiles").EnumerateArray())
        {
            byte type = (byte)m[0].GetInt32();
            var want = m[2].EnumerateArray().Select(Entry).ToList();
            var got = FlightAnimation.MissileCok(1, 1, 5, 5, type, m[1].GetInt32(), dkk: true);
            var calls = new List<string> { "sound 0" }; // every missile as it leaves (Fight.MissileFlightCotab)
            if (got.Frames.Count == 4)
            {
                Assert.Equal(FlightAnimation.Burst(got.Frames[0].Block), got.Frames);
                calls.Add($"group {got.Frames[0].Block + firstCell}");
            }
            else
                calls.AddRange(got.Frames.Select((x, k) => $"frame {x.Block + firstCell} {(x.Second ? 1 : 0)} {k} {(x.Mirror ? 1 : 0)}"));
            calls.Add($"sound {Array.IndexOf(sounds, Fight.CokMissileCue(type, dkk: true))}");
            calls.Add($"hold {got.DelayMs} {got.Frames.Count}");
            Assert.True(want.SequenceEqual(calls), $"type {type:X} way {m[1]}: {string.Join("; ", calls)}\n vs {string.Join("; ", want)}");
            n++;
        }
        Assert.Equal(1024, n);
    }
}
