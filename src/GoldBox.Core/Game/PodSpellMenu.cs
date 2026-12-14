namespace GoldBox.Core.Game;

/// <summary>
/// The calls and state of PoD's spell menu <c>tpov_00bb:0123</c> (<see cref="PodSpellMenu"/>): the list DS:832E (the
/// rows <c>tpov_00bb:09de</c> built), the tables beside it and the list window.
/// </summary>
public interface IPodSpellMenuCalls
{
    /// <summary>DS:AAE5, the list's lit word.</summary>
    byte Lit { set; }

    /// <summary>DS:AE88 (Memorize's redraw flag).</summary>
    byte Ae88 { get; }

    /// <summary>The list DS:832E in order: each node's label byte +0x29 (a heading row).</summary>
    IReadOnlyList<bool> Labels { get; }

    /// <summary>DS:83BF + k: the spell id of the list's k-th row that is not a heading.</summary>
    byte Spell(int k);

    /// <summary>DS:844C + 4k: the scroll (a far pointer) of the k-th such row (Scribe's).</summary>
    uint Item(int k);

    /// <summary>DS:AB3A / AB3C: the item the spell is read from.</summary>
    uint Ab3a { set; }

    /// <summary>PoD <c>tpov_0108:00cb</c>(n): the word table reset.</summary>
    void ListInit(byte n);

    /// <summary>PoD <c>tpov_0108:1d45</c>(prompt, words, left, top, right, bottom, the list DS:832E, exit, last, var
    /// redraw, var index, var picked) (<see cref="PodListWindow"/>): the answer (0: the first word; 0x1B Exit or
    /// Escape); <paramref name="picked"/> the node's position in the list (−1 nil), left as it was when the window
    /// does not set it.</summary>
    byte List(string prompt, string words, byte left, byte top, byte right, byte bottom, bool exit, byte last,
        ref byte redraw, ref short index, ref int picked);

    /// <summary>PoD <c>tpov_0108:2363</c>(var DS:832E): the list released.</summary>
    void Release();
}

/// <summary>
/// PoD v1.10's spell menu <c>tpov_00bb:0123</c>(action, var index), the list window over the rows of
/// <c>tpov_00bb:09de</c> (called by the spell list <c>tpov_00aa:30f3</c>), ported whole (docs/re/pod-spells.md
/// section 4). Confirmed against <c>tools/scripts/pod_spell_menu_oracle.py</c> (PodSpellMenuProgramTests).
/// </summary>
public static class PodSpellMenu
{
    /// <summary>The prompt DS:27DE and the words by action: 1 DS:2BDF, 2 DS:2C08, 3 DS:2C5A, 4 DS:2C83, 5 DS:2C31
    /// (prompt DS:2978); any other action DS:2B12 with the prompt DS:278C (both empty).</summary>
    public const string Prompt = "Choose Spell:", KeepPrompt = "spells OK? ";

    public static string Words(int action) => action switch
    {
        1 => "Cast", 2 => "Memorize", 3 => "Scribe", 4 => "Learn", 5 => "Keep", _ => "",
    };

    /// <summary>
    /// PoD <c>tpov_00bb:0123</c>: the prompt "Choose Spell:", the bottom row 0x16, last word 0, the word table reset
    /// (<c>tpov_0108:00cb</c>(0)), the redraw flag 0, DS:AAE5 = 1; the words by <paramref name="action"/>
    /// (<see cref="Words"/>): 2 Memorize with the bottom row 0x0F and the redraw flag DS:AE88; 5 Keep with the prompt
    /// "spells OK? "; any other action no words, no prompt, last word 0xFF. The Exit word unless Learn (4). An index
    /// below 0 sets the redraw flag and becomes 0; Cast (1) and Learn (4) set it too. The list window (1, 5, 0x26,
    /// bottom) runs until it answers 0 (the first word) or 0x1B; the rows that are not headings before the picked node
    /// count k (a byte; with no node picked every such row): the answer 0 gives the spell DS:83BF + k, else 0. Scribe
    /// (3) sets DS:AB3A = DS:844C + 4k, whatever the answer (Escape reads the entry after the last row: the tables'
    /// stale bytes, rule (b)). The list released.
    /// </summary>
    public static byte Run(IPodSpellMenuCalls k, int action, ref short index)
    {
        string prompt = Prompt, words;
        byte bottom = 0x16, last = 0, redraw = 0;
        k.ListInit(0);
        k.Lit = 1;
        switch (action)
        {
            case 1 or 3 or 4:
                words = Words(action);
                break;
            case 2:
                words = Words(2);
                bottom = 0x0F;
                redraw = k.Ae88;
                break;
            case 5:
                prompt = KeepPrompt;
                words = Words(5);
                break;
            default:
                last = 0xFF;
                words = "";
                prompt = "";
                break;
        }
        bool exit = action != 4;
        if (index < 0)
        {
            redraw = 1;
            index = 0;
        }
        if (action is 4 or 1)
            redraw = 1;
        int picked = -1;
        byte answer;
        do
            answer = k.List(prompt, words, 1, 5, 0x26, bottom, exit, last, ref redraw, ref index, ref picked);
        while (answer != 0 && answer != 0x1B);
        byte count = 0;
        var labels = k.Labels;
        for (int i = 0; i < labels.Count && i != picked; i++)
            if (!labels[i])
                count++;
        byte spell = answer != 0 ? (byte)0 : k.Spell(count);
        if (action == 3)
            k.Ab3a = k.Item(count);
        k.Release();
        return spell;
    }
}
