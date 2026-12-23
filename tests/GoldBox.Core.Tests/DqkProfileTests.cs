using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen of Krynn's VM (docs/re/dqk-ecl.md): the profile, the record window, the handlers that differ from Pools
/// of Darkness, the data files and (with <c>GOLDBOX_DQK_DIR</c>) every vector of every script headless.
/// </summary>
public class DqkProfileTests(ITestOutputHelper output)
{
    private static EclProfile D => EclProfiles.Dqk11;

    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    /// <summary>Five vectors at $8014 (camp: an EXIT after the code), no prefix.</summary>
    private static (EclVm Vm, ScriptedEclHost Host) Rig(params byte[] code)
    {
        var block = new List<byte>();
        int exit = 0x8014 + code.Length;
        for (int k = 0; k < 5; k++)
            block.AddRange(k is 2 or 3 ? [0x01, 0x01, (byte)exit, (byte)(exit >> 8)] : [0x01, 0x01, 0x14, 0x80]);
        block.AddRange(code);
        block.Add(0x00);
        var host = new ScriptedEclHost();
        var vm = new EclVm(new EclMemory(profile: D), host) { Scripts = new OneBlock([.. block]) };
        vm.LoadScript(1, 1);
        return (vm, host);
    }

    /// <summary>PROGRAM 1 (0x328CF, 0x3878B) is the ending film: the script goes on after it. PROGRAM 2 (0x12D5D) quits.</summary>
    [Fact]
    public void The_script_goes_on_after_the_ending_film()
    {
        byte[] code = [EclOpcodes.Program, 0x00, 1, EclOpcodes.Program, 0x00, 2, EclOpcodes.Program, 0x00, 1];
        var (vm, host) = Rig(code);
        vm.RunVector(4);
        Assert.True(vm.GameEnded); // by the 2
        Assert.Equal(["Program 1", "Program 2"], host.Calls.Where(c => c.StartsWith("Program ")));
    }

    private static EclCharacter Member(string name) => new(null, DqkRecord.Size) { Name = name };

    private static EclMemory WithMember(out EclCharacter c)
    {
        var m = new EclMemory(profile: D);
        c = Member("TASS");
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        m.Party = party;
        return m;
    }

    [Fact]
    public void The_profile_is_registered_and_not_playable_yet()
    {
        Assert.Same(D, EclProfiles.Get("ecl-dqk-1.1"));
        Assert.Equal(EclHandlerSet.Dqk, D.Handlers);
        Assert.Equal((ushort)0x8000, D.ScriptBase);
        Assert.Equal((ushort)0xAEE2, D.ScriptEnd);
        Assert.Equal(0x19E, D.RecordSize);
        Assert.False(GoldBox.Data.Module.GameModule.Playable(D));
        Assert.Empty(D.Opcodes.MisSkips); // IF skips whole instructions, variable lists included
    }

    [Fact]
    public void A_failed_if_skips_a_whole_variable_list()
    {
        // COMPARE #1,#2; IF=; ON GOTO [$0050] 2: $8000 $8000; SAVE #5 → [$0070]; EXIT
        var (vm, _) = Rig(0x03, 0x00, 0x01, 0x00, 0x02, 0x16, 0x25, 0x01, 0x50, 0x00, 0x00, 0x02, 0x01, 0x00, 0x80,
            0x01, 0x00, 0x80, 0x09, 0x00, 0x05, 0x01, 0x70, 0x00, 0x00);
        Assert.Equal(EclStopReason.Exit, vm.RunVector(0).Reason);
        Assert.Equal(5, vm.Memory.ReadTyped(0x70, 0));
    }

    /// <summary>CMPAND, YESNO, the script's start and the step after a fight reset the first four compare flags: &lt;= and &gt;= stay.</summary>
    [Fact]
    public void The_resets_leave_less_or_equal_and_greater_or_equal()
    {
        foreach (byte[] code in (byte[][])[[0x14, 0x00, 0x01, 0x00, 0x01, 0x00, 0x02, 0x00, 0x02], [0x22]])
            foreach (bool set in (bool[])[true, false])
            {
                var (vm, _) = Rig(code);
                Array.Fill(vm.Flags, set);
                Assert.Equal(EclStopReason.Exit, vm.RunVector(0).Reason);
                Assert.Single(vm.Flags[..4], f => f); // "=" or "!="
                Assert.Equal([false, false, set, set], vm.Flags[2..]);
            }
        var (started, _) = Rig(0x00);
        Array.Fill(started.Flags, true);
        started.LoadScript(1, 1);
        Assert.Equal([false, false, false, false, true, true], started.Flags);
        Assert.Equal(4, started.FlagsCleared); // PodHostScreens.AfterCombat copies this many
        Assert.Equal(6, new EclVm(new EclMemory(profile: EclProfiles.Get(EclProfiles.Pod110Name)), new ScriptedEclHost()).FlagsCleared);
    }

    [Fact]
    public void Records_keep_their_layout_and_name()
    {
        var c = Member("Sir Dryden");
        Assert.Same(CreatureLayout.Dqk, c.Layout);
        Assert.Equal("Sir Dryden", c.Name);
        Assert.Equal((byte)'S', c.Record[0x68]);
        Assert.Equal(0, c.Record[0x68 + 10]);
        DqkRecord.SetName(c.Record, "A name of twenty chars");
        Assert.Equal(15, c.Name.Length);
    }

    [Fact]
    public void The_record_window_reaches_the_fields_at_their_own_width()
    {
        var m = WithMember(out var c);
        c.Record[0x52] = 0x2C; // age 300
        c.Record[0x53] = 0x01;
        c.Record[0xA5 + 5] = 11; // mage level
        c.Record[0xCE] = 4;
        Assert.Equal(300, m.ReadTyped(0x401 + 0xB0, 0)); // a byte operand still gives the word
        Assert.Equal(11, m.ReadTyped(0x401 + 0x156, 0));
        Assert.Equal(4, m.ReadTyped(0x401 + 0x1E, 0));
        Assert.Equal(0, m.ReadTyped(0x401 + 0x05, 0)); // not on the list
        m.WriteTyped(0x401 + 0x14B, 1234, 1);
        Assert.Equal(1234, c.Record[0x4C] | c.Record[0x4D] << 8);
    }

    [Fact]
    public void A_status_write_sets_in_play_and_an_unlisted_write_does_nothing()
    {
        var m = WithMember(out var c);
        m.WriteTyped(0x401 + 0x1ED, 0, 1);
        Assert.Equal(1, c.Record[0x18B]);
        m.WriteTyped(0x401 + 0x1ED, 4, 1);
        Assert.Equal(4, c.Record[0x64]);
        Assert.Equal(0, c.Record[0x18B]);
        var before = c.Record.ToArray();
        m.WriteTyped(0x401 + 0x05, 9, 1);
        Assert.Equal(before, c.Record);
    }

    [Theory]
    [InlineData(12, 0, 12 | 0x80)] // a filled slot is marked, not emptied
    [InlineData(12, 255, 12 | 0x80)]
    [InlineData(12 | 0x80, 0, 0)]
    [InlineData(0, 0, 0)]
    [InlineData(12, 7, 7)]
    public void Emptying_a_memorised_slot_marks_it_first(byte old, int write, byte expected)
    {
        var m = WithMember(out var c);
        c.Record[0xCE + 3] = old;
        m.WriteTyped(0x401 + 0x21, (ushort)write, 1);
        Assert.Equal(expected, c.Record[0xCE + 3]);
    }

    [Fact]
    public void Item_templates_keep_every_field_through_the_reorder()
    {
        // type 2, names 3 4 5, weight 0x0102, value 0x0304, plus 6, save 7, readied 8, bits 9, cursed 10, amount 11, effects
        byte[] file = [2, 3, 4, 5, 0x02, 0x01, 0x04, 0x03, 6, 7, 8, 9, 10, 11, 12, 13, 14];
        var item = DqkRecord.ItemFromFile(file);
        Assert.Equal([2, 3, 4, 5, 6, 7, 8, 9, 10], item[0x2E..0x37]);
        Assert.Equal(0x0102, item[0x37] | item[0x38] << 8);
        Assert.Equal(11, item[0x39]);
        Assert.Equal(0x0304, item[0x3A] | item[0x3B] << 8);
        Assert.Equal([12, 13, 14], item[0x3C..0x3F]);
        Assert.Equal(file, DqkRecord.TemplateToFile(DqkRecord.TemplateFromFile(file)));
    }

    [Fact]
    public void Loadmon_queues_six_entries_and_combat_builds_them()
    {
        // LOADMON #7, #3, #1 seven times, then COMBAT
        var code = new List<byte>();
        for (int i = 0; i < 7; i++)
            code.AddRange([0x0B, 0x00, (byte)(7 + i), 0x00, 0x03, 0x00, 0x01]);
        code.AddRange([0x24, 0x00]);
        var (vm, host) = Rig([.. code]);
        var loaded = new List<byte>();
        int queued = -1;
        host.PodMonsterFactory = id =>
        {
            if (loaded.Count == 0)
                queued = vm.DqkMonsterQueue.Count;
            loaded.Add(id);
            return Member("M" + id);
        };
        vm.RunVector(0);
        Assert.Equal(6, queued); // nothing was loaded before COMBAT
        Assert.Equal([7, 8, 9, 10, 11, 12, 20], loaded.Select(b => (int)b)); // 20: the terrain's own monster, the host's fight
        Assert.Equal(1, vm.DiagnosticCount); // the seventh is dropped
        Assert.Empty(vm.DqkMonsterQueue);
    }

    [Theory]
    [InlineData(1, 40, 20)] // (1 + 1) / 4 of 40
    [InlineData(5, 40, 60)]
    [InlineData(0, 40, 40)]
    [InlineData(6, 40, 40)]
    [InlineData(1, 1, 1)] // a product of 0 gives 1
    public void Difficulty_scales_a_hostile_monster(byte setting, int hp, int expected)
    {
        var (vm, host) = Rig(0x0B, 0x00, 0x07, 0x00, 0x02, 0x00, 0x01, 0x24, 0x00);
        EclCharacter? made = null;
        host.PodMonsterFactory = id =>
        {
            if (id != 7)
                return null; // the terrain's own monster
            made = Member("OGRE");
            made.Hp = made.HpMax = hp;
            made[CreatureField.Hostile] = 1;
            return made;
        };
        vm.Memory.PodGlobals[0x26] = setting;
        vm.RunVector(0);
        Assert.Equal(expected, made!.Hp);
        Assert.Equal(expected, made.HpMax);
    }

    [Theory]
    [InlineData(0, 19, 5, 19, 4)]
    [InlineData(0, 19, 0, 19, 11)] // north off the top: the map's own last row
    [InlineData(2, 19, 5, 0, 5)]   // east off the right edge
    [InlineData(4, 3, 11, 3, 0)]
    [InlineData(6, 0, 5, 19, 5)]
    public void Call_2_steps_and_wraps_at_the_maps_own_size(byte facing, byte x, byte y, byte toX, byte toY)
    {
        var (vm, _) = Rig(EclOpcodes.Call, 0x01, 0x02, 0x00);
        vm.Memory.DqkMapSize = (20, 12);
        vm.Memory.Position.X = x;
        vm.Memory.Position.Y = y;
        vm.Memory.Position.Facing = facing;
        vm.RunVector(0);
        Assert.Equal((toX, toY), (vm.Memory.Position.X, vm.Memory.Position.Y));
    }

    [Fact]
    public void Hlib_reads_a_directory_and_unpacks_runs()
    {
        // two parts and a directory: ids 5 → part 1, 9 → part 2
        byte[] dir = [2, 0, 5, 0, 1, 0, 9, 0, 2, 0];
        var file = new List<byte>("HLIB"u8.ToArray());
        int at = 16 + 4 * 4;
        file.AddRange(BitConverter.GetBytes(at + dir.Length + 3));
        file.AddRange([3, 0, 0, 1]);
        file.AddRange("DATA"u8.ToArray());
        foreach (int o in (int[])[at, at + 10, at + 11, at + 13])
            file.AddRange(BitConverter.GetBytes(o));
        file.AddRange(dir);
        file.AddRange([0xAA, 0xBB, 0xCC]);
        var h = new HlibFile([.. file]);
        Assert.Equal([5, 9], h.Ids);
        Assert.Equal([0xAA], h.Entry(5)!);
        Assert.Equal([0xBB, 0xCC], h.Entry(9)!);
        Assert.Null(h.Entry(1));
        Assert.Equal([1, 2, 7, 7, 7, 3], HlibFile.Unpack([0, 6, 0x01, 1, 2, 0x80, 0xFE, 7, 0x00, 3]));
        Assert.Throws<InvalidDataException>(() => HlibFile.Unpack([0, 6, 0x05, 1]));
        Assert.Throws<InvalidDataException>(() => new HlibFile([.. file.Take(20)]));
    }

    [DqkFact]
    public void Every_script_decodes_clean()
    {
        var files = DqkData.Open();
        int insns = 0;
        foreach (int id in files.ScriptIds)
        {
            var an = new EclAnalysis(files.LoadBlock(1, id)!, D);
            Assert.True(!an.HardErrors.Any() && an.Overlaps.Count == 0 && an.Unhandled.Count == 0, $"script {id}");
            insns += an.Instructions.Count;
        }
        output.WriteLine($"{files.ScriptIds.Count} scripts, {insns} instructions");
        Assert.Equal(47, files.ScriptIds.Count);
    }

    [DqkFact]
    public void Every_map_monster_and_item_template_reads()
    {
        var files = DqkData.Open();
        Assert.Equal(20, files.MapIds.Count);
        foreach (int id in files.MapIds)
        {
            var map = files.Map(id)!;
            // The east wall of a square and the west wall of the next: plane 0 low nibble, plane 1 low nibble.
            int edges = 0, agree = 0;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x + 1 < map.Width; x++)
                {
                    bool e = (map.At(0, x, y) & 15) != 0, w = (map.At(1, x + 1, y) & 15) != 0;
                    edges += e || w ? 1 : 0;
                    agree += e && w ? 1 : 0;
                }
            Assert.True(agree >= edges * 0.8, $"map {id}: {agree} of {edges}");
        }
        var map14 = files.Map(14)!;
        Assert.Equal((20, 39), (map14.Width, map14.Height));
        int items = 0;
        foreach (int id in files.MonsterIds)
        {
            var m = files.Monster(id);
            Assert.True(m is not null && m.Name.Length > 0, $"monster {id}");
            Assert.True(m!.HpMax > 0, $"monster {id} {m.Name}: no HP");
            items += m.Items.Count;
        }
        Assert.True(items > 0);
        output.WriteLine($"{files.MonsterIds.Count} monsters, {items} items carried");
        Assert.NotNull(files.ItemTemplate(1));
        Assert.Null(files.ItemTemplate(0));
        Assert.Null(files.ItemTemplate(255));
    }

    [DqkFact]
    public void The_shipped_save_gives_the_quick_start_party()
    {
        var files = DqkData.Open();
        var m = new EclMemory(profile: D);
        if (!DqkData.ApplyShippedSave(m, files))
            Assert.Fail("the folder has no SAVGAMA.QSV (tools/scripts/test_data.sh copies it)");
        Assert.Equal(6, m.Party!.Members.Count);
        Assert.Equal(6, m.PodGlobals[0x1F]);
        Assert.Equal([5, 6, 8, 5, 7, 6], m.Party.Members.Select(c => c.Items.Count));
        Assert.Equal([1, 2, 1, 3, 1, 2], m.Party.Members.Select(c => c.Effects.Count));
        Assert.All(m.Party.Members, c => Assert.InRange(c.Hp, 1, c.HpMax));
        Assert.Equal((7, 13), (m.Position.X, m.Position.Y));
    }

    [DqkFact]
    public void Every_vector_runs_headless_without_faults()
    {
        const int Budget = 5000;
        var files = DqkData.Open();
        var reasons = new SortedDictionary<EclStopReason, int>();
        var bad = new List<string>();
        var diag = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int runs = 0, steps = 0, noReturn = 0;
        foreach (int id in files.ScriptIds)
        {
            for (int v = 0; v < D.VectorCount; v++)
            {
                var host = new ScriptedEclHost { AnswerFallback = new Random(id * 8 + v), RandomFallback = new Random(id * 8 + v) };
                host.PodMonsterFactory = x => files.Monster(x);
                var memory = new EclMemory(profile: D);
                var vm = new EclVm(memory, host) { Scripts = files };
                host.PodFightEnded = () => Won(vm); // script 36 fights until the party wins
                DqkData.ApplyShippedSave(memory, files);
                memory.PodGlobals[0x15] = (byte)(id == 4 ? 1 : 4);
                vm.LoadScript(id, 1);
                var r = vm.RunVector(4, Budget);
                if (v != 4 && r.Reason == EclStopReason.Exit)
                {
                    memory.PodGlobals[0x15] = (byte)id;
                    r = vm.RunVector(v, Budget);
                }
                if (r.Reason == EclStopReason.NewScript)
                {
                    var f = vm.FollowScriptChanges(Budget);
                    if (f.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode or EclStopReason.Budget)
                        r = f;
                }
                runs++;
                steps += r.Steps;
                reasons[r.Reason] = reasons.GetValueOrDefault(r.Reason) + 1;
                if (r.Reason == EclStopReason.Fault && r.Message == "no script 0 on disk 1" && vm.CurrentScript == 1)
                    noReturn++; // the test menu script goes back to the id in $00C0, which nothing set here (as in Pools)
                else if (r.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode or EclStopReason.Budget)
                    bad.Add($"script {id} vector {v}: {r.Reason} {r.Message} at {vm.Pc:X4} (running {vm.CurrentScript})");
                foreach (var d in vm.Diagnostics)
                    diag[d] = diag.GetValueOrDefault(d) + 1;
            }
        }
        output.WriteLine($"runs {runs}, steps {steps}, " + string.Join(", ", reasons.Select(x => $"{x.Key} {x.Value}")));
        foreach (var b in bad)
            output.WriteLine(b);
        foreach (var (d, n) in diag.OrderByDescending(x => x.Value).Take(40))
            output.WriteLine($"{n}× {d}");
        Assert.Equal(47 * 5, runs);
        Assert.Empty(bad);
        Assert.InRange(noReturn, 0, 1);
    }

    /// <summary>The after-fight step 0x4B67C: a fight the party did not flee leaves "equal" alone set.</summary>
    private static void Won(EclVm vm)
    {
        Array.Clear(vm.Flags);
        vm.Flags[0] = true;
    }
}
