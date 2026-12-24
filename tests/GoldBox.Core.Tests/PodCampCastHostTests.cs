using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The camp's Cast on the host (s185 lane J): PoD <c>tpov_00bb:121c</c>(spell, 0, 1, var) through
/// <see cref="PodHostScreens.CampCastSpell"/> with the program's texts (the announce DS:14A8, the combat-only lines
/// DS:1404 / DS:13DB, the target prompt CS:10D3 of <c>tpov_00bb</c>) and the spell names DS:53CD + 0x23·id.
/// </summary>
[Collection("PodHostScreens")] // the static program hooks (PodHostScreens.CastProgram / SpellNames / ItemName)
public class PodCampCastHostTests
{
    private sealed class LogPlayer : IPodPlayer
    {
        public List<string> Log { get; } = [];
        public Queue<ushort> Answers { get; } = new();
        public int? Pick { get; set; } = 0;
        public void Print(string text, bool clearFirst) => Log.Add("print " + text);
        public List<string> At { get; } = [];
        public void PrintAt(int column, int row, string text, byte colour)
        {
            At.Add($"{column},{row} {colour}: {text}");
            Print(text, false);
        }
        public void PrintReturn() { }
        public void ClearText() => Log.Add("clear");
        public void Pause(int milliseconds) => Log.Add("pause");
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Log.Add($"menu {prompt}|{string.Join("/", items)}");
            return Answers.Count > 0 ? Answers.Dequeue() : (ushort)0;
        }
        public int InputNumber() => 0;
        public string InputString() => "";
        public void WaitKey() => Log.Add("key");
        public int? PickMember(string prompt)
        {
            Log.Add("pick " + prompt);
            return Pick;
        }
        public List<(IReadOnlyList<string> Words, GoldBox.Core.Explore.PodPickArgs Args)> Picks { get; } = [];
        public int? PickMember(string prompt, IReadOnlyList<string> words, GoldBox.Core.Explore.PodPickArgs args)
        {
            Picks.Add((words, args));
            return PickMember(prompt);
        }
        public void Refused(string what) => Log.Add("refused " + what);
    }

    private static (PodGame G, LogPlayer P, Action Restore)? Start()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return null;
        var player = new LogPlayer();
        var g = PodFightHostingTests.FromSave("dragons", player);
        var saved = (PodHostScreens.ItemName, PodHostScreens.ItemNameDetect, PodHostScreens.AfterCombatProgramTexts,
            PodHostScreens.CastProgram, PodHostScreens.SpellNames);
        PodHostScreens.AttachItems(new PodHooks(), PodProgram.Open(PodData.Dir!)!);
        return (g, player, () => (PodHostScreens.ItemName, PodHostScreens.ItemNameDetect, PodHostScreens.AfterCombatProgramTexts,
            PodHostScreens.CastProgram, PodHostScreens.SpellNames) = saved);
    }

    private static void Memorise(EclCharacter c, int spell)
    {
        for (int k = 0; k <= 0x8C; k++)
            c[0x1E + k] = 0;
        c[0x1E] = (byte)spell;
    }

    [PodFact]
    public void Camp_cast_announces_picks_the_target_and_spends_the_spell()
    {
        if (Start() is not { } s)
            return;
        var (g, p, restore) = s;
        try
        {
            var party = g.Memory.Party!;
            var kit = g.Kit!;
            // a spell on one member (target mode 2) that Core models: the first such id
            int spell = Enumerable.Range(1, FightSpells.PodLastId).First(id => kit.Spells[id].Target == 2 && FightSpells.PodModelled(id));
            party.CurrentIndex = 0;
            var caster = party.Current!;
            caster[0x1EE] = 1;
            Memorise(caster, spell);
            g.Memory.PodGlobals[0x11] = 3;
            var outcome = PodHostScreens.CampCastSpell(g, spell);
            Assert.Equal(CampCast.Outcome.Cast, outcome);
            Assert.Equal(0x80 | spell, caster[0x1E]); // spent, kept pending (tpov_00ec:186d bit 7)
            int name = p.Log.IndexOf("print " + caster.Name);
            Assert.True(name >= 0 && p.Log[name + 1] == "print casts"); // the announce tpov_00bb:6cf9: the name, DS:14A8
            Assert.Contains("print " + PodHostScreens.SpellName(spell), p.Log);
            Assert.DoesNotContain(p.Log, l => l.Contains("SPELL ", StringComparison.Ordinal));
            Assert.Contains("pick Cast Spell on whom", p.Log); // CS:10D3 of tpov_00bb
            // tpov_00bb:1156: tpov_00ec:3497(prompt, 1, 1, var DS:AD3B) from the caster (no remembered target), the
            // words DS:2BB6
            var (words, args) = Assert.Single(p.Picks);
            Assert.Equal(new GoldBox.Core.Explore.PodPickArgs(0, true, true), args);
            Assert.Equal(["Select", "Exit"], words);
            Assert.DoesNotContain(p.Log, l => l.StartsWith("refused", StringComparison.Ordinal));
        }
        finally
        {
            restore();
        }
    }

    /// <summary>The slots left before Memorize (0x44EEB, <c>tpov_006b:05c9</c>): each line has its class's name, and a level without slots stays blank.</summary>
    [PodFact]
    public void Slot_lines_name_their_class()
    {
        if (Start() is not { } s)
            return;
        var (g, p, restore) = s;
        try
        {
            PodHostScreens.ShowSlots(g, [new(0, ["2", " ", "11", " ", " ", " ", " ", " ", " "]), new(DqkCamp.DeityClass, ["1"]), new(PodSlotRow.Moon, ["3"])]);
            Assert.Equal(["1,18 10:     Cleric : 2     11", "1,19 10:    Special : 1", "1,20 10:      Bonus : 3"], p.At);
            Assert.Equal(["key", "clear"], p.Log[^2..]);
        }
        finally
        {
            restore();
        }
    }

    [Fact]
    public void The_title_line_fits_the_screen()
    {
        string[] words = ["Play", "Demo"];
        string wide = "Version 9.9" + new string(' ', 8) + "Month 11,22"; // 30 characters: just fits
        Assert.Equal(wide, PodGameFlow.FitTitle(wide, words));
        Assert.Equal(wide, PodGameFlow.FitTitle(wide.Replace("Month", " Month"), words));
        Assert.Equal("Short", PodGameFlow.FitTitle("Short ", words));
    }

    /// <summary>Restoration (102) from the camp gives a lost level back (<see cref="PodRestoration"/>); until s236 only the fight's
    /// spells were wired to it, so in camp the spell was spent for nothing.</summary>
    [PodFact]
    public void Restoration_in_camp_gives_a_level_back()
    {
        if (Start() is not { } s)
            return;
        var (g, p, restore) = s;
        try
        {
            g.Memory.Party!.CurrentIndex = 0;
            var caster = g.Memory.Party.Current!; // the pick (0) is the caster
            caster[0x1EE] = 1;
            int k = Enumerable.Range(0, 7).First(i => caster[0x151 + i] > 1);
            byte level = caster[0x151 + k];
            caster[0x15F + k] = (byte)(level + 1);
            Memorise(caster, 102);
            Assert.Equal(CampCast.Outcome.Cast, PodHostScreens.CampCastSpell(g, 102));
            Assert.Equal(level + 1, caster[0x151 + k]);
        }
        finally
        {
            restore();
        }
    }

    /// <summary>Cure Light Wounds (<c>tpov_00bb:1dd6</c>) ends in <c>tpov_00ec:296e</c>: "is partially healed" below the
    /// maximum, "is fully healed" at it (CS:295A / CS:294A); the camp showed the event's name until s215.</summary>
    [PodFact]
    public void Cure_light_wounds_says_partially_or_fully_healed_tpov_00ec_296e()
    {
        if (Start() is not { } s)
            return;
        var (g, p, restore) = s;
        try
        {
            var party = g.Memory.Party!;
            party.CurrentIndex = 0;
            var caster = party.Current!; // the pick (0) is the caster
            caster[0x1EE] = 1;
            g.Memory.PodGlobals[0x11] = 3;
            caster[0xB2] = 100;
            caster[0x1FC] = 50; // 1d8 leaves it below the maximum
            Memorise(caster, 3);
            Assert.Equal(CampCast.Outcome.Cast, PodHostScreens.CampCastSpell(g, 3));
            Assert.Contains("print " + caster.Name + " is partially healed", p.Log);
            Assert.DoesNotContain(p.Log, l => l.EndsWith(" Healed", StringComparison.Ordinal));
            p.Log.Clear();
            caster[0x1FC] = 99; // 1d8 reaches the maximum
            Memorise(caster, 3);
            Assert.Equal(CampCast.Outcome.Cast, PodHostScreens.CampCastSpell(g, 3));
            Assert.Equal(100, caster[0x1FC]);
            Assert.Contains("print " + caster.Name + " is fully healed", p.Log);
            Assert.DoesNotContain(p.Log, l => l.EndsWith(" Healed", StringComparison.Ordinal));
        }
        finally
        {
            restore();
        }
    }

    [Fact]
    public void HealedKey_picks_by_hit_points()
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        c[0xB2] = 40;
        c[0x1FC] = 40;
        Assert.Equal("CombatMsg.FullyHealed", PodHostScreens.HealedKey(c));
        c[0x1FC] = 39;
        Assert.Equal("CombatMsg.PartiallyHealed", PodHostScreens.HealedKey(c));
    }

    [PodFact]
    public void Combat_only_spell_asks_lose_it_and_yes_spends_it()
    {
        if (Start() is not { } s)
            return;
        var (g, p, restore) = s;
        try
        {
            var party = g.Memory.Party!;
            var kit = g.Kit!;
            int spell = Enumerable.Range(1, FightSpells.PodLastId).First(id => kit.Spells[id].Target == 0);
            party.CurrentIndex = 0;
            var caster = party.Current!;
            Memorise(caster, spell);
            p.Answers.Enqueue(1); // No: kept
            Assert.Equal(CampCast.Outcome.CombatOnly, PodHostScreens.CampCastSpell(g, spell));
            Assert.Equal(spell, caster[0x1E]);
            p.Answers.Enqueue(0); // Yes: forgotten (pending)
            PodHostScreens.CampCastSpell(g, spell);
            Assert.Equal(0x80 | spell, caster[0x1E]);
            Assert.Contains("print Can't be cast here...", p.Log); // DS:1404
            Assert.Contains(p.Log, l => l.StartsWith("menu Lose it? |", StringComparison.Ordinal)); // DS:13DB
            Assert.DoesNotContain("print casts", p.Log); // no announce
        }
        finally
        {
            restore();
        }
    }

    /// <summary>Without the game's folder a refusal reads in words, never as the text's code offset ("[0905]").</summary>
    [PodFact]
    public void Camp_refusals_have_words_without_the_program()
    {
        if (Start() is not { } s)
            return;
        var (g, _, restore) = s;
        try
        {
            PodHostScreens.CastProgram = null;
            int[] all = [PodCampSpells.CastNoneText, PodCampSpells.MemorizeNoneText, PodCampSpells.ScribeNoneText, PodCampSpells.ScribeKnownText,
                PodCampSpells.ScribeMarkedText, PodCampSpells.ScribeLevelText, PodCampSpells.DisplayNoneText];
            Assert.All(all, at => Assert.Matches("^[^\\[]{5,}$", PodHostScreens.MagicText(g, at)));
        }
        finally
        {
            restore();
        }
    }

    [PodFact]
    public void Spell_names_are_the_programs()
    {
        if (Start() is not { } s)
            return;
        var (_, _, restore) = s;
        try
        {
            Assert.Equal("Bless", PodHostScreens.SpellName(1)); // DS:53CD + 0x23
            Assert.Equal("has no spells memorized", PodHostScreens.MagicText(PodCampSpells.CastNoneText)); // CS:04DA of tpov_006b
            Assert.Equal("You can not scribe that spell.", PodHostScreens.MagicText(PodCampSpells.ScribeLevelText));
            Assert.Equal("<No Spell Effects>", PodHostScreens.MagicText(PodCampSpells.DisplayNoneText));
            var rows = new List<CampSpellRow> { new(1, false, null, null) { Count = 2 } };
            Assert.Equal("Bless (2)", GoldBox.Core.Shell.ShellMagic.RowText(rows[0], PodHostScreens.SpellName)); // the shell's list row
        }
        finally
        {
            restore();
        }
    }

    [PodFact]
    public void Who_makes_the_picked_member_current()
    {
        if (Start() is not { } s)
            return;
        var (g, p, restore) = s;
        try
        {
            g.Memory.Party!.CurrentIndex = 0;
            p.Pick = 2;
            new PodGameHost(g).Who("Who?"); // tpov_0040:1bb5: tpov_00ec:3497(prompt, 0, 0, var DS:9CEE)
            Assert.Equal(2, g.Memory.Party.CurrentIndex);
            Assert.Equal(GoldBox.Core.Explore.PodPickArgs.Who(0), p.Picks[^1].Args);
            p.Pick = null;
            new PodGameHost(g).Who("Who?");
            Assert.Equal(2, g.Memory.Party.CurrentIndex); // nobody: kept
        }
        finally
        {
            restore();
        }
    }
}
