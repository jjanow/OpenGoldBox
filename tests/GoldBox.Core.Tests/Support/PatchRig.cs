using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Patches;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// One script of a game, with or without its repairs, run headless from any address: the scripted host answers, the
/// cells are set by the test (<see cref="ScriptPatches"/>).
/// </summary>
public sealed class PatchRig
{
    public EclMemory Memory { get; }
    public EclVm Vm { get; }
    public ScriptedEclHost Host { get; } = new();
    public EclProfile Profile { get; }
    private readonly byte[] _block;
    private readonly int _script;

    /// <param name="original">The game's own block, prefix included.</param>
    /// <param name="only">Only this repair, or null for all of the script's.</param>
    public PatchRig(EclProfile profile, string game, int script, byte[] original, bool repaired, string? only = null)
    {
        Profile = profile;
        _script = script;
        var patches = ScriptPatches.For(game, PatchTarget.Script, script).Where(p => only is null || p.Id == only).ToList();
        _block = repaired ? ScriptPatches.Apply(patches, original, profile.ScriptPrefix, profile.ScriptBase, profile.ScriptAreaSize) : [.. original];
        if (repaired && ReferenceEquals(_block, original))
            throw new InvalidOperationException($"no repair of {game} script {script} fits");
        Memory = new EclMemory(profile: profile);
        Vm = new EclVm(Memory, Host, profile);
        Vm.LoadScriptBlock(_block, script, 1);
    }

    public ushort this[int address]
    {
        get => Memory.Read((ushort)address);
        set => Memory.Write((ushort)address, value);
    }

    /// <summary>Runs from <paramref name="address"/>: the search vector is pointed there for the run.</summary>
    public EclRunResult RunAt(int address, int maxSteps = 5000)
    {
        int at = Profile.ScriptPrefix + 4 + 2;
        _block[at] = (byte)address;
        _block[at + 1] = (byte)(address >> 8);
        var cells = Memory.ScriptArea;
        cells[4 + 2] = (byte)address;
        cells[4 + 3] = (byte)(address >> 8);
        Vm.ReadVectors();
        return Vm.RunVector(1, maxSteps);
    }

    public bool Called(string start) => Host.Calls.Any(c => c.StartsWith(start, StringComparison.Ordinal));
}
