using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Characters;

/// <summary>
/// The character manager's Curse → SotSB move, as SotSB's Add > Curse does it (LoadChar <c>tpov_00f8:1ceb</c> with
/// DS:8DBA = 0; docs/re/sotsb-start-menu.md §3): the import <see cref="SotsbCurseImport"/>, effect 0x69 for a ranger,
/// 0x6D := 1 and effect 8 for a paladin, no items; then the stat and class recalculations when the program's are
/// given (<see cref="SotsbRecalc.Load"/>, the party movement modifier 0).
/// </summary>
public static class SotsbCurseTransfer
{
    public static NativeCharacter Convert(byte[] curse, byte[] ds, SotsbRecalc? recalc)
    {
        var c = new EclCharacter(SotsbCurseImport.Import(curse, ds), SotsbCharacterCodec.RecordSize);
        var r = c.Record;
        if ((sbyte)r[0x115] >= 1 || (r[0x101] == 4 && SotsbTraining.DualClassActive(r)))
            EffectHandlers.AddEffect(c, 0x69, 0, 0xFF, false);
        if ((sbyte)r[0x114] >= 1 || (r[0x101] == 3 && SotsbTraining.DualClassActive(r)))
        {
            r[0x6D] = 1;
            EffectHandlers.AddEffect(c, 8, 0, 0xFF, false);
        }
        recalc?.Load(c, 0, fixStatsAfterUnready: true);
        return new NativeCharacter([.. r], [], [.. c.Effects.Select(e => (byte[])[.. e])]);
    }
}
