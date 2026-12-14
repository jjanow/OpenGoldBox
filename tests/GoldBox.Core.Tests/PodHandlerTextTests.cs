using System.Text.RegularExpressions;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's handler unit tpov_007c words its lines with its own strings (s187 lane T): every text piece the handlers name
/// (<see cref="PodText"/>, keyed <c>PodFx.address</c> in <see cref="PodTextCatalog"/>) reads PoD's string from the
/// player's GAME.OVR / GAME.EXE, and the host's calls (<c>tpov_00ec:1b08</c>, <c>:2601</c>, <c>tpov_00e2:0000</c>,
/// <c>:2039</c>) reach the front end with that key, the row and the pause.
/// </summary>
public class PodHandlerTextTests
{
    // The program's strings at each address (v1.10, read by hand from GAME.OVR / the data segment), its spelling kept.
    private static readonly Dictionary<string, string> Expected = new()
    {
        ["ds:4025"] = "is ", ["ds:403b"] = "Healed", ["ds:407c"] = "gains ", ["ds:437f"] = "Silenced",
        ["ds:469d"] = "Slowed", ["ds:488b"] = "POISONED", ["ds:5127"] = "Giant Strength",
        ["tpov_007c:0000"] = "paralyzed by poison", ["tpov_007c:0162"] = "is fighting with snakes",
        ["tpov_007c:05f7"] = "collapses from poison", ["tpov_007c:067d"] = "Gains an item",
        ["tpov_007c:08f5"] = "lost an image", ["tpov_007c:0a05"] = "is coughing", ["tpov_007c:0ac9"] = "is dispelled",
        ["tpov_007c:0ad6"] = "resists dispel evil", ["tpov_007c:0c1c"] = "runs away", ["tpov_007c:0c26"] = "is confused",
        ["tpov_007c:0c32"] = "goes berserk", ["tpov_007c:0c3f"] = "is enraged", ["tpov_007c:0e56"] = "ages",
        ["tpov_007c:0f02"] = "Avoids it", ["tpov_007c:1053"] = "weakened", ["tpov_007c:133b"] = "is turned to stone",
        ["tpov_007c:16a1"] = "is killed", ["tpov_007c:177b"] = "is turned to stone",
        ["tpov_007c:1890"] = "loses intellect", ["tpov_007c:18a0"] = "lost a spell", ["tpov_007c:19ed"] = "gazes...",
        ["tpov_007c:19f6"] = "stares blankly", ["tpov_007c:1c35"] = "goes berserk", ["tpov_007c:1f49"] = "is slain",
        ["tpov_007c:21fc"] = "is terrified", ["tpov_007c:24bf"] = "gets drained",
        ["tpov_007c:24cc"] = "dies from drainning", ["tpov_007c:24e0"] = "collapses from drainning",
        ["tpov_007c:2b6d"] = "gets zapped", ["tpov_007c:2c68"] = "paralyzed", ["tpov_007c:2e72"] = "is beheaded",
    };

    private static string Repo()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "src", "GoldBox.Core", "Game")))
                return d.FullName;
        throw new DirectoryNotFoundException("repo root");
    }

    /// <summary>Every piece the handler unit's sources name (T("…"), split at '+').</summary>
    private static SortedSet<string> SourcePieces()
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.GetFiles(Path.Combine(Repo(), "src", "GoldBox.Core", "Game"), "PodEffects*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "T\\(\"([^\"]+)\"\\)"))
                foreach (var p in m.Groups[1].Value.Split('+'))
                    set.Add(p);
        return set;
    }

    [Fact]
    public void Every_piece_the_handlers_name_is_in_the_catalogue()
    {
        var pieces = SourcePieces();
        Assert.Equal(Expected.Keys.Order(StringComparer.Ordinal), pieces);
        foreach (var p in pieces)
            Assert.True(PodTextCatalog.Overlay.ContainsKey(PodEffectTexts.Key(p)) || PodTextCatalog.Image.ContainsKey(PodEffectTexts.Key(p)), p);
    }

    [PodFact]
    public void The_pieces_read_the_programs_strings()
    {
        var texts = PodProgram.Open(PodData.Dir!)!.Texts();
        foreach (var (piece, want) in Expected)
            Assert.Equal(want, texts[PodEffectTexts.Key(piece)]);
        // the other PoD lines on the same paths: 62b4's, the healed words tpov_00ec:296e, the AI's tpov_0062 / tpov_00a1
        Assert.Equal("gates in", texts["EffectMsg.PodGatesIn"]);
        Assert.Equal("summons is not answered", texts["EffectMsg.PodNotAnswered"]);
        Assert.Equal("is fully healed", texts["CombatMsg.FullyHealed"]);
        Assert.Equal("is partially healed", texts["CombatMsg.PartiallyHealed"]);
        Assert.Equal("turns undead...", texts["CombatMsg.TurnsUndead"]); // tpov_00a1:10d8's three lines
        Assert.Equal("Is destroyed", texts["CombatMsg.IsDestroyed"]);
        Assert.Equal("Nothing Happens...", texts["CombatMsg.NothingHappens"]);
        Assert.Equal(0x9AC5 + 0x0000, PodTextCatalog.Overlay["CombatMsg.FleesInPanic"]); // tpov_0062 CS:0000
        Assert.Equal(0x9AC5 + 0x11CA, PodTextCatalog.Overlay["CombatMsg.ForcedToFlee"]);
        Assert.Equal(0x9AC5 + 0x11DC, PodTextCatalog.Overlay["CombatMsg.Surrenders"]);
        Assert.Equal(0x9AC5 + 0x10BE, PodTextCatalog.Overlay["CombatMsg.AiMagicOn"]);
        Assert.Equal(0x9AC5 + 0x10C7, PodTextCatalog.Overlay["CombatMsg.AiMagicOff"]);
        Assert.Equal(0x1E642 + 0x24BE, PodTextCatalog.Overlay["CombatMsg.BeginsCasting"]); // tpov_00a1 CS:24BE
        Assert.Equal(0x1E642 + 0x3D6A, PodTextCatalog.Overlay["CombatMsg.GodsIntervene"]);
    }

    [Fact]
    public void A_text_key_joins_its_pieces()
    {
        Assert.Equal("PodFx.ds:4025+PodFx.ds:437f", new PodText("ds:4025+ds:437f").CatalogueKey);
        Assert.Equal("PodFx.tpov_007c:1890", new PodText("tpov_007c:1890").CatalogueKey);
    }

    private static EclCharacter Creature()
    {
        var r = new byte[0x1FE];
        r[0x151 + 2] = 2;
        r[0xB2] = 20;
        r[0x1FC] = 20;
        r[0x1EE] = 1;
        for (int i = 0; i < 5; i++)
            r[0x132 + i] = 19;
        return new EclCharacter(r, 0x1FE, CreatureLayout.Pod);
    }

    private static (EffectHandlers Fx, List<(EffectEvent E, string? Text, string? Status, int Row, bool Pause)> Seen) Engine(
        EclCharacter other, PodCombat? record = null)
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        var unit = fx.UsePodEngine();
        unit.Mode = 5;
        unit.CombatOf = _ => record ?? new PodCombat(new byte[0x16]) { Target = other };
        fx.PodUseFightState(new FightState());
        var seen = new List<(EffectEvent, string?, string?, int, bool)>();
        fx.Event += (_, e) => seen.Add((e, fx.EffectText, fx.StatusText, fx.EffectRow, fx.EffectPause));
        return (fx, seen);
    }

    [Fact]
    public void Feeblemind_says_its_two_lines_tpov_00ec_1b08()
    {
        var c = Creature();
        var rec = new PodCombat(new byte[0x16]);
        rec.Bytes[0] = 5; // casting spell 5
        var (fx, seen) = Engine(c, rec);
        fx.PodRun(0x44, c, null, false); // PoD tpov_007c:18ad
        var lines = seen.Where(s => s.E == EffectEvent.HandlerLine).ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal(("PodFx.tpov_007c:1890", 10, true), (lines[0].Text, lines[0].Row, lines[0].Pause));
        Assert.Equal(("PodFx.tpov_007c:18a0", 12, true), (lines[1].Text, lines[1].Row, lines[1].Pause));
    }

    [Fact]
    public void A_combat_line_carries_the_handlers_text_tpov_00e2_0000()
    {
        var other = Creature();
        var (fx, seen) = Engine(other);
        fx.PodRun(0x41, Creature(), null, false); // PoD tpov_007c:178e: the other fails its save, status 7
        var line = Assert.Single(seen, s => s.E == EffectEvent.Stoned);
        Assert.Equal("PodFx.tpov_007c:177b", line.Status);
        Assert.Null(line.Text); // not the effect message's path
        Assert.Null(fx.StatusText);
    }

    [Fact]
    public void The_snakes_effect_message_tpov_00ec_2601()
    {
        var c = Creature();
        var (fx, seen) = Engine(c);
        fx.PodRun(3, c, [3, 0, 0, 0x50, 0], false); // PoD tpov_007c:017a
        var msg = Assert.Single(seen, s => s.E == EffectEvent.EffectGained);
        Assert.Equal("PodFx.tpov_007c:0162", msg.Text);
    }

    [Fact]
    public void Turn_undeads_lines_reach_the_front_end()
    {
        var calls = new PodTurnCalls(null!, _ => 0); // Line reads nothing of the fight
        var seen = new List<FightNotice>();
        calls.Noticed = (n, _) => seen.Add(n);
        calls.Line(null, PodTurnLine.Turns);
        calls.Line(null, PodTurnLine.Destroyed);
        calls.Line(null, PodTurnLine.NothingHappens);
        Assert.Equal([FightNotice.TurnsUndead, FightNotice.Destroyed, FightNotice.NothingHappens], seen);
    }

    [Fact]
    public void A_heal_that_healed_says_so_tpov_00ec_296e()
    {
        var c = Creature();
        c[0x1FC] = 19; // below the maximum 0xB2 = 20
        var (fx, seen) = Engine(c);
        fx.PodRecalcs = new PodRecalc(new byte[0x10000]);
        fx.PodRun(0x3E, c, [0x3E, 0, 0, 0, 0], false); // PoD tpov_007c:161f: heal 1d1, its message when it healed
        Assert.Equal(20, c[0x1FC]);
        Assert.Single(seen, s => s.E == EffectEvent.Healed);
    }
}
