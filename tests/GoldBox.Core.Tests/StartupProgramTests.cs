using System.Text.Json;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The game start-up 0xE600 against the program itself: the private fixture <c>program-v1.3/startup.json</c>
/// (<c>tools/scripts/por_startup_oracle.py</c>) runs it with every outside call trapped and logged and the DS bytes
/// poisoned first. The play state it sets must be the engine's new-game state: the VM zones and the map buffer zeroed
/// (a fresh <see cref="EclMemory"/>), the square 15,1 facing west (<see cref="PorGame.NewGameX"/> …), the door flags
/// all set (<see cref="DoorMenuFlags"/>), view mode and previous view mode 1, speed 1, typing on, the area map off, the
/// marker counter 0, both picture flags on (the $49FF value 3 of the new game), the item-list top DS:6B29 = 1, and
/// the start-up's backdrop bytes DS:6F68 / 6F69 = 0xDB / 0xE8 (each script init replaces them, so the ground rule
/// reads 0xDB as "else": 6). Also its loads, in order: the 8X8D tile blocks, the two SQRPACI sheets, the 13 icon
/// slots, then ITEMS.
/// </summary>
public class StartupProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "startup.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/startup.json";
        }
    }

    [OracleFact]
    public void Startup_sets_the_new_game_state()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var set = root.GetProperty("changed").EnumerateArray().ToDictionary(e => e[0].GetInt32(), e => e[1].GetInt32());
        int B(int ds) => set.TryGetValue(ds, out var v) ? v : throw new Xunit.Sdk.XunitException($"DS:{ds:X4} not set by 0xE600");
        foreach (var z in root.GetProperty("zoneSums").EnumerateObject())
            Assert.True(z.Value.GetInt32() == 0, $"zone {z.Name} not zeroed");
        var m = new EclMemory();
        Assert.True(m.Cells4900.ToArray().All(v => v == 0) && m.Cells6B00.ToArray().All(v => v == 0) && m.Cells9700.ToArray().All(v => v == 0));
        Assert.Equal((PorGame.NewGameX, PorGame.NewGameY, PorGame.NewGameFacing), (B(0x6AAD), B(0x6AAE), B(0x6AAF)));
        var flags = new DoorMenuFlags();
        Assert.Equal((flags.Bash, flags.Pick, flags.Knock), (B(0x6DDE) != 0, B(0x6DDF) != 0, B(0x6DE0) != 0));
        Assert.Equal(m.ViewMode, B(0x49FA));
        Assert.Equal(m.PreviousViewMode, B(0x49F9));
        Assert.Equal(m.GameSpeed, B(0x49E2));
        Assert.Equal(m.TypesText, B(0x4A00) != 0);
        Assert.Equal(m.AreaMapShown, B(0x6AAC) != 0);
        Assert.Equal(m.MarkerCounter, B(0x6DDC));
        Assert.Equal(3, B(0x49F5) | B(0x49F6) << 1); // PorGame.NewGameState: $49FF := 3 (both picture kinds on)
        Assert.Equal(1, B(0x6B29));
        Assert.Equal((0xDB, 0xE8), (B(0x6F68), B(0x6F69)));
        Assert.Equal(6, BackdropRule.Ground(0xDB));
        Assert.Equal(0, B(0x49FF)); // the party-destroyed flag cleared
        // The wall-set words DS:6AAE + 4k (set) / DS:6AB0 + 4k (slot) of slots 1..3 (0xE926–0xE963): the engine's
        // start-up cache, which the party menu's Save before Begin writes (PorGame.UnstartedSave, 0x1FE70).
        int W(int ds) => B(ds) | B(ds + 1) << 8;
        var cache = new WallSetCache();
        for (int k = 1; k <= 3; k++)
            Assert.Equal((cache.Set(k), cache.Slot(k)), ((ushort)W(0x6AAE + 4 * k), (ushort)W(0x6AB0 + 4 * k)));
        var order = root.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()).Where(n => n is "tiles" or "picture" or "icon" or "blockread").ToList();
        Assert.Equal(["tiles", "tiles", "picture", "picture", .. Enumerable.Repeat("icon", 13), "blockread"], order);
    }
}
