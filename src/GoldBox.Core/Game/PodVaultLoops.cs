using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What PoD's vault menu needs from its host (<see cref="PodVaultLoops.Menu"/>); the names are the oracle's
/// (<c>tools/scripts/pod_vault_oracle.py</c>).</summary>
public interface IPodVaultCalls
{
    /// <summary>DS:880C, the game mode (10 in the vault).</summary>
    byte GameMode { set; }

    /// <summary>DS:C578.</summary>
    byte C578 { set; }

    /// <summary>DS:AE62 (cleared after the vault is read).</summary>
    byte Ae62 { set; }

    /// <summary>DS:AAE5, the menu's lit word; DS:AAE6, the menu's extended-key flag (Up / Down / Escape).</summary>
    byte Lit { get; set; }
    byte Extended { get; set; }

    /// <summary>DS:9CEE, the current member (his coin words and items gate Money and Items).</summary>
    EclCharacter Current { get; }

    /// <summary>The treasure list DS:A7CA holds a node.</summary>
    bool TreasureHasItems { get; }

    /// <summary>The pool DS:A7BE: any of its three dwords not 0.</summary>
    bool PoolHasMoney { get; }

    /// <summary>PoD <c>tpov_00ec:2ed1</c>: the text area cleared.</summary>
    void Clear();

    /// <summary>PoD <c>tpov_00ec:07c0</c>(DS:9CEE): the party list drawn.</summary>
    void Party();

    /// <summary>PoD <c>tpov_006e:0450</c>: the save folder can be used (false: the vault is not entered).</summary>
    bool FolderOk();

    /// <summary>PoD <c>tpov_00ec:3e0e</c>: the treasure reset.</summary>
    void Reset();

    /// <summary>The treasure list's head taken off (its next becomes the head) and freed (root <c>0670:03ED</c>).</summary>
    void FreeFirst();

    /// <summary>DS:A7CA := nil.</summary>
    void ClearTreasure();

    /// <summary>PoD <c>tpov_006e:30b1</c>: the slot's vault read into the pool and the treasure list.</summary>
    void ReadVault();

    /// <summary>Root <c>0670:046E</c>(DS:AB0E, 40): the menu's word table zeroed.</summary>
    void ClearWords();

    /// <summary>PoD <c>tpov_0108:00ab</c>(var, code): one entry added.</summary>
    void Add(byte code);

    /// <summary>PoD <c>tpov_0108:1009</c>("", DS:3196, 1, 0): the key (an entry's code; Up / Down / Escape with
    /// <see cref="Extended"/>).</summary>
    byte Menu();

    /// <summary>PoD <c>tpov_00ec:0987</c>(DS:9CEE, on): the current member's party line lit or not.</summary>
    void MemberLine(bool on);

    /// <summary>PoD <c>tpov_00aa:2f7b</c>(key): Up / Down pick the member.</summary>
    void MemberKey(byte key);

    /// <summary>PoD <c>tpov_00aa:0c9d</c>(var): the View page (<see cref="PodViewLoops.View"/>).</summary>
    void View();

    /// <summary>PoD <c>tpov_004f:0f77</c>(var money, var items): Take (the loot's take, PodAfterCombat).</summary>
    void Take();

    /// <summary>PoD <c>tpov_00b5:0453</c>: Pool.</summary>
    void Pool();

    /// <summary>PoD <c>tpov_00aa:2a8a</c>(0): the coins dropped, a deposit in the vault's mode (<see cref="PodCoinScreens.DropMoney"/>).</summary>
    void DropMoney();

    /// <summary>Root <c>047F:0F07</c>(1, 17, 38, 22): the box cleared.</summary>
    void ClearBox();

    /// <summary>PoD <c>tpov_00aa:1067</c>(var): the Items page (<see cref="PodViewLoops.ItemsPage"/>; Deposit in the vault's mode).</summary>
    void Items();

    /// <summary>PoD <c>tpov_006e:3314</c>(name): the vault written to the file named DS:93D4 + <see cref="PodVaultLoops.TempFile"/>.</summary>
    void Write(string name);

    /// <summary>DS:93D4, the save folder.</summary>
    string SavePath { get; }
}

/// <summary>
/// PoD v1.10's vault menu <c>tpov_0046:000e</c>, ported whole (docs/re/pod-town.md section 4). Confirmed against
/// <c>tools/scripts/pod_vault_oracle.py</c> (PodVaultLoopsProgramTests).
/// </summary>
public static class PodVaultLoops
{
    public const byte Escape = 0x1B, KeyUp = 0x48, KeyDown = 0x50;

    /// <summary>The vault's file (<c>tpov_0046</c> CS:0001).</summary>
    public const string TempFile = "tmpvault.dat";

    /// <summary>
    /// PoD <c>tpov_0046:000e</c>: DS:880C := 10, DS:C578 := 1, the text area cleared, DS:C578 := 1, the party list; a
    /// save folder that cannot be used resets the treasure and leaves. The treasure list freed node by node, its head
    /// nil, the vault read, DS:AE62 := 0, the lit word 1. Each pass: the word table zeroed, the entries View 0, Take 1
    /// (the pool holds money or the list items), Pool 2, Money 3 (the member has any of the three coin words), Items 4
    /// (the member has items), Exit 5; the menu with the lit word kept between passes. An extended Escape is Exit (the
    /// flag cleared); an extended Up / Down: the member's line unlit, the member picked, the new member's line lit; other
    /// extended keys do nothing. 0 View, 1 Take, 2 Pool, 3 Money (the coin drop in mode 0, then the box cleared), 4 Items
    /// (then the text area cleared), 5 Exit: the vault written to DS:93D4 + "tmpvault.dat", the treasure reset.
    /// The View / Items pages' redraw flag is written and never read.
    /// </summary>
    public static void Menu(IPodVaultCalls k)
    {
        k.GameMode = 10;
        k.C578 = 1;
        k.Clear();
        k.C578 = 1;
        k.Party();
        if (!k.FolderOk())
        {
            k.Reset();
            return;
        }
        while (k.TreasureHasItems)
            k.FreeFirst();
        k.ClearTreasure();
        k.ReadVault();
        k.Ae62 = 0;
        bool done = false;
        byte lit = 1;
        do
        {
            k.ClearWords();
            k.Add(0);
            if (k.PoolHasMoney || k.TreasureHasItems)
                k.Add(1);
            k.Add(2);
            var who = k.Current;
            if (who.Word(0x14B) > 0 || who.Word(0x14D) > 0 || who.Word(0x14F) > 0)
                k.Add(3);
            if (who.Items.Count > 0)
                k.Add(4);
            k.Add(5);
            k.Lit = lit;
            byte key = k.Menu();
            lit = k.Lit;
            if (k.Extended != 0 && key == Escape)
            {
                k.Extended = 0;
                key = 5;
            }
            if (k.Extended == 0)
            {
                switch (key)
                {
                    case 0: k.View(); break;
                    case 1: k.Take(); break;
                    case 2: k.Pool(); break;
                    case 3:
                        k.DropMoney();
                        k.ClearBox();
                        break;
                    case 4:
                        k.Items();
                        k.Clear();
                        break;
                    case 5: done = true; break;
                }
            }
            else if (key is KeyUp or KeyDown)
            {
                k.MemberLine(false);
                k.MemberKey(key);
                k.MemberLine(true);
            }
        }
        while (!done);
        k.Write(k.SavePath + TempFile);
        k.Reset();
    }
}
