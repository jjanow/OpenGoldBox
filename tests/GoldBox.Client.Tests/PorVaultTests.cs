using System.Text.Json.Nodes;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>Pool of Radiance's vault, ours (docs/community-issues.md POR-Q2): the temple's word, money and items in and out,
/// the save's section, the export's note. The game tests skip without GOLDBOX_POR_DIR.</summary>
public class PorVaultTests
{
    private sealed class Script(params object?[] answers)
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<PlayerRequest> Asked { get; } = [];
        public int Left => _answers.Count;

        public object? Ask(PlayerRequest r)
        {
            Asked.Add(r);
            if (r is DelayRequest) // a message's pause takes no answer
                return null;
            return _answers.Count > 0 ? _answers.Dequeue() : throw new InvalidOperationException($"no answer left for {r}");
        }
    }

    private static byte[] Item(byte name, byte readied = 0)
    {
        var r = new byte[EclCharacter.ItemRecordSize];
        r[0x2E] = 1;
        r[0x31] = name;
        r[0x34] = readied;
        r[0x37] = 10;
        return r;
    }

    private static EclCharacter Member(string name, ushort platinum, params byte[][] items)
    {
        var c = new EclCharacter { Name = name };
        c[0x10] = 16;
        c[0x10D] = 1;
        c.SetWord(Money.Platinum, platinum);
        c.Items.AddRange(items);
        Carrying.RecalculateWeight(c);
        return c;
    }

    private static TradeContext Trade(Script s, uint[]? pool = null, List<byte[]>? treasure = null, params EclCharacter[] members)
    {
        var party = new EclParty();
        party.Members.AddRange(members);
        party.CurrentIndex = 0;
        return new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()), Text = new GameText(), Party = party, Pool = pool ?? new uint[7],
            Treasure = treasure ?? [], Random = n => n - 1,
        };
    }

    private static EngineSaveDocument Blank() =>
        PorEngineSave.FromOriginal(new byte[PorSaveGame.Size], readFile: null, new SaveModuleRef { Id = "test" });

    /// <summary>A save through its own JSON text, as a file gives it back.</summary>
    private static EngineSaveDocument Again(EngineSaveDocument save) =>
        System.Text.Json.JsonSerializer.Deserialize<EngineSaveDocument>(
            System.Text.Json.JsonSerializer.Serialize(save, ModuleJson.Options), ModuleSchemas.Strict)!;

    private static (PorVault Vault, QolSaveSections Qol) New()
    {
        var qol = new QolSaveSections();
        var v = new PorVault();
        v.Register(qol);
        return (v, qol);
    }

    [Fact]
    public void The_temples_line_has_the_vault_only_where_one_is_kept()
    {
        var s = new Script(3);
        VenueScreens.Temple(Trade(s, members: Member("ANNA", 5)));
        Assert.Equal(["HEAL", "VIEW", "REPAIR", "EXIT"], s.Asked.OfType<ChoiceRequest>().Single().Items);

        int opened = 0;
        s = new Script(3, 4); // VAULT, EXIT
        VenueScreens.Temple(Trade(s, members: Member("ANNA", 5)), () => opened++);
        Assert.Equal(["HEAL", "VIEW", "REPAIR", "VAULT", "EXIT"], s.Asked.OfType<ChoiceRequest>().First().Items);
        Assert.Equal((1, 0), (opened, s.Left));
    }

    [Fact]
    public void Money_and_an_item_go_in_and_the_venues_own_pool_stays_as_it_was()
    {
        var (vault, _) = New();
        byte[] kept = Item(7), worn = Item(8, readied: 1);
        var c = Member("ANNA", 100, kept, worn);
        // An empty vault: VIEW POOL MONEY ITEMS EXIT. MONEY: platinum, 60, the list left; ITEMS: DEPOSIT the worn one
        // (refused), the other, EXIT. With the money in TAKE is there too: ITEMS is the fifth word, EXIT the sixth.
        var s = new Script(2, new ListAnswer(ListRequest.RowPicked, 0), "60", new ListAnswer(0, 0),
            4, new ListAnswer(2, 1), new ListAnswer(2, 0), new ListAnswer(5, 0), 5);
        uint[] pool = [0, 0, 0, 9, 0, 0, 0];
        var chest = new List<byte[]> { Item(3) };
        var t = Trade(s, pool, chest, c);
        vault.Open(t.Pool, t.Treasure, () => VenueScreens.PorVault(t));
        Assert.Equal(0, s.Left);
        Assert.Equal(40, c.Word(Money.Platinum));
        Assert.Equal([worn], c.Items);
        Assert.Equal([0u, 0, 0, 0, 60, 0, 0], vault.Money);
        Assert.Equal(kept, Assert.Single(vault.Items));
        Assert.Equal([0u, 0, 0, 9, 0, 0, 0], pool);
        Assert.Equal(3, Assert.Single(chest)[0x31]);
    }

    [Fact]
    public void A_save_carries_the_vault_and_one_without_the_section_empties_it()
    {
        var (vault, qol) = New();
        Assert.Null(qol.Attach(Blank()).Qol); // empty: no section, the save as before
        vault.Open(new uint[7], [], () => { });
        var pool = new uint[7];
        var list = new List<byte[]>();
        EngineSaveDocument? during = null;
        vault.Open(pool, list, () =>
        {
            (pool[4], pool[6]) = (100_000, 2);
            list.Add(Item(7));
            during = Again(qol.Attach(Blank())); // a save written while the screen is open has what is in it now
        });
        var save = Again(qol.Attach(Blank()));
        Assert.Equal(save.Qol![PorVault.SectionKey]!.ToJsonString(), during!.Qol![PorVault.SectionKey]!.ToJsonString());

        var (other, otherQol) = New();
        otherQol.Restore(save);
        Assert.Equal([0u, 0, 0, 0, 100_000, 0, 2], other.Money);
        Assert.Equal(Item(7), Assert.Single(other.Items));
        otherQol.Restore(save); // a second load of the same save doubles nothing
        Assert.Single(other.Items);
        otherQol.Restore(Blank()); // an older save
        Assert.True(other.Empty);
        otherQol.Restore(save);
        otherQol.NewGame();
        Assert.True(other.Empty);
    }

    [Fact]
    public void An_interrupted_screen_keeps_what_was_moved()
    {
        var (vault, _) = New();
        var pool = new uint[7];
        Assert.Throws<OperationCanceledException>(() => vault.Open(pool, [], () =>
        {
            pool[3] = 12;
            throw new OperationCanceledException();
        }));
        Assert.Equal(12u, vault.Money[3]);
        Assert.Equal(0u, pool[3]);
    }

    [Fact]
    public void A_damaged_section_fails_the_load_and_leaves_the_vault()
    {
        var (vault, qol) = New();
        var pool = new uint[7];
        vault.Open(pool, [], () => pool[3] = 12);
        var bad = Blank() with { Qol = new() { [PorVault.SectionKey] = JsonNode.Parse("""{"money":[1,2],"items":[]}""") } };
        Assert.Throws<FormatException>(() => qol.Restore(bad));
        Assert.Equal(12u, vault.Money[3]);
    }

    [Fact]
    public void An_export_to_the_dos_files_says_what_stays_in_the_vault()
    {
        var (vault, qol) = New();
        var pool = new uint[7];
        var list = new List<byte[]>();
        var save = Blank();
        var dir = TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "vault-" + Guid.NewGuid().ToString("N")[..8]));
        Assert.Empty(EngineSaveExport.Plan(qol.Attach(save), dir, 'A').Cuts);
        vault.Open(pool, list, () =>
        {
            (pool[3], pool[4], pool[5]) = (20, 5, 1);
            list.AddRange([Item(7), Item(8)]);
        });
        var plan = EngineSaveExport.Plan(qol.Attach(save), dir, 'A');
        Assert.StartsWith("not exported, the DOS game has no vault: 2 items, 25 coins, 1 gem or jewelry.", Assert.Single(plan.Cuts));
        Assert.Equal(EngineSaveExport.Files(save, 'A').Select(f => f.Bytes), plan.Files.Select(f => f.Bytes)); // the DOS files as ever
    }

    [PorFact]
    public void New_phlans_temple_opens_it_and_a_camp_save_and_load_keep_it_once()
    {
        var folder = TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "vault-" + Guid.NewGuid().ToString("N")[..8]));
        Directory.CreateDirectory(folder);
        var content = new PorGameDirectory(PorData.Dir!);
        var art = PorViewArt.Load(content);
        PorGame? game = null;
        var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => game!.Memory)
        {
            Resources = ClientResources.Load(content), Game = () => game, TypesText = false, SaveFolder = folder,
        };
        player.RegisterPorVault(EclProfiles.Cotab13);
        Assert.Null(player.PorVault);
        player.RegisterPorVault(content.VmProfile);
        var vault = player.PorVault!;
        PorGame Load(string path) => PorGame.FromSave(content, art, path, new PorPlayer(player, player, player, player, Qol: player.Qol), 7);
        game = Load(content.Find("SAVGAMA.DAT")!);

        var menus = new List<IReadOnlyList<string>>();
        void Visit(int script, params object?[] answers)
        {
            game!.Vm.SetCurrentScript(script, game.Vm.CurrentDisk);
            var left = new Queue<object?>(answers);
            Exception? failed = null;
            runner.Start(() =>
            {
                try { player.Temple(game.Encounter.State); }
                catch (Exception e) { failed = e; }
            });
            var until = DateTime.UtcNow.AddSeconds(20);
            while (runner.Busy && DateTime.UtcNow < until)
            {
                if (runner.Pending is { } asked)
                {
                    if (asked is ChoiceRequest { Items: { } items })
                        menus.Add(items);
                    runner.Answer(left.Count > 0 ? left.Dequeue() : null);
                }
                else
                    Thread.Sleep(1);
            }
            Assert.False(runner.Busy);
            Assert.Null(failed);
            Assert.Empty(left);
        }

        Visit(20, 3); // the slums' script: no vault on a temple's line
        Assert.Equal(["HEAL", "VIEW", "REPAIR", "EXIT"], menus[0]);
        menus.Clear();

        var party = game.Memory.Party!.Members;
        long before = party.Sum(m => (long)m.Word(Money.Platinum) + m.Word(Money.Gold));
        Assert.True(before > 0, "the shipped party has money");
        Visit(PorVault.NewPhlan, 3, 1, null, null); // VAULT, POOL (an empty vault: VIEW POOL …), out, out
        Assert.Contains(menus, m => m.Contains("VAULT"));
        long held = vault.Money[3] + (long)vault.Money[4];
        Assert.True(held > 0);
        Assert.Equal(before, held + party.Sum(m => (long)m.Word(Money.Platinum) + m.Word(Money.Gold)));
        var kept = vault.Money.ToArray();

        Assert.Null(player.SaveGame('B'));
        var after = party.Select(m => (long)m.Word(Money.Platinum) + m.Word(Money.Gold)).ToList();
        player.Qol.Reset();
        Assert.True(vault.Empty);
        game = Load(Path.Combine(folder, PorEngineSave.FileName('B')));
        Assert.Equal(kept, vault.Money);
        Assert.Equal(after, game.Memory.Party!.Members.Select(m => (long)m.Word(Money.Platinum) + m.Word(Money.Gold)));
        game = Load(content.Find("SAVGAMA.DAT")!); // an original save has none
        Assert.True(vault.Empty);
    }
}
