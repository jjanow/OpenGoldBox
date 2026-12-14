using GoldBox.Core.Game;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Data host's spell list (the camp Magic's <c>tpov_00aa:30f3</c>) runs PoD's menu <c>tpov_00bb:0123</c>
/// (<see cref="PodSpellMenu"/>) on the player through <see cref="PodHostScreens.SpellMenuCalls"/>: the heading nodes
/// counted out of the picked row, Exit as 0x1B, Learn without Exit, Scribe's scroll kept.
/// </summary>
[Collection("PodHostScreens")] // reads PodHostScreens.SpellNames, which PodCampCastHostTests sets
public sealed class PodSpellMenuHostTests
{
    private static readonly CampSpellRow[] Rows =
    [
        new(3, false, null, 1), new(7, true, null, null) { Count = 2 }, new(20, false, null, 2), new(22, false, null, null),
    ];

    private static (byte Spell, short Index, PodGameTests.QueuePlayer Player) Run(int action, short index, params ushort[] answers)
    {
        var p = new PodGameTests.QueuePlayer();
        foreach (var a in answers)
            p.Answers.Enqueue(a);
        var calls = new PodHostScreens.SpellMenuCalls(p, Rows);
        // without the program: the rows read "SPELL n" (another test of the collection may have left its names set)
        var saved = PodHostScreens.SpellNames;
        PodHostScreens.SpellNames = null;
        try
        {
            byte spell = PodSpellMenu.Run(calls, action, ref index);
            return (spell, index, p);
        }
        finally
        {
            PodHostScreens.SpellNames = saved;
        }
    }

    [Fact]
    public void A_row_picked_gives_its_spell_past_the_heading_nodes()
    {
        // the third row (spell 20) lies after two heading nodes and two rows
        var (spell, index, p) = Run(1, -1, 2);
        Assert.Equal(20, spell);
        Assert.Equal(2, index);
        Assert.Equal(["menu SPELL 3/SPELL 7 (2) */SPELL 20/SPELL 22/EXIT"], p.Log);
        Assert.Equal(22, Run(2, 0, 3).Spell);
    }

    [Fact]
    public void Exit_gives_no_spell_and_learn_has_no_exit()
    {
        Assert.Equal(0, Run(1, 0, 4).Spell);
        var (_, _, p) = Run(4, 0, 0);
        Assert.Equal(["menu SPELL 3/SPELL 7 (2) */SPELL 20/SPELL 22"], p.Log);
    }

    [Fact]
    public void Scribe_keeps_the_picked_rows_scroll()
    {
        byte[] scroll = new byte[0x3F];
        var p = new PodGameTests.QueuePlayer();
        p.Answers.Enqueue(1);
        var calls = new PodHostScreens.SpellMenuCalls(p, [new(5, false, scroll, 1), new(9, false, scroll, null)]);
        short index = 0;
        Assert.Equal(9, PodSpellMenu.Run(calls, 3, ref index));
        Assert.Same(scroll, calls.ScrollPicked);
    }
}
