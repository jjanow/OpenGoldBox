using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;
using O = GoldBox.Core.Ecl.EclOpcodes;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's ECL opcode dispatcher <c>tpov_003e:386d</c> for all 256 opcode bytes, against the program
/// (tools/scripts/cok_ecl_dispatch_oracle.py): the bytes that reach a handler are the ones
/// <see cref="EclProfiles.Cok12"/>'s table handles, and each handler (cok-ecl.md section 2.3) gets exactly its opcodes.
/// 0x3C's handler is an empty frame, which our table leaves out (the program's loop would never end on it).
/// </summary>
public class CokEclDispatchProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("ecl_dispatch.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/ecl_dispatch.json";
        }
    }

    /// <summary>The handlers read in cok-ecl.md, with the opcodes whose C# case ports them.</summary>
    private static readonly Dictionary<string, byte[]> Handlers = new()
    {
        ["0050"] = [O.Exit], ["00eb"] = [O.Goto], ["0108"] = [O.Gosub], ["011d"] = [O.Compare],
        ["019a"] = [O.Add, O.Sub, O.Div, O.Mul], ["023d"] = [O.Random], ["029b"] = [O.Save], ["02e9"] = [O.LoadChar],
        ["0465"] = [O.LoadMon], ["03c9"] = [O.SetupMon], ["08d6"] = [O.Approach], ["0914"] = [O.Picture],
        ["0a11"] = [O.InputNum], ["0a57"] = [O.InputStr], ["0acf"] = [O.Print, O.PrintClr], ["0b6b"] = [O.Return],
        ["0bbf"] = [O.CmpAnd], ["0f9d"] = [O.VMenu], ["0c24"] = [O.IfEq, O.IfNe, O.IfLt, O.IfGt, O.IfLe, O.IfGe],
        ["12fe"] = [O.ClrMon], ["136c"] = [O.PartyStr], ["1517"] = [O.ChkParty], ["0c9a"] = [O.NewEcl],
        ["0cf4"] = [O.LoadFiles, O.LoadPieces], ["17b6"] = [O.PSurprise], ["1856"] = [O.Surprise], ["191c"] = [O.Combat],
        ["1c69"] = [O.OnGoto, O.OnGosub], ["1d21"] = [O.Treasure], ["229e"] = [O.Rob], ["23e5"] = [O.EncMenu],
        ["0ef3"] = [O.GetTable], ["116d"] = [O.HMenu], ["2adf"] = [O.Parley], ["329b"] = [O.Call], ["2c80"] = [O.Damage],
        ["0e84"] = [O.And, O.Or], ["2fe1"] = [O.SpriteOff], ["2b7e"] = [O.FindItem], ["303a"] = [O.PrintRet],
        ["3005"] = [O.Clock], ["0f51"] = [O.SaveTable], ["311c"] = [O.AddNpc], ["3473"] = [O.Program], ["30b6"] = [O.Who],
        ["2c33"] = [O.Delay], ["318b"] = [O.Spell], ["3516"] = [O.Protect], ["3063"] = [O.ClearBox], ["351b"] = [O.Dump],
        ["354f"] = [O.FindSpecial], ["35a3"] = [O.DestroyItems], ["36dc"] = [O.AddEp],
    };

    [OracleFact]
    public void Dispatcher_386d_matches_the_program_for_every_opcode()
    {
        var ran = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("handlers").EnumerateArray()
            .Select(o => o.EnumerateArray().Select(h => h.GetString()!).ToArray()).ToArray();
        Assert.Equal(256, ran.Length);
        for (int op = 0; op < 256; op++)
        {
            Assert.True(ran[op].Length <= 1, $"{op:X2} runs {ran[op].Length} handlers");
            Assert.Equal(ran[op].Length == 1 && op != O.Protect, EclProfiles.Cok12.Opcodes.IsHandled((byte)op));
        }
        var got = Enumerable.Range(0, 256).Where(op => ran[op].Length == 1).GroupBy(op => ran[op][0])
            .ToDictionary(g => g.Key, g => g.Select(op => (byte)op).ToArray());
        Assert.Equal(Handlers.Keys.Order(), got.Keys.Order());
        foreach (var (h, ops) in Handlers)
            Assert.Equal(ops.Order(), got[h].Order());
    }

    /// <summary>LOADPIECES <c>tpov_003e:0cf4</c>: 255 empties a slot's table entry (DS:6D86 + 4k; slots 1 and 3 are
    /// DS:6D8A and DS:6D92), 127 in o1 loads set 0 alone; $4BE9 (SotSB's third flag) is not read.</summary>
    [Theory]
    [InlineData(0, 0, 0, 10, 20, 30, "LoadWallSet 1 10|LoadWallSet 2 20|LoadWallSet 3 30")]
    [InlineData(1, 0, 0, 255, 255, 255, "LoadWallSet 1 empty|LoadWallSet 2 empty|LoadWallSet 3 empty")]
    [InlineData(0, 0, 0, 127, 20, 30, "LoadWallSet 1 0")]
    [InlineData(1, 1, 0, 255, 20, 127, "LoadWallSet 1 empty|LoadWallSet 3 empty")]
    [InlineData(1, 1, 1, 10, 20, 255, "LoadWallSet 1 10|LoadWallSet 3 empty")]
    public void Loadpieces_empties_slots_1_and_3(int f1, int f2, int f3, int o1, int o2, int o3, string expected)
    {
        var rig = VmRig.Of(new EclAsm(0x8000).Op(O.LoadPieces, Imm8(o1), Imm8(o2), Imm8(o3)).Op(O.Exit), null, m =>
        {
            m.Write(0x4BE7, (ushort)f1);
            m.Write(0x4BE8, (ushort)f2);
            m.Write(0x4BE9, (ushort)f3);
        }, EclProfiles.Cok12);
        rig.Run();
        Assert.Equal(expected.Split('|'), rig.Host.Calls.Where(c => c.StartsWith("LoadWallSet", StringComparison.Ordinal)));
    }

    /// <summary>ADDNPC <c>tpov_003e:311c</c>: the loader <c>tpov_009e:18fc</c> puts the monster's CPIC block into the
    /// new member's icon slot (record +0x137); the id goes to +0x115.</summary>
    [Fact]
    public void Addnpc_loads_the_monsters_icon_into_the_members_slot()
    {
        static EclCharacter Member(string name) =>
            new(new byte[CreatureLayout.Cok.RecordSize], CreatureLayout.Cok.RecordSize, CreatureLayout.Cok) { Name = name };
        var npc = Member("NPC");
        var party = new EclParty { CurrentIndex = 0 };
        party.Members.Add(Member("A"));
        var rig = VmRig.Of(new EclAsm(0x8000).Op(O.AddNpc, Imm8(24), Imm8(100)).Op(O.Exit), null,
            m => m.Party = party, EclProfiles.Cok12);
        rig.Host.NpcFactory = _ => npc;
        rig.Run();
        Assert.Same(npc, party.Current);
        Assert.Equal(24, npc.Record[0x115]);
        Assert.Equal(1, npc.Record[0x137]);
        Assert.Contains("LoadNpcIcon 24 1", rig.Host.Calls);
    }
}
