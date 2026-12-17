using GoldBox.Client.Play;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Tests;

/// <summary>
/// Scripted answers to the shell's training hall list (<see cref="PartyMenuRequest"/>, backlog step 18b merge step 11) by
/// entry: a <see cref="HallEntry"/> (or a SotSB / Curse start-menu entry) answers its row on the list, and the test fails
/// when the entry is not offered. A <see cref="ModifyKey"/> answers Modify's page, an index ADD FROM WHERE.
/// </summary>
internal static class HallAnswers
{
    public static object? Answer(PlayerRequest q, object? a)
    {
        if (q is ModifyRequest && a is ModifyKey key)
            return new ShellModifyAnswer(key);
        if (q is PickRequest { Title: ShellAdd.Question } && a is int source)
            return new ListAnswer(PickRequest.RowChosen, source);
        if (q is not PartyMenuRequest m)
            return a;
        HallEntry? e = a switch
        {
            HallEntry h => h,
            SotsbMenuEntry s => Enum.GetValues<HallEntry>().Cast<HallEntry?>().FirstOrDefault(h => PartyMenuFlow.SotsbItem(h!.Value) == s),
            _ => null,
        };
        if (e is null)
            return a;
        int i = m.Items.Select(x => x.Item).ToList().IndexOf(e.Value);
        return i >= 0 ? i : throw new InvalidOperationException($"{e} not offered: " + string.Join(", ", m.Items.Select(x => x.Name)));
    }

    /// <summary>The words of the hall's list offered with nobody current (PoR, Curse, SotSB DOS).</summary>
    public static readonly string[] Empty = ["CREATE CHARACTER", "ADD CHARACTER", "LOAD SAVED GAME", "EXIT"];
}
