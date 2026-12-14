using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>Move mode (0xA1E6): a direction 0–7, Return or Escape. The answer is a <see cref="MoveInput"/>.</summary>
public sealed record CombatMoveRequest(int MovementLeft) : PlayerRequest;

/// <summary>
/// One pass of the manual aim cursor (0x155F5, <see cref="FightMenu.Manual"/>): the cursor square as Core computed it
/// (<see cref="ManualView"/>). The answer is a <see cref="ManualInput"/> (a direction, Center, Target or Exit), or a
/// <see cref="CursorWalk"/> (a click on another square).
/// </summary>
public sealed record CombatCursorRequest(ManualView View) : PlayerRequest;

/// <summary>A click on a square while the manual cursor is up: the cursor walks there one square per pass.</summary>
public sealed record CursorWalk(int X, int Y);

/// <summary>A creature picked with the mouse on the map while the aim menu is up (answers that menu's request).</summary>
public sealed record AimPick(int X, int Y);

/// <summary>What the combat screen shows in each phase (the line on rows 23/24 and what the map highlights).</summary>
public enum CombatMode { Watch, Menu, Move, Aim, Manual, Done, Speed, Question, Spell, Page }

/// <summary>
/// The combat screen's state: the fight, the creature whose turn it is, the one the panel shows, the view's upper-left
/// cell, the cursor, the panel messages and the lines under the map. The logic thread writes it; the UI draws it only
/// while the logic is parked (<see cref="ScriptRunner"/>), so no locks.
/// </summary>
public sealed class CombatView
{
    public const int ViewSquares = 7;

    public Fight? Fight { get; set; }
    public bool Active => Fight is not null;
    public CombatMode Mode { get; set; }
    /// <summary>The creature whose turn it is (DS:5D92).</summary>
    public EclCharacter? Current { get; set; }
    /// <summary>The creature the status panel shows (the current one, or the aim candidate).</summary>
    public EclCharacter? Shown { get; set; }
    /// <summary>The view's upper-left arena cell (arena header +2/+3).</summary>
    public int ViewX { get; set; }
    public int ViewY { get; set; }
    /// <summary>
    /// The cursor box's square (null = none). DOSBox-X: a light-grey box with a bevel under the icon. The program paints
    /// it into the view (DrawCursorCell, through 0x310D0 while the arena's cursor flag +4 is set) and it stays until
    /// that cell or the whole view is redrawn.
    /// </summary>
    public (int X, int Y)? Cursor { get; set; }
    /// <summary>The cursor's footprint (arena +5: the creature's icon size for 0x319D2, 1 for the aim cursor).</summary>
    public int CursorSize { get; set; } = 1;
    /// <summary>
    /// The turn's end has drawn over <see cref="Cursor"/>'s cell in the view buffer only (0x30A0F draws into DS:4A20
    /// and marks the rows changed, no copy to the screen): the box stays on screen until the next copy, START 0x6192,
    /// which every ScrollView 0x310D0 ends with (<see cref="Scroll"/>). DOSBox-X s69: the box under the last creature
    /// of a round stays through the round's teammate-dying line (s70).
    /// </summary>
    public bool CursorDrawnOver { get; set; }
    /// <summary>The square of the downed picture (COMSPR 11, CreatureDowned 0x3154B), shown during its pause.</summary>
    public (int X, int Y)? HitMarker { get; set; }
    /// <summary>The downed picture's other copy (COMSPR 11 + 128, the light ground): Curse's removal
    /// <c>tpov_0121:0e6f</c> draws the two in turn before its hold.</summary>
    public bool HitMarkerAlt { get; set; }
    /// <summary>
    /// The downed creature's footprint (its slot's icon size DS:5F2A, read before 0x31772 takes it off the map):
    /// 0x315FE–0x31682 draws the picture on every footprint cell (0x3073A, i = 0..3).
    /// </summary>
    public int HitMarkerSize { get; set; } = 1;
    /// <summary>
    /// Curse: a party member's body cell under the downed picture and the terrain it had before the body (the
    /// creature's body entry). Curse's removal <c>tpov_0121:0e6f</c> draws the ground (<c>:0572</c>) and the nine
    /// frames first and only then stores the body entry and terrain 0x1F, so the picture's see-through pixels show the
    /// old ground; Core's <see cref="CombatMap.Downed"/> has already put 0x1F there when the picture is drawn.
    /// </summary>
    public (int X, int Y, byte Terrain)? HitMarkerGround { get; set; }
    /// <summary>A COMSPR picture drawn over a square (PrintNameStringAnim's frames): square, block, mirrored.</summary>
    public (int X, int Y, int Sprite, bool Mirror)? Flash { get; set; }
    /// <summary>
    /// The moving icon (START 0x25C9): its position in thirds of a square (8 pixels) from the view's upper-left corner,
    /// the COMSPR picture (+ 128 for a cell's second picture) and mirrored. Null = none.
    /// </summary>
    public (int Cx, int Cy, int Sprite, bool Mirror)? Flying { get; set; }
    /// <summary>Creatures drawn in their attack pose.</summary>
    public HashSet<EclCharacter> Attacking { get; } = new(ReferenceEqualityComparer.Instance);
    /// <summary>
    /// The status panel's text area (columns 23–38, rows 1–21) with the program's text cursor (DS:5E24 / DS:5E25):
    /// the messages START 0x16EC and 0x77F8 write from row 10 down. The creature's lines (rows 1–7) are drawn live.
    /// </summary>
    public TextWindow Panel { get; } = new(PanelLeft, 1, PanelRight, PanelBottom);   // the Amiga's word wrap under Amiga (s45, TextWindow.AmigaPrint)
    public const int PanelLeft = 23, PanelRight = 38, PanelBottom = 21, MessageTop = 10;
    /// <summary>
    /// The panel's name colour and HP as START 0x1583 last drew them for <see cref="Shown"/>: the program does not redraw
    /// those lines when the creature takes damage or leaves play (DOSBox-X s37: a vampire killed by Magic Missile kept
    /// its yellow name and HP 1 through "takes … damage" and the death text). Null, or another creature, = drawn live.
    /// </summary>
    public (EclCharacter Creature, byte NameColour, int Hp)? ShownLines { get; set; }

    /// <summary>
    /// The panel's AC and readied weapon (a copy of its record, the count included) as START 0x1583 last drew them for
    /// <see cref="Shown"/>: drawn once, like the name and HP (DOSBox-X s70: Darkstar's panel kept "5" darts through his
    /// three throws and the round's teammate-dying line; the Client had composed the line live, "2"). Null, or another
    /// creature, = drawn live.
    /// </summary>
    public (EclCharacter Creature, byte Ac, byte[]? Weapon)? ShownGear { get; set; }

    /// <summary>The panel shows <paramref name="c"/> (START 0x1583): its lines as they are now.</summary>
    public void ShowLines(EclCharacter c)
    {
        Shown = c;
        ShownLines = (c, CombatChooser.NameColour(c), c[FightRules.Hp]);
        ShownGear = (c, c[FightRules.Ac], Fight is { } fight && FightRules.Equipment(c, fight.Items)[FightRules.SlotWeapon] is { } w
            ? (byte[])w.Clone() : null);
        ShownStatus = (c, c[FightRules.InPlay], c[FightRules.Status], FightRules.IsHelpless(c),
            [.. Enumerable.Range(0, PanelBottom + 1).Select(Panel.RowClears)]);
    }

    /// <summary>
    /// The panel's status line (START 0x16A0–0x170D: the out-of-play word or the helpless word, two rows under the
    /// weapon) as START 0x1583 drew it for <see cref="Shown"/>, with the panel rows' blank counts then: the program draws
    /// it once, so it neither appears when the creature turns helpless later nor survives a message's blank of its row
    /// (DOSBox-X s69: Bakshi under Darkstar's cloud, shown by the aim; the Client drew the helpless word live, under
    /// the nausea message's name).
    /// </summary>
    public (EclCharacter Creature, byte InPlay, byte Status, bool Helpless, int[] Clears)? ShownStatus { get; set; }

    /// <summary>
    /// Arena cells the screen still shows as they were (the program has not redrawn them yet): square → terrain. A cell
    /// leaves the hold when the program draws its ground again: a rebuilt view (0x310D0 when the band test moves it, or
    /// with band 0xFF) drops them all; ScrollView's cell redraw (0x30A0F at its square), a step's old cells (0x30C65),
    /// a pose that redraws the ground (0x31232) and the downed picture (0x3154B) drop their own cells; the turn's end
    /// (0x30A0F, view buffer only) drops its cell at the next copy (<see cref="GroundDrawnOver"/>). A turn start
    /// inside the band redraws one cell only, so the rest of a held cloud stays (s71).
    /// </summary>
    public Dictionary<(int X, int Y), byte>? HeldGround { get; set; }

    /// <summary>Held cells the turn's end redrew into the view buffer only (0x30A0F): they leave the hold at the next
    /// copy (START 0x6192 at the end of every ScrollView), as <see cref="CursorDrawnOver"/>.</summary>
    public HashSet<(int X, int Y)> GroundDrawnOver { get; } = [];

    /// <summary>
    /// START 0x6192 copied the view buffer's changed rows to the screen: every row marked since the last copy goes,
    /// so what the turn's end drew into the buffer only (<see cref="CursorDrawnOver"/>, <see cref="GroundDrawnOver"/>)
    /// shows now, whichever cell this copy was for. Copies: every ScrollView (0x310D0), a drawn pose (0x31232), the
    /// downed picture (0x3154B), each frame of the hit and effect pictures (START 0x2B8B). DOSBox-X s71: Brother Sean,
    /// last of the round, kept his box until his cough's effect picture at the round's end.
    /// </summary>
    public void Copied()
    {
        if (CursorDrawnOver)
        {
            Cursor = null;
            CursorDrawnOver = false;
        }
        if (GroundDrawnOver.Count > 0)
        {
            GroundRedrawn(GroundDrawnOver);
            GroundDrawnOver.Clear();
        }
    }

    /// <summary>The program drew the ground of these cells again: they leave <see cref="HeldGround"/>.</summary>
    public void GroundRedrawn(IEnumerable<(int X, int Y)> cells)
    {
        if (HeldGround is not { } held)
            return;
        foreach (var c in cells)
            held.Remove(c);
        if (held.Count == 0)
            HeldGround = null;
    }

    /// <summary>While the status panel's weapon name types: the cells shown so far (null = all).</summary>
    public int? WeaponTyped { get; set; }
    /// <summary>While the Amiga's panel prints its space after the name (hunk 13 +0x3E84): only the name is drawn.</summary>
    public bool PanelNameOnly { get; set; }
    /// <summary>Row 23 (under the map frame): "RANGE = n", "MOVE … = n" and the like.</summary>
    public string? StatusLine { get; set; }
    /// <summary>Row 24 during an AI creature's move (0xB396 and its moves left, AiMoveStep), green; null = none.</summary>
    public string? MovePrompt { get => _movePrompt; set { _movePrompt = value; if (value is not null) Row24Written(); } }
    private string? _movePrompt;

    /// <summary>
    /// Counts the writes and clears of row 24 outside the menus (an AI's start 0x2CFCA, its move prompt, a START 0x1693
    /// message): the last menu drawn stays on the row until one of them (CombatScreen draws it during waits).
    /// </summary>
    public int Row24Writes { get; private set; }

    public void Row24Written() => Row24Writes++;
    /// <summary>Monster icon pictures by icon slot (record 0xBF), from LoadCombatIcon (LOADMON, ADDNPC, the duel).</summary>
    public Dictionary<int, int> IconPictures { get; } = [];

    /// <summary>
    /// A new or loaded game: the party slots 0–7 forget the pictures Curse's ADDNPC loaded into them (monsters' slots
    /// start at 8 and are loaded again by every LOADMON), so a later game's members do not show an earlier one's NPC
    /// icons. A Curse Load (<paramref name="cotabLoad"/>) then loads, as the program's Load does per member with 0xF7
    /// ≥ 0x80 (cotab-ecl.md "Loading a save"), <c>tpov_012a:01d0(0x143, 0x126, "CPIC")</c>: CPIC block 0x126 of the
    /// load's disk into the member's slot.
    /// </summary>
    public void ResetPartySlotIcons(IEnumerable<EclCharacter>? cotabLoad = null, int disk = 0)
    {
        foreach (int slot in IconPictures.Keys.Where(k => k < EncounterState.FirstMonsterIconSlot).ToList())
            IconPictures.Remove(slot);
        foreach (var c in cotabLoad ?? [])
            if (c[CreatureField.Npc] >= 0x80 && c[CreatureField.IconOrder] < EncounterState.FirstMonsterIconSlot)
                IconPictures[c[CreatureField.IconOrder]] = c[CreatureField.RandomByte] | disk << 8;
    }
    /// <summary>The game speed DS:49E2 (0 fastest … 9), shared with the Done menu's Speed.</summary>
    public byte Speed { get; set; }
    /// <summary>A 3D area (DUNGCOM ground) or the wilderness (WILDCOM).</summary>
    public bool Dungeon { get; set; } = true;
    /// <summary>The character screen over the whole frame (View, Items, drop money), or null for the map.</summary>
    public CombatPage? Page { get; set; }
    /// <summary>The text window handler 131 draws over the current screen during its pause.</summary>
    public TextWindow? ItemEffectText { get; set; }
    /// <summary>The message routine's line (START 0x1693: row 24, green) while a page waits out its pause.</summary>
    public string? PageMessage
    {
        get => _pageMessage;
        set
        {
            if (value is null && _pageMessage is not null)
                Row24Clears++;
            _pageMessage = value;
            if (value is not null)
                Row24Written();
        }
    }
    private string? _pageMessage;
    /// <summary>How often <see cref="PageMessage"/> went (the message routine's row 24 cleared after its pause): a fight
    /// that ends right after such a clear leaves row 24 blank, though no frame may have been drawn in between.</summary>
    public int Row24Clears { get; private set; }
    /// <summary>The spell list page a camp-only pick leaves on screen under its message (0x14C0F: START 0x2233 writes
    /// row 24 over the list before the redraw; DOSBox-X s49), drawn with no highlighted row while
    /// <see cref="PageMessage"/> shows.</summary>
    public ListRequest? KeptList { get; set; }

    /// <summary>
    /// The view's band test and move (GAME.OVR 0x30F0E, read s19): the view's centre is (view x + 3, view y + 3); a
    /// point within <paramref name="delta"/> squares of it on both axes leaves the view alone (delta 255: never, with
    /// a band of 0). Otherwise, on each axis where the point is outside the band, the centre steps toward the point
    /// until it reaches it, x kept in 3..46 and y in 3..21 (the whole 7 × 7 view stays in the 50 × 25 arena). True when
    /// the view was redrawn.
    /// </summary>
    public bool Rebuild(int x, int y, int delta)
    {
        // PoD: the program keeps the origin in the arena (+2 / +3), moved by its own scroll PoD tpov_0135:08bf on the
        // panels, steps and turns (PodCombatScreen, PodCombatView.Scroll); the view shows that origin (s185 lane E)
        if (Fight is { Pod: true, Map: CombatMap pm })
        {
            bool moved = ViewX != pm.Arena.ViewX || ViewY != pm.Arena.ViewY;
            ViewX = pm.Arena.ViewX;
            ViewY = pm.Arena.ViewY;
            return moved;
        }
        int cx = ViewX + 3, cy = ViewY + 3;
        int d = delta == 255 ? 0 : delta;
        int minX = cx - d, maxX = cx + d, minY = cy - d, maxY = cy + d;
        if (delta != 255 && x >= minX && x <= maxX && y >= minY && y <= maxY)
            return false;
        if (x < minX)
            while (x < cx && cx > 3) cx--;
        else if (x > maxX)
            while (x > cx && cx < 46) cx++;
        if (y < minY)
            while (y < cy && cy > 3) cy--;
        else if (y > maxY)
            while (y > cy && cy < 21) cy++;
        ViewX = cx - 3;
        ViewY = cy - 3;
        return true;
    }

    /// <summary>
    /// ScrollView (0x310D0, read s19): the target square is (<paramref name="x"/>, <paramref name="y"/>) plus one step
    /// in <paramref name="dir"/> (8 = none); the view moves for it (<see cref="Rebuild"/>; a redrawn view has lost its
    /// cursor box), the cell (x, y) is redrawn (a box there goes), and with <paramref name="cursorSize"/> (the arena's
    /// cursor flag set) the box is drawn on the target square with that footprint.
    /// The attack pose is not kept anywhere in the program: 0x31232 draws frame 1 into the view once. A rebuilt view
    /// draws every creature in play with frame 0 (0x3119F), and the cell redraw 0x30A0F draws the creature on (x, y)
    /// with frame 0 (0x30AB7), so both put an attacker back in its standing pose (read s38).
    /// </summary>
    public void Scroll(int x, int y, int delta, int dir = CombatTables.Center, int? cursorSize = null)
    {
        int tx = x + CombatTables.DirDx[dir], ty = y + CombatTables.DirDy[dir];
        Copied(); // START 0x6192 at the routine's end
        if (Rebuild(tx, ty, delta))
        {
            HeldGround = null; // the rebuilt view is drawn from the arena
            Cursor = null;
            Attacking.Clear();
        }
        else
            GroundRedrawn([(x, y)]); // 0x30A0F: the ground of the one cell (x, y) (0x30C65 with slot 0)
        if (Fight?.Map is CombatMap map && map.At(x, y) is { } occupant)
            Attacking.Remove(occupant);
        if (Cursor == (x, y))
            Cursor = null;
        if (cursorSize is { } size)
        {
            Cursor = (Math.Clamp(tx, 0, CombatArena.Width - 1), Math.Clamp(ty, 0, CombatArena.Height - 1));
            CursorSize = size;
        }
    }

    /// <summary>Whether a square is inside the 7 × 7 view (ViewCoordsValid 0x30E23 on the view-relative square).</summary>
    public bool InView(int x, int y) =>
        x - ViewX is >= 0 and < ViewSquares && y - ViewY is >= 0 and < ViewSquares;

    /// <summary>Centre the view on a square (the aim menu's and the cursor's Center: ScrollView with delta 0).</summary>
    public void Center(int x, int y) => Scroll(x, y, 0);

    public void Clear()
    {
        Fight = null;
        Current = Shown = null;
        Cursor = HitMarker = null;
        CursorDrawnOver = false;
        HeldGround = null;
        GroundDrawnOver.Clear();
        HitMarkerSize = 1;
        HitMarkerGround = null;
        Flash = null;
        Flying = null;
        CursorSize = 1;
        Attacking.Clear();
        Panel.Clear();
        StatusLine = null;
        MovePrompt = null;
        Page = null;
        ItemEffectText = null;
        PageMessage = null;
        KeptList = null;
        Mode = CombatMode.Watch;
    }
}

/// <summary>
/// The player's side of the fight for the Client (<see cref="IFightMenuChooser"/>, on the logic thread): every
/// question the menu (GAME.OVR 0x9B21; docs/re/combat-menu.md) asks becomes a <see cref="PlayerRequest"/> the combat
/// screen answers with keyboard, mouse or pad. The menus are the program's (same words and order); the AI's and the
/// party's actions are shown through the fight's display hooks, each with a pause.
/// </summary>
public sealed partial class CombatChooser(Func<PlayerRequest, object?> ask, CombatView view) : IFightMenuChooser, IItemScreenChooser
{
    public CombatView View { get; } = view;
    public CombatText Text { get; set; } = new();
    /// <summary>Spell names by spell id (null = "SPELL n").</summary>
    public Func<int, string?> SpellName { get; set; } = _ => null;
    /// <summary>Pauses (the attack messages, a step, a turn change); false in tests.</summary>
    public bool Pauses { get; set; } = true;
    /// <summary>DS:4A00 (<see cref="GoldBox.Core.Ecl.EclMemory.TypesText"/>): the panel's texts type out while it is set.</summary>
    public Func<bool> Typing { get; set; } = () => true;

    /// <summary>The creature a click on the map picked while the aim menu is up: the aim menu steps to it (Next).</summary>
    private EclCharacter? _goal;
    private int _goalSteps;
    /// <summary>PoD: the candidate the steps to <see cref="_goal"/> started from (back on it: the goal is not listed).</summary>
    private EclCharacter? _goalFrom;
    /// <summary>The square a click sent the manual cursor to (it walks there one square per pass).</summary>
    private (int X, int Y)? _cursorGoal;
    private int _cursorSteps;

    // ---- Wiring --------------------------------------------------------------------------------------------------

    /// <summary>Shows <paramref name="fight"/> on the combat screen: hooks for turns, attacks, steps and messages.</summary>
    public void Attach(Fight fight)
    {
        View.Fight = fight;
        View.Mode = CombatMode.Watch;
        if (fight.Map is CombatMap map)
        {
            View.ViewX = map.Arena.ViewX;
            View.ViewY = map.Arena.ViewY;
        }
        if (fight.Controller is MenuController mc)
        {
            mc.GameSpeed = View.Speed;
            // Ours, option WEAPON SETS (off = original): FIRE and the melee swap; a swap's refusal is Ready's own
            // message (START 0x1693) and the panel is drawn again as after the AI's readying.
            var handler = (mc.Ai as MonsterAi)?.ItemHandler;
            mc.WeaponSets = () => WeaponSetQol.Current(ws =>
            {
                ws.ItemHandler = handler;
                ws.Notice = (c, n, item) => Notice(n, c, item);
                ws.PanelRedrawn = c => ShowPanel(c);
            });
        }
        fight.TurnStarted = TurnStarted;
        fight.TurnEnded = TurnEnded;
        fight.SotsbAgingPage = SotsbAgingPage;
        fight.AimCellRedrawn = AimCellRedrawn;
        fight.AimEnded = AimEnded;
        fight.RoundViewRedrawn = RoundViewRedrawn;
        fight.AttackStarting = AttackStarting;
        fight.AiAttackAimed = AiAttackAimed;
        fight.AiMoveStarting = Stepping;
        fight.DefenderTurned = DefenderTurned;
        fight.AttackPanel = AttackPanel;
        fight.AttackPosed = AttackPosed;
        fight.AttackMade = AttackMade;
        fight.State.AttackMessage = AttackMessage;
        fight.State.AttackEnd = AttackEnd;
        fight.State.FrontEndPlaysDowned = true;
        fight.State.FleeMessage = FleeMessage;
        fight.State.Flight = Flight;
        fight.State.Posed = Posed;
        fight.State.CotabStepFaced = CotabStepFaced;
        fight.State.StepFaced = StepFaced;
        fight.PartyMemberDying = () => PageSay(Text[CombatMsg.TeammateDying]); // 0xA134 (DOSBox-X s29: row 24, pause)
        fight.PanelShown = c => ShowPanel(c);
        fight.Guarded = _ => PageSay(Text[CombatMsg.Guarding]); // START 0x3226 (DOSBox-X s30: row 24, pause, cleared)
        fight.Moves = new ShownMoves(fight.Moves, Stepping);
        fight.StepDrawing = StepDrawing;
        fight.StepDrawn = Stepped;
        fight.GuardAttacking = GuardAttacking;
        if (fight.Spells is FightSpells spells)
        {
            spells.Announce = Announce;
            spells.CastDone = CastDone;
            spells.ItemUsed = ItemUsed;
            // SotSB's item use tpov_0100:27b6: a scroll not read, "NAME oops!" (tpov_0151:173f(1, DS:7DD5 + 1, CS:27B0))
            if (spells.Sotsb)
                spells.ScrollFailed = user => PrintCreatureMessage(user, Text[CombatMsg.SotsbScrollOops], CombatView.MessageTop, true);
            spells.Event += SpellEvent;
            // SotSB's spell-routine lines (tpov_0151:173f / :270f, s173): under the creature's name from row 10
            spells.SotsbMessage += (who, _, key) => Say(who, Text.Effect(key));
            spells.Effects.Event += EffectMessage;
            // Curse: Fire Shield's letter menus and the miscast message (tpov_00c2:4c42, :12e1)
            // PoD's give-up question tpov_00bb:492c is tpov_0108:2254(DS:14D1, DS:5362): Yes lit, Escape asks again
            spells.CotabMenu = (_, q) => CotabSpellMenus.FireShield(q, Text,
                (prompt, words, cancel) => Choose(CombatMode.Question, prompt, words, PodYesNo && q == 1 ? null : cancel));
            spells.Miscast = Miscast;
            // SotSB: Delayed Blast Fireball's delay, tpov_013c:02cc(10, prompt, 50): digits, above 50 → 50, Escape 0
            spells.SotsbAskDelay = _ => int.TryParse(AmigaView.Number(Ask, new TextRequest(
                    Text.Effect(SotsbEffectTexts.BlastDelay), true, AmigaView.AmountLength(false)) { Maximum = 50 }),
                NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
        }
        if (fight.Controller is MenuController { Ai: MonsterAi ai })
        {
            ai.Message = AiSays;
            // 0xABCF clears row 24 (0x2CFCA) at its start, also after the menu's Quick (D s33: the menu row goes)
            ai.Starting = _ =>
            {
                View.MovePrompt = null;
                View.Row24Written();
                ClearMessageWindow(); // 0xABE7: START 0x2383 after row 24 (0x2CFCA)
            };
            // 0xBF8A's redraw (START 0x1583 at 0xC4D7) when its readying changed anything: the panel cleared and drawn
            // again, the weapon typed from an empty line (DOSBox-X s39: after Quick, "11 DARTS" typed again).
            ai.PanelRedrawn = c => ShowPanel(c);
            // 0x2250A's refusal inside the AI's readying (0xBF8A, s60): START 0x1693 as on the Items page.
            ai.ReadyNotice = (c, n, item) => Notice(n, c, item);
        }
        // Nothing in a fight writes DS:4A00 (the only writers are the start-up 0xE974, PRINT 0x1763 / 0x17DC, ENCMENU
        // 0x2C4F / 0x32E0 and the after-combat end 0x6BAF): the panel's texts through START 0x77F8 type out when the
        // fight starts with it set (after the start-up or a fight, no PRINT or ENCMENU since), else they show at once.
        View.Panel.Typed = TypeDelay;
        View.Panel.WordTyped = WordDelay; // the Amiga's print waits after every word, set flag or not
    }

    /// <summary>
    /// The fight start's line (0xE430–0xE452), on the area screen before the combat screen comes: row 24 cleared
    /// (0x3C5:0x2F = 0x2CFCA, START 0x767B over columns 0–39), PauseOnly (Delay(DS:49E2 × 225) ms; speed 0 waits
    /// nothing) with row 24 blank, then the text at column 0, row 24, colour 10 through START 0x76B6 (one glyph call
    /// per character, not typed), and no pause after it: the program goes on to build the arena and draw the combat
    /// screen. Every fight passes here (0x9881's one call to 0xE402, before its "done at once" test). How long the line
    /// stays up is the time of those loads and builds on the machine (settled by rule (b): machine and disk time); the Client's take none, so the line holds
    /// one Client update (the runner hands it to the screen before that frame's draw). Call before <see cref="Attach"/>
    /// (the combat screen takes over drawing once attached).
    /// </summary>
    public void BattleBegins(FightProgram program = FightProgram.Por)
    {
        if (!Pauses)
            return; // the tests' setting: no waits at all
        // Curse's fight start tpov_005d:1c3b: row 24 cleared (tpov_0104:07ee), root:57f9 = Delay(DS:4FC2 × 100) ms,
        // then the line (root:5029 at column 0, row 24, colour 10) and no pause after it.
        // The Amiga's (hunk 13 +0x247A, read s132): row 24 blanked (hunk 19 +0x58A8), the line through the string routine
        // at (0, 24) in pen 28, no Delay before or after it.
        if (View.Speed is > 0 and <= 9 && !(AmigaView.On && program != FightProgram.Cotab))
            ask(new DelayRequest(TimeSpan.FromMilliseconds(MessageUnit(program) * View.Speed)) { BottomLine = ("", StartLineColour) });
        ask(new DelayRequest(TimeSpan.Zero) { BottomLine = (Text[CombatMsg.BattleBegins], StartLineColour) });
    }

    /// <summary>The fight start's line colour (0xE440: 10, light green).</summary>
    public const byte StartLineColour = 10;

    /// <summary>The typing delay's unit in milliseconds a speed step: PoR's 10 (START 0x777B–0x778D); PoD's print
    /// root:4bd3 waits Delay(global byte 0x11 × 3) a glyph while DS:8815 is set (read s186 lane R2).</summary>
    public int TypeUnitMs { get; init; } = 10;

    /// <summary>The typing delay after each character (START 0x777B–0x778D): Delay(DS:49E2 × <see cref="TypeUnitMs"/>) ms;
    /// speed 0 waits nothing.</summary>
    private void TypeDelay()
    {
        if (View.Speed > 0 && Pauses && Typing())
            _typing.Wait(TimeSpan.FromMilliseconds(TypeUnitMs * View.Speed), t => ask(new DelayRequest(t) { Chained = true }));
    }

    private readonly PacedPause _typing = new();

    /// <summary>The Amiga print's wait after a word (hunk 25 +0x1286: speed × 2 ticks, no typing-flag test).</summary>
    private void WordDelay()
    {
        if (View.Speed > 0 && Pauses)
            ask(new DelayRequest(TextWindow.AmigaWordDelay(View.Speed)) { Chained = true });
    }

    public void Detach(Fight fight)
    {
        if (fight.Controller is MenuController mc)
        {
            View.Speed = mc.GameSpeed;
            mc.WeaponSets = null;
        }
        fight.TurnStarted = null;
        fight.TurnEnded = null;
        fight.RoundViewRedrawn = null;
        fight.AimCellRedrawn = null;
        fight.AimEnded = null;
        fight.AttackStarting = null;
        fight.AiAttackAimed = null;
        fight.AiMoveStarting = null;
        fight.DefenderTurned = null;
        fight.AttackPanel = null;
        fight.AttackPosed = null;
        fight.AttackMade = null;
        fight.State.AttackMessage = null;
        fight.State.AttackEnd = null;
        fight.State.FrontEndPlaysDowned = false;
        fight.State.FleeMessage = null;
        fight.State.Flight = null;
        fight.State.Posed = null;
        fight.State.CotabStepFaced = null;
        fight.State.StepFaced = null;
        fight.PartyMemberDying = null;
        fight.Guarded = null;
        fight.StepDrawing = null;
        fight.StepDrawn = null;
        fight.GuardAttacking = null;
        fight.PanelShown = null;
        if (fight.Spells is FightSpells spells)
        {
            spells.Announce = null;
            spells.CastDone = null;
            spells.ItemUsed = null;
            spells.ScrollFailed = null;
            spells.Event -= SpellEvent;
            spells.Effects.Event -= EffectMessage;
            spells.CotabMenu = null;
            spells.Miscast = null;
            spells.SotsbAskDelay = null;
        }
        if (fight.Controller is MenuController { Ai: MonsterAi ai })
        {
            ai.Message = null;
            ai.PanelRedrawn = null;
            ai.ReadyNotice = null;
        }
        _menu = null;
        _announced = null;
        _goal = null;
        _cursorGoal = null;
        View.Panel.Typed = null;
        View.Panel.WordTyped = null;
        View.Clear();
    }

    private (int X, int Y)? Square(EclCharacter c) =>
        View.Fight?.Map is CombatMap m && m.OnMap(c) ? m.Position(c) : null;

    private int IconSize(EclCharacter c) => View.Fight?.Map is CombatMap m && m.OnMap(c) ? m.IconSize(c) : 1;

    /// <summary>Where each creature stood when last seen (a dropped monster leaves the map before the message).</summary>
    private readonly Dictionary<EclCharacter, (int X, int Y)?> _lastSquare = new(ReferenceEqualityComparer.Instance);
    /// <summary>Each creature's icon size when last seen on the map (the downed picture's footprint).</summary>
    private readonly Dictionary<EclCharacter, int> _lastSize = new(ReferenceEqualityComparer.Instance);

    private void Remember()
    {
        if (View.Fight is not { } f)
            return;
        foreach (var x in f.List)
            if (Square(x) is { } p)
            {
                _lastSquare[x] = p;
                _lastSize[x] = IconSize(x);
            }
    }

    /// <summary>
    /// DisplayMapViewCentered (0x319D2, read s19): ScrollView on the creature's square with the arena's cursor flag set
    /// to <paramref name="cursor"/> and the cursor footprint = its icon size.
    /// </summary>
    private void Centered(EclCharacter c, int delta, bool cursor)
    {
        if (Square(c) is { } p)
            View.Scroll(p.X, p.Y, delta, CombatTables.Center, cursor ? IconSize(c) : null);
    }

    /// <summary>
    /// The status panel (START 0x1583): the creature's lines and an empty message area (it clears columns 23–38, rows
    /// 1–21 first).
    /// </summary>
    private void ShowPanel(EclCharacter c, bool type = true)
    {
        View.Panel.Clear();
        View.ShowLines(c);
        View.WeaponTyped = null;
        // The weapon's name goes through 0x77F8, so it types while DS:4A00 is set (Delay(DS:49E2 × 10) after each
        // character, spaces too); the name, HP and AC lines are fixed-cell strings and show at once. DOSBox-X s29: the
        // weapon typed letter by letter on every panel (turns, attacks, each aim candidate) in a fight entered by a
        // step's COMBAT after a load. The Amiga prints it (hunk 13 +0x3F02–0x3F3E: the print hunk 25 +0x10EC into (23,
        // row + 1)–(38, row + 3), pen 28, cleared) and so waits speed × 2 ticks after each word, typing flag or not.
        if (!type || View.Speed == 0 || !Pauses || View.Fight is not { } fight)
            return;
        var w = FightRules.Equipment(c, fight.Items)[FightRules.SlotWeapon];
        if (AmigaView.On)
        {
            // The Amiga's panel (hunk 13 +0x3E84) calls the creature message routine +0x4970 with the text pointer 0x20,
            // which the string copy (+0x50E20: a "pointer" below 0x100 is one character) makes " ": after the name the
            // print (hunk 25 +0x10EC) waits for the space and again for the NUL, Delay(speed × 2 ticks) each, before the
            // HP and AC rows (FS-UAE s132: 0.76 s at speed 9, 0.11 s at speed 1; s131's "0.34 s" at speed 4).
            View.PanelNameOnly = true;
            ask(new DelayRequest(TextWindow.AmigaWordDelay(View.Speed) * 2) { Chained = true });
            View.PanelNameOnly = false;
            if (w is null)
                return;
            foreach (int shown in WeaponWords(ItemNames.Compose(w, Resources().ItemWord, cotab: Resources().CotabItemNames, sotsb: Resources().SotsbItemNames)))
            {
                View.WeaponTyped = shown;
                ask(new DelayRequest(TextWindow.AmigaWordDelay(View.Speed)) { Chained = true });
            }
            View.WeaponTyped = null;
            return;
        }
        if (w is null || !Typing())
            return;
        int n = WeaponCells(ItemNames.Compose(w, Resources().ItemWord, cotab: Resources().CotabItemNames, sotsb: Resources().SotsbItemNames));
        for (int i = 1; i <= n; i++)
        {
            View.WeaponTyped = i;
            ask(new DelayRequest(TimeSpan.FromMilliseconds(10 * View.Speed)) { Chained = true });
        }
        View.WeaponTyped = null;
    }

    /// <summary>
    /// The Amiga's print of the panel's weapon name: after each word it waits (the last word only the NUL), with the
    /// cells shown so far; the count is of the cells <see cref="WeaponCells"/> counts, in print order.
    /// </summary>
    internal static List<int> WeaponWords(string name)
    {
        var box = new TextWindow(CombatView.PanelLeft, 7, CombatView.PanelRight, 9) { Amiga = true };
        var shown = new List<int>();
        box.WordTyped = () => shown.Add(box.Printed);
        box.PrintIn(CombatView.PanelLeft, 7, CombatView.PanelRight, 9, name, true, 10);
        return shown;
    }

    /// <summary>The cells the panel's weapon name fills when word-wrapped into (23, 7)–(38, 9), spaces included.</summary>
    internal static int WeaponCells(string name)
    {
        var box = new TextWindow(CombatView.PanelLeft, 7, CombatView.PanelRight, 9);
        box.PrintIn(CombatView.PanelLeft, 7, CombatView.PanelRight, 9, name, true, 10);
        int n = 0;
        for (int row = 7; row <= 9; row++)
            for (int col = CombatView.PanelLeft; col <= CombatView.PanelRight; col++)
                if (box.Cell(row, col) is ({ } ch and not '\0', _))
                    n++;
        return n;
    }

    /// <summary>
    /// The end of a cast (0x27F44–0x27F5C): rows 10–21 cleared, then row 23 (the spell label) cleared in a fight
    /// (DOSBox-X s29: Brother Sean's Bless, the label gone with the last blessed message).
    /// </summary>
    private void CastDone(EclCharacter caster)
    {
        ClearMessageWindow();
        View.StatusLine = null;
    }

    /// <summary>
    /// The cast's facing (0x27E00) draws frame 1 and clears the cursor. A travelling spell then rebuilds the view
    /// with frame 0 before its first delay (START 0x27BB), and 0x27EA4 restores frame 0 when the caster is visible.
    /// MakeAttack (0x14113) pauses on frame 1 before it rolls. 0x31232 first scrolls the view to the caster
    /// (ScrollView(its square, 3)) when it is not wholly in view, as for the attack pose: DOSBox-X s41, Darkstar's Sleep
    /// aimed by hand four squares off the view's edge — the view comes back onto Darkstar in the action pose before the
    /// flight (the pose itself stays up only for the machine's drawing time, no wait in the program).
    /// </summary>
    private void Posed(EclCharacter c)
    {
        // Curse's cast tpov_00c2:12e1 stores DS:7600 = 1 (:14fb) after the target pick, right before this pose
        // (0b3f(0, 1, dir, caster)); not at its message, and not at all when nothing is picked (read s131). The menu's
        // Cast (tpov_008d:276d with 0) has stored it already, before the spell list's choice is announced (:27ef).
        if (View.Fight is { Program: FightProgram.Cotab })
            MapShown = true;
        if (Square(c) is not { } sq || !MapShown)
            return;
        if (!WhollyInView(c))
            View.Scroll(sq.X, sq.Y, 3);
        if (View.Cursor == sq)
            View.Cursor = null;
        View.GroundRedrawn(Footprint(c)); // 0x31232 with frame 1: 0x30C65(slot)
        View.Copied();
    }

    /// <summary>
    /// Curse's AI step <c>tpov_005a:09d1</c> before the move (read s131): DS:7600 is set again (<c>:0d03</c>), 0 for a
    /// hostile creature none of whose cells is in view (<c>tpov_0121:0761(0)</c>), else 1 (and 1 whenever DS:75FE is
    /// set: <see cref="FightState.CotabAttacking"/>, 0 on the target search's own steps, what the last pass left on the
    /// fleeing steps at a pass's top), then <c>tpov_0121:0b3f</c>(0, 0, new facing): with the flag set, a creature not wholly in view gets
    /// ScrollView(its square, 3, none) and its cell is redrawn when the icon's side changed. So a dragon that walked
    /// unseen and stepped half into view brings the view onto itself at its next step (DOSBox-X s131, the demo fight
    /// from seed 0: the black dragon from (20, 5), view x 21 → 17, before its attack on Cynthia).
    /// </summary>
    /// <summary>PoR's AI step 0xB3B2 → 0x31232(0, 0, new facing) (read s173): the ground and the cursor box go only when
    /// the icon's side changed; else the icon is drawn over the cell as it is (frame 0).</summary>
    private void StepFaced(EclCharacter c, byte before)
    {
        if (View.Fight is not { } f)
            return;
        bool sideChanged = (before >> 2) != (f.Record(c)[CombatRecord.Facing] >> 2);
        FacingDrawn(c, 0, sideChanged);
    }

    private void CotabStepFaced(EclCharacter c, byte before)
    {
        MapShown = View.Fight?.State.CotabAttacking is > 0 || c[FightRules.Hostile] == 0 || AnyCellInView(c);
        if (!MapShown || View.Fight is not { } f)
            return;
        bool sideChanged = (before >> 2) != (f.Record(c)[CombatRecord.Facing] >> 2);
        FacingDrawn(c, 0, sideChanged);
    }

    /// <summary>
    /// A creature's turn (0x99FD, read s19, order s60): 0x319D2(creature, 2, cursor on): the view keeps the creature
    /// within 2 squares of its centre and the cursor box is drawn under it, for the AI's creatures too; then the panel
    /// (START 0x1583); both before trigger 0x0F, so also for a creature that trigger leaves no action. The box stays
    /// until that cell is redrawn (a step, an attack pose, a scrolled view, the turn's end). The program waits nothing
    /// here.
    /// </summary>
    internal void TurnStarted(EclCharacter c)
    {
        // The turn's start (0x319D2 → 0x310D0) rebuilds the view only when the band test moves it; otherwise it redraws
        // the creature's cell alone, so held cells elsewhere stay (CombatView.Scroll; s71).
        Remember();
        View.Page = null;
        _announced = null; // a cast-now spell the list announced but never cast (no target) is forgotten
        View.Current = c;
        View.HitMarker = null;
        View.Attacking.Clear();
        View.StatusLine = null;
        // Curse (tpov_0057:0281): DS:7600 = 0 for a hostile creature none of whose cells is in view (tpov_0121:0761),
        // else 1; with 0 the turn's centring (tpov_0121:1356), its steps' scrolls and redraws (tpov_008d:0748) and its
        // facing's scroll (tpov_0121:0b3f) are skipped. Set again before each AI step (CotabStepFaced), by an attack
        // (tpov_008d:19db) and by a cast (Posed). s130 DOSBox-X: the demo's dragon walks off-view with the view still.
        MapShown = View.Fight is not { Program: FightProgram.Cotab } || c[FightRules.Hostile] == 0 || AnyCellInView(c);
        if (MapShown)
            Centered(c, 2, true);
        // A menu-driven creature's panel is drawn again by the menu loop (0x9B21) right away: it types once there
        // (DOSBox-X s29: one typing per turn).
        ShowPanel(c, c[CombatRules.AutoCombat] != 0);
        if (c[CombatRules.AutoCombat] != 0)
        {
            View.Mode = CombatMode.Watch;
            Frame();
            // The AI's start (0xABCF) clears row 24 and the message area (MonsterAi.Starting, below), after trigger 0x0F;
            // until then the last creature's move prompt is still up (DOSBox-X s19: Darkstar's box and panel under
            // Rhiannon's prompt).
        }
    }

    /// <summary>
    /// The turn's end (0x99FD, 0x9AD9–0x9AF1): the cell at the creature's square is drawn again (0x30A0F), into the view
    /// buffer only, so its cursor box stays on screen until the next copy (<see cref="CombatView.CursorDrawnOver"/>):
    /// the next turn's start or the round's view redraw (<see cref="RoundViewRedrawn"/>). DOSBox-X s69: Darkstar guarding
    /// last kept his box through the round's teammate-dying line (s70).
    /// </summary>
    internal void TurnEnded(EclCharacter c)
    {
        if (Square(c) is not { } sq)
            return;
        if (View.Cursor == sq)
            View.CursorDrawnOver = true;
        if (View.HeldGround?.ContainsKey(sq) == true)
            View.GroundDrawnOver.Add(sq);
    }

    /// <summary>
    /// Aim's Target redraws the candidate's cell (0x30A0F at 0x15F87 in 0x15D53, then in 0x15B84 with step 0) into the view
    /// buffer only, after the attack: the aim's box stays on screen until the next copy (<see cref="CombatView.Copied"/>).
    /// </summary>
    internal void AimCellRedrawn(EclCharacter c)
    {
        if (Square(c) is { } sq && View.Cursor == sq)
            View.CursorDrawnOver = true;
    }

    /// <summary>
    /// The end of Aim in attack mode (0x15D53, 0x15FC2–0x15FD4): row 23 cleared, so the range line is gone before the
    /// turn's end and anything the round's end shows (DOSBox-X s72: Darkstar's dart thrown last in the round, row 23
    /// blank through the teammate-dying line; the Client had kept the range line there until the next turn). The Amiga's
    /// Aim (hunk 4 +0x5110, its end +0x53D0–0x53E4) clears the same row in attack mode (read s73): every art.
    /// </summary>
    internal void AimEnded(EclCharacter c) => View.StatusLine = null;

    /// <summary>The cells under a creature's icon on the map (0x30C65 with its slot: each of the icon's 4 parts).</summary>
    private List<(int X, int Y)> Footprint(EclCharacter c) =>
        View.Fight?.Map is CombatMap map && map.OnMap(c) ? FootprintAt(map.Position(c), map.IconSize(c)) : [];

    private List<(int X, int Y)> FootprintAt((int X, int Y) at, int size)
    {
        var cells = new List<(int X, int Y)>();
        if (View.Fight?.Map is not CombatMap map)
            return cells;
        for (int i = 0; i < 4; i++)
            if (map.Tables.IconCell(size, i, out int dx, out int dy))
                cells.Add((at.X + dx, at.Y + dy));
        return cells;
    }

    /// <summary>
    /// The end of round's view redraw (0xA087: 0x310D0(8, 0xFF, view x + 3, view y + 3), the arena's cursor flag clear):
    /// the view rebuilt where it is and copied to the screen, after the teammate-dying words and before the
    /// continue-battle question (DOSBox-X s30: no box under the last member while that question is up).
    /// </summary>
    internal void RoundViewRedrawn() => View.Scroll(View.ViewX + 3, View.ViewY + 3, 255);

    /// <summary>
    /// An AI creature's move prompt: 0xB3B2 prints 0xB396 and its movement left ÷ 2 on row 24 as it begins, step or
    /// not (<see cref="Fight.AiMoveStarting"/>), and again before each step taken; the line stays until the screen's row
    /// 24 is written again.
    /// </summary>
    private void Stepping(EclCharacter c)
    {
        if (c[CombatRules.AutoCombat] != 0 && View.Fight is { } f)
        {
            string line = Text[CombatMsg.AiMoveLeft] +
                (f.Record(c)[CombatRecord.Movement] / 2).ToString(CultureInfo.InvariantCulture) + " ";
            bool changed = View.MovePrompt != line;
            View.MovePrompt = line;
            // Curse: the line goes to the screen whatever DS:7600 says (tpov_005a:09d1 prints it at its top); with the
            // map not shown no step frame follows, so the line is a frame of its own (DOSBox-X s131: an off-view
            // hippogriff's "MOVE LEFT = 18, 16, 14 …" counted down with the view standing still).
            if (!MapShown && changed)
                Frame();
        }
    }

    /// <summary>
    /// A step's first half (0x12F0D, 0x12FB4–0x13011), the creature still on its old square: an AI's creature
    /// (0x10F ≠ 0) gets ScrollView(old square, 2) when the new square is off the view; then the old cell is redrawn
    /// (0x30C65: a cursor box there goes). Not shown as a frame of its own: DOSBox-X (s49) goes from the box on the
    /// mover straight to the step.
    /// </summary>
    private void StepDrawing(EclCharacter c, (int X, int Y) to)
    {
        View.HitMarker = null;
        _stepView = (View.ViewX, View.ViewY);
        if (Square(c) is not { } old || !MapShown)
            return;
        bool ai = c[CombatRules.AutoCombat] != 0;
        if (ai && !View.InView(to.X, to.Y))
            View.Scroll(old.X, old.Y, 2);
        if (View.Cursor == old)
            View.Cursor = null;
        View.GroundRedrawn(Footprint(c)); // 0x30C65(slot): the old cells' ground
    }

    /// <summary>
    /// A step's second half (0x1303F–0x1304E, read s19/s49), after the slot moved: ScrollView(new square, 1), or 3 for
    /// an AI's creature. No wait of the program's own: the step is shown for one frame.
    /// </summary>
    private void Stepped(EclCharacter c, (int X, int Y) from)
    {
        Remember();
        bool ai = c[CombatRules.AutoCombat] != 0;
        bool cotab = View.Fight is { Program: FightProgram.Cotab };
        if (Square(c) is not { } p || !MapShown)
        {
            _stepView = null;
            if (ai && cotab)
            {
                GoldBox.Client.Audio.ClientAudio.LogLine($"ai step {c.Name} unseen");
                CotabAiStepHold(CotabAiStepMs); // an unseen creature's step: the same work, nothing drawn
            }
            return;
        }
        var viewBefore = _stepView ?? (View.ViewX, View.ViewY);
        _stepView = null;
        View.Scroll(p.X, p.Y, ai ? 3 : 1);
        if (ai && cotab)
        {
            bool scrolled = viewBefore != (View.ViewX, View.ViewY);
            bool mirrored = View.Fight is { } fight && fight.Record(c)[CombatRecord.Facing] is >= 4 and <= 7;
            int cells = Footprint(c).Count, ms = CotabAiDrawnStepMs(cells, mirrored, scrolled);
            GoldBox.Client.Audio.ClientAudio.LogLine(
                $"ai step {c.Name} {from}->{p} cells {cells} mirrored {mirrored} scroll {scrolled}: {ms} ms");
            CotabAiStepHold(ms);
        }
        else if (ai)
            Frame();
    }

    private (int X, int Y)? _stepView; // the view at the step's first half (StepDrawing), for its scroll

    private static readonly System.Diagnostics.Stopwatch StepClock = System.Diagnostics.Stopwatch.StartNew();
    private TimeSpan _stepDue;

    /// <summary>
    /// The step's machine time (<see cref="CotabAiStepMs"/>, <see cref="CotabAiDrawnStepMs"/>) from the last step's due time, not from now: a pause ends on a whole frame (40 ms
    /// would be 50 at 60 Hz), so what one step overran comes off the next and a walk keeps the 40 ms pace on average.
    /// A step more than a step's time after the last one starts the count again; a step never waits more than one
    /// step's time (no credit builds up when the animation speed shortens or skips the pause).
    /// </summary>
    private void CotabAiStepHold(int ms)
    {
        var now = StepClock.Elapsed;
        var step = TimeSpan.FromMilliseconds(ms);
        _stepDue = now - _stepDue > step ? now + step : _stepDue + step;
        if (_stepDue > now + step)
            _stepDue = now + step; // only an overrun carries, never time a faster setting or a skipped pause saved
        var wait = _stepDue - now;
        if (Pauses)
        {
            ask(new DelayRequest(wait > TimeSpan.Zero ? wait : TimeSpan.Zero) { Animation = true });
            // The pause ends on a frame, up to 16.7 ms after the due time: the step's sound, which follows at once, is
            // placed in the audio at its due time (steps 40 ms apart, not 33 / 50: a restart under the tune's 8 ticks,
            // 33.8 ms, falls before its gate-off and breaks into fragments, sound.md 6.3).
            var late = StepClock.Elapsed - _stepDue;
            GoldBox.Client.Audio.ClientAudio.NextCallLate(late > TimeSpan.Zero ? late : TimeSpan.Zero);
        }
    }

    /// <summary>
    /// Instructions of one Curse AI step from one step sound to the next at the least: the pass's target search
    /// (<c>tpov_005a:0db1</c>), the step <c>:09d1</c> with its prompt, step test, facing and free attacks, the move
    /// <c>tpov_008d:0748</c> and its guards. The program has no wait there (no <c>root:868c</c> / <c>:57f9</c>
    /// on the path; the key check's and the effects' holds come only with a key or an effect message) and its sound
    /// command does not wait either (sound.md 6.2), so the walk goes at the machine's pace, played at DOSBox-X's 3000
    /// cycles as the fireworks and the rest are (s119, s123; not s40's rule, which kept PoR's auto-stop wait). Derived
    /// from DOSBox-X, not counted (the step's drawing goes through the picture buffer with the creatures' own icons):
    /// the seed-0 demo fight (s151, PC speaker, pulse onsets) gave 38–42 ms between an unseen dragon's steps and 34–38 ms
    /// between Rustle's plain steps. Steps drawn mirrored, scrolled or with a bigger icon take longer:
    /// <see cref="CotabAiDrawnStepMs"/> (s151).
    /// </summary>
    public const long CotabAiStepInstructions = 120_000;

    /// <summary><see cref="CotabAiStepInstructions"/> at 3000 cycles (40 ms).</summary>
    public static int CotabAiStepMs =>
        (int)Math.Round(CotabFireworks.MachineTime(CotabAiStepInstructions).TotalMilliseconds);

    /// <summary>Instructions each further cell of a bigger icon adds to a drawn step (the dragon's 2 × 2: 4 cells).</summary>
    public const long CotabAiStepCellInstructions = 54_000;

    /// <summary>Instructions each cell of a mirrored icon (facing 4–7, copied mirrored by START 0x464:0x15C7) adds.</summary>
    public const long CotabAiStepMirroredCellInstructions = 138_000;

    /// <summary>Instructions a step that scrolls the view adds (the view rebuilt), the mirrored cells drawn again on top.</summary>
    public const long CotabAiStepScrollInstructions = 360_000;

    /// <summary>
    /// The machine time of an AI step drawn in view (s151; sound.md 6.3 "D, the demo fight"): the plain step's
    /// <see cref="CotabAiStepInstructions"/>, plus <see cref="CotabAiStepCellInstructions"/> for each cell past the
    /// first, <see cref="CotabAiStepMirroredCellInstructions"/> per cell when the icon is drawn mirrored, and a scroll's
    /// <see cref="CotabAiStepScrollInstructions"/> with the mirrored cells once more. Fitted to DOSBox-X at 3000 cycles
    /// (the seed-0 demo fight, step sound to step sound, three walks paired with the Client's by count; the program has
    /// no wait on the path, so this is the drawing's time, played as the plain step's is; not counted instruction by
    /// instruction): one-cell icons 34–38 ms ×6 (model 40), mirrored 84.5 ×3 (86), scrolled 152 / 169 (160),
    /// mirrored and scrolled 245 ×2 (252); the dragon's 2 × 2 icon 84.5–97.2 ×5 (94), mirrored (stepping south)
    /// 270–283 ×6 (278), mirrored and scrolled 630 ×1 (582). That the mirrored copy is what costs is read (cotab13 s173):
    /// the icon drawer <c>tpov_012a:0504</c> copies the slot's picture with two block moves for facings 0–3 and builds a
    /// mirrored copy through <c>root:2df4</c> (a bit reversal per plane byte, <c>root:2cb1</c>) for facings 4–7. Not
    /// measured: the dragon scrolled unmirrored, other icon sizes; settled by rule (b) as machine drawing time, the
    /// same per-cell terms are used; left: an eastward dragon step at 211 ms and a
    /// step whose facing scroll (<c>tpov_0121:0b3f</c>) moved the view first (427 ms; held as a plain step here).
    /// </summary>
    public static int CotabAiDrawnStepMs(int cells, bool mirrored, bool scrolled)
    {
        int mirroredCells = mirrored ? cells : 0;
        long n = CotabAiStepInstructions + CotabAiStepCellInstructions * Math.Max(0, cells - 1)
                 + CotabAiStepMirroredCellInstructions * mirroredCells
                 + (scrolled ? CotabAiStepScrollInstructions + CotabAiStepMirroredCellInstructions * mirroredCells : 0);
        return (int)Math.Round(CotabFireworks.MachineTime(n).TotalMilliseconds);
    }

    /// <summary>0x12E22 before a guard's attack on a creature that stepped next to it: ScrollView(its square, 2).</summary>
    private void GuardAttacking(EclCharacter mover)
    {
        if (Square(mover) is { } p)
            View.Scroll(p.X, p.Y, 2);
    }

    /// <summary>A creature's name in a fight message: DOS upper case; the Amiga's name routine (hunk 13 +0x4AD4) draws it as stored.</summary>
    private static string Name(EclCharacter c) => AmigaView.Case(c.Name);

    /// <summary>
    /// The colour of a creature's name (START 0x23B6, read s19): out of play (0x10D = 0) light red, hostile (0x10E = 1)
    /// yellow, else cyan.
    /// </summary>
    public static byte NameColour(EclCharacter c) =>
        c[FightRules.InPlay] == 0 ? (byte)12 : c[FightRules.Hostile] == 1 ? (byte)14 : (byte)11;

    // ---- The panel's message routines -------------------------------------------------------------------------------

    /// <summary>
    /// START 0x16EC in a fight (read s19): columns 23–38 from <paramref name="row"/> to 21 cleared, the creature's name
    /// at (23, row) in its colour (<paramref name="nameColour"/>, else <see cref="NameColour"/>), the text word-wrapped
    /// into (23, row + 1)–(38, 21) in green (START 0x77F8, cleared first); with <paramref name="pause"/> the game-speed
    /// pause, then the message area is cleared (START 0x2383).
    /// </summary>
    private void PrintCreatureMessage(EclCharacter? c, string text, int row, bool pause, byte? nameColour = null)
    {
        var p = View.Panel;
        p.ClearRect(CombatView.PanelLeft, row, CombatView.PanelRight, CombatView.PanelBottom);
        if (c is not null)
            p.Put(row, CombatView.PanelLeft, Name(c), nameColour ?? NameColour(c));
        p.PrintIn(CombatView.PanelLeft, row + 1, CombatView.PanelRight, CombatView.PanelBottom, text, true, 10);
        if (pause)
        {
            Pause(MessageMs);
            ClearMessageWindow();
        }
    }

    /// <summary>START 0x2383 in a fight: columns 23–38, rows 10–21 cleared.</summary>
    private void ClearMessageWindow() =>
        View.Panel.ClearRect(CombatView.PanelLeft, CombatView.MessageTop, CombatView.PanelRight, CombatView.PanelBottom);

    /// <summary>A creature and a text in the panel from row 10 with the pause (START 0x16EC with pause on).</summary>
    /// <summary>START 0x2EEA's words: fully healed when HP 0x11B equals the maximum 0x32 (00BA:2353), else partially.</summary>
    private string HealedWords(EclCharacter c) => Text[c[CreatureField.Hp] == c[CreatureField.HpMax] ? CombatMsg.FullyHealed : CombatMsg.PartiallyHealed];

    private void Say(EclCharacter? who, string text)
    {
        View.Page = null;
        View.Mode = CombatMode.Watch;
        PrintCreatureMessage(who, text, CombatView.MessageTop, true);
    }

    // ---- Attacks (0x1407F, 0x12AF4) -----------------------------------------------------------------------------------

    /// <summary>
    /// MakeAttack's entry (0x1407F). The facings are not changed yet. The view does not move here: only the AI's own
    /// attack step scrolled it before (<see cref="AiAttackAimed"/>); a move's free attack (0x130AD) comes with the view
    /// where it was (DOSBox-X s69). Row 23 is not written: Aim's range line stays through the attack (DOSBox-X s71:
    /// Darkstar's dart from Aim → Target, "Range = 3" up through the hit and the downed words).
    /// </summary>
    internal void AttackStarting(EclCharacter attacker, EclCharacter defender)
    {
        MapShown = true; // Curse tpov_008d:19db: DS:7600 = 1
        Remember();
        View.Page = null;
        View.Mode = CombatMode.Watch;
    }

    /// <summary>
    /// The AI's attack step (0xBA22): ScrollView(its square, 2, direction to the target); a cell redraw there, the cursor
    /// box goes. Before the sweep test and MakeAttack.
    /// </summary>
    internal void AiAttackAimed(EclCharacter attacker, EclCharacter defender)
    {
        // Curse (tpov_005a:0db1 at :10d5): tpov_0121:09dd(29bc(attacker → target), 2, its square): Curse's slope
        // direction, not PoR's cone test (pushes re-read s131: attacker first). The demo dragon's view move before its
        // attack (s130's question) is the step's DS:7600 store and facing scroll (CotabStepFaced), not this aim.
        if (Square(attacker) is { } a && View.Fight?.Map is CombatMap map)
            View.Scroll(a.X, a.Y, 2, View.Fight is { Program: FightProgram.Cotab }
                ? map.DirectionTowardCotab(attacker, defender) : map.DirectionToward(attacker, defender));
    }

    /// <summary>
    /// The defender turns to face the attacker (0x14085–0x140E1, read s39): when any of its cells is in view (0x30E54
    /// with 0), 0x31232 with frame 0 draws it, first scrolling the view to it (ScrollView(its square, 3)) when it is
    /// not wholly in view. DOSBox-X s39: Darkstar's darts at the wild boar half in view — the view moves onto the boar
    /// before Darkstar's panel types, and comes back with Darkstar's pose. 0x31232 redraws the ground under the
    /// frame-0 icon only when the icon's side changes (old facing ÷ 4 ≠ new ÷ 4, 0x31274–0x31285); otherwise it draws
    /// the icon over what the view holds, so a box on the defender (the aim's) stays (read s71; DOSBox-X s72: Thrender's
    /// Aim → Target on an orc already facing east, the box kept through its turn and the hit).
    /// </summary>
    private void DefenderTurned(EclCharacter defender, byte before)
    {
        if (!AnyCellInView(defender) || View.Fight is not { } f)
            return;
        bool sideChanged = (before >> 2) != (f.Record(defender)[CombatRecord.Facing] >> 2);
        FacingDrawn(defender, 0, sideChanged);
    }

    /// <summary>MakeAttack's panel (START 0x1583 at 0x140FE): the attacker still in its old facing.</summary>
    private void AttackPanel(EclCharacter attacker) => ShowPanel(attacker);

    /// <summary>
    /// The attack pose (0x31232 with frame 1 at 0x14113, its facing now set: the cell is redrawn, a cursor box there
    /// goes; scrolled to first when not wholly in view) and Delay(100) (0x1412E). The Amiga's MakeAttack (hunk 4
    /// +0x38B8, read s134) draws the pose (hunk 22 +0xD9C with frame 1) and goes straight on to the missile (hunk 4
    /// +0x4542) or the attack (+0x34AE): no Delay, so under the Amiga art (PoR) the pose waits nothing of its own.
    /// </summary>
    private void AttackPosed(EclCharacter attacker)
    {
        FacingDrawn(attacker, 1);
        if (!(AmigaView.On && View.Fight is not { Program: FightProgram.Cotab }))
            Pause(AttackPoseMs, animation: true);
    }

    /// <summary>
    /// 0x31232(creature, facing, frame): when the creature is not wholly in view (0x30E54 with 1), ScrollView(its
    /// square, 3, none) first; then, when the frame is not 0 or the icon's side changes (<paramref name="ground"/>),
    /// the ground under its icon is drawn again (0x30C65(slot): a cursor box there goes, held cells there leave the
    /// hold), and its icon is drawn with the frame (1 = the action pose) and copied to the screen (START 0x6192).
    /// </summary>
    private void FacingDrawn(EclCharacter c, int frame, bool ground = true)
    {
        if (Square(c) is not { } sq)
            return;
        if (!WhollyInView(c))
            View.Scroll(sq.X, sq.Y, 3);
        if (!ground && frame == 0)
        {
            View.Attacking.Remove(c);
            View.Copied(); // the icon drawn and copied (START 0x6192 at 0x31316)
            return;
        }
        if (View.Cursor == sq)
            View.Cursor = null;
        View.GroundRedrawn(Footprint(c));
        View.Copied();
        if (frame == 1)
            View.Attacking.Add(c);
        else
            View.Attacking.Remove(c);
    }

    /// <summary>Curse's DS:7600 (the map display's flag, set at each turn's start; always true on PoR). See
    /// <see cref="TurnStarted"/>.</summary>
    internal bool MapShown { get; private set; } = true;

    /// <summary>0x30E54(creature, 0): it has an icon on the map and at least one footprint cell is in the view.</summary>
    private bool AnyCellInView(EclCharacter c)
    {
        if (View.Fight?.Map is not CombatMap map || !map.OnMap(c))
            return false;
        var (x, y) = map.Position(c);
        for (int i = 0; i < 4; i++)
            if (map.Tables.IconCell(map.IconSize(c), i, out int dx, out int dy) && View.InView(x + dx, y + dy))
                return true;
        return false;
    }

    /// <summary>The fixed wait after the attack pose is drawn (Delay(100) at 0x1412E).</summary>
    private const int AttackPoseMs = 100;

    /// <summary>
    /// The attack message routine 0x12AF4 (read s19), one call per hit or for the miss: START 0x16EC(attacker, the
    /// attacks word (backstab and slain-helpless words by manner), row 10); the defender's name at (23, 12) in the
    /// colour it had before the damage; the result wrapped into (23, 13)–(38, 16) (START 0x77F8): "(from behind) " for
    /// manner 1, then the cruel-blow words (manner 3), or the hitting words, the number and the point / points and
    /// damage words, or the miss words. Then the pause (damage with a spell being cast: the pause, then the lost-spell
    /// message at row 12 with its pause). A defender out of play: START 0x16EC(defender, the down words) at the
    /// cursor row + 1, then two rows on the dying words at column 23 (status 5) or START 0x16EC(defender, the killed
    /// words) (status 6–8), then the pause (CreatureDowned 0x3154B's or its own); last the message area is cleared.
    /// </summary>
    internal void AttackMessage(AttackMessage m)
    {
        var t = Text;
        View.Page = null;
        View.Mode = CombatMode.Watch;
        string word = m.Manner switch
        {
            2 => t[CombatMsg.Backstabs],
            3 => t[CombatMsg.SlaysHelpless],
            _ => t[CombatMsg.Attacks],
        };
        PrintCreatureMessage(m.Attacker, word, CombatView.MessageTop, false);
        var p = View.Panel;
        byte defenderColour = !m.DefenderWasInPlay ? (byte)12 : m.Defender[FightRules.Hostile] == 1 ? (byte)14 : (byte)11;
        p.Put(12, CombatView.PanelLeft, Name(m.Defender), defenderColour);
        string text = m.Manner == 1 ? t[CombatMsg.FromBehind] : "";
        if (m.Hit)
        {
            if (m.Manner == 3)
                text = t[CombatMsg.CruelBlow];
            else
                text += t[CombatMsg.HittingFor] + m.Damage.ToString(CultureInfo.InvariantCulture) +
                    (m.Damage == 1 ? t[CombatMsg.Point] : t[CombatMsg.Points]) + t[CombatMsg.OfDamage];
        }
        else
            text += t[CombatMsg.AndMisses];
        p.PrintIn(CombatView.PanelLeft, 13, CombatView.PanelRight, 16, text, true, 10);
        int row = p.Row + 1;
        Pause(MessageMs);
        if (m.SpellLost)
            PrintCreatureMessage(m.Defender, t[CombatMsg.LostSpell], 12, true);
        if (m.Defender[FightRules.InPlay] == 0)
        {
            PrintCreatureMessage(m.Defender, t[CombatMsg.GoesDown], row, false);
            row += 2;
            byte status = m.Defender[FightRules.Status];
            if (status == 5)
                p.Put(row, CombatView.PanelLeft, t[CombatMsg.AndIsDying], 10);
            if (status is 6 or 7 or 8)
                PrintCreatureMessage(m.Defender, t[CombatMsg.IsKilled], row, false);
            Remember();
        }
    }

    /// <summary>
    /// The end of 0x12AF4 (0x12DE1–0x12E17, read s29), after Core's 0x2BEF4 and trigger 0x0D (whose handlers may print
    /// over the panel, e.g. handler 32's text through 0xECB3): a defender that went down and is still out of play gets
    /// CreatureDowned 0x3154B's picture and pause, one back in play PauseOnly; then START 0x17E3 clears rows 10–21 (a
    /// defender still up: only the clear).
    /// </summary>
    internal void AttackEnd(AttackMessage m, bool down)
    {
        if (down)
            DownedOrPause(m.Defender);
        ClearMessageWindow();
    }

    /// <summary>A creature still out of play: CreatureDowned's display (<see cref="Downed"/>); else PauseOnly.</summary>
    private void DownedOrPause(EclCharacter c)
    {
        if (c[FightRules.InPlay] == 0)
            Downed(c);
        else
            Pause(MessageMs);
    }

    /// <summary>
    /// CreatureDowned's display (0x3154B, read s19), in a fight: the downed picture (icon cell 24 = COMSPR 11, loaded at
    /// the fight start 0xEADC with COMSPR i into cell i + 13) on the creature's square, the pause, then the creature
    /// leaves the map (Core's <see cref="CombatMap.Downed"/>). First (0x315CD–0x315ED), when the creature is not wholly
    /// in view (0x30E54 with 1; false too once it has no icon on the map), ScrollView(its square, 3): a rebuilt view
    /// draws the attacker standing (<see cref="CombatView.Scroll"/>); otherwise nothing redraws the attacker, which keeps
    /// the pose MakeAttack drew until its end 0x142C5 (or the standing pose a missile's flight left, read s38).
    /// </summary>
    private void Downed(EclCharacter c)
    {
        var sq = Square(c) ?? (_lastSquare.TryGetValue(c, out var last) ? last : null);
        int size = Square(c) is not null ? IconSize(c) : _lastSize.GetValueOrDefault(c, 1);
        var sound = View.Fight?.State is { FrontEndPlaysDowned: true } st ? st.Sound : null;
        sound?.BeginResident(); // 0x31554: set auto-stop(0)
        if (sq is { } s && !WhollyInView(c))
            View.Scroll(s.X, s.Y, 3);
        // 0x315FB: 0x30C65(slot) draws the ground under the icon again before the picture, and START 0x6192 copies
        // both before the pause: a box on those cells goes, held cells there leave the hold (s71).
        var cells = sq is { } at ? FootprintAt(at, size) : [];
        if (View.Cursor is { } cur && cells.Contains(cur))
            View.Cursor = null;
        View.GroundRedrawn(cells);
        View.Copied();
        View.HitMarker = sq;
        View.HitMarkerSize = size;
        // Curse: the body entry and terrain 0x1F come after the frames (tpov_0121:0e6f); Core stored them already.
        View.HitMarkerGround = View.Fight is { Program: FightProgram.Cotab, Map: CombatMap bodies }
            && bodies.Bodies.LastOrDefault(b => b is not null && b.Creature == c) is { } body
            && CombatArena.InArena(body.X, body.Y) && bodies.Arena[body.X, body.Y] == ArenaBuilder.Body
                ? (body.X, body.Y, body.Terrain) : null;
        sound?.Cue(GoldBox.Core.Sound.SoundCue.Body); // 0x31744, the picture drawn (DOSBox-X s39: the tune starts with it)
        if (View.Fight is { Program: FightProgram.Cotab })
        {
            // Curse's removal tpov_0121:0e6f (read s121): nine frames k = 0..8, the picture DS:66B0 + 4 × (k mod 2)
            // on every footprint cell in view, copied (root:3548), Delay(10) each; the last is the first picture,
            // which stays through the hold root:57f9. DOSBox-X s121 (a Lizard Man destroyed by Turn Undead, 60 Hz
            // grabs): the skull on colour 4 and on colour 12 in turn, then 0.42 s on colour 4 at speed 4.
            for (int k = 0; k <= 8; k++)
            {
                View.HitMarkerAlt = k % 2 == 1;
                View.Copied();
                Pause(RemovalFrameMs, animation: true);
            }
            View.HitMarkerAlt = false;
        }
        // The Amiga's removal (hunk 22 +0x10FE, read s131) holds the picture with the pause hunk 25 +0xD7A,
        // Delay(speed × 5 ticks): FS-UAE s131 (goblin guards destroyed by turn undead, speed 4) 0.44–0.48 s from the
        // picture to the map without it, the drawing included; DOS's PauseOnly is 225 ms a step.
        Pause(AmigaView.On && View.Fight is not { Program: FightProgram.Cotab } ? AmigaTicksMs(AmigaPauseTicks) : MessageMs);
        View.HitMarker = null;
        View.HitMarkerGround = null;
        // 0x3177B–0x3179C: after the pause and the map removal, ScrollView(view centre, 3, none): no rebuild, but the
        // cell redraw 0x30A0F of the centre square draws the creature there standing, so an attacker on the view's
        // centre loses its pose with the downed picture (DOSBox-X s39: the vampire at the centre over Rhiannon; beside
        // or above the centre it kept the pose until the attack's end).
        View.Scroll(View.ViewX + 3, View.ViewY + 3, 3);
        sound?.EndResident(); // 0x317D6: set auto-stop(10)
    }

    /// <summary>0x30E54(creature, 1): it has an icon on the map and every footprint cell is in the view.</summary>
    private bool WhollyInView(EclCharacter c)
    {
        if (View.Fight?.Map is not CombatMap map || !map.OnMap(c))
            return false;
        var (x, y) = map.Position(c);
        for (int i = 0; i < 4; i++)
            if (map.Tables.IconCell(map.IconSize(c), i, out int dx, out int dy) && !View.InView(x + dx, y + dy))
                return false;
        return true;
    }

    /// <summary>The end of MakeAttack (0x142C5–0x1430E): the attacker is drawn again in its standing pose.</summary>
    private void AttackMade(EclCharacter attacker, EclCharacter defender, FightRules.AttackOutcome outcome, int hpBefore)
    {
        View.Attacking.Remove(attacker);
        View.HitMarker = null;
        // 0x142C5–0x1430E: when any cell is in view, 0x31232 with the erase flag (the ground under the icon, no copy)
        // then with frame 0 (the icon, copied) (s71).
        if (AnyCellInView(attacker))
        {
            if (Square(attacker) is { } sq && View.Cursor == sq)
                View.Cursor = null;
            View.GroundRedrawn(Footprint(attacker));
            View.Copied();
        }
    }

    // ---- Non-weapon damage and effects (0x2C22E, 0x2C540) -------------------------------------------------------------

    /// <summary>
    /// The effect engine's messages in a fight. Non-weapon damage (0x2C22E, read s19), before the damage is dealt: the
    /// text "takes n points of damage " (n = 1: its own string) plus the element by DS:6819 AND 0xF7 (1 fire, 2 cold, 4
    /// electricity, 0x10 acid) and the magic words when DS:6819 AND 8 = DS:6819 (also for 0), shown by 0x2B8B
    /// (<see cref="ShowHit"/>). A spell being cast lost: START 0x16EC at row 12 with the pause. Out of play (0x2C44A):
    /// the down words, ", and is dying" added for status 5, the killed words instead for 6–8, START 0x16EC at the cursor
    /// row + 1; its end (<see cref="EffectEvent.GoesDownDone"/>) brings the downed picture or the pause and the clear.
    /// An effect resisted (0x2C540): the unaffected words, START 0x16EC at row 10 with the pause. 0xECB3's callers and
    /// the messages before them: docs/re/spells-effects.md "Status changes".
    /// </summary>
    internal void EffectMessage(EclCharacter c, EffectEvent e)
    {
        if (View.Fight is not { } fight)
            return;
        var t = Text;
        if (e == EffectEvent.HandlerLine && fight.Spells is FightSpells { Effects: { EffectText: { } line } fx })
        {
            // Curse's handlers: tpov_00ed:1788(creature, text, row, pause), PoR's START 0x16EC
            HandlerMessage(c, Text.Effect(line) + (fx.EffectSuffix ?? ""), fx.EffectRow, fx.EffectPause);
            return;
        }
        if (fight.Spells is FightSpells { Effects.EffectText: { } key })
        {
            EffectTextMessage(c, key);
            return;
        }
        switch (e)
        {
            case EffectEvent.NonWeaponDamage:
            {
                byte n = fight.State.PendingDamage, mask = fight.State.DamageFlags;
                string s = n != 1
                    ? t[CombatMsg.Takes] + n.ToString(CultureInfo.InvariantCulture) + t[CombatMsg.PointsOfDamage]
                    : t[CombatMsg.TakesOnePoint];
                s += (mask & 0xF7) switch
                {
                    1 => t[CombatMsg.FromFire],
                    2 => t[CombatMsg.FromCold],
                    4 => t[CombatMsg.FromElectricity],
                    0x10 => t[CombatMsg.FromAcid],
                    _ => "",
                };
                if ((mask & 8) == mask)
                    s += t[CombatMsg.FromMagic];
                // START 0x2B8B copies its text into a string[40] (0x2B9B): longer damage lines are cut (DOSBox-X s29:
                // "takes 40 points of damage from electricity" ends after 40 characters).
                ShowHit(c, s.Length > 40 ? s[..40] : s);
                break;
            }
            case EffectEvent.CastingLost:
                View.Page = null;
                PrintCreatureMessage(c, t[CombatMsg.SpellLostSpell], 12, true);
                break;
            case EffectEvent.GoesDown:
            {
                string s = t[CombatMsg.SpellGoesDown];
                if (c[FightRules.Status] == 5)
                    s += t[CombatMsg.SpellAndIsDying];
                if (c[FightRules.Status] is 6 or 7 or 8)
                    s = t[CombatMsg.SpellIsKilled];
                Remember();
                PrintCreatureMessage(c, s, View.Panel.Row + 1, false);
                break;
            }
            case EffectEvent.DamageDone:
                ClearMessageWindow(); // 0x2C527: START 0x17E3
                break;
            case EffectEvent.GoesDownDone:
                // 0x2C4F3–0x2C527: after Core's 0x2BEF4, trigger 0x0D and map removal, the creature still out of play
                // goes through CreatureDowned (its picture and pause), else the pause alone; then START 0x17E3.
                DownedOrPause(c);
                ClearMessageWindow();
                break;
            case EffectEvent.PoisonDeath:
                StatusMessage(c, t[CombatMsg.StatusPoisonDeath]);
                break;
            case EffectEvent.Collapses:
                StatusMessage(c, StatusWords(fight, CombatMsg.StatusCollapses));
                break;
            case EffectEvent.RotsAway:
                StatusMessage(c, t[CombatMsg.StatusRotsAway]);
                break;
            case EffectEvent.PoisonKilled:
                StatusMessage(c, t[CombatMsg.StatusPoisonKilled]);
                break;
            case EffectEvent.DeadForever:
                StatusMessage(c, StatusWords(fight, CombatMsg.StatusDeadForever));
                break;
            case EffectEvent.DrainKilled:
                StatusMessage(c, t[CombatMsg.StatusDrainKilled]);
                break;
            case EffectEvent.FallsDead:
                StatusMessage(c, StatusWords(fight, CombatMsg.StatusFallsDead));
                break;
            case EffectEvent.StatusDone:
                // 0xED2E–0xED49: CreatureDowned when still out of play (its picture and pause), then PauseOnly whatever
                // happened, then START 0x17E3 (rows 10–21 cleared). PoD's tpov_00e2:0000 (read s191 from its bytes,
                // :002a–:00b7) has no CreatureDowned: the line (tpov_00ec:1b08, pause flag 0), the status, the map
                // removal, one delay root:047f:0d1a and the clear :1bef. DOSBox-X s190: an ogre's death line ~0.2 s.
                if (c[FightRules.InPlay] == 0 && !fight.Pod)
                    Downed(c);
                Pause(MessageMs);
                ClearMessageWindow();
                break;
            case EffectEvent.Poisoned:
                // 0x101D5–0x101F7: START 0x16EC from row 10 without the pause flag, then PauseOnly; nothing cleared.
                HandlerMessage(c, t[CombatMsg.Poisoned], CombatView.MessageTop, false);
                Pause(MessageMs);
                break;
            case EffectEvent.Rots:
                HandlerMessage(c, t[CombatMsg.Rots], CombatView.MessageTop, true); // 0x10004–0x1001F
                break;
            case EffectEvent.Drained:
            {
                // 0x10D84–0x10DEC: the drained words + (count > 1: Str(count) + the levels word; else the one-level words).
                int n = fight.Spells is FightSpells fs ? fs.Effects.DrainCount : 1;
                string s = t[CombatMsg.Drained] + (n > 1
                    ? n.ToString(CultureInfo.InvariantCulture) + t[CombatMsg.DrainedLevels]
                    : t[CombatMsg.DrainedOneLevel]);
                HandlerMessage(c, s, CombatView.MessageTop, true);
                break;
            }
            case EffectEvent.Unaffected:
                Say(c, t[CombatMsg.Unaffected]);
                break;
            case EffectEvent.Gazes:
                HandlerMessage(c, t[CombatMsg.HandlerGazes], CombatView.MessageTop, false);
                break;
            case EffectEvent.GazeReflected:
                HandlerMessage(c, t[CombatMsg.HandlerGazeReflected], 12, false);
                break;
            case EffectEvent.Stoned:
                StatusMessage(c, StatusWords(fight, CombatMsg.HandlerStoned));
                break;
            case EffectEvent.CharmGazes:
                HandlerMessage(c, t[CombatMsg.HandlerCharmGazes], CombatView.MessageTop, false);
                break;
            case EffectEvent.Breathes:
                HandlerMessage(c, t[CombatMsg.HandlerBreathes], CombatView.MessageTop, true);
                break;
            case EffectEvent.SpitsAcid:
                HandlerMessage(c, t[CombatMsg.HandlerSpitsAcid], CombatView.MessageTop, true);
                break;
            // s30 (docs/re/spells-effects.md "Status changes", "Handler messages").
            case EffectEvent.Revived:
                // 0x2C7A3–0x2C804: 0x319D2(creature, 3, 0), then START 0x16EC(row 10, pause 1); the text by 0x10E.
                StatusChangeScroll(c);
                Say(c, t[c[FightRules.Hostile] == 1 ? CombatMsg.StatusRevivedEnemy : CombatMsg.StatusRevived]);
                break;
            case EffectEvent.Healed:
                // Handlers 50 / 62 → START 0x2EEA: START 0x16EC(row 10, pause 1); in a fight (DS:49F3 = 5) no list.
                Say(c, HealedWords(c));
                break;
            case EffectEvent.EscapeView:
                StatusChangeScroll(c); // 0x11534
                break;
            case EffectEvent.Escapes:
                // 0x11534 and 0x2BE31: 0x319D2(creature, 3, 0) (twice), then START 0x16EC(row 10, pause 1); the icon
                // leaves the map after the message (Core).
                StatusChangeScroll(c);
                Say(c, t[CombatMsg.StatusEscapes]);
                break;
            case EffectEvent.Diseased:
                HandlerMessage(c, t[CombatMsg.HandlerDiseased], CombatView.MessageTop, true);
                break;
            case EffectEvent.Rakes:
                HandlerMessage(c, t[CombatMsg.HandlerRakes], CombatView.MessageTop, true);
                break;
            case EffectEvent.HeldFast:
                HandlerMessage(c, t[CombatMsg.HandlerHeldFast], CombatView.MessageTop, true);
                break;
            case EffectEvent.SucksBlood:
                HandlerMessage(c, t[CombatMsg.HandlerSucksBlood], CombatView.MessageTop, true);
                break;
            case EffectEvent.Stronger:
                ItemEffectTextWindow(c, t[CombatMsg.HandlerStronger]);
                break;
            // s60: the handlers' other own texts (START 0x16EC, row 10, pause 1).
            case EffectEvent.StartsTraining or EffectEvent.Hardier or EffectEvent.Silenced or EffectEvent.GainsItem
                or EffectEvent.LostImage or EffectEvent.Coughing or EffectEvent.Ages or EffectEvent.MissileDodged
                or EffectEvent.Weakens when CombatText.HandlerMessage(e) is { } own:
                HandlerMessage(c, t[own], CombatView.MessageTop, true);
                break;
            case EffectEvent.ParalysisFailed:
                // 0x10294: START 0x2B8B(target, effect frames, text); no START 0x2383 after it.
                ShowHit(c, t[CombatMsg.HandlerParalyzed], effect: true);
                break;
            case EffectEvent.PanelRedrawn:
                ShowPanel(c); // handler 30, 0xF761: START 0x1583 for the current creature
                break;
            case EffectEvent.AirClears:
                // 0xF9A4's message comes before the cells change, and nothing redraws the map until the next turn's
                // start draws the view (DOSBox-X s69: the cloud stayed on screen through this message and the round's
                // teammate-dying line, then the next turn showed the cells cleared, a body on one).
                // (The event does not say which of the caster's clouds goes: all their cells are held; the others stay
                // clouded anyway.)
                if (View.Fight?.Map is CombatMap cmap && View.Fight.Spells is FightSpells cloudSpells)
                    foreach (var gone in cloudSpells.Effects.Clouds.Where(k => ReferenceEquals(k.Caster, c)))
                        for (int i = 1; i <= 4; i++)
                            if (gone.Used[i] && CombatArena.InArena(gone.Cell(i).X, gone.Cell(i).Y))
                                (View.HeldGround ??= []).TryAdd(gone.Cell(i), cmap.Arena[gone.Cell(i).X, gone.Cell(i).Y]);
                PageSay(t[CombatMsg.HandlerAirClears]);
                break;
            case EffectEvent.NeedsGiantStrength:
                PageSay(t[CombatMsg.HandlerNeedsGiantStrength]);
                break;
        }
    }

    /// <summary>
    /// The flee 0x13465's message (read s30): away, 0x2BDF0's (0x319D2(creature, 3, 0), then START 0x16EC(creature, the
    /// got-away words, row 10, pause 1)) before the icon leaves the map; not away, the message routine START 0x1693 with
    /// the escape-blocked words (row 24, the pause).
    /// </summary>
    internal void FleeMessage(EclCharacter c, bool away)
    {
        if (!away)
        {
            PageSay(Text[CombatMsg.EscapeBlocked]);
            return;
        }
        StatusChangeScroll(c);
        Say(c, Text[CombatMsg.GotAway]);
    }

    /// <summary>
    /// One page of SotSB's ageing test at the fight's end (<see cref="SotsbAging.AfterFight"/>, <c>tpov_0089:0387</c>):
    /// the parts in order (a key's text, a creature's name) word-wrapped into the panel's columns 23–38, rows 14–21
    /// (<c>root:1ee9</c> / <c>root:58b9</c> with left 0x17, top 0x0E, right 0x26, bottom 0x15), white on the first two
    /// pages and yellow on the witnesses' (<see cref="SotsbAging.PageColour"/>, <see cref="SotsbAging.WitnessColour"/>),
    /// then <c>root:5e1d</c>: "press &lt;enter&gt;/&lt;return&gt; to continue" on row 24 in colour 13 and a key. The panel's
    /// other rows stay as they were; the last page stays in the box.
    /// </summary>
    private void SotsbAgingPage(IReadOnlyList<object> parts)
    {
        string text = string.Concat(parts.Select(p => p is EclCharacter c ? Name(c) : Text.Effect((string)p)));
        bool witnesses = parts.Any(p => p is SotsbAging.NoWitness or SotsbAging.Weeps or SotsbAging.Grief);
        View.Page = null;
        View.Mode = CombatMode.Watch;
        View.Panel.PrintIn(SotsbAging.BoxLeft, SotsbAging.BoxTop, SotsbAging.BoxRight, SotsbAging.BoxBottom, text, true,
            witnesses ? SotsbAging.WitnessColour : SotsbAging.PageColour);
        ask(new KeyRequest(Text.Effect(SotsbAging.Continue)) { Colour = SotsbAging.PromptColour });
    }

    /// <summary>
    /// Handler 131's message in a fight (0x11C8A–0x11CB6): DS:49F3 = 2 around START 0x16EC(creature, text, row 10, pause
    /// 1), so the text window covers rows 17–22 of the current screen during the pause.
    /// </summary>
    private void ItemEffectTextWindow(EclCharacter c, string text)
    {
        var window = new TextWindow { Typed = TypeDelay, WordTyped = WordDelay };
        View.ItemEffectText = window;
        try
        {
            window.Put(TextWindow.Top + 1, TextWindow.Left, Name(c), NameColour(c));
            window.PrintIn(TextWindow.Left, TextWindow.Top + 2, TextWindow.Right, TextWindow.Bottom, text, true,
                TextWindow.ScriptColour);
            Pause(MessageMs);
        }
        finally
        {
            View.ItemEffectText = null;
        }
    }

    /// <summary>
    /// 0xECB3's message (0xECB9–0xECDD, read s29): the caller's text by START 0x16EC from row 10 without the pause flag,
    /// before the dead / stone / gone test. When the status is then set, <see cref="EffectEvent.StatusDone"/> brings the
    /// pauses and the clear; a creature already dead, stone or gone keeps the text in the panel until the next one.
    /// Its square is remembered first: the map removal comes before CreatureDowned's picture.
    /// </summary>
    /// <summary>The status line's words: PoD's <c>tpov_00e2:0000</c> shows its caller's own text
    /// (<see cref="EffectHandlers.StatusText"/>), else the event's.</summary>
    private string StatusWords(Fight fight, CombatMsg id) =>
        fight.Spells is FightSpells { Effects.StatusText: { } key } ? Text.Effect(key) : Text[id];

    private void StatusMessage(EclCharacter c, string text)
    {
        Remember();
        HandlerMessage(c, text, CombatView.MessageTop, false);
    }

    /// <summary>
    /// A monster special's own message (class 0x0E handlers 83, 84, 88, 121, read s27; the handlers before 0xECB3, s29):
    /// START 0x16EC(creature, text, row, pause flag) as the handler calls it. The gazes (row 10) and the reflection (row
    /// 12) pass no pause: the text stays in the panel through the flight that follows until the next text overwrites
    /// it. The two breaths (row 10), the rot and the drain pass the pause: PauseOnly, then rows 10–21 cleared (START
    /// 0x2383).
    /// </summary>
    private void HandlerMessage(EclCharacter c, string text, int row, bool pause)
    {
        View.Page = null;
        View.Mode = CombatMode.Watch;
        PrintCreatureMessage(c, text, row, pause);
    }

    /// <summary>
    /// An effect added with a text (0x2C540 at 0x2C603–0x2C61C, read s25): START 0x2B8B(creature, effect frames, text)
    /// (<see cref="ShowHit"/>: the text from row 10, icon cell 22 = COMSPR 9 in DS:49E2 + 1 rounds of four frames, no
    /// pause), then START 0x2383 clears rows 10–21. <paramref name="key"/> names the text (Core <see cref="EffectTexts"/>).
    /// </summary>
    internal void EffectTextMessage(EclCharacter c, string key)
    {
        ShowHit(c, Text.Effect(key), effect: true);
        ClearMessageWindow();
    }

    /// <summary>
    /// PrintNameStringAnim (START 0x2B8B, read s19) for damage (<paramref name="effect"/> false) and for an effect's
    /// message (true): a creature not wholly in the view brings the view to it (ScrollView(its square, 3)); START 0x16EC
    /// from row 10 without pause; the picture of icon cell 23 (damage: COMSPR 10) or 22 (effect: COMSPR 9) is drawn on
    /// its square in the four frames 0x257E builds (stored, mirrored, the + 128 picture mirrored, the + 128 picture),
    /// Delay(70) each (START 0x2CCB), once for damage and DS:49E2 + 1 times for an effect; damage then gets the pause.
    /// Sound (START 0x2BB1–0x2C18, 0x2D07; docs/re/sound.md section 2.4): a resident bracket from before the scroll to the end
    /// of the frames, the cue 261A (damage, tune 2) or 261C (effect, tune 3) just before the text (DOSBox-X s41).
    /// </summary>
    private void ShowHit(EclCharacter c, string text, bool effect = false)
    {
        if (text.Length > 40) // 0x2B9B: the text is copied into a string[40] first (every caller; s64 under emulation)
            text = text[..40];
        View.Page = null;
        View.Mode = CombatMode.Watch;
        var sound = View.Fight?.State.Sound;
        sound?.BeginResident(); // START 0x2BB1: set auto-stop(0)
        var sq = Square(c);
        if (sq is { } s0 && !WhollyInView(c)) // START 0x2BD7: 0x30E54(creature, 1)
            View.Scroll(s0.X, s0.Y, 3);
        sound?.Cue(effect ? GoldBox.Core.Sound.SoundCue.Effect : GoldBox.Core.Sound.SoundCue.Damage); // 0x2C09 / 0x2C14
        PrintCreatureMessage(c, text, CombatView.MessageTop, false);
        int reps = effect ? View.Speed : 0;
        int sprite = effect ? EffectSprite : DamageSprite;
        // The Amiga's copy (hunk 13 +0x53F2, read s131) has no Delay between the frames: each is drawn and copied
        // (hunk 25 +0x896, which waits for the beam), so it stays one video frame; damage then waits the pause hunk 25
        // +0xD7A, Delay(speed × 5 ticks). FS-UAE s131 (turn undead's "is turned", speed 4): the 20 frames in 0.42 s.
        bool amiga = AmigaView.On && View.Fight is not { Program: FightProgram.Cotab };
        for (int i = 0; i <= reps; i++)
            for (int j = 0; j < 4; j++)
            {
                if (sq is { } s)
                    View.Flash = (s.X, s.Y, j >= 2 ? sprite + 128 : sprite, j is 1 or 2);
                View.Copied(); // START 0x2B8B: each frame is drawn into the view buffer and copied (START 0x6192)
                if (amiga) // paced: 20 ms frames on a 60 Hz screen would each take two of its frames
                    _hitFrames.Wait(TimeSpan.FromMilliseconds(AmigaHitFrameMs), t => Pause((int)Math.Ceiling(t.TotalMilliseconds), animation: true));
                else
                    Pause(HitFrameMs, animation: true);
            }
        View.Flash = null;
        sound?.EndResident(); // START 0x2D07: set auto-stop(10)
        if (!effect)
            Pause(amiga ? AmigaTicksMs(AmigaPauseTicks) : MessageMs);
    }

    /// <summary>One frame of the Amiga's hit picture: one PAL video frame (the copy's beam wait, no Delay).</summary>
    internal const int AmigaHitFrameMs = 20;

    private readonly PacedPause _hitFrames = new();

    /// <summary>One frame of the hit picture (Delay(70) at START 0x2CCB).</summary>
    private const int HitFrameMs = 70;
    /// <summary>One frame of Curse's removal pictures (Delay(10) at <c>tpov_0121:0edb</c>'s loop).</summary>
    private const int RemovalFrameMs = 10;
    /// <summary>COMSPR blocks of icon cells 23 (damage) and 22 (an effect) (0xEADC: COMSPR i into cell i + 13).</summary>
    private const int DamageSprite = 10, EffectSprite = 9;

    /// <summary>
    /// PauseOnly, START 0x709:0x0DBE: Delay(DS:49E2 × 225) ms (the game speed; speed 0 does not wait), the routine the
    /// attack messages (0x12CFB, 0x12E12), the item use and the message routine 0x1693 call.
    /// </summary>
    /// <summary>The Amiga's message pause (hunk 25 +0xD7A): Delay(speed × 5 ticks), a tick 20 ms.</summary>
    public const int AmigaPauseTicks = 5;

    private int AmigaTicksMs(int ticksPerSpeed) => 20 * ticksPerSpeed * View.Speed;

    /// <summary>
    /// The fight's message pause. Under the Amiga art (PoR) every one is the pause hunk 25 +0xD7A, Delay(speed × 5
    /// ticks) (read s132: the program's only other game-speed Delay is the print's speed × 2 ticks a word; its callers
    /// in a fight: the attack message hunk 4 +0x2636 (+0x281C, +0x284E / +0x2854 with a lost spell, +0x28F8 a defender
    /// back in play), the creature message +0x4970 with its flag (hunk 13 +0x4A7C: status, effect and spell lines), the
    /// row-24 message +0x4928 (Guarding), the effect message +0x5574, the removal hunk 22 +0x10FE, turn undead hunk 4
    /// +0x3252, the item screens hunk 10 +0x6096 / +0x64A0).
    /// </summary>
    private int MessageMs => AmigaView.On && View.Fight is not { Program: FightProgram.Cotab }
        ? AmigaTicksMs(AmigaPauseTicks)
        : MessageUnit(View.Fight?.Program ?? FightProgram.Por) * View.Speed;

    /// <summary>
    /// The milliseconds of the message pause per game-speed step: PoR's PauseOnly 225; Curse's only game-speed delay
    /// <c>root:57f9</c> = Delay(DS:4FC2 × 100) ms, which every timed line of its fight calls (read s121: the attack
    /// message <c>tpov_008d:0318</c>, the death <c>tpov_0121:0e6f</c>, the message line <c>tpov_00ed:1788</c> with its
    /// pause, the row-24 line <c>:172c</c>, the effect message <c>:218a</c> at speed 0, turn undead
    /// <c>tpov_008d:1228</c>, the fight start <c>tpov_005d:1c3b</c>; timed in DOSBox-X, <c>cotab-fight.md</c> "The holds").
    /// </summary>
    public static int MessageUnit(FightProgram program) => program == FightProgram.Cotab ? 100 : 225;

    private object? Ask(PlayerRequest request) => ask(request);

    /// <summary>A pause; <paramref name="animation"/>: a fixed delay the QoL animation speed scales
    /// (<see cref="DelayRequest.Animation"/>), not a game-speed one.</summary>
    private void Pause(int ms, bool animation = false)
    {
        if (Pauses)
            ask(new DelayRequest(TimeSpan.FromMilliseconds(ms)) { Animation = animation });
    }

    /// <summary>
    /// A display point where the program itself waits nothing (an AI step, a turn change): the screen is shown for one
    /// frame (<see cref="DelayRequest"/> of zero, which the combat screen answers after drawing it once).
    /// </summary>
    private void Frame() => Pause(0, animation: true);

    private int Choose(CombatMode mode, string? prompt, IReadOnlyList<string> items, int? cancel = null, int selected = 0,
        byte? promptColour = null, int? secondRow = null)
    {
        View.Mode = mode;
        View.MovePrompt = null; // the menu is written over row 24
        var r = ask(new ChoiceRequest(null, items, false, cancel)
        {
            MenuPrompt = prompt, Selected = selected, MenuPromptColour = promptColour, SecondRow = secondRow,
        });
        return r is int i ? i : cancel ?? 0;
    }

    /// <summary>Curse's miscast (<c>tpov_00c2:12e1</c> → <c>:648d</c>): the caster and the miscast word as the cast
    /// message shows them, the spell's label on row 23; nothing is cast.</summary>
    private void Miscast(EclCharacter caster, int spell)
    {
        View.StatusLine = null;
        Say(caster, Text.Effect(EffectTexts.CotabMiscasts));
        View.StatusLine = Text[CombatMsg.SpellLabel].Trim() + SpellLabel(spell);
    }

    /// <summary>The yes/no routine 0x2D9A0: the shared highlight goes to No first (0x2D9B9), so the menu opens on No
    /// (DOSBox-X s21: "Continue battle", 0xA1A5). PoD's <c>tpov_0108:2254</c>(text, 1) (the fight's questions
    /// <c>tpov_005f:0fdc</c> / <c>:11d4</c>, attack ally <c>tpov_00a1:2a57</c>) also opens on No, but Escape asks again
    /// rather than answering No (s186 lane S5's reading): no cancel answer there. <paramref name="lit"/>: the word the
    /// menu opens on (PoD's callers pass DS:5362 = 0 Yes or DS:5363 = 1 No).</summary>
    private bool YesNo(string prompt, byte? promptColour = null, int lit = 1)
    {
        var words = Text.Words(CombatMsg.YesNo);
        if (words.Count < 2)
            words = ["YES", "NO"];
        // PoD's prompts end in a space (DS:2A6E "continue battle? ", DS:2245, DS:21A1) and tpov_0108:2254 puts the words
        // after it: YES at column 17 under DOSBox-X (s190 lane F); the other games' prompts are trimmed as before
        return Choose(CombatMode.Question, PodYesNo ? prompt : prompt.TrimEnd(), words, PodYesNo ? null : 1, selected: lit,
            promptColour is byte pc ? AmigaView.YesNoPrompt(pc) : null) == 0;
    }

    /// <summary>
    /// The menu loop's redraw (0x9B21 after a command that did not end the turn, and the turn's start): 0x319D2(creature,
    /// 2, cursor on) and the panel.
    /// </summary>
    private void ShowCurrent(FightMenu menu)
    {
        View.Current = menu.Creature;
        Centered(menu.Creature, 2, true);
        ShowPanel(menu.Creature); // rows 23 and 24 keep what they showed while the weapon name types
        View.StatusLine = null;
        View.MovePrompt = null;
    }

    // ---- IFightMenuChooser -------------------------------------------------------------------------------------------

    /// <summary>PoD's turn menu line DS:2F8C (<c>tpov_005f:0de4</c>), its twelve words by code
    /// (<see cref="FightMenu.PodMove"/> … <see cref="FightMenu.PodEnd"/>); null outside PoD.</summary>
    public IReadOnlyList<string>? PodMenuWords { get; set; }

    /// <summary>PoD's fight: its yes / no questions (<c>tpov_0108:2254</c>) ask again on Escape.</summary>
    public bool PodYesNo { get; set; }

    /// <summary>PoD's speed menu DS:2F11 (<c>tpov_005f:15d0</c>): Faster, Slower, Exit; null outside PoD.</summary>
    public IReadOnlyList<string>? PodSpeedWords { get; set; }

    /// <summary>The words of PoD's line <paramref name="line"/> (DS:2F8C's form: words split at spaces, the '@' that
    /// starts the second row a split too) when there are <paramref name="count"/> of them; null otherwise.</summary>
    public static string[]? PodWords(string? line, int count) =>
        line?.Split([' ', '@'], StringSplitOptions.RemoveEmptyEntries) is { } w && w.Length == count ? w : null;

    /// <summary>The main menu's words, per entry (the program's strings 0x9E00–0x9E21; PoD's DS:2F8C,
    /// <see cref="PodMenuWords"/>).</summary>
    public string Word(FightCommand c)
    {
        if (PodMenuWords is { Count: 12 } pw && FightMenu.PodCode(c) is byte code)
            return pw[code];
        IReadOnlyList<string> W(CombatMsg m) => Text.Words(m);
        string Pick(CombatMsg m, int i, string ours) => W(m) is var w && w.Count > i ? w[i] : ours;
        return c switch
        {
            FightCommand.Move => Pick(CombatMsg.MenuMove, 0, "MOVE"),
            FightCommand.View => Pick(CombatMsg.MenuViewAim, 0, "VIEW"),
            FightCommand.Aim => Pick(CombatMsg.MenuViewAim, 1, "AIM"),
            FightCommand.Use => Pick(CombatMsg.MenuUse, 0, "USE"),
            FightCommand.Cast => Pick(CombatMsg.MenuCast, 0, "CAST"),
            FightCommand.Turn => Pick(CombatMsg.MenuTurn, 0, "TURN"),
            FightCommand.Quick => Pick(CombatMsg.MenuQuickDone, 0, "QUICK"),
            FightCommand.Done => Pick(CombatMsg.MenuQuickDone, 1, "DONE"),
            FightCommand.Fire => FireWord, // ours, option WEAPON SETS (no program string)
            _ => c.ToString().ToUpperInvariant(),
        };
    }

    /// <summary>
    /// Answers of the main menu's request beyond its entries: the keys the menu takes whether or not anything is shown
    /// (0x9FF3–0xA057): Alt-M, Alt-Q, Alt-X (space and Alt-R are not offered: space is the AI turn's key, Alt-R does nothing).
    /// </summary>
    public const int AnswerQuickMagic = -10, AnswerAllQuick = -11, AnswerAltX = -12;

    /// <summary>SotSB's turn menu only (<c>tpov_0089:0a05</c>): space, every party member back under the player.</summary>
    public const int AnswerPartyManual = -13;

    /// <summary>Curse's menu only (<c>tpov_0057:03ec</c>): a cursor key steps in direction d (0 N, clockwise), answered as
    /// <c>AnswerStepNorth − d</c> (<see cref="FightMenu.Step"/>).</summary>
    public const int AnswerStepNorth = -20;

    /// <summary>The fight menu's word for the WEAPON SETS option's FIRE (ours; hotkey F, pad X).</summary>
    public const string FireWord = "FIRE";

    /// <summary>
    /// The menu's words as shown on row 24: the program's words, except that when the line would pass the row's 40
    /// columns (only with option WEAPON SETS's FIRE: a fighter / cleric with spells, Turn and a bow gives MOVE VIEW AIM
    /// FIRE USE CAST TURN QUICK DONE, 43) every word is cut to its first three letters (MOV VIE AIM FIR USE CAS TUR QUI
    /// DON, 35), so every entry stays drawn (user, s86). The hotkeys are the first letters, so they are unchanged.
    /// </summary>
    public List<string> ShownWords(IReadOnlyList<FightCommand> entries)
    {
        var words = entries.Select(Word).ToList();
        if (words.Sum(w => w.Length + 1) - 1 <= 40)
            return words;
        return [.. words.Select(w => w.Length > 3 ? w[..3] : w)];
    }

    public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries)
    {
        View.Page = null;
        ShowCurrent(menu);
        _goal = null;
        // PoD's line DS:2F8C has an '@' after Quick (always offered): the menu routine tpov_0108:1009 draws the words
        // up to Quick on row 23 and the rest on row 24, whole (tpov_0108:025a).
        int? second = menu.Fight.Pod ? PodSecondRow(entries) : null;
        var words = second is null ? ShownWords(entries) : [.. entries.Select(Word)];
        int i = Choose(CombatMode.Menu, null, words, secondRow: second);
        switch (i)
        {
            case AnswerQuickMagic: return FightCommand.ToggleQuickMagic;
            case AnswerAllQuick: return FightCommand.AllQuick;
            case AnswerAltX: return FightCommand.GodsIntervene;
            case AnswerPartyManual: return FightCommand.PartyToManual;
            case <= AnswerStepNorth and > AnswerStepNorth - 8: return FightMenu.Step(AnswerStepNorth - i);
        }
        var cmd = entries[Math.Clamp(i, 0, entries.Count - 1)];
        // View (0x21AED) and Use (0x21F32) run as FightItemScreens, asking this chooser (CombatItemScreens.cs).
        _menu = menu;
        _fromView = false;
        _itemRow = 0;
        return cmd;
    }

    /// <summary>PoD's turn menu: the index of the first word on the second row (the one after Quick, where DS:2F8C's
    /// '@' stands; PoD <c>tpov_0108:0135</c>'s count at the '@'); null when Quick is not offered (one row).</summary>
    public static int? PodSecondRow(IReadOnlyList<FightCommand> entries)
    {
        int q = -1;
        for (int k = 0; k < entries.Count; k++)
            if (entries[k] == FightCommand.Quick)
                q = k;
        return q >= 0 && q + 1 < entries.Count ? q + 1 : null;
    }

    public DoneCommand ChooseDone(FightMenu menu, IReadOnlyList<DoneCommand> entries)
    {
        var t = Text;
        string W(DoneCommand d) => d switch
        {
            DoneCommand.Guard => t.Words(CombatMsg.DoneGuard).FirstOrDefault() ?? "GUARD",
            DoneCommand.Delay => t.Words(CombatMsg.DoneDelayQuit).ElementAtOrDefault(0) ?? "DELAY",
            DoneCommand.Quit => t.Words(CombatMsg.DoneDelayQuit).ElementAtOrDefault(1) ?? "QUIT",
            DoneCommand.Bandage => t.Words(CombatMsg.DoneBandage).FirstOrDefault() ?? "BANDAGE",
            DoneCommand.Speed => t.Words(CombatMsg.DoneSpeedExit).ElementAtOrDefault(0) ?? "SPEED",
            _ => t.Words(CombatMsg.DoneSpeedExit).ElementAtOrDefault(1) ?? "EXIT",
        };
        int exit = entries.Count - 1;
        int i = Choose(CombatMode.Done, null, [.. entries.Select(W)], exit);
        return entries[Math.Clamp(i, 0, exit)];
    }

    public SpeedCommand ChooseSpeed(FightMenu menu, byte speed, IReadOnlyList<SpeedCommand> entries)
    {
        View.Speed = speed;
        var t = Text;
        string W(SpeedCommand s) => PodSpeedWords is { Count: 3 } ps ? ps[s switch
        {
            SpeedCommand.Faster => FightMenu.PodFaster, SpeedCommand.Slower => FightMenu.PodSlower, _ => FightMenu.PodSpeedExit,
        }] : (s switch
        {
            SpeedCommand.Slower => t[CombatMsg.Slower],
            SpeedCommand.Faster => t[CombatMsg.Faster],
            _ => t[CombatMsg.SpeedExit],
        }).Trim();
        // DOSBox-X: the speed word (0xA8D6), the speed, ") : " in the prompt colour before the entries.
        string prompt = t[CombatMsg.GameSpeed] + speed.ToString(CultureInfo.InvariantCulture) + ") :";
        if (menu.Fight.Pod && t.HasEffect(PodEffectTexts.Key("ds:29f3"))) // PoD tpov_005f:15d0: DS:29F3 + CS:15CB + the speed + CS:15CD (s188 lane T)
            prompt = t.Effect(PodEffectTexts.Key("ds:29f3")) + t.Effect(PodEffectTexts.Key("tpov_005f:15cb"))
                + speed.ToString(CultureInfo.InvariantCulture) + t.Effect(PodEffectTexts.Key("tpov_005f:15cd"));
        int exit = entries.Count - 1;
        // PoD's speed menu tpov_005f:15d0 has no Escape: the menu routine answers it as the extended 0x1B, which is no
        // word (AL compared with 0, 1, 2 at :169c / :16aa), and the menu is read again.
        int i = Choose(CombatMode.Speed, prompt, [.. entries.Select(W)], menu.Fight.Pod ? null : exit);
        var cmd = entries[Math.Clamp(i, 0, exit)];
        View.Speed = (byte)(cmd switch { SpeedCommand.Slower => speed + 1, SpeedCommand.Faster => speed - 1, _ => speed });
        return cmd;
    }

    /// <summary>
    /// Move's key loop (0xA1E6): only row 24's prompt changes between keys. DOSBox-X s37 (Phineas walking east, seeded):
    /// no panel redraw or typing and no cursor box at each step; the menu's box stays under the creature until the first
    /// step redraws that cell (<see cref="Stepped"/>).
    /// </summary>
    public MoveInput ChooseMove(FightMenu menu, int movementLeft)
    {
        View.Current = menu.Creature;
        View.StatusLine = null;
        View.MovePrompt = null;
        View.Mode = CombatMode.Move;
        var r = ask(new CombatMoveRequest(movementLeft));
        // The prompt stays on row 24 until something else writes there (DOSBox-X s37: through the menu's panel typing
        // after the last step, until the menu draws over it).
        View.MovePrompt = Text[CombatMsg.MoveLeft] + movementLeft.ToString(CultureInfo.InvariantCulture);
        View.HitMarker = null;
        return r is MoveInput m ? m : MoveInput.Escape;
    }

    public AimKey ChooseAim(FightMenu menu, AimView aim)
    {
        // 0x27C38 shows the cast message before its target pick, for a spell begun earlier too (cast from the menu
        // 0x9B21 when its turn comes again, +0 cleared first: FightMenu.BegunSpell): announced at its first aim, the
        // later Announce skipped.
        // DOSBox-X s41: Brother Sean's Cure Light Wounds: the begins-casting words, the casts-a-spell words, then the aim.
        if (menu.BegunSpell is var begun and > 0
            && !(_announced is { } an && ReferenceEquals(an.Caster, menu.Creature) && an.Spell == begun))
        {
            SayCast(menu.Creature, begun);
            _announced = (menu.Creature, begun);
        }
        var c = aim.Candidate;
        // A creature a click picked: step through the candidates to it, then show it.
        if (_goal is { } goal)
        {
            if (ReferenceEquals(c, goal))
                _goal = null;
            else if (PodMenuWords is not null && _goalSteps > 0 && ReferenceEquals(c, _goalFrom))
            {
                // PoD: the aim's list leaves out the aimer's own side (tpov_00a1:3586): a click on a creature not in it
                // takes Manual and walks the cursor there (the keys a keyboard player would press)
                _goal = null;
                if (Square(goal) is { } gs)
                {
                    _cursorGoal = gs;
                    _cursorSteps = 0;
                    return AimKey.Manual;
                }
            }
            else if (++_goalSteps <= 256)
                return AimKey.Next;
            else
                _goal = null; // not a candidate (fails the target check): back to the aim menu (the click is the Client's own input)
        }
        // The aim is drawn on the combat screen: an item's aim from the Items page (a scroll, whose use prints no
        // message first) leaves that page.
        View.Page = null;
        View.Current = menu.Creature;
        // 0x154xx: 0x319D2(candidate, 3, cursor on), then the panel shows it (START 0x1583). SotSB (tpov_00c9:2c85)
        // after a cursor walk: the square the walk left, the panel only when a creature stands there.
        if (c is null)
        {
            if (aim.Square is { } sq0)
                View.Scroll(sq0.X, sq0.Y, 3, CombatTables.Center, 1);
        }
        else
            Centered(c, 3, true);
        // DOSBox-X s29: the new range is on row 23 before the panel (its weapon typing) comes. Only in attack mode
        // (0x152CD tests the mode): a spell's aim leaves row 23 alone, so the cast's spell label stays (DOSBox-X s30).
        View.Mode = CombatMode.Aim;
        if (aim.Attack)
            View.StatusLine = Text[CombatMsg.Range] + aim.Distance.ToString(CultureInfo.InvariantCulture);
        if (c is null)
        {
            View.Panel.Clear();
            View.Shown = null;
        }
        else
            ShowPanel(c);
        while (true)
        {
            var words = new List<string>(Text.Words(CombatMsg.AimNextPrevManual));
            if (words.Count < 3)
                words = ["NEXT", "PREV", "MANUAL"];
            var keys = new List<object> { AimKey.Next, AimKey.Prev, AimKey.Manual };
            if (aim.TargetOffered)
            {
                words.Add(Text[CombatMsg.Target].Trim());
                keys.Add(AimKey.Target);
            }
            var ce = Text.Words(CombatMsg.AimCenterExit);
            words.Add(ce.ElementAtOrDefault(0) ?? "CENTER");
            keys.Add("center");
            words.Add(ce.ElementAtOrDefault(1) ?? "EXIT");
            keys.Add(AimKey.Exit);
            View.Mode = CombatMode.Aim;
            // PoD: its prompt DS:2A1C ("aim: ") keeps its space before the words, and the aim's own writes of DS:AAE5
            // light a word (AimView.Lit, the first ask only)
            string aimPrompt = PodMenuWords is null ? Text[CombatMsg.AimPrompt].TrimEnd() : Text[CombatMsg.AimPrompt];
            var r = ask(new ChoiceRequest(null, words, false, words.Count - 1)
            {
                MenuPrompt = aimPrompt,
                Selected = aim.Lit is int lit ? Math.Clamp(lit, 0, words.Count - 1) : 0,
                SelectedAlways = aim.Lit is not null,
            });
            aim = aim with { Lit = null };
            object key = r switch
            {
                int i when i >= 0 && i < keys.Count => keys[i],
                AimPick pick => pick,
                AimKey k => k, // Curse: a cursor key at the Aim menu (CombatScreen, FightMenu.CotabAimKey)
                _ => AimKey.Exit,
            };
            switch (key)
            {
                case AimKey k:
                    return k;
                case "center":
                    // 0x15D53 / tpov_008d:3b25: the view centred on the candidate, the step byte cleared, then the
                    // loop again (the target check and the menu): Core's AimKey.Center
                    if ((c is null ? aim.Square : Square(c)) is { } sq)
                        View.Center(sq.X, sq.Y);
                    return AimKey.Center;
                case AimPick ap:
                    // A click on the creature shown targets it (when offered); on another creature, shows that one.
                    if (View.Fight?.Map?.At(ap.X, ap.Y) is { } picked)
                    {
                        if (c is null || !ReferenceEquals(picked, c))
                            return StepTo(picked, c);
                        if (aim.TargetOffered)
                            return AimKey.Target;
                    }
                    else if (PodMenuWords is not null)
                    {
                        // PoD: a click on a square with no creature walks the Manual cursor there
                        _cursorGoal = (ap.X, ap.Y);
                        _cursorSteps = 0;
                        return AimKey.Manual;
                    }
                    continue;
            }
        }
    }

    private AimKey StepTo(EclCharacter goal, EclCharacter? from)
    {
        _goal = goal;
        _goalSteps = 0;
        _goalFrom = from;
        return AimKey.Next;
    }

    /// <summary>
    /// Manual (0x155F5), one pass per cursor square (<see cref="FightMenu.Manual"/>): Core moves the cursor, finds the
    /// creature under it and whether Target is offered; the screen shows it (the panel: the creature under the cursor,
    /// row 23: "Range = n" in attack mode when the line got through) and answers with a key. Return / T, E / Escape
    /// end Manual whether or not Target is offered, as in the program. A click on another square (our input mapping
    /// for the mouse) walks the cursor there one square per pass, each pass answered here as the arrow key would be,
    /// so the program's per-square work (the target check) runs on the squares a keyboard player would cross (the mouse
    /// is the Client's own input; nothing in the program to match beyond the keys it stands for).
    /// </summary>
    public ManualInput ChooseManual(FightMenu menu, ManualView view)
    {
        View.Mode = CombatMode.Manual;
        View.Page = null;
        View.Current = menu.Creature;
        View.Panel.Clear();
        if (view.Creature is { } shown)
            View.ShowLines(shown);
        else
            View.Shown = null;
        // 0x1566C: ScrollView(cursor square, 3, its direction) with the cursor flag on and size 1; Core has already
        // moved the square, so the band test runs on it.
        View.Scroll(view.X, view.Y, 3, CombatTables.Center, 1);
        // 0x15722 / 0x15768: in attack mode "Range = n" when the line got through, else row 23 cleared; outside
        // attack mode row 23 is not written (a spell's label stays).
        if (view.Attack)
            View.StatusLine = view.LineReached
                ? Text[CombatMsg.Range] + view.Distance.ToString(CultureInfo.InvariantCulture)
                : null;
        if (_cursorGoal is { } g)
        {
            if (++_cursorSteps <= CombatArena.Width && StepToward((view.X, view.Y), g) is { } d)
                return new ManualInput(d);
            _cursorGoal = null;
        }
        while (true)
        {
            var r = ask(new CombatCursorRequest(view));
            switch (r)
            {
                case ManualInput key:
                    if (key == ManualInput.Target || key == ManualInput.Exit)
                        View.Mode = CombatMode.Aim;
                    return key;
                case CursorWalk w when StepToward((view.X, view.Y), (w.X, w.Y)) is { } d:
                    _cursorGoal = (w.X, w.Y);
                    _cursorSteps = 1;
                    return new ManualInput(d);
                case CursorWalk:
                    continue;
                default:
                    View.Mode = CombatMode.Aim;
                    return ManualInput.Exit;
            }
        }
    }

    /// <summary>The direction 0–7 (0 N, clockwise) of one square from <paramref name="from"/> toward <paramref name="to"/>; null when there.</summary>
    public static int? StepToward((int X, int Y) from, (int X, int Y) to)
    {
        int dx = Math.Sign(to.X - from.X), dy = Math.Sign(to.Y - from.Y);
        for (int d = 0; d < 8; d++)
            if (CombatTables.DirDx[d] == dx && CombatTables.DirDy[d] == dy)
                return d;
        return null;
    }

    public bool ConfirmFlee(FightMenu menu) => YesNo(Text[CombatMsg.Flee]);

    public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
    {
        View.ShowLines(ally);
        return YesNo(Text[CombatMsg.AttackAlly]);
    }

    public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable)
    {
        // 0x14C0F → 0x239D6 (kind 0, action 1 Cast; P, s30): the memorised list, every memorised spell with level
        // headings (a camp-only one is refused after the pick, FightMenu.Cast), in the list routine's window (rows 5–22)
        // with Next / Prev before Exit. An empty list returns at once (0x2D69C). The screen is the list's own
        // (SpellPageLayout: title, frames, the choose-spell prompt on row 24; D s33).
        // Curse: tpov_008d:276d → tpov_00af:347c(kind 0) → tpov_00c2:0a74(0), its own list (CotabCastRows).
        var (rows, ids, labels) = menu.Fight.Spells is FightSpells { Cotab: true } cotab
            ? CotabCastRows(menu.Creature, cotab)
            : MemorisedList(menu.Creature, menu.Fight);
        if (ids.All(s => s == 0))
            return null;
        View.Mode = CombatMode.Spell;
        string cast = Word(FightCommand.Cast), exit = Text.Words(CombatMsg.AimCenterExit).ElementAtOrDefault(1) ?? "EXIT";
        var req = new ListRequest([new ListLine(Name(menu.Creature), NameColour(menu.Creature))], rows, [cast, exit], 1,
            FirstRow: SpellLists.FirstRow)
        {
            RowActions = new HashSet<int> { 0 },
            Labels = labels,
            Paging = SpellPaging(2),
            // Curse in a fight: tpov_00af:347c draws root:1330 alone (no rule under the title)
            Spell = SpellLists.Layout(menu.Creature, Resources().Texts, Msg.InMemory, prompt: true) with
            {
                NoTitleRule = menu.Fight.Spells is FightSpells { Cotab: true },
            },
            Grey = true, // the menu's Cast keeps the combat palette (D s33), unlike View's Spells
        };
        var a = ask(req) as ListAnswer;
        View.Mode = CombatMode.Menu;
        if (a is null || a.Action != 0 || a.Row < 0 || a.Row >= ids.Count || ids[a.Row] == 0)
            return null;
        int spell = ids[a.Row];
        // A camp-only pick: 0x14C0F's message comes over the list page (row 24), then the map is redrawn (Notice).
        if (!menu.Fight.Spells.UsableInCombat(spell))
            View.KeptList = req;
        // 0x27C38 shows the cast message before its target pick; the Core menu aims first and casts after, so a spell
        // cast now is announced here (before the aim) and its Announce call is skipped. A begun spell is announced at
        // its first aim (ChooseAim; DOSBox-X s41).
        if (menu.Fight.Spells.UsableInCombat(spell) && menu.Fight.Spells.CastingTime(spell) == 0)
        {
            SayCast(menu.Creature, spell);
            _announced = (menu.Creature, spell);
        }
        return spell;
    }

    public void Notice(FightNotice notice, EclCharacter? who)
    {
        var t = Text;
        // Alt-M (0x9CD1 / 0x9CE7), Alt-X's refusal (0x9DC0) and Alt-X's own message (0x1638E) go through the message
        // routine START 0x1693: row 24 in green, the game-speed pause, row 24 cleared; the panel stays (DOSBox-X s24).
        if (notice == FightNotice.CampOnlySpell)
        {
            // 0x14C0F → START 0x2233 (0x1693): row 24 in green over the spell list, the pause, then (ai = 0) the redraw
            // START 0x3728, 0x319D2, START 0x1583 back to the map and the menu (DOSBox-X s49: Find Traps from the list).
            PageSay(t[CombatMsg.CampOnlySpell]);
            View.KeptList = null;
            return;
        }
        if (notice is FightNotice.MagicOn or FightNotice.MagicOff or FightNotice.DoesNotWork or FightNotice.GodsIntervene)
        {
            PageSay(notice switch
            {
                FightNotice.MagicOn => t[CombatMsg.MagicOn],
                FightNotice.MagicOff => t[CombatMsg.MagicOff],
                FightNotice.DoesNotWork => t[CombatMsg.DoesNotWork],
                _ => t[CombatMsg.GodsIntervene],
            });
            if (notice == FightNotice.GodsIntervene)
                View.Cursor = null; // 0x1638E redraws the map after its message: the cursor box goes (DOSBox-X s24)
            return;
        }
        if (notice is FightNotice.TurnsUndead or FightNotice.NothingHappens)
        {
            // Curse's turn undead tpov_008d:1228 (DOSBox-X s117, Shara against two Dracoliches): the cleric's line in
            // the panel from row 10 (tpov_00ed:1788 with no pause) with row 24 blank, the hold root:57f9, and the
            // panel is not cleared; with nothing affected tpov_00ed:172c puts its line on row 24 (column 0, colour
            // 10), holds and clears the row, the cleric's line still in the panel; the panel goes at the end
            // (tpov_00ed:186f). PoR's DOS routine 0x13965 does the same with its own copies of the four routines
            // (START 0x228C(0, 10), 0x2CED7, 0x7E4E, 0x2233, 0x2383; read s125, seen in DOSBox-X s127). The Amiga's
            // (hunk 4 +0x3252, read s127) is the same routine with the two calls after the cleric's line the other
            // way round: the pause (hunk 25 +0xD7A) with the menu still on row 24, then the row blanked (hunk 19
            // +0x58A8).
            bool amiga = AmigaView.On && View.Fight is not { Program: FightProgram.Cotab };
            if (notice == FightNotice.TurnsUndead)
            {
                View.Page = null;
                View.Mode = CombatMode.Watch;
                View.MovePrompt = null;
                PrintCreatureMessage(who, t[CombatMsg.TurnsUndead], CombatView.MessageTop, false);
                // The row is filled after the line has been typed (DOSBox-X s127, PoR: the menu with Turn lit
                // stays under the typing, then row 24 blank through the hold).
                if (!amiga)
                    View.Row24Written();
                // FS-UAE s130 (PoR Amiga, speed 4 and 1, 50 and 25 fps grabs): the line typed, then 0.80 s (0.24 s at
                // speed 1) before the row-24 line, which stays 0.40 s (0.12 s) and goes with the panel's line; the
                // menu on row 24 is gone from the first typed character. After the last glyph the Amiga's print
                // (hunk 25 +0x10EC) still waits twice speed × 2 ticks (the last word's wait and the NUL's, both made
                // by the panel's WordTyped), then the one Delay(speed × 5 ticks) (hunk 25 +0xD7A): 9 ticks a speed
                // step, the rest of the measured time the A500's drawing (s131).
                Pause(amiga ? AmigaTicksMs(AmigaPauseTicks) : MessageMs);
                if (amiga)
                    View.Row24Written();
            }
            else
            {
                PageSay(t[CombatMsg.NothingHappens], amiga ? AmigaTicksMs(AmigaPauseTicks) : null);
                ClearMessageWindow();
            }
            return;
        }
        if (who is not null && notice is FightNotice.Turned or FightNotice.Destroyed)
        {
            // Curse's tpov_008d:1228 for each creature affected (read and seen in DOSBox-X s121, cotab-fight.md "Turn
            // undead"): tpov_0121:1356(0, 3, creature) = the view scroll to its square (delta 3), DS:75FF = 1 and the
            // panel tpov_00ed:0a2d of the creature (the cleric's line goes with it). Turned: tpov_00ed:218a(text, 1,
            // creature) = the effect message (the line from row 10, the effect picture in speed + 1 rounds of four
            // 70 ms frames, no hold). Destroyed: the line tpov_00ed:1788(0, 10) with no pause, then the removal
            // tpov_0121:0e6f (the downed picture and the hold root:57f9). Then tpov_00ed:186f clears the lines.
            // PoR's 0x13965 makes the same calls (read in por13 s127: the scroll 0x3E0:1298(0, 3), the panel START
            // 0x1583, turned START 0x2B8B(text, 1), destroyed START 0x228C(0, 10) and the removal 0x3154B, the
            // window cleared START 0x2383; seen in DOSBox-X s127), and so does the Amiga's (hunk 22 +0x1582, hunk
            // 13 +0x3E4A, +0x53F2, +0x4970, hunk 22 +0x10FE, hunk 13 +0x4A8C). The removal is each program's own
            // (Downed: PoR's one picture for its pause, Curse's nine frames).
            Centered(who, 3, false);
            ShowPanel(who);
            if (notice == FightNotice.Turned && View.Fight is { Pod: true })
                HandlerMessage(who, t[CombatMsg.IsTurned], CombatView.MessageTop, true); // PoD tpov_00e2:149c's 1b08(c, CS:10AE, 10, 1)
            else if (notice == FightNotice.Turned)
                ShowHit(who, t[CombatMsg.IsTurned], effect: true);
            else
            {
                View.Page = null;
                View.Mode = CombatMode.Watch;
                PrintCreatureMessage(who, t[CombatMsg.IsDestroyed], CombatView.MessageTop, false);
                Downed(who);
            }
            ClearMessageWindow();
            return;
        }
        string text = notice switch
        {
            FightNotice.Blocked => t[CombatMsg.Blocked],
            FightNotice.NotWithThatWeapon => t[CombatMsg.NotWithThatWeapon],
            FightNotice.Bandaged => t[CombatMsg.IsBandaged],
            FightNotice.Sweeps => t[CombatMsg.Sweeps],
            FightNotice.TurnsUndead => t[CombatMsg.TurnsUndead],
            FightNotice.Turned => t[CombatMsg.IsTurned],
            FightNotice.Destroyed => t[CombatMsg.IsDestroyed],
            FightNotice.NothingHappens => t[CombatMsg.NothingHappens],
            FightNotice.CampOnlySpell => t[CombatMsg.CampOnlySpell],
            FightNotice.BeginsCasting => t[CombatMsg.BeginsCasting],
            FightNotice.AlreadyTargeted => t[CombatMsg.AlreadyTargeted],
            FightNotice.SotsbCannotTargetSelf => t[CombatMsg.SotsbCannotTargetSelf],
            _ => "",
        };
        if (text.Length == 0 && who is null)
            return;
        if (notice == FightNotice.AlreadyTargeted && PorDos)
        {
            // PoR DOS 0x148BE's 1–7 mode (read s173 in por13, 0x14B7F at 2aa0:2384): the player's aim (ai = 0) at a
            // creature already picked gets GAME.OVR 0x148A8 through START 0x2233 on row 24, not in the panel.
            PageSay(text.Trim());
            return;
        }
        Say(who, text);
    }

    /// <summary>
    /// The spell's aim picked nothing (0x27EF2): yes = the spell is lost. PoR DOS (read s173 in por13, 0x27C38 at
    /// 3e45:0eda): the yes/no menu 0x2D979 with the question GAME.OVR 0x27C1C in colour 14; on yes, and at once for an
    /// AI or Quick caster (0x10F ≠ 0, no question), the message 0x27C2A through START 0x2233 (row 24 in green, the
    /// game-speed pause, row 24 cleared), not in the panel: shown by <see cref="SpellEvent"/> on
    /// <see cref="EffectEvent.SpellAborted"/>, which both ways raise. Outside a fight the pick's failure shows nothing.
    /// </summary>
    public bool ConfirmAbortSpell(FightMenu menu)
    {
        // GAME.OVR 0x27F07: 14 (the Amiga's hunk 22 +0x2C56: pen 24); PoD tpov_00bb:1582: tpov_0108:2254(DS:14D1, DS:5362), Yes lit
        bool abort = YesNo(Text[CombatMsg.AbortSpell], 14, PodYesNo ? 0 : 1);
        if (abort && !PorDos)
            Say(null, Text[CombatMsg.SpellAborted]);
        return abort;
    }

    /// <summary>The fight runs PoR's DOS program (not Curse's or SotSB's routines, not the Amiga's).</summary>
    private bool PorDos => !AmigaView.On && View.Fight is not { Program: FightProgram.Cotab };

    public bool ContinueBattle()
    {
        ClearMessageWindow();
        return YesNo(Text[CombatMsg.ContinueBattle]);
    }

    /// <summary>
    /// An <see cref="IFightMoves"/> that tells the screen after each step (so the AI's and the player's steps are seen);
    /// the moves themselves are the wrapped ones'.
    /// </summary>
    public sealed class ShownMoves(IFightMoves inner, Action<EclCharacter> stepping) : IFightMoves, IFightMovesWrapper
    {
        public IFightMoves Inner { get; } = inner;

        /// <summary>The AI's move prompt before the step; the step itself is drawn by <see cref="Fight.StepDrawn"/>
        /// inside 0x12F0D (nothing is drawn when the step does not happen).</summary>
        public StepResult Step(Fight fight, EclCharacter c, int direction)
        {
            stepping(c);
            return Inner.Step(fight, c, direction);
        }

        public bool Flee(Fight fight, EclCharacter c) => Inner.Flee(fight, c);

        /// <summary>Curse's step (<c>tpov_008d:0748</c>: the destination's terrain cost, the move made even when the cost
        /// is above the movement left), forwarded. s130: without it the interface's default ran PoR's Step on Curse, which
        /// charges 2 / 3 whatever the terrain (the demo's Rustle went two squares further than in DOSBox-X).</summary>
        public void StepCotab(Fight fight, EclCharacter c, int direction)
        {
            stepping(c);
            Inner.StepCotab(fight, c, direction);
        }
    }
}
