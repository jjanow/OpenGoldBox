using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's ENCMENU <c>tpov_003c:20bd</c>: the loop head's tests PoR's 0x2C3E does not have. The menu's animate flag
/// also needs the 3D flag $4BE6 (:221e) and a loaded PIC set other than 80 (DS:72A4 ≠ 0x50, :2226); the distance text
/// clears the window only in 3D (:223b).
/// </summary>
public class CotabEncounterMenuTests
{
    private sealed class NoData : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    private static (EncounterHost Host, ScriptedEncounterUi Ui, EclMemory Memory) Rig(EclProfile? profile, bool outdoors, byte loadedPicture)
    {
        var m = profile is null ? new EclMemory() : new EclMemory(profile: profile);
        var party = new EclParty();
        var c = new EclCharacter();
        c[EncounterRules.MovementOffset] = 9;
        party.Members.Add(c);
        m.Party = party;
        m.Write(m.Profile.Cells.ViewFlag, (ushort)(outdoors ? 0 : 1));
        m.LoadedPicture = loadedPicture;
        var ui = new ScriptedEncounterUi();
        ui.Choices.Enqueue(0); // combat: one pass
        var host = new EncounterHost(m, new ScriptedEclHost(), ui, new RecordingCombatRunner(), new NoData());
        return (host, ui, m);
    }

    private static EclEncounterMenu Menu(ushort distance, ushort picture) =>
        new(4, distance, picture, 0, [1, 1, 1, 1, 1], ["NEAR", "", "FAR"], 6, 6);

    private static string MenuCall(EncounterHost host, ScriptedEncounterUi ui, ushort distance, ushort picture = 7)
    {
        Assert.Equal((ushort)EncounterResult.Combat, host.EncounterMenu(Menu(distance, picture)));
        return Assert.Single(ui.Calls, s => s.StartsWith("EncounterMenu"));
    }

    [Fact]
    public void Rule_outdoors_neither_clears_nor_animates_and_PIC_80_stops_the_animation()
    {
        Assert.Equal(new EncounterMenuLook(true, true), EncounterRules.CotabMenuLook(outdoors: false, 0x1D));
        Assert.Equal(new EncounterMenuLook(true, true), EncounterRules.CotabMenuLook(outdoors: false, 0xFF));
        Assert.Equal(new EncounterMenuLook(true, false), EncounterRules.CotabMenuLook(outdoors: false, 0x50));
        Assert.Equal(new EncounterMenuLook(false, false), EncounterRules.CotabMenuLook(outdoors: true, 0x1D));
        Assert.Equal(new EncounterMenuLook(false, false), EncounterRules.CotabMenuLook(outdoors: true, 0x50));
    }

    [Fact]
    public void Curse_on_the_overland_prints_over_the_window_and_never_animates()
    {
        var (host, ui, _) = Rig(EclProfiles.Cotab13, outdoors: true, 0x1D);
        Assert.Equal("EncounterMenu CombatWaitFleeParley 2 clear=False animate=False", MenuCall(host, ui, 2));
    }

    [Fact]
    public void Curse_in_3D_with_PIC_80_loaded_clears_but_does_not_animate()
    {
        // A close-up of PIC 80 already up (DS:72A4 = 0x50, DS:8B63 = 1, DS:8B86 = $7EE1 = 255): at distance 0 the
        // encounter draw keeps it (tpov_004c:0580), so the PIC set stays loaded through the menu
        var (host, ui, m) = Rig(EclProfiles.Cotab13, outdoors: false, 0x50);
        EncounterHost.WriteCell(m, EncounterHost.HeadPicture, 255);
        m.CloseUpUp = true;
        m.CloseUpHead = 255;
        Assert.Equal("EncounterMenu CombatWaitFleeParley 0 clear=True animate=False", MenuCall(host, ui, 0, picture: 0x50));
        Assert.Equal(0x50, m.LoadedPicture);
    }

    [Fact]
    public void Curse_in_3D_otherwise_runs_as_PoR()
    {
        var (host, ui, _) = Rig(EclProfiles.Cotab13, outdoors: false, 0x1D);
        Assert.Equal("EncounterMenu CombatWaitFleeParley 0", MenuCall(host, ui, 0));
    }

    [Fact]
    public void PoR_outdoors_and_with_PIC_byte_0x50_keeps_its_clear_and_animate()
    {
        var (host, ui, _) = Rig(null, outdoors: true, 0x50);
        Assert.Equal("EncounterMenu CombatWaitFleeParley 2", MenuCall(host, ui, 2));
    }
}
