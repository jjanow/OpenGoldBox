using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>Dark Queen's training hall on <see cref="PodStartMenuHost"/>: Train by the hall's classes, the knight's next order, Modify, Create and the roster, and
/// Death Knights' characters.</summary>
[Collection("PodHostScreens")]
public sealed class DqkHallTests
{
    private readonly TempFolder _folder = new();

    private (PodGame G, PodStartMenuWiringTests.KeyPlayer P, PodStartMenuHost H, DqkRosterFolder Roster) Hall(Func<PodStartFiles, PodStartFiles>? with = null)
    {
        var p = new PodStartMenuWiringTests.KeyPlayer();
        var g = new PodGame(GameModule.OpenContent(TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (f, o) => DqkImporter.Import(f, o)).Dir), p, 1);
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        var roster = new DqkRosterFolder(_folder.Path);
        var files = new PodStartFiles(roster);
        return (g, p, new PodStartMenuHost(g, with?.Invoke(files) ?? files, null), roster);
    }

    private static void Xp(EclCharacter c, int xp) => BitConverter.GetBytes(xp).CopyTo(c.Record, 0x44);

    private static int Levels(EclCharacter c) => Enumerable.Range(0, 7).Sum(k => c.Record[DqkRecord.Levels + k]);

    private static void Pick(PodGame g, Func<EclCharacter, bool> who) => g.Memory.Party!.CurrentIndex = g.Memory.Party.Members.FindIndex(c => who(c));

    [DqkFact]
    public void Train_raises_a_level_the_hall_teaches_and_refuses_the_others()
    {
        var (g, p, h, _) = Hall();
        Pick(g, c => c.Record[DqkRecord.Levels + 1] != 0);
        var c = g.Memory.Party!.Current!;
        Xp(c, 9_000_000);
        int before = Levels(c), hp = c.HpMax;
        g.Memory.PodGlobals[PodStartMenu.TrainGlobal] = 1; // mages only
        void Keys()
        {
            p.KeyAnswers.Clear();
            for (int i = 0; i < 4; i++)
                p.KeyAnswers.Enqueue((0, false));
        }
        Keys();
        h.Run(PodMenuEntry.Train);
        Assert.Equal(before, Levels(c));
        Assert.Single(p.BottomLines);
        g.Memory.PodGlobals[PodStartMenu.TrainGlobal] = 0x40; // knights
        Keys();
        h.Run(PodMenuEntry.Train);
        Assert.Equal(before + 1, Levels(c));
        Assert.True(c.HpMax > hp);
    }

    /// <summary>IGNORE RACE LIMITS at the hall: a class at its race's limit (0x3F5F6) is refused, and rises with the option on.</summary>
    [DqkFact]
    public void The_race_limit_stops_training_unless_the_option_is_on()
    {
        var (g, p, h, _) = Hall();
        var training = g.Recalc!.Training();
        var limited = (from m in g.Memory.Party!.Members
                       from k in Enumerable.Range(0, 7)
                       where m.Record[DqkRecord.Levels + k] != 0 && k != 1 && m.Record[DqkRecord.Race] != 6
                       select (m, k)).First(x => Enumerable.Range(1, 39).Any(l => training.Limited(x.m.Record, x.k, (byte)l)));
        var (c, cls) = limited;
        int limit = Enumerable.Range(1, 39).First(l => training.Limited(c.Record, cls, (byte)l));
        Array.Clear(c.Record, DqkRecord.Levels, 7);
        c.Record[DqkRecord.Levels + cls] = (byte)limit;
        Pick(g, m => m == c);
        Xp(c, 90_000_000);
        g.Memory.PodGlobals[PodStartMenu.TrainGlobal] = 0xFF;
        void Train()
        {
            p.KeyAnswers.Clear();
            for (int i = 0; i < 4; i++)
                p.KeyAnswers.Enqueue((0, false));
            h.Run(PodMenuEntry.Train);
        }
        Train();
        Assert.Equal(limit, Levels(c));
        try
        {
            RaceLimitCheat.IgnoreWhen(() => true);
            Train();
        }
        finally
        {
            RaceLimitCheat.IgnoreWhen(null);
        }
        Assert.Equal(limit + 1, Levels(c));
    }

    /// <summary>s236: Train and Modify took the member lit before the prompt, not the one its member keys had lit.</summary>
    [DqkFact]
    public void Train_and_Modify_take_the_member_picked_at_the_prompt()
    {
        var (g, p, h, _) = Hall();
        var party = g.Memory.Party!;
        party.CurrentIndex = 0;
        g.Memory.PodGlobals[PodStartMenu.TrainGlobal] = 0xFF;
        EclCharacter first = party.Members[0], second = party.Members[1];
        Xp(first, 9_000_000);
        Xp(second, 9_000_000);
        int one = Levels(first), two = Levels(second);
        p.KeyAnswers.Enqueue((0x50, true)); // Down
        for (int i = 0; i < 4; i++)
            p.KeyAnswers.Enqueue((0, false));
        h.Run(PodMenuEntry.Train);
        Assert.Equal(1, party.CurrentIndex);
        Assert.Equal(one, Levels(first));
        Assert.True(Levels(second) > two);

        party.CurrentIndex = 0;
        p.KeyAnswers.Clear(); // his experience is no new character's: Modify refuses him by name
        p.KeyAnswers.Enqueue((0x50, true));
        p.KeyAnswers.Enqueue((0, false));
        p.Log.Clear();
        h.Run(PodMenuEntry.Modify);
        Assert.StartsWith("print " + second.NameInText, p.Log.First(l => l.StartsWith("print ")));
    }

    [DqkFact]
    public void A_knight_takes_the_next_order_once_he_qualifies()
    {
        var (g, p, h, _) = Hall();
        Pick(g, c => c.Record[DqkRecord.Levels + 1] != 0);
        var c = g.Memory.Party!.Current!;
        var r = c.Record;
        r[DqkRecord.KnightOrder] = 2;
        for (int a = 0; a < 6; a++)
            r[DqkRecord.Abilities + 2 * a] = 18;
        r[DqkRecord.Abilities + 2] = 9; // the Rose asks for Intelligence 10
        p.KeyAnswers.Enqueue((0, false));
        h.ClassChange();
        Assert.Equal(2, r[DqkRecord.KnightOrder]);
        r[DqkRecord.Abilities + 2] = 10;
        p.KeyAnswers.Clear();
        p.KeyAnswers.Enqueue((1, false)); // Exit
        h.ClassChange();
        Assert.Equal(2, r[DqkRecord.KnightOrder]);
        p.KeyAnswers.Enqueue((0, false)); // Change
        h.ClassChange();
        Assert.Equal(3, r[DqkRecord.KnightOrder]);
        p.KeyAnswers.Enqueue((0, false));
        h.ClassChange();
        Assert.Equal(3, r[DqkRecord.KnightOrder]);
    }

    [DqkFact]
    public void Create_and_Modify_and_Add_round_the_roster()
    {
        var (g, p, h, roster) = Hall();
        foreach (ushort a in new ushort[] { 6, 0, 0, 0, 0, 1 }) // human, male, cleric, the first alignment and deity; roll again: no
            p.Answers.Enqueue(a);
        h.Run(PodMenuEntry.Create);
        var (file, bytes) = Assert.Single(roster.Files(1));
        Assert.EndsWith(".QCH", file);
        var made = DqkSave.ReadMember(bytes);
        Assert.Equal((6, 0), (made.Record[DqkRecord.Race], made.Record[DqkRecord.Class]));
        Assert.NotEqual(0, made.Record[DqkRecord.Deity]);
        Assert.True(made.Items.Count > 0 && made.HpMax > 0);
        Assert.Equal(DqkCharacterCreation.Experience1, BitConverter.ToInt32(made.Record, 0x44));

        var party = g.Memory.Party!;
        party.Members.RemoveAt(5);
        party.CurrentIndex = 0;
        g.Memory.PodGlobals[PodJoin.PartySizeGlobal] = 5;
        p.Answers.Enqueue(0);
        p.Answers.Enqueue(0);
        h.Run(PodMenuEntry.Add);
        Assert.Equal(6, party.Members.Count);
        var c = party.Members[5];
        Assert.Equal(made.Name, c.Name);

        party.CurrentIndex = 5;
        c.Record[DqkRecord.Abilities] = c.Record[DqkRecord.Abilities + 1] = 12;
        p.KeyAnswers.Clear();
        p.KeyAnswers.Enqueue((0, false)); // the gate
        p.KeyAnswers.Enqueue((PodModify.Raise, false));
        p.KeyAnswers.Enqueue((PodModify.Keep, false));
        h.Run(PodMenuEntry.Modify);
        Assert.Equal(13, c.Record[DqkRecord.Abilities]);
        Assert.Equal(13, c.Record[DqkRecord.Abilities + 1]);
        Assert.True(c.Record[DqkRecord.ClericSlots] > 0);
        Assert.DoesNotContain(c.Items, i => i[0x34] != 0 && i[0x36] == 0);
    }

    /// <summary>0x4800C: an NPC aside, a party holds six, and three rangers of them (record 0xA9 counted at 0x481F9).</summary>
    [DqkFact]
    public void Add_refuses_a_fourth_ranger()
    {
        var (g, p, h, roster) = Hall();
        var party = g.Memory.Party!;
        void Ranger(EclCharacter c)
        {
            Array.Clear(c.Record, DqkRecord.Levels, 7);
            c.Record[DqkRecord.Levels + 4] = 5;
            c.Record[DqkRecord.Class] = 4;
        }
        var fourth = party.Members[5];
        Ranger(fourth);
        roster.Write(fourth);
        party.Members.RemoveAt(5);
        party.CurrentIndex = 0;
        g.Memory.PodGlobals[PodJoin.PartySizeGlobal] = 5;
        foreach (var c in party.Members)
        {
            c.Record[DqkRecord.Levels + 4] = 0;
            c.Record[DqkRecord.OldLevels + 4] = 0;
        }
        foreach (var c in party.Members.Take(3))
            Ranger(c);
        foreach (ushort a in new ushort[] { 0, 0, 0, 1 }) // the row and ADD, then EXIT
            p.Answers.Enqueue(a);
        h.Run(PodMenuEntry.Add);
        Assert.Equal(5, party.Members.Count);
        Assert.Contains(p.Log, l => l.Contains("rangers", StringComparison.OrdinalIgnoreCase));
        party.Members[0].Record[DqkRecord.Levels + 4] = 0;
        p.Answers.Clear();
        p.Answers.Enqueue(0);
        p.Answers.Enqueue(0);
        h.Run(PodMenuEntry.Add);
        Assert.Equal(6, party.Members.Count);
        Assert.Equal(fourth.Name, party.Members[5].Name);
    }

    /// <summary>The end of 0x33CE2 is for Death Knights' characters: a ring's doubled spells of level 5 (item effect 1) and effect 0x17 (item effect 9) stay with her own.</summary>
    [DqkTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Her_own_character_keeps_memorised_spells_and_effects(bool moved)
    {
        var (g, _, _, roster) = Hall();
        var ds = DqkRules.SegmentOf(g.Content)!;
        int spell = Enumerable.Range(1, 126).First(i => ds[0x27E9 + 0x16 * i] == 2 && ds[0x27EB + 0x16 * i] == 5); // a mage's of level 5
        var c = g.Memory.Party!.Members.First(m => m.Record[DqkRecord.Levels + 5] != 0);
        c.Items.Clear();
        c.Effects.Clear();
        c.Record[DqkRecord.Levels + 5] = 12;
        c.Record[DqkRecord.Abilities + 2] = c.Record[DqkRecord.Abilities + 3] = 18;
        foreach (byte kind in new byte[] { 0x81, 0x89 })
        {
            var item = new byte[EclCharacter.ItemRecordSize];
            (item[PodRecord.ItemType], item[0x34], item[0x3E]) = (0x3A, 1, kind);
            c.Items.Add(item);
        }
        c.Effects.Add([0x17, 0, 0, 0, 0, 0, 0, 0, 0]);
        g.Recalc!.Class(c);
        int slots = c.Record[0x17D];
        Assert.True(slots is > 1 and < 20 && slots % 2 == 0);
        Array.Clear(c.Record, DqkRecord.Memorised, DqkRecord.MemorisedCount);
        c.Record.AsSpan(DqkRecord.Memorised, slots).Fill((byte)spell);
        roster.Write(c);
        var from = Assert.Single(DqkCharacterLoad.Roster(roster, [])) with { Moved = moved };
        var back = DqkCharacterLoad.Load(g, from);
        Assert.Equal(moved ? slots / 2 : slots, back.Record.AsSpan(DqkRecord.Memorised, DqkRecord.MemorisedCount).Count((byte)spell));
        Assert.Equal(!moved, back.HasEffect(0x17));
        Assert.Equal(slots, back.Record[0x17D]);
        Assert.All(back.Items, i => Assert.Equal(1, i[0x34]));
    }

    private sealed class DqkTheoryAttribute : TheoryAttribute
    {
        public DqkTheoryAttribute() => Skip = DqkData.Dir is null ? DqkData.SkipReason : null;
    }
}
