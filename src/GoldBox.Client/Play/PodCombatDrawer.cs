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
/// +0x19B, "T" (+0x40) for icon size 2, <see cref="PodCombatIcons.Loads"/>). The member recolour PoD <c>root:3051</c> and
/// the head / body merge are not ported `[?]`: the stills are drawn as they are. The stills' colours go into the
/// screen's DAC (<see cref="PodClientView.LoadColours"/>).
/// </summary>
public sealed class PodCombatDrawer(PodGame game, Func<string, int, byte[]?> block, Action<PodColours>? colours)
{
    public const int MapX = 8, MapY = 8, Square = 24, Squares = 7, SeeThrough = 8;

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
        string t = c[CreatureField.IconSize] == 2 ? "T" : "S";
        var body = PodCombatIcons.Loads("CBODY" + t, c[CreatureField.IconBody]);
        var head = PodCombatIcons.Loads("CHEAD" + t, c[CreatureField.IconHead]);
        int pose = attack ? 1 : 0;
        if ((Still(body[pose].Name, body[pose].Block) ?? Still(body[0].Name, body[0].Block)) is { } b)
            yield return (b, 0);
        if ((Still(head[pose].Name, head[pose].Block) ?? Still(head[0].Name, head[0].Block)) is { } h)
            yield return (h, 0);
    }
}
