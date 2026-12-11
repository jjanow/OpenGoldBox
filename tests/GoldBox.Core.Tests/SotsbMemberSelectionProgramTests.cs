using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's member selection <c>tpov_0100:39ae</c> (the character gate's Up / Down, docs/re/sotsb-start-menu.md) run under
/// emulation (<c>tools/scripts/sotsb_member_oracle.py</c>, private fixture <c>sotsb/program-v1.30/member.json</c>) on
/// lists of 0..8 members, every current member, nine keys and the two mouse bytes; replayed through
/// <see cref="PartySelection.SelectSotsb"/>.
/// </summary>
public class SotsbMemberSelectionProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "member.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/member.json";
        }
    }

    [OracleFact]
    public void Member_selection_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, checkedCases = 0;
        foreach (var k in doc.RootElement.GetProperty("members").EnumerateArray())
        {
            n++;
            int size = k.GetProperty("size").GetInt32(), cur = k.GetProperty("current").GetInt32();
            int want = k.GetProperty("after").GetInt32();
            byte key = (byte)k.GetProperty("key").GetInt32();
            bool mouse = k.GetProperty("a602").GetInt32() != 0 && k.GetProperty("a603").GetInt32() != 0;
            if (mouse)
            {
                // Both mouse bytes set: the routine does nothing [?] (not modelled).
                if (want != cur)
                    fails.Add($"case {n}: mouse set, {cur} became {want}");
                continue;
            }
            if (cur == -2)
                continue; // a record outside the list: the Client's index is never one
            if (cur == -1 && key == PartySelection.SotsbDown && size > 0)
            {
                // The program makes the link at 0000:019D current (a pointer outside the list, -3): an original bug,
                // fixed (the head).
                if (want != -3)
                    fails.Add($"case {n}: Down with none current gave {want}");
                continue;
            }
            var party = new EclParty { CurrentIndex = cur };
            for (int i = 0; i < size; i++)
                party.Members.Add(new EclCharacter(new byte[EclCharacter.RecordSize]));
            PartySelection.SelectSotsb(party, key);
            checkedCases++;
            if (party.CurrentIndex != want)
                fails.Add($"case {n}: size {size}, current {cur}, key {key:X2}: {party.CurrentIndex} vs {want}");
        }
        Assert.True(checkedCases >= 1000, $"{checkedCases} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }

    [Fact]
    public void Down_at_the_last_member_wraps_to_the_head_and_up_at_the_head_to_the_last()
    {
        var party = new EclParty { CurrentIndex = 2 };
        for (int i = 0; i < 3; i++)
            party.Members.Add(new EclCharacter(new byte[EclCharacter.RecordSize]));
        PartySelection.SelectSotsb(party, PartySelection.SotsbDown);
        Assert.Equal(0, party.CurrentIndex);
        PartySelection.SelectSotsb(party, PartySelection.SotsbUp);
        Assert.Equal(2, party.CurrentIndex);
        PartySelection.SelectSotsb(party, PartySelection.End); // PoR's End is not a SotSB member key: the head
        Assert.Equal(0, party.CurrentIndex);
    }

    [Fact]
    public void Down_with_no_current_member_picks_the_head()
    {
        var party = new EclParty { CurrentIndex = -1 };
        for (int i = 0; i < 3; i++)
            party.Members.Add(new EclCharacter(new byte[EclCharacter.RecordSize]));
        PartySelection.SelectSotsb(party, PartySelection.SotsbDown);
        Assert.Equal(0, party.CurrentIndex);
    }

    private static EclParty Party(int count, int current)
    {
        var party = new EclParty { CurrentIndex = current };
        for (int i = 0; i < count; i++)
            party.Members.Add(new EclCharacter(new byte[EclCharacter.RecordSize]));
        return party;
    }

    /// <summary>
    /// The Amiga pick <c>h0:24b6a</c> (s162): 0x84 / 0x85 the next member (the head from the last), 0x87 / 0x88 the
    /// previous (the last from the head); 0x86 and every other code change nothing (DOS's pick: the head).
    /// </summary>
    [Theory]
    [InlineData(PartySelection.AmigaNext, 0, 1)]
    [InlineData(PartySelection.AmigaNext, 3, 0)]
    [InlineData(PartySelection.AmigaNextKeypad, 1, 2)]
    [InlineData(PartySelection.AmigaNextKeypad, 3, 0)]
    [InlineData(PartySelection.AmigaPrev, 2, 1)]
    [InlineData(PartySelection.AmigaPrev, 0, 3)]
    [InlineData(PartySelection.AmigaPrevKeypad, 3, 2)]
    [InlineData(PartySelection.AmigaPrevKeypad, 0, 3)]
    [InlineData(PartySelection.AmigaHead, 2, 2)]
    [InlineData(0x81, 2, 2)]
    [InlineData(0x82, 3, 3)]
    [InlineData(0x83, 1, 1)]
    [InlineData(0x89, 1, 1)]
    [InlineData(PartySelection.SotsbUp, 2, 2)]
    public void The_amiga_pick_takes_only_its_four_codes(byte code, int current, int after)
    {
        var party = Party(4, current);
        PartySelection.SelectSotsbAmiga(party, code);
        Assert.Equal(after, party.CurrentIndex);
    }

    [Fact]
    public void The_amiga_pick_with_no_current_member_one_member_or_none()
    {
        var party = Party(3, -1);
        PartySelection.SelectSotsbAmiga(party, PartySelection.AmigaPrev);
        Assert.Equal(2, party.CurrentIndex); // the walk ends on the member whose link is nil
        party.CurrentIndex = -1;
        PartySelection.SelectSotsbAmiga(party, PartySelection.AmigaNext);
        Assert.Equal(0, party.CurrentIndex); // DOS's fix: the head
        party.CurrentIndex = -1;
        PartySelection.SelectSotsbAmiga(party, PartySelection.AmigaHead);
        Assert.Equal(-1, party.CurrentIndex);
        var one = Party(1, 0);
        PartySelection.SelectSotsbAmiga(one, PartySelection.AmigaNext);
        Assert.Equal(0, one.CurrentIndex);
        PartySelection.SelectSotsbAmiga(one, PartySelection.AmigaPrev);
        Assert.Equal(0, one.CurrentIndex);
        var none = Party(0, -1);
        PartySelection.SelectSotsbAmiga(none, PartySelection.AmigaNext);
        Assert.Equal(-1, none.CurrentIndex);
    }
}
