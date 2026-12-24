using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Data.Pod;

/// <summary>
/// The VM host of <see cref="PodGame"/> (PoD, docs/re/pod-explore.md section 5): the text window, menus and keys go to
/// the player (<see cref="IPodPlayer"/>); LOADFILES' map and wall set, the clock (<c>tpov_00b2:02e7</c>), the random
/// numbers, PROGRAM and the camp are the game's; COMBAT, SHOP, the camp menu, PROGRAM 0 and the sounds go to
/// <see cref="PodHooks"/> (refused with a "NO PROGRAM DATA" line while a hook is unset). The entry points PoR's and Curse's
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
    /// <summary>Dark Queen's HMENUWIN (0x422B7): DS:7791 at the text cursor, the window kept.</summary>
    public void MenuQuestion() =>
        P.Print(game.Content.ModuleTexts()?.GetValueOrDefault(GoldBox.Core.Game.EncounterHost.MenuQuestionKey) is { Length: > 0 } t ? t : "what do you do?", false);
    /// <summary>CLEARTEXT (PoD 0x23): the text window cleared (<c>tpov_0108:167d</c>).</summary>
    public void ClearTextWindow() => P.ClearText();
    /// <summary>DELAY (opcode 0x3A, PoD <c>tpov_0040:176a</c>): PC + 1, then Crt.Delay(600) (<c>root:76ac</c>): 600 ms,
    /// whatever the delay factor.</summary>
    public void Delay() => P.Pause(600);
    public ushort VerticalMenu(string prompt, IReadOnlyList<string> choices) => P.Menu(prompt, choices, true);
    /// <summary>
    /// HMENU (0x2B, PoD <c>tpov_0040:0fe1</c>, read s186 lane R2): DS:AAE5 := 1, the line '~' + choice + ' ' for each
    /// choice (String[80]), then <c>tpov_0055:0f49</c>(CS:0FE0 "", the line, escape 0, DS:C584), whose '~' line
    /// <c>tpov_0055:0e45</c> (<see cref="HmenuWords"/>) lowers every other capital: each choice is one word with its first
    /// letter its hotkey. Before, the script's capitals went to the menu as they were, every letter a word of its own, and
    /// the line stopped after as many letters as there were choices ("HEAL T").
    /// </summary>
    public ushort HorizontalMenu(IReadOnlyList<string> choices)
    {
        P.SetMenuLit(1);
        return P.Menu(null, HmenuWords(choices), false);
    }

    /// <summary>HMENU's line through <c>tpov_0055:0e45</c>, split back into the choices (each the word as the menu shows
    /// it; a choice cut by the String[80] is shortened, one cut off entirely is empty).</summary>
    public static IReadOnlyList<string> HmenuWords(IReadOnlyList<string> choices)
    {
        string line = string.Concat(choices.Select(c => "~" + c + " "));
        if (line.Length > 80)
            line = line[..80];
        var buf = PodMenuHelpers.Buffer(line);
        PodMenuHelpers.TildeLine(buf);
        string shown = System.Text.Encoding.Latin1.GetString(buf, 1, buf[0]);
        var words = new List<string>();
        int at = 0;
        foreach (var c in choices)
        {
            int n = Math.Max(0, Math.Min(c.Length, shown.Length - at));
            words.Add(shown.Substring(at, n));
            at = Math.Min(shown.Length, at + c.Length + 1);
        }
        return words;
    }
    /// <summary>YESNO (0x22, PoD <c>tpov_0040:1677</c>): <c>tpov_0108:2254</c>(DS:278C, DS:5362): Yes lit, Escape asks
    /// again (<see cref="PodHostScreens.YesNo(IPodPlayer, string?, byte, IReadOnlyList{string})"/>).</summary>
    public bool YesNo() => PodHostScreens.YesNo(P, null, 0, PodHostScreens.YesNoWords(game));
    public int InputNumber() => P.InputNumber();
    public string InputString() => P.InputString();
    /// <summary>WHO (PoD <c>tpov_0040:1bb5</c>): the member pick <c>tpov_00ec:3497</c>(prompt, 0, 0, var DS:9CEE) makes
    /// the member picked current; with a = 0 Exit and Escape answer the lit member too, so the pick always answers.</summary>
    public void Who(string prompt)
    {
        if (game.Memory.Party is { } party && PodHostScreens.PickMember(game, prompt, PodPickArgs.Who(party.CurrentIndex)) is { } k)
            party.CurrentIndex = k;
    }
    public int? PickCharacter(string prompt) =>
        PodHostScreens.PickMember(game, prompt, PodPickArgs.Who(game.Memory.Party?.CurrentIndex ?? 0));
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
    /// the text window (rows 0x11–0x16, columns 1–0x26, colour 10, presentation, not passed to the player) from the catalogue's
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
    /// the view window; an outdoor picture (0xF0..0xFE: BIGPIC1 block v on the full screen, <c>tpov_0111:0b1c</c>(v) and
    /// <c>:0baf</c>, the party marker after it in game mode 3) takes the head picture's place; 0xFF takes both down.
    /// </summary>
    public void Picture(ushort picture)
    {
        P.ViewPicture(picture < 0xF0 ? picture : null, true);
        P.OutdoorPicture(picture is >= 0xF0 and < 0xFF ? picture : null);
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

    /// <summary>ECL DAMAGE's attack: PoD <c>tpov_00e2:112c</c>(g, member) (<see cref="EffectHandlers.PodWeaponRoll"/>).</summary>
    public bool PodAttackHits(EclCharacter member, int attack) => game.Effects.PodWeaponRoll(member, (byte)attack);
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

    /// <summary>PROGRAM (PoD <c>tpov_0040:1f1f</c>): 0 the start menu (hook), 1 save to slot Z and quit (Dark Queen: the ending film), 2 quit; Dark Queen's 3 takes a level.</summary>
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
            case 1 when game.IsDqk:
                P.Animation("ending"); // 0x3878B; no save, and the script goes on (0x328CF)
                break;
            case 3 when game.IsDqk: // 0x4F66D: the coffin's vampire takes two levels (script 0x3D)
                if (game.Memory.Party?.Current is { } bitten)
                    game.Effects.DqkScriptDrain(bitten);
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

    // ---- DAMAGE's and SETUPMON's callees (s186) ----------------------------------------------------------------------
    // PoD tpov_0055:157f DAMAGE's apply (PodApplyDamage)
    // PoD tpov_00e2:112c DAMAGE's attack roll (PodAttackHits)

    /// <summary>
    /// SETUPMON <c>tpov_0040:02e3</c>'s <c>tpov_0055:03d7</c>(facing, y, x): the free squares ahead
    /// (<see cref="PodHostScreens.FreeAhead"/>: outdoors 2 with global byte 0x37 := 2, in 3D at most 2); 255 without a map.
    /// </summary>
    public byte PodDistanceAhead() => PodHostScreens.FreeAhead(game) ?? 255;

    /// <summary>
    /// DAMAGE's saving throw: <c>tpov_00e2:12c9</c>(record, g &amp; 7, f &amp; 0x0F) as the handler pushes it (s186, read
    /// at <c>tpov_0040:18ab</c> / <c>:1910</c>): g &amp; 7 (− 1 for the current character) indexes the save bytes 0x132,
    /// f &amp; 0x0F is added to the roll; <see cref="Core.Game.EffectHandlers.SavingThrow"/> on the game's PoD engine.
    /// </summary>
    /// (The VM's names are swapped: its "bonus" g &amp; 7 is <c>:12c9</c>'s save index, its "type" f &amp; 0x0F the roll's
    /// addition; checked s186 against <c>:12c9</c>'s 0x132 + index and the pushes at <c>tpov_0040:18b1</c>.)
    public bool PodSavingThrow(EclCharacter member, int bonus, int type) => game.Effects.SavingThrow(member, bonus, type);


    /// <summary>
    /// DAMAGE's apply <c>tpov_0055:157f</c>(damage, record) (s186): nothing for a record out of play (0x1EE = 0); the line
    /// "  " + name + (damage above HP + 10 in the program, from HP + 10 here (an original bug fixed): CS:1557 " dies. ", else CS:155F " is hit FOR " + damage + CS:156C " points
    /// of Damage.") printed in the text window (1, 0x11)–(0x26, 0x16) in 15 on 0 on a new row (DS:9D92 := 0x26; past row
    /// 0x16 the page prompt and the window cleared: the window print's paging), then the hit <c>tpov_00ec:2851</c>
    /// (<see cref="Core.Game.EffectHandlers.PodInflictDamage"/>: past HP by more than 9 dead, by 1..9 dying, to 0
    /// unconscious), then the party list redrawn (<c>root:56f7</c>, <c>tpov_00ec:07c0</c>: the Client's list follows the
    /// records).
    /// </summary>
    public void PodApplyDamage(EclCharacter member, int damage)
    {
        if (member[CreatureField.InPlay] == 0)
            return;
        ushort dmg = (ushort)damage;
        var texts = game.Content.ModuleTexts();
        string T(string key) => texts?.GetValueOrDefault(key) ?? "";
        // the program says "dies" only above HP + 10, while the hit kills from HP + 10 on: an original bug, fixed
        // (docs/re/original-bugs.md "a script's damage that kills reads as a hit")
        string line = member.Hp + 10 <= dmg
            ? "  " + member.NameInText + T("Msg.DamageDies")
            : "  " + member.NameInText + T("Msg.DamageHitFor") + dmg.ToString(System.Globalization.CultureInfo.InvariantCulture)
              + T("Msg.DamagePoints");
        P.PrintReturn();
        P.PrintIn(line, false, 15);
        Core.Game.EffectHandlers.PodInflictDamage(member, dmg, null);
        if (game.IsDqk && member.PoolsRecord[0x1ED] == 5)
            member.PoolsRecord[0x1ED] = 4; // 0x41810: one left dying is only out cold
    }

    /// <summary>ADD EXP's can-train byte <c>tpov_00ec:38fa</c> (<see cref="Core.Game.PodTraining.CanTrain"/>, as the
    /// after-combat award's); without the program's tables the byte stays as it is.</summary>
    public byte PodCanTrain(EclCharacter member)
    {
        if (!_trainingTried)
        {
            _trainingTried = true;
            _training = PodProgram.TrainingFor(game.Content);
        }
        return _training is { } t ? (t.CanTrain(member.Record) ? (byte)1 : (byte)0) : member.Pools[PodRecord.CanTrain];
    }

    private Core.Game.PodTraining? _training;
    private bool _trainingTried;

    // ---- Not reached by PoD's handlers -----------------------------------------------------------------------------
    public ushort Parley(ushort haughty, ushort sly, ushort nice, ushort meek, ushort abusive) => 0;
    public ushort? EncounterMenu(EclEncounterMenu menu) => null;
    public void LoadCharacter(ushort index) { }
    public void LoadMonster(ushort monster, ushort count, ushort picture) { }
    public void SetupMonster(ushort monster, ushort distance, ushort picture) => ShowEncounter();
    public void Approach() => ShowEncounter();

    /// <summary>The Dark Queen's encounter draw 0x40515 (Pools' <see cref="PodEncounterDraw"/>, which the VM ran just before): the sprite over
    /// the 3D view while the enemies come nearer, then the close-up picture. Pools' own is not shown <c>[?]</c>.</summary>
    private void ShowEncounter()
    {
        if (!game.IsDqk || game.Vm.PodLastEncounterDraw is not { } d)
            return;
        P.ViewSprite(d.SpriteDistance is { } frame ? (game.Vm.PodSetup.Sprite, frame) : null);
        if (d.CloseUp)
            P.ViewPicture(game.Vm.PodSetup.Picture, true);
    }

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
        game.IsDqk ? game.DqkCreature(monster) : Core.Game.PodNpcLoader.Load(game.Content.Monster(1, monster), game.Recalc is { } r ? r.D : null);
    public (ushort Slot, ushort Character)? Spell(ushort spell) => null;
    public void Protect(ushort address) { }
    /// <summary>The copy protection PoD tpov_0049:00f4 (a journal word asked; called by the main program root:0000 at
    /// start-up): left out, as Curse's tpov_003f:0118 (<see cref="IEclHost.CopyProtection"/>, a no-op there too).</summary>
    public void CopyProtection() { }
}
