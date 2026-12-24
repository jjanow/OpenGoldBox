using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Gtsf;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>A Gateway game on the player's files with the six characters the game ships (needs <see cref="GtsfData"/>).</summary>
public static class GtsfGame
{
    public static readonly string[] Shipped = ["ERSWELL", "FE'THOS", "GULAIL", "KAUNAS", "KLAIPEDA", "VILNIA"];

    private static readonly Lazy<CotabProgram> Tables =
        new(() => CotabProgram.FromGateway(GtsfProgram.Open(GtsfData.Open())!, GtsfData.Open().ItemTypes()));

    public static byte[]? File(string name) =>
        System.IO.File.Exists(Path.Combine(GtsfData.Dir!, name)) ? System.IO.File.ReadAllBytes(Path.Combine(GtsfData.Dir!, name)) : null;

    /// <summary>A new game with the shipped party (disk 2) and its fight kit.</summary>
    public static (PorGame Game, FightKit Kit) New(ICombatRunner? runner = null, uint seed = 1, byte disk = 2)
    {
        var content = GtsfData.Open();
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, runner ?? new RecordingCombatRunner(), null,
            ConfigureVm: vm => CotabVmHooks.Attach(vm, Tables.Value));
        var g = PorGame.CotabNewGame(content, PorViewArt.Load(content), new EclParty(), player, seed, CotabStartState.StartUp);
        var party = new EclParty();
        bool missing = false;
        foreach (var stem in Shipped)
            CotabSaveGame.Join(party, CotabSaveGame.LoadChar(g.Vm, File(stem + ".GUY")!, File(stem + ".SWG"), File(stem + ".FX"), ref missing));
        g.SetCotabParty(party);
        g.Memory.Disk = disk;
        g.Encounter.ClearMonsters();
        return (g, g.Kit!);
    }

    public static FightStartArea Area(PorGame g) =>
        PorFight.Area(g.Memory, (g.Encounter.Map as MapPlanes)?.Planes, g.Vm.CurrentScript);
}
