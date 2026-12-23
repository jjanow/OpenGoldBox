using System.Buffers.Binary;
using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// <c>SAVGAMx.DAT</c> of Secret of the Silver Blades DOS v1.3 (docs/re/sotsb-save.md; 5,469 bytes; writer
/// <c>tpov_00f8:2fab</c>, loader <c>tpov_00f8:2813</c>): Curse's layout without the script area. The disk byte, the
/// three 16-bit VM areas in the file's order ($4B00, $7C00, $7A00), the party position, the two mode bytes, the three
/// wall-set slots, the party size and the eight member stems. No script bytes: the area loop reloads script $4BF2 by
/// id (<see cref="EclProfile.ScriptBytesSaved"/> is false). <see cref="ApplyTo(EclVm, Func{string, byte[]?})"/> puts
/// it into the VM as the loader does.
/// </summary>
public sealed class SotsbSaveGame
{
    public const int Size = 5469, RecordFileSize = 0x1B7, ItemFileRecordSize = 0x43;
    public const int OffDisk = 0, Off4B00 = 1, Off7C00 = 2049, Off7A00 = 4097,
        OffPosition = 5121, OffPreviousMode = 5126, OffMode = 5127, OffWallSets = 5128, WallSetsSize = 12,
        OffPartySize = 5140, OffNames = 5141;

    /// <summary>The member files' extensions (loader <c>tpov_00f8:1ceb</c>: the unit's strings :2809, :1ce1, :1ce6;
    /// the roster record's <c>.WHO</c> is :0c24).</summary>
    public const string RecordExtension = ".SAV", ItemExtension = ".STF", EffectExtension = ".SFX", RosterExtension = ".WHO";

    /// <summary>The item record's type byte that marks a container (<c>tpov_00f8:1ceb</c>, <c>:0da0</c>: +0x2E = 0x49):
    /// its +0x39 records follow it in the file, chained at +0x3F in memory: the bundle of scrolls (<c>tpov_0113:6440</c>, s157).</summary>
    public const byte ContainerType = 0x49;

    /// <summary>
    /// A word cell stored as the program stores it (straight into DS:67C6 / 67CA / 67CE + offset), not through the
    /// ECL writer: no side effects (an ECL write of $7F12 sets the disk from it, one of $4BE6 the game modes).
    /// </summary>
    public static void Store(EclMemory m, int address, ushort value)
    {
        switch (address)
        {
            case >= 0x4B00 and <= 0x4EFF: m.Cells4900[address - 0x4B00] = value; break;
            case >= 0x7C00 and <= 0x7FFF: m.Cells6B00[address - 0x7C00] = value; break;
            case >= 0x7A00 and <= 0x7BFF: m.Cells9700[address - 0x7A00] = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not a saved word cell");
        }
    }

    /// <summary>A word cell as the program reads it (<see cref="Store"/>'s counterpart).</summary>
    public static ushort Stored(EclMemory m, int address) => address switch
    {
        >= 0x4B00 and <= 0x4EFF => m.Cells4900[address - 0x4B00],
        >= 0x7C00 and <= 0x7FFF => m.Cells6B00[address - 0x7C00],
        >= 0x7A00 and <= 0x7BFF => m.Cells9700[address - 0x7A00],
        _ => throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not a saved word cell"),
    };

    /// <summary>The file offset of a saved region by its profile name (<c>ecl-sotsb-1.3</c>: 4B00, 7A00, 7C00). The
    /// file's order is not the profile's: $7C00 comes before $7A00 (writer: DS:67C6, 67CA, 67CE).</summary>
    public static int RegionOffset(string name) => name switch
    {
        "4B00" => Off4B00,
        "7C00" => Off7C00,
        "7A00" => Off7A00,
        _ => throw new FormatException($"region {name} is not in SotSB's save"),
    };

    /// <summary>The byte count of a saved region in the file.</summary>
    public static int RegionSize(string name) => name switch
    {
        "4B00" or "7C00" => 0x800,
        "7A00" => 0x400,
        _ => throw new FormatException($"region {name} is not in SotSB's save"),
    };

    private readonly byte[] _data;

    public SotsbSaveGame(byte[] data)
    {
        if (data.Length != Size)
            throw new FormatException($"SotSB save game is {data.Length} bytes, expected {Size}");
        _data = data;
    }

    public static SotsbSaveGame Open(string path) => new(File.ReadAllBytes(path));

    /// <summary>Byte 0: DS:7420, the disk digit (the writer copies it into $7F12 first; the loader takes the disk from $7F12).</summary>
    public byte Disk => _data[OffDisk];

    /// <summary>A word cell of one of the three word areas.</summary>
    public ushort Cell(int address)
    {
        int off = address switch
        {
            >= 0x4B00 and <= 0x4EFF => Off4B00 + 2 * (address - 0x4B00),
            >= 0x7A00 and <= 0x7BFF => Off7A00 + 2 * (address - 0x7A00),
            >= 0x7C00 and <= 0x7FFF => Off7C00 + 2 * (address - 0x7C00),
            _ => throw new ArgumentOutOfRangeException(nameof(address), $"${address:X4} is not a saved word cell"),
        };
        return BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(off));
    }

    /// <summary>The bytes of a saved region as the file holds them.</summary>
    public byte[] Region(string name) => _data[RegionOffset(name)..(RegionOffset(name) + RegionSize(name))];

    /// <summary>
    /// $4BF2, the script the area loop runs (low byte, as Curse's). 0 = a new game: the loop starts script 17 on disk 2
    /// (3 on disk 1 in the demo); the shipped save is one. Otherwise the loop loads this id from the disk $7F12 gave.
    /// </summary>
    public int ScriptId => Cell(0x4BF2) & 0xFF;

    /// <summary>$4BC5, the map loaded (a script may keep its caller's map, so not the script id).</summary>
    public int MapId => Cell(0x4BC5) & 0xFF;

    /// <summary>$7F12, the disk the loader makes current (DS:7420 := low byte, <c>tpov_00f8:2d46</c>).</summary>
    public int DiskCell => Cell(0x7F12) & 0xFF;

    /// <summary>The five position bytes DS:89D7..89DB: x, y, facing, wall ahead, event byte.</summary>
    public ReadOnlySpan<byte> Position => _data.AsSpan(OffPosition, 5);

    /// <summary>Byte 5126: DS:67E8, the previous game mode (the loader then sets DS:67E8 := the saved DS:67E7, so this
    /// byte is read but has no effect).</summary>
    public byte PreviousMode => _data[OffPreviousMode];

    /// <summary>Byte 5127: DS:67E7, the game mode when saved (the loader clears it after the reloads).</summary>
    public byte Mode => _data[OffMode];

    /// <summary>The three wall-set slots DS:89DC + 4(k−1) (s16 WALLDEF id, s16 symbol slot), k = 1..3; id −1 = empty.</summary>
    public IReadOnlyList<(short Id, short Slot)> WallSets =>
        [.. Enumerable.Range(0, 3).Select(k => (
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k)),
            BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(OffWallSets + 4 * k + 2))))];

    /// <summary>Byte 5140: the member count the writer counted along the party list.</summary>
    public byte PartySize => _data[OffPartySize];

    /// <summary>The 328 bytes of the eight string[40] stem slots, as written (stack leftovers after each stem).</summary>
    public byte[] NameSlots => _data[OffNames..Size];

    /// <summary>The members' file stems (<c>CHRDATxn</c>), in party order.</summary>
    public IReadOnlyList<string> PartyFileStems =>
        [.. Enumerable.Range(0, Math.Min((int)PartySize, 8))
            .Select(i => OffNames + 41 * i)
            .Select(p => Encoding.ASCII.GetString(_data, p + 1, Math.Min((int)_data[p], 40)))];

    /// <summary>
    /// Fills the VM memory as the loader <c>tpov_00f8:2813</c> leaves it: the three word areas as saved (the script
    /// area is not touched: the area loop reloads it), the position DS:89D7–89DB, DS:67E8 = the saved DS:67E7 and
    /// DS:67E7 = 0 (the last two stores), the disk DS:7420 = $7F12's low byte (<c>:2d46</c>; the writer copied the disk
    /// byte there, so it equals <see cref="Disk"/> in every save the program writes), the game speed DS:67D6 = $4BFC's
    /// low byte (<see cref="EclMemory.GameSpeed"/>; <c>:2b90</c>) and $7F3E = 0 (<c>:2b9b</c>, counted up per member by
    /// <see cref="ApplyTo(EclVm, Func{string, byte[]?})"/>).
    /// </summary>
    public void ApplyTo(EclMemory memory)
    {
        for (int i = 0; i < 1024; i++)
            memory.Cells4900[i] = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(Off4B00 + 2 * i));
        for (int i = 0; i < 1024; i++)
            memory.Cells6B00[i] = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(Off7C00 + 2 * i));
        for (int i = 0; i < 512; i++)
            memory.Cells9700[i] = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(Off7A00 + 2 * i));
        var p = Position;
        memory.Position.X = p[0];
        memory.Position.Y = p[1];
        memory.Position.Facing = p[2];
        memory.Position.WallAhead = p[3];
        memory.Position.EventByte = p[4];
        memory.GameSpeed = (byte)Cell(0x4BFC); // DS:67D6 (sotsb-party.md section 4: the demo sets it to 9)
        Store(memory, 0x7F3E, 0);
        memory.Disk = (byte)DiskCell;
        memory.PreviousGameMode = Mode;
        memory.GameMode = 0;
    }

    /// <summary>
    /// The loader into the VM (<c>tpov_00f8:2813</c>): memory as <see cref="ApplyTo(EclMemory)"/>, then per name slot
    /// the member whose <c>&lt;stem&gt;.SAV</c> <paramref name="readFile"/> finds (file name → bytes, null when absent; a
    /// missing one is skipped, as the loader tests the file first) through LoadChar (<see cref="LoadChar"/>) and the
    /// join <c>tpov_00f8:2676</c> (<see cref="Join"/>, $7F3E + 1). The current script is $4BF2 on the disk; the area
    /// loop (<see cref="EclVm.RunLoadedGame"/>) loads it by id. After the members: the roster files
    /// <c>tpov_00f8:0c33</c> erases (<see cref="SotsbLoadResult.ErasedFiles"/>, a host file operation), the combat icons
    /// (<c>tpov_00f8:09ca(1)</c> for 0xFF &lt; 0x80, else <c>tpov_0195:01cf(0x155, 0x12B, "CPIC")</c>: display), the
    /// disk DS:7420, then the map and wall sets (<see cref="Load"/>).
    /// </summary>
    public SotsbLoadResult ApplyTo(EclVm vm, Func<string, byte[]?> readFile)
    {
        var m = vm.Memory;
        ApplyTo(m);
        var party = new EclParty();
        bool missingRecalc = false;
        foreach (var stem in PartyFileStems)
        {
            if (readFile(stem + RecordExtension) is not { } sav)
                continue;
            var c = LoadChar(vm, sav, readFile(stem + ItemExtension), readFile(stem + EffectExtension), ref missingRecalc);
            Join(vm, party, c, ref missingRecalc);
        }
        if (missingRecalc)
            vm.Diagnostics.Add("load: LoadChar's recalculations (tpov_0151:2141, tpov_0164:0366) not wired (SotSB's program needed); the records keep their file bytes");
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1; // DS:7D38 := the list head (:2d39)
        m.Party = party;
        vm.SetCurrentScript(ScriptId, m.Disk);
        var erased = party.Members.SelectMany(c => (string[])[RosterExtension, ItemExtension, EffectExtension],
            (c, ext) => RosterStem(c.Name) + ext).ToList();
        // DS:67EB / 67ED: Curse's pictures-on / animation-on bytes (DS:4FD7 / 4FD8), kept in the same memory cells
        m.CotabPicturesOn = (byte)(Cell(0x4BFF) >> 1);
        m.CotabAnimationOn = (byte)(Cell(0x4BFF) & 1);
        return Load(Cell(0x4BE6)) with
        {
            ErasedFiles = erased,
            Ds67EB = (byte)(Cell(0x4BFF) >> 1),
            Ds67ED = (byte)(Cell(0x4BFF) & 1),
            Ds67D6 = (byte)Cell(0x4BFC),
        };
    }

    /// <summary>
    /// LoadChar <c>tpov_00f8:1ceb</c> in SotSB mode (DS:8DBA = 1, set by the loader and the writer; DS:8DBA = 0 is the
    /// import of a Curse record, <see cref="LoadCurseChar"/>): the 439-byte record, then:
    /// <list type="bullet">
    /// <item>0x6D := 1 when 0x114 ≥ 1 (signed), or when 0x101 = 3 and <see cref="LevelTest"/> holds (<c>:1dd9</c>–<c>:1dfd</c>);</item>
    /// <item>the record's list pointers zeroed: 0x161 items, 0xFB effects, 0x1A1 (an unnamed list pointer), 0x19D next;</item>
    /// <item>the items from <c>.STF</c> (67-byte records; each one's +0x2A next pointer zeroed; a container,
    /// +0x2E = <see cref="ContainerType"/>, takes the +0x39 records after it as its contents, their +0x3F chain ending
    /// zeroed): here each container's contents stay appended to its record, as the file holds them;</item>
    /// <item>the effects from <c>.SFX</c> (9-byte records, +5 next pointer zeroed);</item>
    /// <item><c>tpov_0151:2141</c> then <c>tpov_0164:0366</c> (<see cref="EclVm.SotsbLoadRecalc"/>, else
    /// <see cref="EclVm.SotsbStatRecalc"/> and <see cref="EclVm.SotsbClassRecalc"/>; without them the record keeps its
    /// file bytes and <paramref name="recalcMissing"/> is set).</item>
    /// </list>
    /// </summary>
    public static EclCharacter LoadChar(EclVm vm, byte[] record, byte[]? items, byte[]? effects, ref bool recalcMissing)
    {
        var c = new EclCharacter([.. record], EclProfiles.Sotsb13.RecordSize);
        var r = c.Record;
        if ((sbyte)r[0x114] >= 1 || (r[0x101] == 3 && LevelTest(r)))
            r[0x6D] = 1;
        foreach (int o in (int[])[0x161, 0x163, 0xFB, 0xFD, 0x1A1, 0x1A3, 0x19D, 0x19F])
            r.AsSpan(o, 2).Clear();
        if (items is not null)
            c.Items.AddRange(ReadItems(items));
        return LoadCharEnd(vm, c, effects, ref recalcMissing);
    }

    /// <summary>
    /// LoadChar <c>tpov_00f8:1ceb</c> with DS:8DBA = 0 (Add's Curse source): the record cleared, its list pointers
    /// zeroed, the 0x1A6-byte <c>.GUY</c> <paramref name="guy"/> imported (<see cref="Core.Game.SotsbCurseImport"/>,
    /// <paramref name="ds"/> the program's data segment); a ranger (0x115 ≥ 1, or 0x101 = 4 and
    /// <see cref="LevelTest"/>) gets effect 0x69, a paladin (0x114 ≥ 1, or 0x101 = 3 and the test) 0x6D := 1 and effect 8
    /// (<c>tpov_0145:1235(0, 0xFF, 0, id)</c>). No items (<c>.STF</c> is read only with DS:8DBA = 1); the effects of
    /// <c>STEM.SFX</c> when that file is there (Curse writes <c>.FX</c>), then the two recalculations, as
    /// <see cref="LoadChar"/>.
    /// </summary>
    public static EclCharacter LoadCurseChar(EclVm vm, byte[] guy, ReadOnlySpan<byte> ds, byte[]? effects, ref bool recalcMissing)
    {
        var c = new EclCharacter(Core.Game.SotsbCurseImport.Import(guy, ds), EclProfiles.Sotsb13.RecordSize);
        var r = c.Record;
        if ((sbyte)r[0x115] >= 1 || (r[0x101] == 4 && LevelTest(r)))
            Core.Game.EffectHandlers.AddEffect(c, 0x69, 0, 0xFF, false);
        if ((sbyte)r[0x114] >= 1 || (r[0x101] == 3 && LevelTest(r)))
        {
            r[0x6D] = 1;
            Core.Game.EffectHandlers.AddEffect(c, 8, 0, 0xFF, false);
        }
        return LoadCharEnd(vm, c, effects, ref recalcMissing);
    }

    private static EclCharacter LoadCharEnd(EclVm vm, EclCharacter c, byte[]? effects, ref bool recalcMissing)
    {
        if (effects is not null)
            foreach (var e in effects.Chunk(EclCharacter.EffectRecordSize).Where(x => x.Length == EclCharacter.EffectRecordSize))
            {
                e.AsSpan(5, 4).Clear();
                c.Effects.Add(e);
            }
        GoldBox.Core.Game.EffectHandlers.RestoreLostMind(c); // before the class pass, which gives spells by Intelligence
        if (vm.SotsbLoadRecalc is { } load)
        {
            load(c);
            return c;
        }
        if (vm.SotsbStatRecalc is { } stat)
            stat(c);
        else
            recalcMissing = true;
        if (vm.SotsbClassRecalc is { } cls)
            cls(c);
        else
            recalcMissing = true;
        return c;
    }

    /// <summary>
    /// The <c>.STF</c> list as LoadChar reads it: 67-byte records while a whole one is left; a container's
    /// (+0x2E = 0x49) +0x39 contents are read right after it without a length test (a short read leaves them as the
    /// buffer was, a damaged file only; here: what is left). Each top-level item keeps its contents appended; +0x2A of each top-level
    /// item and +0x3F of a container and its contents are zeroed (the in-memory chains).
    /// </summary>
    public static List<byte[]> ReadItems(byte[] file)
    {
        var list = new List<byte[]>();
        int at = 0;
        while (at + ItemFileRecordSize <= file.Length)
        {
            int start = at;
            at += ItemFileRecordSize;
            int n = file[start + 0x2E] == ContainerType ? file[start + 0x39] : 0;
            int end = Math.Min(file.Length, at + n * ItemFileRecordSize);
            at = end;
            var item = file[start..end];
            item.AsSpan(0x2A, 4).Clear();
            if (file[start + 0x2E] == ContainerType)
                for (int k = 0; k + ItemFileRecordSize <= item.Length; k += ItemFileRecordSize)
                    item.AsSpan(k + 0x3F, 4).Clear();
            list.Add(item);
        }
        return list;
    }

    /// <summary>
    /// <c>tpov_0164:0d6b</c>: 0xEF (signed) below <c>tpov_0164:0cf9</c>'s value, which is, when 0x6B = 6, the first
    /// non-zero of the class levels 0x111–0x116 (0x117 when all six are 0), else 0. Named (s173): race 6 = human,
    /// 0x111.. the current class levels, 0xEF the level at the class change: a dual-class human whose new class has passed
    /// the old one.
    /// </summary>
    public static bool LevelTest(byte[] r)
    {
        sbyte v = 0;
        if (r[0x6B] == 6)
        {
            int i = 0;
            while (i < 6 && r[0x111 + i] == 0)
                i++;
            v = (sbyte)r[0x111 + i];
        }
        return (sbyte)r[0xEF] < v;
    }

    /// <summary>
    /// <c>tpov_00f8:2676</c> (the loader's and ADDNPC's join): 0x155 := 0xFF, the record appended and made current, its
    /// icon slot 0x155 = the lowest of 0..7 no member holds, $7F3E + 1, and <c>tpov_0164:0366</c> again when 0xFF ≥ 0x80
    /// (<see cref="EclVm.SotsbClassRecalc"/>).
    /// </summary>
    public static void Join(EclVm vm, EclParty party, EclCharacter c, ref bool recalcMissing)
    {
        c[0x155] = 0xFF;
        var used = party.Members.Select(m => (int)m[0x155]).Where(x => x < 8).ToHashSet();
        byte slot = 0;
        while (slot < 8 && used.Contains(slot))
            slot++;
        c[0x155] = slot;
        party.Members.Add(c);
        party.CurrentIndex = party.Members.Count - 1;
        Store(vm.Memory, 0x7F3E, (ushort)(Stored(vm.Memory, 0x7F3E) + 1));
        if (c[0xFF] >= 0x80)
        {
            if (vm.SotsbClassRecalc is { } cls)
                cls(c);
            else
                recalcMissing = true;
        }
    }

    /// <summary>The roster file stem of a name (root:6a4a, as Curse's root:61ea: space and <c>. * , ? / \ : ; |</c>
    /// removed, eight characters kept, upper case); SotSB's re-read s160: the same (DS:0B36).</summary>
    public static string RosterStem(string name) => Cotab.CotabSaveGame.RosterStem(name);

    /// <summary>
    /// The Amiga's roster file stem (<c>h0:1714a</c>, read s169 in <c>sotsbamiga10</c>): each of the 17 characters of the
    /// table A4 −0x7034 (space and <c>= + &lt; &gt; " [ ] . * , ? / \ : ; |</c>: DOS's ten and seven more) removed in
    /// turn (<c>h0:17122</c>), the string cut to eight characters, then upper case (<c>h0:458fe</c>, a-z only). The
    /// writer <c>h0:272ce</c> takes it of the character's name (h0:272f0) and of a typed new file name (h0:273c0).
    /// </summary>
    public static string AmigaRosterStem(string name)
    {
        var t = new string([.. name.Where(ch => !AmigaStemDrops.Contains(ch))]);
        t = t.Length > 8 ? t[..8] : t;
        return new string([.. t.Select(ch => ch is >= 'a' and <= 'z' ? (char)(ch - 0x20) : ch)]);
    }

    /// <summary>The Amiga stem filter's table (A4 −0x7034, 17 characters).</summary>
    public const string AmigaStemDrops = " =+<>\"[].*,?/\\:;|";

    /// <summary>
    /// The main menu's Load as the program does it: <see cref="ApplyTo(EclVm, Func{string, byte[]?})"/>, then
    /// <see cref="EclVm.RunLoadedGame"/> (the area loop's entry, which reloads script $4BF2 by id). The caller loads
    /// the map and wall sets <see cref="SotsbLoadResult"/> names before the vectors need them.
    /// </summary>
    public (SotsbLoadResult Load, EclRunResult Run) LoadGame(EclVm vm, Func<string, byte[]?> readFile, int maxSteps = 100_000)
    {
        var load = ApplyTo(vm, readFile);
        return (load, vm.RunLoadedGame(maxSteps));
    }

    /// <summary>
    /// What the loader reads after the memory (<c>tpov_00f8:2d52</c>–<c>:2dc5</c>), from the saved view flag $4BE6: with
    /// $4BE6 = 0, BIGPIC 121 only (<c>tpov_0178:08a2(0x79)</c>); else the map $4BC5 (<c>tpov_017e:130a</c>) when DS:89DC
    /// (the first wall-set slot's id) is above 0, and each wall-set slot whose id is above 0
    /// (<c>tpov_017e:101b(id, slot)</c>). Unlike Curse's loader there is no test of the saved game mode.
    /// </summary>
    public SotsbLoadResult Load(int viewFlag) => new(
        ReadsMap: viewFlag != 0 && WallSets[0].Id > 0,
        WallSetLoads: viewFlag != 0 ? [.. WallSets.Where(w => w.Id > 0)] : [],
        BigPicture121: viewFlag == 0);

    /// <summary>
    /// The save writer <c>tpov_00f8:2fab</c> after its slot menu and room test: first $4BFC = DS:67D6
    /// (<see cref="EclMemory.GameSpeed"/>), $4BFF = DS:67EB × 2 + DS:67ED (<paramref name="ds67EB"/>,
    /// <paramref name="ds67ED"/>: pictures and animation on) and $7F12 = the disk byte DS:7420, written into
    /// <paramref name="m"/>; then the file: the disk byte, $4B00, $7C00, $7A00, the position DS:89D7, DS:67E8
    /// (<see cref="EclMemory.PreviousGameMode"/>), DS:67E7 (<see cref="EclMemory.GameMode"/>), the three wall-set slots
    /// (<paramref name="wallSets"/>), the member count and one string[40] per member, "CHRDAT" + letter + Str(n) (the
    /// stack buffer's leftovers are written as 0 here). Then per member <c>tpov_00f8:0da0(stem, record)</c>
    /// (<see cref="MemberFiles"/>) and <c>tpov_00f8:0c33</c>, the roster erase (<see cref="SotsbSaveFiles.ErasedFiles"/>).
    /// </summary>
    public static SotsbSaveFiles Build(EclMemory m, EclParty party, char letter, byte ds67EB, byte ds67ED,
        IReadOnlyList<(short Id, short Slot)> wallSets)
    {
        if (wallSets.Count != 3)
            throw new ArgumentException("three wall-set slots", nameof(wallSets));
        letter = char.ToUpperInvariant(letter);
        Store(m, 0x4BFC, m.GameSpeed);
        Store(m, 0x4BFF, (ushort)(ds67EB * 2 + ds67ED));
        Store(m, 0x7F12, m.Disk); // the raw word: an ECL write of $7F12 would change the disk (OVR 0x9EC6)
        var d = new byte[Size];
        d[OffDisk] = m.Disk;
        for (int i = 0; i < 1024; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(Off4B00 + 2 * i), m.Cells4900[i]);
        for (int i = 0; i < 1024; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(Off7C00 + 2 * i), m.Cells6B00[i]);
        for (int i = 0; i < 512; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(Off7A00 + 2 * i), m.Cells9700[i]);
        var p = m.Position;
        d[OffPosition] = p.X;
        d[OffPosition + 1] = p.Y;
        d[OffPosition + 2] = p.Facing;
        d[OffPosition + 3] = p.WallAhead;
        d[OffPosition + 4] = p.EventByte;
        d[OffPreviousMode] = m.PreviousGameMode;
        d[OffMode] = m.GameMode;
        for (int k = 0; k < 3; k++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(OffWallSets + 4 * k), wallSets[k].Id);
            BinaryPrimitives.WriteInt16LittleEndian(d.AsSpan(OffWallSets + 4 * k + 2), wallSets[k].Slot);
        }
        int n = Math.Min(party.Members.Count, 8);
        d[OffPartySize] = (byte)n;
        var files = new List<(string Name, byte[] Bytes)>();
        var erased = new List<string>();
        for (int k = 0; k < n; k++)
        {
            string stem = Stem(letter, k + 1);
            int at = OffNames + 41 * k;
            d[at] = (byte)stem.Length;
            Encoding.ASCII.GetBytes(stem).CopyTo(d, at + 1);
            var c = party.Members[k];
            files.AddRange(MemberFiles(stem, c));
            erased.AddRange(((string[])[RosterExtension, ItemExtension, EffectExtension]).Select(ext => RosterStem(c.Name) + ext));
        }
        return new SotsbSaveFiles(FileName(letter), d, files, erased);
    }

    /// <summary>
    /// <c>tpov_00f8:0da0(stem, record)</c> with a stem: <c>stem.SAV</c> = the 439-byte record, <c>stem.STF</c> = the
    /// items (67 bytes each, a container followed by its contents) and <c>stem.SFX</c> = the effects (9 bytes each); the
    /// side file of an empty list is erased and not written (absent = none).
    /// </summary>
    public static IReadOnlyList<(string Name, byte[] Bytes)> MemberFiles(string stem, EclCharacter c)
    {
        var list = new List<(string, byte[])> { (stem + RecordExtension, [.. c.Record]) };
        if (c.Items.Count > 0)
            list.Add((stem + ItemExtension, [.. c.Items.SelectMany(r => r)]));
        if (c.Effects.Count > 0)
            list.Add((stem + EffectExtension, [.. c.Effects.SelectMany(r => r)]));
        return list;
    }

    /// <summary>The save file name of a slot (<c>SAVGAM&lt;letter&gt;.DAT</c>; the loader offers A..J).</summary>
    public static string FileName(char letter) => $"SAVGAM{char.ToUpperInvariant(letter)}.DAT";

    /// <summary>The file stem of member <paramref name="n"/> (1-based) of slot <paramref name="letter"/>: "CHRDAT" + letter + Str(n).</summary>
    public static string Stem(char letter, int n) => $"CHRDAT{char.ToUpperInvariant(letter)}{n}";
}

/// <summary>What SotSB's save writer wrote (<see cref="SotsbSaveGame.Build"/>).</summary>
public sealed record SotsbSaveFiles(string SaveName, byte[] Savgam, IReadOnlyList<(string Name, byte[] Bytes)> Files,
    IReadOnlyList<string> ErasedFiles)
{
    /// <summary>A reader of the written files by name (any case).</summary>
    public byte[]? Read(string name) =>
        string.Equals(name, SaveName, StringComparison.OrdinalIgnoreCase) ? Savgam
        : Files.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)).Bytes;
}

/// <summary>What SotSB's loader reads from the game files after the memory (<see cref="SotsbSaveGame.Load"/>).</summary>
/// <param name="ReadsMap">The map $4BC5 is read (<c>tpov_017e:130a</c>).</param>
/// <param name="WallSetLoads">The wall-set slots loaded (<c>tpov_017e:101b(id, slot)</c>), in slot order.</param>
/// <param name="BigPicture121">$4BE6 = 0: BIGPIC 121 is loaded instead (<c>tpov_0178:08a2(0x79)</c>).</param>
public sealed record SotsbLoadResult(bool ReadsMap, IReadOnlyList<(short Id, short Slot)> WallSetLoads, bool BigPicture121)
{
    /// <summary>The members' roster files the loader erases when present (<c>tpov_00f8:0c33</c>: stem + <c>.WHO</c>,
    /// <c>.STF</c>, <c>.SFX</c>, in party order); the host deletes them.</summary>
    public IReadOnlyList<string> ErasedFiles { get; init; } = [];

    /// <summary>DS:67EB = $4BFF shr 1, pictures on, and DS:67ED = $4BFF and 1, animation on (<c>tpov_00f8:2b6e</c>–
    /// <c>:2b89</c>; also put in <see cref="EclMemory.CotabPicturesOn"/> / <see cref="EclMemory.CotabAnimationOn"/>):
    /// Curse's DS:4FD7 / 4FD8. 1 at start-up (<c>tpov_00a1:0513</c>), kept by the new game, both set to 1 by camp Alter
    /// (<c>tpov_00e1:2054</c>, which has no Pics choice); only the save reads DS:67EB, the PIC loader
    /// <c>tpov_0178:00ec</c> reads DS:67ED (0: the first frame only). DS:67D6 = $4BFC's low byte, the game speed (also
    /// put in <see cref="EclMemory.GameSpeed"/>).</summary>
    public byte Ds67EB { get; init; }
    public byte Ds67ED { get; init; }
    public byte Ds67D6 { get; init; }
}
