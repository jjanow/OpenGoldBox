namespace GoldBox.Core.Game;

public sealed partial class Fight
{
    /// <summary>DKoK's aim for the computer (PodAim.Dkk.cs), set by a Death Knights kit; null on the others.</summary>
    public PodAim? DkkAim { get; set; }
}

public sealed partial class FightKit
{
    /// <summary>DKoK's area shapes, DS:063C..0654 (<see cref="PodAim.AreaShape"/>). Null on another kit.</summary>
    public byte[]? DkkAreaShape { get; init; }

    /// <summary>
    /// The computer's aim on a Death Knights fight: the target search is <see cref="MonsterAi.AcquireTarget"/>
    /// (<c>tpov_0089:3cac</c>), the area list and the sight line the fight's combat map (<c>tpov_00fd:08d6</c>, <c>:03ec</c>),
    /// the range and casting level the spell unit's.
    /// </summary>
    /// <remarks><paramref name="spells"/>: the spell unit when the fight's own is a stand-in (oracle tests).</remarks>
    internal void WireDkkAim(Fight fight, CombatMap map, FightSpells? spells = null)
    {
        fight.DkkAim = new PodAim(fight, Spells)
        {
            AreaShape = DkkAreaShape,
            RangeSeam = s => (spells ?? fight.Spells) is FightSpells fs && fight.State.Current is { } c ? (byte)fs.Range(fight, c, s) : (byte)1,
            CastLevelSeam = s => (spells ?? fight.Spells) is FightSpells fs ? (byte)fs.CasterLevel(s) : (byte)0,
            AreaSeam = (x, y, radius, size) =>
            {
                map.BuildTargetList(x, y, radius, 255, size);
                return map.TargetCreatures();
            },
            SightSeam = (x, y, tx, ty, range) => map.WalkLine(x, y, ref tx, ref ty, ref range),
            SearchSeam = (c, range, own) => MonsterAi.AcquireTarget(fight, c, range, false, true, own),
            GlobalByte21 = () => (byte)fight.Memory.Read(DkkViewCell),
        };
    }

    /// <summary>DS:8C2D + 0xE6 = $4BE6.</summary>
    private const ushort DkkViewCell = 0x4BE6;
}
