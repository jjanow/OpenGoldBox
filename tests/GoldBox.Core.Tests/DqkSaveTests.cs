using System.Buffers.Binary;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen of Krynn's saved game, vault and characters (docs/re/dqk-ecl.md section 6): the shipped files give themselves again byte for
/// byte, through the reader, the engine save and the character codec, and a party of our own is written with lists the reader follows.
/// </summary>
public sealed class DqkSaveTests
{
    private static readonly SaveModuleRef Module = new() { Id = "dqk" };

    private static byte[] Shipped(string name = "SAVGAMA.QSV") => DqkData.Open().Read(name)!;

    private static byte[] Item(int type, int amount = 0)
    {
        var file = new byte[DqkRecord.FileItemSize];
        file[0] = (byte)type;
        file[13] = (byte)amount;
        file[16] = 7;
        return DqkRecord.ItemFromFile(file);
    }

    private static EclCharacter Member(string name, int effects, params byte[][] items)
    {
        var c = new EclCharacter(new byte[DqkRecord.Size], DqkRecord.Size, CreatureLayout.Dqk);
        DqkRecord.SetName(c.Record, name);
        c.Items.AddRange(items);
        for (int i = 0; i < effects; i++)
            c.Effects.Add(DqkRecord.EffectFromFile([(byte)(i + 1), 2, 0, 3, 4]));
        return c;
    }

    private static DqkSave Save(params EclCharacter[] members) => new()
    {
        GlobalBytes = new byte[DqkSave.Globals], Position = [1, 2, 3, 4, 5], PreviousMode = 1, Mode = 0x1234, WallSet = 3, Word1035 = 4, Members = members,
    };

    [DqkFact]
    public void The_shipped_game_and_vault_are_written_again_byte_for_byte()
    {
        var file = Shipped();
        var save = DqkSave.Read(file);
        Assert.Equal(6, save.Members.Count);
        Assert.Equal(file, save.Write());

        // Behind the last member: the item table in memory, an unused entry and ITEM.DAT.
        byte[] table = [.. Enumerable.Repeat((byte)0xFF, DqkRecord.FileItemSize), .. Shipped("ITEM.DAT")];
        Assert.Equal(table[..save.Filler!.Length], save.Filler);

        var vaultFile = Shipped("VAULTA.DAT");
        var vault = DqkVault.Read(vaultFile);
        Assert.Equal((0u, 0u, 0u, 0), (vault.Steel, vault.Gems, vault.Jewelry, vault.Items.Count)); // it ships empty
        Assert.Equal(table[..(DqkVault.Slots * DqkRecord.FileItemSize)], vault.Filler);
        Assert.Equal(vaultFile, vault.Write());
    }

    [DqkFact]
    public void The_shipped_game_without_its_pointers_reads_the_same()
    {
        var save = DqkSave.Read(Shipped());
        var bare = new DqkSave
        {
            GlobalBytes = save.GlobalBytes, Position = save.Position, PreviousMode = save.PreviousMode, Mode = save.Mode, WallSet = save.WallSet,
            Word1035 = save.Word1035, Members = save.Members,
        }.Write();
        Assert.Equal(DqkSave.Size, bare.Length);
        Same(save.Members, DqkSave.Read(bare).Members);
        // Another order: the pointers then belong to nobody, the lists stay right.
        var turned = new DqkSave
        {
            GlobalBytes = save.GlobalBytes, Position = save.Position, PreviousMode = save.PreviousMode, Mode = save.Mode, WallSet = save.WallSet,
            Word1035 = save.Word1035, Members = [.. save.Members.Reverse()], Pointers = save.Pointers, Filler = save.Filler,
        }.Write();
        Same([.. save.Members.Reverse()], DqkSave.Read(turned).Members);
    }

    private static void Same(IReadOnlyList<EclCharacter> expected, IReadOnlyList<EclCharacter> got)
    {
        Assert.Equal(expected.Count, got.Count);
        for (int i = 0; i < got.Count; i++)
        {
            Assert.Equal(expected[i].Record, got[i].Record);
            Assert.Equal(expected[i].Items, got[i].Items);
            Assert.Equal(expected[i].Effects, got[i].Effects);
        }
    }

    [Fact]
    public void A_party_of_our_own_is_written_with_its_lists()
    {
        EclCharacter[] party =
        [
            Member("ONE", 0), Member("TWO", 3, Item(5)),
            Member("THREE", 1, Item(DqkSave.ScrollBundle, 2), Item(0x27), Item(0x28), Item(9)),
        ];
        var file = Save(party).Write();
        Assert.Equal(DqkSave.Size, file.Length);
        var back = DqkSave.Read(file);
        Same(party, back.Members);
        Assert.Equal((1, 0x1234, 3, 4), (back.PreviousMode, back.Mode, back.WallSet, back.Word1035));
        int third = DqkSave.Globals + 15 + 2 * DqkRecord.Size + DqkRecord.FileItemSize + 3 * 9;
        Assert.Equal(2, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(third + 8))); // the bundle and the last item

        // A bundle that says more than it has is brought down; the item in memory stays.
        var greedy = Member("FOUR", 0, Item(DqkSave.ScrollBundle, 5), Item(0x27));
        var read = DqkSave.Read(Save(greedy).Write()).Members[0];
        Assert.Equal(2, read.Items.Count);
        Assert.Equal(1, read.Items[0][PodRecord.ItemType + 11]);
        Assert.Equal(5, greedy.Items[0][PodRecord.ItemType + 11]);
    }

    [Fact]
    public void A_big_party_makes_a_longer_file_and_nine_are_refused()
    {
        var many = Enumerable.Range(0, 60).Select(i => Item(i)).ToArray();
        var party = Enumerable.Range(0, 8).Select(i => Member($"M{i}", 2, many)).ToArray();
        var file = Save(party).Write();
        Assert.True(file.Length > DqkSave.Size);
        Same(party, DqkSave.Read(file).Members);
        Assert.Throws<FormatException>(() => Save([.. party, party[0]]).Write());
        Assert.Throws<InvalidDataException>(() => DqkSave.Read(file.AsSpan(0, file.Length - 1)));
    }

    [Fact]
    public void A_vault_holds_its_items()
    {
        var vault = new DqkVault(70000, 2, 3, [Item(1), Item(DqkSave.ScrollBundle, 1), Item(0x27)]);
        var file = vault.Write();
        Assert.Equal(DqkVault.MoneySize + 4 + DqkVault.Slots * DqkRecord.FileItemSize, file.Length);
        Assert.Equal(2, file[14]);
        var back = DqkVault.Read(file);
        Assert.Equal((70000u, 2u, 3u), (back.Steel, back.Gems, back.Jewelry));
        Assert.Equal(vault.Items, back.Items);
        var full = new DqkVault(0, 0, 0, [.. Enumerable.Range(0, 55).Select(i => Item(i))]);
        Assert.Equal(55, DqkVault.Read(full.Write()).Items.Count);
        Assert.Throws<InvalidDataException>(() => DqkVault.Read(new byte[15]));
    }

    [DqkFact]
    public void The_engine_save_gives_the_original_files_again()
    {
        byte[] file = Shipped(), vault = Shipped("VAULTA.DAT");
        var dir = Directory.CreateTempSubdirectory("goldbox-dqk-save-");
        try
        {
            var path = Path.Combine(dir.FullName, "a.json");
            ModuleJson.Write(path, DqkEngineSave.FromOriginal(file, vault, Module, 'a'));
            var save = ModuleJson.Read<EngineSaveDocument>(path);
            Assert.Equal(6, save.Party!.Count);
            var files = EngineSaveExport.Files(save);
            Assert.Equal(["SAVGAMA.QSV", "VAULTA.DAT"], files.Select(f => f.Name));
            Assert.Equal(file, files[0].Bytes);
            Assert.Equal(vault, files[1].Bytes);
            Assert.Equal(["SAVGAMC.QSV", "VAULTC.DAT"], EngineSaveExport.Files(save, 'C').Select(f => f.Name));

            // HP above 255: 255 in the file, and the plan says so.
            var party = save.Party.ToList();
            party[0] = party[0] with { HitPoints = new SavedHitPoints { Current = 300, Max = 300, Rolled = 104 } };
            Assert.Equal(2, EngineSaveExport.Plan(save with { Party = party }, dir.FullName, 'B').Cuts.Count);

            // Its characters, from the game's file as the manager reads it.
            File.WriteAllBytes(Path.Combine(dir.FullName, "SAVGAMA.QSV"), file);
            Assert.Equal(6, CharacterImport.ReadGameFolder(dir.FullName).Count);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [DqkFact]
    public void Every_shipped_character_and_monster_passes_the_codec_unchanged()
    {
        var codec = new DqkCharacterCodec();
        var party = DqkSave.Read(Shipped()).Members;
        foreach (var c in party)
        {
            var native = DqkCharacterFiles.Native(c);
            var doc = codec.Decode(native);
            var back = codec.Encode(doc);
            Assert.Equal(native.Record, back.Record);
            Assert.Equal(native.Items, back.Items);
            Assert.Equal(native.Effects, back.Effects);
            Assert.Equal(c.Name, doc.Name);
            Assert.All(doc.Classes, l => Assert.InRange(l.Level, 8, 14)); // the level slots fit the class codes
            Assert.True(doc.Spells!.Memorized.Concat(doc.Spells.Pending).All(doc.Spells.Known.Contains), c.Name); // and the bits the ids
            Same([c], [DqkCharacterFiles.Member(back)]);
        }
        var knight = codec.Decode(DqkCharacterFiles.Native(party[0]));
        Assert.Equal(("human", "knight", 9), (knight.Race, knight.Classes.Single().Class, knight.Classes.Single().Level));
        Assert.Equal(["cleric", "ranger"], codec.Decode(DqkCharacterFiles.Native(party[1])).Classes.Select(c => c.Class).Order());
        foreach (int id in DqkData.Open().MonsterIds)
            if (DqkRecord.MonsterFromFile(DqkData.Open().MonsterBlock(id)) is { } m)
            {
                var native = DqkCharacterFiles.Native(m);
                var record = codec.Encode(codec.Decode(native)).Record;
                record[0xC9] = native.Record[0xC9]; // a monster's file leaves the item count to the loader
                Assert.Equal(native.Record, record);
            }
    }

    [Fact]
    public void An_edited_character_is_written_field_by_field()
    {
        var codec = new DqkCharacterCodec();
        var doc = codec.Decode(new NativeCharacter(new byte[DqkRecord.Size], [], [])) with
        {
            Name = "KITIARA",
            Classes = [new ClassLevel { Class = "fighter", Level = 12 }, new ClassLevel { Class = "magic-user", Level = 9 }],
            HitPoints = new HitPoints { Max = 400, Current = 300, Rolled = 90 },
            Spells = new SpellBook { Table = DqkCharacterCodec.TableId, Known = [1, 128], Memorized = [128], Pending = [], Slots = [] },
        };
        var r = codec.Encode(doc).Record;
        Assert.Equal("KITIARA", DqkRecord.Name(r));
        Assert.Equal((13, 12, 9), (r[0x5A], r[0xA7], r[0xAA]));
        Assert.Equal((255, 255, 90), (r[0x89], r[0x198], r[0xC0]));
        Assert.Equal(2, CharacterExport.HpCuts(doc).Count);
        Assert.Equal((1, 0x80), (r[0x157], r[0x166]));
        Assert.Equal([1, 128], codec.Decode(new NativeCharacter(r, [], [])).Spells!.Known);
        Assert.Throws<FormatException>(() => codec.Encode(doc with { Classes = [new ClassLevel { Class = "monk", Level = 1 }] }));
    }
}
