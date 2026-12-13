using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's camp Order (<c>tpov_006b:1445</c>) with its moves <c>:11ce</c> (up) and <c>:1326</c>
/// (down) on the party list DS:9CF2 (link +0x1E3) and the current character DS:9CEE (docs/re/pod-camp.md section 9).
/// </summary>
public static class PodCampOrder
{
    /// <summary>The menu's words (DS:29CA: two words that both toggle, then Exit) and the moving message DS:20FD.</summary>
    public const int Exit = 2, MovingText = 0x20FD;

    /// <summary>
    /// PoD <c>tpov_006b:11ce</c>: the current member one place up. The head goes to the tail (the others keep their
    /// order); any other member changes place with the one before it. One member: nothing changes.
    /// </summary>
    public static void MoveUp(List<EclCharacter> party, EclCharacter current)
    {
        int i = party.IndexOf(current);
        if (i < 0 || party.Count < 2)
            return;
        if (i == 0)
        {
            party.RemoveAt(0);
            party.Add(current);
        }
        else
            (party[i - 1], party[i]) = (party[i], party[i - 1]);
    }

    /// <summary>
    /// PoD <c>tpov_006b:1326</c>: the current member one place down. The tail goes to the head; any other member
    /// changes place with the one after it. One member: nothing changes.
    /// </summary>
    public static void MoveDown(List<EclCharacter> party, EclCharacter current)
    {
        int i = party.IndexOf(current);
        if (i < 0 || party.Count < 2)
            return;
        if (i == party.Count - 1)
        {
            party.RemoveAt(i);
            party.Insert(0, current);
        }
        else
            (party[i + 1], party[i]) = (party[i], party[i + 1]);
    }

    /// <summary>
    /// PoD <c>tpov_006b:1445</c>: until Exit (2) or an extended Escape: the menu (DS:29CA, DS:2EE8; DS:AB0E := moving,
    /// DS:AB10 := 2; the highlight DS:AAE5 from 1). A plain pick of word 0 or 1 toggles moving: on, the member message
    /// DS:20FD (colour 10, 0); off, the message window cleared (<c>tpov_00ec @1bef</c>). An extended key: not moving,
    /// the hot-key handler (the portrait off and on around it); moving, Up (0x48) <see cref="MoveUp"/>, Down (0x50)
    /// <see cref="MoveDown"/>, then (any key) the party redrawn (<c>tpov_00ec @07c0</c>). At the end DS:AADE := 0.
    /// </summary>
    public static void Run(EclParty party, Func<bool, (int Code, bool Extended)> pick, Action<EclCharacter, int>? memberMessage = null,
        Action? clearMessage = null, Action<int>? hotKey = null, Action<EclCharacter>? redrawParty = null)
    {
        bool moving = false;
        int code = 0xFF;
        bool ext = false;
        while (code != Exit && !(ext && code == 0x1B))
        {
            (code, ext) = pick(moving);
            var cur = party.Current;
            if (ext)
            {
                if (!moving)
                    hotKey?.Invoke(code);
                else
                {
                    if (cur is not null && code == 0x48)
                        MoveUp(party.Members, cur);
                    else if (cur is not null && code == 0x50)
                        MoveDown(party.Members, cur);
                    party.SetCurrent(cur);
                    if (cur is not null)
                        redrawParty?.Invoke(cur);
                }
            }
            else if (code < 2)
            {
                moving = !moving;
                if (moving)
                {
                    if (cur is not null)
                        memberMessage?.Invoke(cur, MovingText);
                }
                else
                    clearMessage?.Invoke();
            }
        }
    }
}

/// <summary>Pools of Darkness v1.10's scroll spend (<c>tpov_00bb</c>; the readable test is in PodScrolls.cs).</summary>
public static partial class PodScrolls
{
    /// <summary>
    /// PoD <c>tpov_00bb:6c6b</c>(spell, item, member): the <b>last</b> of the scroll bytes 0x3C..0x3E holding the
    /// spell (bit 7 ignored) := 0, the name code +0x2F lowered (a byte), and below 100 the item unlinked and freed
    /// (<c>tpov_00ec @18ef</c>, which nils its link +0x2A first). No byte holding it: nothing. Curse's is
    /// <see cref="CampSpells.RemoveFromScroll"/> (limit 0xD2).
    /// </summary>
    public static void Spend(EclCharacter c, byte[] item, int spell)
    {
        int found = -1;
        for (int k = 0; k < 3; k++)
            if ((item[PodCampMagic.ScrollBytes + k] & 0x7F) == (spell & 0xFF))
                found = k;
        if (found < 0)
            return;
        item[PodCampMagic.ScrollBytes + found] = 0;
        item[NameCode]--;
        if (item[NameCode] < 100)
            c.Items.Remove(item);
    }
}

/// <summary>Pools of Darkness v1.10's rest-time line (<c>tpov_00b2:04fd</c>, with <c>:0472</c>).</summary>
public static class PodRestTimeLine
{
    /// <summary>The label (CS:04F0) and the separator (CS:04FB) of <c>tpov_00b2</c>.</summary>
    public const int LabelText = 0x04F0, ColonText = 0x04FB;

    /// <summary>PoD <c>tpov_00b2:0472</c>(n): n (a byte) as decimal text, a "0" (CS:0470) before it under 10, cut to two
    /// characters.</summary>
    public static string TwoDigits(int n)
    {
        byte b = (byte)n;
        string s = b.ToString();
        if (b < 10)
            s = "0" + s;
        return s[..2];
    }

    /// <summary>One text call (root <c>047F:0354</c>(x, y, colour, 0, text)): <paramref name="Text"/> null for the
    /// label or separator <paramref name="Id"/>.</summary>
    public readonly record struct Draw(int X, int Y, int Colour, string? Text, int Id = 0);

    /// <summary>
    /// PoD <c>tpov_00b2:04fd</c>(highlight): colours of the seven words 10, the highlighted one 15 (a signed byte
    /// index); row 0x11: the label at column 1 (colour 10); days (word 4, its low byte) at 0x0C, the separator at 0x0E,
    /// hours (word 3) at 0x0F, the separator at 0x11 (colour 10), each in its word's colour; minutes = 10 · word 2 +
    /// word 1 (16-bit, then its low byte) at 0x12 in word 2's colour.
    /// </summary>
    public static List<Draw> Line(ushort[] restTime, int highlight)
    {
        var colour = new int[7];
        Array.Fill(colour, 10);
        if ((sbyte)highlight is >= 0 and < 7)
            colour[(sbyte)highlight] = 15;
        var l = new List<Draw> { new(1, 0x11, 10, null, LabelText) };
        int x = 0x0B;
        for (int w = 4; w >= 3; w--)
        {
            l.Add(new(x + 1, 0x11, colour[w], TwoDigits(restTime[w])));
            l.Add(new(x + 3, 0x11, 10, null, ColonText));
            x += 3;
        }
        l.Add(new(x + 1, 0x11, colour[2], TwoDigits((ushort)(10 * restTime[2] + restTime[1]))));
        return l;
    }
}
