using GoldBox.Core.Game;

namespace GoldBox.Characters;

/// <summary>
/// The character manager's SotSB → PoD move, as PoD's Add does it (PoD <c>tpov_006e:10ba</c> with DS:AE83 = 0, ported
/// as <see cref="PodSotsbImport"/>; docs/re/pod-characters.md section 2): the record mapped, the items (a bundle's
/// scrolls one by one) and effects read from the <c>.STF</c> / <c>.SFX</c> the SotSB codec writes, then PoD's recalculations
/// when given (null: the record keeps the import's bytes).
/// </summary>
public static class PodSotsbTransfer
{
    public static NativeCharacter Convert(NativeCharacter sotsb, PodSotsbRecalcs? recalcs = null)
    {
        if (sotsb.Record.Length != SotsbCharacterCodec.RecordSize)
            throw new FormatException($"a SotSB record is {SotsbCharacterCodec.RecordSize} bytes, this one {sotsb.Record.Length}");
        return Convert(sotsb.Record, [.. sotsb.Items.SelectMany(i => i)], [.. sotsb.Effects.SelectMany(e => e)], recalcs);
    }

    /// <summary>The same from the SotSB files' bytes (<see cref="PodCharacterFiles.ReadSotsbFiles"/>).</summary>
    public static NativeCharacter Convert(byte[] who, byte[]? stf, byte[]? sfx, PodSotsbRecalcs? recalcs = null) =>
        Native(PodSotsbImport.Import(who, stf, sfx, recalcs));

    /// <summary>The same for a character with HP above 255 (docs/re/wide-hp.md section 7): the import's HP recount runs on
    /// <paramref name="hp"/>, which then holds what it gave.</summary>
    public static NativeCharacter Convert(NativeCharacter sotsb, PodSotsbRecalcs? recalcs, ref HitPoints hp)
    {
        if (hp is { Current: <= 255, Max: <= 255, Rolled: <= 255 })
            return Convert(sotsb, recalcs);
        var c = PodSotsbImport.Import(sotsb.Record, [.. sotsb.Items.SelectMany(i => i)], [.. sotsb.Effects.SelectMany(e => e)], recalcs,
            (hp.Current, hp.Max, hp.Rolled));
        hp = hp with { Current = c.Owner!.Hp, Max = c.Owner.HpMax, Rolled = c.Owner.HpRolled };
        return Native(c);
    }

    private static NativeCharacter Native(PodImportedCharacter c)
    {
        return new NativeCharacter([.. c.Record], [.. c.Items.Select(i => (byte[])[.. i])], [.. c.Effects.Select(e => (byte[])[.. e])]);
    }

    /// <summary>
    /// The party PoD takes from a Silver Blades save game (PoD <c>tpov_006e:203e</c>, Load Saved Game > SECRET): the
    /// members of <c>SAVGAMx.DAT</c> (count at 0x1414, stems after it) imported from their <c>CHRDATxn.SAV</c> /
    /// <c>.STF</c> / <c>.SFX</c> beside it, NPCs dropped (<see cref="PodSotsbImport.LoadDrops"/>); a member whose file
    /// is missing is skipped (the program tests it, root:618e). The game state of the SotSB save does not come over.
    /// </summary>
    public static List<NativeCharacter> FromSotsbSaveGame(string datPath, PodSotsbRecalcs? recalcs = null)
    {
        var sg = GoldBox.Data.Module.Sotsb.SotsbSaveGame.Open(datPath);
        var dir = Path.GetDirectoryName(Path.GetFullPath(datPath))!;
        var list = new List<NativeCharacter>();
        foreach (var stem in sg.PartyFileStems)
        {
            if (PorCharacterFiles.Find(dir, stem + ".sav") is not { } sav)
                continue;
            var (who, stf, sfx) = PodCharacterFiles.ReadSotsbFiles(sav);
            var c = PodSotsbImport.Import(who, stf, sfx, recalcs);
            if (!PodSotsbImport.LoadDrops(c))
                list.Add(new NativeCharacter([.. c.Record], [.. c.Items], [.. c.Effects]));
        }
        return list;
    }
}
