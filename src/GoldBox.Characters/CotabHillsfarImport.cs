using System.Buffers.Binary;
using System.Text;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds v1.3's import of a Hillsfar character (party menu, Add, Hillsfar; LoadChar
/// <c>tpov_00a1:22a0</c> in mode 2), ported whole from docs/re/hillsfar-import.md and matched byte for byte against
/// the files Curse wrote in DOSBox-X (tests/fixtures-private/hillsfar; the stale far pointers and, for a new
/// character, the random byte 0x126 aside).
/// <para>
/// The 188-byte <c>.HIL</c> record is merged into the Curse roster character (<c>.GUY</c>) or Pool of Radiance
/// character (<c>.CHA</c>, converted first as <see cref="CotabPorImport"/>) whose stored name equals the Hillsfar name
/// (merge <c>tpov_00a1:1f35</c>), or makes a new character; either way the result is trained silently
/// (<c>tpov_00a7:4d07</c>) from level 1 in the classes Hillsfar marks, as far as its experience reaches.
/// </para>
/// <para>
/// Original bugs fixed by default (docs/re/original-bugs.md), each off in <see cref="Options.Faithful"/>: the Strength
/// slip and the thief-skill residue of the PoR import, the <c>.SWG</c> items lost when Hillsfar items are made, and
/// the racial effects a <c>.CHA</c> merge loses. A character that is not okay is refused (the program loops for ever).
/// </para>
/// </summary>
public static class CotabHillsfarImport
{
    public const int HilSize = 188, Size = CotabCharacterCodec.RecordSize;

    /// <summary>The fix ids <see cref="Options"/> names.</summary>
    public const string LostItemsFix = "hillsfar-lost-items", RacialEffectsFix = "hillsfar-racial-effects";

    private const int ClassBit = 0x3EAA, ConHpLevels = 0x3EBB, ConHp = 0x4281, IconColors = 0x3EC2, HilClass = 0x051A,
        CoinValue = 0x0CA4;

    public sealed record Options
    {
        /// <summary>A <c>.CHA</c> merge: skip the PoR conversion's Strength slip (the program: off).</summary>
        public bool FixStrength { get; init; } = true;
        /// <summary>The thief skills' never-set bonus: 0 fixed, 7 as the program.</summary>
        public int ThiefResidue { get; init; }
        /// <summary>A <c>.GUY</c> merge that made Hillsfar items keeps the character's own items too (the program loses
        /// them).</summary>
        public bool KeepItems { get; init; } = true;
        /// <summary>A <c>.CHA</c> merge keeps the PoR character's racial effects (the program reads no effect
        /// file there).</summary>
        public bool KeepRacialEffects { get; init; } = true;
        /// <summary>The load recalculation's other fixes (lane K's <see cref="CotabPorImport.LoadFixes"/>; its thief
        /// residue is replaced by <see cref="ThiefResidue"/>).</summary>
        public CotabPorImport.LoadFixes Load { get; init; } = CotabPorImport.LoadFixes.Fixed;
        /// <summary>A new character's random byte 0x126 (the program: Random(256)); null draws one.</summary>
        public int? RandomId { get; init; }
        /// <summary>The icon order byte 0x143 the join gives (the first free slot), or null to leave it.</summary>
        public int? IconOrder { get; init; }

        public static Options Faithful { get; } = new()
        {
            FixStrength = false, ThiefResidue = 7, KeepItems = false, KeepRacialEffects = false,
            Load = CotabPorImport.LoadFixes.Faithful,
        };
    }

    /// <summary>Which way the program took: merged into a Curse <c>.GUY</c>, into a PoR <c>.CHA</c>, or new.</summary>
    public enum ImportPath { Guy, Cha, New }

    public sealed record Result(NativeCharacter Character, ImportPath Path, List<string> Notes);

    // ---- the .HIL record --------------------------------------------------------------------------------------

    /// <summary>The name (the C string at 4, as the 15-character name the program compares and stores).</summary>
    public static string Name(byte[] h)
    {
        int n = 0;
        while (n < 16 && 4 + n < h.Length && h[4 + n] != 0)
            n++;
        return Encoding.Latin1.GetString(h, 4, Math.Min(n, 15));
    }

    /// <summary>The Curse class the Hillsfar class nibble (byte 0x35, low four bits) maps to (DS:051A).</summary>
    public static int CotabClass(byte[] h, CotabProgram prog) => prog.At(HilClass + (h[0x35] & 0xF));

    private static int S32(byte[] b, int o) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(o));

    private static int U16(byte[] b, int o) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o));

    private static void W16(byte[] b, int o, int v) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(o), (ushort)v);

    private static int ProgS32(CotabProgram p, int o) =>
        p.At(o) | p.At(o + 1) << 8 | p.At(o + 2) << 16 | p.At(o + 3) << 24;

    private static sbyte S8(byte b) => (sbyte)b;

    /// <summary>The <c>.HIL</c> files Curse's Add list shows in <paramref name="dir"/> (exactly 188 bytes, any case,
    /// by file name) with their names.</summary>
    public static List<(string File, string Name)> FolderFiles(string dir) =>
    [
        .. Directory.EnumerateFiles(dir)
            .Where(f => f.EndsWith(".hil", StringComparison.OrdinalIgnoreCase) && new FileInfo(f).Length == HilSize)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(f => (f, Name(File.ReadAllBytes(f)))),
    ];

    // ---- the import ---------------------------------------------------------------------------------------------

    /// <summary>
    /// The program's own lookup in the <c>.HIL</c>'s folder (its save folder): a <c>*.GUY</c>, then a <c>*.CHA</c>,
    /// whose stored name equals the Hillsfar name selects the merge, and the file merged is the one named like the
    /// <c>.HIL</c> (<c>tpov_00a1:13ae</c>); items and effects come from the side files named after the result's
    /// cleaned name.
    /// </summary>
    public static Result FromFolder(string hilPath, CotabProgram prog, Options? options = null)
    {
        var o = options ?? new Options();
        var h = File.ReadAllBytes(hilPath);
        var notes = new List<string>();
        if (h.Length != HilSize)
            notes.Add($"the file is {h.Length} bytes; Curse lists only files of exactly {HilSize}");
        Array.Resize(ref h, HilSize);
        var dir = Path.GetDirectoryName(Path.GetFullPath(hilPath))!;
        var stem = Path.GetFileNameWithoutExtension(hilPath);
        string name = Name(h);
        NativeCharacter? guy = null;
        byte[]? cha = null;
        IReadOnlyList<byte[]> porEffects = [];
        if (StoredNameMatch(dir, ".guy", name))
            guy = CotabCharacterFiles.Read(PorCharacterFiles.Find(dir, stem + ".guy") ?? throw new FileNotFoundException(
                $"a .GUY holds the name '{name}' but {stem}.GUY does not exist (Curse waits for a disk)", stem.ToUpperInvariant() + ".guy"));
        else if (StoredNameMatch(dir, ".cha", name))
        {
            var por = PorCharacterFiles.Read(PorCharacterFiles.Find(dir, stem + ".cha") ?? throw new FileNotFoundException(
                $"a .CHA holds the name '{name}' but {stem}.CHA does not exist", stem.ToUpperInvariant() + ".cha"));
            cha = por.Record;
            porEffects = por.Effects;
        }
        var r = Merge(h, guy?.Record, cha, porEffects, prog, o, notes, out var path, out var items, out var effects);
        // the side files by the result's cleaned name (no .SPC in this mode)
        var clean = CotabCharacterFiles.Stem(Encoding.Latin1.GetString(r, 1, Math.Min((int)r[0], 15)));
        if (PorCharacterFiles.Find(dir, clean + ".swg") is { } swg)
        {
            var recs = Split(File.ReadAllBytes(swg), 63);
            if (path == ImportPath.Guy && items.Count > 0 && !o.KeepItems)
                notes.Add($"{clean}.SWG: {recs.Count} items lost (the program chains them to the Hillsfar item template)");
            else
                items.AddRange(recs);
        }
        if (PorCharacterFiles.Find(dir, clean + ".fx") is { } fx)
        {
            var recs = Split(File.ReadAllBytes(fx), 9);
            if (path == ImportPath.New && effects.Count > 0 && !o.KeepRacialEffects)
                notes.Add($"{clean}.FX: {recs.Count} effects lost (the program chains them to an unset pointer)");
            else
                effects.AddRange(recs);
        }
        return Finish(r, items, effects, path, prog, o, notes);
    }

    /// <summary>
    /// The import with the existing character given: <paramref name="cotab"/> (a Curse character of the same name,
    /// with its items and effects) or <paramref name="por"/> (a PoR one), or neither for a new character.
    /// </summary>
    public static Result Import(byte[] hil, CotabProgram prog, NativeCharacter? cotab = null, NativeCharacter? por = null,
        Options? options = null)
    {
        var o = options ?? new Options();
        var h = hil.ToArray();
        Array.Resize(ref h, HilSize);
        var notes = new List<string>();
        var r = Merge(h, cotab?.Record, por?.Record, por?.Effects ?? [], prog, o, notes, out var path, out var items,
            out var effects);
        if (cotab is not null)
        {
            if (items.Count > 0 && !o.KeepItems)
                notes.Add($"{cotab.Items.Count} items lost (the program chains them to the Hillsfar item template)");
            else
                items.AddRange(cotab.Items.Select(i => i.ToArray()));
            effects.AddRange(cotab.Effects.Select(e => e.ToArray()));
        }
        return Finish(r, items, effects, path, prog, o, notes);
    }

    private static bool StoredNameMatch(string dir, string ext, string name) =>
        Directory.EnumerateFiles(dir).Where(f => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase)
            .Any(f =>
            {
                var b = new byte[16];
                using var s = File.OpenRead(f);
                int n = s.Read(b, 0, 16);
                return n > 0 && b[0] <= 15 && b[0] < n && Encoding.Latin1.GetString(b, 1, b[0]) == name;
            });

    private static List<byte[]> Split(byte[] data, int size) =>
        [.. Enumerable.Range(0, data.Length / size).Select(i => data.AsSpan(i * size, size).ToArray())];

    private static byte[] Merge(byte[] h, byte[]? guy, byte[]? cha, IReadOnlyList<byte[]> porEffects, CotabProgram prog,
        Options o, List<string> notes, out ImportPath path, out List<byte[]> items, out List<byte[]> effects)
    {
        items = [];
        effects = [];
        byte[] r;
        if (guy is not null)
        {
            path = ImportPath.Guy;
            r = guy.ToArray();
            Array.Resize(ref r, Size);
            foreach (int p in new[] { 0x14D, 0xF2, 0x18D, 0x189 })
                r.AsSpan(p, 4).Clear();
            MergeRecord(r, h, prog, o.ThiefResidue);
            items.AddRange(HillsfarItems(h));
        }
        else if (cha is not null)
        {
            path = ImportPath.Cha;
            r = CotabPorImport.ConvertRecord(cha, prog, o.FixStrength);
            MergeRecord(r, h, prog, o.ThiefResidue);
            if (o.KeepRacialEffects)
            {
                var kept = porEffects.Where(e => CotabPorImport.KeptEffects.Contains(e[0])).Select(e => e.ToArray()).ToList();
                if (kept.Count > 0)
                    notes.Add($"racial effects kept: {string.Join(" ", kept.Select(e => e[0]))} (the program drops them)");
                effects.AddRange(kept);
            }
        }
        else
        {
            path = ImportPath.New;
            r = New(h, prog, o, effects);
        }
        return r;
    }

    private static Result Finish(byte[] r, List<byte[]> items, List<byte[]> effects, ImportPath path, CotabProgram prog,
        Options o, List<string> notes)
    {
        foreach (var e in effects)
            e.AsSpan(5, 4).Clear();
        foreach (var it in items)
            it.AsSpan(0x2A, 4).Clear();
        // LoadChar's tail: the load recalculation (with the items, readied ones included)
        var loaded = CotabPorImport.RecalcLoad(new NativeCharacter(r, items, effects), prog,
            o.Load with { ThiefResidue = o.ThiefResidue });
        if (o.IconOrder is int order)
            loaded.Record[0x143] = (byte)order;
        return new Result(loaded, path, notes);
    }

    /// <summary>tpov_00a1:1f35: the Hillsfar record into an existing character, then the silent training.</summary>
    public static void MergeRecord(byte[] r, byte[] h, CotabProgram prog, int thiefResidue)
    {
        if (r[0x10] < h[0x14])
            r[0x10] = r[0x11] = h[0x14];
        if (r[0x1C] < h[0x15])
            r[0x1C] = r[0x1D] = h[0x15];
        for (int i = 1; i <= 5; i++)
            if (r[0x10 + 2 * i] < h[0x15 + i])
                r[0x10 + 2 * i] = r[0x11 + 2 * i] = h[0x15 + i];
        if (S32(r, 0x127) < S32(h, 0x2E))
            Array.Copy(h, 0x2E, r, 0x127, 4);
        int gold = S32(h, 0x28);
        if (CoinValueInGold(r, prog) < gold)
        {
            for (int i = 0; i < 5; i++)
            {
                int c = U16(r, 0xFB + 2 * i);
                W16(r, 0xFB + 2 * i, 0);
                W16(r, 0x187, U16(r, 0x187) - c);
            }
            GivePlatinum(r, (gold / 5) & 0xFFFF);
        }
        if (U16(r, 0x76) < U16(h, 0x1E))
            Array.Copy(h, 0x1E, r, 0x76, 2);
        SetClassFlags(r, h);
        if (h[0x26] != 0)
            r[0x192] = 1;
        TrainSilently(r, prog, thiefResidue);
        SetHp(r, h, prog);
    }

    /// <summary>LoadChar mode 2 with no character of that name: a new one from the Hillsfar record.</summary>
    private static byte[] New(byte[] h, CotabProgram prog, Options o, List<byte[]> effects)
    {
        var r = new byte[Size];
        for (int k = 1; k <= 6; k++)
        {
            int v = prog.At(IconColors + k);
            r[0x144 + k] = (byte)(v + (v + 8) * 16);
        }
        r[0x124] = 0x32;
        r[0x73] = 0x28;
        r[0x196] = 1;
        r[0x13F] = 1;
        r[0x140] = 1;
        r[0xDE] = 1;
        r[0x126] = (byte)(o.RandomId ?? Random.Shared.Next(256));
        r[0x143] = 10;
        r[0x11C] = 2;
        r[0x11E] = 1;
        r[0x120] = 2;
        r[0x125] = 1;
        r[0xE4] = 0x0C;
        var name = Encoding.Latin1.GetBytes(Name(h));
        r[0] = (byte)name.Length;
        name.CopyTo(r, 1);
        r[0x10] = r[0x11] = h[0x14];
        r[0x1C] = r[0x1D] = h[0x15];
        for (int i = 1; i <= 5; i++)
            r[0x10 + 2 * i] = r[0x11 + 2 * i] = h[0x15 + i];
        r[0x74] = (byte)(h[0x2D] + 1);
        if (r[0x74] == 6)
            r[0x74] = 7;
        (int size, int[] ids) = r[0x74] switch
        {
            5 => (1, new[] { 0x61 }),
            1 => (1, [0x61, 0x1A, 0x2F]),
            3 => (1, [0x61, 0x12, 0x2F, 0x30]),
            2 => (2, [0x6B]),
            4 => (2, [0x7C]),
            _ => (2, []),
        };
        r[0x144] = (byte)size;
        effects.AddRange(ids.Select(id => new byte[] { (byte)id, 0, 0, 0xFF, 0, 0, 0, 0, 0 }));
        r[0x75] = (byte)CotabClass(h, prog);
        Array.Copy(h, 0x1E, r, 0x76, 2);
        SetClassFlags(r, h);
        r[0x119] = h[0x2C];
        r[0x11B] = h[0x1C];
        Array.Copy(h, 0x2E, r, 0x127, 4);
        if (S8(r[0x10E]) > 0)
            foreach (int p in new[] { 0x83, 0x8A, 0x8B, 0x8D })
                r[p] = 1;
        TrainSilently(r, prog, o.ThiefResidue);
        GivePlatinum(r, 300);
        SetHp(r, h, prog);
        return r;
    }

    private static void SetClassFlags(byte[] r, byte[] h)
    {
        r[0x109] = (byte)(h[0xB7] != 0 ? 1 : 0);
        r[0x10E] = (byte)(h[0xB8] != 0 ? 1 : 0);
        r[0x10B] = (byte)(h[0xB9] != 0 ? 1 : 0);
        r[0x10F] = (byte)(h[0xBA] != 0 ? 1 : 0);
        r[0xE5] = 1;
    }

    private static void SetHp(byte[] r, byte[] h, CotabProgram prog)
    {
        r[0x78] = h[0x21];
        r[0x12C] = (byte)(r[0x78] - ConHpBonus(r, prog));
        r[0x1A4] = h[0x20];
    }

    /// <summary>The items Hillsfar's charges become on a <c>.GUY</c> merge (tpov_00ed:327f): chime, wand, ring,
    /// potions, each one record holding all its charges.</summary>
    public static List<byte[]> HillsfarItems(byte[] h)
    {
        var list = new List<byte[]>();
        void Add(int off, byte t, byte w1, byte w2, byte w3, byte b32, int weight, int value, byte b3d)
        {
            int n = h[off];
            if (n == 0)
                return;
            var it = new byte[63];
            it[0x2E] = t;
            it[0x2F] = w1;
            it[0x30] = w2;
            it[0x31] = w3;
            it[0x32] = b32;
            W16(it, 0x37, weight);
            W16(it, 0x3A, value * n);
            it[0x3C] = (byte)n;
            it[0x3D] = b3d;
            list.Add(it);
        }
        Add(0x1D, 0x46, 0xA8, 0xA7, 0x57, 0, 0, 200, 0x1F);
        Add(0x23, 0x4F, 0xCE, 0xA7, 0x45, 1, 1, 350, 0x41);
        Add(0x86, 0x45, 0xA8, 0xA7, 0x42, 0, 0, 200, 0x1F);
        Add(0x87, 0x46, 0xB9, 0xA7, 0x40, 0, 10 * h[0x87], 400, 0x3E);
        return list;
    }

    // ---- the routines it calls ---------------------------------------------------------------------------------

    /// <summary>tpov_00af:33ae: (coins 0..4 × their value in DS:0CA4 + 100) / gold's value, in gold.</summary>
    public static int CoinValueInGold(byte[] r, CotabProgram prog)
    {
        long t = 0;
        for (int i = 0; i < 5; i++)
            t += (long)U16(r, 0xFB + 2 * i) * ProgS32(prog, CoinValue + 4 * i);
        return (int)(unchecked((int)(t + 100)) / (long)ProgS32(prog, CoinValue + 12));
    }

    /// <summary>tpov_00ba:021c with tpov_00ba:006d: platinum given, but no more than carry allowance + 1500 minus
    /// the weight byte 0x187 lets the character carry.</summary>
    public static void GivePlatinum(byte[] r, int n)
    {
        int cap = (CotabPorImport.CarryAllowance(CotabPorImport.StrengthCode(r)) + 1500) & 0xFFFF;
        int w = U16(r, 0x187);
        if (((w + n) & 0xFFFF) > cap)
            n = (cap - w) & 0xFFFF;
        W16(r, 0x103, U16(r, 0x103) + n);
        W16(r, 0x187, w + n);
    }

    /// <summary>tpov_00a7:45c1: the Con hit-point bonus per level.</summary>
    public static int ConHpBonus(byte[] r, CotabProgram prog)
    {
        int b = 0;
        for (int i = 0; i < 8; i++)
        {
            if (S8(r[0x109 + i]) <= 0 || r[0x109 + i] >= prog.At(ConHpLevels + i))
                continue;
            b += prog.S8(ConHp + r[0x19]);
            if (S8(r[0x75]) is 2 or 3 or 4)
                b += r[0x19] switch { 17 => 1, 18 => 2, 19 or 20 => 3, >= 21 and <= 23 => 4, 24 or 25 => 5, _ => 0 };
            if (i == 4 && S8(r[0x10D]) == 1)
                b *= 2;
        }
        return (sbyte)b;
    }

    /// <summary>tpov_00a7:4d07's demi-human limits: tests of the current level for equality, on current Str 0x11 and
    /// Int 0x13.</summary>
    private static bool DemiHumanLimit(byte[] r, int i, int lvl)
    {
        int s = r[0x11], n = r[0x13];
        return S8(r[0x74]) switch
        {
            1 => i == 2 && (lvl == 9 || (lvl == 8 && s == 17) || (lvl == 7 && s < 17)),
            2 => (i == 2 && (lvl == 7 || (lvl == 6 && s == 17) || (lvl == 5 && s < 17)))
                 || (i == 5 && (lvl == 11 || (lvl == 9 && n < 17) || (lvl == 10 && n == 17))),
            3 => i == 2 && (lvl == 6 || (lvl == 5 && s < 18)),
            4 => i == 0 ? lvl == 5
                : (i is 2 or 4 && (lvl == 8 || (lvl == 7 && s == 17) || (lvl == 6 && s < 17)))
                  || (i == 5 && (lvl == 8 || (lvl == 7 && n == 17) || (lvl == 6 && n < 17))),
            5 => i == 2 && (lvl == 6 || (lvl == 5 && s == 17) || (lvl == 4 && s < 17)),
            _ => false,
        };
    }

    /// <summary>
    /// tpov_00a7:4d07 with the silent flag (DS:4FE1) and the hall mask 0xFF, repeated until it sets its done flag:
    /// every class whose next level's experience (DS:4293) the character has goes up a level, then the class
    /// recalculation; no cost, no experience change; demi-human limits apply. A magic-user reaching level 2..5 learns
    /// one fixed spell per level. The hit-point rolls are not modelled: every caller overwrites max, rolled and current
    /// HP afterwards.
    /// </summary>
    public static void TrainSilently(byte[] r, CotabProgram prog, int thiefResidue)
    {
        if (r[0x195] != 0)
            throw new ArgumentException(
                $"status {r[0x195]}: Curse's training refuses a character that is not okay and never finishes " +
                "(the program hangs); not imported");
        for (int round = 0; round < 1000; round++)
        {
            int can = 0;
            for (int i = 0; i < 8; i++)
            {
                if (S8(r[0x109 + i]) <= 0 || DemiHumanLimit(r, i, r[0x109 + i]))
                    continue;
                int need = ProgS32(prog, (CotabProgram.Experience + i * 99 + (sbyte)(r[0x109 + i] + 1) * 4) & 0xFFFF);
                if (need <= S32(r, 0x127) && need > 0)
                    can = (can + prog.At(ClassBit + i)) & 0xFF;
            }
            if (can == 0)
                return;
            r[0x12B] = 0;
            for (int i = 0; i < 8; i++)
            {
                if (S8(r[0x109 + i]) <= 0 || (prog.At(ClassBit + i) & can) == 0)
                    continue;
                r[0x109 + i]++;
                if (r[0xE7] != 0)
                {
                    r[0xE8] = (byte)(r[0xE8] - r[0xE8] / r[0xE7]);
                    r[0xE7]--;
                }
            }
            CotabPorImport.RecalcClassStats(r, prog, thiefResidue);
            switch (r[0x10E])
            {
                case 2: r[0x87] = 1; break;
                case 3: r[0x9A] = 1; r[0x82] = 1; break;
                case 4: r[0x97] = 1; break;
                case 5: r[0xA7] = 1; break;
            }
        }
        throw new InvalidOperationException("the silent training did not end");
    }
}
