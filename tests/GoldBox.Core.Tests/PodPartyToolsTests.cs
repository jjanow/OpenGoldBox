using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The party tools on PoD (docs/party-tools.md section 6c, <see cref="PodPartyTools"/>): LEVEL UP through PoD's training
/// <c>tpov_0075:4638</c>, FIX STATS and the after-tool pass through PoD's recalculations, ENCAMP-FIX through the heal
/// <c>tpov_00e2:212c</c>, FIX DRAIN through Restoration <c>tpov_00bb:4eb8</c>, RACE HACK, INVENTORY COPY and AUTO-AMMO
/// with PoD's codes. The program's tables come from the private recalculation fixture's data segment.
/// </summary>
public class PodPartyToolsTests
{
    private static readonly Lazy<byte[]?> Ds = new(() =>
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "recalc.json.gz");
            if (!File.Exists(p))
                continue;
            using var gz = new GZipStream(File.OpenRead(p), CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gz);
            return Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        }
        return null;
    });

    public sealed class DsFactAttribute : FactAttribute
    {
        public DsFactAttribute()
        {
            if (Ds.Value is null)
                Skip = "needs the private fixture pod/program-v1.10/recalc.json.gz";
        }
    }

    private static EclCharacter Member(byte race = 5, byte cls = 2, byte level = 1, int xp = 0)
    {
        var r = new byte[0x1FE];
        for (int i = 0x10; i < 0x1C; i++)
            r[i] = 15;
        r[0xAD] = race;
        r[0x151 + cls] = level;
        r[0x17C] = r[0xB2] = r[0x1FC] = 10;
        BitConverter.TryWriteBytes(r.AsSpan(0x172), xp);
        var c = new EclCharacter(r, 0x1FE);
        Assert.True(PartyTools.IsPod(c));
        return c;
    }

    private static int Xp(EclCharacter c) => BitConverter.ToInt32(c.Record, 0x172);

    [DsFact]
    public void Pod_level_up_through_training_tpov_0075_4638_raises_several_levels_and_keeps_the_experience()
    {
        var tr = new PodTraining(Ds.Value!);
        var recalc = new PodRecalc(Ds.Value!);
        var c = Member(xp: tr.ExperienceFor(2, 6) + 5);
        Assert.Equal(PodTraining.Refusal.None, tr.Check(c, false).Refusal);
        Assert.NotEmpty(PodPartyTools.CanRise(c, tr));
        int n = PodPartyTools.LevelUp(c, tr, recalc, _ => 0, list => list[0]);
        Assert.Equal(5, n);
        Assert.Equal(6, c.Record[0x153]);
        Assert.Equal(tr.ExperienceFor(2, 6) + 5, Xp(c));
        Assert.Equal(0, PodPartyTools.Trainable(c, tr));
        Assert.True(c.Record[0xB2] > 10);
        Assert.NotEqual(0, c.Record[0xAC]); // the class recalculation tpov_0102:02f5 ran (THAC0 base)
    }

    [DsFact]
    public void Pod_level_up_of_a_magic_user_takes_a_spell_from_the_learn_list_tpov_00bb_09de()
    {
        var tr = new PodTraining(Ds.Value!);
        var recalc = new PodRecalc(Ds.Value!);
        var c = Member(cls: 5, xp: tr.ExperienceFor(5, 2));
        var offered = new List<IReadOnlyList<int>>();
        PodPartyTools.LevelUp(c, tr, recalc, _ => 0, list =>
        {
            offered.Add(list);
            return list[^1];
        });
        Assert.Equal(2, c.Record[0x156]);
        Assert.Single(offered);
        Assert.All(offered[0], id => Assert.Equal(2, recalc.D(PodRecalc.Spells + id * 16)));
        Assert.Equal(1, c.Record[0xB2 + offered[0][^1]]);
        Assert.DoesNotContain(offered[0][^1], PodPartyTools.Learnable(c.Record, recalc));
    }

    [DsFact]
    public void Pod_fix_drain_through_restoration_tpov_00bb_4eb8_gives_back_every_drained_level()
    {
        var tr = new PodTraining(Ds.Value!);
        var recalc = new PodRecalc(Ds.Value!);
        var c = Member(level: 3, xp: tr.ExperienceFor(2, 3));
        var r = c.Record;
        r[0x15F + 2] = 6;                 // fighter level 6 before the drain
        r[0x17A] = 40;                    // and 40 maximum HP
        BitConverter.TryWriteBytes(r.AsSpan(0x176), tr.ExperienceFor(2, 6) + 100);
        Assert.True(PodRestoration.Drained(r));
        Assert.Equal(3, PodPartyTools.FixDrain(c, tr, recalc));
        Assert.Equal(6, r[0x153]);
        Assert.False(PodRestoration.Drained(r));
        Assert.True(r[0xB2] > 10 && r[0xB2] <= 40);
        Assert.Equal(tr.ExperienceFor(2, 6) + 100, Xp(c)); // the last level back: the experience before the drain
        Assert.Equal(0, PodPartyTools.FixDrain(c, tr, recalc));
    }

    /// <summary>PoD tpov_00e2:212c: the encamp-fix heals to the maximum; a dead member (status 2) is not healed.</summary>
    [Fact]
    public void Pod_encamp_fix_through_the_heal_tpov_00e2_212c()
    {
        var c = Member();
        c.Record[0xB2] = 30;
        Assert.Equal(20, PodPartyTools.EncampFix(c));
        Assert.Equal(30, c.Record[0x1FC]);
        var dead = Member();
        dead.Record[0xB2] = 30;
        dead.Record[0x1ED] = 2;
        Assert.Equal(0, PodPartyTools.EncampFix(dead));
        var dying = Member();                 // dying, out of play: unconscious, then back (outside a fight)
        dying.Record[0x1ED] = 5;
        dying.Record[0x1FC] = 0;
        Assert.Equal(10, PodPartyTools.EncampFix(dying));
        Assert.Equal(0, dying.Record[0x1ED]);
        Assert.Equal(1, dying.Record[0x1EE]);
    }

    [Fact]
    public void Pod_race_hack_makes_races_0_to_4_human_5_and_leaves_the_monster_race()
    {
        for (byte race = 0; race <= 4; race++)
        {
            var c = Member(race: race);
            Assert.Equal(race, PartyTools.RaceHack(c));
            Assert.Equal(PodPartyTools.Human, c.Record[0xAD]);
            PartyTools.RestoreRace(c, race);
            Assert.Equal(race, c.Record[0xAD]);
        }
        Assert.Null(PartyTools.RaceHack(Member(race: 5)));
        Assert.Null(PartyTools.RaceHack(Member(race: 6)));
    }

    [Fact]
    public void Pod_auto_ammo_tops_up_arrows_bolts_and_darts_up_to_plus_2()
    {
        var c = Member();
        byte[] Item(byte type, byte plus, byte count)
        {
            var it = new byte[0x3F];
            it[0x2E] = type;
            it[0x32] = plus;
            it[0x39] = count;
            return it;
        }
        c.Items.AddRange([Item(0x1E, 2, 3), Item(0x0C, 0, 1), Item(0x4A, 1, 5), Item(0x05, 0, 2), Item(0x1E, 3, 4),
            Item(0x49, 0, 4)]);
        Assert.Equal(4, PartyTools.TopUpAmmo(c, 50, PodPartyTools.AutoAmmoMaxPlus));
        Assert.Equal([50, 50, 50, 50, 4, 4], c.Items.Select(i => (int)i[0x39]));
    }

    /// <summary>PoD's carry test tpov_00aa:2dd0 refuses a new item at 16: the copy stops there, unreadied.</summary>
    [Fact]
    public void Pod_inventory_copy_stops_at_16_items_unreadied()
    {
        var from = Member();
        var to = Member();
        for (int i = 0; i < 10; i++)
        {
            from.Items.Add(new byte[0x3F]);
            from.Items[^1][0x34] = 1;
            to.Items.Add(new byte[0x3F]);
        }
        Assert.Equal(6, PartyTools.CopyInventory(from, to));
        Assert.Equal(16, to.Items.Count);
        Assert.All(to.Items, it => Assert.Equal(0, it[0x34]));
    }

    [DsFact]
    public void Pod_fix_stats_runs_the_class_recalculation_tpov_0102_02f5_and_the_stat_pass_tpov_00ec_0ebf()
    {
        var recalc = new PodRecalc(Ds.Value!);
        var c = Member(level: 7);
        c.Record[0x132] = 0;
        PodPartyTools.FixStats(c, recalc);
        Assert.NotEqual(0, c.Record[0x132]);   // the saves
        Assert.Equal(3, c.Record[0x168]);      // a fighter above 6 attacks 3 per 2 rounds
        Assert.Equal(1, c.Record[0x1FD]);      // the movement: base 0, the party side's floor of 1 (tpov_00ec:12e6)
    }
}
