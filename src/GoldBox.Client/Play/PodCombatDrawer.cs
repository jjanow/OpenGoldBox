using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// PoD's fight map in VGA on the Client (docs/re/pod-combat.md "Hosting"; pod-art.md section 10): the 7 × 7 view from
/// the view origin, each square's ground DUNGCOM 1 (WILDCOM 1 outdoors) item = the terrain's tile byte at pixel
/// (8 + 24 · column, 8 + 24 · row), then each creature's icon by PoD <c>tpov_013e:04b3</c> (<see cref="PodCombatIcons"/>:
/// mirrored for a facing of 4 or more, see-through 8): a monster's the CPIC block LOADMON put in its slot (record +0x19C;
/// pose 1 = block + 0x80 while it attacks), a party member's its CBODY with the CHEAD over its top rows (record +0x19A /
/// +0x19B, "T" (+0x40) for icon size 2, <see cref="PodCombatIcons.Loads"/>), merged and recoloured with the member's
/// colours as PoD <c>tpov_006e:07ff</c> builds it (<see cref="PodMemberIcon"/>). The stills' colours go into the
/// screen's DAC (<see cref="PodClientView.LoadColours"/>).
/// </summary>
public sealed class PodCombatDrawer(PodGame game, Func<string, int, byte[]?> block, Action<PodColours>? colours)
{
    public const int MapX = 8, MapY = 8, Square = 24, Squares = 7, SeeThrough = 8;

    /// <summary>The cursor icon 0x1C's still: COMSPR 0x1C − 0x0D (tpov_0065:1c1e's loads).</summary>
    public const int CursorBlock = PodCombatScreen.CursorIcon - 0x0D;

    private readonly Dictionary<(string, int), PodStill?> _stills = [];

    private PodStill? Still(string name, int id)
    {
        if (!_stills.TryGetValue((name, id), out var s))
        {
            s = block(name, id) is { } b ? PodStill.TryDecode(b) : null;
            _stills[(name, id)] = s;
        }
        return s;
    }

    /// <summary>The map part of the combat screen for <paramref name="view"/>'s fight.</summary>
    public void Draw(IndexedFrame f, CombatView view)
    {
        if (view.Fight is not { Map: CombatMap map } fight)
            return;
        var ground = Still(view.Dungeon ? "DUNGCOM" : "WILDCOM", 1);
        var box = view.Cursor is not null ? Still("COMSPR", CursorBlock) : null; // its colours 64..95 with the fight's (tpov_0065:1ca0)
        Colours(ground, map);
        int x1 = MapX + Squares * Square, y1 = MapY + Squares * Square;
        for (int r = 0; r < Squares; r++)
            for (int c = 0; c < Squares; c++)
            {
                int x = view.ViewX + c, y = view.ViewY + r;
                if (!CombatArena.InArena(x, y) || ground is null)
                    continue;
                int tile = map.Tables.Tile(map.Arena[x, y]);
                if (tile >= 0 && tile < ground.Items.Count)
                    VgaDraw.Picture(f, MapX + c * Square, MapY + r * Square, ground.Width, ground.Height, ground.Items[tile]);
            }
        // The cursor box PoD tpov_0135:02ac (PodCombatScreen.DrawCursor): over each cell of an icon of the cursor's size
        // (arena +5) in view the icon 0x1C, see-through 8, under the creature drawn next. The fight start tpov_0065:1c1e
        // loads COMSPR i into icon slot i + 0x0D (i = 0..0x15), so slot 0x1C holds COMSPR 15.
        if (view.Cursor is { } cur && box is { Items.Count: > 0 })
        {
            for (int k = 0; k < map.IconCells; k++)
                if (map.IconCell(view.CursorSize, k, out int dx, out int dy) && view.InView(cur.X + dx, cur.Y + dy))
                    VgaDraw.PictureIn(f, MapX, MapY, x1 - MapX, y1 - MapY, MapX + (cur.X + dx - view.ViewX) * Square,
                        MapY + (cur.Y + dy - view.ViewY) * Square, box.Width, box.Height, box.Items[0], SeeThrough);
        }
        foreach (var c in fight.List)
        {
            if (!map.OnMap(c))
                continue;
            var (x, y) = map.Position(c);
            int facing = fight.Record(c)[CombatRecord.Facing];
            bool attack = view.Attacking.Contains(c);
            int px = MapX + (x - view.ViewX) * Square, py = MapY + (y - view.ViewY) * Square;
            foreach (var (still, pose) in Icon(c, attack))
            {
                var pixels = PodCombatIcons.Draw(still.Items[Math.Min(pose, still.Items.Count - 1)], still.Width, still.Height, facing, 0, 0)!.Value.Pixels;
                VgaDraw.PictureIn(f, MapX, MapY, x1 - MapX, y1 - MapY, px, py, still.Width, still.Height, pixels, SeeThrough);
            }
        }
        // The moving icon of a flight (PoD tpov_00ec:1f07 drawing the frames tpov_00ec:1cbc loaded; CombatChooser's
        // DrawFlying sets view.Flying): icon slot n holds COMSPR n − 0x0D (its second picture the block + 0x80, mirrored
        // by root 263c), drawn over the map at its third-of-a-square cell, see-through 8. Unwired before s188: no PoD
        // flight (missiles, casts, the eye rays) was drawn.
        if (view.Flying is { } fy && Still("COMSPR", fy.Sprite) is { Items.Count: > 0 } fs)
        {
            var pixels = fy.Mirror ? PodCombatIcons.Mirror(fs.Items[0], fs.Width, fs.Height) : fs.Items[0];
            VgaDraw.PictureIn(f, MapX, MapY, x1 - MapX, y1 - MapY, MapX + fy.Cx * (Square / 3), MapY + fy.Cy * (Square / 3),
                fs.Width, fs.Height, pixels, SeeThrough);
        }
    }

    /// <summary>
    /// The DAC as the fight leaves it: the ground's colours, the members' stills', then the CPIC of the last icon slot
    /// LOADMON filled (each CPIC load keeps 144..255 for the fight, PoD <c>root:3acd</c>: the last load's stand) `[?]`
    /// (the order of the program's loads at the fight start not read).
    /// </summary>
    private void Colours(PodStill? ground, CombatMap map)
    {
        if (colours is null)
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
    private IEnumerable<(PodStill Still, int Pose)> Icon(EclCharacter c, bool attack)
    {
        int slot = c[CreatureField.IconOrder];
        if (game.CombatPictures.TryGetValue(slot, out byte pic))
        {
            // CPIC: pose 0 = the block, pose 1 = block + 0x80 (PoD tpov_013e:0182)
            if (((attack ? Still("CPIC1", (pic + 0x80) & 0xFF) : null) ?? Still("CPIC1", pic)) is { } p)
                yield return (p, 0);
            yield break;
        }
        if ((Member(c, attack ? 1 : 0) ?? Member(c, 0)) is { } m)
            yield return (m, 0);
    }

    private readonly Dictionary<(string, int), PodStill?> _members = [];

    /// <summary>
    /// A party member's icon pose as PoD <c>tpov_006e:07ff(1)</c> builds it into the member's slot
    /// (<see cref="PodMemberIcon.Build"/>, VGA): the CBODY pose with the CHEAD pose merged over it (the head's pixels
    /// but its see-through 8), recoloured by root <c>3051</c> with the member's six colour bytes; drawn with see-through 8.
    /// </summary>
    private PodStill? Member(EclCharacter c, int pose)
    {
        var icon = c.Record.AsSpan(PodMemberIcon.Head, PodMemberIcon.Colours + 6 - PodMemberIcon.Head);
        var key = (Convert.ToHexString(icon), pose);
        if (_members.TryGetValue(key, out var built))
            return built;
        PodStill? still = null;
        var body = PodMemberIcon.Build(2, c.Record, 1, (name, block, _, p) =>
        {
            if (p != pose || Still(name, block) is not { Items.Count: > 0 } s)
                return null;
            if (name == "CBODY")
                still = s;
            return new PodMemberIcon.Picture((byte[])s.Items[0].Clone(), s.Height, s.Width / 8, SeeThrough, null);
        }, new GoldBox.Core.Ecl.TurboPascalRandom(0));
        if (still is not null && body[pose] is { } b)
            built = still with { Items = [b.Data] };
        _members[key] = built;
        return built;
    }
}
