using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Game-side host for the encounter opcodes, read from the program (docs/re/ecl-format.md "Encounters"):
/// SETUPMON (0C), APPROACH (0D), LOADMON (0B), CLRMON (1C), ENCMENU (29), COMBAT (24) entry, PARLEY (2C),
/// TREASURE (27), PICTURE (0E) and SPRITEOFF (31). It wraps another host (<see cref="Inner"/>), which still answers
/// everything else (text, other menus, files, random numbers). Player-facing parts go to <see cref="IEncounterUi"/>,
/// the fight, shops and temples to <see cref="ICombatRunner"/>. Headless: no graphics, no game text.
/// </summary>
public sealed partial class EncounterHost : IEclHost
{
    /// <summary>
    /// VM cells the encounter opcodes use (Lee 12.4.2 names; uses P), at PoR's addresses. Another dialect has them at
    /// the same place in its character-view area (<see cref="ReadCell"/>): Curse +0x1100 ($7EC0, $7EC1, $7ECA, $7EE1,
    /// $7EE2, $7F6C; SETUPMON <c>tpov_003c:03c9</c>, APPROACH <c>:0835</c>, COMBAT <c>:17e4</c> read area offsets
    /// 0x580, 0x582, 0x594, 0x5C2, 0x5C4, 0x6D8), and the outdoors flag is the profile's view flag ($4BE6).
    /// </summary>
    public const ushort RequestedDistance = 0x6DC0, Distance = 0x6DC1, SearchMode = 0x6DCA, HeadPicture = 0x6DE1,
        TempleFlag = 0x6DE2, ShopFlag = 0x6E6C, OutdoorsFlag = 0x49E6;

    /// <summary>SotSB's vault flag $4CFC (its own cell, stored raw in its $4B00 region; COMBAT clears it).</summary>
    public const int SotsbVaultCell = 0x4CFC;

    /// <summary>Death Knights' vault flag $4D00 (COMBAT <c>tpov_002f:16ec</c> clears it).</summary>
    public const ushort DkkVaultCell = 0x4D00;

    /// <summary>
    /// The close-up's head picture cell (255: a whole picture, else the head over BODY) of <paramref name="m"/>'s
    /// dialect: PoR $6DE1; Curse $7EE1, read straight from the area (PICTURE <c>tpov_003c:0873</c> reads area offset
    /// 0x5C2; the script init stores 255 there, OVR 0x82C0).
    /// </summary>
    /// <remarks>Death Knights has no head composites (PICTURE <c>tpov_002f:096c</c> never reads the cell): always 255.</remarks>
    public static ushort ReadHeadPicture(EclMemory m) =>
        m.Profile.Handlers == GoldBox.Core.Ecl.Profiles.EclHandlerSet.Dkk ? (ushort)255 : ReadCell(m, HeadPicture);

    /// <summary>
    /// The encounter cell <paramref name="porCell"/> (a PoR $6Bxx–$6Exx address) of <paramref name="m"/>'s dialect. PoR:
    /// the VM reader, as before. Curse: the same offset in its character-view area ($7C00 + the PoR offset), read
    /// straight from the area as the program's handlers do (no reader cases).
    /// </summary>
    public static ushort ReadCell(EclMemory m, ushort porCell) =>
        ViewShift(m) == 0 ? m.Read(porCell) : m.Cells6B00[porCell - 0x6B00];

    /// <summary>The store of <see cref="ReadCell"/>: PoR through the VM writer; Curse straight into the area.</summary>
    public static void WriteCell(EclMemory m, ushort porCell, ushort value)
    {
        if (ViewShift(m) == 0)
            m.Write(porCell, value);
        else if (m.ByteCells)
            m.StoreRaw((ushort)(porCell + ViewShift(m)), value); // one byte; a larger value is reported (EclMemory.Dkk.cs)
        else
            m.Cells6B00[porCell - 0x6B00] = value;
    }

    private static int ViewShift(EclMemory m) => m.Profile.Cells.CharacterView - 0x6B00;

    private ushort Get(ushort porCell) => ReadCell(Memory, porCell);
    private void Set(ushort porCell, ushort value) => WriteCell(Memory, porCell, value);

    public EncounterHost(EclMemory memory, IEclHost inner, IEncounterUi ui, ICombatRunner combat, IEncounterData? data = null)
    {
        Memory = memory;
        Inner = inner;
        Ui = ui;
        CombatRunner = combat;
        Data = data;
        if (IsGtsf)
            Difficulty = () => (DifficultyLevel)Memory.Cells4900[GtsfDifficultyCell - 0x4B00]; // LOADMON reads the cell itself
        memory.ScriptInitialised += () => State.IconSlot = EncounterState.FirstMonsterIconSlot;
    }

    public EclMemory Memory { get; }
    public IEclHost Inner { get; }
    public IEncounterUi Ui { get; }
    public ICombatRunner CombatRunner { get; }
    public IEncounterData? Data { get; set; }
    public EncounterState State { get; } = new();

    /// <summary>Where the program's sound calls go (Curse's overlay-load brackets in COMBAT).</summary>
    public Sound.ISoundSink Sound { get; set; } = GoldBox.Core.Sound.NoSound.Instance;

    /// <summary>
    /// Curse's bracket "if DS:5C06: command 255; unit head; if not DS:5C06: install CS:00D4" around each unit read in
    /// COMBAT (<c>tpov_003c:17e4</c>): what still sounds is cut (docs/re/sound.md section 6.2). PoR's COMBAT has none. SotSB's
    /// COMBAT (<c>tpov_0050:1a60</c>, sound.md section 9.3) has the same brackets around its units (DS:741C, install CS:00CB),
    /// and CoK's (<c>tpov_003e:191c</c>, section 13.5; DS:577C, install root:7F5A).
    /// </summary>
    private void OverlayLoad()
    {
        if (CotabSound)
            Sound.OverlayLoad();
    }

    private bool CotabSound => (GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(Memory.Profile) || Memory.Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name) || IsCok;

    /// <summary>Walls of the current map, for the view distance. Null = no walls.</summary>
    public IWallMap? Map { get; set; }
    /// <summary>The current ECL block (DS:84DC), for the wall accessor's edge rule. Default: none (-1).</summary>
    public Func<int> CurrentBlock { get; set; } = () => -1;
    /// <summary>Whether an off-map square has no wall while block b runs (the wall accessor's edge rule); null: PoR's
    /// blocks 0 and 10. SotSB: its areas' rule, blocks 0 and 80 (<c>tpov_017e:0697</c> tests DS:A4C2).</summary>
    public Func<int, bool>? NoWrapOffMap { get; set; }

    /// <summary>Problems met (missing data files, …), for tools and tests.</summary>
    public List<string> Diagnostics { get; } = [];

    // PoR $49E6, Curse $4BE6; Gateway's encounter code (tpov_0053:04e7, :05c2; tpov_0040:21c0) tests it as Curse's
    private bool Outdoors => Memory.Read(Memory.Profile.Cells.ViewFlag) == 0;

    /// <summary>
    /// The view routine 0x7955 for the party's square and facing. Outdoors it also stores $6DC1 = 2 itself, as the
    /// program does.
    /// </summary>
    public int ViewDistance()
    {
        var p = Memory.Position;
        if (Outdoors)
        {
            Set(Distance, 2);
            return 2;
        }
        return EncounterRules.ViewDistance(Map, false, p.X, p.Y, p.Facing, CurrentBlock(), NoWrapOffMap);
    }

    /// <summary>
    /// Shared start of SETUPMON and ENCMENU (0x10FA / 0x2C72): sprite, $6DC0 = requested distance (16 bits),
    /// picture, $6DC1 = min(requested, view), then draw.
    /// </summary>
    private void StartEncounter(ushort sprite, ushort distance, ushort picture)
    {
        State.Sprite = (byte)sprite;
        Set(RequestedDistance, distance);
        State.Picture = (byte)picture;
        int view = ViewDistance();
        Set(Distance, (ushort)Math.Min(distance, view));
        Draw();
    }

    /// <summary>
    /// The encounter draw 0x7A21 (docs/re/ecl-format.md "Encounters", the draw), with its state bytes DS:84C8 (sprite
    /// up) and DS:84C9 (close-up up), <see cref="EclMemory.EncounterSpriteUp"/> / <see cref="EclMemory.CloseUpUp"/>:
    /// <list type="number">
    /// <item>No close-up up: with the sprite up the view is redrawn under it first (0x7A3A → 0x2DCF4; on the overland
    /// the marker too, DS:6DDC + 1); without it the area map is turned off with a redraw (0x7A5B–0x7A67), the sprite's
    /// frames are loaded (DS:84C8 and DS:84E3 := 1), and the sprite is drawn at distance + 1 in the 3D view, at slot 2
    /// elsewhere (0x7A98–0x7AB7). While DS:84C8 stays set the frames are not loaded again: the first sprite is drawn.</item>
    /// <item>A close-up up and $6DE1 = DS:84EA (the head it was drawn with; 255 = 255 for a PIC): nothing more (0x7ABC–
    /// 0x7AD6). So a second close-up in the same run, or one after PICTURE (which sets DS:84C9 but not 84EA), keeps the
    /// picture up; with DS:84C9 set no sprite is drawn either.</item>
    /// <item>The close-up at distance 0 in the 3D view (DS:49FA = 1), not inside ENCMENU (DS:84E9) with the monster
    /// pictures off (DS:49F6): DS:84EA := $6DE1, DS:84E0 := 1, the PIC or head + body (which clears DS:84E1), DS:84C9 := 1
    /// (0x7AFD–0x7B77).</item>
    /// </list>
    /// </summary>
    private void Draw()
    {
        var m = Memory;
        if (Explore.CotabPictures.Applies(m) || Explore.SotsbPictures.IsCok(m)) // CoK tpov_004e:0575 is Curse's
        {
            DrawCotab();
            return;
        }
        ushort distance = ReadCell(m, Distance);
        bool closeUpWasUp = m.CloseUpUp;
        if (!closeUpWasUp)
        {
            if (m.EncounterSpriteUp)
                Explore.Overland.Redrawn(m); // 0x7A3A: the view (and the overland marker) under the old sprite
            else
            {
                if (m.AreaMapShown)
                {
                    m.AreaMapShown = false; // 0x7A62
                    Explore.Overland.Redrawn(m); // 0x7A67
                }
                m.EncounterSpriteUp = true; // 0x7A8F
                m.EncounterSprite = State.Sprite; // 0x7A87: the frames DS:6ABE now hold
                State.SpriteShown = true; // DS:84E3 (0x7A93)
            }
        }
        ushort head = ReadHeadPicture(m);
        bool sameCloseUp = closeUpWasUp && head == m.CloseUpHead;
        bool closeUp = !sameCloseUp && distance == 0 && m.ViewMode == 1
                       && !(State.InEncounterMenu && !CampSettings.MonsterPictures(m));
        if (closeUp)
        {
            m.CloseUpHead = (byte)head; // 0x7B06
            m.PictureShown = true; // 0x7B09
            if (head != 255)
                m.PictureArmed = false; // the head + body loader 0x79E4 (0x79E7, again at 0x7B77)
            m.CloseUpUp = true; // 0x7B3E / 0x7B72
            Ui.ShowEncounter(State.Sprite, State.Picture, 0);
        }
        else if (!closeUpWasUp)
            Ui.ShowEncounterSprite(m.EncounterSprite, State.Picture, distance);
    }

    /// <summary>
    /// Curse's encounter draw <c>tpov_004c:0580</c>(state DS:8B62, distance, picture, sprite) (cotab-ecl.md section 5b), on
    /// DS:8B62 (<see cref="EclMemory.EncounterSpriteUp"/>), DS:8B63 (<see cref="EclMemory.CloseUpUp"/>), DS:8B86
    /// (<see cref="EclMemory.CloseUpHead"/>), DS:7228 (<see cref="EclMemory.AreaMapShown"/>):
    /// <list type="number">
    /// <item>No close-up up: with the sprite up DS:759A := 1 and the view redraw <c>tpov_010d:00ba</c> (outdoors the
    /// big picture, in 3D the view). Without it: the area map off with the same redraw when it was on; then <b>only in
    /// 3D</b> ($4BE6 ≠ 0) the sprite's <c>SPRIT</c> set loaded (DS:72A4 := sprite), DS:8B62 := 1, DS:8B7F := 1. Then
    /// the sprite drawn at distance + 1 only while DS:4FD3 = 4 (<c>tpov_0110:074d</c>): outdoors none is loaded or
    /// drawn, the big picture stays.</item>
    /// <item>The close-up when (no close-up up, or DS:8B86 ≠ $7EE1), distance 0, DS:4FD3 = 4 and (DS:8B85 = 0 or
    /// DS:4FD9 ≠ 0; PoR's DS:84E9 / 49F6 by shape): DS:8B86 := $7EE1, DS:8B7C := 1; with $7EE1 = 255 the <c>PIC</c>
    /// set (DS:72A4 := picture) and its first frame at (3, 3), else head + body (<c>tpov_004c:0543</c>, DS:8B7D := 0);
    /// DS:8B63 := 1. Unlike PoR's 0x7A21 a new head redraws the close-up even when one is up.</item>
    /// </list>
    /// </summary>
    private void DrawCotab()
    {
        var m = Memory;
        ushort distance = ReadCell(m, Distance);
        bool closeUpWasUp = m.CloseUpUp;
        bool threeD = !Outdoors; // $4BE6 ≠ 0 (area word 0x1CC)
        bool spriteDrawn = false;
        // Death Knights tpov_0041:0515: sprite 255 draws no sprite (and leaves the area map up), its close-up comes at any
        // distance, and picture 255 is no close-up at all (Champions tpov_004e:0575 has none of these tests).
        bool noSprite = IsDkk && State.Sprite == 255, noPicture = IsDkk && State.Picture == 255;
        if (!closeUpWasUp && !noSprite)
        {
            if (!m.EncounterSpriteUp)
            {
                if (m.AreaMapShown)
                {
                    m.AreaMapShown = false; // DS:7228 := 0
                    m.BigPictureRedraw = true; // DS:759A := 1
                    if (ViewRedrawUnderSprite(m))
                        Ui.RestoreView();
                }
                if (threeD)
                {
                    Explore.CotabPictures.PicLoaded(m, State.Sprite, Explore.CotabPictures.SpriteFile); // tpov_0110:0103(DS:7246, 1, sprite, "SPRIT")
                    m.EncounterSpriteUp = true; // DS:8B62
                    m.EncounterSprite = State.Sprite;
                    State.SpriteShown = true; // DS:8B7F
                }
            }
            else
            {
                m.BigPictureRedraw = true; // DS:759A := 1
                if (ViewRedrawUnderSprite(m))
                    Ui.RestoreView();
            }
            spriteDrawn = m.GameMode == 4; // tpov_0110:074d(DS:7246, distance + 1)
        }
        ushort head = ReadHeadPicture(m);
        // tpov_004c:0641: DS:8B85 (ENCMENU's flag) = 0 or DS:4FD9 ≠ 0. Nothing in v1.3 stores DS:4FD9 (s151: its bytes
        // occur once, in this read; no address constant near it reaches a block move, var parameter or file read; no
        // indexed store nearby; record-writes: no overlap). It is uninitialised data the System init does not clear,
        // and DOSBox-X reads 0 there inside ENCMENU (golden trace encmenu's states): no close-up comes during the menu
        // (cotab-ecl.md "The encounter draw"). PoR's monster-pictures cell $49FF is not Curse's (Curse's Pics flag
        // DS:4FD7 is read only by its menu and the save). CoK's twin is DS:4B50 (tpov_004e:0575, read s227): its address
        // occurs once in GAME.OVR, in this read, and never in START.EXE, so nothing found stores it either.
        bool closeUp = (!closeUpWasUp || m.CloseUpHead != (byte)head && !IsDkk) && (distance == 0 || noSprite) && !noPicture && m.GameMode == 4
                       && !State.InEncounterMenu;
        if (closeUp)
        {
            m.CloseUpHead = (byte)head; // DS:8B86
            m.PictureShown = true; // DS:8B7C
            if (head == 255)
                Explore.CotabPictures.PicLoaded(m, State.Picture); // tpov_0110:0103(DS:7246, 0, picture, "PIC"), frame 1 at (3, 3)
            else
                m.PictureArmed = false; // tpov_004c:0543, DS:8B7D := 0
            m.CloseUpUp = true; // DS:8B63
            Ui.ShowEncounter(State.Sprite, State.Picture, 0);
        }
        else if (spriteDrawn)
            Ui.ShowEncounterSprite(m.EncounterSprite, State.Picture, distance);
    }

    /// <summary>The encounter draw's view redraw: Curse <c>tpov_010d:00ba</c>, CoK <c>tpov_0102:00ba</c>.</summary>
    private bool ViewRedrawUnderSprite(EclMemory m) => Explore.SotsbPictures.IsCok(m)
        ? Explore.SotsbPictures.ViewRedraw(m, Vm?.LeaveArea ?? false, null)
        : Explore.CotabPictures.ViewRedraw(m, Outdoors, Vm?.LeaveArea ?? false, null);

    private void CloseIn()
    {
        Set(Distance, (ushort)(Get(Distance) - 1));
        Draw();
    }

    // ---- Encounter opcodes (program read) ----------------------------------------------------------------------

    public void SetupMonster(ushort monster, ushort distance, ushort picture) => StartEncounter(monster, distance, picture);

    public void Approach()
    {
        if (Get(Distance) > 0)
            CloseIn();
    }

    /// <summary>CLRMON: the shared clear; CoK (<c>tpov_003e:12fe</c>) also clears its undead count DS:8859
    /// (<see cref="CokEclMonsters.ClearMonsters"/>).</summary>
    public void ClearMonsters()
    {
        if (IsCok)
            CokMonsters.ClearMonsters();
        else
            State.Clear();
    }

    /// <summary>True when the scripts run CoK's handler set (<c>ecl-cok-1.2</c>): LOADMON, CLRMON and TREASURE take
    /// CoK's bodies (<see cref="CokMonsters"/>, <see cref="CokEclTreasure"/>).</summary>
    private bool IsCok => GoldBox.Core.Ecl.Profiles.EclProfiles.IsKrynn(Memory.Profile);

    /// <summary>Death Knights: rec 0xC6 after an award (<see cref="AfterCombat.CanTrain"/>), on the kit's tables.</summary>
    public Action<EclCharacter>? DkkCanTrain { get; set; }

    /// <summary>Death Knights' handler set (it implies <see cref="IsCok"/>): tested first where the programs differ.</summary>
    private bool IsDkk => Memory.Profile.Handlers == GoldBox.Core.Ecl.Profiles.EclHandlerSet.Dkk;

    private CokEclMonsters? _cokMonsters;

    /// <summary>CoK's LOADMON / CLRMON (<c>tpov_003e:0465</c> / <c>:12fe</c>) with the undead count DS:8859, on this
    /// host (made at first use; used only on CoK).</summary>
    public CokEclMonsters CokMonsters => _cokMonsters ??= new CokEclMonsters(this);

    /// <summary>
    /// The difficulty LEVEL (the 1992 shell's Alter > LEVEL, standard in every game, s193; never null since s207): read at
    /// each LOADMON. A level scales a hostile monster's HP before its copies are made
    /// (<see cref="DifficultyRules.ScaleMonster"/>); the default, VETERAN, scales by 1 and so gives PoR's and Curse's own
    /// fights (DifficultyTests.Veteran_is_PoR_without_a_level_for_every_monster, the Curse twin). A value outside the five levels (SotSB's word
    /// $4CF4 above 4, never written by its menu) scales nothing, as the program.
    /// </summary>
    public Func<DifficultyLevel> Difficulty { get; set; } = static () => DifficultyLevel.Veteran;

    /// <summary>
    /// LOADMON (PoR GAME.OVR 0x1196, <c>tpov_001f:0450</c>; Curse <c>tpov_003c:0465</c>, the same steps): below the cap of 63 the monster
    /// loader's record (PoR 0x1EEAA; Curse <see cref="MonsterLoader"/>, <c>tpov_004c:0442</c> → <c>tpov_00a1:329c</c>),
    /// count 0 read as 1, the combat icon <c>CPIC</c> picture into the next icon slot (Curse <c>tpov_012a:01d0</c>), then
    /// the record and count − 1 copies of it (items and effects copied, in reverse order) appended while the list stays below 63, each
    /// with the icon slot (PoR 0xBF, Curse 0x143); the slot advances once, DS:84E7 (Curse DS:8B83) = 1.
    /// </summary>
    public void LoadMonster(ushort monster, ushort count, ushort picture)
    {
        if (IsCok)
            CokMonsters.LoadMonster(monster, count, picture); // tpov_003e:0465: these steps, then DS:8859
        else
            LoadMonsterShared(monster, count, picture);
    }

    /// <summary>The steps of <see cref="LoadMonster"/> every game shares (CoK's <see cref="CokEclMonsters"/> adds its
    /// undead count around them). HP is stored here: the loader's record (+0x197 / +0x62 on CoK) and
    /// <see cref="DifficultyRules.ScaleMonster"/>'s scaled values, copied unchanged into each copy.</summary>
    public void LoadMonsterShared(ushort monster, ushort count, ushort picture)
    {
        if (State.MonsterCount >= EncounterState.MaxMonsters)
            return;
        EclCharacter first;
        if (Loader is { } load)
        {
            if (load(monster) is not { } loaded)
            {
                // The loader shows its message and halts the program (0000:561a, 0000:6700); nothing is appended here.
                Diagnostics.Add($"LOADMON: no monster {(byte)monster} for disk {Memory.Disk} (the game halts)");
                return;
            }
            first = loaded;
        }
        else
            first = LoadMonsterRecord((byte)monster);
        if (IsGtsf)
            GtsfHostileRecord(first); // tpov_0040:0469, before the scaling
        DifficultyRules.ScaleMonster(first, Difficulty(), DifficultyRecord.For(first));
        int n = (byte)count == 0 ? 1 : (byte)count;
        Ui.LoadCombatIcon((byte)picture, State.IconSlot);
        State.LoadedFrom[State.IconSlot] = (Memory.Disk, (byte)monster, (byte)picture);
        Append(first);
        for (int k = 2; k <= n && State.MonsterCount < EncounterState.MaxMonsters; k++)
        {
            // Each copy's lists are rebuilt by walking the first record's chains and pushing every node onto the copy's
            // head (PoR tpov_001f:0450, Curse tpov_003c:0465: the new node's next pointer = the old head), so a copy
            // holds its items and effects in reverse order; the first record keeps the loader's.
            var copy = new EclCharacter(first.Record, first.Record.Length, first.Layout);
            copy.CopyHpFrom(first);
            copy.Items.AddRange(Enumerable.Reverse(first.Items).Select(i => (byte[])i.Clone()));
            copy.Effects.AddRange(Enumerable.Reverse(first.Effects).Select(e => (byte[])e.Clone()));
            Append(copy);
        }
        State.IconSlot++;
        State.MonstersLoaded = true;
    }

    private void Append(EclCharacter c)
    {
        c[CreatureField.IconOrder] = (byte)State.IconSlot;
        State.Monsters.Add(c);
        Memory.Party?.Members.Add(c); // the program appends to the party list itself (DS:5D96)
        State.MonsterCount++;
    }

    /// <summary>The monster loader (0x1EEAA): the record, icon size by race, five 1d6 icon colours, items and effects.</summary>
    private EclCharacter LoadMonsterRecord(byte id)
    {
        var data = Data?.Monster(Memory.Disk, id);
        if (data is null)
            Diagnostics.Add($"LOADMON: no monster {id} for disk {Memory.Disk} (the game quits to DOS)");
        var c = new EclCharacter(data?.Record);
        byte race = c[CreatureField.Race];
        if (race is 1 or 3 or 5)
            c[CreatureField.IconSize] = 1;
        else if (race is 2 or 4 or 6 or 7)
            c[CreatureField.IconSize] = 2;
        for (int k = 1; k <= 3; k++)
            c[CreatureField.IconColours + (k - 1)] = EncounterRules.IconColour(Random(6) + 1); // 0xC0 + k
        c[CreatureField.IconColours + 3] = 0xC4;
        for (int k = 5; k <= 6; k++)
            c[CreatureField.IconColours + (k - 1)] = EncounterRules.IconColour(Random(6) + 1); // 0xC0 + k
        if (data is not null)
        {
            c.Effects.AddRange(data.Effects.Select(e => (byte[])e.Clone()));
            c.Items.AddRange(data.Items.Select(i => (byte[])i.Clone()));
        }
        return c;
    }

    public ushort? EncounterMenu(EclEncounterMenu menu)
    {
        State.InEncounterMenu = true;
        Memory.TypesText = true; // DS:4A00 = 1 (0x2C4F): its texts and messages type out
        try
        {
            var list = (IReadOnlyList<EclCharacter>?)Memory.Party?.Members ?? [];
            var (fastest, slowest) = EncounterRules.PartySpeed(list);
            StartEncounter(menu.Monster, menu.Distance, menu.Picture);
            byte move1 = (byte)menu.Move1, move2 = (byte)menu.Move2;
            while (true)
            {
                int d = Get(Distance);
                var kind = EncounterRules.MenuKind(d, Outdoors);
                // Curse tpov_003c:220c–:2240: the animate and clear flags also test $4BE6 and DS:72A4
                var look = GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(Memory.Profile)
                    ? EncounterRules.CotabMenuLook(Outdoors, Memory.LoadedPicture)
                    : Explore.SotsbPictures.IsCok(Memory)
                    ? EncounterRules.CokMenuLook(Outdoors, Memory.LoadedPicture) // tpov_003e:254e-:2553: PIC 9, not 80
                    : EncounterMenuLook.Por;
                int index = Ui.ChooseEncounterAction(kind, EncounterRules.PickText(menu.DistanceTexts, d), d, look);
                var choice = EncounterRules.Choice(index, kind);
                int reaction = (byte)menu.Reactions[(int)choice];
                var step = EncounterRules.Resolve(reaction, choice, d, fastest, slowest, move1, move2);
                if (step.Approach)
                    CloseIn();
                if (step.Message is { } m)
                    Ui.ShowEncounterMessage(m);
                if (step.Result is { } r)
                    return (ushort)r;
                if (!step.Repeat)
                    return null;
            }
        }
        finally
        {
            State.InEncounterMenu = false;
            Memory.TypesText = false; // 0x32E0, the one way out (after row 24 is cleared, 0x32DB)
        }
    }

    public ushort Parley(ushort haughty, ushort sly, ushort nice, ushort meek, ushort abusive)
    {
        ushort[] v = [haughty, sly, nice, meek, abusive];
        int c = Ui.ChooseParleyAttitude();
        return (byte)v[Math.Clamp(c, 0, 4)];
    }

    /// <summary>
    /// COMBAT (GAME.OVR 0x24E1, read whole s47). No monsters loaded (DS:84E7) and no duel (DS:84D4): $6E6C = 1 → 0 and
    /// the shop (0x7212), else $6DE2 = 1 → 0 and the temple (0x5280), else the after-combat step alone (0x6AA5: the loot
    /// of a TREASURE). Otherwise the view distance (0x7955) caps $6DC1, the fight (0x9881) and the after-combat step;
    /// then, when $49E6 is 0 (outdoors), the fight's freed art is loaded again (BACPAC through 0x31A8E, ICON blocks 9–11
    /// into slots 0–2, 0x2583–0x25E6; art only, not followed) and DS:84D4 is cleared. Every branch ends with DS:49F3 :=
    /// 4 (3D) or 3, $6DCA AND 1, DS:84C8–84C9 and DS:84E0 cleared and START 0x3379 (<see cref="InterfaceRedraw"/>).
    /// </summary>
    public void Combat()
    {
        // Curse tpov_003c:17e4 reads its units in overlay-load brackets (sound.md section 6.2): one before the shop, temple,
        // after-combat step or fight, one after it; in the fight branch the after-combat step itself runs inside the
        // second bracket (timer out: a cue there never ticks, the install's tune 0 replaces it) and the third follows it.
        if (Explore.SotsbPictures.Rules(Memory))
            Memory.BigPictureCovers = false; // SotSB's COMBAT tpov_0050:1a66, its first store: DS:67EC := 0 (CoK tpov_003e:191c: DS:4B4E := 0)
        OverlayLoad();
        bool keepsScreen = false;
        if (!State.MonstersLoaded && !State.Duel)
        {
            // SotSB tpov_0050:1a60: $4CFC (globals 0x3F8) = 1 → 0 and the vault tpov_0066:0060, before the shop's test
            if (Explore.SotsbPictures.Applies(Memory) && Memory.Cells4900[SotsbVaultCell - 0x4B00] == 1)
            {
                Memory.Cells4900[SotsbVaultCell - 0x4B00] = 0;
                CombatRunner.SotsbVault(State);
            }
            else if (IsDkk && Memory.ReadByteAt(DkkVaultCell) == 1) // tpov_002f:16ec: $4D00, before the shop's test
            {
                Memory.WriteByteAt(DkkVaultCell, 0);
                CombatRunner.DkkVault(State);
            }
            else if (IsGtsf && Memory.Cells4900[GtsfVaultCell - 0x4B00] == 1) // tpov_0040:1976: $4CFC, before the shop's test
            {
                Memory.Cells4900[GtsfVaultCell - 0x4B00] = 0;
                RunGtsfVault();
            }
            else if (Get(ShopFlag) == 1)
            {
                Set(ShopFlag, 0);
                RunShop();
                keepsScreen = VenueKeepsPicture(Memory);
            }
            else if (Get(TempleFlag) == 1)
            {
                Set(TempleFlag, 0);
                CombatRunner.Temple(State);
                keepsScreen = VenueKeepsPicture(Memory);
            }
            else
            {
                AfterCombatStep();
            }
            OverlayLoad();
        }
        else
        {
            int view = ViewDistance();
            if (IsGtsf)
                GtsfFightDistance(view);
            else if (view < Get(Distance))
                Set(Distance, (ushort)view);
            StartFight();
            if (FightBuilder?.Invoke(State) is { } fight)
            {
                if (IsCok)
                    fight.CokUndeadLoaded = CokMonsters.UndeadCount; // DS:8859, the AI's and menu's turning gate
                CombatRunner.Fight(State, fight);
            }
            else
                CombatRunner.Fight(State);
            // Curse: the fight's top level tpov_0057:0100 sets DS:4FE2 = 1 again after its clean-up (OVR :01b3); SotSB's
            // tpov_0089:011d the same (DS:67F8 = 1 at :0216), and CoK's tpov_0058:0172 (DS:4B59 = 1 at its end)
            if (IsCok || (GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(Memory.Profile) || Memory.Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name))
                Memory.TypesText = true;
            if (CotabSound)
                Sound.OverlayLoadBegin(); // tpov_003c:17e4: the bracket encloses tpov_0045:17a2
            AfterCombatStep();
            if (CotabSound)
                Sound.OverlayLoadEnd();
            OverlayLoad();
            // Curse tpov_003c:17e4: outdoors ($4BE6 = 0) the overland's big picture 121 is drawn after every fight
            // (tpov_0110:080c(0x79), no DS:72A4 test as in LOADFILES); PoR reloads its art there, not followed.
            // CoK's COMBAT tpov_003e:191c the same: outdoors the big-picture load tpov_0105:07ed(0x79) after the fight.
            if ((GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(Memory.Profile) || IsCok) && Outdoors && !IsGtsf) // Gateway's overland is no picture
            {
                Explore.CotabPictures.Load(Memory, Explore.SotsbPictures.OverlandId(Memory)); // load only: the redraw below draws it
                Inner.LoadOutdoorPicture();
            }
            State.Duel = false;
        }
        Set(SearchMode, (ushort)(Get(SearchMode) & 1));
        // No COMBAT clears the sprite flag: PoR's 0x25F7-0x2635 (DS:84E3), Curse's tpov_003c:17e4 (DS:8B7F), SotSB's
        // tpov_0050:1a60 (DS:A4C9), CoK's (DS:884D, cok_ecl_combat_call_oracle.py). The only stores of 0 in each
        // program (all bytes searched, s233) are PICTURE 255's, SPRITEOFF's and CALL's, and the start-up's; none in the area
        // loop or the redraw COMBAT ends with, so the next of those three still redraws the view.
        Memory.ClearEncounterDraw(); // 0x261F: DS:84C8–84C9
        Memory.PictureShown = false; // 0x2630
        Memory.InterfaceState = (byte)(Memory.ViewMode == 1 ? 4 : 3); // 0x25F7–0x2605
        if (Memory.Profile.AreaLoop.CombatEndGameModes is { } modes) // Curse tpov_003c:17e4: DS:4FD3 straight
            Memory.GameMode = Outdoors && !IsGtsf ? modes.ViewFlagClear : modes.ViewFlagSet;
        // 0x2635: START 0x3379 with DS:49F3 = 4 (3D) or 3 (0x25F7–0x2605), whatever ran (fight, loot, shop, temple):
        // every window drawn again blanked inside (0x32CA: the text box too, so a loot's exit question is gone before
        // the next screen), the view redrawn (0x2DCF4; on the overland the marker too) and the party list.
        if (keepsScreen)
            return;
        if (InterfaceRedraw is { } redraw)
            redraw();
        else
            Explore.Overland.Redrawn(Memory);
    }

    /// <summary>
    /// SotSB's and CoK's COMBAT (<c>tpov_0050:1a60</c>, <c>tpov_003e:191c</c>, the test at <c>:1c30</c>) leaves out its closing
    /// redraw after a shop or temple when the view flag ($4BE6) is 0: the script's PICTURE stays in the box, during the
    /// venue (<c>tpov_00e6:2c17</c> mode 1 draws the loaded set again) and after it.
    /// </summary>
    public static bool VenueKeepsPicture(EclMemory m) =>
        Explore.SotsbPictures.Rules(m) && m.Read(m.Profile.Cells.ViewFlag) == 0;

    /// <summary>
    /// The venue's own redraw draws the loaded PIC set in the box: with <see cref="VenueKeepsPicture"/>, and always in Death Knights,
    /// whose redraw <c>tpov_00cf:2db0</c> has no view test in modes 1 (shop, temple) and 7 (vault) (read s232; DOSBox-X: the
    /// bank's keeper in the 3D town); Curse's with PIC 80 loaded (<see cref="Explore.CotabPictures.VenueShowsPicture"/>);
    /// Gateway's with any set loaded (<c>tpov_00fe:2f74</c> modes 1 and 7: DS:857D = 0xFF shows the last head and body).
    /// </summary>
    public static bool VenueDrawsPicture(EclMemory m) =>
        Explore.SotsbPictures.IsDkk(m) || VenueKeepsPicture(m) || Explore.CotabPictures.VenueShowsPicture(m)
        || (Ecl.Profiles.EclProfiles.IsGtsf(m.Profile) && m.LoadedPicture != 0xFF);

    /// <summary>
    /// START 0x3379 for the interface state DS:49F3 (the area loop's <see cref="Explore.AreaLoop.DrawInterface"/>), which
    /// COMBAT's handler calls last (GAME.OVR 0x2635). Null: only the view redraw's marker step is followed
    /// (<see cref="Explore.Overland.Redrawn"/>).
    /// </summary>
    public Action? InterfaceRedraw { get; set; }

    /// <summary>
    /// Builds the fight after the fight start's VM-cell part (<see cref="FightKit.Create"/>: arena, placement, map,
    /// moves, spells, effects, AI and menu); the host then hands it to <see cref="ICombatRunner.Fight(EncounterState, Fight)"/>.
    /// Null, or a builder that returns null: <see cref="ICombatRunner.Fight(EncounterState)"/> runs the fight itself.
    /// </summary>
    public Func<EncounterState, Fight?>? FightBuilder { get; set; }

    /// <summary>VM cells the fight start writes (GAME.OVR 0xE48C–0xE4AD): $6E33 = 0, morale threshold $6DC6 ≤ 100.</summary>
    public const ushort AttackedAllies = 0x6E33, MoraleThreshold = 0x6DC6;

    /// <summary>
    /// The parts of the fight start (GAME.OVR 0xE402) that later rules read: $6E33 = 0, $6DC6 limited to 100, and per
    /// creature (0xD8B2) the combat-record flag +0x13 for list positions past $6E3E; a friendly creature past the
    /// party whose morale (0x84 AND 0x7F) is 0 or above 102 becomes an NPC with 0x84 = $6DC6 + 0x80. The rest
    /// (stat recalculation, facing, placement, the arena) is the fight's (FightKit, FightPlacement).
    /// </summary>
    private void StartFight() => StartFight(Memory, State);

    /// <summary><see cref="StartFight()"/> on a memory and an encounter state (s64: the fight start's test, which
    /// runs 0xE402 under emulation).</summary>
    internal static void StartFight(EclMemory Memory, EncounterState State)
    {
        WriteCell(Memory, AttackedAllies, 0); // Curse $7F33 (tpov_005d:1c3b, area offset 0x666)
        if (Explore.CotabPictures.Applies(Memory) || Explore.SotsbPictures.Rules(Memory))
        {
            // Curse tpov_005d:1c3b (tpov_0110:0556, DS:72AA := 0xFF), SotSB tpov_0097:1564 (tpov_0178:05ed, DS:8A58 := 0xFF),
            // CoK tpov_005e:1c58 (tpov_0105:0537, DS:6E06 := 0xFF): the PIC set is freed (name "", id 0xFF) and the big
            // picture's number is 0xFF, so both load again after the fight.
            Explore.CotabPictures.Freed(Memory);
            Explore.CotabPictures.FreeForFight(Memory);
        }
        // Curse: DS:4FE2 (its typing flag, PoR's DS:4A00) = 0, the start's first store (tpov_005d:1c41): the fight's
        // texts print whole, with no wait after each character (root:50ae, docs/re/cotab-fight.md)
        // SotSB: DS:67F8 = 0, the first store of tpov_0097:1564 (the same flag: root:5838 waits per character while set)
        bool laterGame = (GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(Memory.Profile) || Memory.Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name)
            // CoK: DS:4B59 = 0, the first store of tpov_005e:1c58 (read by the text printer root:563e); no clamp there
            // either (s219 lane B, docs/re/cok-combat.md)
            || GoldBox.Core.Ecl.Profiles.EclProfiles.IsKrynn(Memory.Profile);
        if (laterGame)
            Memory.TypesText = false;
        // Curse's fight start tpov_005d:1c3b has no such clamp ($7EC6 is read as it stands, tpov_005d:10e0); nor has
        // SotSB's tpov_0097:1564 (its records :09bf read $7EC6 the same way).
        if (!laterGame && ReadCell(Memory, MoraleThreshold) > 100)
            WriteCell(Memory, MoraleThreshold, 100);
        State.LastThrownItem = null; // DS:5D9A = nil (0xE476)
        State.NotParty.Clear();
        var list = Memory.Party?.Members ?? [];
        int partySize = ReadCell(Memory, AfterCombat.PartySize); // Curse $7F3E
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            if (i + 1 > partySize)
                State.NotParty.Add(c);
            int morale = c[CombatRules.Npc] & 0x7F;
            if (c[CombatRules.Hostile] == 0 && State.NotParty.Contains(c) && (morale == 0 || morale > 102))
                c[CombatRules.Npc] = (byte)(ReadCell(Memory, MoraleThreshold) + 0x80);
        }
    }

    /// <summary>NPCs the last NPC treasure share (GAME.OVR 0x6866) named as taking their share (empty: no message).</summary>
    public List<EclCharacter> NpcsTakingShare { get; private set; } = [];

    /// <summary>Called when the after-combat step leaves DS:49FF set (party destroyed): the VM's run loop stops.</summary>
    public Action? PartyDefeated { get; set; }

    /// <summary>
    /// The VM whose run loop reads DS:49FF (<see cref="EclVm.ExternalStop"/>). The after-combat check (GAME.OVR 0x5A47)
    /// writes DS:49FF on every fight: 1 when no party member is left standing, else 0 (always 0 in a duel); the run loop
    /// 0x3EB7 then stops before the next instruction while it is set. The area loop clears it when it ends (0x4245);
    /// that is the caller's part.
    /// </summary>
    public EclVm? Vm { get; set; }

    /// <summary>The after-combat step (GAME.OVR 0x6AA5): <see cref="AfterCombat"/>, then the loot or defeat screen.</summary>
    private void AfterCombatStep()
    {
        // CoK's tpov_0047:1968 is Curse's tpov_0045:17a2 in shape (docs/re/cok-combat.md section 8): its share
        // tpov_0047:0037 (AfterCombat.ShareCok), not PoR's (which reads a money field the CoK record does not have).
        if ((GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(Memory.Profile) || Memory.Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name)
            || IsCok)
        {
            AfterCombatStepCotab(); // SotSB's tpov_0072:17b8: Curse's in shape (docs/re/sotsb-town.md section 3)
            return;
        }
        var step = new AfterCombat(Memory, State, Random, Diagnostics);
        var outcome = step.Run();
        if (!outcome.PartyDefeated || State.Duel)
        {
            // 0x6866: the NPCs take their shares of the coins before the summary.
            NpcsTakingShare = FightRules.NpcTreasureShare(Memory.Party?.Members ?? [], State.Money);
            CombatRunner.Loot(State, outcome);
        }
        else
            CombatRunner.PartyDestroyed(State);
        step.Finish(outcome);
        if (Vm is not null)
            Vm.ExternalStop = outcome.PartyDefeated;
        if (outcome.PartyDefeated)
            PartyDefeated?.Invoke();
    }

    /// <summary>
    /// Curse's after-combat step <c>tpov_0045:17a2</c> (docs/re/cotab-after-combat.md): <see cref="AfterCombat"/> on
    /// Curse's cells; in the demo (DS:4FD5) only the removal. Then on the loot path (party not destroyed, or a duel) the
    /// NPC share <c>:150e</c>, the summary <c>:0abc</c> and the loot menu <c>:10c3</c>, else the defeat screen. DS:4FE0
    /// (the leave-area flag) is what the results left: set when the party was destroyed, so the area loop ends.
    /// </summary>
    private void AfterCombatStepCotab()
    {
        bool demo = Vm?.NewGameAlternate ?? false;
        var step = new AfterCombat(Memory, State, Random, Diagnostics)
        {
            Demo = demo,
            RemoveEffect = Vm is { } vm ? (c, id) => vm.Effects.RemoveEffect(c, id) : null,
            Recalculate = Explore.SotsbPictures.Applies(Memory) ? Vm?.SotsbStatRecalc
                : IsCok ? Vm?.CokStatRecalc : Vm?.CotabStatRecalc, // CoK: tpov_00e6:0d20 (CokRecalc)
            CanTrain = DkkCanTrain, // tpov_003b:02fa
            CokCanCarry = IsCok ? (c, item) => CokShop.CanCarry(c, item, Vm?.CokStatRecalc) : null, // tpov_00a8:32b0
        };
        var outcome = step.Run();
        if (demo)
            return;
        if (!outcome.PartyDefeated || State.Duel)
        {
            if (Explore.SotsbPictures.Applies(Memory))
                step.SotsbSweepAmmunition(); // tpov_0072:13e9 before the NPC share (sotsb_after_oracle.py)
            if (step.GtsfNoResults)
                State.TreasureItems.Clear(); // Gateway, $4CFA = 1: neither share, summary nor loot
            else
            {
                NpcsTakingShare = IsDkk ? [] : FightRules.NpcTreasureShare(Memory.Party?.Members ?? [], State.Money); // none in tpov_003b
                CombatRunner.Loot(State, IsDkk ? step.DkkSummary(outcome) : Explore.SotsbPictures.Applies(Memory) ? step.SotsbSummary(outcome)
                    : IsCok ? step.CokSummary(outcome) : IsGtsf ? step.GtsfSummary(outcome) : step.CotabSummary(outcome)); // CoK tpov_0047:0b23
            }
        }
        else
            CombatRunner.PartyDestroyed(State);
        step.Finish(outcome);
        if (Explore.SotsbPictures.Applies(Memory))
            Memory.Cells4900[0x4CF5 - 0x4B00] = 0; // SotSB's step clears $4CF5 at its end too (survey-sotsb.md section 11e): the summary's no-experience flag (AfterCombat.SotsbNoExperienceCell)
        if (Vm is not null)
            Vm.LeaveArea = outcome.PartyDefeated;
        if (outcome.PartyDefeated)
            PartyDefeated?.Invoke();
    }

    // ---- CALL ids the game program implements (handler GAME.OVR 0x3A15) -------------------------------------------

    /// <summary>CALL ids handled here; others go to the inner host.</summary>
    public const ushort CallStepForward = 0xC01E, CallMirrorDuel = 0x8000, CallSoloFight = 0x8001, CallRedraw = 0x2C90,
        CallWallAhead = 0xC018, CallRedrawCotab = 0x2E10, CallRedrawSotsb = 0x2DCB;

    /// <summary>Combat icon (<c>CPIC</c> block) the mirror duel loads for the copy (GAME.OVR 0x8FC3).</summary>
    public const byte MirrorIcon = 11;

    /// <summary>The text key of the mirror duel copy's name (a Pascal string in the program; PoR and Curse catalogues).</summary>
    public const string DuelCopyNameKey = "Duel.CopyName";

    public void Call(ushort routine)
    {
        switch (routine)
        {
            case CallStepForward:
                // The step draws nothing (Curse tpov_004c:1b01, PoR 0x8EAE): the window shows the old square until the
                // next redraw (DOSBox-X s127, Curse's script 33 walk $8113: CALL $C01E, DELAY, CALL $2E10, DELAY, and
                // the view changes at the $2E10 only; s130, PoR's por_test_saves.py step-call: the old square's view
                // under the HMENU after the call, the new one after the area loop's redraw; the Client drew the new
                // square at the step in both).
                Ui.ViewKept();
                StepForward();
                // Curse's tpov_004c:1b01 ends with DS:8B82 := 1 (read s122): the next CALL $2E10 redraws the view and
                // the position line (DOSBox-X: script 67's walk shows each square; "6,13", then "0,13").
                // CoK's tpov_004e:1bed ends the same way with DS:8850 := 1 (CokEclVmProgramTests.Step_forward_matches_the_program).
                if (Explore.CotabPictures.Applies(Memory) || IsCok)
                    Memory.ViewRedrawFlags |= ViewRedraw.Position;
                break;
            case CallWallAhead when Explore.SotsbPictures.Rules(Memory):
                // SotSB tpov_0050:33c6 (read s155): the wall ahead DS:89DA read again (tpov_017e:0697) when the word
                // $4BE6 ([DS:67C6] + 0x1CC) is 0, not PoR's view-mode test. CoK's CALL tpov_003e:329b the same
                // (DS:6D88 read again while [DS:4B28] + 0x1CC is 0; read s222).
                if (Memory.Read(0x4BE6) != 0)
                    break;
                if (Map is null)
                    Diagnostics.Add("CALL $C018: no map; wall ahead left as it is");
                else
                {
                    var p = Memory.Position;
                    p.WallAhead = (byte)EncounterRules.WallAt(Map, (sbyte)p.X, (sbyte)p.Y, p.Facing, CurrentBlock(), NoWrapOffMap);
                }
                break;
            case CallWallAhead when IsGtsf:
                Inner.Call(routine); // no such id in tpov_0040:3150 (its own is $C01A): nothing happens
                break;
            case CallWallAheadGtsf when IsGtsf:
                GtsfWallAhead();
                break;
            case CallWallAhead:
                // 0x3AFA: in the 3D view (DS:49FA = 1) the wall type ahead DS:6AB0 is read again (0x2ED72).
                if (Memory.ViewMode == 1 && Map is null)
                    Diagnostics.Add("CALL $C018: no map; wall ahead left as it is");
                else if (Memory.ViewMode == 1)
                {
                    var p = Memory.Position;
                    p.WallAhead = (byte)EncounterRules.WallAt(Map, (sbyte)p.X, (sbyte)p.Y, p.Facing, CurrentBlock(), NoWrapOffMap);
                }
                break;
            // CoK's CALL tpov_003e:329b (read s227) tests $2E10, $B203, $C01E, $C018 and $6803 only: no duel, no $2C90.
            case CallMirrorDuel or CallSoloFight or CallRedraw when Explore.SotsbPictures.IsCok(Memory):
            case CallMirrorDuel or CallSoloFight when Memory.Profile.Name == GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name:
                // SotSB's CALL (OVR 0x3FD1) has no $8000 / $8001 case: no duel. Its twin of PoR's duel flag, DS:A4BA, is
                // only ever cleared (tpov_00a1:057f start-up, :0936 new game, tpov_0050:1d07 the loot exit; s157).
                Inner.Call(routine);
                break;
            case CallMirrorDuel:
                SetUpDuel(true);
                break;
            case CallSoloFight:
                SetUpDuel(false);
                break;
            case CallRedrawCotab when Explore.CotabPictures.Applies(Memory):
                // Curse tpov_003c:2f3e: the event byte read again (tpov_0116:07a5). With DS:47FB set (a loaded game's
                // kept script, or a LOADFILES / LOADPIECES since the area loop started) and a redraw flag up (DS:8B7C
                // picture, 8B7F sprite, 8B81 / 8B82 / 8B84): DS:759A := 1, the view redraw tpov_010d:00ba (outdoors the
                // big picture, in 3D the view: a PIC at (3, 3) is gone), the position line tpov_00ed:2b66, the five
                // flags cleared (DS:8B7D and DS:8B62 / 8B63 are not touched) and the wall ahead DS:722C read again.
                // Save A's opening ends with it: the arm picture comes down (DOSBox-X s117).
                Memory.Position.EventByte = EventByteHere();
                if (Memory.FilesLoadedSinceSwitch
                    && (Memory.PictureShown || State.SpriteShown || Memory.ViewRedrawFlags != ViewRedraw.None))
                {
                    Memory.BigPictureRedraw = true;
                    if (Explore.CotabPictures.ViewRedraw(Memory, Outdoors, Vm?.LeaveArea ?? false, null))
                        Ui.RestoreView();
                    if (!(Vm?.LeaveArea ?? false)) // tpov_010d:00ba stores nothing with DS:4FE0 set
                        Explore.CotabBackdrop.LatchSky(Memory);
                    Ui.ViewRedrawn();
                    Memory.ViewRedrawFlags = ViewRedraw.None;
                    Memory.PictureShown = false;
                    State.SpriteShown = false;
                    if (Map is not null)
                    {
                        var p = Memory.Position;
                        p.WallAhead = (byte)EncounterRules.WallAt(Map, (sbyte)p.X, (sbyte)p.Y, p.Facing, CurrentBlock(), NoWrapOffMap);
                    }
                }
                Inner.Call(routine);
                break;
            case CallRedrawCotab when IsCok && !IsDkk:
            // CoK's CALL tpov_003e:329b, $2E10 (read s222, cok12): SotSB's $2DCB body on CoK's bytes. The event byte
            // DS:6D89 read again, always; with DS:884A / 884D / 884F / 8850 / 8852 any set (no DS:47FB test):
            // DS:8830-8831 zeroed, DS:713A := 1, the view redraw tpov_0102:00ba, the position line tpov_00e6:2d75,
            // the five flags cleared and the wall ahead DS:6D88 read again.
            case CallRedrawSotsb when IsDkk || Memory.Profile.Name == GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name: // Death Knights tpov_002f:1dd9: the same steps
                // SotSB tpov_0050:33c6 (read s155): the event byte DS:89DB ($C04F) read again (tpov_017e:079a), always;
                // with a redraw flag up (DS:A4C6 picture, A4C9 sprite, A4CB / A4CC / A4CE: Curse's five, without
                // Curse's DS:47FB test) the view tpov_0174:0034 and the position line tpov_0151:316a are drawn, the
                // flags cleared and the wall ahead DS:89DA ($C04E) read again (tpov_017e:0697). A SAVE to $C04B-$C04D
                // raises the position flag (DS:A4CC, tpov_007d:0ec7; EclMemory.Write), so a script that moved the party
                // sees both fresh after it (survey-sotsb.md section 3.3). The accessors :0697 / :079a are PoR's 0x2ED72 /
                // 0x2EE71 on the map (on the map: the same bytes); off the map they wrap unless DS:A4C2 is 0 or 0x50
                // (PoR: block 0 or 10); EventAt and EncounterRules.WallAt do both (read s173: off the map 0, else past 15 → 0,
                // below 0 → 15). Inside the test (read
                // s156): DS:A4AC / A4AD zeroed (root:73b4), DS:8DB6 := 1 and the view redraw tpov_0174:0034
                // (SotsbPictures.ViewRedraw: outdoors the big picture again, else the 3D view).
                Memory.Position.EventByte = EventByteHere();
                if (Memory.PictureShown || State.SpriteShown || Memory.ViewRedrawFlags != ViewRedraw.None)
                {
                    Memory.ClearEncounterDraw();
                    Memory.BigPictureRedraw = true;
                    if (Explore.SotsbPictures.ViewRedraw(Memory, Vm?.LeaveArea ?? false, null, () => AmigaBigPicture(Memory)))
                        Ui.RestoreView();
                    Ui.ViewRedrawn();
                    Memory.ViewRedrawFlags = ViewRedraw.None;
                    Memory.PictureShown = false;
                    State.SpriteShown = false;
                    if (Map is not null)
                    {
                        var p = Memory.Position;
                        p.WallAhead = (byte)EncounterRules.WallAt(Map, (sbyte)p.X, (sbyte)p.Y, p.Facing, CurrentBlock(), NoWrapOffMap);
                    }
                }
                Inner.Call(routine);
                break;
            case CallRedraw:
                // 0x3A44: the event byte is read again from the map. 0x3A54: with DS:4431 set (files loaded since the
                // last NEWECL) and a redraw flag up, the view is redrawn and the flags cleared; of the flags, the
                // picture (DS:84E0) and sprite (DS:84E3) ones take the picture off the view (DOSBox-X s21: the Tyr
                // temple's "then you must leave" moves the party back with $C04B/$C04C and CALL $2C90, and the 3D view
                // replaces the priest). The other flags (84E5 backdrop, 84E6 position, 84E8 sky) redraw what the view
                // shows anyway; every redraw also draws the position line (0x3A83 → START 0x34AB).
                Memory.Position.EventByte = EventByteHere();
                if (Memory.FilesLoadedSinceSwitch
                    && (Memory.PictureShown || State.SpriteShown || Memory.ViewRedrawFlags != ViewRedraw.None))
                {
                    if (Memory.PictureShown || State.SpriteShown)
                        Ui.RestoreView();
                    Memory.PictureShown = false; // 0x3A97 (DS:84E1 is not touched)
                    State.SpriteShown = false;
                    Memory.ViewRedrawFlags = ViewRedraw.None;
                    Explore.Overland.Redrawn(Memory); // 0x3A7E: on the overland the marker too (DS:6DDC + 1)
                    Ui.ViewRedrawn();
                }
                Inner.Call(routine);
                break;
            default:
                Inner.Call(routine);
                break;
        }
    }

    /// <summary>
    /// CALL $C01E (GAME.OVR 0x8EAE): one square forward in the facing direction, wrapping at the map edge (0 ↔ 15);
    /// a facing other than 0/2/4/6 does not move. Then the event byte ($C04F, plane 2 at the new square, accessor
    /// 0x2EE71) and the wall type ahead ($C04E, accessor 0x2ED72) are read again. Used by vector 0 of the town
    /// scripts when the step leaves the map ($6DD5 set), before NEWECL.
    /// </summary>
    private void StepForward()
    {
        var p = Memory.Position;
        int x = (sbyte)p.X, y = (sbyte)p.Y;
        switch (p.Facing)
        {
            case 0: y = y > 0 ? y - 1 : 15; break;
            case 2: x = x < 15 ? x + 1 : 0; break;
            case 4: y = y < 15 ? y + 1 : 0; break;
            case 6: x = x > 0 ? x - 1 : 15; break;
        }
        p.X = (byte)x;
        p.Y = (byte)y;
        p.EventByte = EventAt(x, y);
        p.WallAhead = (byte)EncounterRules.WallAt(Map, x, y, p.Facing, CurrentBlock(), NoWrapOffMap);
    }

    /// <summary>The event byte of the party's square on <see cref="Map"/> (accessor 0x2EE71), e.g. for <see cref="EclVm.ScriptSwitchEventByte"/>.</summary>
    public byte EventByteHere() => EventAt((sbyte)Memory.Position.X, (sbyte)Memory.Position.Y);

    /// <summary>
    /// The event accessor 0x2EE71 (SotSB <c>tpov_017e:079a</c>, read s173): plane 2 of the map, with the wall
    /// accessor's edge rules (<see cref="EncounterRules.WallAt"/>): a square off the map gives 0 in a block without
    /// wrapping (PoR 0 or 10, SotSB 0 or 0x50: <see cref="NoWrapOffMap"/>), else x or y past 15 reads 0 and below 0
    /// reads 15 (signed bytes). A null map or one without plane 2 (a test host) gives 0.
    /// </summary>
    private byte EventAt(int x, int y)
    {
        x = (sbyte)(byte)x;
        y = (sbyte)(byte)y;
        int block = CurrentBlock();
        if (!(x is >= 0 and <= 15 && y is >= 0 and <= 15) && (NoWrapOffMap?.Invoke(block) ?? block is 0 or 10))
            return 0;
        if (x > 15) x = 0;
        if (x < 0) x = 15;
        if (y > 15) y = 0;
        if (y < 0) y = 15;
        return Map is MapPlanes { Planes.Length: >= 768 } m ? m.Planes[512 + y * 16 + x] : (byte)0;
    }

    /// <summary>
    /// CALL $8000 / $8001 (GAME.OVR 0x8F42, docs/re/character-format.md "XP award"): DS:84D4 = 1 (the next COMBAT
    /// fights even without LOADMON), $6DE6 = 1 for $8000 / 0 for $8001, and every party member whose name differs from
    /// the current character's is taken out of the fight (0x10D = 0). With $8000 combat icon <c>CPIC</c> 11 is loaded
    /// into icon slot DS:6F83 and a copy of the current character is appended as the enemy: in play, computer
    /// controlled, hostile, 0x84 = 0xB2, icon slot DS:6F83, items copied, no effects, and named by the program's
    /// string at GAME.OVR 0x8F3D (<see cref="DuelCopyNameKey"/>; the original's name stays when the texts lack it).
    /// DS:6F83 is not advanced. Curse's <c>tpov_004c:1b9a</c> is the same routine on its record (s148: link +0x189,
    /// in play +0x196, +0x197 / +0x198, +0xF7 = 0xB2, icon +0x143 from DS:761D, items +0x14D, effects +0xF2 cleared,
    /// the name at GAME.OVR 0x9C6D), but no Curse script calls $8000 or $8001.
    /// </summary>
    private void SetUpDuel(bool mirror)
    {
        State.Duel = true;
        Set(AfterCombat.MirrorDuel, (ushort)(mirror ? 1 : 0));
        var party = Memory.Party;
        var cur = party?.Current;
        if (party is null || cur is null)
        {
            Diagnostics.Add("CALL duel: no current character");
            return;
        }
        foreach (var c in party.Members)
            if (c.Name != cur.Name)
                c[CombatRules.InPlay] = 0;
        if (mirror)
        {
            Ui.LoadCombatIcon(MirrorIcon, State.IconSlot);
            var copy = new EclCharacter(cur.Record, cur.Record.Length, cur.Layout);
            copy.CopyHpFrom(cur);
            copy.Items.AddRange(cur.Items.Select(i => (byte[])i.Clone()));
            copy[CombatRules.InPlay] = 1;
            copy[CombatRules.AutoCombat] = 1;
            copy[CombatRules.Hostile] = 1;
            copy[CombatRules.Npc] = 0xB2;
            copy[CreatureField.IconOrder] = (byte)State.IconSlot;
            if (Data?.ProgramText(DuelCopyNameKey) is { Length: > 0 } name)
                copy.Name = name; // GAME.OVR 0x8F42's string assign (PoR 0x8F3D, Curse 0x9C6D)
            else
                Diagnostics.Add("CALL $8000: no program name for the copy; it keeps the original's");
            party.Members.Add(copy);
        }
    }

    public void Treasure(IReadOnlyList<ushort> values)
    {
        if (IsDkk)
        {
            DkkTreasure(values);
            return;
        }
        if (IsCok)
        {
            // tpov_003e:1d21: CoK's 38-type roll; its item maker tpov_00b3:1039 (CokTreasureMaker, or the CokItemMaker seam).
            CokEclTreasure.Run(State, values, k => Data?.ItemList(Memory.Disk, k), MakeCokItem,
                n => Random((ushort)n), Diagnostics.Add);
            if (CokMaker is { } m)
            {
                foreach (var d in m.Diagnostics)
                    Diagnostics.Add(d);
                m.Diagnostics.Clear();
            }
            return;
        }
        for (int i = 0; i < 7; i++)
            State.Money[i] = values[i]; // set, not added (0x270B)
        byte id = (byte)values[7];
        if (id < 128)
        {
            var items = Data?.ItemList(Memory.Disk, id);
            if (items is null)
            {
                Diagnostics.Add($"TREASURE: no item list {id} for disk {Memory.Disk} (the game quits to DOS)");
                return;
            }
            foreach (var it in items)
                State.TreasureItems.Insert(0, (byte[])it.Clone()); // each record becomes the new head
        }
        else if (id < 255)
        {
            // The type variable ([bp-0x65] of the handler, GAME.OVR 0x26F7) is written only by the type roll, so a
            // second roll of 48/49 keeps the previous item's type; for the first item of a TREASURE it holds whatever
            // an earlier routine left in that stack cell (path-dependent). FirstItemTypeResidue stands in for it.
            if (Memory.Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name)
            {
                // SotSB (tpov_0050:1e3d): its own type roll and maker tpov_013c:10f2 (SotsbTreasureMaker, read s160).
                SotsbItemMaker ??= new SotsbTreasureMaker(Data?.RandomItemTable);
                for (int k = 1; k <= id - 128; k++)
                {
                    byte t = SotsbTreasureMaker.RollType(n => Random((ushort)n));
                    State.TreasureItems.Insert(0, SotsbItemMaker.Make(t, n => Random((ushort)n)));
                }
                foreach (var d in SotsbItemMaker.Diagnostics)
                    Diagnostics.Add(d);
                SotsbItemMaker.Diagnostics.Clear();
                return;
            }
            byte type = FirstItemTypeResidue;
            // Curse (tpov_003c:1b9d) rolls its own types and calls its own maker (tpov_00ba:1007).
            bool cotab = GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(Memory.Profile);
            ItemMaker ??= new TreasureMaker(Data?.RandomItemTable, cotab);
            for (int k = 1; k <= id - 128; k++)
            {
                type = EncounterRules.RandomItemType(n => Random((ushort)n), type, cotab);
                State.TreasureItems.Insert(0, ItemMaker.Make(type, n => Random((ushort)n)));
            }
            // Then the naming routine (START 0x0FE2) runs over the whole treasure list with the current character
            // (0x2AAC–0x2AF1): it only writes the name cache, which the engine composes when it shows an item.
        }
    }

    /// <summary>
    /// Death Knights' TREASURE <c>tpov_002f:1933</c>: steel, gems and jewelry <b>added</b> to the pool, then each item id
    /// made from its template and put at the head of the list (<see cref="DkkEclMonsters.Item"/>).
    /// </summary>
    private void DkkTreasure(IReadOnlyList<ushort> values)
    {
        State.Money[DkkEclMonsters.Steel] += values[0];
        State.Money[DkkEclMonsters.Gems] += values[1];
        State.Money[DkkEclMonsters.Jewelry] += values[2];
        foreach (var id in values.Skip(3))
            AddDkkItem((byte)id, "TREASURE", false);
    }

    private void AddDkkItem(byte id, string opcode, bool shop)
    {
        var template = Data?.DkkItemTemplate(id);
        if (template is null)
            Diagnostics.Add($"{opcode}: no template for item {id}");
        if (DkkEclMonsters.Item(template) is not { } item)
            return;
        if (shop)
            item[DkkEclMonsters.ShopMaskedByte] &= 0xF8;
        State.TreasureItems.Insert(0, item);
    }

    /// <summary>
    /// SHOP (3C). Death Knights <c>tpov_002f:28d2</c>: the items on the ground freed (the money stays), the stock list's
    /// items made in its order, each at the head of the list, then the shop <c>tpov_003e:06f3</c>. Others: the inner host's.
    /// </summary>
    public void Shop(byte set)
    {
        if (!IsDkk)
        {
            Inner.Shop(set);
            return;
        }
        State.TreasureItems.Clear();
        var stock = Data?.DkkShopStock(set) ?? [];
        if (stock.Count == 0)
            Diagnostics.Add($"SHOP: no stock list {set}");
        foreach (byte id in stock)
            AddDkkItem(id, "SHOP", true);
        RunShop();
    }

    /// <summary>
    /// The shop screen. Death Knights <c>tpov_003e:06f3</c> puts the game mode into the previous-mode byte (DS:8C4F := 8C4E) and back
    /// at its end, so the two are equal afterwards; the other venues leave DS:8C4F alone.
    /// </summary>
    private void RunShop()
    {
        if (IsDkk)
            Memory.PreviousGameMode = Memory.GameMode;
        CombatRunner.Shop(State);
    }

    /// <summary>
    /// The random item maker (GAME.OVR 0x25C99). Null until the first random TREASURE, which builds it from
    /// <see cref="IEncounterData.RandomItemTable"/>.
    /// </summary>
    public TreasureMaker? ItemMaker { get; set; }

    /// <summary>
    /// A stand-in for CoK's random item maker <c>tpov_00b3:1039</c>(type, buffer) (tests); null: <see cref="CokMaker"/>.
    /// </summary>
    public Func<byte, Func<int, int>, byte[]>? CokItemMaker { get; set; }

    /// <summary>CoK's random item maker (<see cref="CokTreasureMaker"/>), built at the first random TREASURE on CoK from
    /// <see cref="IEncounterData.RandomItemTable"/> and <see cref="IEncounterData.CokScrollSpells"/>.</summary>
    public CokTreasureMaker? CokMaker { get; set; }

    private byte[] MakeCokItem(byte type)
    {
        if (CokItemMaker is { } make)
            return make(type, n => Random((ushort)n));
        CokMaker ??= new CokTreasureMaker(Data?.RandomItemTable, Data?.CokScrollSpells);
        return CokMaker.Make(type, n => Random((ushort)n));
    }

    /// <summary>SotSB's random item maker (<c>tpov_013c:10f2</c>), built at the first random TREASURE on SotSB.</summary>
    public SotsbTreasureMaker? SotsbItemMaker { get; set; }

    /// <summary>
    /// The type a random TREASURE's first item gets when its second roll is 48 or 49: stack residue in the program,
    /// left by whatever ran before (docs/re/item-format.md "Random treasure"). DOSBox-X read 0 at all seven v1.3 sites
    /// on every sample (Slums s18, wilderness s24); 0 makes a blank item of type 0. Modules get 0 too:
    /// stack residue, rule (b) (s173).
    /// </summary>
    public byte FirstItemTypeResidue { get; set; }

    public void Picture(ushort picture)
    {
        byte v = (byte)picture;
        if (Explore.CotabPictures.Applies(Memory) || Explore.SotsbPictures.Rules(Memory))
        {
            PictureCotab(v);
            return;
        }
        if (v != 255)
        {
            Memory.CloseUpUp = true; // 0x15F3 (DS:84EA is not written)
            Memory.PictureShown = true; // 0x15F8
            ushort head = ReadHeadPicture(Memory);
            if (head != 255)
                Memory.PictureArmed = false; // the head + body loader 0x79E4 (0x79E7)
            Ui.ShowPicture(v, head == 255 ? null : (byte)head);
            return;
        }
        // 0x1659–0x1684: only in the 3D view or with DS:49F9 > 1 (not right after a switch from the 3D view to the
        // overland), and only while a picture or the sprite is up: the view is redrawn, both flags cleared and the
        // animation armed (DS:84E1 := 1). Otherwise only DS:84C8–84C9 are cleared.
        Memory.ClearEncounterDraw(); // 0x1689–0x168E, after the redraw branch or without it
        if (Memory.PreviousViewMode <= 1 && Memory.ViewMode != 1)
            return;
        if (!Memory.PictureShown && !State.SpriteShown)
            return;
        Explore.Overland.Redrawn(Memory); // 0x1675: the redraw 0x2DCF4 (on the overland, DS:6DDC + 1)
        Ui.RestoreView();
        Memory.PictureShown = false;
        State.SpriteShown = false;
        Memory.PictureArmed = true;
    }

    /// <summary>
    /// Curse's PICTURE <c>tpov_003c:0873</c> (cotab-ecl.md section 5b), on its DS bytes (DS:8B7C / 8B7D / 8B7F / 8B62 / 8B63 =
    /// <see cref="EclMemory.PictureShown"/>, <see cref="EclMemory.PictureArmed"/>, the sprite's
    /// <see cref="EncounterState.SpriteShown"/>, <see cref="EclMemory.EncounterSpriteUp"/>, <see cref="EclMemory.CloseUpUp"/>):
    /// <list type="bullet">
    /// <item>255: when (DS:4FD4 ≠ 4 or DS:4FD3 = 4) and a picture or the sprite is up: DS:759A := 1, the view redraw
    /// <c>tpov_010d:00ba</c> (outdoors the big picture again, in 3D the view), the two flags cleared, DS:8B7D := 1. Then
    /// DS:8B62–8B63 cleared.</item>
    /// <item>Else DS:8B63 := 1, DS:8B7C := 1; with the head cell $7EE1 = 255: DS:8B7D := 1 and PIC v (below 0x78, its
    /// first frame at cell (3, 3), also over a big picture) or the big-picture load and draw (0x78 and up, DS:759A :=
    /// 0); with a head: head + body (<c>tpov_004c:0543</c>).</item>
    /// </list>
    /// </summary>
    /// <remarks>SotSB's PICTURE <c>tpov_0050:08a8</c> (read s156) is the same on its DS bytes (DS:A4C6 / A4C7 / A4C9 /
    /// A4AC / A4AD, the head cell EE1), with SotSB's big-picture ids from 0x70, its view redraw <c>tpov_0174:0034</c>
    /// and DS:67EC set after a big picture other than 121 (<see cref="Explore.SotsbPictures"/>).</remarks>
    private void PictureCotab(byte v)
    {
        var m = Memory;
        bool sotsb = Explore.SotsbPictures.Rules(m); // CoK's PICTURE tpov_003e:0914 too
        if (v == 255)
        {
            if ((m.PreviousGameMode != 4 || m.GameMode == 4) && (m.PictureShown || State.SpriteShown))
            {
                m.BigPictureRedraw = true;
                bool redrawn = sotsb
                    ? Explore.SotsbPictures.ViewRedraw(m, Vm?.LeaveArea ?? false, null, () => AmigaBigPicture(m)) // tpov_0174:0034
                    : Explore.CotabPictures.ViewRedraw(m, Outdoors, Vm?.LeaveArea ?? false, null);
                if (redrawn)
                    Ui.RestoreView(); // the big picture or the 3D view drawn again over the PIC
                m.PictureShown = false;
                State.SpriteShown = false;
                m.PictureArmed = true;
            }
            m.ClearEncounterDraw();
            return;
        }
        m.CloseUpUp = true; // DS:8B63
        m.PictureShown = true; // DS:8B7C
        ushort head = ReadHeadPicture(m);
        if (head != 255)
        {
            m.PictureArmed = false; // the head + body loader (as PoR's 0x79E4)
            Ui.ShowPicture(v, (byte)head);
            return;
        }
        m.PictureArmed = true; // DS:8B7D
        if (v < (sotsb ? Explore.SotsbPictures.FirstBig : Explore.CotabPictures.FirstBig))
        {
            Explore.CotabPictures.PicLoaded(m, v); // tpov_0110:0103 (PIC); SotSB tpov_0178:00ec
            Ui.ShowPicture(v, null); // its first frame at (3, 3) (tpov_0110:000a; SotSB tpov_0178:0000, flag 1)
            return;
        }
        if (sotsb)
        {
            Explore.SotsbPictures.ShowBig(m, v); // tpov_0178:08a2, :0910, DS:67EC, DS:8DB6 := 0
            AmigaBigPicture(m);
            Ui.RestoreView();
            return;
        }
        if (Explore.CotabPictures.DrawPlaced(m, v)) // Gateway's tpov_011e:08fb with $4CF8 = 1
        {
            Ui.RestoreView();
            m.BigPictureRedraw = false; // DS:88A6
            return;
        }
        Explore.CotabPictures.Load(m, v); // tpov_0110:080c
        Explore.CotabPictures.Draw(m);    // tpov_0110:087a
        Ui.RestoreView();                 // no PIC over it
        m.BigPictureRedraw = false;       // DS:759A
    }

    /// <summary>The Amiga port's word after a SotSB big-picture draw (<see cref="Explore.SotsbPictures.AmigaWord"/>).</summary>
    private void AmigaBigPicture(EclMemory m)
    {
        if (Explore.SotsbPictures.AmigaWord(m) is { } word)
            Sound.AmigaWord(word);
    }

    public void SpriteOff()
    {
        if (!State.SpriteShown)
            return;
        Explore.Overland.Redrawn(Memory); // 0x37F6: the redraw 0x2DCF4 (on the overland, DS:6DDC + 1)
        Ui.RestoreView();
        State.SpriteShown = false;
        Memory.PictureShown = false; // 0x3800
    }

    // ---- Everything else goes to the inner host ----------------------------------------------------------------

    public void Print(string text, bool clearFirst) => Inner.Print(text, clearFirst);
    public void PrintReturn() => Inner.PrintReturn();
    void IEclHost.Sound(bool music, byte number) => Inner.Sound(music, number);
    public void ClearBox() => Inner.ClearBox();
    public void Delay() => Inner.Delay();
    public void ExperienceMessage(string? memberName) => Inner.ExperienceMessage(memberName);
    public void ExperienceMessage(string? memberName, int amount) => Inner.ExperienceMessage(memberName, amount);
    public ushort VerticalMenu(string prompt, IReadOnlyList<string> choices) => Inner.VerticalMenu(prompt, choices);
    public ushort HorizontalMenu(IReadOnlyList<string> choices) => Inner.HorizontalMenu(choices);
    public int InputNumber() => Inner.InputNumber();
    public string InputString() => Inner.InputString();
    public void Who(string prompt) => Inner.Who(prompt);
    public void LoadCharacter(ushort index) => Inner.LoadCharacter(index);
    public ushort PartyStrength() => Inner.PartyStrength();
    public EclPartyCheck CheckParty(ushort field, ushort effect) => Inner.CheckParty(field, effect);
    public void Rob(ushort wholeParty, ushort moneyPercent, ushort itemChance) => Inner.Rob(wholeParty, moneyPercent, itemChance);
    public void Damage(ushort attack, ushort dice, ushort sides, ushort bonus, ushort extra) => Inner.Damage(attack, dice, sides, bonus, extra);
    public bool FindItem(ushort item) => Inner.FindItem(item);
    public void AddNpc(ushort monster, ushort morale) => Inner.AddNpc(monster, morale);
    public (ushort Slot, ushort Character)? Spell(ushort spell) => Inner.Spell(spell);
    public void LoadMap(int map) => Inner.LoadMap(map);
    public void LoadOutdoorPicture() => Inner.LoadOutdoorPicture();
    public void LoadWallSet(int slot, int? set) => Inner.LoadWallSet(slot, set);
    public void Clock(ushort minutes) => Inner.Clock(minutes);
    public void AdvanceClock(byte amount, byte unit) => Inner.AdvanceClock(amount, unit);
    public void Program(ushort program) => Inner.Program(program);
    public bool ProgramCamp() => Inner.ProgramCamp();
    public void OverlandRecovery(Explore.OverlandRecoveryTables tables, bool animated, Func<ushort, ushort> random) => Inner.OverlandRecovery(tables, animated, random);
    public void Protect(ushort address) => Inner.Protect(address);
    public int? PickCharacter(string prompt) => Inner.PickCharacter(prompt);
    public void DrawGlyphs(ushort address, IReadOnlyList<byte> glyphs) => Inner.DrawGlyphs(address, glyphs);
    public void DamageReport(EclDamageReport report) => Inner.DamageReport(report);
    public void DamageApplied(EclCharacter target) => Inner.DamageApplied(target);
    public void DamageEnd(bool partyKilled) => Inner.DamageEnd(partyKilled);
    public void TextHome() => Inner.TextHome();
    // Pools of Darkness' and Death Knights' opcodes (default interface methods: not passed on without these)
    /// <summary>Death Knights <c>tpov_002f:1b5f</c>: the menu helper on one entry, the "Press button" line. Others: the inner host's.</summary>
    public void WaitKey()
    {
        if (IsDkk && Data?.ProgramText(KeyLineKey) is { Length: > 0 } line)
            Inner.HorizontalMenu([line]);
        else
            Inner.WaitKey();
    }

    /// <summary>The text key of WAITKEY's one-entry menu (Death Knights DS:0868, the text of DS:088A without its mark).</summary>
    public const string KeyLineKey = "Msg.HmenuButton";

    /// <summary>The text key of HMENUWIN's question (Death Knights DS:2BED).</summary>
    public const string MenuQuestionKey = "Menu.Question";

    public void MenuQuestion()
    {
        if (Data?.ProgramText(MenuQuestionKey) is { Length: > 0 } text)
            Inner.Print(text, false);
        else
            Diagnostics.Add("HMENUWIN: no program text " + MenuQuestionKey);
    }

    /// <summary>The text keys of JOURNAL's line (Death Knights DS:2A79 and <c>tpov_002f:279c</c>).</summary>
    public const string JournalEntryKey = "PodExplore.JournalEntry", JournalEndKey = "PodExplore.JournalEnd";

    /// <summary>Death Knights <c>tpov_002f:279f</c>: the window cleared, then the line with the entry's number (the VM waits for
    /// the key next). Others: the inner host's.</summary>
    public void Journal(byte entry)
    {
        if (!IsDkk || Data is null)
        {
            Inner.Journal(entry);
            return;
        }
        // A module converted before the line was in the catalogue shows the plain word.
        string head = Data.ProgramText(JournalEntryKey) is { Length: > 0 } h ? h : "JOURNAL ENTRY ";
        Inner.Print(head + entry.ToString(System.Globalization.CultureInfo.InvariantCulture) + Data.ProgramText(JournalEndKey), true);
    }
    public bool YesNo() => Inner.YesNo();
    public void ClearTextWindow() => Inner.ClearTextWindow();
    public void CopyProtection() => Inner.CopyProtection();
    public void ShowPartyList(EclCharacter? current) => Inner.ShowPartyList(current);

    /// <summary>Curse ADDNPC's icon load <c>tpov_012a:01d0(slot, monster, "CPIC")</c>: the CPIC picture into the
    /// member's slot, as LOADMON loads its monsters' (<see cref="IEclHost.LoadNpcIcon"/>).</summary>
    public void LoadNpcIcon(byte monster, int slot) => Ui.LoadCombatIcon(monster, slot);

    /// <summary>
    /// Another game's monster loader in place of PoR's (0x1EEAA), for LOADMON (<see cref="LoadMonster"/>) and ADDNPC
    /// (<see cref="CreateNpc"/>): the record as that program's loader leaves it, or null when it has none (the program
    /// halts). Curse: <c>tpov_00a1:329c</c> (GoldBox.Data <c>CotabNpcLoader</c>), which draws no rolls, so PoR's icon
    /// size and colour dice, random byte and portrait dice must not run there. Null: PoR's loader.
    /// </summary>
    public Func<ushort, EclCharacter?>? MonsterLoader { get; set; }

    /// <summary><see cref="MonsterLoader"/>, or on CoK without one CoK's own loader <c>tpov_004e:0437</c> →
    /// <c>tpov_009e:161b</c> on the current disk's monster (<see cref="CokEclMonsters.Load"/>).</summary>
    private Func<ushort, EclCharacter?>? Loader => MonsterLoader
        ?? (IsDkk ? id => DkkEclMonsters.Load(Data?.Monster(Memory.Disk, (byte)id)) // tpov_005a:19a2
            : IsCok ? id => CokEclMonsters.Load(Data?.Monster(Memory.Disk, (byte)id)) : null);

    /// <summary>
    /// ADDNPC's record (GAME.OVR 0x1F248, docs/re/ecl-format.md "Party, damage and text-box opcodes"): the monster
    /// loader (five 1d6), record 0xAB = Random(256), then the portrait: one of the classes with a level above 0
    /// (bytes 0x96..0x9C, signed; none: class 2) picked by 1d(count); body 0xBC from the DS table for that class
    /// [5 × gender + 1d5], head 0xBB from DS:08C7 [8 × gender + 1d8] (<see cref="IEncounterData.NpcPortraitByte"/>;
    /// without the tables the rolls are still drawn and the bytes stay as loaded). The VM appends it and makes it current.
    /// </summary>
    public EclCharacter? CreateNpc(ushort monster)
    {
        if (Loader is { } load)
            return load(monster);
        var c = LoadMonsterRecord((byte)monster);
        c[CreatureField.RandomByte] = (byte)Random(256);
        var classes = new List<int>();
        for (int k = 0; k <= 6; k++)
            if ((sbyte)c[CreatureField.Levels + k] > 0)
                classes.Add(k);
        if (classes.Count == 0)
            classes.Add(2);
        int pick = classes[Dice(classes.Count) - 1];
        int gender = (sbyte)c[CreatureField.Gender];
        int table = pick switch { 0 => 0x8D7, 5 => 0x8EB, 6 => 0x8F5, _ => 0x8E1 };
        int body = Dice(5);
        SetPortrait(c, 0xBC, table + 5 * gender + body);
        int head = Dice(8);
        SetPortrait(c, 0xBB, 0x8C7 + 8 * gender + head);
        return c;
    }

    private int Dice(int sides) => Random((ushort)(byte)sides) + 1;

    private void SetPortrait(EclCharacter c, int offset, int dsOffset)
    {
        if (Data?.NpcPortraitByte(dsOffset) is { } b)
            c[offset] = b;
        else
            Diagnostics.Add($"ADDNPC: no portrait table byte DS:{dsOffset:X4}; record byte {offset:X2} left as loaded");
    }
    public ushort Random(ushort range) => Inner.Random(range);
    public void ScriptChanging(ushort script) => Inner.ScriptChanging(script);
}
