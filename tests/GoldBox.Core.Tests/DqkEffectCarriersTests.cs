using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>Which effects the shipped monsters, items and spells of The Dark Queen of Krynn carry (docs/re/dqk-effects.md section 6).</summary>
public sealed class DqkEffectCarriersTests(ITestOutputHelper output)
{
    [DqkFact]
    public void The_shipped_files_carry_these_effects()
    {
        var files = DqkData.Open();
        var monsters = new SortedDictionary<int, List<int>>();
        var items = new SortedDictionary<int, List<int>>();
        var worn = new SortedDictionary<int, List<int>>();
        var spells = new SortedDictionary<int, List<int>>();
        static void Put(SortedDictionary<int, List<int>> d, int effect, int who)
        {
            if (!d.TryGetValue(effect, out var l))
                d[effect] = l = [];
            if (!l.Contains(who))
                l.Add(who);
        }

        foreach (int id in files.MonsterIds)
        {
            var m = files.Monster(id);
            if (m is null)
                continue;
            foreach (var e in m.Effects)
                Put(monsters, e[0], id);
            foreach (var i in m.Items)
                if (i[0x3D] != 0 && (i[0x3E] & 0x80) != 0)
                    Put(worn, i[0x3D], id);
        }
        for (int id = 1; id <= DqkFiles.ItemTemplates; id++)
            if (files.ItemTemplate(id) is { } t)
                if (t[15] != 0 && (t[16] & 0x80) != 0) // the engine's + 0x3D and + 0x3E: an effect while it is readied
                    Put(items, t[15], id);
        var ds = DqkProgram.Open(files)!.Ds;
        for (int s = 1; s <= 140; s++)
            Put(spells, ds[0x27E9 + 22 * s + 0x0E], s);
        output.WriteLine($"{files.MonsterIds.Count} monsters");
        foreach (var (name, d) in new[] { ("M", monsters), ("I", items), ("W", worn), ("S", spells) })
            foreach (var (e, l) in d)
                output.WriteLine($"{name} {e}: {l.Count}: {string.Join(" ", l)}");
        spells.Remove(0);
        Assert.Equal((98, 103, 19, 55), (files.MonsterIds.Count, monsters.Count, items.Count, spells.Count));
        Assert.Equal([213], items[214]);
        Assert.Equal([14, 15, 16, 17, 18, 19, 57, 59, 60], monsters[150]);
    }

    /// <summary>
    /// The statue effect 0x8C: only item 219 has it, and no monster, spell or shop. Which scripts put item 219 into a treasure is counted here
    /// (TREASURE's ids behind its four numbers), in every release at hand.
    /// </summary>
    [DqkFact]
    public void The_statue_effect_is_item_219s_alone()
    {
        foreach (string? dir in (string?[])[DqkData.Dir, DqkData.Dir10, DqkData.DirDe])
        {
            if (dir is null)
                continue;
            var files = new DqkFiles(dir);
            Assert.Equal([219], Enumerable.Range(1, DqkFiles.ItemTemplates).Where(id => files.ItemTemplate(id) is { } t && t[15] == 0x8C));
            foreach (int id in files.MonsterIds)
                if (files.Monster(id) is { } m)
                    Assert.True(m.Effects.All(e => e[0] != 0x8C) && m.Items.All(i => i[0x3D] != 0x8C), $"monster {id}");
            Assert.All(Enumerable.Range(1, 9), set => Assert.DoesNotContain((byte)219, GoldBox.Core.Game.DqkItems.Stock(set)));
            var given = new List<string>();
            int treasures = 0, computed = 0;
            foreach (int id in files.ScriptIds)
                foreach (var i in new EclAnalysis(files.LoadBlock(1, id)!, EclProfiles.Dqk11).Instructions.Values.Where(i => i.Op == 0x27))
                {
                    treasures++;
                    foreach (var o in i.Operands.Skip(4))
                        if (o.IsMemory)
                            computed++;
                        else if (o.Lo == 219)
                            given.Add($"{id}:{i.Address:X4}");
                }
            output.WriteLine($"{dir}: {treasures} treasures, {computed} ids from memory, 219 in {string.Join(" ", given)}");
            Assert.Equal((116, 0), (treasures, computed));
            Assert.Equal([1, 42], given.Select(g => int.Parse(g.Split(':')[0])));
        }
    }
}
