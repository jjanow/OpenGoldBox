namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's random treasure (docs/re/pod-town.md section 10). TREASURE (0x27) and the shop list take
/// item id 255 as "random": PoD <c>tpov_0055:1abe</c> fills a 17-byte template (item bytes +0x2E..+0x3E). Unlike PoR's and
/// SotSB's makers (<see cref="TreasureMaker"/>, <see cref="SotsbTreasureMaker"/>) PoD rolls no item type: the random item
/// is always the same magic-user scroll, three spells of casting class 2 (the spell table DS:651A + 16·id, field 0),
/// each a 1d126 (<c>tpov_00e2:1374(126, 1)</c>) drawn again until the class is 2. Confirmed under emulation:
/// <c>tools/scripts/pod_treasure_oracle.py</c>, <c>PodTreasureMakerProgramTests</c>.
/// </summary>
public static class PodTreasureMaker
{
    /// <summary>The id TREASURE and the shop list treat as random.</summary>
    public const byte RandomId = 255;

    /// <summary>The template size (item bytes +0x2E..+0x3E).</summary>
    public const int TemplateSize = 17;

    /// <summary>The spells' casting class the scroll takes (magic-user).</summary>
    public const byte ScrollClass = 2;

    /// <summary>
    /// PoD <c>tpov_0055:1abe</c>: the template zeroed, then type 0x27 (+0x2E), name words 0x66, 0x27, 0x28 (+0x2F..+0x31),
    /// +0x32 = 1, weight word +0x37 = 1, value word +0x3A = 3000, and the three spells +0x3C..+0x3E (each rolled with
    /// <paramref name="d126"/> until <paramref name="castClass"/> of it is <see cref="ScrollClass"/>). DS:B16D is the loop
    /// counter (left at 3).
    /// </summary>
    public static byte[] RandomItem(Func<int> d126, Func<int, byte> castClass)
    {
        var t = new byte[TemplateSize];
        t[0] = 0x27;
        t[3] = 0x28;
        t[2] = 0x27;
        t[1] = 0x66;
        t[4] = 1;
        t[9] = 1;
        t[0xC] = 3000 & 0xFF;
        t[0xD] = 3000 >> 8;
        for (int k = 1; k <= 3; k++)
        {
            byte s;
            do
                s = (byte)d126();
            while (castClass(s) != ScrollClass);
            t[0xD + k] = s;
        }
        return t;
    }

    /// <summary>
    /// Take of one treasure item (PoD <c>tpov_004f:0e4b</c>, the treasure screen's Take when the pool holds no money; with
    /// money Take is the money screen <c>tpov_00b5:0b93</c>, <see cref="PodMoney.Take"/>): the picked item goes through
    /// the shop's copy step <c>tpov_0052:035e</c> (<see cref="PodShop.Copy"/>: the carry test, a copy appended to the
    /// member with its link cleared, the recount); refused, it stays. Taken, it leaves the treasure list DS:A7CA (and is
    /// freed). The screen repeats until the list is empty or Escape. Returns whether it was taken.
    /// </summary>
    public static bool TakeItem(Ecl.EclCharacter c, List<byte[]> treasure, byte[] item)
    {
        if (!PodShop.Copy(c, item, PodShop.Recount))
            return false;
        treasure.Remove(item);
        return true;
    }
}
