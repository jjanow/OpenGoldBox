namespace GoldBox.Core.Game;

/// <summary>A PoD character as the loader builds it: the 510-byte record and its item (63-byte) and effect (9-byte)
/// lists in list order (docs/re/pod-save.md section 3).</summary>
public sealed class PodImportedCharacter
{
    /// <summary>The character of <see cref="Record"/> when its HP is above what the record's bytes hold (the same record and
    /// lists; docs/re/wide-hp.md section 7), else null.</summary>
    public Ecl.EclCharacter? Owner { get; init; }
    public required byte[] Record { get; init; }
    public List<byte[]> Items { get; init; } = [];
    public List<byte[]> Effects { get; init; } = [];
}

/// <summary>
/// The recalculations Pools of Darkness's import runs on the new character (docs/re/pod-characters.md section 2). The
/// import's own logic is ported in <see cref="PodSotsbImport"/>; these three are PoD routines of their own, passed in
/// so the import runs before (or without) their ports: a null step is skipped.
/// </summary>
public sealed class PodSotsbRecalcs
{
    /// <summary>PoD <c>tpov_00e2:186e(record, mode)</c>: the ability / HP recalculation (Curse's <c>tpov_00e3:18d9</c>);
    /// the import calls it with mode 4 (the HP recount) and 0 (at the end).</summary>
    public Action<PodImportedCharacter, byte>? Abilities { get; init; }

    /// <summary>PoD <c>tpov_00ec:0ebf(record)</c>: the stat recalculation (Curse's <c>tpov_00ed:0c20</c>).</summary>
    public Action<PodImportedCharacter>? Stats { get; init; }

    /// <summary>PoD <c>tpov_0102:02f5(record)</c>: the class-derived recalculation (Curse's <c>tpov_00fe:03c6</c>).</summary>
    public Action<PodImportedCharacter>? ClassStats { get; init; }
}

/// <summary>
/// Pools of Darkness v1.10's import of a Secret of the Silver Blades character: PoD <c>tpov_006e:10ba</c> (GAME.OVR
/// 0x11903) with DS:AE83 = 0, the loader's SotSB branch (files from the directory DS:92D4: the 439-byte record, its
/// <c>.stf</c> items and <c>.sfx</c> effects), ported whole (docs/re/pod-characters.md section 2, pod-records.md
/// section 1). Confirmed under emulation: <c>tools/scripts/pod_sotsb_import_oracle.py</c>, <c>PodSotsbImportTests</c>.
/// </summary>
public static class PodSotsbImport
{
    /// <summary>SotSB's record (<c>.WHO</c>), PoD's record, SotSB's item record (<c>.STF</c>: 63 bytes and a 4-byte
    /// contents pointer), PoD's item, an effect.</summary>
    public const int SotsbSize = 0x1B7, PodSize = 0x1FE, SotsbItemSize = 0x43, ItemSize = 0x3F, EffectSize = 9;

    /// <summary>The thirteen Moves of PoD <c>tpov_006e:1289</c>–<c>:13e8</c> (SotSB offset, PoD offset, bytes), in
    /// the routine's order.</summary>
    public static readonly (int From, int To, int Count)[] Moves =
    [
        (0x000, 0x000, 0x1E), (0x069, 0x0AB, 0x7E), (0x0E7, 0x131, 0x09), (0x0F2, 0x13A, 0x11),
        (0x10B, 0x14B, 0x14), (0x11F, 0x166, 0x0B), (0x12B, 0x171, 0x05), (0x130, 0x17B, 0x09),
        (0x139, 0x186, 0x07), (0x147, 0x18F, 0x08), (0x153, 0x19A, 0x0C), (0x160, 0x1A6, 0x46),
        (0x1A6, 0x1ED, 0x11),
    ];

    /// <summary>
    /// The import (PoD <c>tpov_006e:10ba</c>, SotSB branch): <paramref name="who"/> the SotSB record file (a short file
    /// leaves zeros), <paramref name="stf"/> / <paramref name="sfx"/> its item and effect files (null = absent).
    /// </summary>
    /// <param name="wide">The character's current, maximum and rolled HP when any is above 255 (the SotSB record could
    /// only hold 255): the HP recount then runs on these, and the result is <see cref="PodImportedCharacter.Owner"/>.</param>
    /// <param name="dropBundles">As the program does it: a bundle of scrolls is lost with its scrolls (an original bug,
    /// docs/re/original-bugs.md). The port takes the scrolls out and brings them singly, even past the 16 items a member can
    /// pick up: nothing is lost, and nothing more can be taken until there is room.</param>
    public static PodImportedCharacter Import(ReadOnlySpan<byte> who, byte[]? stf, byte[]? sfx, PodSotsbRecalcs? recalcs = null,
        (int Current, int Max, int Rolled)? wide = null, bool dropBundles = false)
    {
        // PoD tpov_006e:1226 / :1250: the record and a 0x1B7 buffer zeroed; the record file read into the buffer
        var src = new byte[SotsbSize];
        who[..Math.Min(who.Length, SotsbSize)].CopyTo(src);
        var r = new byte[PodSize];
        foreach (var (from, to, count) in Moves)
            Array.Copy(src, from, r, to, count);
        r[0xAD]--;                                             // PoD :13ed: SotSB's race codes one up (6 human -> 5)
        foreach (int p in (int[])[0x1A7, 0x143, 0x1E7, 0x1E3])  // :13ff-:1436: the stale far pointers
            Array.Clear(r, p, 4);
        r[0x1A4] = 2;
        r[0x1A5] = 2;
        r[0x139] = 0;                                          // :146d: the level at change, a human's the highest old level
        if (r[0xAD] == 5)
            for (int i = 0; i < 7; i++)
                if (r[0x158 + i] > r[0x139])
                    r[0x139] = r[0x158 + i];
        PodImportedCharacter c;
        if (wide is { } hp)
        {
            var owner = new Ecl.EclCharacter(r, PodSize) { HpMax = hp.Max, HpRolled = hp.Rolled, Hp = hp.Current };
            c = new PodImportedCharacter { Record = owner.Record, Items = owner.Items, Effects = owner.Effects, Owner = owner };
            RecountWide(owner, c, recalcs);
        }
        else
        {
            c = new PodImportedCharacter { Record = r };
            Recount(c, recalcs);
        }

        // PoD :15f9-:186e: the .stf items, 0x3F bytes read and the 4-byte contents pointer skipped; a bundle (0x49)
        // is dropped with its +0x39 contents (ours: its scrolls come singly). Each node comes from the item pool root:6a7f (the first slot whose type
        // byte is 0; PoD root:6a7f, freed by root:6aed), so an item of type 0 leaves its slot free and the next item overwrites it.
        if (stf is not null)
        {
            long pos = 0;
            while (pos + ItemSize <= stf.Length)
            {
                var buf = stf.AsSpan((int)pos, ItemSize).ToArray();
                pos += ItemSize + 4;
                if (buf[0x2E] == 0x49)
                {
                    for (int i = 0; i < buf[0x39]; i++, pos += SotsbItemSize)
                    {
                        if (dropBundles || pos + ItemSize > stf.Length)
                            continue;
                        var scroll = stf.AsSpan((int)pos, ItemSize).ToArray();
                        if (scroll[0x2E] is not (0x27 or 0x28))
                            continue;
                        Array.Clear(scroll, 0x2A, 4);
                        scroll[0x34] = 0;
                        Append(c.Items, scroll);
                    }
                    continue;
                }
                if (buf[0x2E] == 0x2D)
                    buf[0x32] = 2;
                if (buf[0x2E] == 0x3A)
                    buf[0x3D] = 0x59;
                Array.Clear(buf, 0x2A, 4);
                Append(c.Items, buf);
            }
        }

        // PoD :18e4-:19f7: the .sfx effects, 9 bytes each while whole ones come, the next pointer +5 cleared, each
        // added at the list's end. Original bug (docs/re/original-bugs.md): the program keeps the tail in a local it
        // sets only when the list head 0x143 is nil, so when the HP recount above has already added an effect (0x3E,
        // Constitution 20 or more) the file's effects are linked to a stale stack pointer and lost (and stray
        // memory written). Fixed: they follow the recount's.
        ReadEffects(c, sfx);

        Tail(c, recalcs);
        return c;
    }

    /// <summary>
    /// The same loader's save-game branch, PoD <c>tpov_006e:10ba</c> with DS:AE83 = 1 (a slot's <c>CHRDATxn</c>, directory
    /// DS:93D4) or 2 (the automatic slot Z, DS:8750, each file erased after reading: the host's): <paramref name="sav"/>
    /// the 510-byte record (a short file leaves zeros; :1539), its list heads 0x1A7 / 0x143 and pointers 0x1E3 / 0x1E7
    /// zeroed (:1571-:15a8); the <c>.thg</c> items (<paramref name="thg"/>, null = absent) in 0x3F-byte reads while whole
    /// ones come (:17b5-:186b: no contents pointer, no bundle test, no type fix-ups; the item pool root:6a7f as in
    /// <see cref="Import"/>: a type-0 item is overwritten by the next), the <c>.efx</c> effects as the import's, then the
    /// same three recalculations (:1a46-:1a6a). PoD's save loader calls it per member (<c>tpov_006e:203e</c>, :2596).
    /// Confirmed: the oracle's <c>--saved</c> cases (<c>PodSotsbImportTests</c>).
    /// </summary>
    public static PodImportedCharacter LoadSaved(ReadOnlySpan<byte> sav, byte[]? thg, byte[]? efx, PodSotsbRecalcs? recalcs = null)
    {
        var r = new byte[PodSize];
        sav[..Math.Min(sav.Length, PodSize)].CopyTo(r);
        foreach (int p in (int[])[0x1A7, 0x143, 0x1E7, 0x1E3])
            Array.Clear(r, p, 4);
        var c = new PodImportedCharacter { Record = r };
        if (thg is not null)
            for (int pos = 0; pos + ItemSize <= thg.Length; pos += ItemSize)
            {
                var buf = thg.AsSpan(pos, ItemSize).ToArray();
                Array.Clear(buf, 0x2A, 4);
                Append(c.Items, buf);
            }
        ReadEffects(c, efx);
        Tail(c, recalcs);
        return c;
    }

    /// <summary>
    /// PoD's game load from a Silver Blades save, <c>tpov_006e:203e</c> with DS:AE83 = 0 (Load Saved Game > SECRET,
    /// <c>:2110</c>): of SotSB's <c>SAVGAMx.DAT</c> only the member count at byte 0x1414 and the eight string[40] stems
    /// after it are read (<c>:241b</c>–<c>:245e</c>; SotSB's globals and position are not), each member imported by
    /// <see cref="Import"/>, and one whose record is then an NPC (0x147 at 0x80 or above) is freed, not joined
    /// (<c>:25a3</c>–<c>:268b</c>). True when PoD drops <paramref name="c"/> so.
    /// </summary>
    public static bool LoadDrops(PodImportedCharacter c) => c.Record[0x147] >= 0x80;

    /// <summary>PoD <c>tpov_006e:203e</c>'s seek into a SotSB save (<c>:2421</c>): the member count, then the stems.</summary>
    public const int SotsbSaveMemberCount = 0x1414, SotsbSaveStems = 0x1415;

    /// <summary>PoD root:6a7f's pool: the node of an item whose type byte +0x2E is 0 stays free, so the next item lands
    /// in it.</summary>
    private static void Append(List<byte[]> items, byte[] item)
    {
        if (items.Count > 0 && items[^1][0x2E] == 0)
            items[^1] = item;
        else
            items.Add(item);
    }

    /// <summary>PoD <c>tpov_006e:14c4</c>-<c>:1511</c>, the HP recount: a loss of HP max is added to the rolled HP and the
    /// recount run again.</summary>
    private static void Recount(PodImportedCharacter c, PodSotsbRecalcs? recalcs)
    {
        byte old = c.Record[0xB2];
        recalcs?.Abilities?.Invoke(c, 4);
        if (c.Record[0xB2] < old)
        {
            c.Record[0x17C] += (byte)(old - c.Record[0xB2]);
            recalcs?.Abilities?.Invoke(c, 4);
        }
    }

    /// <summary><see cref="Recount"/> on the whole HP of a character above 255.</summary>
    private static void RecountWide(Ecl.EclCharacter owner, PodImportedCharacter c, PodSotsbRecalcs? recalcs)
    {
        int old = owner.HpMax;
        recalcs?.Abilities?.Invoke(c, 4);
        if (owner.HpMax < old)
        {
            owner.HpRolled += old - owner.HpMax;
            recalcs?.Abilities?.Invoke(c, 4);
        }
    }

    private static void ReadEffects(PodImportedCharacter c, byte[]? efx)
    {
        if (efx is null)
            return;
        for (int pos = 0; pos + EffectSize <= efx.Length; pos += EffectSize)
        {
            var e = efx.AsSpan(pos, EffectSize).ToArray();
            Array.Clear(e, 5, 4);
            c.Effects.Add(e);
        }
    }

    /// <summary>PoD :1a46-:1a6a: the key flush (host), then the stat, ability (mode 0) and class recalculations.</summary>
    private static void Tail(PodImportedCharacter c, PodSotsbRecalcs? recalcs)
    {
        recalcs?.Stats?.Invoke(c);
        recalcs?.Abilities?.Invoke(c, 0);
        recalcs?.ClassStats?.Invoke(c);
    }
}
