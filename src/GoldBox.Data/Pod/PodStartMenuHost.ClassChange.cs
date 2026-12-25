using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// The start menu's H: Human Change Classes PoD <c>tpov_0102:0e0c</c> (lane H3's <see cref="PodClassChange"/>,
/// docs/re/pod-town.md section 14) on the current member (s176 lane W3): the gate's lines, the list under its heading
/// with Select / Exit, the change, the line "NAME is now a 1st level CLASS." and the five class recalculations PoD
/// <c>tpov_0102:02f5</c> (<see cref="PodRecalc.Class(EclCharacter)"/>), <c>:0594</c> (<see cref="PodLevelStats.ClericSlots"/>),
/// <c>:06d7</c> (<see cref="PodLevelStats.MageCut"/>), <c>:0738</c> (<see cref="PodRecalc.SavesOf(EclCharacter)"/>),
/// <c>:0970</c> (<see cref="PodRecalc.ThiefSkills(EclCharacter)"/>). The answer (the class, 0x11 for none) goes back to
/// the loop, which swaps the class effects (<see cref="PodStartMenu.ClassChangeEffects"/>).
/// </summary>
public sealed partial class PodStartMenuHost
{
    /// <summary>PoD <c>tpov_0102:0e0c</c>(record) on the current member.</summary>
    public byte ClassChange()
    {
        if (_g.IsDqk)
        {
            DqkKnight();
            return PodClassChange.None;
        }
        if (Party.Current is not { } c || _g.Recalc is not { } recalc)
            return PodClassChange.None;
        switch (PodClassChange.Check(c.Record))
        {
            case PodClassChange.Gate.NotConscious:
                Line(T("PodStart.OnlyConscious", "only conscious humans may change"));
                return PodClassChange.None;
            case PodClassChange.Gate.DoesNotQualify:
                Line(c.NameInText + T("PartyMsg.ChangeNotQualified", " doesn't qualify."));
                return PodClassChange.None;
        }
        var change = new PodClassChange(recalc.D);
        string Name(int k)
        {
            int a = PodClassChange.ClassNames + k * 27;
            int n = Math.Min((int)recalc.D(a), 26);
            var b = new byte[n];
            for (int i = 0; i < n; i++)
                b[i] = recalc.D(a + 1 + i);
            return Encoding.Latin1.GetString(b);
        }
        var list = change.Choices(c.Record);
        if (list.Count == 0)
        {
            Line(c.NameInText + T("PartyMsg.ChangeNotQualified", " doesn't qualify."));
            return PodClassChange.None;
        }
        if (P.PickPage(T("PartyMsg.ChangeHeading", "Pick New Class"), [.. list.Select(Name)]) is not { } pick)
            return PodClassChange.None; // Exit: answer 0x11
        int cls = change.ClassOfName(Name(list[pick]), Name);
        var stats = new PodLevelStats(_program?.Program.Ds.ToArray() ?? DsOf(recalc));
        int answer = PodClassChange.None;
        var off = ItemCommands.TakenOffBy(c, () => answer = PodClassChange.Change(c, cls, m =>
        {
            P.Print(m.NameInText + T("PartyMsg.ChangeIsNow", " is now a 1st level ") + Name(cls) + T("PartyMsg.ChangeIsNowEnd", "."), true);
            P.WaitKey();
            recalc.Class(m);              // PoD tpov_0102:02f5
            stats.ClericSlots(m.Record);  // PoD tpov_0102:0594
            PodLevelStats.MageCut(m.Record); // PoD tpov_0102:06d7
            recalc.SavesOf(m);            // PoD tpov_0102:0738
            recalc.ThiefSkills(m);        // PoD tpov_0102:0970
        }, t => recalc.D(PodRecalc.ItemTable + t * 16 + 13)));
        foreach (var item in off)
            PodHostScreens.ItemTakenOff(_g, c, item);
        return (byte)answer;
    }

    private static byte[] DsOf(PodRecalc recalc)
    {
        var ds = new byte[0x10000];
        for (int i = 0; i < ds.Length; i++)
            ds[i] = recalc.D(i);
        return ds;
    }

    /// <summary>A refusal on the bottom line (PoD root 047F's line, shown for the game speed's delay): printed, then a key.</summary>
    private void Line(string text)
    {
        P.Print(text, true);
        P.WaitKey();
    }
}
