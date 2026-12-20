using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>The shell's ADD FROM WHERE (<see cref="ShellAdd"/>): the sources' line, a source's list, marks and refusals.</summary>
public class ShellAddTests
{
    private static AddRow Row(string name, List<string> loaded) => new(name, "", () =>
    {
        loaded.Add(name);
        return new EclCharacter(new byte[285]) { Name = name };
    });

    private sealed class Rig
    {
        public readonly List<string> Loaded = [], Said = [], Party = [];
        public readonly List<IReadOnlyList<string>> Lines = [], Lists = [];
        public readonly Queue<int?> Picks = new();
        public int? Source = 0;

        public void Run(Func<string, AddOutcome> join, params AddRow[] rows) => ShellAdd.Run(new ScriptShell
        {
            OnPickPage = (title, names) =>
            {
                Assert.Equal("ADD FROM WHERE?", title);
                Lines.Add(names);
                return Source;
            },
            OnListPage = (_, list, _) =>
            {
                Lists.Add(list);
                return Picks.Dequeue() is int r ? new ShellListAnswer(0, r) : null;
            },
        }, new AddRules
        {
            Sources = [new("CURSE", () => rows), new("MANAGER", () => [])],
            Join = c =>
            {
                var o = join(c.Name);
                if (o.Joined)
                    Party.Add(c.Name);
                return o;
            },
            Say = Said.Add,
        });
    }

    [Fact]
    public void A_joined_character_is_marked_and_not_taken_twice_a_refused_one_stays()
    {
        var r = new Rig();
        foreach (int? p in new int?[] { 1, 1, 0, 0, null })
            r.Picks.Enqueue(p);
        r.Run(n => n == "BO" ? new(true, null, false) : new(false, "NO EVIL", false), Row("ANNA", r.Loaded), Row("BO", r.Loaded));
        Assert.Equal(["CURSE", "MANAGER"], r.Lines.Single());
        Assert.Equal(["BO", "ANNA", "ANNA"], r.Loaded);
        Assert.Equal(["BO"], r.Party);
        Assert.Equal(["NO EVIL", "NO EVIL"], r.Said);
        Assert.Equal(["ANNA", "* BO"], r.Lists[^1]);
    }

    [Fact]
    public void A_full_party_ends_the_list()
    {
        var r = new Rig();
        r.Picks.Enqueue(0);
        r.Run(_ => new(true, null, true), Row("ANNA", r.Loaded), Row("BO", r.Loaded));
        Assert.Single(r.Lists);
        Assert.Empty(r.Said);
    }

    [Fact]
    public void A_pick_into_a_full_party_says_why_and_ends_the_list()
    {
        var r = new Rig();
        r.Picks.Enqueue(1);
        r.Run(_ => new(false, null, true), Row("ANNA", r.Loaded), Row("BO", r.Loaded));
        Assert.Single(r.Lists);
        Assert.Empty(r.Party);
        Assert.Equal([ShellAdd.PartyFull], r.Said);
    }

    [Fact]
    public void An_empty_source_says_so_and_exit_asks_nothing_more()
    {
        var r = new Rig { Source = 1 };
        r.Run(_ => default);
        Assert.Equal([ShellAdd.Nobody], r.Said);
        var e = new Rig { Source = null };
        e.Run(_ => default, Row("ANNA", []));
        Assert.Empty(e.Lists);
        Assert.Empty(e.Said);
    }

    [Fact]
    public void A_character_that_cannot_be_read_is_told_and_the_list_goes_on()
    {
        var r = new Rig();
        r.Picks.Enqueue(0);
        r.Picks.Enqueue(1);
        r.Picks.Enqueue(null);
        r.Run(_ => new(true, null, false), new AddRow("ANNA", "", () => throw new AddRefusedException("COULDN'T FIND ANNA.CHA.")),
            Row("BO", r.Loaded));
        Assert.Equal(["COULDN'T FIND ANNA.CHA."], r.Said);
        Assert.Equal(["BO"], r.Party);
    }
}
