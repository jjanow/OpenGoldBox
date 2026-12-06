namespace GoldBox.Client.Tests;

/// <summary>
/// --combat-seed N (docs/re/cotab-start-menu.md, the demo's fight with one seed): RandSeed := N at every ECL COMBAT,
/// the Client's side of tools/dosbox/seedprobe_cotab.s. Absent: the generator is left alone.
/// </summary>
public class CombatSeedOptionTests
{
    [Fact]
    public void Parses_the_combat_seed_and_leaves_it_null_by_default()
    {
        var o = ClientOptions.Parse(["--seed", "0", "--combat-seed", "12345"]);
        Assert.Equal(0u, o.Seed);
        Assert.Equal(12345u, o.CombatSeed);
        Assert.Null(ClientOptions.Parse([]).CombatSeed);
    }
}
