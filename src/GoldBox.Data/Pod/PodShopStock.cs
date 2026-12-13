namespace GoldBox.Data.Pod;

/// <summary>
/// PoD's shop stock sets for ECL 0x3C (<c>tpov_0040:251f</c>; pod-ecl.md section 3.1, docs/re/pod-town.md section 2): in
/// GAME.EXE's data segment, set s (1–11) lists item ids DS:[0017 + j] for j = DS:[0001 + s] .. DS:[000C + s]; id 255 is
/// a random item, any other a treasure template. The VM builds each as TREASURE does and puts it on the front of the
/// treasure list, so the shop lists the set last id first. The host answers <c>IEclHost.PodShopStock</c> with these.
/// </summary>
public static class PodShopStock
{
    /// <summary>The number of stock sets (0x3C maps 0 and anything above 11 to set 1).</summary>
    public const int Sets = 11;

    /// <summary>The ids of stock set <paramref name="set"/> (1–11) in table order.</summary>
    public static byte[] Ids(PodProgram program, int set)
    {
        if (set is < 1 or > Sets)
            set = 1;
        var ds = program.Program.Ds;
        int first = ds[0x0001 + set], last = ds[0x000C + set];
        return last < first ? [] : ds.Slice(0x0017 + first, last - first + 1).ToArray();
    }
}
