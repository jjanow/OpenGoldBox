using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// Death Knights' Load Saved Game > CHAMPIONS, the loader <c>tpov_005a:1ef0</c> with DS:C468 = 0 (docs/re/dkk-cok-import.md
/// section 3). Of Champions' <c>SAVGAMx.DAT</c> only the bank's balance, the member count and the stems are read; its position,
/// cells and script are not. Each member whose <c>.SAV</c> is there goes through the import (<see cref="DkkCokImport"/>) and the
/// join <c>:1d90</c>. The game is a new one with this party: no map or wall set is loaded and Begin starts it from the beginning.
/// </summary>
public static class DkkCokLoad
{
    /// <summary>
    /// Imports the party of <paramref name="savgam"/> into <paramref name="vm"/>'s game; <paramref name="read"/> gives a file by
    /// name (null: absent). <paramref name="save"/>: the engine save the files were rebuilt from, whose hit points above 255 go
    /// back on the members. The program appends to the party in memory; its menu offers Load only without one.
    /// The recalculations are the steps attached to <paramref name="vm"/> (<paramref name="recalcMissing"/>: one is not). Returns the
    /// members joined.
    /// </summary>
    public static IReadOnlyList<EclCharacter> Load(EclVm vm, EclParty party, byte[] savgam, Func<string, byte[]?> read,
        ref bool recalcMissing, EngineSaveDocument? save = null)
    {
        var recalculate = DkkCokImport.Recalculations(vm);
        var from = new CokSaveGame(savgam);
        var m = vm.Memory;
        SotsbSaveGame.Store(m, DkkCokImport.BankCell, savgam[DkkCokImport.BankFileOffset]);
        SotsbSaveGame.Store(m, DkkCokImport.BankCell + 1, savgam[DkkCokImport.BankFileOffset + 1]);
        SotsbSaveGame.Store(m, DkkSaveGame.PartySizeCell, 0);
        recalcMissing |= recalculate is null;
        var joined = new List<EclCharacter>();
        foreach (var stem in from.PartyFileStems)
        {
            if (read(stem + CokSaveGame.RecordExtension) is not { Length: DkkCokImport.CokSize } sav || DkkCokImport.LoadDrops(sav))
                continue;
            var c = DkkCokImport.Import(sav, read(stem + CokSaveGame.ItemExtension), read(stem + CokSaveGame.EffectExtension), recalculate);
            SavedHitPoints.Of(save, c.Name)?.WithoutDrain.RestoreCuts(c);
            DkkSaveGame.Join(vm, party, c, ref recalcMissing);
            joined.Add(c);
        }
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1;
        m.Party = party;
        m.GameMode = 0;
        return joined;
    }
}
