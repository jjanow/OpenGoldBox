using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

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
    /// SotSB's heal list <c>tpov_006c:09c5</c>: the window <c>root:1d5f</c> (no rule under the title), the title "NAME,
    /// how can we help you?" at (1, 1), the names in the window (2, 4)–(38, 15) with the words Heal and Exit, from the row
    /// the last pass left (0 on entry); H or Return runs the lit row on the current member (<see cref="SotsbTemple"/>,
    /// free), Exit and Escape leave. Then the screen is drawn again and the party list. The list holds **ten** rows
    /// (<c>tpov_016b:18f5(list, 10)</c> fills k = 1..10 from DS:0123 + 41·k; DOSBox-X s156): the eleventh string, Exit,
    /// and the routine's row-10 branch are never reached.
    /// </summary>
    private static void SotsbHealList(TradeContext t)
    {
        var names = (t.TempleNames is { Count: SotsbTemple.Rows } own ? own : SotsbCures).Select(n => AmigaView.Case(n)).ToList();
        int position = 0;
        while (t.Current is { } c)
        {
            string who = AmigaView.Case(c.Name);
            var full = HealPage(t, names.Take(SotsbTemple.Rows - 1).ToList(), who, position);
            var page = full with { Spell = full.Spell! with { NoTitleRule = true } };
            var a = t.Dialog.Page(page);
            if (a.Action != 0 || a.Row < 0 || a.Row >= SotsbTemple.Rows - 1)
            {
                t.Dialog.Text.Clear();
                return;
            }
            position = a.Row;
            t.ShowPageUnder(page);
            try
            {
                if (!Seam(t, "CURE", a.Row))
                    new SotsbTemple(t.Random, new SotsbTempleScreen(t)) { ClassLevels = t.Effects?.SotsbClassLevels }.Run((SotsbTemple.Cure)a.Row, c);
            }
            finally
            {
                t.ShowPageUnder(null);
            }
        }
    }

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
    /// The vault's menu (<c>tpov_0066:0060</c>, DS:67E7 = 8): "View", then " Take" while the pool holds money or the list
    /// items, then " Pool Exit" (CS:000A–0015), no prompt; V View, T the loot's Take (<c>tpov_0072:0dee</c>), P the
    /// member's money into the pool (<c>tpov_013c:0581</c>), E leaves (no question: what is left is kept). Up / Down
    /// pick the member.
    /// </summary>
    public static void SotsbVault(TradeContext t)
    {
        t.VenueRedrawn();
        while (true)
        {
            bool take = t.PoolHasMoney || t.Treasure.Count > 0;
            string[] menu = take ? ["VIEW", "TAKE", "POOL", "EXIT"] : ["VIEW", "POOL", "EXIT"];
            // tpov_0066:0399: an extended Up / Down (0x48 / 0x50) goes to the member pick tpov_0100:39ae; other
            // extended keys and the letters G / O do nothing.
            int i = t.Dialog.Menu(menu, cancel: -1, partySelect: true, sotsbMembers: true);
            if (t.SelectMember(i))
                continue;
            switch (i >= 0 && i < menu.Length ? menu[i] : "")
            {
                case "VIEW": CharacterView.Run(t, Venue.Vault); break; // DS:67E7 = 8
                case "TAKE": LootTake(t); break; // money only: the coin list lights the menu cell, Take's word 2 (Exit)
                case "POOL": MoneyScreens.Pool(t); break;
                case "EXIT": return;
                default: break; // Escape (0) is no word here: the loop goes on
            }
        }
    }

    /// <summary>
    /// SotSB's camp Fix (<c>tpov_00e1:2f86</c>, <see cref="SotsbCampFix"/>): its two quiet rests run as the camp's Rest
    /// does (handler messages on rows 18–22, the position line held) without the rest-time menu, the stop question or
    /// the rest time shown; each cure names the member with its text and a pause. True when a rest was interrupted.
    /// </summary>
    public static bool SotsbFix(CampContext c)
    {
        if (c.SotsbRandom is not { } random)
        {
            c.Refuse?.Invoke("the camp's Fix");
            return false;
        }
        var fix = new SotsbCampFix(random, new SotsbFixScreen(c), c.Party.Members, c.Rest.State.RestTime)
        {
            ClassLevels = c.Effects?.SotsbClassLevels,
        };
        if (fix.Missing() == 0)
            return false; // tpov_00e1:2f86: nothing at all, the text box untouched
        var shown = c.OutsideMessages(resting: true);
        void OnEffect(EclCharacter t, EffectEvent e) => shown.Show(t, e, c.Effects);
        if (c.Effects is { } fx)
            fx.Event += OnEffect;
        c.Trade.HoldPositionLine(true);
        try
        {
            bool interrupted = fix.Run();
            c.Dialog.Text.Clear(); // the rest loop tpov_010c:0d25 ends with the text box cleared
            return interrupted;
        }
        finally
        {
            c.Trade.HoldPositionLine(false);
            if (c.Effects is { } fx2)
                fx2.Event -= OnEffect;
        }
    }

    /// <summary>The Client's side of <see cref="ISotsbFixCalls"/>: the temple's effect calls, the camp's quiet rest.</summary>
    private sealed class SotsbFixScreen(CampContext c) : ISotsbFixCalls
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
            MemberMessage(c.Trade, m, AmigaView.Case(m.Name), AmigaView.Case(s.Length > 40 ? s[..40] : s), pause: true);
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
            MemberMessage(t, c, AmigaView.Case(c.Name), AmigaView.Case(s.Length > 40 ? s[..40] : s), pause: true);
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
