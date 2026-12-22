using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Core.Sound;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>CoK's one way out for sounds (<see cref="CokClientSound"/>, docs/re/sound.md section 13.7) and its title's pages.</summary>
public class CokClientSoundTests
{
    /// <summary>A cue's number is its cue word's value (DS:1E46..1E60 = 255, 0..12), the numbers the Amiga device takes too.</summary>
    [Theory]
    [InlineData(SoundCue.Stop, 255)]
    [InlineData(SoundCue.Cast, 2)]
    [InlineData(SoundCue.Damage, 3)]
    [InlineData(SoundCue.Effect, 4)]
    [InlineData(SoundCue.Body, 5)]
    [InlineData(SoundCue.MissileOut, 6)]
    [InlineData(SoundCue.Impact, 7)]
    [InlineData(SoundCue.LightningBolt, 8)]
    [InlineData(SoundCue.Miss, 9)]
    [InlineData(SoundCue.Step, 10)]
    [InlineData(SoundCue.Fireball, 11)]
    [InlineData(SoundCue.MissileIn, 12)]
    public void A_cue_is_sent_as_its_command_number(SoundCue cue, int number)
    {
        var sent = new List<int>();
        var sound = new CokClientSound(null) { Sent = sent.Add };
        sound.Cue(cue);
        Assert.Equal([number], sent);
        Assert.Equal(cue, CokClientSound.CueOf(number));
    }

    [Fact]
    public void Commands_the_unit_plays_nothing_for_are_dropped()
    {
        var sent = new List<int>();
        var sound = new CokClientSound(null) { Sent = sent.Add };
        foreach (int n in (int[])[13, 14, 15, 16, 254])
            sound.Command(n);
        Assert.Empty(sent);
    }

    /// <summary>Where the Amiga program looks further, its device gets the word (null: nothing) in place of the cue; a DOS
    /// device gets the cue alone, and no word of the Amiga's own.</summary>
    [Fact]
    public void The_amigas_words_replace_the_cue_on_its_device_only()
    {
        foreach (bool amiga in new[] { true, false })
        {
            var (sent, words) = (new List<int>(), new List<int>());
            ISoundSink sound = new CokClientSound(null) { AmigaDevice = amiga, Sent = sent.Add, SentWord = words.Add };
            sound.Cue(SoundCue.Step, 18);
            sound.Cue(SoundCue.MissileIn, null);
            sound.AmigaWord(CokAmigaSound.TurnWord);
            sound.Cue(SoundCue.Impact);
            Assert.Equal(amiga ? [7] : [10, 12, 7], sent);
            Assert.Equal(amiga ? [18, 21] : [], words);
        }
    }

    /// <summary>A module without the Amiga file has no Amiga device: a word with no output does nothing.</summary>
    [Fact]
    public void Without_an_output_a_word_is_silent()
    {
        var words = new List<int>();
        ISoundSink sound = new CokClientSound(null) { SentWord = words.Add };
        sound.AmigaWord(CokAmigaSound.GateWord);
        Assert.Empty(words);
    }

    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, GoldBox.Core.Ecl.EclCharacter creature, bool auto) { }
    }

    /// <summary>The damage message (<c>h63:280a</c>): word 3 with effect 0x42 or 0x55 being added or spell 0x33 being cast,
    /// else 19; an effect's message stays the plain cue.</summary>
    [Theory]
    [InlineData(0, 0, 19)]
    [InlineData(0x42, 0, 3)]
    [InlineData(0x55, 0, 3)]
    [InlineData(0, 0x33, 3)]
    [InlineData(0x40, 0x2F, 19)]
    public void The_damage_message_sounds_by_the_effect_and_the_spell(byte effect, byte spell, int word)
    {
        var log = new SoundLog();
        var fight = new Fight(new GoldBox.Core.Ecl.EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry())
        { Program = FightProgram.Cotab, Cok = true };
        var fx = new EffectHandlers(_ => 0);
        fight.Spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), fx, _ => 0);
        fight.State.Sound = log;
        fx.Cells.PendingEffect = effect;
        fx.Cells.Spell = spell;
        fight.State.PendingDamage = 5;
        var chooser = new CombatChooser(_ => null, new CombatView { Speed = 1, Fight = fight });
        var c = new GoldBox.Core.Ecl.EclCharacter { Name = "Baaz", [FightRules.InPlay] = 1 };
        chooser.EffectMessage(c, EffectEvent.NonWeaponDamage);
        Assert.Equal(["(", "Damage", ")"], log.Calls);
        Assert.Equal([word], log.AmigaWords);
        chooser.EffectTextMessage(c, "x");
        Assert.Equal(["Effect"], log.Calls.Skip(4).Take(1));
        Assert.Single(log.AmigaWords);
    }

    /// <summary>The downed picture plays the body's sound in the Client (<see cref="FightState.FrontEndPlaysDowned"/>): the
    /// word by the icon size, also once Core has taken the creature off the map (the size last seen).</summary>
    [Theory]
    [InlineData(1, false, 9)]
    [InlineData(2, false, 11)]
    [InlineData(4, false, 12)]
    [InlineData(2, true, 11)]
    [InlineData(4, true, 12)]
    public void The_downed_picture_sounds_by_the_creatures_size(int size, bool offTheMap, int word)
    {
        var c = new GoldBox.Core.Ecl.EclCharacter { Name = "Ogre", [FightRules.InPlay] = 1, [FightRules.Hostile] = 1, [0x11B] = 9 };
        var memory = new GoldBox.Core.Ecl.EclMemory { Party = new GoldBox.Core.Ecl.EclParty { CurrentIndex = 0 } };
        memory.Party.Members.Add(c);
        var map = new CombatMap(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64],
            new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60])) { SlotCount = 1 };
        map.SetSlotCreature(1, c);
        map.SetSlotPosition(1, 10, 10);
        map.SetSlotSize(1, size);
        map.Rebuild();
        var log = new SoundLog();
        var fight = new Fight(memory, new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), map)
        { Program = FightProgram.Cotab, Cok = true };
        fight.State.Sound = log;
        fight.State.FrontEndPlaysDowned = true;
        var chooser = new CombatChooser(_ => null, new CombatView { Speed = 1, Fight = fight });
        chooser.CokExplodes(c); // a message with the creature still up: its square and size are remembered
        c[FightRules.InPlay] = 0;
        if (offTheMap)
            map.Downed(c, fight.State, sound: false);
        chooser.AttackEnd(new AttackMessage(c, c, 0, 5, true, true, false), down: true);
        Assert.Equal(["(", "Body", ")"], log.Calls);
        Assert.Equal([word], log.AmigaWords);
    }

    [Fact]
    public void The_title_holds_every_effect_and_starts_without_output_or_song()
    {
        var sent = new List<int>();
        var sound = new CokClientSound(null, () => null) { Sent = sent.Add };
        Assert.False(sound.StartTitle());
        sound.Cue(SoundCue.Step); // DS:5780
        sound.EmptyResident(SoundCue.Cast);
        Assert.Empty(sent);
        sound.StopTitle();
        sound.Cue(SoundCue.Step);
        Assert.Equal([10], sent);
    }

    [Fact]
    public void The_title_pages_wait_5_10_10_10_seconds_and_a_key_ends_it()
    {
        var t = new CokTitle();
        var seen = new List<(int, CokTitleStep)>();
        for (int s = 0; s <= 36; s++)
        {
            t.Advance(TimeSpan.FromSeconds(s));
            if (seen.Count == 0 || seen[^1].Item2 != t.Step)
                seen.Add((s, t.Step));
        }
        Assert.Equal([(0, CokTitleStep.Logo), (5, CokTitleStep.Name), (15, CokTitleStep.Party), (25, CokTitleStep.Credits), (35, CokTitleStep.Done)], seen);
        var k = new CokTitle();
        k.Advance(TimeSpan.Zero);
        k.Key(TimeSpan.FromSeconds(1));
        Assert.Equal(CokTitleStep.Done, k.Step);
        Assert.Equal(Enumerable.Range(0, CokTitle.CreditTexts), CokTitle.CreditLines.Select(l => l.Text).Distinct().Order());
    }

    /// <summary>A module without the pictures or the credits' texts: the caller opens the menu, no title.</summary>
    [Fact]
    public void Without_pictures_the_title_is_empty() =>
        Assert.True(new CokTitleScreen([null, null, null, null], [0, 0, 0, 0], null, _ => null, () => { }).Empty);
}
