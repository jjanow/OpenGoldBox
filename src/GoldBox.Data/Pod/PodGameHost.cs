using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Data.Pod;

/// <summary>
/// The VM host of <see cref="PodGame"/> (PoD, docs/re/pod-explore.md section 5): the text window, menus and keys go to
/// the player (<see cref="IPodPlayer"/>); LOADFILES' map and wall set, the clock (<c>tpov_00b2:02e7</c>), the random
/// numbers, PROGRAM and the camp are the game's; COMBAT, SHOP, the camp menu, PROGRAM 0 and the sounds go to
/// <see cref="PodHooks"/> (refused with a "NOT READ YET" line while a hook is unset). The entry points PoR's and Curse's
/// handlers use and PoD's do not reach are no-ops.
/// </summary>
public sealed class PodGameHost(PodGame game) : IEclHost
{
    // The PoD routines this host ports (one per line, for the routine ledger's status pass):
    // PoD tpov_0040:23fd JOURNAL's line (Journal)
    // PoD tpov_0055:16b9 CALL 1's map reads (Call)
    // PoD tpov_0055:1285 CALL 2's map reads after the VM's square forward (Call)
    // PoD tpov_0040:1ec2 the camp's menu hook (ProgramCamp)
    // PoD tpov_0040:1f1f PROGRAM (Program)

    private IPodPlayer P => game.Player;
    private PodHooks H => game.Hooks;

    // ---- Text window, menus, keys ----------------------------------------------------------------------------------
    public void Print(string text, bool clearFirst) => P.Print(text, clearFirst);
    public void PrintReturn() => P.PrintReturn();
    public void ClearBox() => P.ClearText();
    /// <summary>CLEARTEXT (PoD 0x23): the text window cleared (<c>tpov_0108:167d</c>).</summary>
    public void ClearTextWindow() => P.ClearText();
    /// <summary>DELAY (opcode 0x3A, PoD <c>tpov_0040:176a</c>): PC + 1, then Crt.Delay(600) (<c>root:76ac</c>): 600 ms,
    /// whatever the delay factor.</summary>
    public void Delay() => P.Pause(600);
    public ushort VerticalMenu(string prompt, IReadOnlyList<string> choices) => P.Menu(prompt, choices, true);
    public ushort HorizontalMenu(IReadOnlyList<string> choices) => P.Menu(null, choices, false);
    public int InputNumber() => P.InputNumber();
    public string InputString() => P.InputString();
    /// <summary>WHO (PoD <c>tpov_0040:1bb5</c>): the member pick <c>tpov_00ec:3497</c>(prompt, 0, 0, var DS:9CEE) makes
    /// the member picked current; nobody picked keeps the current one [?] (the var's nil case not read).</summary>
    public void Who(string prompt)
    {
        if (P.PickMember(prompt) is { } k && game.Memory.Party is { } party && k >= 0 && k < party.Members.Count)
            party.CurrentIndex = k;
    }
    public int? PickCharacter(string prompt) => P.PickMember(prompt);
    /// <summary>
    /// WAITKEY <c>tpov_0040:1641</c> (and JOURNAL's tail): the one-item menu <c>tpov_0055:0f49</c>("", DS:0E34 "~Press button
    /// or enter to continue", 1, DS:C584), its one word lit on row 24 (the same look as the summary's DS:0E12, s185:
    /// DOSBox-X), the answer ignored, then the box cleared (<c>tpov_0108:167d</c>). Without the program's text (no
    /// GAME.EXE seen) the player's own key wait.
    /// </summary>
    public void WaitKey()
    {
        if (game.Hooks.KeyWaitWord is { Length: > 0 } word)
        {
            P.KeyMenu("", [word]);
            P.ClearText();
        }
        else
            P.WaitKey();
    }

    /// <summary>
    /// JOURNAL <c>tpov_0040:23fd</c> (PoD): the operand fetched (<c>tpov_0055:0000(1)</c>, <c>tpov_0055:0136(1)</c>),
    /// the cursor homed (DS:9D93 := 0x11, DS:9D92 := 1), then the line "…journal entry " + the number + "." printed in
    /// the text window (rows 0x11–0x16, columns 1–0x26, colour 10 [?] not passed to the player) from the catalogue's
    /// PodExplore.JournalEntry / JournalEnd; no clear. The key wait follows (<see cref="WaitKey"/>, the VM's next host
    /// call). The journal book itself is the player's.
    /// </summary>
    public void Journal(byte entry)
    {
        var texts = game.Content.ModuleTexts();
        string head = texts?.GetValueOrDefault("PodExplore.JournalEntry") ?? "JOURNAL ";
        string tail = texts?.GetValueOrDefault("PodExplore.JournalEnd") ?? "";
        P.Print(head + entry.ToString(System.Globalization.CultureInfo.InvariantCulture) + tail, false);
        JournalEntries.Add(entry);
    }

    /// <summary>The journal entries the party was sent to, in order (for the Client's QoL journal list).</summary>
    public List<byte> JournalEntries { get; } = [];

    // ---- World -----------------------------------------------------------------------------------------------------
    /// <summary>LOADFILES' map (global byte 0x12 := v1 by the VM): GEO1 block <paramref name="map"/>; the map readers'
    /// off-map rule follows the running script (<see cref="PodExplore.Bounded"/>).</summary>
    public void LoadMap(int map) => game.Load3DMap(map); // PoD tpov_012a:1150
    /// <summary>LOADFILES' wall set (DS:A9F8 := v2 by the VM): the view's art (the VGA view lane draws from it).</summary>
    public void LoadWallSet(int slot, int? set) { }
    public void LoadOutdoorPicture() { }
    /// <summary>
    /// ECL PICTURE <c>tpov_0040:07db</c> (PoD; the VM ran <see cref="PodViewRedraw.Picture"/> first): a head picture
    /// (v &lt; 0xF0: PIC block v, <c>tpov_0111:01f1</c>("pic", v, 0) and frame 0 at (3, 3), <c>tpov_0111:00a8</c>) goes up in
    /// the view window; 0xFF takes it down. The outdoor pictures (0xF0..0xFE, <c>tpov_0111:0b1c</c>) are not drawn by the
    /// Client yet [?]; one takes a head picture down.
    /// </summary>
    public void Picture(ushort picture)
    {
        if (picture < 0xF0)
            P.ViewPicture(picture, true);
        else
            P.ViewPicture(null, true);
    }
    public void Clock(ushort minutes) => game.AdvanceClock(1, minutes);
    /// <summary>CLOCK (PoD <c>tpov_0040:1b23</c>) → <c>tpov_00b2:02e7(unit, amount)</c>: <see cref="PodGame.AdvanceClock"/>
    /// (<see cref="GoldBox.Core.Game.PodClock.Advance"/> on the game's camp state).</summary>
    public void AdvanceClock(byte amount, byte unit)
    {
        if (unit <= 6)
            game.AdvanceClock(unit, amount);
    }
    public ushort Random(ushort range) => range == 0 ? (ushort)0 : game.Rng.Next(range);
    public void ScriptChanging(ushort script) { }
    /// <summary>
    /// CALL's map reads (PoD): 1 = <c>tpov_0055:16b9</c>: the event byte DS:A9F7 read again (<c>tpov_012a:06bc</c>), and
    /// when a redraw flag is set (DS:C584, C586, C588, C589, C58B; <see cref="PodViewRedraw.Refresh"/>, which the VM ran
    /// before this call: <see cref="PodViewFlags.LastRefresh"/>) the view redrawn and the wall ahead DS:A9F6 read again
    /// (<c>tpov_012a:05b9</c>) only then (the encounter draw's C584 / C586 are tracked: <c>PodEncounterDraw</c>).
    /// 2 = <c>tpov_0055:1285</c>'s reads after the VM's square forward: the event byte and the wall ahead.
    /// </summary>
    public void Call(ushort routine)
    {
        if (routine is not (1 or 2) || game.Map is not { } map)
            return;
        var p = game.Memory.Position;
        int script = game.Vm.CurrentScript;
        p.EventByte = PodExplore.EventByte(map, script, (sbyte)p.X, (sbyte)p.Y);
        // PoD tpov_0055:16b9 reads the wall ahead only after CALL 1's redraw (PodViewFlags.LastRefresh: every setter of
        // C584 / C586 is tracked since s176, the encounter draw tpov_0055:046d included); CALL 2 always reads it.
        if (routine == 2 || game.Memory.PodView.LastRefresh is not null)
            p.WallAhead = PodExplore.Wall(map, script, (sbyte)p.X, (sbyte)p.Y, p.Facing);
    }

    /// <summary>PROGRAM (PoD <c>tpov_0040:1f1f</c>): 0 the start menu (hook), 1 save to slot Z and quit, 2 quit.</summary>
    public void Program(ushort program)
    {
        switch (program & 0xFF)
        {
            case 0:
                if (H.StartMenu is { } start)
                    start(game);
                else
                    P.Refused("START MENU");
                break;
            case 1:
                H.AutoSave?.Invoke(game);
                break;
        }
    }

    /// <summary>The camp's menu (<c>tpov_0040:1ec2</c>, PROGRAM 9 and the Encamp word): the camp hook; true = interrupted.</summary>
    public bool ProgramCamp()
    {
        if (H.Camp is { } camp)
            return camp(game);
        P.Refused("CAMP");
        return false;
    }

    // ---- Lanes' screens --------------------------------------------------------------------------------------------
    /// <summary>COMBAT (PoD <c>tpov_0040:11fd</c>): the fight, temple, vault or treasure hook.</summary>
    public void PodCombat(string screen)
    {
        var hook = screen switch
        {
            "fight" => H.Fight,
            "temple" => H.Temple,
            "vault" => H.Vault,
            _ => H.Treasure,
        };
        if (hook is not null)
            hook(game);
        else
            P.Refused(screen.ToUpperInvariant());
    }

    public void Combat() => PodCombat("fight");
    public IReadOnlyList<byte> PodShopStock(byte set) => H.ShopStock?.Invoke(game, set) ?? [];
    /// <summary>TREASURE's and SHOP's 17-byte item template (<see cref="PodGame.ItemTemplate"/>).</summary>
    public byte[]? PodItemTemplate(byte id) => game.ItemTemplate(id);
    /// <summary>LOADMON's loader PoD <c>tpov_0055:0367</c> (<see cref="PodGame.LoadMonster"/>).</summary>
    public EclCharacter? PodLoadMonster(byte monster, byte picture, int iconSlot) => game.LoadMonster(monster, picture, iconSlot);
    public void Shop(byte set)
    {
        if (H.Shop is { } shop)
            shop(game, set);
        else
            P.Refused("SHOP");
    }
    public void Sound(bool music, byte number) => H.Sound?.Invoke(music, number);

    // ---- Not reached by PoD's handlers -----------------------------------------------------------------------------
    public ushort Parley(ushort haughty, ushort sly, ushort nice, ushort meek, ushort abusive) => 0;
    public ushort? EncounterMenu(EclEncounterMenu menu) => null;
    public void LoadCharacter(ushort index) { }
    public void LoadMonster(ushort monster, ushort count, ushort picture) { }
    public void SetupMonster(ushort monster, ushort distance, ushort picture) { }
    public void Approach() { }
    public void ClearMonsters() { }
    public ushort PartyStrength() => 0;
    public EclPartyCheck CheckParty(ushort field, ushort effect) => default;
    public void Treasure(IReadOnlyList<ushort> values) { }
    public void Rob(ushort wholeParty, ushort moneyPercent, ushort itemChance) { }
    public void Damage(ushort attack, ushort dice, ushort sides, ushort bonus, ushort extra) { }
    public void SpriteOff() { }
    public bool FindItem(ushort item) => false;
    public void AddNpc(ushort monster, ushort morale) { }
    // PoD tpov_006e:1aa3 the monster loader ADDNPC's tpov_006e:1e05 calls (PodNpcLoader.Load; MON1, the item pool)
    public EclCharacter? CreateNpc(ushort monster) =>
        Core.Game.PodNpcLoader.Load(game.Content.Monster(1, monster), game.Recalc is { } r ? r.D : null);
    public (ushort Slot, ushort Character)? Spell(ushort spell) => null;
    public void Protect(ushort address) { }
    /// <summary>The copy protection PoD tpov_0049:00f4 (a journal word asked; called by the main program root:0000 at
    /// start-up): left out, as Curse's tpov_003f:0118 (<see cref="IEclHost.CopyProtection"/>, a no-op there too).</summary>
    public void CopyProtection() { }
}
