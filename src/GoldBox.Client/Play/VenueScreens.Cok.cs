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
    /// The 1992 temple's REPAIR on CoK's records (<see cref="CokTemple.Repair"/>: CoK's own entries on CoK's offsets,
    /// not Curse's <see cref="CotabVenues.Repair"/>), with CoK's class table DS:3903 for the fixed Raise Dead. No engine
    /// (a test's context): nothing runs.
    /// </summary>
    private static void CokRepair(TradeContext t, List<string> names, GoldBox.Core.Shell.Rules1992.RepairRule rule)
    {
        if (t.Effects is not { } fx)
            return;
        new CokTemple(new CokTempleScreen(t, fx, names, "")) { ClassLevels = fx.CotabClassLevels }
            .Repair(t.Party.Members, rule);
    }

    /// <summary>
    /// The Client's side of <see cref="ICokTempleCalls"/> on the game's outside engine (<see cref="EffectHandlers.Cok"/>):
    /// texts and questions as Curse's temple (<see cref="CotabTempleScreen"/>) with CoK's own where they differ (the
    /// price in steel pieces, tpov_0044 CS:00B9; the race refusal "cannot be raised", CS:065F; CoK's "not enough money"
    /// CS:00D6 is Curse's wording); the ability recalculation <c>tpov_00db:1743</c> through
    /// <see cref="EffectHandlers.CotabRecalculate"/> (CoK's <see cref="CokAbilities"/>). The HP restore
    /// <c>tpov_00db:21ea</c> goes through the engine's <see cref="EffectHandlers.CokRestoreHitPoints"/> (an unconscious
    /// member outside a fight is set to status 0, in play 1 inline where Curse calls handler 0x4E). Remove Curse <c>tpov_00ba:35f5</c> was compared with
    /// Curse's <c>tpov_00c2:3605</c> (s221): the same code on CoK's record (effect 0x24 through <c>tpov_00db:14b7</c>,
    /// else the first cursed item unreadied, a kind above 0x7F through the item handler <c>tpov_00db:01a8</c> and the
    /// six recalculations <c>:1743</c>), so it runs <see cref="CotabVenues.RemoveCurse"/>, whose record reads are
    /// item fields and effects only (no Curse creature offset) and whose recalculation is CoK's here.
    /// </summary>
    private sealed class CokTempleScreen(TradeContext t, EffectHandlers fx, List<string> names, string who) : ICokTempleCalls
    {
        private readonly CotabTempleScreen _screen = new(t, names, who);

        public void MemberMessage(EclCharacter c, CokTemple.Cure cure, bool paid, bool refused)
        {
            if (refused)
                VenueScreens.MemberMessage(t, c, c.Name.ToUpperInvariant(), t.Text[Msg.CokCannotBeRaised].ToUpperInvariant(), pause: false);
            else
                _screen.MemberMessage(c, paid ? CotabVenues.Said.Cured : CotabVenues.Said.Absent, (CotabVenues.Cure)(int)cure, 0, paid);
        }

        public bool YesNo(CokTemple.Asked question, CokTemple.Cure cure) =>
            _screen.YesNo(question == CokTemple.Asked.CureAnyway ? CotabVenues.Asked.CureAnyway : CotabVenues.Asked.Pay,
                (CotabVenues.Cure)(int)cure);

        public void ClearBox() => _screen.ClearBox();

        public void PriceText(CokTemple.Cure cure, ushort price) =>
            t.Dialog.Show(GameText.Cat(names[(int)cure] + t.Text[Msg.WillOnlyCost], price) + t.Text[Msg.CokSteelPieces]);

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

        // CoK's heal tpov_00db:21ea on the int HP (lane s221-D): no byte cap on the amount
        public void RestoreHitPoints(EclCharacter c, int amount) => fx.CokRestoreHitPoints(c, amount, false);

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
