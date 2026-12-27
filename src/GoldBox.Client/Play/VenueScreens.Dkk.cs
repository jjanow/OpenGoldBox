using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

// Death Knights of Krynn's temple, vault and summary on the Client.
public static partial class VenueScreens
{
    /// <summary>Our names for the heal list where the spell names are missing.</summary>
    private static readonly string[] DkkCures =
        ["BLINDNESS", "SICKNESS", "LIGHT WOUNDS", "SERIOUS WOUNDS", "CRITICAL WOUNDS", "HEAL", "POISON", "RAISE", "CURSE",
         "STONE", "LOST LEVELS"];

    /// <summary>The heal list (<c>tpov_0038</c>): each row is the name of the spell it runs (<see cref="DkkTemple.RowSpells"/>).</summary>
    private static IReadOnlyList<string> DkkCureNames(TradeContext t) =>
        [.. DkkTemple.RowSpells.Select((id, i) => t.SpellName(id) is { Length: > 0 } n ? n : DkkCures[i])];

    /// <summary>One entry of the heal list (<see cref="DkkTemple.Run"/>), free. No engine (a test's context): nothing runs.</summary>
    private static void DkkHeal(TradeContext t, EclCharacter c, int i)
    {
        if (t.Effects is { } fx)
            new DkkTemple(new DkkTempleScreen(t, fx)).Run((DkkTemple.Cure)i, c);
    }

    /// <summary>The shell's REPAIR (<see cref="DkkTemple.Repair"/>).</summary>
    private static void DkkRepair(TradeContext t, GoldBox.Core.Shell.Rules1992.RepairRule rule)
    {
        if (t.Effects is { } fx)
            new DkkTemple(new DkkTempleScreen(t, fx)).Repair(t.Party.Members, rule);
    }

    /// <summary>The Client's side of <see cref="IDkkTempleCalls"/> on the game's outside engine.</summary>
    private sealed class DkkTempleScreen(TradeContext t, EffectHandlers fx) : IDkkTempleCalls
    {
        public bool Ask(EclCharacter c, DkkTemple.Text line)
        {
            Line(c, line, pause: false);
            bool yes = t.Dialog.YesNo(t.Text[Msg.CureAnyway]);
            t.Dialog.Text.ClearRect(TextWindow.Left, TextWindow.Top + 1, TextWindow.Right, TextWindow.Bottom);
            return yes;
        }

        public void Say(EclCharacter c, DkkTemple.Text line) => Line(c, line, pause: true);

        private void Line(EclCharacter c, DkkTemple.Text line, bool pause) =>
            MemberMessage(t, c, c.Name.ToUpperInvariant(), t.Text[line switch
            {
                DkkTemple.Text.NotBlind => Msg.NotBlind,
                DkkTemple.Text.NotDiseased => Msg.NotDiseased,
                DkkTemple.Text.NotPoisoned => Msg.NotPoisoned,
                DkkTemple.Text.CannotBeRaised => Msg.CokCannotBeRaised,
                DkkTemple.Text.NotDead => Msg.NotDead,
                DkkTemple.Text.NotCursed => Msg.NotCursed,
                DkkTemple.Text.NotStone => Msg.NotStoned,
                _ => Msg.DkkNoLostLevels,
            }].ToUpperInvariant(), pause);

        public void RemoveEffect(EclCharacter c, byte id, bool locked)
        {
            byte kept = fx.Cells.Lock;
            if (locked)
                fx.Cells.Lock = 1;
            fx.RemoveEffect(c, id);
            fx.Cells.Lock = kept;
        }

        public void Recalculate(EclCharacter c, int which) => fx.CotabRecalculate(which, c);

        public void RestoreHitPoints(EclCharacter c, int amount) => fx.CokRestoreHitPoints(c, amount, false);

        // tpov_00a3:311b is Champions' tpov_00ba:35f5, which runs Curse's rule here too (CokTempleScreen).
        public void RemoveCurse(EclCharacter c) =>
            new CotabVenues(fx, t.Random, new CotabTempleScreen(t, [], ""), fx.CotabClassLevels).RemoveCurse(c);

        public byte Dice(int sides, int count)
        {
            byte sum = 0;
            for (int k = 0; k < count; k++)
                sum = (byte)(sum + t.Random(sides) + 1);
            return sum;
        }

        public CokTraining? Training => t.KrynnTraining;

        public void RecalculateClass(EclCharacter c) => t.KrynnClass?.Invoke(c);
    }

    /// <summary>
    /// The vault (<c>tpov_0032:000e</c>, DS:8C4E = 7): View Take Pool Money Items Exit. The pool is the vault's money, so Pool
    /// puts the whole party's in; Money and Items are the current member's (<c>tpov_0092:26d0</c>, <c>:0ffa</c>), whose Drop is
    /// Deposit here (<see cref="Venue.Vault"/>). Gateway's (<c>tpov_0044:0076</c>, mode 7: Deposit, Withdraw, Vault, Pool,
    /// Share, Exit) is the same vault on this line.
    /// </summary>
    public static void DkkVault(TradeContext t) => ShellVault.Run(t.Dialog, VaultVenueOf(t));

    /// <summary>The vault's commands on the pool and the treasure list, which hold it.</summary>
    private static VaultVenue VaultVenueOf(TradeContext t) => new()
    {
        Enter = () =>
        {
            t.VenueRedrawn();
            return true;
        },
        HasTreasure = () => t.PoolHasMoney || t.Treasure.Count > 0,
        View = () => CharacterView.Run(t, Venue.Vault),
        Take = TreasureRulesOf(t),
        Pool = () => MoneyScreens.Pool(t),
        MemberMoney = () => t.Current is { } c && FightItemScreens.KindsHeld(c).Count > 0,
        Money = () => CharacterView.Deposit(t),
        MemberItems = () => t.Current is { Items.Count: > 0 },
        Items = () => CharacterView.Items(t, Venue.Vault),
        Redraw = () =>
        {
            t.VenueRedrawn();
            t.RosterDrawn();
        },
        MemberKey = i => t.SelectMember(i),
    };
}
