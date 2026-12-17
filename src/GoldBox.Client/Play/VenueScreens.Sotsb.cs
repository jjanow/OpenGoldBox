using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

// Secret of the Silver Blades' temple on the Client (docs/re/sotsb-town.md section 5).
public static partial class VenueScreens
{
    /// <summary>Our names for SotSB's heal list when the module carries none (rule (b), a module
    /// without the table: an imported game carries the program's DS:0123 + 41·k).</summary>
    private static readonly string[] SotsbCures =
        ["BLINDNESS", "SICKNESS", "LIGHT WOUNDS", "SERIOUS WOUNDS", "CRITICAL WOUNDS", "HEAL", "POISON", "RAISE", "CURSE",
         "STONE", "EXIT"];

    /// <summary>
    /// SotSB's after-combat summary <c>tpov_0072:09d7</c> (docs/re/sotsb-town.md section 9 Y1): the full-screen window
    /// (<c>root:19d0</c>(1)), in colour 10 at column 1: the result on row 3 only after a fight
    /// (<see cref="AfterCombat.SotsbSummary"/>: won or fled), "each character receives" and the share on row 5 and
    /// "experience points" on row 7 while $4CF5 = 0, then on row 10 "the party has found treasure!" with "no " between
    /// when the pool and the treasure list are empty (<c>tpov_013c:105c</c>); the press-enter words as a white menu
    /// (<c>tpov_016b:03c9</c>). DOSBox-X s156, the opening's COMBAT with no monsters: row 3 empty, the found line on row 10.
    /// </summary>
    public static void SotsbSummary(TradeContext t, AfterCombatOutcome outcome)
    {
        var d = t.Dialog;
        var lines = new List<WindowLine>();
        Msg? result = outcome.Summary switch
        {
            AfterCombatSummary.PartyWon => Msg.PartyWon,
            AfterCombatSummary.PartyFled => Msg.PartyFled,
            _ => null,
        };
        if (result is { } r)
            lines.Add(new WindowLine(1, 3, t.Text[r]));
        if (outcome.ExperienceShown)
        {
            lines.Add(new WindowLine(1, 5, GameText.Cat(t.Text[Msg.EachReceives], outcome.ExperienceShare)));
            lines.Add(new WindowLine(1, 7, t.Text[Msg.ExperiencePoints]));
        }
        bool found = t.PoolHasMoney || t.Treasure.Count > 0;
        lines.Add(new WindowLine(1, 10, t.Text[Msg.SotsbFoundTreasure] + (found ? "" : t.Text[Msg.SotsbFoundNo])
            + t.Text[Msg.SotsbFoundEnd]));
        t.ShowWindow(lines);
        d.MenuKey(t.Text[Msg.PressEnter], t.Text.Original(Msg.PressEnter));
        t.ShowWindow(null);
        d.Text.Clear();
    }

    /// <summary>
    /// SotSB's vault (<c>tpov_0066:0060</c>, DS:67E7 = 8): the shell's vault (<see cref="ShellVault"/>, backlog step 18b
    /// merge step 8): View (Deposit within the Items page, <see cref="Venue.Vault"/>), Take the shell's take on the vault's
    /// pool (<see cref="TreasureRulesOf"/>), Pool; SotSB has no Money or Items word of its own (null: not offered); Exit
    /// keeps what is left.
    /// </summary>
    public static void SotsbVault(TradeContext t) => ShellVault.Run(t.Dialog, new VaultVenue
    {
        Enter = () =>
        {
            t.VenueRedrawn();
            return true;
        },
        HasTreasure = () => t.PoolHasMoney || t.Treasure.Count > 0,
        View = () => CharacterView.Run(t, Venue.Vault), // DS:67E7 = 8
        Take = TreasureRulesOf(t),
        Pool = () => MoneyScreens.Pool(t),
        MemberKey = i => t.SelectMember(i),
    });

    /// <summary>
    /// SotSB's FIX rule (<c>tpov_00e1:2f86</c>, <see cref="SotsbCampFix"/>) for the shell's FIX: its two quiet rests run
    /// as the camp's Rest does; each cure names the member with SotSB's text through the shell's message. Null without
    /// the game's Random (a test's context).
    /// </summary>
    public static FixRules? SotsbFixRules(CampContext c)
    {
        if (c.SotsbRandom is not { } random)
            return null;
        SotsbCampFix Make(Action<EclCharacter, string> say) =>
            new(random, new SotsbFixScreen(c, say), c.Party.Members, c.Rest.State.RestTime)
            {
                ClassLevels = c.Effects?.SotsbClassLevels,
            };
        return new FixRules
        {
            Missing = () => Make((_, _) => { }).Missing(),
            Run = say => Make(say).Run(),
        };
    }

    /// <summary>The Client's side of <see cref="ISotsbFixCalls"/>: the temple's effect calls, the camp's quiet rest.</summary>
    private sealed class SotsbFixScreen(CampContext c, Action<EclCharacter, string> say) : ISotsbFixCalls
    {
        private readonly SotsbTempleScreen _temple = new(c.Trade);

        public bool HasEffect(EclCharacter m, byte id) => _temple.HasEffect(m, id);
        public void RemoveEffect(EclCharacter m, byte id, bool locked) => _temple.RemoveEffect(m, id, locked);
        public void Abilities(EclCharacter m, int kind) => _temple.Abilities(m, kind);
        public void RemoveCurse(EclCharacter m) => _temple.RemoveCurse(m);

        public void Message(EclCharacter m, SotsbCampFix.Said text)
        {
            string s = c.Text[text switch
            {
                SotsbCampFix.Said.Healed => Msg.SotsbFixHealed,
                SotsbCampFix.Said.Flesh => Msg.SotsbFixFlesh,
                SotsbCampFix.Said.Detoxified => Msg.SotsbFixDetoxified,
                SotsbCampFix.Said.Raised => Msg.SotsbFixRaised,
                SotsbCampFix.Said.CurseRelieved => Msg.SotsbFixCurse,
                SotsbCampFix.Said.DiseaseCured => Msg.SotsbFixDisease,
                _ => Msg.SotsbFixSight,
            }];
            say(m, s.ToUpperInvariant());
        }

        public bool Heal(EclCharacter m, byte amount) =>
            c.Effects is { } fx ? fx.RestoreHitPoints(m, amount, false) : false;

        public bool Rest() => c.Rest.Run(new CampScreens.RestUi(c), quiet: true);

        public void Redraw() => c.Trade.RosterDrawn(); // tpov_0151:07c4; the position line is held
    }

    /// <summary>The Client's side of <see cref="ISotsbTempleCalls"/>.</summary>
    private sealed class SotsbTempleScreen(TradeContext t) : ISotsbTempleCalls
    {
        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);

        public void RemoveEffect(EclCharacter c, byte id, bool locked)
        {
            if (t.Effects is not { } fx)
            {
                // No engine (tests only: in play the temple's TradeContext comes from ClientPlayer.Trade, whose Effects is
                // the game's OutsideEffects, never null): the record goes, no handler
                c.Effects.RemoveAll(e => e.Length > 0 && e[0] == id);
                return;
            }
            byte kept = fx.Cells.Lock;
            if (locked)
                fx.Cells.Lock = 1;
            fx.RemoveEffect(c, id);
            fx.Cells.Lock = kept;
        }

        // tpov_0145:16c0 (SotsbAbilities, the class table DS:4CA9 from the outside engine); no engine: not run.
        public void Abilities(EclCharacter c, int kind)
        {
            if (t.Effects is { } fx)
                SotsbAbilities.Recalculate(kind, c, fx.SotsbClassLevels, fx);
            else
                Console.Error.WriteLine($"(b) no-engine fallback (tests; in play TradeContext.Effects is the game's): the ability recalculation tpov_0145:16c0({kind}) not run");
        }

        public void Recalculate(EclCharacter c) => t.Recalculate(c);

        /// <summary>Remove Curse's routine <c>tpov_0113:376b</c>, Curse's <c>tpov_00c2:3605</c> on SotSB's offsets (listing
        /// diff: only its messages' string building differs; the fight's port is FightSpells.SotsbRemoveCurse): effect
        /// 0x24 removed; else the first cursed item (+0x36) is unreadied (the curse stays) and, for a kind above 0x7F,
        /// its item-effect routine runs for the removal (<see cref="SotsbItemCalls.ItemEffect"/>) and the six abilities
        /// are recalculated (<c>16c0(0..5)</c>). The routine's own message is the temple's line here (s157).</summary>
        public void RemoveCurse(EclCharacter c)
        {
            if (c.HasEffect(0x24))
            {
                RemoveEffect(c, 0x24, false);
                return;
            }
            if (c.Items.FirstOrDefault(i => i.Length > 0x3E && i[0x36] != 0) is not { } item)
                return;
            item[0x34] = 0;
            if (item[0x3E] <= 0x7F)
                return;
            if (t.Effects is not { } fx)
            {
                Console.Error.WriteLine("(b) no-engine fallback (tests; in play TradeContext.Effects is the game's): Remove Curse's item-effect routine not run");
                return;
            }
            new SotsbItemCalls(fx).ItemEffect(c, item, true);
            for (int k = 0; k <= 5; k++)
                Abilities(c, k);
        }

        public void Message(EclCharacter c, SotsbTemple.Said text, int row)
        {
            string s = t.Text[Say(text)];
            MemberMessage(t, c, c.Name.ToUpperInvariant(), (s.Length > 40 ? s[..40] : s).ToUpperInvariant(), pause: true);
        }

        private static Msg Say(SotsbTemple.Said text) => text switch
        {
            SotsbTemple.Said.NotBlind => Msg.SotsbNotBlind,
            SotsbTemple.Said.CanSee => Msg.SotsbCanSee,
            SotsbTemple.Said.NotDiseased => Msg.SotsbNotDiseased,
            SotsbTemple.Said.Cured => Msg.SotsbIsCured,
            SotsbTemple.Said.Healed => Msg.SotsbHealed,
            SotsbTemple.Said.MustBeRaised => Msg.SotsbMustBeRaised,
            SotsbTemple.Said.Stonemason => Msg.SotsbStonemason,
            SotsbTemple.Said.NotHere => Msg.SotsbNotHere,
            SotsbTemple.Said.NoNeed => Msg.SotsbNoNeed,
            SotsbTemple.Said.FullyHealed => Msg.SotsbFullyHealed,
            SotsbTemple.Said.NotDead => Msg.SotsbNotDead,
            SotsbTemple.Said.CannotBeRaised => Msg.SotsbCannotBeRaised,
            SotsbTemple.Said.Resurrected => Msg.SotsbResurrected,
            SotsbTemple.Said.NoLongerPoisoned => Msg.SotsbNoLongerPoisoned,
            SotsbTemple.Said.NotPoisoned => Msg.SotsbNotPoisoned,
            SotsbTemple.Said.CurseLifted => Msg.SotsbCurseLifted,
            SotsbTemple.Said.NotCursed => Msg.SotsbNotCursed,
            SotsbTemple.Said.StoneCured => Msg.SotsbStoneCured,
            _ => Msg.SotsbNotStoned,
        };
    }
}
