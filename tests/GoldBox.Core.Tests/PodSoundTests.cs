using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's sound unit (GAME.EXE root:5a31, root:5a00, root:6c66, root:6c90, root:6887; docs/re/sound.md section 11.3) and
/// its digitized effects (ZOUNDS.DAX).
/// </summary>
public class PodSoundTests
{
    private sealed class Output : IPodSoundOutput
    {
        public List<string> Calls { get; } = [];
        public bool DigPakPresent { get; set; } = true;
        public void LoadSong(int block) => Calls.Add($"load {block}");
        public void MusicCall(int function) => Calls.Add($"fn {function}");
        public void PlaySample(int block) => Calls.Add($"sample {block}");
        public bool AmigaWords { get; set; }
        public void AmigaWord(int word) => Calls.Add($"amiga {word}");
    }

    [Theory] // PoD Amiga h0:2066c: ECL effects 13 / 14 pass words 14 / 15 (tracks 0 / 1); DOS root:6c90 plays nothing
    [InlineData(13, false, new string[0])]
    [InlineData(14, false, new string[0])]
    [InlineData(13, true, new[] { "amiga 14" })]
    [InlineData(14, true, new[] { "amiga 15" })]
    [InlineData(7, true, new[] { "sample 6" })]
    public void Ecl_effects_13_and_14_start_the_amiga_tracks(int effect, bool amiga, string[] expected)
    {
        var o = new Output { AmigaWords = amiga };
        new PodSoundUnit(o).PlayEffect(effect);
        Assert.Equal(expected, o.Calls);
    }

    [Fact] // docs/re/sound.md section 12: the sites where PoD Amiga plays another word, or one DOS does not have
    public void Amiga_sites_play_their_own_words_only_on_the_amiga_device()
    {
        var dos = new Output();
        var u = new PodSoundUnit(dos);
        u.PlayEffect(PodSoundWords.Thrown, 7);
        u.AmigaOnly(9);
        Assert.Equal(["sample 8"], dos.Calls);
        var amiga = new Output { AmigaWords = true };
        u = new PodSoundUnit(amiga);
        u.PlayEffect(PodSoundWords.Thrown, 7);
        u.AmigaOnly(9);
        Assert.Equal(["amiga 7", "amiga 9"], amiga.Calls);
    }

    [Fact]
    public void A_song_loads_once_and_starts_over_when_asked_again() // PoD root:5a31
    {
        var o = new Output();
        var s = new PodSoundUnit(o);
        s.PlaySong(3);
        s.PlaySong(3);
        s.PlaySong(5);
        Assert.Equal(["load 3", "fn 1", "fn 1", "fn 3", "load 5", "fn 1"], o.Calls);
        Assert.Equal(5, s.Song);
        Assert.Equal(2, s.MusicState);
    }

    [Fact]
    public void Sound_off_refuses_songs_but_not_effects() // PoD root:5a31, root:5a00, root:6887 key 13h
    {
        var o = new Output();
        var s = new PodSoundUnit(o) { Mode = 3 };
        s.PlaySong(2);
        s.ToggleSound();
        Assert.Equal(5, s.Mode);
        s.PlaySong(4);
        s.PlayEffect(7);
        s.ToggleSound();
        Assert.Equal(3, s.Mode);
        Assert.Equal(["load 2", "fn 1", "fn 3", "sample 6"], o.Calls);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 5)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    public void Ctrl_s_turns_the_sound_back_on_only_from_modes_3_and_4(byte mode, byte after) // PoD root:6918
    {
        var s = new PodSoundUnit(new Output()) { Mode = mode };
        s.ToggleSound();
        s.ToggleSound();
        Assert.Equal(after, s.Mode);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(12, true)]
    [InlineData(13, false)]
    [InlineData(14, false)]
    public void Effects_2_to_12_play_block_effect_minus_1(int effect, bool plays) // PoD root:6c90
    {
        var o = new Output();
        var s = new PodSoundUnit(o);
        s.PlaySong(1);
        o.Calls.Clear();
        s.PlayEffect(effect);
        Assert.Equal(plays ? ["fn 3", $"sample {effect - 1}"] : ["fn 3"], o.Calls);
        Assert.Equal(0, s.MusicState);
    }

    [Fact]
    public void Without_digpak_no_effect_plays() // PoD root:6d97
    {
        var o = new Output { DigPakPresent = false };
        new PodSoundUnit(o).PlayEffect(5);
        Assert.Empty(o.Calls);
    }

    /// <summary>Every effect: the 8SVX BODY (the header the program also plays is left out: original-bugs.md), block 4
    /// whole; all at PoD root:6ce0's 9000 Hz.</summary>
    [PodFact]
    public void The_effects_are_the_zounds_bodies()
    {
        var dax = DaxFile.Open(PodData.Open().Find("ZOUNDS.DAX")!);
        int[] bodies = [2364, 454, 1900, 4956, 1756, 1700, 3558, 1240, 1668, 1700, 674];
        for (int b = 1; b <= 11; b++)
        {
            var block = dax.Block(b)!;
            var e = PodEffect.From(block);
            Assert.Equal(bodies[b - 1], e.Samples.Length);
            Assert.True(block.AsSpan(block.Length - e.Samples.Length).SequenceEqual(e.Samples), $"block {b}");
        }
        Assert.Equal(9000, PodEffect.Rate);
    }

    /// <summary>The module's songs and effects (the import's files) give what the game folder gives (PoD root:5b8f,
    /// PoD root:6c90).</summary>
    [PodFact]
    public void The_module_plays_what_the_game_folder_plays()
    {
        var dir = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podsnd-" + Guid.NewGuid().ToString("N")[..8]));
        try
        {
            PodProgramImport.Import(PodData.Dir!, dir);
            for (int song = 1; song <= 8; song++)
            {
                var m = PodMusic.FromModule(dir, song)!;
                var g = PodMusic.FromGame(PodData.Dir!, song)!;
                Assert.Equal(g.Song, m.Song);
                Assert.Equal(g.Pod, m.Pod);
                Assert.Equal(g.AdLib!.Fnums, m.AdLib!.Fnums);
            }
            var dax = DaxFile.Open(PodData.Open().Find("ZOUNDS.DAX")!);
            for (int effect = 2; effect <= 12; effect++)
                Assert.Equal(PodEffect.From(dax.Block(effect - 1)!).Samples, PodMusic.EffectFromModule(dir, effect)!.Samples);
            Assert.Null(PodMusic.EffectFromModule(dir, 13));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Fight_sounds_are_the_programs_effect_words() // tpov_00bb:1407–:14cb, tpov_00a1, tpov_0135:0f25 (s192)
    {
        Assert.Equal(11, PodSoundWords.CastFor(0x2F)); // Fireball: DS:3E00
        Assert.Equal(8, PodSoundWords.CastFor(0x33)); // Lightning Bolt: DS:3DFA
        Assert.Equal(2, PodSoundWords.CastFor(0x01)); // any other: DS:3DEE
        Assert.True(PodSoundWords.CastBursts(0x57));
        Assert.False(PodSoundWords.CastBursts(0x33));
        Assert.Equal((5, 7, 9, 10, 12), (PodSoundWords.Downed, PodSoundWords.Hit, PodSoundWords.Thrown, PodSoundWords.Step,
            PodSoundWords.Arrow));
    }

    [Fact]
    public void A_fights_effects_go_to_the_sound_hook_and_its_cues_to_nothing() // s192
    {
        var hooks = new GoldBox.Data.Pod.PodHooks();
        var calls = new List<string>();
        hooks.Sound = (music, n) => calls.Add($"{(music ? "song" : "effect")} {n}");
        var sink = new GoldBox.Data.Pod.PodFightSound(hooks);
        sink.Cue(SoundCue.Impact);
        sink.BeginResident();
        sink.PodEffect(PodSoundWords.Hit);
        sink.EndResident();
        Assert.Equal(["effect 7"], calls);
    }

    /// <summary>PoD's non-weapon damage <c>tpov_00e2:1d19</c> prints its message through <c>tpov_00ec:2601</c> with flag 0
    /// (<c>:1eac</c>-<c>:1eb5</c>, the routine's only flag-0 caller): in a fight DS:3DFC, effect 9 (Amiga word 4); outside
    /// a fight no sound.</summary>
    [Fact]
    public void Non_weapon_damage_plays_the_flag_0_effect_message_sound_in_a_fight()
    {
        foreach (bool fighting in new[] { true, false })
        {
            var me = new GoldBox.Core.Ecl.EclCharacter(new byte[0x1FE], 0x1FE, GoldBox.Core.Ecl.CreatureLayout.Pod);
            me[GoldBox.Core.Ecl.CreatureField.InPlay] = 1;
            me[GoldBox.Core.Ecl.CreatureField.Hp] = 50;
            var tables = new GoldBox.Core.Game.CombatTables(new byte[66 * GoldBox.Core.Game.CombatTables.TerrainEntrySize],
                new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]);
            var map = new GoldBox.Core.Game.CombatMap(tables);
            map.SetSlotCreature(1, me);
            map.SetSlotPosition(1, 5, 5);
            map.SetSlotSize(1, 1);
            map.SlotCount = 2;
            map.Rebuild();
            var memory = new GoldBox.Core.Ecl.EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Pod110)
                { Party = new GoldBox.Core.Ecl.EclParty { CurrentIndex = 0 } };
            memory.Party.Members.Add(me);
            var fx = new GoldBox.Core.Game.EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
            var fight = new GoldBox.Core.Game.Fight(memory, new GoldBox.Core.Game.EncounterState(),
                new GoldBox.Core.Game.BaseItemTable(new byte[16 * 128]), _ => 0, new GoldBox.Core.Game.EndActionsController(), map, fx);
            fx.Attach(fight);
            fx.InCombat = fighting; // DS:880C = 5 or not (Attach sets it)
            var log = new SoundLog();
            fight.State.Sound = log;
            fx.PodNonWeaponDamage(me, 7, 0, false);
            Assert.Equal(43, me[GoldBox.Core.Ecl.CreatureField.Hp]);
            Assert.Equal(fighting ? ["pod9/a4"] : [], log.Calls);
        }
    }
}
