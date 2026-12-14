using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>PoD's member pick <c>tpov_00ec:3497</c> (<see cref="PodMemberPick"/>, read s186): keys, wrap, the a / b
/// arguments and the mouse.</summary>
public class PodMemberPickTests
{
    private const int Esc = 0x1B;

    private static (int? Picked, List<int> Lit, List<int> Made) Run(int count, PodPickArgs args, params (int, bool)[] keys)
    {
        var queue = new Queue<(int, bool)>(keys);
        var lit = new List<int>();
        var made = new List<int>();
        int? picked = PodMemberPick.Run(count, args, () => queue.Dequeue(), lit.Add, made.Add);
        Assert.Empty(queue);
        return (picked, lit, made);
    }

    [Fact]
    public void Down_and_up_wrap_and_select_answers_the_lit_member()
    {
        var (picked, lit, _) = Run(3, PodPickArgs.Target(2), (PodMemberKeys.Down, true), (PodMemberKeys.Up, true),
            (PodMemberKeys.Up, true), (0, false));
        Assert.Equal([2, 0, 2, 1], lit); // the last wraps to the first, the first to the last
        Assert.Equal(1, picked);
    }

    [Fact]
    public void Exit_and_escape_answer_nobody_with_a_and_the_lit_member_without()
    {
        Assert.Null(Run(3, PodPickArgs.Target(1), (1, false)).Picked);
        Assert.Null(Run(3, PodPickArgs.Target(1), (Esc, true)).Picked);
        Assert.Null(Run(3, PodPickArgs.Paladin, (1, false)).Picked);
        Assert.Equal(2, Run(3, PodPickArgs.Who(1), (PodMemberKeys.Down, true), (Esc, true)).Picked); // WHO always answers
        Assert.Equal(1, Run(3, PodPickArgs.Who(1), (Esc, true)).Picked);
    }

    [Fact]
    public void Without_a_only_select_is_shown()
    {
        string[] words = ["Select", "Exit"];
        Assert.Equal(["Select"], PodMemberPick.Shown(words, PodPickArgs.Who(0)));
        Assert.Equal(words, PodMemberPick.Shown(words, PodPickArgs.Paladin));
    }

    [Fact]
    public void Other_keys_do_nothing()
    {
        var (picked, lit, _) = Run(2, PodPickArgs.Target(0), (0x47, true), (0x4F, true), (0, false));
        Assert.Equal([0, 0, 0], lit);
        Assert.Equal(0, picked);
    }

    [Fact]
    public void A_click_lights_a_member_and_a_click_on_the_lit_one_selects()
    {
        var (picked, lit, made) = Run(3, PodPickArgs.Target(0), (PodMemberKeys.Click + 2, true), (PodMemberKeys.Click + 2, true));
        Assert.Equal([0, 2], lit);
        Assert.Equal(2, picked);
        Assert.Empty(made); // b = 1: through DS:AADF, the current member kept
    }

    [Fact]
    public void Without_b_a_click_also_makes_the_member_current()
    {
        var (picked, _, made) = Run(3, PodPickArgs.Paladin, (PodMemberKeys.Click + 1, true), (0, false));
        Assert.Equal(1, picked);
        Assert.Equal([1], made); // DS:9CEE := DS:9CF6
    }

    [Fact]
    public void A_click_outside_the_party_does_nothing_and_no_party_answers_nobody()
    {
        Assert.Equal(0, Run(2, PodPickArgs.Target(0), (PodMemberKeys.Click + 5, true), (0, false)).Picked);
        Assert.Null(PodMemberPick.Run(0, PodPickArgs.Target(0), () => (0, false), _ => { }));
    }
}
