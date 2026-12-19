using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>PoD's Items page on the page every game's Items uses (backlog step 18d): the shell's DETAILS word and page,
/// the WEAPON SETS column, PoD's names and entries.</summary>
[Collection("PodHostScreens")] // PodModule.Attach sets the host's static hooks
public class PodItemsPageTests
{
    private static (PodRig Rig, EclCharacter Member) Open()
    {
        var r = PodRig.OnSave("shop", 20)!;
        Assert.True(r.AtCommands, $"no command prompt: {r.Runner.Pending}");
        var c = r.Game.Memory.Party!.Members.First(m => m.Items.Count > 0);
        r.Runner.Start(() => PodHostScreens.ItemsPage(r.Game, c));
        Assert.Null(r.Runner.Fault);
        return (r, c);
    }

    private static CharacterPageRequest Page(PodRig r) =>
        Assert.IsType<CharacterPageRequest>(r.Runner.Pending);

    [PodFact]
    public void Pods_items_page_is_the_shells_page_with_details_and_its_own_names()
    {
        var (r, c) = Open();
        using var _ = r;
        var page = Page(r);
        Assert.True(page.ItemsPage);
        Assert.Equal("EXIT", page.Entries[^1]);
        Assert.Contains(page.Page.Texts, t => t.Text == PartyQol.DetailsWord);
        Assert.Equal(c.Items.Count, page.Page.Rows.Count);
        Assert.Contains(PodHostScreens.ItemName(c.Items[0]), page.Page.Rows[0]);

        // DETAILS on the first row: the details page of that item, then the Items page again
        r.Runner.Answer(new ListAnswer(PartyQol.DetailsAction, 0));
        var details = Page(r);
        Assert.True(details.Details);
        Assert.Equal(PodHostScreens.ItemName(c.Items[0]).Trim().ToUpperInvariant(),
            details.Page.Texts.First(t => t.Row == 1).Text.Trim().ToUpperInvariant());
        r.Runner.Answer(new ListAnswer(0, 0));
        Assert.True(Page(r).ItemsPage);

        // EXIT ends the page and the command
        r.Runner.Answer(new ListAnswer(page.CancelEntry, 0));
        Assert.Null(r.Runner.Fault);
        Assert.Null(r.Runner.Pending);
        Assert.False(r.Runner.Busy);
    }

    [PodFact]
    public void A_set_mark_on_pods_items_page_is_kept_and_the_page_shown_again()
    {
        var (r, c) = Open();
        using var _ = r;
        Assert.True(WeaponSetQol.On); // allowed unless the module forbids it
        var types = r.Player.Resources.ItemTypes!;
        int row = c.Items.FindIndex(i => WeaponSets.CanStrikeAdjacent(types, i));
        Assert.True(row >= 0, "no melee weapon with this member");
        var item = c.Items[row];
        var before = WeaponSetQol.Marks.Role(item);
        try
        {
            r.Runner.Answer(new ListAnswer(WeaponSetQol.MarkMeleeAction, row));
            Assert.True(Page(r).ItemsPage);
            Assert.Equal(before == WeaponRole.Melee ? WeaponRole.None : WeaponRole.Melee, WeaponSetQol.Marks.Role(item));
            r.Runner.Answer(new ListAnswer(Page(r).CancelEntry, row));
            Assert.Null(r.Runner.Fault);
        }
        finally
        {
            WeaponSetQol.Marks.Mark(c, item, before);
        }
    }

}
