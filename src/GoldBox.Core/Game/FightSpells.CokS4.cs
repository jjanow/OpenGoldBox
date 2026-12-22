using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Lane s221-S4: CoK v1.2 spell routines of the table DS:6E3A that differ from Curse's in a way the oracle shows
// (docs/re/cok-effects.md section 4).
public sealed partial class FightSpells
{
    /// <summary>
    /// <c>tpov_00ba:35f5</c> Remove Curse (ids 43, 89, 104) on the target DS:6FEB. Effect 0x24 removed with its message
    /// (<c>tpov_00db:14b7</c>, its line "is Cured"), then the line CS:35d2 "is un-cursed". Else the first item of the list +0x143 with <c>cursed</c> +0x36 set gets
    /// <c>readied</c> +0x34 := 0 (the cursed byte stays, as in Curse's tpov_00c2:3605); when its kind +0x3E is above
    /// 0x7F, DS:713C := 1 and <c>tpov_00db:01a8</c>(removed, the item, id +0x3E) runs CoK's item power, handler 120
    /// (Curse removes effect +0x3D instead), then abilities 0..5 are recalculated (<c>tpov_00db:1743</c>); then the
    /// item message. No cursed item: nothing is said.
    /// </summary>
    private void CokRemoveCurse(int spell)
    {
        if (First is not { } t)
            return;
        if (RemoveWithMessage(t, Dkk ? (byte)0x2B : (byte)0x24))
        {
            Event?.Invoke(t, spell, EffectEvent.SpellCurseLifted);
            return;
        }
        var item = t.Items.FirstOrDefault(i => i.Length > 0x3E && i[0x36] != 0);
        if (item is null)
            return;
        item[0x34] = 0;
        if (item[0x3E] > 0x7F)
        {
            Effects.CallHandler(Effects.ItemPowerId, t, item, true);
            for (int a = 0; a <= 5; a++)
                Effects.CotabRecalculate(a, t);
        }
        Event?.Invoke(t, spell, EffectEvent.SpellItemUncursed);
    }
}
