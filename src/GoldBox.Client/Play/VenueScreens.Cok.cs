using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

// Champions of Krynn's temple on the Client (docs/re/cok-items.md section 7).
public static partial class VenueScreens
{
    /// <summary>
    /// One of CoK's heal entries (<c>tpov_0044</c>, <see cref="CokTemple.Run"/>) on CoK's record, its calls drawn as
    /// Curse's (<see cref="CotabHeal"/>), with CoK's class table DS:3903 from the outside engine for the fixed Raise
    /// Dead. No engine (a test's context): nothing runs.
    /// </summary>
    private static void CokHeal(TradeContext t, EclCharacter c, List<string> names, string who, int i)
    {
        if (t.Effects is not { } fx)
            return;
        new CokTemple(new CokTempleScreen(t, fx, names, who)) { ClassLevels = fx.CotabClassLevels }
            .Run((CokTemple.Cure)i, c, t.Pool);
    }

    /// <summary>
    /// The Client's side of <see cref="ICokTempleCalls"/> on the game's outside engine (<see cref="EffectHandlers.Cok"/>):
    /// texts and questions as Curse's temple (<see cref="CotabTempleScreen"/>); the ability recalculation
    /// <c>tpov_00db:1743</c> through <see cref="EffectHandlers.CotabRecalculate"/> (CoK's <see cref="CokAbilities"/>).
    /// <c>[?]</c> not compared with CoK's own: the HP restore <c>tpov_00db:21ea</c> runs Curse's
    /// (<see cref="EffectHandlers.CotabRestoreHitPoints"/>); Remove Curse <c>tpov_00ba:35f5</c> runs Curse's temple
    /// routine (<see cref="CotabVenues.RemoveCurse"/>, its item removal is CoK's handler 120's removal); the race
    /// refusal shows SotSB's "cannot rise again" and the price says gold pieces (CoK's texts are not carried).
    /// </summary>
    private sealed class CokTempleScreen(TradeContext t, EffectHandlers fx, List<string> names, string who) : ICokTempleCalls
    {
        private readonly CotabTempleScreen _screen = new(t, names, who);

        public void MemberMessage(EclCharacter c, CokTemple.Cure cure, bool paid, bool refused)
        {
            if (refused)
                VenueScreens.MemberMessage(t, c, c.Name.ToUpperInvariant(), t.Text[Msg.SotsbCannotBeRaised].ToUpperInvariant(), pause: false);
            else
                _screen.MemberMessage(c, paid ? CotabVenues.Said.Cured : CotabVenues.Said.Absent, (CotabVenues.Cure)(int)cure, 0, paid);
        }

        public bool YesNo(CokTemple.Asked question, CokTemple.Cure cure) =>
            _screen.YesNo(question == CokTemple.Asked.CureAnyway ? CotabVenues.Asked.CureAnyway : CotabVenues.Asked.Pay,
                (CotabVenues.Cure)(int)cure);

        public void ClearBox() => _screen.ClearBox();

        public void PriceText(CokTemple.Cure cure, ushort price) => _screen.PriceText((CotabVenues.Cure)(int)cure, price);

        public void NoMoney() => _screen.NoMoney();

        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);

        public void RemoveEffect(EclCharacter c, byte id, bool locked)
        {
            byte kept = fx.Cells.Lock;
            if (locked)
                fx.Cells.Lock = 1;
            fx.RemoveEffect(c, id);
            fx.Cells.Lock = kept;
        }

        public void Recalculate(EclCharacter c, int which) => fx.CotabRecalculate(which, c);

        public void RestoreHitPoints(EclCharacter c, byte amount) => fx.CotabRestoreHitPoints(c, amount, false);

        public void RemoveCurse(EclCharacter c) =>
            new CotabVenues(fx, t.Random, _screen, fx.CotabClassLevels).RemoveCurse(c);

        public byte Dice(int sides, int count)
        {
            byte sum = 0;
            for (int k = 0; k < count; k++)
                sum = (byte)(sum + t.Random(sides) + 1);
            return sum;
        }
    }
}
