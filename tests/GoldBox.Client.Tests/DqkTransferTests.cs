using GoldBox.Characters;
using System.Reflection;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Tests;

/// <summary>Death Knights' characters into Dark Queen: the whole save (Load), one of them (Add), and the manager's move.</summary>
[Collection("PodHostScreens")]
public sealed class DqkTransferTests
{
    private static readonly string? Skip = DqkData.Dir is null || DkkData.Dir is null ? "needs GOLDBOX_DQK_DIR and GOLDBOX_DKK_DIR" : null;

    private sealed class BothFactAttribute : FactAttribute
    {
        public BothFactAttribute() => Skip = DqkTransferTests.Skip;
    }

    private static PodGame Game() => new(GameModule.OpenContent(TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (f, o) => DqkImporter.Import(f, o)).Dir),
        DispatchProxy.Create<IPodPlayer, Silent>(), 1);

    /// <summary>No load asks the player anything.</summary>
    public class Silent : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => throw new InvalidOperationException(method?.Name);
    }

    private static DqkDeathKnights Source() => new(Path.Combine(Path.GetTempPath(), "goldbox-tests", "dqk-no-saves"), DkkData.Dir, []);

    /// <summary>A character recalculated once more stays as it is: slots, saves and attacks are Dark Queen's.</summary>
    private static void Settled(PodGame g, EclCharacter c)
    {
        var again = new EclCharacter([.. c.Record], c.Record.Length, c.Layout);
        again.Items.AddRange(c.Items);
        again.Effects.AddRange(c.Effects);
        g.Recalc!.Stat(again, g.PartyModifier);
        g.Recalc.Class(again);
        Assert.Equal(Convert.ToHexString(c.Record), Convert.ToHexString(again.Record));
    }

    [BothFact]
    public void A_whole_save_starts_a_new_game_with_its_party()
    {
        var g = Game();
        var members = Source().Party('A')!;
        Assert.Equal(6, members.Count);
        var party = DqkCharacterLoad.LoadParty(g, members);
        Assert.Equal(members.Select(m => m.Name), party.Select(c => c.Name));
        Assert.Equal(6, g.Memory.PodGlobals[PodJoin.PartySizeGlobal]);
        Assert.False(g.Loaded);
        foreach (var c in party)
        {
            Assert.True(c.HpMax > 0);
            Assert.Contains(Enumerable.Range(0, 7), k => c.Record[DqkRecord.Levels + k] != 0);
            Settled(g, c);
        }
    }

    [BothFact]
    public void One_character_joins_a_running_party_and_keeps_wide_hit_points()
    {
        var g = Game();
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        var one = Source().Characters([]).First();
        var c = DqkCharacterLoad.Load(g, one);
        Assert.Equal(one.Name, c.Name);
        Settled(g, c);
        Assert.DoesNotContain(Source().Characters([one.Name]), x => x.Name == one.Name);
    }

    [BothFact]
    public void The_managers_move_gives_the_same_character()
    {
        var g = Game();
        var context = new TransferContext { DqkRecalc = DqkDeathKnights.Recalculations(null, DqkData.Dir) };
        Assert.NotNull(context.DqkRecalc);
        var members = Source().Party('A')!;
        foreach (var c in CharacterImport.Read(Path.Combine(DkkData.Dir!, "SAVGAMA.PTY")))
        {
            Assert.True(Transfers.Offered(DqkCharacterCodec.FormatId, c.Native!.Format));
            var moved = new DqkCharacterCodec().Encode(Transfers.Apply(c, DqkCharacterCodec.FormatId, context).Character);
            var added = DqkCharacterLoad.Load(g, members.Single(m => m.Name == c.Name));
            Assert.Equal(Convert.ToHexString(added.Record), Convert.ToHexString(moved.Record));
        }
    }

    /// <summary>The end of 0x33CE2 on a Death Knights character with a readied item of type 0x3A: off and on again, which here ends effect 0x17 (item effect 9). The one the
    /// manager moved first comes out the same.</summary>
    [BothFact]
    public void A_readied_cloak_goes_off_and_on_at_the_transfer()
    {
        var g = Game();
        var item = new byte[EclCharacter.ItemRecordSize];
        (item[PodRecord.ItemType], item[0x34], item[0x3E]) = (0x3A, 1, 0x89);
        var effect = new byte[EclCharacter.EffectRecordSize];
        effect[0] = 0x17;
        var from = Source().Party('A')![0] with { Items = item, Effects = effect };
        var added = DqkCharacterLoad.Load(g, from);
        Assert.False(added.HasEffect(0x17));
        Assert.Equal(1, Assert.Single(added.Items)[0x34]);

        var c = DqkDkkImport.Import(from.Record, [item], [effect]);
        DqkDkkImport.Recalculations(g.Recalc!)(c); // the manager's, without a game
        Assert.True(c.HasEffect(0x17));
        var moved = DqkCharacterLoad.Load(g, new PodAddCharacter(from.Name, "", DqkCharacterLoad.Own, c.Record, [.. c.Items[0]], [.. c.Effects.SelectMany(e => e)], Moved: true));
        Assert.False(moved.HasEffect(0x17));
        Assert.Equal(Convert.ToHexString(added.Record), Convert.ToHexString(moved.Record));
    }

    /// <summary>The manager converts without a game, so Add still has the end of 0x33CE2 to do for a character just moved, not for one read from a Dark Queen file.</summary>
    [BothFact]
    public void Add_knows_the_managers_moved_characters()
    {
        var folder = Directory.CreateTempSubdirectory("gb-dqk-manager-");
        try
        {
            Moves(new CharacterLibrary(folder.FullName));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    private static void Moves(CharacterLibrary library)
    {
        var knight = library.Put(CharacterImport.Read(Path.Combine(DkkData.Dir!, "SAVGAMA.PTY")).First(), "import");
        Assert.Equal((DqkCharacterLoad.DeathKnights, false), Entry());
        var moved = library.Put(Transfers.Apply(knight, DqkCharacterCodec.FormatId, new TransferContext()).Character, "transfer");
        Assert.Equal((DqkCharacterLoad.Own, true), Entry());
        moved = library.Put(moved, "export");
        Assert.Equal((DqkCharacterLoad.Own, true), Entry());
        library.Put(moved, "import");
        Assert.Equal((DqkCharacterLoad.Own, false), Entry());

        (byte, bool) Entry()
        {
            var c = Assert.Single(DqkDeathKnights.Manager(library, []));
            return (c.Mode, c.Moved);
        }
    }
}
