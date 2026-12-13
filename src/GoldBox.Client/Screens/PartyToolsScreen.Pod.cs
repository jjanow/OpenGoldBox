using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

// Pools of Darkness's party tools (docs/party-tools.md section 6c): each tool repeats PoD's own routine through
// PodPartyTools: LEVEL UP PoD's training tpov_0075:4638, FIX STATS and every tool's after-step the stat
// tpov_00ec:0ebf and class tpov_0102:02f5 recalculations, ENCAMP-FIX the heal tpov_00e2:212c, FIX DRAIN Restoration
// tpov_00bb:4eb8. RACE HACK, INVENTORY COPY and AUTO-AMMO go through PartyTools with PoD's codes.
public sealed partial class PartyToolsContext
{
    /// <summary>A Pools of Darkness game: the tools run PoD's routines (<see cref="PodPartyTools"/>).</summary>
    public bool Pod { get; init; }
    /// <summary>PoD's recalculations (the folder's program or the module's rules files); null: FIX STATS and LEVEL UP
    /// off, the record kept after a tool.</summary>
    public PodRecalc? PodRecalcs { get; init; }
    /// <summary>PoD's training on the same segment (LEVEL UP, FIX DRAIN's experience); null: both off.</summary>
    public PodTraining? PodHall { get; init; }
    /// <summary>The signed global byte 0x1B the stat recalculation adds to the movement.</summary>
    public Func<sbyte> PodPartyModifier { get; init; } = () => 0;

    /// <summary>The context of a running PoD game (<see cref="GoldBox.Data.Pod.PodGame"/>): its party, its
    /// recalculations (<see cref="GoldBox.Data.Pod.PodGame.Recalc"/>) and the training on the content's segment.</summary>
    public static PartyToolsContext ForPod(GoldBox.Data.Pod.PodGame game, ClientSettings settings, Play.RaceHackStore races,
        Func<int, string?>? spellName = null) => new()
    {
        Party = () => game.Memory.Party,
        Settings = settings,
        Random = n => n == 0 ? (ushort)0 : game.Rng.Next(n),
        SpellName = spellName ?? (_ => null),
        Races = races,
        Pod = true,
        PodRecalcs = game.Recalc,
        PodHall = game.Recalc is null ? null : GoldBox.Data.Pod.PodProgram.TrainingFor(game.Content),
        PodPartyModifier = () => (sbyte)game.Memory.PodGlobals[0x1B],
    };
}

public sealed partial class PartyToolsScreen
{
    /// <summary>A known-spell byte: PoD's 0xB2 + id for ids 1..0x7E (the layout's slot ends at 0x75, PoD's magic-user
    /// spells go on to 0x7E), the layout's field elsewhere.</summary>
    private void SetKnown(EclCharacter c, int spell, byte value)
    {
        if (_x.Pod)
            c.Record[0xB2 + spell] = value;
        else
            c[CreatureField.SpellsKnown + spell] = value;
    }

    private bool PodLevelUpOn => _x.Pod && _x.PodRecalcs is not null && _x.PodHall is not null;

    private bool PodFixDrainOn => _x.PodRecalcs is not null && _x.PodHall is not null;

    /// <summary>The after-tool recalculation on PoD (stat, class, stat: <see cref="PodPartyTools.Recalculate"/>); true
    /// when this is a PoD game (with no tables the record is kept as it is).</summary>
    private bool PodRecalc(EclCharacter c)
    {
        if (!_x.Pod)
            return false;
        if (_x.PodRecalcs is { } r)
            PodPartyTools.Recalculate(c, r, _x.PodPartyModifier());
        return true;
    }

    private int PodLevelUp(EclCharacter c, Func<IReadOnlyList<int>, int> learn) =>
        _x.PodHall is { } tr && _x.PodRecalcs is { } r
            ? PodPartyTools.LevelUp(c, tr, r, m => _x.Random((ushort)m), learn, _x.PodPartyModifier())
            : 0;

    /// <summary>ENCAMP-FIX (and FIX DRAIN when on) on PoD: Restoration while drained, the heal one point at a time.</summary>
    private void PodEncampFix()
    {
        int healed = 0, restored = 0;
        foreach (var c in Members)
        {
            if (FixDrainOn && _x.PodHall is { } tr && _x.PodRecalcs is { } r)
                restored += PodPartyTools.FixDrain(c, tr, r, _x.PodPartyModifier());
            healed += PodPartyTools.EncampFix(c);
            Recalc(c);
        }
        _note = restored > 0 ? $"{healed} HP HEALED, {restored} LEVELS RESTORED." : $"{healed} HP HEALED.";
    }
}
