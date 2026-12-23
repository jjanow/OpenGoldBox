using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's party opcodes on the 422-byte record (docs/re/cotab-ecl.md §5): PARTYSTR, CHKPARTY, PSURPRISE, ROB, DAMAGE,
/// ADDNPC and SPELL, read from tpov_003c (OVR 0x1BB2 … 0x373C).
/// </summary>
public class CotabPartyOpcodeTests
{
    private static EclProfile C => EclProfiles.Cotab13;
    private const int D = 0x4B10; // destinations in the $4B00 word region
    private const ushort Size = 0x7F3E;

    internal static EclCharacter Member(string name, byte hp = 20)
    {
        var c = new EclCharacter(null, 0x1A6) { Name = name };
        c[CreatureField.Hp] = hp;
        c[CreatureField.InPlay] = 1;
        return c;
    }

    private static EclParty Party(params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = members.Length > 0 ? 0 : -1;
        return p;
    }

    private static VmRig Rig(EclAsm asm, EclParty party)
    {
        var rig = VmRig.Of(asm, null, m => m.Party = party, C);
        rig.Memory.Write(Size, (ushort)party.Members.Count);
        return rig;
    }

    private static void NoHostHandOff(VmRig rig) =>
        Assert.DoesNotContain(rig.AllDiagnostics, d => d.Contains("was not read for its", StringComparison.Ordinal));

    [Fact]
    public void PSurprise_finds_a_ranger_at_the_Curse_class_byte()
    {
        var a = Member("A");
        var b = Member("B");
        b[CreatureField.Class] = 10; // cleric/ranger
        var rig = Rig(new EclAsm().Op(EclOpcodes.PSurprise, Mem(D), Mem(D + 1)), Party(a, b));
        rig.Memory.Write(D + 1, 7);
        rig.Vm.Step();
        Assert.Equal(1, rig[D]);
        Assert.Equal(0, rig[D + 1]);
        Assert.Equal(0x75, CreatureLayout.Cotab.Offset(CreatureField.Class));
        NoHostHandOff(rig);
    }

    [Fact]
    public void PartyStr_adds_the_old_class_levels_of_a_dual_classed_human()
    {
        var a = Member("A", 30);
        a[CreatureField.Ac] = 62;
        a[CreatureField.Thac0] = 41;
        a[CreatureField.Levels + 5] = 3;
        a[CreatureField.Levels] = 2;
        a[CreatureField.LevelsOld + 5] = 9; // ignored: not a dual-classed human
        var b = Member("B", 10);
        b[CreatureField.Ac] = 60;
        b[CreatureField.Thac0] = 39;
        b[CreatureField.Race] = 7;
        b[CreatureField.Levels + 2] = 5;     // fighter 5 now
        b[CreatureField.LevelAtChange] = 3;  // > 3: the old classes count
        b[CreatureField.LevelsOld + 5] = 4;
        b[CreatureField.LevelsOld] = 2;
        var rig = Rig(new EclAsm().Op(EclOpcodes.PartyStr, Mem(D)), Party(a, b));
        rig.Vm.Step();
        // A: 30 + 5·2 + 5·2 + 8·3 + 4·2 = 82 → 8; B: 10 + 8·4 + 4·2 = 50 → 5
        Assert.Equal(13, rig[D]);
        NoHostHandOff(rig);
    }

    [Fact]
    public void ChkParty_reads_thief_skills_and_movement_at_selector_minus_7FFF()
    {
        var a = Member("A");
        var b = Member("B");
        a[CreatureField.ThiefSkills + 1] = 30;
        b[CreatureField.ThiefSkills + 1] = 55;
        a[CreatureField.Movement] = 12;
        b[CreatureField.Movement] = 9;
        var rig = Rig(new EclAsm()
            .Op(EclOpcodes.ChkParty, Mem(0x80A5), Imm8(0), Mem(D), Mem(D + 1), Mem(D + 2), Mem(D + 3))
            .Op(EclOpcodes.ChkParty, Mem(0x809E), Imm8(0), Mem(D + 4), Mem(D + 5), Mem(D + 6), Mem(D + 7)), Party(a, b));
        rig.Vm.Step();
        Assert.Equal([30, 55, 42, 0], new[] { rig[D], rig[D + 1], rig[D + 2], rig[D + 3] }.Select(x => (int)x));
        rig.Vm.Step();
        Assert.Equal([9, 12, 10, 0], new[] { rig[D + 4], rig[D + 5], rig[D + 6], rig[D + 7] }.Select(x => (int)x));
        NoHostHandOff(rig);
    }

    [Fact]
    public void ChkParty_view_cell_selectors_read_their_fields()
    {
        // ECL4 block 32: CHKPARTY [$7CA5] … (the pick-pocket check). The program matches no case ($7CA5 − $7FFF); the
        // engine reads the view cell's field (original bug fixed, user s88): $7CA5 thief skill 0, $7D1B movement.
        var a = Member("A");
        var b = Member("B");
        a[CreatureField.ThiefSkills] = 40;
        b[CreatureField.ThiefSkills] = 25;
        a[CreatureField.Movement] = 12;
        b[CreatureField.Movement] = 6;
        var rig = Rig(new EclAsm()
            .Op(EclOpcodes.ChkParty, Mem(0x7CA5), Imm8(0), Mem(D), Mem(D + 1), Mem(D + 2), Mem(D + 3))
            .Op(EclOpcodes.ChkParty, Mem(0x7D1B), Imm8(0), Mem(D + 4), Mem(D + 5), Mem(D + 6), Mem(D + 7)), Party(a, b));
        rig.Vm.Step();
        Assert.Equal([25, 40, 32, 0], new[] { rig[D], rig[D + 1], rig[D + 2], rig[D + 3] }.Select(x => (int)x));
        rig.Vm.Step();
        Assert.Equal([6, 12, 9, 0], new[] { rig[D + 4], rig[D + 5], rig[D + 6], rig[D + 7] }.Select(x => (int)x));
        NoHostHandOff(rig);
    }

    [Fact]
    public void ChkParty_other_selectors_still_write_nothing()
    {
        var a = Member("A");
        a[CreatureField.ThiefSkills] = 40;
        var rig = Rig(new EclAsm().Op(EclOpcodes.ChkParty, Mem(0x7CA4), Imm8(0), Mem(D), Mem(D + 1), Mem(D + 2), Mem(D + 3)), Party(a));
        rig.Memory.Write(D + 1, 0x1234);
        rig.Vm.Step();
        Assert.Equal(0x1234, rig[D + 1]);
    }

    [Fact]
    public void ChkParty_selector_zero_searches_effects()
    {
        var a = Member("A");
        var b = Member("B");
        b.Effects.Add([0x2A, 0, 0, 0, 0, 0, 0, 0, 0]);
        var rig = Rig(new EclAsm().Op(EclOpcodes.ChkParty, Imm8(0), Imm8(0x2A), Mem(D), Mem(D + 1), Mem(D + 2), Mem(D + 3)), Party(a, b));
        rig.Memory.Write(D, 5);
        rig.Vm.Step();
        Assert.Equal([0, 0, 0, 1], new[] { rig[D], rig[D + 1], rig[D + 2], rig[D + 3] }.Select(x => (int)x));
    }

    [Fact]
    public void Spell_searches_every_member_and_writes_real_destinations()
    {
        var a = Member("A");
        var b = Member("B");
        var c = Member("C");
        b[CreatureField.SpellsMemorised + 3] = 22; // record 0x21 = 0x1E + 3
        var rig = Rig(new EclAsm()
            .Op(EclOpcodes.Spell, Imm8(22), Mem(D), Mem(D + 1))
            .Op(EclOpcodes.Spell, Imm8(23), Mem(D + 2), Mem(D + 3)), Party(a, b, c));
        rig.Vm.Step();
        Assert.Equal(3, rig[D]);
        Assert.Equal(1, rig[D + 1]);
        rig.Vm.Step();
        Assert.Equal(0xFF, rig[D + 2]); // not found
        Assert.Equal(2, rig[D + 3]);    // the last member's index
        NoHostHandOff(rig);
    }

    [Fact]
    public void Spell_never_matches_slot_zero_and_reads_past_the_slots_up_to_0x83()
    {
        var a = Member("A");
        a[CreatureField.SpellsMemorised] = 22;  // slot 0: not compared
        a[0x82] = 23;                           // i = 100: past the 84 slots
        a[0x83] = 24;                           // i = 101: found, but > 100 gives 255
        var p = Party(a);
        var rules = new EclPartyRules(new EclMemory(profile: C) { Party = p }, _ => 0);
        Assert.Equal((byte)0xFF, rules.CotabSpell(22).Index);
        Assert.Equal(((byte)100, (byte)0), rules.CotabSpell(23));
        Assert.Equal(((byte)0xFF, (byte)0), rules.CotabSpell(24));
        p.Members.Clear();
        Assert.Equal(((byte)1, (byte)0), rules.CotabSpell(24));
    }

    [Fact]
    public void Rob_uses_operand_3_as_the_item_chance_and_the_Curse_money_words()
    {
        var a = Member("A");
        a.SetWord(CreatureField.Money + 6, 1000); // gold
        a.Items.Add(new byte[0x3F]);              // weight 0
        var rig = Rig(new EclAsm().Op(EclOpcodes.Rob, Imm8(0), Imm8(50), Imm8(100)), Party(a));
        rig.Host.RandomValues.Enqueue(99); // 1d100 = 100 ≤ 100: lost
        rig.Vm.Step();
        Assert.Equal(500, a.Word(CreatureField.Money + 6));
        Assert.Empty(a.Items);
        NoHostHandOff(rig);
    }

    [Fact]
    public void Rob_of_the_current_character_with_none_current_robs_nobody()
    {
        // The program robs through a nil DS:7D38 (SotSB tpov_0050:23d1, s157): machine bytes; the engine robs nobody.
        var a = Member("A");
        a.SetWord(CreatureField.Money + 6, 1000);
        var party = Party(a);
        party.CurrentIndex = -1;
        var rig = Rig(new EclAsm().Op(EclOpcodes.Rob, Imm8(0), Imm8(50), Imm8(100)), party);
        rig.Vm.Step();
        Assert.Equal(1000, a.Word(CreatureField.Money + 6));
        Assert.Contains(rig.AllDiagnostics, d => d.Contains("ROB of the current character with none current"));
    }

    [Fact]
    public void Damage_bit_10_hits_a_saved_creature_and_a_wipe_sets_DS_4FE0()
    {
        var a = Member("A", 5);
        var b = Member("B", 5);
        a[CreatureField.Saves] = 1;
        b[CreatureField.Saves] = 1;
        // f = 0x80 | 0x40 | 0x10: save form, whole party, hit on save; 1d6 + 3
        var rig = Rig(new EclAsm().Op(EclOpcodes.Damage, Imm8(0xD0), Imm8(1), Imm8(6), Imm8(3), Imm8(0)), Party(a, b));
        rig.Host.RandomValues.Enqueue(5);  // 1d6 = 6 → 9
        rig.Host.RandomValues.Enqueue(19); // A saves (20)
        rig.Host.RandomValues.Enqueue(19); // B saves (20)
        rig.Vm.Step();
        Assert.Equal(0, a[CreatureField.Hp]);
        Assert.Equal(0, b[CreatureField.InPlay]);
        Assert.True(rig.Vm.LeaveArea);
        Assert.False(rig.Vm.ExternalStop);
        NoHostHandOff(rig);
    }

    [Fact]
    public void Damage_without_bit_10_spares_a_saved_creature_and_clears_DS_4FE0()
    {
        var a = Member("A", 5);
        a[CreatureField.Saves] = 1;
        var rig = Rig(new EclAsm().Op(EclOpcodes.Damage, Imm8(0xC0), Imm8(1), Imm8(6), Imm8(3), Imm8(0)), Party(a));
        rig.Vm.LeaveArea = true;
        rig.Host.RandomValues.Enqueue(5);
        rig.Host.RandomValues.Enqueue(19);
        rig.Vm.Step();
        Assert.Equal(5, a[CreatureField.Hp]);
        Assert.False(rig.Vm.LeaveArea);
    }

    [Fact]
    public void Damage_trigger_uses_the_Curse_class_lists_and_the_Curse_hook()
    {
        var a = Member("A");
        var rules = new EclPartyRules(new EclMemory(profile: C) { Party = Party(a) }, _ => 9); // 1d20 = 10
        var diags = new List<string>();
        rules.Diagnostic += diags.Add;
        rules.EffectTrigger = (_, _, _) => throw new InvalidOperationException("PoR's handlers"); // never for Curse
        a.Effects.Add([0x5A, 0, 0, 0, 0, 0, 0, 0, 0]); // PoR class 12, not Curse's
        Assert.True(rules.SavingThrow(a, 0, 0));
        Assert.Empty(diags);
        a.Effects.Add([0x36, 0, 0, 0, 0, 0, 0, 0, 0]); // Curse class 12 only
        rules.SavingThrow(a, 0, 0);
        Assert.Single(diags);
        rules.CotabEffectTrigger = (_, cls, roll) => cls == 16 ? -1 : roll;
        Assert.False(rules.Hits(a, 100)); // the hook's −1 misses
        Assert.Contains((byte)4, EclPartyRules.CotabHitTriggerEffects);
    }

    [Fact]
    public void Damage_attack_form_uses_the_Curse_party_size_and_AC()
    {
        var a = Member("A", 20);
        var b = Member("B", 20);
        a[CreatureField.Ac] = 50;
        b[CreatureField.Ac] = 50;
        // f = 1 attack; 2d4 + 0; to-hit bonus 40
        var rig = Rig(new EclAsm().Op(EclOpcodes.Damage, Imm8(1), Imm8(2), Imm8(4), Imm8(0), Imm8(40)), Party(a, b));
        foreach (var r in new ushort[] { 1, 2, 1 /* r: 1d2 for the save form's roll */, 1 /* attack: 1d2 = 2 → B */, 14 /* 1d20 = 15 */, 0, 0 })
            rig.Host.RandomValues.Enqueue(r);
        rig.Vm.Step();
        Assert.Equal(20, a[CreatureField.Hp]);
        Assert.Equal(15, b[CreatureField.Hp]); // 2 + 3
        Assert.Contains(rig.Host.Calls, c => c.StartsWith("Random 2", StringComparison.Ordinal)); // $7F3E = 2
    }

    [Fact]
    public void AddNpc_loads_links_and_marks_the_record_without_PoR_extras()
    {
        var a = Member("A");
        a[CreatureField.IconOrder] = 0;
        var party = Party(a);
        var npc = Member("NPC");
        npc[CreatureField.Npc] = 0x80;
        npc[CreatureField.Hostile] = 7;
        var classRecalc = new List<string>();
        var statRecalc = new List<string>();
        var rig = Rig(new EclAsm().Op(EclOpcodes.AddNpc, Imm8(24), Imm8(100)), party);
        rig.Host.NpcFactory = _ => npc;
        rig.Vm.CotabClassRecalc = c => classRecalc.Add($"{c.Name} {c[CreatureField.Npc]:X2}");
        rig.Vm.CotabStatRecalc = c => statRecalc.Add($"{c.Name} {c[CreatureField.Npc]:X2}");
        rig.Vm.Step();
        Assert.Equal(2, party.Members.Count);
        Assert.Same(npc, party.Current);
        Assert.Equal(24, npc[CreatureField.RandomByte]);
        Assert.Equal(1, npc[CreatureField.IconOrder]);
        Assert.Equal(2, rig[Size]);
        Assert.Equal(0xB2, npc[CreatureField.Npc]);
        Assert.Equal(7, npc[CreatureField.Hostile]); // no 0x10E write in Curse
        Assert.Equal(["NPC 80"], classRecalc);       // before the morale byte, on the loaded 0xF7
        Assert.Equal(["NPC B2"], statRecalc);
        Assert.DoesNotContain(rig.Host.Calls, c => c.StartsWith("Random", StringComparison.Ordinal));
        // tpov_00a1:35df: the monster's CPIC block into the member's slot 0x143 (tpov_012a:01d0), so it fights with the
        // monster's icon (the demo party's colours, DOSBox-X s130)
        Assert.Contains("LoadNpcIcon 24 1", rig.Host.Calls);
        NoHostHandOff(rig);
    }

    /// <summary>
    /// The surprise mask on Curse: a script's SAVE to $7ECB (the demo's script 82 stores 2 there before its COMBAT) is
    /// what the round start <c>tpov_008d:0000</c> reads at [DS:4FB6] + 0x596, and the fight loop clears it after the
    /// round start (<c>tpov_0057:0100</c>). PoR's $6DCB is no cell of Curse's. s130: the Client read $6DCB, so the
    /// demo's surprised dragons were not, and one of them acted first.
    /// </summary>
    [Fact]
    public void A_script_store_to_7ECB_surprises_the_monsters_in_the_round_start()
    {
        var a = Member("A");
        var m = Member("M");
        foreach (var c in new[] { a, m })
        {
            c[GoldBox.Core.Game.FightRules.InPlay] = 1;
            c[GoldBox.Core.Game.FightRules.Dex] = 10; // adjustment 0
        }
        m[GoldBox.Core.Game.FightRules.Hostile] = 1;
        var rig = Rig(new EclAsm().Op(EclOpcodes.Save, Imm8(2), Mem(0x7ECB)), Party(a));
        rig.Vm.Step();
        Assert.Equal(2, GoldBox.Core.Game.EncounterHost.ReadCell(rig.Memory, GoldBox.Core.Game.FightRules.SurpriseCell));
        var fight = new GoldBox.Core.Game.FightState();
        var items = new GoldBox.Core.Game.BaseItemTable(new byte[GoldBox.Core.Game.BaseItemTable.EntrySize * GoldBox.Core.Game.BaseItemTable.Count]);
        int Initiative(EclCharacter c)
        {
            var rec = fight.Record(c);
            GoldBox.Core.Game.FightRules.BeginRound(c, rec, fight, items, rig.Memory, _ => 5,
                GoldBox.Core.Game.NoFightEffects.Instance, cotab: true); // 1d6 = 6
            return rec.InitiativeValue;
        }
        Assert.Equal(6, Initiative(a));
        Assert.Equal(0, Initiative(m)); // 6 − 6
    }

    private static byte[]? ReadCotab(string name) =>
        File.Exists(Path.Combine(CotabData.Dir!, name)) ? File.ReadAllBytes(Path.Combine(CotabData.Dir!, name)) : null;

    /// <summary>
    /// ADDNPC on a real monster through the VM with the loader (tpov_00a1:329c) and the recalculations wired: the
    /// record equals the loader's, then 0x126 / 0x143, tpov_00fe:03c6 (no equipment), 0xF7 and tpov_00ed:0c20.
    /// </summary>
    [CotabFact]
    public void AddNpc_on_a_real_monster_loads_and_recalculates_its_record()
    {
        var ds = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        var cha = GoldBox.Data.Dax.DaxFile.Open(Path.Combine(CotabData.Dir!, "MON1CHA.DAX"));
        bool anyDerived = false;
        foreach (var e in cha.Entries)
        {
            var party = Party(Member("A"));
            party.Members[0][CreatureField.IconOrder] = 0;
            var rig = Rig(new EclAsm().Op(EclOpcodes.AddNpc, Imm8(e.Id), Imm8(100)), party);
            rig.Memory.Disk = 1;
            rig.Host.NpcFactory = id => GoldBox.Data.Module.Cotab.CotabNpcLoader.Load(ReadCotab, rig.Memory.Disk, (byte)id);
            GoldBox.Characters.CotabVmHooks.Attach(rig.Vm, ds, faithful: true);
            rig.Vm.Step();
            Assert.DoesNotContain(rig.AllDiagnostics, d => d.Contains("not wired", StringComparison.Ordinal));
            Assert.Equal(2, party.Members.Count);
            var npc = party.Current!;

            var loaded = GoldBox.Data.Module.Cotab.CotabNpcLoader.Load(ReadCotab, 1, e.Id)!;
            var r = loaded.Record.ToArray();
            var items = loaded.Items.Select(i => i.ToArray()).ToList();
            r[0x126] = e.Id;
            r[0x143] = 1;
            if (r[0xF7] > 0x7F)
                GoldBox.Characters.CotabPorImport.RecalcClassStats(r, ds, 7, items, new int?[13]);
            r[0xF7] = (100 >> 1) | 0x80;
            GoldBox.Characters.CotabPorImport.RecalcStats(r, items, ds);
            Assert.Equal(r, npc.Record);
            Assert.Equal(items, npc.Items);
            anyDerived |= Enumerable.Range(0, r.Length).Any(k => k is not (0x126 or 0x143 or 0xF7) && r[k] != loaded.Record[k]);
        }
        Assert.True(anyDerived, "the recalculations changed no byte of any monster");
    }

    [CotabFact]
    public void AddNpc_of_a_missing_monster_halts_the_program()
    {
        var cha = GoldBox.Data.Dax.DaxFile.Open(Path.Combine(CotabData.Dir!, "MON1CHA.DAX"));
        byte missing = Enumerable.Range(0, 256).Select(i => (byte)i).First(i => !cha.Contains(i));
        var party = Party(Member("A"));
        var rig = Rig(new EclAsm().Op(EclOpcodes.AddNpc, Imm8(missing), Imm8(100)), party);
        rig.Memory.Disk = 1;
        rig.Host.NpcFactory = id => GoldBox.Data.Module.Cotab.CotabNpcLoader.Load(ReadCotab, rig.Memory.Disk, (byte)id);
        rig.Vm.Step();
        Assert.True(rig.Vm.GameEnded);
        Assert.Single(party.Members);
        Assert.Equal(0, party.Members[0][CreatureField.Npc]); // the morale byte is not reached
    }

    [Fact]
    public void AddNpc_with_eight_members_leaves_the_current_record()
    {
        var members = Enumerable.Range(0, 8).Select(i => Member($"M{i}")).ToArray();
        var party = Party(members);
        party.CurrentIndex = 3;
        var before = members[3].Record.ToArray();
        var rig = Rig(new EclAsm().Op(EclOpcodes.AddNpc, Imm8(5), Imm8(9)), party);
        rig.Host.NpcFactory = _ => throw new InvalidOperationException("no load with 8 members");
        rig.Vm.Step();
        Assert.Equal(8, party.Members.Count);
        Assert.Equal(before, members[3].Record); // the program marks this member as an NPC (original-bugs.md)
        Assert.Contains(rig.AllDiagnostics, d => d.Contains("the party is full", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(47520, 10, 42767)] // 42768 exact: the Real product falls just short
    [InlineData(46650, 10, 41985)]
    [InlineData(31700, 158, 47151)] // −0.58: −18385.99… cut toward zero
    [InlineData(1000, 50, 500)]
    [InlineData(1234, 100, 0)]
    [InlineData(0, 30, 0)]
    public void Rob_money_is_the_Turbo_Pascal_Real_product(int w, int p, int expected) =>
        Assert.Equal(expected, EclPartyRules.RobMoney(w, p));
}
