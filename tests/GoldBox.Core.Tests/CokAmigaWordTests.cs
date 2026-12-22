using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Core.Tests;

/// <summary>
/// The words Champions of Krynn's Amiga program plays where it looks further than the DOS cue, at the engine's own call
/// sites (docs/re/sound.md section 14.5; <see cref="SoundLog.AmigaWords"/>), with the DOS calls beside them as they were
/// (<see cref="SoundLog.Calls"/>). The damage message's word is the Client's (<c>CokClientSoundTests</c>).
/// </summary>
public sealed class CokAmigaWordTests
{
    private static EclCharacter Creature() => new(new byte[0x199], 0x199, CreatureLayout.Cok) { [FightRules.InPlay] = 1 };

    private static CombatMap Map(params (EclCharacter C, int X, int Y, int Size)[] at)
    {
        var map = new CombatMap(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64],
            new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]));
        for (int y = 0; y < CombatArena.Height; y++)
            for (int x = 0; x < CombatArena.Width; x++)
                map.Arena[x, y] = 0x17;
        for (int i = 0; i < at.Length; i++)
        {
            map.SetSlotCreature(i + 1, at[i].C);
            map.SetSlotPosition(i + 1, at[i].X, at[i].Y);
            map.SetSlotSize(i + 1, at[i].Size);
        }
        map.SlotCount = at.Length;
        map.Rebuild();
        return map;
    }

    private static (Fight Fight, SoundLog Log) NewFight(IFightGeometry geometry)
    {
        var log = new SoundLog();
        var fight = new Fight(new EclMemory(profile: EclProfiles.Cok12), new EncounterState(), new BaseItemTable(new byte[128 * 16]),
            _ => 0, new EndActionsController(), geometry) { Cok = true, Program = FightProgram.Cotab };
        fight.State.Sound = log;
        return (fight, log);
    }

    [Theory]
    [InlineData(1, 17)]
    [InlineData(2, 18)]
    [InlineData(4, 18)]
    public void A_combat_step_sounds_by_the_creatures_size(int size, int word)
    {
        var c = Creature();
        var map = Map((c, 10, 10, size));
        var (fight, log) = NewFight(map);
        new FightMoves(map).MoveOneCotab(fight, c, 2);
        Assert.Equal(["Step"], log.Calls);
        Assert.Equal([word], log.AmigaWords);
    }

    [Theory]
    [InlineData(5, "MissileIn")]
    [InlineData(2, "Miss")]
    [InlineData(0x1C, "MissileOut")]
    public void A_missiles_start_is_silent_on_the_amiga_and_its_type_sounds(byte type, string second)
    {
        var (a, d) = (Creature(), Creature());
        var geometry = new GridGeometry();
        geometry.Place(a, 0, 0);
        geometry.Place(d, 1, 0);
        var (fight, log) = NewFight(geometry);
        d.Hp = 50;
        var ammo = new byte[63];
        ammo[0x2E] = type;
        fight.Attack(a, d, ammo: ammo);
        Assert.Equal(["MissileIn", second], log.Calls.Take(2));
        Assert.Equal([null], log.AmigaWords); // the second is a plain cue (CokAmigaSound.CueWord)
    }

    [Theory]
    [InlineData(1, 3, 1, 10)] // a character's level
    [InlineData(1, 0, 2, 8)]
    [InlineData(1, 0, 3, 9)]
    [InlineData(2, 0, 9, 11)]
    [InlineData(3, 0, 9, 11)]
    [InlineData(4, 0, 9, 12)]
    [InlineData(0, 0, 9, null)]
    public void A_downed_creature_sounds_by_size_level_and_rolled_hit_points(int size, byte level, byte rolled, int? word)
    {
        var c = Creature();
        c[0xD6] = level;
        c[0x11B] = rolled;
        var map = Map((c, 10, 10, size));
        var (fight, log) = NewFight(map);
        map.Downed(c, fight.State);
        Assert.Equal(["(", "Body", ")"], log.Calls);
        Assert.Equal([word], log.AmigaWords);
    }

    /// <summary>Handler 76's gate (<c>h27:2f4a</c>): before the entry into the fight, whether or not it succeeds.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_gated_creature_sounds_only_on_the_amiga(bool comesIn)
    {
        var (c, foe, wait) = (Creature(), Creature(), Creature());
        c[0x62] = 20;
        c[0x197] = 3;
        foe[0x18A] = 1;
        wait[0x188] = EffectHandlers.CokWaiting;
        var map = Map((c, 10, 10, 1), (foe, 20, 12, 1), (wait, 0, 0, 0));
        var (fight, log) = NewFight(map);
        int seen = -1;
        var fx = new EffectHandlers(_ => 0)
        {
            Cotab = true, Cok = true, InCombat = true, List = () => [c, foe, wait], Geometry = map,
            CokGateSeam = (_, _, _) => { seen = log.AmigaWords.Count; return comesIn; },
        };
        fx.Attach(fight);
        fx.List = () => [c, foe, wait];
        fx.CallHandler(76, c, null, false);
        Assert.Equal(1, seen);
        Assert.Equal([CokAmigaSound.GateWord], log.AmigaWords);
    }

    /// <summary>The real turning on CoK's kit: word 21 for each creature turned, a downed word for each destroyed.</summary>
    [CokFact]
    public void Each_creature_turned_sounds_only_on_the_amiga()
    {
        int turned = 0;
        for (uint seed = 1; seed <= 12; seed++)
        {
            var f = new CokFightFixture(monster: 26, count: 3, disk: 1, seed: seed);
            var fight = f.Create();
            var log = new SoundLog();
            fight.State.Sound = log;
            CokTurnUndead.Run(fight, f.Party[4], fight.CokTurn);
            int fled = f.Monsters.Count(m => m[FightRules.Status] == (byte)CreatureStatus.Fled);
            Assert.Equal(fled, log.AmigaWords.Count(w => w == CokAmigaSound.TurnWord));
            turned += fled;
        }
        Assert.True(turned > 0, "no skeleton fled in 12 seeds");
    }

    /// <summary>What the damage message's word reads in a real fight: the spells' effect engine is the fight's own, and its
    /// cell holds the effect last added.</summary>
    [CokFact]
    public void The_kits_fight_keeps_the_effect_being_added_where_the_damage_message_reads_it()
    {
        var f = new CokFightFixture();
        var fight = f.Create();
        var spells = Assert.IsType<FightSpells>(fight.Spells);
        Assert.Same(fight.Effects, spells.Effects);
        Assert.True(spells.Effects.AddEffectWithMessage(f.Monsters[0], 0x42, 5, 0, false, 0, false));
        Assert.Equal(3, CokAmigaSound.MessageWord(spells.Effects.Cells.PendingEffect, spells.Effects.Cells.Spell));
    }

    public sealed class DisksFactAttribute : FactAttribute
    {
        public DisksFactAttribute()
        {
            if (Disks is null)
                Skip = "needs the player's Champions of Krynn Amiga v1.0 disks, unpacked: set GOLDBOX_COK_AMIGA_DIR";
        }
    }

    private static readonly string? Disks = Environment.GetEnvironmentVariable("GOLDBOX_COK_AMIGA_DIR") is { Length: > 0 } d
        && CotabAmigaSoundImport.Find(d, "game") is not null ? d : null;

    /// <summary>The song with every effect in turn over it, two at a time, at the level all Amiga devices share
    /// (<see cref="PaulaSynth"/>: two channels a side at half scale each): neither side leaves −1..1.</summary>
    [DisksFact]
    public void The_song_and_the_one_shot_effects_mix_without_clipping()
    {
        const int rate = 44100;
        var sound = new CokAmigaSound(CokAmigaSoundImport.Read(Disks!), rate);
        var (left, right) = (new float[rate / 10], new float[rate / 10]);
        float peak = 0, alone = 0;
        sound.StartSong(1);
        for (int i = 0; i < 300; i++)
        {
            if (i >= 60)
            {
                sound.Command(2 + i % 21);
                sound.Command(14); // the hit
            }
            Array.Clear(left);
            Array.Clear(right);
            sound.Render(left, right);
            float p = left.Concat(right).Max(Math.Abs);
            peak = Math.Max(peak, p);
            if (i < 60)
                alone = Math.Max(alone, p);
        }
        Assert.True(sound.SongPlaying);
        Assert.InRange(alone, 0.02f, 1f);
        Assert.True(peak > 0.1f && peak <= 1f, $"song alone {alone}, with effects {peak}");
    }
}
