using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>PoD's rest scribe step (PoD tpov_00b2:08a2) after the spend (PoD tpov_00bb:6c6b) drops a used-up scroll:
/// the program's walk ends there (an original bug, docs/re/original-bugs.md "Pools of Darkness (camp)"); the engine
/// walks on.</summary>
public class PodCampScribeTests
{
    private sealed class Ui : ICampRestUi
    {
        public List<int> Scribes { get; } = [];
        public bool ChooseRestTime(RestTimeMenu menu) => true;
        public bool StopAsked() => false;
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone) { }
        public void Memorised(EclCharacter c, int spell) { }
        public void Scribed(EclCharacter c, int spell) => Scribes.Add(spell);
        public void Interrupted() { }
    }

    private static (EclCharacter, byte[], byte[]) Member()
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE);
        var used = new byte[EclCharacter.ItemRecordSize];
        used[0x2E] = PodScrolls.MageScroll;
        used[PodScrolls.NameCode] = 100; // one spell left: the spend drops it
        used[0x3C] = 0x83;
        var next = new byte[EclCharacter.ItemRecordSize];
        next[0x2E] = PodScrolls.MageScroll;
        next[PodScrolls.NameCode] = 102;
        next[0x3D] = 0x85;
        c.Items.Add(used);
        c.Items.Add(next);
        return (c, used, next);
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 0)]
    public void The_scribe_walk_goes_on_after_a_dropped_scroll(bool asProgram, int level)
    {
        var (c, used, next) = Member();
        var rest = new PodCampRest(new EclMemory(profile: EclProfiles.Pod110), new CampState(), id => id == 5 ? 4 : 1)
        {
            Readable = PodScrolls.Readable,
            SpendScroll = PodScrolls.Spend,
            AsProgram = asProgram,
        };
        var ui = new Ui();
        bool done = false;
        Assert.Equal(level, rest.FinishScribe(c, ref done, ui));
        Assert.True(done);
        Assert.Equal([3], ui.Scribes);
        Assert.Equal(1, c.Record[0xB2 + 3]);
        Assert.DoesNotContain(used, c.Items);
        Assert.Equal(0x85, next[0x3D]);
    }

    [Fact]
    public void The_spend_clears_the_last_byte_holding_the_spell_PoD_tpov_00bb_6c6b()
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE);
        var it = new byte[EclCharacter.ItemRecordSize];
        it[PodScrolls.NameCode] = 0xD3;
        it[0x3C] = 0x85;
        it[0x3E] = 0x05;
        c.Items.Add(it);
        PodScrolls.Spend(c, it, 5);
        Assert.Equal([0x85, 0, 0], it[0x3C..0x3F]);
        Assert.Equal(0xD2, it[PodScrolls.NameCode]);
        Assert.Contains(it, c.Items);
    }
}
