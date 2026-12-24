using GoldBox.Client.Play;
using GoldBox.Data.Dqk;

namespace GoldBox.Client.Tests;

/// <summary>The Dark Queen's effect labels (docs/info-panels.md): none of the ids her files or handlers can put on a creature is left
/// as a number.</summary>
public sealed class DqkEffectLabelTests
{
    [Fact]
    public void Every_id_with_a_routine_has_a_short_label()
    {
        var t = EffectLabels.DqkTable();
        Assert.Equal([128, 144, 157], Enumerable.Range(1, 215).Where(id => !t.ContainsKey((byte)id)));
        Assert.All(t, e => Assert.True(e.Value.Name.Length is > 0 and <= 14 && e.Value.Name.All(c => c is >= ' ' and <= 'Z'), $"{e.Key} {e.Value.Name}"));
        Assert.Equal(("UNDEAD BANE", "DRAGONLANCE"), (t[147].Name, t[200].Name)); // the party page's raw numbers in s237
    }

    [DqkFact]
    public void No_id_of_her_files_is_left_a_number()
    {
        var files = DqkData.Open();
        var ids = new SortedSet<int>();
        foreach (int id in files.MonsterIds)
            if (files.Monster(id) is { } m)
            {
                ids.UnionWith(m.Effects.Select(e => (int)e[0]));
                ids.UnionWith(m.Items.Where(i => (i[0x3E] & 0x80) != 0).Select(i => (int)i[0x3D]));
            }
        for (int id = 1; id <= DqkFiles.ItemTemplates; id++)
            if (files.ItemTemplate(id) is { } i && (i[16] & 0x80) != 0)
                ids.Add(i[15]);
        var ds = DqkProgram.Open(files)!.Ds;
        for (int s = 1; s <= 140; s++)
            ids.Add(ds[0x27E9 + 22 * s + 0x0E]);
        // the ids the routines add by number (docs/re/dqk-effects.md section 6, "By code" alone)
        ids.UnionWith([4, 15, 31, 50, 55, 62, 77, 110, 120, 130, 140, 148, 149, 160, 162, 163, 166, 167, 172, 177, 178, 179, 185, 194, 196, 203, 207, 215]);
        ids.Remove(0);
        Assert.True(ids.Count > 150, $"{ids.Count}");
        var t = EffectLabels.DqkTable();
        Assert.DoesNotContain(ids, id => !t.ContainsKey((byte)id));
    }

    [DqkFact]
    public void Her_module_uses_them()
    {
        var dir = TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => GoldBox.Data.Module.Dqk.DqkImporter.Import(g, o)).Dir;
        var module = DqkModule.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
        Assert.Equal("DRAGONLANCE", module.EffectLabelTable()[214].Name);
    }
}
