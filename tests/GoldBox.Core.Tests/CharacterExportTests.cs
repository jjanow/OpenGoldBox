using GoldBox.Characters;

namespace GoldBox.Core.Tests;

/// <summary>
/// The shared export to the DOS games' files (<see cref="CharacterExport"/>, docs/character-format.md §4), which the
/// tool and the Client's character manager both call: the files and bytes per target and kind, the refusal to replace,
/// an overwrite over a file of another case and the removal of a stale side file.
/// </summary>
public class CharacterExportTests
{
    private static CharacterDocument Por(string name, int items, int effects)
    {
        var rng = new Random(name.Length * 31 + items);
        var r = PorCharacterCodec.Template();
        r[0] = (byte)name.Length;
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(r, 1);
        r[0x2F] = 2;
        r[0x98] = 3;
        r[0x2E] = 7;
        r[0x32] = r[0x11B] = 20;
        byte[] Bytes(int n)
        {
            var b = new byte[n];
            rng.NextBytes(b);
            return b;
        }
        return new PorCharacterCodec().Decode(new NativeCharacter(r,
            [.. Enumerable.Range(0, items).Select(_ => Bytes(PorCharacterCodec.ItemSize))],
            [.. Enumerable.Range(0, effects).Select(_ => Bytes(PorCharacterCodec.EffectSize))]));
    }

    private static CharacterDocument Cotab(string name)
    {
        var r = CotabCharacterCodec.Template();
        r[0] = (byte)name.Length;
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(r, 1);
        return new CotabCharacterCodec().Decode(new NativeCharacter(r, [], []));
    }

    [Fact]
    public void Targets_name_their_files_as_the_games_do()
    {
        var dir = CharacterManagerTests.TempDir();
        var c = Por("Al.do Brightsword", 2, 1);
        var plan = CharacterExport.Plan(c, PorCharacterCodec.FormatId, ExportKind.Roster, dir);
        Assert.Equal(["ALDOBRIG.CHA", "ALDOBRIG.ITM", "ALDOBRIG.SPC"], plan.Files.Select(f => f.Name));
        Assert.False(plan.Overwrites);
        var save = CharacterExport.Plan(c, PorCharacterCodec.FormatId, ExportKind.Save, dir, "CHRDATA1");
        Assert.Equal(["CHRDATA1.SAV", "CHRDATA1.ITM", "CHRDATA1.SPC"], save.Files.Select(f => f.Name));

        var k = Cotab("Kara Silverleaf");
        var guy = CharacterExport.Plan(k, CotabCharacterCodec.FormatId, ExportKind.Roster, dir);
        Assert.Equal(["KARASILV.GUY"], guy.Files.Select(f => f.Name)); // no items or effects: no empty side files
        Assert.Equal(CotabCharacterCodec.RecordSize, guy.Files[0].Bytes.Length);

        // Silver Blades' roster .WHO with .STF / .SFX, Pools of Darkness' .PC with .THG / .EFX; members .SAV
        static CharacterDocument Built(ICharacterCodec codec, int record, int item)
        {
            var r = new byte[record];
            (r[0], r[1], r[2]) = (2, (byte)'B', (byte)'O');
            return codec.Decode(new NativeCharacter(r, [new byte[item]], [new byte[9]]));
        }
        foreach (var (codec, record, item, roster, member) in new (ICharacterCodec, int, int, string[], string[])[]
        {
            (new SotsbCharacterCodec(), 439, 67, ["BO.WHO", "BO.STF", "BO.SFX"], ["CHRDATB2.SAV", "CHRDATB2.STF", "CHRDATB2.SFX"]),
            (new PodCharacterCodec(), 510, 63, ["BO.PC", "BO.THG", "BO.EFX"], ["CHRDATB2.SAV", "CHRDATB2.THG", "CHRDATB2.EFX"]),
        })
        {
            var b = Built(codec, record, item);
            Assert.Equal(roster, CharacterExport.Plan(b, codec.Format, ExportKind.Roster, dir).Files.Select(f => f.Name));
            Assert.Equal(member, CharacterExport.Plan(b, codec.Format, ExportKind.Save, dir, "CHRDATB2").Files.Select(f => f.Name));
        }

        // a character of the other game is refused with the tool's message
        var e = Assert.Throws<FormatException>(() => CharacterExport.Plan(k, PorCharacterCodec.FormatId, ExportKind.Roster, dir));
        Assert.Contains("transfer it to por-dos first", e.Message);
        Assert.NotNull(CharacterExport.NeedsTransfer(c, CotabCharacterCodec.FormatId));
        Assert.Null(CharacterExport.NeedsTransfer(c, PorCharacterCodec.FormatId));
    }

    [Fact]
    public void Write_matches_the_tools_export_byte_for_byte_and_records_it()
    {
        var dir = CharacterManagerTests.TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        var c = lib.Put(Por("ZORA", 3, 2), "import");
        var tool = Path.Combine(dir, "tool");
        Assert.Equal(0, new CharacterCli(TextWriter.Null, TextWriter.Null)
            .Run(["--library", lib.Folder, "export", "ZORA", tool, "--roster"]));
        var shared = Path.Combine(dir, "shared");
        var written = CharacterExport.Write(CharacterExport.Plan(lib.Get(c.Id)!, PorCharacterCodec.FormatId, ExportKind.Roster, shared), false, lib);
        Assert.Equal(["ZORA.CHA", "ZORA.ITM", "ZORA.SPC", "CHARLIST.TXT"], written);
        foreach (var name in written)
            Assert.Equal(File.ReadAllBytes(Path.Combine(tool, name)), File.ReadAllBytes(Path.Combine(shared, name)));
        Assert.Equal(["import", "export", "export"], lib.Get(c.Id)!.History.Select(h => h.Event));
        // and read back: the same native character
        var back = PorCharacterFiles.Read(Path.Combine(shared, "ZORA.CHA"));
        Assert.Equal(new PorCharacterCodec().Encode(c).Record, back.Record);
        Assert.Equal(3, back.Items.Count);
        Assert.Equal(2, back.Effects.Count);
    }

    [Fact]
    public void A_game_folder_gives_its_roster_and_save_files_and_skips_the_rest()
    {
        var dir = CharacterManagerTests.TempDir();
        CharacterExport.Write(CharacterExport.Plan(Por("ZORA", 1, 1), PorCharacterCodec.FormatId, ExportKind.Roster, dir), false);
        CharacterExport.Write(CharacterExport.Plan(Por("ALDO", 0, 0), PorCharacterCodec.FormatId, ExportKind.Save, dir, "CHRDATA1"), false);
        CharacterExport.Write(CharacterExport.Plan(Cotab("KARA"), CotabCharacterCodec.FormatId, ExportKind.Roster, dir), false);
        File.WriteAllBytes(Path.Combine(dir, "OTHER.SAV"), new byte[PorCharacterCodec.RecordSize]); // not a CHRDAT name
        File.WriteAllBytes(Path.Combine(dir, "BAD.CHA"), new byte[10]);                             // not a record
        Assert.Equal(["BAD.CHA", "CHRDATA1.SAV", "KARA.GUY", "ZORA.CHA"], CharacterImport.GameFolderFiles(dir).Select(Path.GetFileName));
        Assert.Equal(["ALDO", "KARA", "ZORA"], CharacterImport.ReadGameFolder(dir).Select(x => x.Character.Name).Order());

        var lib = Path.Combine(dir, "lib");
        var o = new StringWriter();
        Assert.Equal(0, new CharacterCli(o, TextWriter.Null).Run(["--library", lib, "import", dir]));
        Assert.Equal(3, new CharacterLibrary(lib).List().Count());
    }

    [Fact]
    public void A_roster_export_adds_the_name_to_charlist_once()
    {
        var dir = CharacterManagerTests.TempDir();
        // the player's list: a name, then one with no line end and a DOS end-of-file mark
        File.WriteAllBytes(Path.Combine(dir, "charlist.txt"), "ALDO\r\nBRIN\x1A"u8.ToArray());
        var c = Por("Zora Nightblade", 0, 0);
        var plan = CharacterExport.Plan(c, PorCharacterCodec.FormatId, ExportKind.Roster, dir);
        Assert.Equal("Zora Nightblade", plan.ListName);
        Assert.Contains("CHARLIST.TXT", CharacterExport.Write(plan, false));
        Assert.Equal("ALDO\r\nBRIN\r\nZora Nightblade\r\n", File.ReadAllText(Path.Combine(dir, "charlist.txt")));
        Assert.Single(Directory.GetFiles(dir), f => Path.GetFileName(f).Equals("charlist.txt", StringComparison.OrdinalIgnoreCase));
        Assert.True(File.Exists(Path.Combine(dir, "ZORANIGH.CHA")));

        // again, over its files: no second line
        var again = CharacterExport.Plan(c, PorCharacterCodec.FormatId, ExportKind.Roster, dir);
        Assert.Null(again.ListName);
        Assert.DoesNotContain("CHARLIST.TXT", CharacterExport.Write(again, true));
        Assert.Equal(["ALDO", "BRIN", "Zora Nightblade"], CharacterExport.ListLines(dir, CharacterExport.PorListFile));

        // the tool says so; a save member and Curse have no list
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        lib.Put(Por("KEL", 0, 0), "import");
        var o = new StringWriter();
        Assert.Equal(0, new CharacterCli(o, TextWriter.Null).Run(["--library", lib.Folder, "export", "KEL", Path.Combine(dir, "t"), "--roster"]));
        Assert.Contains("'KEL' added to CHARLIST.TXT", o.ToString());
        Assert.Equal("KEL\r\n", File.ReadAllText(Path.Combine(dir, "t", "CHARLIST.TXT")));
        Assert.Null(CharacterExport.Plan(c, PorCharacterCodec.FormatId, ExportKind.Save, Path.Combine(dir, "s")).ListName);
        Assert.Null(CharacterExport.Plan(Cotab("KARA"), CotabCharacterCodec.FormatId, ExportKind.Roster, dir).ListName);
    }

    [Fact]
    public void Save_members_are_the_stems_each_save_game_stores_with_their_names()
    {
        var dir = CharacterManagerTests.TempDir();
        static byte[] Save(int size, int partyAt, int namesAt, params string[] stems)
        {
            var b = new byte[size];
            b[partyAt] = (byte)stems.Length;
            for (int i = 0; i < stems.Length; i++)
            {
                b[namesAt + 41 * i] = (byte)stems[i].Length;
                System.Text.Encoding.ASCII.GetBytes(stems[i]).CopyTo(b, namesAt + 41 * i + 1);
            }
            return b;
        }
        File.WriteAllBytes(Path.Combine(dir, "SAVGAMA.DAT"), Save(GoldBox.Data.Por.PorSaveGame.Size,
            GoldBox.Data.Por.PorSaveGame.OffPartySize, GoldBox.Data.Por.PorSaveGame.OffNames, "CHRDATA1", "CHRDATA2"));
        File.WriteAllBytes(Path.Combine(dir, "savgamb.dat"), Save(CotabCharacterFiles.SaveGameSize,
            CotabCharacterFiles.OffPartySize, CotabCharacterFiles.OffNames, "CHRDATB1"));
        CharacterExport.Write(CharacterExport.Plan(Por("ALDO", 1, 0), PorCharacterCodec.FormatId, ExportKind.Save, dir, "CHRDATA1"), false);
        CharacterExport.Write(CharacterExport.Plan(Cotab("KARA"), CotabCharacterCodec.FormatId, ExportKind.Save, dir, "CHRDATB1"), false);

        var por = CharacterExport.SaveMembers(PorCharacterCodec.FormatId, dir);
        Assert.Equal([("SAVGAMA.DAT", "CHRDATA1", "ALDO"), ("SAVGAMA.DAT", "CHRDATA2", null)],
            por.Select(m => (Path.GetFileName(m.SaveFile), m.Stem, m.Name)));
        var cotab = CharacterExport.SaveMembers(CotabCharacterCodec.FormatId, dir);
        Assert.Equal([("savgamb.dat", "CHRDATB1", "KARA")], cotab.Select(m => (Path.GetFileName(m.SaveFile), m.Stem, (string?)m.Name)));

        // replacing a member: under the save's own name, its item file now stale (the new character has none)
        var plan = CharacterExport.Plan(Por("BRIN", 0, 0), PorCharacterCodec.FormatId, ExportKind.Save, dir, por[0].Stem);
        Assert.Equal([Path.Combine(dir, "CHRDATA1.SAV"), Path.Combine(dir, "CHRDATA1.ITM")], plan.Existing);
        CharacterExport.Write(plan, true);
        Assert.Equal("BRIN", CharacterExport.SaveMembers(PorCharacterCodec.FormatId, dir)[0].Name);
        Assert.False(File.Exists(Path.Combine(dir, "CHRDATA1.ITM")));
    }

    [Fact]
    public void Existing_files_stop_a_plain_write_and_an_overwrite_replaces_them_and_removes_stale_side_files()
    {
        var dir = CharacterManagerTests.TempDir();
        var old = Por("ZORA", 2, 1);
        CharacterExport.Write(CharacterExport.Plan(old, PorCharacterCodec.FormatId, ExportKind.Roster, dir), false);
        File.Move(Path.Combine(dir, "ZORA.CHA"), Path.Combine(dir, "zora.cha")); // a copy in lower case

        var now = Por("ZORA", 1, 0);                                              // fewer items, no effects
        var plan = CharacterExport.Plan(now, PorCharacterCodec.FormatId, ExportKind.Roster, dir);
        Assert.True(plan.Overwrites);
        Assert.Equal([Path.Combine(dir, "zora.cha"), Path.Combine(dir, "ZORA.ITM"), Path.Combine(dir, "ZORA.SPC")], plan.Existing);
        Assert.Equal([Path.Combine(dir, "ZORA.SPC")], plan.Stale);

        var before = Directory.GetFiles(dir).Order().Select(File.ReadAllBytes).ToList();
        Assert.Throws<IOException>(() => CharacterExport.Write(plan, false));     // nothing written
        Assert.Equal(before, Directory.GetFiles(dir).Order().Select(File.ReadAllBytes).ToList());

        CharacterExport.Write(plan, true);
        Assert.Equal(["CHARLIST.TXT", "ZORA.ITM", "zora.cha"], Directory.GetFiles(dir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("ZORA\r\n", File.ReadAllText(Path.Combine(dir, "CHARLIST.TXT")));   // listed once
        var back = PorCharacterFiles.Read(Path.Combine(dir, "zora.cha"));
        Assert.Equal(new PorCharacterCodec().Encode(now).Record, back.Record);
        Assert.Single(back.Items);
        Assert.Empty(back.Effects);

        // a stale side file alone (no record) also stops a plain write
        var lone = CharacterManagerTests.TempDir();
        File.WriteAllBytes(Path.Combine(lone, "ZORA.SPC"), new byte[PorCharacterCodec.EffectSize]);
        Assert.Throws<IOException>(() => CharacterExport.Write(CharacterExport.Plan(now, PorCharacterCodec.FormatId, ExportKind.Roster, lone), false));
    }
}
