using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Wide hit points (backlog step 20, docs/re/wide-hp.md section 3): HP is an int with no wrap and no cap; above 255
/// the record byte holds 255 and a side store holds the value.
/// </summary>
public class WideHpTests
{
    public static TheoryData<int, int, int, int> Layouts => new()
    {
        { EclCharacter.RecordSize, 0x11B, 0x32, 0xB1 },
        { 0x1A6, 0x1A4, 0x78, 0x12C },
        { 0x1B7, 0x1B5, 0x70, 0x131 },
        { 0x199, 0x197, 0x62, 0x11B },
        { 0x1FE, 0x1FC, 0xB2, 0x17C },
    };

    /// <summary>The drain HP counter (PoR 0x75) is a byte that sums HP lost to level drains; the programs keep it at
    /// most 255 (HP max). Above 255 HP it saturates instead of wrapping (wide-hp.md section 6).</summary>
    [Theory]
    [InlineData(200, 100)]
    [InlineData(600, 255)]
    public void Level_drain_hp_counter_saturates_above_255(int max, int counter)
    {
        var c = new EclCharacter { Name = "X", HpMax = max, Hp = max, HpRolled = max };
        c[FightRules.InPlay] = 1;
        c[CreatureField.Levels] = 1;
        c[CreatureField.Levels + 1] = 1;
        c[CreatureField.LevelHighest] = 5;
        new EffectHandlers(_ => 0).LevelDrain(c, 1);
        Assert.Equal(max / 2, c.HpMax);
        Assert.Equal(counter, c[CreatureField.DrainHp]);
    }

    [Theory, MemberData(nameof(Layouts))]
    public void Hp_above_255_is_kept_and_the_byte_saturates(int size, int hp, int max, int rolled)
    {
        var c = new EclCharacter(recordSize: size) { HpMax = 300, Hp = 299, HpRolled = 280 };
        Assert.Equal((300, 299, 280), (c.HpMax, c.Hp, c.HpRolled));
        Assert.Equal((255, 255, 255), ((int)c[max], (int)c[hp], (int)c[rolled]));
        Assert.True(c.HasWideHp);
        c.Hp = 40;
        Assert.Equal(40, c[hp]);
        Assert.Equal(40, c.Hp);
        Assert.Equal(300, c.HpMax);
    }

    [Fact]
    public void Values_up_to_255_live_in_the_byte_only()
    {
        var c = new EclCharacter { Hp = 255 };
        Assert.False(c.HasWideHp);
        c[0x11B] = 7;
        Assert.Equal(7, c.Hp);
    }

    [Fact]
    public void A_byte_write_clears_the_wide_value_or_throws_under_the_guard()
    {
        bool was = EclCharacter.WideHpGuard; // on in Debug builds, off in Release (CI)
        EclCharacter.WideHpGuard = true;
        var c = new EclCharacter { Hp = 400 };
        Assert.Throws<InvalidOperationException>(() => c[CreatureField.Hp] = 1);
        Assert.Equal(400, c.Hp);
        try
        {
            EclCharacter.WideHpGuard = false;
            c[0x11B] = 10;
            Assert.Equal(10, c.Hp);
        }
        finally
        {
            EclCharacter.WideHpGuard = was;
        }
    }

    [Fact]
    public void A_raw_record_write_makes_the_byte_the_truth_or_throws_under_the_guard()
    {
        bool was = EclCharacter.WideHpGuard; // on in Debug builds, off in Release (CI)
        EclCharacter.WideHpGuard = true;
        var c = new EclCharacter { Hp = 400, HpMax = 500 };
        c.Record[0x11B] = 1; // a program-faithful port writing the array
        Assert.Throws<InvalidOperationException>(() => c.Hp);
        c.Record[0x32] = 255; // still the saturated mirror: the side value stands
        Assert.Equal(500, c.HpMax);
        try
        {
            EclCharacter.WideHpGuard = false;
            Assert.Equal(1, c.Hp);
            Assert.False(c.HasWideHp && c.Hp > 255);
        }
        finally
        {
            EclCharacter.WideHpGuard = was;
        }
    }

    [Fact]
    public void Copy_carries_wide_values_and_negative_hp_is_a_bug()
    {
        var a = new EclCharacter { HpMax = 1000, Hp = 999, HpRolled = 900 };
        var b = new EclCharacter();
        b.CopyHpFrom(a);
        Assert.Equal((1000, 999, 900), (b.HpMax, b.Hp, b.HpRolled));
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Hp = -1);
    }

    // ---- Lane A (s221): the routines that now carry the int ----------------------------------------------------

    [Fact]
    public void Damage_and_heal_work_above_255()
    {
        var c = new EclCharacter { Name = "BIG" };
        c[FightRules.InPlay] = 1;
        c.HpMax = 300;
        c.Hp = 300;
        FightRules.InflictDamage(c, 20, null);
        Assert.Equal(280, c.Hp);
        Assert.True(c.HasWideHp);
        var fx = new EffectHandlers(_ => 0) { List = () => [c] };
        fx.Trigger(-1, c, new FightState()); // binds the scratch cells
        Assert.True(fx.RestoreHitPoints(c, 50, false));
        Assert.Equal(300, c.Hp);                                // stops at max, never at 255
        FightRules.InflictDamage(c, 100, null);
        Assert.Equal(200, c.Hp);
        Assert.Equal(200, c[FightRules.Hp]);                    // back in the byte, side store cleared
        Assert.Equal(300, c.HpMax);
    }

    [Fact]
    public void Champion_scales_200_to_300_without_a_wrap()
    {
        var c = new EclCharacter { HpMax = 200, Hp = 200 };
        c[DifficultyRecord.Por.Hostile] = 1;
        DifficultyRules.ScaleMonster(c, DifficultyLevel.Champion, DifficultyRecord.Por);
        Assert.Equal((300, 300), (c.HpMax, c.Hp));
        Assert.Equal(44, DifficultyRules.ScaleAsProgram(200, 4)); // the program's byte wrap, kept for oracles
        var copy = new EclCharacter([.. c.Record]);
        copy.CopyHpFrom(c);
        Assert.Equal((300, 300), (copy.HpMax, copy.Hp));
    }

    [Fact]
    public void Engine_save_carries_hp_above_255_and_omits_it_otherwise()
    {
        var c = new EclCharacter { Name = "BIG", HpMax = 300, Hp = 290, HpRolled = 260 };
        var saved = PorEngineSave.Character(c, "CHRDATA1");
        string json = JsonSerializer.Serialize(saved, ModuleJson.Options);
        Assert.Contains("\"hitPoints\"", json);
        var back = PorEngineSave.Character(JsonSerializer.Deserialize<SavedCharacter>(json, ModuleJson.Options)!);
        Assert.Equal((300, 290, 260), (back.HpMax, back.Hp, back.HpRolled));

        var small = new EclCharacter { Name = "SMALL", HpMax = 255, Hp = 255 };
        Assert.DoesNotContain("hitPoints", JsonSerializer.Serialize(PorEngineSave.Character(small, null), ModuleJson.Options));
    }

    [Fact]
    public void Export_writes_255_and_reports_the_cut()
    {
        var r = PorCharacterCodec.Template();
        r[0] = 3;
        "BIG"u8.CopyTo(r.AsSpan(1));
        r[0x2F] = 2;
        r[0x98] = 3;
        r[0x2E] = 7;
        r[0x32] = r[0x11B] = 20;
        var codec = new PorCharacterCodec();
        var doc = codec.Decode(new NativeCharacter(r, [], []));
        doc = doc with { HitPoints = doc.HitPoints with { Current = 300, Max = 300 } };
        string dir = Path.Combine(Path.GetTempPath(), "gb-widehp-none-" + Guid.NewGuid().ToString("N"));
        var plan = CharacterExport.Plan(doc, PorCharacterCodec.FormatId, ExportKind.Roster, dir);
        var rec = plan.Files[0].Bytes;
        Assert.Equal((255, 255), ((int)rec[0x11B], (int)rec[0x32]));
        Assert.Equal(["BIG: HP 300 written as 255", "BIG: max HP 300 written as 255"], plan.Cuts);
        Assert.False(Directory.Exists(dir));                    // a plan writes nothing
    }

    private static CharacterDocument BigPor(int current = 300, int max = 300)
    {
        var r = PorCharacterCodec.Template();
        r[0] = 3;
        "BIG"u8.CopyTo(r.AsSpan(1));
        r[0x2F] = 2;
        r[0x98] = 3;
        r[0x2E] = 7;
        r[0x32] = r[0x11B] = 20;
        var doc = new PorCharacterCodec().Decode(new NativeCharacter(r, [], []));
        return doc with { HitPoints = doc.HitPoints with { Current = current, Max = max } };
    }

    [Fact]
    public void Engine_roster_keeps_hp_above_255()
    {
        string dir = Path.Combine(Path.GetTempPath(), "gb-widehp-roster-" + Guid.NewGuid().ToString("N"));
        try
        {
            PorCharacterFiles.WriteEngineRoster(dir, BigPor(290, 300));
            var back = new GoldBox.Data.Por.PorRoster(dir).Load("BIG")!;
            Assert.Equal((290, 300), (back.Hp, back.HpMax));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    public static TheoryData<string, int> EngineSaveLayouts => new()
    {
        { "ecl-cotab-1.3", 0x1A6 }, { "ecl-sotsb-1.3", 0x1B7 }, { "ecl-cok-1.2", 0x199 }, { "ecl-pod-1.10", 0x1FE },
    };

    [Theory, MemberData(nameof(EngineSaveLayouts))]
    public void Engine_save_keeps_hp_above_255_and_is_unchanged_without(string vm, int size)
    {
        static EngineSaveDocument Save(string vm, params EclCharacter[] party) => new()
        {
            FormatVersion = EngineSaveDocument.CurrentFormatVersion,
            Module = new() { Id = "test" },
            Vm = vm,
            Memory = [],
            Position = new(),
            Script = new() { Key = new() { Kind = "ecl" } },
            Party = [.. party.Select(m => new SavedCharacter { Raw = [.. m.Record] })],
        };
        var small = new EclCharacter(recordSize: size) { Name = "SMALL", HpMax = 200, Hp = 150, HpRolled = 190 };
        var plain = Save(vm, small);
        Assert.Same(plain, SavedHitPoints.Attach(plain, [small])); // nobody above 255: the same document, the same JSON

        var big = new EclCharacter(recordSize: size) { Name = "BIG", HpMax = 300, Hp = 290, HpRolled = 260 };
        var save = SavedHitPoints.Attach(Save(vm, small, big), [small, big]);
        Assert.Null(save.Party![0].HitPoints);
        string dir = Path.Combine(Path.GetTempPath(), "goldbox-tests", "widehp-save-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "save.json");
            PorEngineSave.Write(path, save);
            var back = PorEngineSave.Read(path);
            Assert.Contains("\"hitPoints\"", File.ReadAllText(path));
            // the load: the original files rebuilt from Raw hold 255, the side entry puts the whole values back
            var loaded = back.Party!.Select(m => new EclCharacter(m.Raw, size)).ToList();
            Assert.Equal((255, 255), (loaded[1].Hp, loaded[1].HpMax));
            SavedHitPoints.Restore(back, loaded);
            Assert.Equal((290, 300, 260), (loaded[1].Hp, loaded[1].HpMax, loaded[1].HpRolled));
            Assert.Equal((150, 200, 190), (loaded[0].Hp, loaded[0].HpMax, loaded[0].HpRolled));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Transfer_and_add_keep_hp_above_255_unless_the_step_changed_it()
    {
        var doc = BigPor();
        var codec = new PorCharacterCodec();
        var cut = codec.Decode(codec.Encode(doc));
        Assert.Equal((255, 255), (cut.HitPoints.Current, cut.HitPoints.Max));
        var kept = TransferRules.KeepWideHp(doc, cut);
        Assert.Equal((300, 300), (kept.HitPoints.Current, kept.HitPoints.Max));
        Assert.Empty(TransferRules.Differences(doc, kept));
        var changed = cut with { HitPoints = cut.HitPoints with { Current = 12 } }; // a conversion's own rule
        Assert.Equal((12, 300), (TransferRules.KeepWideHp(doc, changed).HitPoints.Current, TransferRules.KeepWideHp(doc, changed).HitPoints.Max));

        // the Add flows: the loaded one-byte record gets the manager's whole values back
        var wide = SavedHitPoints.Wide(300, 310, 250)!;
        Assert.Null(SavedHitPoints.Wide(255, 255, 255));
        var loaded = new EclCharacter { HpMax = 255, Hp = 40, HpRolled = 250 };
        wide.RestoreCuts(loaded);
        Assert.Equal((40, 310, 250), (loaded.Hp, loaded.HpMax, loaded.HpRolled));
    }

    [PorFact]
    public void Rules_check_reports_the_cut()
    {
        var check = new PorRulesCheck(GoldBox.Data.Por.PorProgramData.Open(PorData.Open())!);
        var issues = check.Check(BigPor());
        Assert.Contains(issues, i => i.Field == "hitPoints" && i.Message.StartsWith("BIG: HP 300 written as 255"));
        Assert.DoesNotContain(check.Check(BigPor(20, 20)), i => i.Field == "hitPoints");
    }

    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    /// <summary>PoD LOADMON tpov_0040:037c scales a hostile monster's HP by (difficulty + 1) / 4: the program keeps the
    /// low byte of each product (PodLoadMonWraps, the oracle switch); the engine keeps the whole product.</summary>
    [Theory]
    [InlineData(false, 300, 300)]
    [InlineData(true, 300 & 0xFF, 300 & 0xFF)]
    public void Pod_loadmon_scaling_keeps_wide_hp_unless_it_wraps_as_the_program(bool wraps, int hp, int max)
    {
        var block = new List<byte> { 0x88, 0x13 };
        for (int k = 0; k < 5; k++)
            block.AddRange([0x00, 0x01, 0x14, 0x80]);
        block.AddRange([0x0B, 0x00, 0x01, 0x00, 0x01, 0x00, 0x01, 0x00]); // 8014 LOADMON 1, 1, 1; EXIT
        var memory = new EclMemory(profile: EclProfiles.Pod110);
        var host = new ScriptedEclHost
        {
            PodMonsterFactory = _ =>
            {
                var m = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod) { Name = "OGRE" };
                m[CreatureField.Hostile] = 1;
                m.Hp = m.HpMax = 200;
                return m;
            },
        };
        var vm = new EclVm(memory, host) { Scripts = new OneBlock([.. block]), PodLoadMonWraps = wraps };
        vm.LoadScript(1, 1);
        memory.PodGlobals[0x26] = 5; // difficulty: 200 * 6 / 4 = 300
        vm.RunVector(0);
        var mon = Assert.Single(vm.PodMonsters);
        Assert.Equal((hp, max), (mon.Hp, mon.HpMax));
        Assert.Equal(!wraps, mon.HasWideHp);
    }

    /// <summary>
    /// docs/re/wide-hp.md section 6, ECL scan: PoD's ECL (no ecl.py vm) through the C# decoder. Every instruction with
    /// a memory operand on the record window's HP bytes (current 0x1FC at $05FD, max 0xB2 at $04B3, one byte either
    /// side). The writes are a literal 6 and max-to-current (a full heal, whole through the int properties); block 75
    /// $882A copies HP minus 1d16 into the byte global $00C6 for DAMAGE, which wraps above 255 HP ([?] in section 6).
    /// </summary>
    [PodFact]
    public void Pod_ecl_hp_cell_uses_are_the_scanned_ones()
    {
        var p = EclProfiles.Pod110;
        var dir = PodData.Open();
        var hits = new List<string>();
        int blocks = 0;
        foreach (var (_, file) in dir.EclFiles())
            foreach (var e in file.Entries)
            {
                var an = new EclAnalysis(file.Decode(e), p);
                blocks++;
                foreach (var (_, ins) in an.Instructions.OrderBy(k => k.Key))
                    if (ins.Operands.Any(o => o.IsMemory && o.Word is >= 0x05FC and <= 0x05FE or >= 0x04B2 and <= 0x04B4))
                        hits.Add($"{e.Id} {ins.Address:X4} {ins.Mnemonic} " + string.Join(",", ins.Operands.Select(x => x.IsMemory ? $"[${x.Word:X4}]" : $"#{x.Word ?? x.Lo}")));
            }
        Assert.Equal(56, blocks);
        Assert.Equal(
        [
            "35 920E SAVE #6,[$05FD]",
            "39 9630 SAVE [$04B3],[$05FD]",
            "67 8391 COMPARE [$05FD],#30",
            "70 8107 COMPARE [$05FD],#50",
            "75 882A SUB [$00BF],[$05FD],[$00C6]",
            "75 95C3 SAVE [$04B3],[$05FD]",
        ], hits);
    }

    /// <summary>
    /// docs/re/wide-hp.md section 6, ECL byte-cell copies: PoD block 75 $882A <c>SUB [$00BF],[$05FD],[$00C6]</c> (HP
    /// minus 1d16 into a byte global for DAMAGE). Above 255 HP the byte saturates at 255 instead of wrapping; at most
    /// 255 HP it is the program's byte; a sum not made from HP keeps the program's wrap.
    /// </summary>
    [Theory]
    [InlineData(100, 5, 95)]
    [InlineData(255, 5, 250)]
    [InlineData(300, 5, 255)]  // the program would store 295 & 0xFF = 39
    [InlineData(600, 5, 255)]  // 595 & 0xFF = 83
    public void Pod_hp_copied_into_a_byte_global_saturates_above_255(int hp, int roll, int expected)
    {
        var block = new List<byte> { 0x88, 0x13 };
        for (int k = 0; k < 5; k++)
            block.AddRange([0x00, 0x01, 0x14, 0x80]);
        // 8014 SUB [$00BF],[$05FD],[$00C6]; ADD #200,#100,[$00C7]; EXIT
        block.AddRange([0x05, 0x01, 0xBF, 0x00, 0x01, 0xFD, 0x05, 0x01, 0xC6, 0x00]);
        block.AddRange([0x04, 0x00, 200, 0x00, 100, 0x01, 0xC7, 0x00, 0x00]);
        var memory = new EclMemory(profile: EclProfiles.Pod110);
        var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod) { Name = "ANNA" };
        c.Hp = c.HpMax = hp;
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        memory.Party = party;
        var vm = new EclVm(memory, new ScriptedEclHost()) { Scripts = new OneBlock([.. block]) };
        vm.LoadScript(1, 1);
        memory.PodGlobals[0xBE] = (byte)roll;
        vm.RunVector(0);
        Assert.Equal(expected, memory.PodGlobals[0xC5]);
        Assert.Equal(300 & 0xFF, memory.PodGlobals[0xC6]); // not from HP: the program's byte
        Assert.Equal(hp, c.Hp);
    }

    /// <summary>
    /// CoK $7F79 copies of HP (docs/re/wide-hp.md section 6): 8E12 <c>ADD #1,[$7D19],[$7F79]</c> then DAMAGE by it,
    /// 9010 DAMAGE by HP, 998C DIV 2 then DAMAGE. The word cell keeps the whole value; DAMAGE takes the low byte, which
    /// saturates at 255 for a value made from HP above 255 (a kill stays at least 255 damage); a half of 300 stays 150.
    /// </summary>
    [Theory]
    [InlineData(100, false, 101)]  // HP + 1 = 101 damage (the original)
    [InlineData(300, false, 255)]  // HP + 1 = 301 → 255, not 301 & 0xFF = 45
    [InlineData(300, true, 150)]   // half: 300 / 2 = 150, whole
    public void Cok_hp_copied_into_7F79_saturates_as_a_damage_byte(int hp, bool half, int damage)
    {
        var asm = new EclAsm();
        if (half)
            asm.Op(EclOpcodes.Div, Opnd.Mem(0x7D19), Opnd.Imm8(2), Opnd.Mem(0x7F79));
        else
            asm.Op(EclOpcodes.Add, Opnd.Imm8(1), Opnd.Mem(0x7D19), Opnd.Mem(0x7F79));
        asm.Op(EclOpcodes.Damage, Opnd.Imm8(0x80), Opnd.Imm8(0), Opnd.Imm8(0), Opnd.Mem(0x7F79), Opnd.Imm8(0x80));
        var c = new EclCharacter(new byte[EclProfiles.Cok12.RecordSize], EclProfiles.Cok12.RecordSize) { Name = "ANNA" };
        c[CreatureField.InPlay] = 1;
        c.Hp = c.HpMax = hp;
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        var rig = VmRig.Of(asm, null, mem => mem.Party = party, EclProfiles.Cok12);
        rig.Memory.Write(0x7F3E, 1);
        var hits = new List<int>();
        rig.Vm.PartyRules.Damaged += r => hits.Add(r.Damage);
        rig.Vm.Step();
        rig.Vm.Step();
        int stored = half ? hp / 2 : hp + 1;
        Assert.Equal(stored, rig.Memory.Read(0x7F79));
        Assert.Equal(damage, Assert.Single(hits));
    }
}
