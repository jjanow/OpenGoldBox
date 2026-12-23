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
}
