using GoldBox.Core.Ecl;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// Pools of Darkness's file rules around Load / Save the host needs beside <see cref="PodSaveGame"/> and
/// <see cref="PodVault"/> (docs/re/pod-characters.md section 4): the room test PoD <c>tpov_006e:2823</c>, the roster
/// stem PoD root:62a7 and the roster files PoD <c>tpov_006e:09f2</c> erases.
/// </summary>
public static class PodSaveRules
{
    /// <summary>
    /// PoD <c>tpov_006e:2823</c> (nested in the save writer <c>tpov_006e:2989</c>, which compares it with the save
    /// drive's free space): over the party list, 0x1FE a member, 0x3F per item (list 0x1A7, next +0x2A) and 9 per
    /// effect (list 0x143, next +5), summed in a word (it wraps past 65,535 as the program's does). Confirmed:
    /// <c>tools/scripts/pod_save_room_oracle.py</c>, <c>PodSaveRulesTests</c>.
    /// </summary>
    public static ushort RoomNeeded(IEnumerable<EclCharacter> party)
    {
        ushort n = 0;
        foreach (var c in party)
            n = (ushort)(n + 0x1FE + 0x3F * c.Items.Count + 9 * c.Effects.Count);
        return n;
    }

    /// <summary>The roster stem of a name, PoD root:62a7: the ten characters DS:0E08..0E11 (space and
    /// <c>. * , ? / \ : ; |</c>) removed, eight kept, upper case: Curse's root:61ea with the same characters.</summary>
    public static string RosterStem(string name) => Cotab.CotabSaveGame.RosterStem(name);

    /// <summary>
    /// PoD <c>tpov_006e:09f2(record)</c>, run per member by the save writer and the loader: it erases the roster files
    /// of the member's name in the save directory DS:93D4: stem + <c>.pc</c>, <c>.thg</c>, <c>.efx</c> (CS:09E4 /
    /// 09E8 / 09ED; <c>:0a46</c>, <c>:0a65</c>, <c>:0a84</c>): the roster record (<c>.pc</c>, written by
    /// <c>tpov_006e:0ad8</c> with an empty stem, CS:0A8F) and its item and effect files, so a member in a save game is no
    /// longer in the roster.
    /// </summary>
    public static IReadOnlyList<string> RosterErased(string name)
    {
        var s = RosterStem(name);
        return [s + ".pc", s + ".thg", s + ".efx"];
    }
}
