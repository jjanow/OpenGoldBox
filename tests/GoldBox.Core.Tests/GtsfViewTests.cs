using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's wall sets: 70 tiles as Curse's, or 210 that keep their own numbers in every slot (<c>tpov_0123:133f</c>, <c>:06a3</c>, <c>tpov_0146:013e</c>).</summary>
public sealed class GtsfViewTests
{
    [GtsfFact]
    public void Every_wall_set_loads_into_every_slot_and_shows_its_tiles()
    {
        IGameContent game = GtsfData.Open();
        var art = PorViewArt.Load(game);
        int wide = 0, sets = 0;
        for (int disk = 2; disk <= 5; disk++)
            for (int id = 1; id < 40; id++)
                for (int slot = 1; slot <= WallBuffer.Slots; slot++)
                {
                    if (game.WallLayout(disk, id, PorArtChoice.Dos) is not { } record)
                        continue;
                    sets++;
                    art.LoadWallSet(disk, slot, id);
                    var own = game.Picture($"8X8D{disk}", id)![0].AsTiles();
                    var common = game.Picture("8X8D1", 203)![0].AsTiles();
                    bool w = own.Length == SymbolSet.WideTiles * 64;
                    Assert.Equal(w, art.Walls.Wide[slot - 1]);
                    wide += w ? 1 : 0;
                    for (int i = 0; i < record.Length; i++)
                    {
                        int v = record[i], type = (slot - 1) * 5 + 1 + i / ViewLayout.WallRecordSize;
                        int symbol = art.Walls.Symbol(type, art.Walls.Wall(type)[i % ViewLayout.WallRecordSize]);
                        if (v == 0)
                        {
                            Assert.Equal(0, symbol);
                            continue;
                        }
                        // A 70-tile set's byte 45, the threshold itself, moves with the slot as in every game before (WallBuffer.Load).
                        if (!w && slot > 1 && v == 45)
                            continue;
                        // The record's byte names the same tile whatever the slot: 1-45 the common ones, then the set's own.
                        var tile = v < 46 ? common.AsSpan((v - 1) * 64, 64) : own.AsSpan((v - 46) * 64, 64);
                        Assert.True(tile.SequenceEqual(art.Symbols.Tile(symbol)), $"disk {disk} set {id} slot {slot} byte {i} = {v}, symbol {symbol:X}");
                    }
                }
        Assert.Equal((66, 12), (sets, wide)); // 22 sets, 4 of them with 210 tiles, in three slots
    }

    [GtsfFact]
    public void The_overland_is_drawn_from_the_maps_first_plane_and_its_faces_block_without_a_wall()
    {
        var (game, _) = GtsfGame.New();
        var m = game.Memory;
        m.Disk = 6;
        m.Write(0x4BE6, 0);
        Assert.Equal(4, m.GameMode); // one game mode, whatever the flag
        game.Loop.LoadMap(21);
        int[] sets = [18, 50, 51];
        for (int k = 0; k < 3; k++)
            game.Art.LoadWallSet(6, k + 1, sets[k]);
        Assert.Empty(game.Art.Diagnostics);
        Assert.True(game.Loop.InTileMap && !game.Loop.InView3D);
        Assert.True(((IGameSession)game).OnTileMap && !game.OnOverland); // the menu then has no AREA (tpov_00a3:0905)

        var map = game.Loop.Map!;
        (m.Position.X, m.Position.Y, m.Position.Facing) = (3, 15, Facing.East);
        var f = game.RenderView(false);
        IGameContent files = GtsfData.Open();
        var tiles = sets.SelectMany(s => files.Picture("8X8D6", s)![0].AsTiles()).ToArray();
        for (int r = 0; r < 11; r++)
            for (int c = 0; c < 11; c++)
            {
                if ((c, r) == (3, 10)) // the party's square: the arrow over the tile
                    continue;
                int t = map.Planes[(5 + r) * 16 + c] * 64;
                for (int i = 0; i < 64; i++)
                    Assert.Equal(tiles[t + i], f[c * 8 + i % 8, r * 8 + i / 8]);
            }

        // Some face with no wall nibble is closed on the overland, and open once the 3D view is back.
        var closed = (from y in Enumerable.Range(0, 16) from x in Enumerable.Range(0, 16) from d in new[] { 0, 2, 4, 6 }
                      where map.Wall(x, y, d) == 0 && map.Passage(x, y, d) == GoldBox.Core.Doors.DoorBarrier.Impassable
                      select (x, y, d)).ToList();
        Assert.NotEmpty(closed);
        var (cx, cy, cd) = closed[0];
        game.Loop.Land(cx, cy, cd);
        Assert.Equal(0, m.Read(0x4CF6)); // the way ahead, which script 21 tests before each step
        var open = (from y in Enumerable.Range(0, 16) from x in Enumerable.Range(0, 16)
                    where map.Passage(x, y, Facing.South) == GoldBox.Core.Doors.DoorBarrier.Passable select (x, y)).First();
        game.Loop.Land(open.x, open.y, Facing.South);
        Assert.Equal(1, m.Read(0x4CF6));
        m.Write(0x4BE6, 1);
        Assert.All(closed, s => Assert.Equal(GoldBox.Core.Doors.DoorBarrier.Passable, map.Passage(s.x, s.y, s.d)));
    }
}
