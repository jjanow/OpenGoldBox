using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The combat panel's messages laid out as the program writes them (START 0x16EC / 0x77F8 word wrap in columns 23–38;
/// the attack message 0x12AF4, non-weapon damage 0x2C22E, read s19), with the program's own words from the player's
/// GAME.OVR. Skipped without GOLDBOX_POR_DIR.
/// </summary>
public class CombatMessageTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    /// <summary>A chooser that records the panel's rows (1–21) and the row-24 prompt at every pause.</summary>
    private sealed class Rig
    {
        public readonly CombatView View = new() { Speed = 1 };
        public readonly List<(TimeSpan Wait, IReadOnlyList<string> Rows, byte[] Colours)> Pauses = [];
        public readonly CombatChooser Chooser;
        public readonly Fight Fight;

        public Rig(string dir)
        {
            Chooser = new CombatChooser(q =>
            {
                if (q is DelayRequest d)
                    Pauses.Add((d.Duration, View.Panel.Lines,
                        Enumerable.Range(1, 21).Select(row => View.Panel.Cell(row, 23).Colour).ToArray()));
                return null;
            }, View) { Text = new CombatText(new PorGameDirectory(dir).Program()) };
            Fight = new Fight(new EclMemory(), new EncounterState(),
                new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry());
            View.Fight = Fight;
        }

        /// <summary>A text of the program (from the player's GAME.OVR), trimmed.</summary>
        public string T(CombatMsg m) => Chooser.Text[m].Trim();

        /// <summary>Rows joined with single spaces (a wrapped text read back as one line).</summary>
        public static string Join(IReadOnlyList<string> rows, int from, int to) =>
            string.Join(" ", Enumerable.Range(from, to - from + 1).Select(k => Row(rows, k)).Where(x => x.Length > 0));

        /// <summary>A text with its runs of spaces made single, as the wrap leaves it when joined.</summary>
        public static string Flat(string t) => string.Join(" ", t.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        /// <summary>Panel row r (1-based screen row).</summary>
        public static string Row(IReadOnlyList<string> rows, int r) => rows[r - 1].Trim();
    }

    private static EclCharacter Creature(string name, byte hostile, bool inPlay = true) =>
        new() { Name = name, [FightRules.Hostile] = hostile, [FightRules.InPlay] = (byte)(inPlay ? 1 : 0) };

    [PorFact]
    public void A_hit_that_drops_the_defender_shows_both_messages_with_a_pause_each()
    {
        var dir = Dir()!;
        var r = new Rig(dir);
        var thrender = Creature("Thrender", 0);
        var goblin = Creature("Goblin", 1, inPlay: false);
        goblin[FightRules.Status] = 5;
        var m = new AttackMessage(thrender, goblin, 0, 5, true, DefenderWasInPlay: true, SpellLost: false);
        r.Chooser.AttackMessage(m);
        Assert.Single(r.Pauses);                          // the damage pause; the rest waits for the drop (0x2BEF4, 0x0D)
        r.Chooser.AttackEnd(m, down: true);

        Assert.Equal(2, r.Pauses.Count);
        Assert.All(r.Pauses, p => Assert.Equal(TimeSpan.FromMilliseconds(100), p.Wait)); // PauseOnly at speed 1
        var first = r.Pauses[0].Rows;
        Assert.Equal("THRENDER", Rig.Row(first, 10));
        Assert.Equal(r.T(CombatMsg.Attacks), Rig.Row(first, 11));
        Assert.Equal("GOBLIN", Rig.Row(first, 12));
        // The hit words wrapped at 16 columns (v1.3's words: two rows); the last word ends on column 38, so the cursor
        // goes to the next row and the down message starts one row further (the blank row DOSBox-X showed, s18).
        Assert.Equal((r.T(CombatMsg.HittingFor) + " 5"), Rig.Row(first, 13));
        Assert.Equal(Rig.Flat(r.T(CombatMsg.Points) + " " + r.T(CombatMsg.OfDamage)), Rig.Row(first, 14));
        var second = r.Pauses[1].Rows;
        Assert.Equal("", Rig.Row(second, 15));
        Assert.Equal("GOBLIN", Rig.Row(second, 16));
        Assert.Equal(r.T(CombatMsg.GoesDown), Rig.Row(second, 17));
        Assert.Equal(r.T(CombatMsg.AndIsDying), Rig.Row(second, 18));
        // Colours (START 0x23B6): the attacker cyan, the defender yellow as it was before the damage, light red once down.
        Assert.Equal((11, 14), (r.Pauses[0].Colours[10 - 1], r.Pauses[0].Colours[12 - 1]));
        Assert.Equal((12, 10, 10), (r.Pauses[1].Colours[16 - 1], r.Pauses[1].Colours[17 - 1], r.Pauses[1].Colours[18 - 1]));
        // Then the message area is cleared (START 0x2383).
        Assert.All(r.View.Panel.Lines.Skip(9), l => Assert.Equal("", l));
    }

    [PorFact]
    public void A_killed_defender_gets_the_killed_message_two_rows_below_the_down_words()
    {
        var dir = Dir()!;
        var r = new Rig(dir);
        var goblin = Creature("Goblin", 1);
        var darkstar = Creature("Darkstar", 0, inPlay: false);
        darkstar[FightRules.Status] = 6;
        var m = new AttackMessage(goblin, darkstar, 1, 1, true, DefenderWasInPlay: true, SpellLost: false);
        r.Chooser.AttackMessage(m);
        r.Chooser.AttackEnd(m, down: true);
        var first = r.Pauses[0].Rows;
        Assert.Equal(r.T(CombatMsg.FromBehind), Rig.Row(first, 13));
        Assert.Equal(r.T(CombatMsg.HittingFor) + " 1", Rig.Row(first, 14));
        Assert.Equal(Rig.Flat(r.T(CombatMsg.Point) + " " + r.T(CombatMsg.OfDamage)), Rig.Row(first, 15)); // no extra row
        var second = r.Pauses[1].Rows;
        Assert.Equal("DARKSTAR", Rig.Row(second, 16));
        Assert.Equal(r.T(CombatMsg.GoesDown), Rig.Row(second, 17));
        Assert.Equal("DARKSTAR", Rig.Row(second, 18));
        Assert.Equal(r.T(CombatMsg.IsKilled), Rig.Row(second, 19));
    }

    /// <summary>CoK (<c>tpov_0088:066a</c>): a defender waiting for its death throes (status 10) stands until they run,
    /// so it gets the pause and no downed picture; the throes tpov_00db:2375 then show the program's word on row 11.</summary>
    [PorFact]
    public void A_creature_waiting_for_its_death_throes_is_not_drawn_as_downed()
    {
        foreach (bool cok in new[] { true, false })
            DeathThroesDrawn(cok);
    }

    private static void DeathThroesDrawn(bool cok)
    {
        var r = new Rig(Dir()!);
        r.View.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry()) { Cok = cok };
        var sound = new GoldBox.Core.Sound.SoundLog();
        r.View.Fight.State.FrontEndPlaysDowned = true;
        r.View.Fight.State.Sound = sound;
        var baaz = Creature("Baaz", 1, inPlay: false);
        baaz[FightRules.Status] = Fight.CokStatusDeathThroes;
        r.Chooser.AttackEnd(new AttackMessage(Creature("Tanis", 0), baaz, 0, 5, true, true, false), down: true);
        Assert.Equal(!cok, sound.Calls.Contains("Body"));
        Assert.Single(r.Pauses);

        r.Chooser.CokExplodes(baaz);
        Assert.Equal("BAAZ", Rig.Row(r.Pauses[1].Rows, 10));
        Assert.Equal(r.T(CombatMsg.CokExplodes), Rig.Row(r.Pauses[1].Rows, 11));
    }

    [PorFact]
    public void A_miss_and_a_slain_helpless_defender_use_their_own_words()
    {
        var dir = Dir()!;
        var r = new Rig(dir);
        var a = Creature("Thrender", 0);
        var d = Creature("Goblin", 1);
        r.Chooser.AttackMessage(new AttackMessage(a, d, 0, 0, false, true, false));
        Assert.Single(r.Pauses);
        Assert.Equal(r.T(CombatMsg.AndMisses), Rig.Row(r.Pauses[0].Rows, 13));
        var dead = Creature("Goblin", 1, inPlay: false);
        dead[FightRules.Status] = 6;
        r.Chooser.AttackMessage(new AttackMessage(a, dead, 3, 1, true, true, false));
        Assert.Equal(r.T(CombatMsg.SlaysHelpless), Rig.Row(r.Pauses[1].Rows, 11));
        Assert.Equal(r.T(CombatMsg.CruelBlow), Rig.Join(r.Pauses[1].Rows, 13, 14));
        Assert.NotEqual("", Rig.Row(r.Pauses[1].Rows, 14)); // v1.3's words take two rows
    }

    [PorFact]
    public void Spell_damage_names_its_element_and_the_down_words_follow_at_the_cursor()
    {
        var dir = Dir()!;
        var r = new Rig(dir);
        var goblin = Creature("Goblin", 1);
        var s = r.Fight.State;

        // Magic Missile (mask 8): the damage words and the magic words; then the hit picture's 4 × 70 ms and the pause.
        s.PendingDamage = 12;
        s.DamageFlags = 8;
        r.Chooser.EffectMessage(goblin, EffectEvent.NonWeaponDamage);
        Assert.Equal([70, 70, 70, 70, 100], r.Pauses.Select(p => (int)p.Wait.TotalMilliseconds));
        var rows = r.Pauses[0].Rows;
        Assert.Equal("GOBLIN", Rig.Row(rows, 10));
        var taken = Rig.Flat(r.T(CombatMsg.Takes) + " 12 " + r.T(CombatMsg.PointsOfDamage) + " " + r.T(CombatMsg.FromMagic));
        Assert.Equal(taken, Rig.Join(rows, 11, 13));
        Assert.NotEqual("", Rig.Row(rows, 13));          // v1.3's words take three rows

        // It went down dying: the dying words join the down words, START 0x16EC at the cursor row + 1.
        goblin[FightRules.InPlay] = 0;
        goblin[FightRules.Status] = 5;
        r.Chooser.EffectMessage(goblin, EffectEvent.GoesDown);
        Assert.Equal(5, r.Pauses.Count);                 // no wait of its own: CreatureDowned's comes with the end
        r.Chooser.EffectMessage(goblin, EffectEvent.GoesDownDone);
        Assert.Equal(6, r.Pauses.Count);
        Assert.All(r.View.Panel.Lines.Skip(9), l => Assert.Equal("", l)); // START 0x17E3
        rows = r.Pauses[^1].Rows;
        Assert.Equal(taken, Rig.Join(rows, 11, 13));     // the damage text is still up
        Assert.Equal("GOBLIN", Rig.Row(rows, 14));
        Assert.Equal(Rig.Flat(r.T(CombatMsg.SpellGoesDown) + r.Chooser.Text[CombatMsg.SpellAndIsDying]), Rig.Join(rows, 15, 16));
        Assert.NotEqual("", Rig.Row(rows, 16));

        // One point of electricity + magic (0x0C): its own one-point string and no magic words.
        r.Pauses.Clear();
        s.PendingDamage = 1;
        s.DamageFlags = 0x0C;
        r.Chooser.EffectMessage(Creature("Orc", 1), EffectEvent.NonWeaponDamage);
        Assert.Equal(Rig.Flat(r.T(CombatMsg.TakesOnePoint) + " " + r.T(CombatMsg.FromElectricity)),
            Rig.Join(r.Pauses[0].Rows, 11, 13));
    }

    [PorFact]
    public void Cure_blindness_shows_the_removal_pause_then_the_spell_effect_frames()
    {
        var dir = Dir()!;
        var r = new Rig(dir);
        var cleric = Creature("Cleric", 0);
        var target = Creature("Target", 0);
        var effects = new EffectHandlers(_ => 0);
        var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), effects, _ => 0);
        r.Fight.Spells = spells;
        spells.Targets.Add(target);
        EffectHandlers.AddEffect(target, 0x21, 1, 1, false);
        r.Chooser.Typing = () => false;
        r.Chooser.Attach(r.Fight);
        spells.Routine(37, cleric);

        Assert.Null(EffectHandlers.FindEffect(target, 0x21));
        Assert.Equal([100, 70, 70, 70, 70, 70, 70, 70, 70], r.Pauses.Select(p => (int)p.Wait.TotalMilliseconds));
        Assert.All(r.Pauses, p => Assert.Equal("TARGET", Rig.Row(p.Rows, 10)));
        Assert.Equal(r.T(CombatMsg.SpellEffectRemoved), Rig.Join(r.Pauses[0].Rows, 11, 12));
        Assert.All(r.Pauses.Skip(1), p => Assert.Equal(r.T(CombatMsg.SpellBlindnessCured), Rig.Join(p.Rows, 11, 12)));
        var fallbacks = new CombatText();
        Assert.NotEqual(fallbacks[CombatMsg.SpellEffectRemoved], r.T(CombatMsg.SpellEffectRemoved));
        Assert.NotEqual(fallbacks[CombatMsg.SpellBlindnessCured], r.T(CombatMsg.SpellBlindnessCured));
    }

    [PorFact]
    public void Every_effect_message_comes_from_the_game_files()
    {
        var dir = Dir()!;
        var t = new CombatText(new PorGameDirectory(dir).Program());
        Assert.Equal(EffectTexts.All.Count, t.EffectsFromGame);
        Assert.All(EffectTexts.All, k => Assert.False(string.IsNullOrWhiteSpace(t.Effect(k))));
        // The 33 resolution callers' texts by spell: the shared routines share one string, the two wrappers of
        // 0x27F67 and of 0x2977C each have their own; damage-only routines pass none.
        Assert.Equal(t.Effect(EffectTexts.ForSpell(5)!), t.Effect(EffectTexts.ForSpell(29)!));
        Assert.NotEqual(t.Effect(EffectTexts.ForSpell(1)!), t.Effect(EffectTexts.ForSpell(2)!));
        Assert.NotEqual(t.Effect(EffectTexts.ForSpell(48)!), t.Effect(EffectTexts.ForSpell(55)!));
        Assert.All(new[] { 4, 9, 15, 20, 28, 47, 64, 65 }, s => Assert.Null(EffectTexts.ForSpell(s)));
        // Spells 58 and 62 each hold a copy of the same healed words (s173).
        Assert.Equal(t.Effect(EffectTexts.HealedBy58), t.Effect(EffectTexts.HealedBy62));
        Assert.Contains("HEALED", t.Effect(EffectTexts.HealedBy58).ToUpperInvariant());
    }

    [PorFact]
    public void An_effect_message_shows_its_text_with_the_effect_frames_and_no_pause()
    {
        var dir = Dir()!;
        var r = new Rig(dir);
        var goblin = Creature("Goblin", 1);
        r.Chooser.EffectTextMessage(goblin, EffectTexts.Asleep);
        // START 0x2B8B with the effect flag: DS:49E2 + 1 = 2 rounds of four 70 ms frames, then no PauseOnly.
        Assert.Equal(Enumerable.Repeat(70, 8), r.Pauses.Select(p => (int)p.Wait.TotalMilliseconds));
        var rows = r.Pauses[0].Rows;
        Assert.Equal("GOBLIN", Rig.Row(rows, 10));
        Assert.Equal(Rig.Flat(r.Chooser.Text.Effect(EffectTexts.Asleep)), Rig.Join(rows, 11, 12));
        Assert.All(r.View.Panel.Lines.Skip(9), l => Assert.Equal("", l)); // START 0x2383 afterwards
    }

    [PorFact]
    public void In_a_fight_the_panel_text_is_typed_out_character_by_character()
    {
        // With DS:4A00 set (the start-up or a fight before, no PRINT or ENCMENU since) START 0x7737 waits
        // Delay(DS:49E2 × 10) after every character it draws (spaces too); the names written at a fixed cell
        // (START 0x23B6) are not typed. With it clear (a fight after ENCMENU or PRINT) the text shows at once.
        var dir = Dir()!;
        foreach (bool typing in new[] { true, false })
        {
            var r = new Rig(dir);
            r.Chooser.Typing = () => typing;
            r.Chooser.TypingClock = () => TimeSpan.Zero;
            r.View.Speed = 3;
            r.Chooser.Attach(r.Fight);
            r.View.Speed = 3;
            var a = Creature("Thrender", 0);
            var d = Creature("Goblin", 1);
            r.Chooser.AttackMessage(new AttackMessage(a, d, 0, 0, false, true, false));
            int typed = r.Chooser.Text[CombatMsg.Attacks].Length + r.Chooser.Text[CombatMsg.AndMisses].Length;
            Assert.Equal(typing ? typed : 0, r.Pauses.Count(p => p.Wait == TimeSpan.FromMilliseconds(9)));
            Assert.Equal(TimeSpan.FromMilliseconds(300), r.Pauses[^1].Wait); // then PauseOnly
            r.Chooser.Detach(r.Fight);
            Assert.Null(r.View.Panel.Typed);
        }
    }

    [PorFact]
    public void An_ai_turn_shows_the_creature_and_waits_one_frame()
    {
        var dir = Dir()!;
        var r = new Rig(dir);
        var orc = Creature("Orc", 1);
        orc[CombatRules.AutoCombat] = 1;
        r.Chooser.TurnStarted(orc);
        Assert.Same(orc, r.View.Shown);
        Assert.Single(r.Pauses);                          // no wait of the program's own: one frame
        Assert.Equal(TimeSpan.Zero, r.Pauses[0].Wait);
    }

    [Theory]
    [InlineData(FightNotice.GodsIntervene)]
    [InlineData(FightNotice.DoesNotWork)]
    [InlineData(FightNotice.MagicOn)]
    public void Alt_key_messages_go_to_row_24_with_the_game_speed_pause(FightNotice notice)
    {
        // START 0x1693 (0x2233), called by Alt-X (0x1637A in 0x1638E), its refusal (0x9DC0) and Alt-M (0x9CD1): row 24
        // in green, Delay(speed × 225), row 24 cleared; the panel keeps the current creature (DOSBox-X s24: about
        // 0.9 s at the save's speed 4, then the map drawn again without the cursor box after Alt-X).
        var seen = new List<(TimeSpan Wait, string? Line, string Panel)>();
        var view = new CombatView { Speed = 4, Cursor = (3, 3), MovePrompt = "MOVE" };
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest d)
                seen.Add((d.Duration, view.PageMessage, string.Concat(view.Panel.Lines)));
            return null;
        }, view);
        chooser.Notice(notice, null);
        var (wait, line, panel) = Assert.Single(seen);
        Assert.Equal(TimeSpan.FromMilliseconds(400), wait);
        Assert.Equal(chooser.Text[notice switch
        {
            FightNotice.GodsIntervene => CombatMsg.GodsIntervene,
            FightNotice.DoesNotWork => CombatMsg.DoesNotWork,
            _ => CombatMsg.MagicOn,
        }], line);
        Assert.Equal("", panel.Trim());                   // nothing in the panel
        Assert.Null(view.PageMessage);                    // row 24 cleared after the pause
        Assert.Null(view.MovePrompt);
        Assert.Equal(notice == FightNotice.GodsIntervene ? null : (3, 3), view.Cursor);
    }

    /// <summary>The cleric's turn-undead line under the current <see cref="AmigaView.On"/>: the row-24 write count
    /// before the notice, at its pause and after it.</summary>
    internal static (int Before, int AtPause, int After) TurnLineRow24Writes(FightProgram program)
    {
        var view = new CombatView { Speed = 4 };
        view.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry())
        { Program = program };
        int atPause = -1;
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest)
                atPause = view.Row24Writes;
            return null;
        }, view);
        int before = view.Row24Writes;
        chooser.Notice(FightNotice.TurnsUndead, Creature("Shara", 0));
        return (before, atPause, view.Row24Writes);
    }

    /// <summary>The waits (milliseconds, animation frame or not) of a turned / destroyed creature's notice at game speed
    /// <paramref name="speed"/> (PoR).</summary>
    internal static List<(double Ms, bool Animation)> NoticeWaits(FightNotice notice, int speed)
    {
        var waits = new List<(double, bool)>();
        var view = new CombatView { Speed = (byte)speed };
        view.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry())
        { Program = FightProgram.Por };
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest d)
                waits.Add((d.Duration.TotalMilliseconds, d.Animation));
            return null;
        }, view);
        chooser.Notice(notice, Creature("Wight", 1));
        return waits;
    }

    /// <summary>The waits of the turn-undead notices at game speed <paramref name="speed"/>: the cleric's line, then the
    /// nothing-affected line on row 24 (the DelayRequests in order).</summary>
    internal static List<TimeSpan> TurnWaits(FightProgram program, int speed, bool attached = false)
    {
        var waits = new List<TimeSpan>();
        var view = new CombatView { Speed = (byte)speed };
        view.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry())
        { Program = program };
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest d)
                waits.Add(d.Duration);
            return null;
        }, view);
        if (attached)
            chooser.Attach(view.Fight); // the panel's typing waits as in play
        chooser.Notice(FightNotice.TurnsUndead, Creature("Shara", 0));
        chooser.Notice(FightNotice.NothingHappens, null);
        return waits;
    }

    /// <summary>CoK's turning (<c>tpov_0088:12b7</c>) tells its lines in every attached fight, not only a module's own
    /// (<c>RunFight</c>): a script's fight turned the undead without a word (s227 live check).</summary>
    [Fact]
    public void Champions_turn_undead_says_its_lines_in_an_attached_fight()
    {
        var view = new CombatView { Speed = 4 };
        var fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry())
        { Program = FightProgram.Cotab, Cok = true };
        view.Fight = fight;
        var said = new List<string>();
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest)
                said.Add(string.Join(" ", view.Panel.Lines.Select(l => l.Trim()).Where(l => l.Length > 0)));
            return null;
        }, view);
        chooser.Attach(fight);
        fight.CokTurn.Line(Creature("Kal", 0), FightNotice.TurnsUndead);
        Assert.Contains(said, l => l.Contains(new CombatText()[CombatMsg.TurnsUndead].Trim(), StringComparison.OrdinalIgnoreCase));
        chooser.Detach(fight);
        Assert.Null(fight.CokTurn.Noticed);
    }

    [Theory]
    [InlineData(FightProgram.Cotab)]
    [InlineData(FightProgram.Por)] // PoR's 0x13965: the same calls (START 0x228C(0, 10), 0x2233; read s125)
    public void Curse_turn_undead_keeps_its_line_and_puts_nothing_happens_on_row_24(FightProgram program)
    {
        // tpov_008d:1228 (DOSBox-X s117, Shara against two Dracoliches): the cleric's line in the panel with row 24
        // blank, the hold, the panel kept; nothing affected: tpov_00ed:172c's line on row 24, the hold, the row
        // cleared, the cleric's line still up; then the panel goes.
        var seen = new List<(string? Line, string Panel, int Writes)>();
        var view = new CombatView { Speed = 4, MovePrompt = "MOVE" };
        view.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry())
        { Program = program };
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest)
                seen.Add((view.PageMessage, string.Join(" ", view.Panel.Lines.Select(l => l.Trim()).Where(l => l.Length > 0)),
                    view.Row24Writes));
            return null;
        }, view);
        var cleric = Creature("Shara", 0);
        int writes = view.Row24Writes;
        chooser.Notice(FightNotice.TurnsUndead, cleric);
        chooser.Notice(FightNotice.NothingHappens, null);
        Assert.Equal(2, seen.Count);
        string turns = chooser.Text[CombatMsg.TurnsUndead].Trim();
        Assert.Null(seen[0].Line);                                        // row 24 blank under the cleric's line
        Assert.True(seen[0].Writes > writes);                             // the menu row does not stay
        Assert.Contains(turns, seen[0].Panel);
        Assert.Equal(chooser.Text[CombatMsg.NothingHappens], seen[1].Line); // on row 24
        Assert.Contains(turns, seen[1].Panel);                            // the cleric's line still in the panel
        Assert.Null(view.PageMessage);
        Assert.Null(view.MovePrompt);
        Assert.Equal("", string.Concat(view.Panel.Lines.Skip(9)).Trim()); // the message window cleared at the end
    }

    [Theory]
    [InlineData(FightProgram.Cotab, FightNotice.Turned)]
    [InlineData(FightProgram.Cotab, FightNotice.Destroyed)]
    [InlineData(FightProgram.Por, FightNotice.Turned)]
    [InlineData(FightProgram.Por, FightNotice.Destroyed)]
    public void Curse_turned_and_destroyed_lines_show_the_creature_in_the_panel(FightProgram program, FightNotice notice)
    {
        // tpov_008d:1228 (DOSBox-X s121, Shara against Lizard Men and Bugbears given a turn row, speed 4): the panel
        // shows the creature; "IS TURNED" comes with the effect picture's (speed + 1) × 4 frames of 70 ms and no hold
        // (1.54 s seen); "IS DESTROYED" stays through the removal's hold root:57f9 = speed × 100 ms; then the lines
        // go. PoR's 0x13965 makes the same calls (read s127, seen in DOSBox-X): only its removal differs.
        var seen = new List<(TimeSpan Wait, bool Animation, string Panel)>();
        var view = new CombatView { Speed = 4 };
        view.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry())
        { Program = program };
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest d)
                seen.Add((d.Duration, d.Animation,
                    string.Join(" ", view.Panel.Lines.Select(l => l.Trim()).Where(l => l.Length > 0))));
            return null;
        }, view);
        var undead = Creature("Wight", 1);
        chooser.Notice(notice, undead);
        string line = chooser.Text[notice == FightNotice.Turned ? CombatMsg.IsTurned : CombatMsg.IsDestroyed].Trim();
        Assert.All(seen, f => Assert.Contains(line, f.Panel));
        var holds = seen.Where(f => !f.Animation).Select(f => f.Wait.TotalMilliseconds).ToList();
        if (notice == FightNotice.Turned)
        {
            Assert.Empty(holds);                                          // no game-speed hold after the frames
            Assert.Equal(20, seen.Count(f => f.Animation && f.Wait == TimeSpan.FromMilliseconds(70)));
        }
        else if (program == FightProgram.Por)
        {
            // PoR's 0x13965 (read s127): the line START 0x228C(0, 10) with no pause, then the removal 0x3154B with
            // its one picture and PauseOnly (speed × 225 ms).
            Assert.Equal([400.0], holds);
            Assert.DoesNotContain(seen, f => f.Animation);
        }
        else
        {
            Assert.Equal([400.0], holds);                                 // the removal's hold, Curse's 100 ms a step
            // tpov_0121:0e6f: nine 10 ms frames of the two removal pictures before the hold
            Assert.Equal(9, seen.Count(f => f.Animation && f.Wait == TimeSpan.FromMilliseconds(10)));
            Assert.False(view.HitMarkerAlt);
        }
        Assert.StartsWith("WIGHT", seen[0].Panel.ToUpperInvariant());     // the creature's own panel
        Assert.Equal("", string.Concat(view.Panel.Lines.Skip(9)).Trim()); // the lines cleared at the end
    }

    [Fact]
    public void Por_dos_aim_repeat_and_given_up_spell_go_to_row_24_with_the_game_speed_pause()
    {
        // por13 s173: 0x148BE's 1–7 mode (0x14B7F) shows GAME.OVR 0x148A8 and 0x27C38's abort (0x27EF2) shows
        // 0x27C2A after a yes or an AI's failed pick, both through START 0x2233: row 24 in green, Delay(speed × 225), row 24 cleared.
        var seen = new List<(TimeSpan Wait, string? Line, string Panel)>();
        var view = new CombatView { Speed = 4 };
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest d)
                seen.Add((d.Duration, view.PageMessage, string.Concat(view.Panel.Lines)));
            return q is ChoiceRequest ? 0 : null; // yes to the abort question
        }, view);
        chooser.Notice(FightNotice.AlreadyTargeted, Creature("Bakshi", 0));
        Assert.True(chooser.ConfirmAbortSpell(null!));
        Assert.Single(seen);                                     // the message comes with the cast's SpellAborted
        chooser.SpellEvent(Creature("Bakshi", 0), 21, EffectEvent.SpellAborted); // also an AI's failed pick
        Assert.Equal(2, seen.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(400), seen[0].Wait);
        Assert.Equal(chooser.Text[CombatMsg.AlreadyTargeted].Trim(), seen[0].Line);
        Assert.Equal(chooser.Text[CombatMsg.SpellAborted].Trim(), seen[1].Line);
        Assert.All(seen, x => Assert.Equal("", x.Panel.Trim())); // nothing in the panel
        Assert.Null(view.PageMessage);
    }
}

/// <summary>Death Knights' leadership page before the first round (<c>tpov_0089:4acf</c>): the heading, the two names, a key.</summary>
public class DkkLeadershipPageTests
{
    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private static (List<string> Pages, List<string?> Prompts, CombatView View) Show(bool led)
    {
        var view = new CombatView { Speed = 0 };
        var pages = new List<string>();
        var prompts = new List<string?>();
        var chooser = new CombatChooser(q =>
        {
            if (q is KeyRequest k)
            {
                pages.Add(string.Join(' ', view.Panel.Lines.Select(l => l.Trim()).Where(l => l.Length > 0)));
                prompts.Add(k.Prompt);
            }
            return null;
        }, view) { Pauses = false };
        var fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry()) { Cok = true, Dkk = true };
        if (led)
            fight.DkkLeadershipShown = (Named("HARN"), Named("MIRA"));
        chooser.Attach(fight);
        return (pages, prompts, view);
    }

    private static EclCharacter Named(string name) => new(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk) { Name = name };

    [Fact]
    public void The_knight_and_the_led_member_are_named_once()
    {
        var (pages, prompts, view) = Show(true);
        var text = new CombatText();
        Assert.Equal(text[CombatMsg.DkkLeadership] + " HARN" + text[CombatMsg.DkkLeads] + "MIRA.", Assert.Single(pages));
        Assert.Equal(text[CombatMsg.DkkLeadershipKey], Assert.Single(prompts));
        Assert.All(view.Panel.Lines, l => Assert.True(string.IsNullOrWhiteSpace(l))); // the fight begins with the panel empty
    }

    [Fact]
    public void No_page_without_a_led_member() => Assert.Empty(Show(false).Pages);
}
