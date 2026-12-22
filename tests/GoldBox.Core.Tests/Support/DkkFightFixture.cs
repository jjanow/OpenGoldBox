using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dkk;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// A headless DKoK v1.10 fight through the ordinary host: the shipped party of slot A (CHRDATA1-6, loaded as LoadChar joins
/// them) against monsters LOADMON reads from the game folder (<see cref="EncounterHost.LoadMonster"/>), COMBAT starting the
/// fight on DKoK's kit (<see cref="EncounterHost.FightBuilder"/>). Needs <c>GOLDBOX_DKK_DIR</c> (<see cref="DkkData"/>).
/// </summary>
public sealed class DkkFightFixture
{
    public EclMemory Memory { get; }
    public EncounterHost Host { get; }
    public FightKit Kit { get; }
    public TurboPascalRandom Rng { get; }
    public List<EclCharacter> Party { get; } = [];
    public IReadOnlyList<EclCharacter> Monsters => Host.State.Monsters;
    /// <summary>The fight COMBAT built, once it ran.</summary>
    public Fight? Fought { get; private set; }
    /// <summary>Called on the fight before it runs.</summary>
    public Action<Fight>? Starting { get; set; }
    public FightStartArea Area { get; init; } = new()
    {
        ViewMode = 1, PartyX = 8, PartyY = 8, PartyFacing = 0, EclBlock = 16, Map = new AreaMap(new byte[AreaMap.PlanesLength]),
    };

    public DkkFightFixture(uint seed = 1, int distance = 1, params (int Monster, int Count)[] monsters)
    {
        var dir = DkkData.Open();
        Kit = DkkFight.Kit(dir) ?? throw new InvalidOperationException("no DKoK kit in " + DkkData.Dir);
        Rng = new TurboPascalRandom(seed);
        Memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 }, Disk = 1 };
        for (int n = 1; n <= 6; n++)
        {
            var c = new EclCharacter(DkkSaveGame.LoadRecord(File($"CHRDATA{n}.GAM")!, File($"CHRDATA{n}.WIZ")), DkkRecord.Size, CreatureLayout.Dkk);
            if (File($"CHRDATA{n}.JNK") is { } items)
                c.Items.AddRange(CokSaveGame.ReadItems(items));
            if (File($"CHRDATA{n}.EFF") is { } effects)
                c.Effects.AddRange(CokSaveGame.ReadEffects(effects));
            c[CreatureField.IconOrder] = (byte)(n - 1);
            Party.Add(c);
            Memory.Party.Members.Add(c);
        }
        Host = new EncounterHost(Memory, new ScriptedEclHost(), new ScriptedEncounterUi(), new Runner(this), new PorEncounterData(dir));
        Host.FightBuilder = state => Kit.Create(Memory, state, Rng.Next, Area);
        EncounterHost.WriteCell(Memory, FightPlacement.PartySizeCell, (ushort)Party.Count);
        EncounterHost.WriteCell(Memory, FightPlacement.DistanceCell, (ushort)distance);
        EncounterHost.WriteCell(Memory, EncounterHost.MoraleThreshold, 50);
        foreach (var (monster, count) in monsters)
            Host.LoadMonster((ushort)monster, (ushort)count, 0);
    }

    /// <summary>The fight as COMBAT builds it, not run.</summary>
    public Fight Create()
    {
        EncounterHost.StartFight(Memory, Host.State);
        var fight = Host.FightBuilder!(Host.State)!;
        fight.CokUndeadLoaded = Host.CokMonsters.UndeadCount;
        return fight;
    }

    /// <summary>A file of the shipped save slot A, or null.</summary>
    public static byte[]? File(string name) =>
        Directory.EnumerateFiles(DkkData.Dir!, "*", SearchOption.AllDirectories)
            .FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase)) is { } path ? System.IO.File.ReadAllBytes(path) : null;

    private sealed class Runner(DkkFightFixture owner) : ICombatRunner
    {
        public void Fight(EncounterState state) => throw new InvalidOperationException("COMBAT without a fight");
        public void Fight(EncounterState state, Fight fight)
        {
            owner.Fought = fight;
            owner.Starting?.Invoke(fight);
            fight.Run();
        }
        public void Loot(EncounterState state, AfterCombatOutcome outcome) { }
        public void PartyDestroyed(EncounterState state) { }
        public void Shop(EncounterState state) { }
        public void Temple(EncounterState state) { }
    }
}
