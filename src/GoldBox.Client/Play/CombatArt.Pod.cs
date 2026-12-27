using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>Pools of Darkness's VGA combat art (moved here from the PoD drawer, backlog step 18b merge step 10).</summary>
public sealed partial class CombatArt
{
    private const int PodMapX = 8, PodMapY = 8, PodSquare = 24, PodSquares = 7, PodSeeThrough = 8;

    /// <summary>The cursor icon 0x1C's still: COMSPR 0x1C − 0x0D (tpov_0065:1c1e's loads).</summary>
    public const int PodCursorBlock = PodCombatSquares.CursorIcon - 0x0D;

    /// <summary>The downed picture DS:9E74 (icon slot 0x16): COMSPR 0x16 − 0x0D; DS:9E78 is its second pose (+ 0x80).</summary>
    public const int PodDownedBlock = 0x16 - 0x0D;

    /// <summary>The colour a picture leaves clear: Pools' 8, the Dark Queen's 255 (docs/re/dqk-art.md section 6).</summary>
    private byte SeeThrough => _podGame?.IsDqk == true ? (byte)0xFF : (byte)PodSeeThrough;

    private PodGame? _podGame;
    private Func<string, int, byte[]?>? _podBlock;
    private Action<PodColours>? _podColours;
    private readonly Dictionary<(string, int), PodStill?> _stills = [];

    /// <summary>
    /// Pools of Darkness's VGA combat art (docs/re/pod-combat.md "Hosting"; pod-art.md section 10): the ground DUNGCOM 1
    /// (WILDCOM 1 outdoors) item = the terrain's tile byte, each creature's icon by PoD <c>tpov_013e:04b3</c>
    /// (<see cref="PodCombatIcons"/>: mirrored for a facing of 4 or more, see-through 8): a monster's the CPIC block
    /// LOADMON put in its slot (record +0x19C; pose 1 = block + 0x80 while it attacks), a party member's its CBODY with
    /// the CHEAD over its top rows (record +0x19A / +0x19B, "T" (+0x40) for icon size 2, <see cref="PodCombatIcons.Loads"/>),
    /// merged and recoloured with the member's colours as PoD <c>tpov_006e:07ff</c> builds it (<see cref="PodMemberIcon"/>).
    /// The stills' colours go into the screen's DAC (<paramref name="colours"/>). The combat screen draws its map window
    /// with <see cref="DrawPodMap"/>.
    /// </summary>
    /// <paramref name="amigaMember"/>: whether a CBODY block is the Amiga's (<see cref="Data.Module.Pod.PodAmigaArtBlocks"/>):
    /// its built icon's EGA colours then go back to the Amiga pens (<see cref="Data.Module.Pod.PodAmigaArtBlocks.MemberPens"/>).
    public static CombatArt Pod(PodGame game, Func<string, int, byte[]?> block, Action<PodColours>? colours,
        Func<string, int, bool>? amigaMember = null) =>
        new() { _podGame = game, _podBlock = block, _podColours = colours, _podAmigaMember = amigaMember };

    private Func<string, int, bool>? _podAmigaMember;

    /// <summary>The art is PoD's VGA art (<see cref="Pod"/>): the map window is <see cref="DrawPodMap"/>'s.</summary>
    public bool IsPod => _podGame is not null;

    private PodStill? Still(string name, int id)
    {
        if (!_stills.TryGetValue((name, id), out var s))
        {
            s = _podBlock?.Invoke(name, id) is { } b ? PodStill.TryDecode(b) : null;
            _stills[(name, id)] = s;
        }
        return s;
    }

    /// <summary>PoD's map window of the combat screen for <paramref name="view"/>'s fight.</summary>
    public void DrawPodMap(IndexedFrame f, CombatView view)
    {
        if (view.Fight is not { Map: CombatMap map } fight)
            return;
        var ground = Still(view.Dungeon ? "DUNGCOM" : "WILDCOM", 1);
        var box = view.Cursor is not null ? Still("COMSPR", PodCursorBlock) : null; // its colours 64..95 with the fight's (tpov_0065:1ca0)
        Colours(ground, map);
        int x1 = PodMapX + PodSquares * PodSquare, y1 = PodMapY + PodSquares * PodSquare;
        for (int r = 0; r < PodSquares; r++)
            for (int c = 0; c < PodSquares; c++)
            {
                int x = view.ViewX + c, y = view.ViewY + r;
                if (!CombatArena.InArena(x, y) || ground is null)
                    continue;
                int tile = map.Tables.Tile(map.Arena[x, y]);
                if (tile >= 0 && tile < ground.Items.Count)
                    VgaDraw.Picture(f, PodMapX + c * PodSquare, PodMapY + r * PodSquare, ground.Width, ground.Height, ground.Items[tile]);
            }
        // The cursor box PoD tpov_0135:02ac (PodCombatScreen.DrawCursor): over each cell of an icon of the cursor's size
        // (arena +5) in view the icon 0x1C, see-through 8, under the creature drawn next. The fight start tpov_0065:1c1e
        // loads COMSPR i into icon slot i + 0x0D (i = 0..0x15), so slot 0x1C holds COMSPR 15.
        if (view.Cursor is { } cur && box is { Items.Count: > 0 })
        {
            for (int k = 0; k < map.IconCells; k++)
                if (map.IconCell(view.CursorSize, k, out int dx, out int dy) && view.InView(cur.X + dx, cur.Y + dy))
                    VgaDraw.PictureIn(f, PodMapX, PodMapY, x1 - PodMapX, y1 - PodMapY, PodMapX + (cur.X + dx - view.ViewX) * PodSquare,
                        PodMapY + (cur.Y + dy - view.ViewY) * PodSquare, box.Width, box.Height, box.Items[0], SeeThrough);
        }
        foreach (var c in fight.List)
        {
            if (!map.OnMap(c))
                continue;
            var (x, y) = map.Position(c);
            int facing = fight.Record(c)[CombatRecord.Facing];
            bool attack = view.Attacking.Contains(c);
            int px = PodMapX + (x - view.ViewX) * PodSquare, py = PodMapY + (y - view.ViewY) * PodSquare;
            foreach (var (still, pose) in PodIcon(c, attack))
            {
                var pixels = PodCombatIcons.Draw(still.Items[Math.Min(pose, still.Items.Count - 1)], still.Width, still.Height, facing, 0, 0)!.Value.Pixels;
                VgaDraw.PictureIn(f, PodMapX, PodMapY, x1 - PodMapX, y1 - PodMapY, px, py, still.Width, still.Height, pixels, SeeThrough);
            }
        }
        // Keep the marks above all the figures but below the hit and spell pictures. A large monster can have its
        // origin outside the window. Give it one set of marks on the first square the player can see.
        if (fight.Dqk)
        {
            foreach (var c in fight.List)
            {
                if (c.Effects.Count == 0 || !map.OnMap(c))
                    continue;
                var (x, y) = map.Position(c);
                int size = map.IconSize(c);
                for (int k = 0; k < map.IconCells; k++)
                {
                    if (!map.IconCell(size, k, out int dx, out int dy) || !view.InView(x + dx, y + dy))
                        continue;
                    DrawDqkEffects(f, c, PodMapX + (x + dx - view.ViewX) * PodSquare, PodMapY + (y + dy - view.ViewY) * PodSquare);
                    break;
                }
            }
        }
        // A creature leaving play (the shell's downed picture on every game; PoD tpov_0135:0f14 shows its frames DS:9E74 /
        // DS:9E78, icon slot 0x16's two poses: COMSPR 0x16 − 0x0D = 9 and its block + 0x80) over each cell of its icon
        // in view, see-through 8. Before step 18b merge step 10 a PoD fight drew none (a stoned or turned creature
        // vanished unseen).
        if (view.HitMarker is { } hm
            && ((view.HitMarkerAlt ? Still("COMSPR", PodDownedBlock + 0x80) : null) ?? Still("COMSPR", PodDownedBlock)) is { Items.Count: > 0 } dn)
        {
            for (int k = 0; k < map.IconCells; k++)
                if (map.IconCell(view.HitMarkerSize, k, out int dx, out int dy) && view.InView(hm.X + dx, hm.Y + dy))
                    VgaDraw.PictureIn(f, PodMapX, PodMapY, x1 - PodMapX, y1 - PodMapY, PodMapX + (hm.X + dx - view.ViewX) * PodSquare,
                        PodMapY + (hm.Y + dy - view.ViewY) * PodSquare, dn.Width, dn.Height, dn.Items[0], SeeThrough);
        }
        // The moving icon of a flight (PoD tpov_00ec:1f07 drawing the frames tpov_00ec:1cbc loaded; CombatChooser's
        // DrawFlying sets view.Flying): icon slot n holds COMSPR n − 0x0D (its second picture the block + 0x80, mirrored
        // by root 263c), drawn over the map at its third-of-a-square cell, see-through 8. Unwired before s188: no PoD
        // flight (missiles, casts, the eye rays) was drawn.
        // PoD's burst (tpov_00ec:3b46, CombatChooser.Burst): each item at its 8-pixel cell from the aimed square's
        // upper-left one, the picture set's frame (slot n = COMSPR n − 0x0D), see-through 8, kept to the map window.
        if (view.Burst is { } bu)
            foreach (var (c, r, sprite, mirror) in bu.Cells)
                if (Still("COMSPR", sprite) is { Items.Count: > 0 } bs)
                    VgaDraw.PictureIn(f, PodMapX, PodMapY, x1 - PodMapX, y1 - PodMapY,
                        PodMapX + ((bu.X - view.ViewX) * 3 + c) * (PodSquare / 3), PodMapY + ((bu.Y - view.ViewY) * 3 + r) * (PodSquare / 3),
                        bs.Width, bs.Height, mirror ? PodCombatIcons.Mirror(bs.Items[0], bs.Width, bs.Height) : bs.Items[0], SeeThrough);
        if (view.Flying is { } fy && Still("COMSPR", fy.Sprite) is { Items.Count: > 0 } fs)
        {
            var pixels = fy.Mirror ? PodCombatIcons.Mirror(fs.Items[0], fs.Width, fs.Height) : fs.Items[0];
            VgaDraw.PictureIn(f, PodMapX, PodMapY, x1 - PodMapX, y1 - PodMapY, PodMapX + fy.Cx * (PodSquare / 3), PodMapY + fy.Cy * (PodSquare / 3),
                fs.Width, fs.Height, pixels, SeeThrough);
        }
    }

    // Read the live effects each frame, so expiry and Dispel need no separate UI updates. The two stuns are
    // the spell (106) and the bite (130). Fire Shield adds a hot (50) or cold (54) ward and retaliation (112).
    internal static void DrawDqkEffects(IndexedFrame f, EclCharacter c, int x, int y)
    {
        void Mark(byte colour, ReadOnlySpan<byte> rows)
        {
            f.FillRect(x + 1, y + 1, 7, 7, 0);
            for (int r = 0; r < rows.Length; r++)
                for (int col = 0; col < 5; col++)
                    if ((rows[r] & (16 >> col)) != 0)
                        f[x + 2 + col, y + 2 + r] = colour;
            x += 7;
        }

        if (c.HasEffect(106) || c.HasEffect(130) || PodCombatRows.IsHelpless(c))
            Mark(14, [0b00100, 0b10101, 0b01110, 0b10101, 0b00100]); // star
        if (c.HasEffect(112) || c.HasEffect(50) || c.HasEffect(54))
            Mark(12, [0b11111, 0b10001, 0b10001, 0b01010, 0b00100]); // Fire Shield
        if (c.HasEffect(57) || c.HasEffect(63))
            Mark(11, [0b01110, 0b10001, 0b10001, 0b10001, 0b01110]); // Globe
    }

    /// <summary>
    /// The DAC as the fight leaves it: the ground's colours, the members' stills', then the CPIC of the last icon slot
    /// LOADMON filled (each CPIC load keeps 144..255 for the fight, PoD <c>root:3acd</c>: the last load's stand; presentation, s193)
    /// (the order of the program's loads at the fight start not read).
    /// </summary>
    private void Colours(PodStill? ground, CombatMap map)
    {
        if (_podColours is not { } colours || _podGame is not { } game)
            return;
        if (ground is not null)
            colours(ground.Colours);
        foreach (var ((name, _), s) in _stills)
            if (s is not null && name.StartsWith('C') && !name.StartsWith("CPIC", StringComparison.Ordinal))
                colours(s.Colours);
        if (game.CombatPictures.Count > 0 && Still("CPIC1", game.CombatPictures[game.CombatPictures.Keys.Max()]) is { } last)
            colours(last.Colours);
    }

    /// <summary>The stills of a creature's icon in drawing order (a member: body then head).</summary>
    private IEnumerable<(PodStill Still, int Pose)> PodIcon(EclCharacter c, bool attack)
    {
        if (_podGame is not { } game)
            yield break;
        int slot = c[CreatureField.IconOrder];
        if (game.CombatPictures.TryGetValue(slot, out byte pic))
        {
            // CPIC: pose 0 = the block, pose 1 = block + 0x80 (PoD tpov_013e:0182)
            if (((attack ? Still("CPIC1", (pic + 0x80) & 0xFF) : null) ?? Still("CPIC1", pic)) is { } p)
                yield return (p, 0);
            yield break;
        }
        if ((PodMember(c, attack ? 1 : 0) ?? PodMember(c, 0)) is { } m)
            yield return (m, 0);
    }

    private readonly Dictionary<(string, int), PodStill?> _podMembers = [];

    /// <summary>
    /// A party member's icon pose as PoD <c>tpov_006e:07ff(1)</c> builds it into the member's slot
    /// (<see cref="PodMemberIcon.Build"/>, VGA): the CBODY pose with the CHEAD pose merged over it (the head's pixels
    /// but its see-through 8), recoloured by root <c>3051</c> with the member's six colour bytes; drawn with see-through 8.
    /// </summary>
    private PodStill? PodMember(EclCharacter c, int pose)
    {
        // The Dark Queen's are whole figures: CBODY by the record's icon (0xC4, 0x3A4C1), no head and no colour choice
        if (_podGame?.IsDqk == true)
            return Still("CBODY", c[CreatureField.IconBody] + 0x80 * pose);
        var icon = c.Record.AsSpan(PodMemberIcon.Head, PodMemberIcon.Colours + 6 - PodMemberIcon.Head);
        var key = (Convert.ToHexString(icon), pose);
        if (_podMembers.TryGetValue(key, out var built))
            return built;
        PodStill? still = null;
        bool amiga = false;
        var body = PodMemberIcon.Build(2, c.Record, 1, (name, block, _, p) =>
        {
            if (p != pose || Still(name, block) is not { Items.Count: > 0 } s)
                return null;
            if (name == "CBODY")
            {
                still = s;
                amiga = _podAmigaMember?.Invoke(name, block) == true;
            }
            return new PodMemberIcon.Picture((byte[])s.Items[0].Clone(), s.Height, s.Width / 8, SeeThrough, null);
        }, new GoldBox.Core.Ecl.TurboPascalRandom(0));
        if (still is not null && body[pose] is { } b)
            built = still with { Items = [amiga ? Data.Module.Pod.PodAmigaArtBlocks.MemberPens(b.Data, still.Colours.First) : b.Data] };
        _podMembers[key] = built;
        return built;
    }

    /// <summary>Dark Queen's grid of fight figures (0x3AA30): CBODY 0 on, seven a row, the marked one on a light square.</summary>
    public void DrawFigures(IndexedFrame f, int count, int marked)
    {
        for (int i = 0; i < count; i++)
        {
            int x = 16 + PodSquare * (i % ShellFigure.Columns), y = 10 + PodSquare * (i / ShellFigure.Columns);
            f.FillRect(x, y, PodSquare, PodSquare, (byte)(i == marked ? 15 : (i + i / ShellFigure.Columns) % 2 == 0 ? 7 : 8));
            if (Still("CBODY", i) is not { } s)
                continue;
            _podColours?.Invoke(s.Colours);
            VgaDraw.PictureIn(f, x, y, PodSquare, PodSquare, x, y, s.Width, s.Height, s.Items[0], SeeThrough);
        }
    }

    /// <summary>The icon editor's preview of a member: the ready and the action pose on a light and a dark square, at
    /// (32, <paramref name="y"/>) and (104, <paramref name="y"/>) as the other games' (<c>PartyMenuScreen.DrawIconPair</c>).</summary>
    public void DrawPodIconPair(IndexedFrame f, EclCharacter c, int y)
    {
        for (int pose = 0; pose < 2; pose++)
        {
            int x = 32 + 72 * pose;
            f.FillRect(x, y, PodSquare, PodSquare, pose == 0 ? (byte)7 : (byte)8);
            if ((PodMember(c, pose) ?? PodMember(c, 0)) is not { } s)
                continue;
            foreach (var ((name, _), part) in _stills)
                if (part is not null && name is "CBODY" or "CHEAD")
                    _podColours?.Invoke(part!.Colours);
            VgaDraw.PictureIn(f, x, y, PodSquare, PodSquare, x, y, s.Width, s.Height, s.Items[0], SeeThrough);
        }
    }
}
