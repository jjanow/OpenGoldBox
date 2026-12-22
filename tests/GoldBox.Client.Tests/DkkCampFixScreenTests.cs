using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>The camp menu's FIX on Death Knights of Krynn: its own rule (<see cref="VenueScreens.DkkFixRules"/>, docs/re/dkk-camp.md section 3).</summary>
public sealed class DkkCampFixScreenTests
{
    private static EclCharacter Member(string name, int hp, int max)
    {
        var r = new byte[CreatureLayout.Dkk.RecordSize];
        DkkRecord.SetCaster(r, true);
        var c = new EclCharacter(r, r.Length, CreatureLayout.Dkk) { Name = name };
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Abilities + 2] = 18;
        c.HpMax = max;
        c.Hp = hp;
        return c;
    }

    private static CampContext Camp(List<PlayerRequest> asked, params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = p };
        var fx = new EffectHandlers(_ => 0) { List = () => p.Members, CurrentCharacter = () => p.Current, Cotab = true, Cok = true, Dkk = true };
        var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false) { Cok = true, Dkk = true };
        var state = new CampState();
        var t = new TradeContext
        {
            Dialog = new Dialog(r =>
            {
                asked.Add(r);
                return null;
            }, new TextWindow()),
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
        };
        return new CampContext
        {
            Trade = t,
            State = state,
            Spells = spells,
            Rest = new CampRest(memory, state, spells, _ => 0, (c, e) => fx.RemoveEffect(c, e[0], e), c => fx.RestoreHitPoints(c, 1, false)),
            Memory = memory,
            Effects = fx,
            DkkRandom = n => (ushort)(n - 1), // d8s roll 8
        };
    }

    [Fact]
    public void Fix_runs_death_knights_rule_and_spends_the_blindness_cure_on_the_blind_member()
    {
        var cleric = Member("CLERIC", 10, 10);
        cleric[CreatureField.ClericSlots] = 2;     // level 1: 2d8
        cleric[CreatureField.ClericSlots + 2] = 1; // level 3: one Cure Blindness
        var hurt = Member("HURT", 1, 300);
        hurt.Effects.Add([DkkCampFix.Blind, 0, 0, 0, 0, 0, 0, 0, 0]);
        var c = Camp([], cleric, hurt);
        Assert.True(CampCare.FixOffered(c));
        Assert.False(CampCare.Fix(c));
        Assert.Equal(17, hurt.Hp);
        Assert.False(hurt.HasEffect(DkkCampFix.Blind));
    }

    [Fact]
    public void Fix_does_nothing_where_magic_is_forbidden()
    {
        var cleric = Member("CLERIC", 10, 10);
        cleric[CreatureField.ClericSlots] = 2;
        var hurt = Member("HURT", 1, 30);
        var c = Camp([], cleric, hurt);
        c.Memory.StoreRaw(CampSpells.NoMagicCell(c.Memory), 1);
        Assert.False(CampCare.Fix(c));
        Assert.Equal(1, hurt.Hp);
    }
}
