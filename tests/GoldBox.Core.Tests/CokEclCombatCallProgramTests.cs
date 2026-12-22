using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's ECL handlers COMBAT <c>tpov_003e:191c</c> and CALL <c>tpov_003e:329b</c> against the program
/// (tools/scripts/cok_ecl_combat_call_oracle.py; callees recorded, not run). CALL's sounds and frame step are the
/// Client's (CokScriptScreenTests).
/// </summary>
public class CokEclCombatCallProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("ecl_combat_call.json");
    private static readonly EclProfile K = EclProfiles.Cok12;

    // PoR's cells of the area words 0x6D8, 0x5C4, 0x582 and 0x594
    private const ushort Shop = EncounterHost.ShopFlag, Temple = EncounterHost.TempleFlag,
        Distance = EncounterHost.Distance, Search = EncounterHost.SearchMode;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/ecl_combat_call.json";
        }
    }

    [OracleFact]
    public void Combat_191c_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("combat").EnumerateArray())
        {
            string at = $"case {n++}: {c}";
            var (host, memory, _, calls, inner) = Rig(I(c, "view"), I(c, "wall"), c.GetProperty("flags"));
            memory.BigPictureCovers = true;
            memory.GameMode = 7;
            host.State.MonstersLoaded = I(c, "loaded") == 1;
            EncounterHost.WriteCell(memory, Shop, I(c, "shop"));
            EncounterHost.WriteCell(memory, Temple, I(c, "temple"));
            EncounterHost.WriteCell(memory, Distance, I(c, "dist"));
            EncounterHost.WriteCell(memory, Search, I(c, "search"));

            bool redrawn = false;
            host.InterfaceRedraw = () => redrawn = true;
            host.Combat();
            if (inner.Calls.Contains("LoadOutdoorPicture"))
                calls.Add($"bigpic {memory.BigPicture}");
            if (redrawn)
                calls.Add("interface");

            // The marker is drawn inside the interface redraw's hook here. After a shop or temple without a view neither
            // runs (EncounterHost.VenueKeepsPicture).
            string[] want = [.. c.GetProperty("calls").EnumerateArray().Select(x => x.GetString()!).Where(x => x is not "marker")];
            Assert.True(want.SequenceEqual(calls), $"{at}\ngot {string.Join(" > ", calls)}");
            AssertFlags(at, c.GetProperty("left"), host, memory);
            Equal(at, I(c, "shopLeft"), EncounterHost.ReadCell(memory, Shop));
            Equal(at, I(c, "templeLeft"), EncounterHost.ReadCell(memory, Temple));
            Equal(at, I(c, "distLeft"), EncounterHost.ReadCell(memory, Distance));
            Equal(at, I(c, "searchLeft"), EncounterHost.ReadCell(memory, Search));
            Equal(at, I(c, "covers"), memory.BigPictureCovers ? 1 : 0);
            Equal(at, I(c, "mode"), memory.GameMode);
        }
        Assert.Equal(72, n);
    }

    [OracleFact]
    public void Call_329b_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int eventRead = I(doc.RootElement, "eventRead"), n = 0;
        foreach (var c in doc.RootElement.GetProperty("call").EnumerateArray())
        {
            string at = $"case {n++}: {c}";
            var (host, memory, ui, _, _) = Rig(I(c, "view"), 5, c.GetProperty("flags"), (byte)eventRead);
            var p = memory.Position;
            (p.X, p.Y, p.Facing) = (5, 5, 0);
            p.WallAhead = 0x77;
            p.EventByte = 0x66;

            host.Call((ushort)I(c, "id"));

            string[] program = [.. c.GetProperty("calls").EnumerateArray().Select(x => x.GetString()!)];
            Equal(at, program.Contains("view") ? 1 : 0, ui.Calls.Count(x => x == "ViewRedrawn"));
            if (program.Contains("step"))
            {
                // the step tpov_004e:1bed, trapped here, has its own oracle (CokEclVmProgramTests.Step_forward_matches_the_program)
                Equal(at, 4, p.Y);
                continue;
            }
            Equal(at, 5, p.Y);
            Equal(at, I(c, "wall"), p.WallAhead);
            Equal(at, I(c, "event"), p.EventByte);
            AssertFlags(at, c.GetProperty("left"), host, memory);
        }
        Assert.Equal(312, n);
    }

    /// <summary>The fight start <c>tpov_005e:1c58</c> frees the PIC set (DS:6DEE, 6E00) and the big picture (DS:6E06).</summary>
    [Fact]
    public void The_fight_start_frees_coks_pictures()
    {
        var memory = new EclMemory(profile: K) { Party = new EclParty(), LoadedPicture = 12, LoadedPictureName = "PIC", BigPicture = 0x79 };
        EncounterHost.StartFight(memory, new EncounterState());
        Assert.Equal((0xFF, "", 0xFF), (memory.LoadedPicture, memory.LoadedPictureName, memory.BigPicture));
    }

    private static (EncounterHost Host, EclMemory Memory, ScriptedEncounterUi Ui, List<string> Calls, ScriptedEclHost Inner) Rig(
        int view, int wall, JsonElement flags, byte events = 0)
    {
        var memory = new EclMemory(profile: K) { Party = new EclParty() };
        memory.Write(K.Cells.ViewFlag, (ushort)view);
        var ui = new ScriptedEncounterUi();
        List<string> calls = [];
        var inner = new ScriptedEclHost();
        var planes = new byte[1024];
        Array.Fill(planes, (byte)(wall * 0x11), 0, 512); // every face the same wall
        Array.Fill(planes, events, 512, 256);
        var host = new EncounterHost(memory, inner, ui, new Runner(calls, inner), new NoMonsters())
        {
            Map = new MapPlanes(planes),
        };
        memory.PictureShown = I(flags, "picture") == 1;
        host.State.SpriteShown = I(flags, "sprite") == 1;
        memory.EncounterSpriteUp = I(flags, "spriteUp") == 1;
        memory.CloseUpUp = I(flags, "closeUp") == 1;
        memory.ViewRedrawFlags = Redraw(flags);
        return (host, memory, ui, calls, inner);
    }

    private static ViewRedraw Redraw(JsonElement f) =>
        (I(f, "f884F") == 1 ? ViewRedraw.Backdrop : 0) | (I(f, "f8850") == 1 ? ViewRedraw.Position : 0)
        | (I(f, "f8852") == 1 ? ViewRedraw.Sky : 0);

    private static void AssertFlags(string at, JsonElement left, EncounterHost host, EclMemory memory)
    {
        Equal(at + " picture", I(left, "picture"), memory.PictureShown ? 1 : 0);
        Equal(at + " sprite", I(left, "sprite"), host.State.SpriteShown ? 1 : 0);
        Equal(at + " spriteUp", I(left, "spriteUp"), memory.EncounterSpriteUp ? 1 : 0);
        Equal(at + " closeUp", I(left, "closeUp"), memory.CloseUpUp ? 1 : 0);
        Equal(at + " redraw", (int)Redraw(left), (int)memory.ViewRedrawFlags);
    }

    private static void Equal(string at, int want, int got) => Assert.True(want == got, $"{at}\nwant {want}, got {got}");

    private static ushort I(JsonElement e, string name) => (ushort)e.GetProperty(name).GetInt32();

    private sealed class NoMonsters : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    /// <summary>The after-combat step shows as its loot screen, or the defeat (no living member).</summary>
    private sealed class Runner(List<string> calls, ScriptedEclHost inner) : ICombatRunner
    {
        private void After()
        {
            calls.Add("after");
            Assert.DoesNotContain("LoadOutdoorPicture", inner.Calls); // the big picture loads after this step
        }

        public void Fight(EncounterState state) => calls.Add("fight");
        public void Loot(EncounterState state, AfterCombatOutcome outcome) => After();
        public void PartyDestroyed(EncounterState state) => After();
        public void Shop(EncounterState state) => calls.Add("shop");
        public void Temple(EncounterState state) => calls.Add("temple");
    }
}
