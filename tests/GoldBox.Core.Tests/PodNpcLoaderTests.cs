using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's monster loader <c>tpov_006e:1aa3</c>, its ADDNPC path <c>tpov_006e:1e05</c> and ADDNPC <c>tpov_0040:1c1b</c>
/// (<see cref="PodNpcLoader"/>, read from the disassembly, docs/re/pod-characters.md section 3b).
/// </summary>
public sealed class PodNpcLoaderTests
{
    private static MonsterData Monster(byte level, params byte[][] items)
    {
        var cha = new byte[0x1FE];
        cha[0x151 + 2] = level;                      // fighter
        cha[0x151 + 5] = level;                      // magic-user
        cha[0x1A7] = cha[0x143] = cha[0x1E3] = cha[0x1E7] = 0x55;
        byte[] effect = [0x26, 1, 0, 3, 0, 9, 9, 9, 9];
        return new MonsterData(cha, items, [effect]);
    }

    private static Func<int, byte> Bits()
    {
        var ds = new byte[0x10000];
        byte[] bits = [0x02, 0x10, 0x08, 0x40, 0x40, 0x01, 0x04];
        bits.CopyTo(ds, PodRecalc.ClassItemBits);
        return k => ds[k];
    }

    /// <summary>PoD tpov_006e:1aa3: pointers zeroed, effect link zeroed, 17-byte items at +0x2E (a type-0 item's pool
    /// node taken by the next), usability 0x17B from DS:6DB2 over the current classes.</summary>
    [Fact]
    public void Pod_monster_loader_tpov_006e_1aa3_builds_the_record()
    {
        var a = new byte[17]; a[0] = 0x1E; a[9] = 20;
        var zero = new byte[17];
        var b = new byte[17]; b[0] = 0x0C;
        var c = PodNpcLoader.Load(Monster(4, a, zero, b), Bits())!;
        Assert.Equal(0, c[0x1A7] | c[0x143] | c[0x1E3] | c[0x1E7]);
        Assert.Equal([0x26, 1, 0, 3, 0, 0, 0, 0, 0], c.Effects.Single());
        Assert.Equal([0x1E, 0x0C], c.Items.Select(i => i[0x2E]));
        Assert.All(c.Items, i => Assert.Equal(0x3F, i.Length));
        Assert.Equal(20, c.Items[0][0x2E + 9]);
        Assert.Equal(0x08 + 0x01, c[0x17B]);
        Assert.Null(PodNpcLoader.Load(null, Bits()));
    }

    /// <summary>ADDNPC PoD tpov_0040:1c1b: the NPC joins (tpov_006e:1ea6), 0x171 := id, 0x147 := morale / 2 | 0x80,
    /// the stat recalculation; the party size global rises.</summary>
    [Fact]
    public void Pod_addnpc_tpov_0040_1c1b_joins_and_marks_the_npc()
    {
        var party = new EclParty();
        var globals = new byte[0x400];
        var npc = PodNpcLoader.AddNpc(party, globals, 7, 0x40, _ => PodNpcLoader.Load(Monster(3), Bits()),
            new PodRecalc(new byte[0x10000]));
        Assert.NotNull(npc);
        Assert.Same(npc, party.Current);
        Assert.Equal(7, npc[0x171]);
        Assert.Equal(0xA0, npc[0x147]);
        Assert.Equal(1, globals[0x1F]);
        Assert.Equal(0, npc[0x19C]);
    }

    /// <summary>ADDNPC with eight members: the program still marks the current member as an NPC and recounts it
    /// (original bug); the port leaves the party alone, the faithful port writes 0x147.</summary>
    [Fact]
    public void Pod_addnpc_with_a_full_party_leaves_the_current_member()
    {
        foreach (var faithful in (bool[])[false, true])
        {
            var party = new EclParty();
            var globals = new byte[0x400];
            for (int k = 0; k < 8; k++)
                PodJoin.Join(party, new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod), globals, null);
            bool loaded = false;
            var npc = PodNpcLoader.AddNpc(party, globals, 7, 0x40, _ => { loaded = true; return null; }, null, faithful);
            Assert.Null(npc);
            Assert.False(loaded);
            Assert.Equal(faithful ? 0xA0 : 0, party.Current![0x147]);
        }
    }

    /// <summary>PoD tpov_006e:1aa3 on every MON1CHA block of the player's folder: each loads, its items are the ITM
    /// block's 17-byte records (less the type-0 ones the pool overwrites, unless last), its effects the SPC block's.</summary>
    [Support.PodFact]
    public void Pod_monster_loader_reads_every_mon1_block()
    {
        var game = new GoldBox.Data.Games.PodGameDirectory(Support.PodData.Dir!);
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(game)!;
        int loaded = 0;
        for (int id = 0; id < 256; id++)
        {
            if (game.Monster(1, id) is not { } m)
                continue;
            var c = PodNpcLoader.Load(m, recalc.D)!;
            loaded++;
            byte[] itm = [.. m.Items.SelectMany(i => i)];
            var types = itm.Chunk(17).Select(r => r[0]).ToList();
            int expected = types.Count - types.Take(types.Count - 1).Count(t => t == 0);
            Assert.Equal(expected, c.Items.Count);
            Assert.Equal((m.Effects.Sum(e => e.Length) + 8) / 9, c.Effects.Count);
            Assert.True(c[0x17B] != 0 || Enumerable.Range(0, 7).All(k => c[0x151 + k] == 0), $"monster {id}");
        }
        Assert.True(loaded >= 100, $"{loaded} monsters");
    }

    /// <summary>PoD tpov_006e:1aa3 from the imported module (the Client's content) gives the folder's records, items
    /// and effects for every MON1 block.</summary>
    [Support.PodFact]
    public void Pod_monster_loader_reads_the_same_from_the_module()
    {
        var folder = new GoldBox.Data.Games.PodGameDirectory(Support.PodData.Dir!);
        var dir = Support.TestImportCache.Import("pod-module", Support.PodData.Dir!,
            importer: (g, o) => GoldBox.Data.Module.Pod.PodImporter.Import(g, o)).Dir;
        var module = GoldBox.Data.Module.GameModule.OpenContent(dir);
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(module)!;
        int n = 0;
        for (int id = 0; id < 256; id++)
        {
            var a = PodNpcLoader.Load(folder.Monster(1, id), recalc.D);
            var b = PodNpcLoader.Load(module.Monster(1, id), recalc.D);
            Assert.Equal(a is null, b is null);
            if (a is null)
                continue;
            n++;
            Assert.Equal(a.Record, b!.Record);
            Assert.Equal(a.Items.Count, b.Items.Count);
            for (int k = 0; k < a.Items.Count; k++)
                Assert.Equal(a.Items[k], b.Items[k]);
            Assert.Equal(a.Effects.Count, b.Effects.Count);
            for (int k = 0; k < a.Effects.Count; k++)
                Assert.Equal(a.Effects[k], b.Effects[k]);
        }
        Assert.True(n >= 100, $"{n}");
    }
}
