using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;
using GoldBox.Core.Shell;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights of Krynn through the ordinary host (<see cref="PorGame"/>, <see cref="AreaLoop"/>) on an imported module with the
/// shipped save's party: walking, the camp and the overland (docs/re/dkk-camp.md).
/// </summary>
public sealed class DkkExploreTests
{
    private static readonly Lazy<string> Module =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);

    /// <summary>A door question fails the test.</summary>
    private sealed class Ui : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => throw new InvalidOperationException("no door menu in Death Knights");
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private sealed class RestUi : ICampRestUi
    {
        public readonly List<int> Learned = [];
        public bool ChooseRestTime(RestTimeMenu menu) => true;
        public bool StopAsked() => false;
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone) { }
        public void Memorised(EclCharacter c, int spell) => Learned.Add(spell);
        public void Scribed(EclCharacter c, int spell) { }
        public void Interrupted() { }
    }

    /// <summary>The shipped party in a game that starts at script <paramref name="script"/> (0: the new game's), after its entry.</summary>
    private static (PorGame Game, ScriptedEclHost Camp) Begun(int script = 0)
    {
        var content = GameModule.OpenContent(Module.Value);
        static byte[]? Read(string n) => DkkData.Open().Find(n) is { } p ? File.ReadAllBytes(p) : null;
        var party = new EclParty();
        var ui = new ScriptedEclHost { AnswerFallback = new Random(1) };
        var player = new PorPlayer(ui,
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new Ui());
        var g = PorGame.CokNewGame(content, PorViewArt.Load(content), party, player, 1);
        bool missing = false;
        foreach (var stem in new DkkSaveGame(Read("SAVGAMA.PTY")!).PartyFileStems)
            DkkSaveGame.Join(g.Vm, party, DkkSaveGame.LoadChar(g.Vm, Read(stem + ".GAM")!, Read(stem + ".WIZ"), Read(stem + ".JNK"),
                Read(stem + ".EFF"), null, ref missing), ref missing);
        party.CurrentIndex = 0;
        if (script != 0)
        {
            g.Memory.Disk = (byte)content.ScriptDisk(script)!.Value;
            g.Memory.Write(0x4BF2, (ushort)script);
            g.Memory.Write(0x4BC3, 33); // the opening's overland square
            g.Memory.Write(0x4BC4, 13);
        }
        g.RunSotsbBegin();
        Assert.Equal(EclStopReason.Exit, g.EntryRun.Reason);
        return (g, ui);
    }

    private static int Minutes(PorGame g)
    {
        int U(int unit) => g.Memory.Read((ushort)(GameClock.First(g.Memory)!.Value + unit));
        return ((U(GameClock.Days) * 24 + U(GameClock.Hours)) * 6 + U(GameClock.TenMinutes)) * 10 + U(GameClock.Minutes);
    }

    private static (int X, int Y, int Facing) At(PorGame g) => (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing);

    private static CampRest Rest(PorGame g)
    {
        var fx = g.OutsideEffects;
        return new CampRest(g.Memory, new CampState(), new CampSpells(g.Kit!.Spells!, CokSpellLists.IsScroll) { Cok = true, Dkk = true },
            g.Rng.Next, (c, e) => fx.RemoveEffect(c, e[0], e), c => fx.RestoreHitPoints(c, 1, false));
    }

    [DkkFact]
    public void The_new_game_opens_in_script_36_and_the_party_walks()
    {
        var (g, _) = Begun();
        Assert.Equal((36, 36, (6, 9, 4)), (g.Vm.CurrentScript, g.Loop.Map!.Id, At(g)));
        int from = Minutes(g);
        g.Loop.Execute(AreaCommand.Forward); // a wall
        Assert.Equal((6, 9, 4), At(g));
        Assert.Equal(from, Minutes(g));
        g.Loop.Execute(AreaCommand.TurnAround);
        for (int i = 0; i < 3; i++)
            g.Loop.Execute(AreaCommand.Forward);
        Assert.Equal((6, 6, 0), At(g));
        Assert.Equal(from + 3, Minutes(g)); // a minute a step
        g.Loop.Execute(AreaCommand.Search);
        g.Loop.Execute(AreaCommand.TurnRight);
        g.Loop.Execute(AreaCommand.Forward);
        Assert.Equal((7, 6, 2), At(g));
        Assert.Equal(from + 13, Minutes(g)); // ten with Search on
    }

    /// <summary>The step refuses a locked or barred face with no door menu (docs/re/dkk-camp.md section 4); no shipped map has one.</summary>
    [DkkFact]
    public void A_locked_face_refuses_without_a_menu()
    {
        var (g, _) = Begun();
        for (int v = 2; v < 4; v++)
        {
            g.Loop.Map!.Planes[3 * 256 + 9 * 16 + 6] = (byte)(v * 0x55); // the square's four faces; the one ahead is a wall
            Assert.Equal((DoorBarrier)v, g.Loop.Map.Passage(6, 9, 4));
            g.Loop.Execute(AreaCommand.Forward); // Ui.ChooseDoorAction throws
            Assert.Equal((6, 9, 4), At(g));
        }
        int maps = 0, doors = 0, locked = 0;
        for (int id = 1; id < 256; id++)
        {
            if (g.Content.MapDisk(id) is not { } disk)
                continue;
            g.Memory.Disk = (byte)disk;
            g.AreaHost.LoadMap(id);
            maps++;
            for (int k = 0; k < 16 * 16 * 4; k++)
            {
                var (x, y, f) = (k & 15, k >> 4 & 15, k >> 8 << 1);
                var p = g.Loop.Map!.Passage(x, y, f);
                locked += p is DoorBarrier.Locked or DoorBarrier.Barred ? 1 : 0;
                doors += p == DoorBarrier.Passable && g.Loop.Map.Wall(x, y, f) != 0 ? 1 : 0;
            }
        }
        Assert.True(maps > 10 && doors > 100, $"{maps} maps, {doors} open faces");
        Assert.Equal(0, locked);
    }

    [DkkFact]
    public void The_camp_memorises_through_encamp()
    {
        var (g, ui) = Begun();
        var spells = new CokCampSpells(g.Kit!.Spells!);
        var rest = Rest(g);
        var shown = new RestUi();
        EclCharacter? who = null;
        int marked = 0, slots = 0;
        ui.OnCamp = () =>
        {
            foreach (var c in g.Memory.Party!.Members)
            {
                for (int i = 0; i < CampSpells.SlotCount(c); i++)
                    c[CampSpells.Memorised + i] = 0; // the shipped party has every slot filled
                if (!spells.HasSlots(c, g.Memory))
                    continue;
                foreach (var row in rest.Spells.List(c, CampSpells.ListKind.SpellBook))
                    if (spells.CanMark(c, g.Memory, row.Spell) && spells.MarkMemorise(c, g.Memory, row.Spell))
                    {
                        (who, marked) = (c, row.Spell);
                        slots = Pending(c);
                        break;
                    }
                if (who is not null)
                    break;
            }
            return rest.RestForPreparation(shown);
        };
        int from = Minutes(g);
        g.Loop.Execute(AreaCommand.Encamp);
        Assert.True(who is not null, string.Join(" | ", g.Memory.Party!.Members.Select(c => $"{c.Name} slots {CampSpells.SlotCount(c)} has {spells.HasSlots(c, g.Memory)} book {rest.Spells.List(c, CampSpells.ListKind.SpellBook).Count}")));
        Assert.True(slots > 0);
        Assert.Contains(marked, shown.Learned);
        Assert.Equal(0, Pending(who!));
        Assert.True(Minutes(g) >= from + 4 * 60, "the base hours and the spell's minutes pass");
    }

    /// <summary>tpov_0057:2045: Alter's Level stores 1 to 5 in area byte 0x1F4.</summary>
    [DkkFact]
    public void Alter_level_sets_the_level_word()
    {
        var (g, _) = Begun();
        for (int i = 0; i < 5; i++)
        {
            g.CokLevel = (DifficultyLevel)i;
            Assert.Equal(i + 1, g.Memory.Read(0x4CF4));
            Assert.Equal((DifficultyLevel)i, g.CokLevel);
        }
    }

    private static int Pending(EclCharacter c) =>
        Enumerable.Range(0, CampSpells.SlotCount(c)).Count(i => c[CampSpells.Memorised + i] > 0x80);

    [DkkFact]
    public void Fix_heals_the_party_through_encamp()
    {
        var (g, ui) = Begun();
        foreach (var c in g.Memory.Party!.Members)
            c.Hp = Math.Max(1, c.HpMax - 4);
        int left = -1;
        var fx = g.OutsideEffects;
        ui.OnCamp = () =>
        {
            var fix = new DkkCampFix(Rest(g), g.Rng.Next) { HealHp = (c, n) => fx.RestoreHitPoints(c, n, false) };
            Assert.True(fix.Allowed);
            bool interrupted = fix.Run(new RestUi());
            left = fix.Missing();
            return interrupted;
        };
        int from = Minutes(g);
        g.Loop.Execute(AreaCommand.Encamp);
        Assert.Equal(0, left);
        Assert.True(Minutes(g) > from);
    }

    /// <summary>Script 17: twelve hours a step, eight ways, and a camp on the way.</summary>
    [DkkFact]
    public void The_party_travels_and_rests_on_the_overland()
    {
        var (g, ui) = Begun(17);
        Assert.Equal((17, 3), (g.Vm.CurrentScript, (int)g.Memory.GameMode));
        (int, int) Square() => (g.Memory.Read(0x4BC3), g.Memory.Read(0x4BC4));
        Assert.Equal((33, 13), Square());
        int from = Minutes(g);
        g.Loop.Execute(AreaCommand.Forward); // the up arrow: north
        Assert.Equal((33, 12), Square());
        Assert.Equal(from + 12 * 60, Minutes(g));
        var rest = Rest(g);
        bool camped = false;
        ui.OnCamp = () =>
        {
            camped = true;
            rest.State.RestTime[CampTime.Hours] = 1;
            return rest.Run(new RestUi());
        };
        from = Minutes(g);
        g.Loop.Execute(AreaCommand.Encamp);
        Assert.True(camped);
        Assert.InRange(Minutes(g) - from, 5, 60);
        Assert.Equal((33, 12), Square());
        g.Loop.Execute(AreaCommand.TravelSouth);
        Assert.Equal((33, 13), Square());

        (g, _) = Begun(17);
        g.Loop.Execute(AreaCommand.TravelWest);
        Assert.Equal((32, 13), Square());
        g.Loop.Execute(AreaCommand.TravelNorthWest);
        Assert.Equal((31, 12), Square());
    }
}
