using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Pod;

/// <summary>
/// The Dark Queen of Krynn on Pools' host: her program is Pools' written over in C, with the same script machine, area loop and
/// screens, so she runs in <see cref="PodGame"/> and not in the Krynn games' PorGame. What differs in the host is here: the
/// files a creature and a saved game are read from. <see cref="IsDqk"/> picks it everywhere else.
/// </summary>
public sealed partial class PodGame
{
    /// <summary>This game is The Dark Queen of Krynn. Test it before a rule or a place only Pools has.</summary>
    public bool IsDqk => Content.Game == GameProfiles.Dqk;

    /// <summary>The saved game's word DS:CA05 (the program touches it only where it writes and reads saved games), kept from a load to the next save.</summary>
    private ushort _dqkWord1035;

    private FightKit? DqkKit()
    {
        try
        {
            return DqkFight.Kit(Content);
        }
        catch (RulesTablesException)
        {
            return null;
        }
    }

    /// <summary>MONCHA.GLB's creature (0x35CA9 the monster loader, 0x359E6 the NPC's) with its items and effects, or null when there is no
    /// such block.</summary>
    internal EclCharacter? DqkCreature(int id)
    {
        if (Content.Monster(1, id) is not { } m)
            return null;
        var c = DqkRecord.MonsterFromFile([.. m.Record, 0, 0]);
        if (c is null)
            return null;
        c.Items.AddRange(m.Items.Select(i => DqkRecord.ItemFromFile(DqkRecord.TemplateToFile(i))));
        c.Effects.AddRange(m.Effects.Select(e => (byte[])e.Clone()));
        return c;
    }

    /// <summary>What Dark Queen's recalculations ask the game: under water (b20f + 0x3C, VM byte $003C), and an item's effect ended when the class pass takes it off.</summary>
    private void WireDqkRecalc(Core.Game.PodRecalc recalc)
    {
        recalc.UnderWater = () => Memory.PodGlobals[0x3B] != 0;
        recalc.ItemOff = (c, item) => PodHostScreens.DqkItemTakenOff(this, c, item);
    }

    /// <summary>A saved game's bytes (SAVGAMx.QSV) into the memory, with its map and vault.</summary>
    private void LoadDqk(DqkSave s, byte[]? vault, char? letter)
    {
        var m = Memory;
        s.GlobalBytes.CopyTo(m.PodGlobals);
        m.ForgetWideHpBytes();
        m.Position.X = s.Position[0];
        m.Position.Y = s.Position[1];
        m.Position.Facing = s.Position[2];
        m.Position.WallAhead = s.Position[3];
        m.Position.EventByte = s.Position[4];
        m.PreviousGameMode = (byte)s.PreviousMode;
        m.GameMode = (byte)s.Mode;
        m.PodWallSet = s.WallSet;
        _dqkWord1035 = s.Word1035;
        var party = new EclParty();
        party.Members.AddRange(s.Members);
        foreach (var c in party.Members)
            Recalc?.Stat(c, PartyModifier); // the slots and class values are left as saved, as the program's load does
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1;
        m.Party = party;
        Slot = letter;
        VaultFile = vault;
        Load3DMap(m.PodGlobals[0x12]);
        Loaded = true;
        Loads++;
    }

    private void LoadDqkEngineSave(EngineSaveDocument save)
    {
        LoadDqk(DqkEngineSave.ToSave(save), DqkVaultBytes(save), save.Dqk?.Slot is { Length: 1 } l ? l[0] : null);
        SavedHitPoints.Restore(save, Memory.Party?.Members);
        Qol?.Restore(save);
    }

    private static byte[]? DqkVaultBytes(EngineSaveDocument save) =>
        DqkEngineSave.ToOriginalFiles(save, 'A').FirstOrDefault(f => f.Name == DqkVault.FileName('A')).Bytes;

    private EngineSaveDocument SaveDqk(char letter)
    {
        var m = Memory;
        var p = m.Position;
        var file = new DqkSave
        {
            GlobalBytes = m.PodGlobals.ToArray(),
            Position = [p.X, p.Y, p.Facing, p.WallAhead, p.EventByte],
            PreviousMode = m.PreviousGameMode,
            Mode = m.GameMode,
            WallSet = (ushort)m.PodWallSet,
            Word1035 = _dqkWord1035,
            Members = m.Party?.Members ?? [],
        }.Write();
        return SavedHitPoints.Attach(DqkEngineSave.FromOriginal(file, VaultFile, PorEngineSave.Identity(Content), letter,
            new SourceRef { Container = DqkEngineSave.FileName(letter) }), m.Party?.Members);
    }

    /// <summary>A new game with <paramref name="party"/> (null: nobody yet) as the start menu leaves it: Pools' reset (<see cref="PodStart"/>)
    /// with her byte 0x38 of 0 and the three moons full (globals 0x1F9..0x1FB = 2; 0x37DE1). The program's reset between two games
    /// (0x3819C) forgets the moons, so its second game of a sitting has none: ours sets them always. The area loop then starts script
    /// 4.</summary>
    public void NewDqk(EclParty? party = null)
    {
        PodStart.Apply(Vm, PodStartKind.Reset);
        Memory.PodGlobals[0x38] = 0;
        for (int robe = 1; robe <= 3; robe++)
            Memory.PodGlobals[DqkCamp.MoonGlobal + robe] = 2;
        DifficultyRule.Pod(Memory).Set(ModuleFeatures.Of(Content).DefaultLevel);
        if (party is null)
            return;
        Memory.Party = party;
        Memory.PodGlobals[0x1F] = (byte)party.Members.Count;
    }
}
