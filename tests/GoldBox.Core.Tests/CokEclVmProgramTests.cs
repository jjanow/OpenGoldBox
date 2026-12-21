using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's ECL VM core (tpov_004e: classifier :0718, reader :0fca, writer :0e06, value fetch :0168 with the loader
/// :0032, type-0x81 text :14fc, IF-skip :1e74 with the packed-text decode :1354 / :06f0, GOSUB push :1b63, script init
/// :01e8) run under emulation (<c>tools/scripts/cok_ecl_vm_oracle.py</c>, private fixture program-v1.2/ecl_vm.json)
/// and replayed through <see cref="EclMemory"/> and <see cref="EclVm"/> on <see cref="EclProfiles.Cok12"/>.
/// </summary>
public class CokEclVmProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "ecl_vm.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/ecl_vm.json";
        }
    }

    private static JsonElement Part(string name)
    {
        var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        return doc.RootElement.GetProperty(name).Clone();
    }

    private static VmRig Rig() => VmRig.Of(new EclAsm(0x8000), null, null, EclProfiles.Cok12);

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    private static void SetState(EclMemory m, JsonElement st)
    {
        m.Position.X = (byte)I(st, "x");
        m.Position.Y = (byte)I(st, "y");
        m.Position.Facing = (byte)I(st, "facing");
        m.Position.WallAhead = (byte)I(st, "wall");
        m.Position.EventByte = (byte)I(st, "event");
        m.StoreRaw(0x4BE6, (ushort)I(st, "viewflag"));
        m.GameMode = (byte)I(st, "mode");
        m.PreviousGameMode = (byte)I(st, "prev");
        m.ViewRedrawFlags = ViewRedraw.None;
        m.SpecialWriteValues.Clear();
    }

    private static void Check(List<string> fails, int n, bool ok, string what)
    {
        if (!ok)
            fails.Add($"case {n}: {what}");
    }

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Region_classes_match_the_classifier()
    {
        var m = Rig().Memory;
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("classify").EnumerateArray())
        {
            n++;
            ushort a = (ushort)c[0].GetInt32();
            int cls = m.Region(a) switch { "4B00" => 0, "7C00" => 1, "7A00" => 2, "script" => 3, _ => 4 };
            Check(fails, n, cls == c[1].GetInt32(), $"${a:X4}: class {cls}, program {c[1].GetInt32()}");
        }
        Done(fails, n, 90);
    }

    [OracleFact]
    public void Reads_match_the_reader()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("read").EnumerateArray())
        {
            n++;
            var m = Rig().Memory;
            ushort a = (ushort)I(c, "addr");
            if (a != 0x4BE6 && m.Cell(a) is not null)
                m.StoreRaw(a, (ushort)I(c, "cell"));
            SetState(m, c.GetProperty("state"));
            ushort v = m.Read(a);
            Check(fails, n, v == I(c, "value"), $"read ${a:X4}: {v}, program {I(c, "value")}");
        }
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Writes_match_the_writer()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("write").EnumerateArray())
        {
            n++;
            var m = Rig().Memory;
            ushort a = (ushort)I(c, "addr"), value = (ushort)I(c, "value");
            SetState(m, c.GetProperty("state"));
            m.Write(a, value);
            var p = c.GetProperty("prog");
            string at = $"write ${a:X4} = {value}";
            if (c.TryGetProperty("cell", out var cell))
                Check(fails, n, m.Cell(a) == cell.GetInt32(), $"{at}: cell {m.Cell(a)}, program {cell.GetInt32()}");
            var flags = m.ViewRedrawFlags;
            Check(fails, n, flags.HasFlag(ViewRedraw.Sky) == (I(p, "8852") != 0), $"{at}: sky flag {flags}");
            Check(fails, n, flags.HasFlag(ViewRedraw.Position) == (I(p, "8850") != 0), $"{at}: position flag {flags}");
            Check(fails, n, flags.HasFlag(ViewRedraw.Backdrop) == (I(p, "884F") != 0), $"{at}: backdrop flag {flags}");
            Check(fails, n, m.GameMode == I(p, "4B49") && m.PreviousGameMode == I(p, "4B4A"),
                $"{at}: modes {m.GameMode}/{m.PreviousGameMode}, program {I(p, "4B49")}/{I(p, "4B4A")}");
            Check(fails, n, m.Position.X == I(p, "6D85") && m.Position.Y == I(p, "6D86") && m.Position.Facing == I(p, "6D87"),
                $"{at}: position {m.Position.X},{m.Position.Y},{m.Position.Facing}");
            foreach (var (cellAddr, ds) in new[] { (0x03DE, "8834"), (0x00B8, "8836"), (0x00B9, "8838"), (0xC059, "72D0"), (0xC05F, "72D1") })
            {
                m.SpecialWriteValues.TryGetValue((ushort)cellAddr, out var got);
                Check(fails, n, got == I(p, ds), $"{at}: ${cellAddr:X4} = {got}, program DS:{ds} = {I(p, ds)}");
            }
        }
        Done(fails, n, 400);
    }

    [OracleFact]
    public void Operand_values_match_the_value_fetch()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("fetch").EnumerateArray())
        {
            n++;
            var rig = Rig();
            var m = rig.Memory;
            int t = I(c, "type"), a = I(c, "operand");
            var cell = c.GetProperty("cell");
            if (t is 1 or 3 && cell.ValueKind == JsonValueKind.Number)
                m.StoreRaw((ushort)a, (ushort)cell.GetInt32());
            if (t == 0x81)
            {
                int k = 0;
                foreach (var w in cell.EnumerateArray())
                    m.StoreRaw((ushort)(a + k++), (ushort)w.GetInt32());
            }
            SetState(m, c.GetProperty("state"));
            // ADD operand, 0, $4B10 at $8100: the value fetch of operand 1 lands in $4B10.
            var code = new List<byte> { EclOpcodes.Add, (byte)t, (byte)a };
            if (t != 0)
                code.Add((byte)(a >> 8));
            code.AddRange([0, 0, 1, 0x10, 0x4B]);
            for (int i = 0; i < code.Count; i++)
                m.StoreRaw((ushort)(0x8100 + i), code[i]);
            if (a == 0x4B10 && t is 1 or 3)
                continue;
            rig.Vm.Pc = 0x8100;
            rig.Vm.Step();
            ushort got = m.Read(0x4B10);
            Check(fails, n, got == I(c, "value"), $"type {t:X2} operand {a:X4}: {got}, program {I(c, "value")}");
        }
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Texts_match_the_type_81_reader()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("text").EnumerateArray())
        {
            n++;
            var m = Rig().Memory;
            int a = I(c, "addr"), k = 0;
            foreach (var w in c.GetProperty("cells").EnumerateArray())
                m.StoreRaw((ushort)(a + k++), (ushort)w.GetInt32());
            string want = Latin(Convert.FromHexString(c.GetProperty("text").GetString()!));
            string got = m.ReadText((ushort)a);
            Check(fails, n, got == want, $"text ${a:X4}: \"{got}\", program \"{want}\"");
        }
        Done(fails, n, 120);
    }

    private static string Latin(byte[] b) => new(b.Select(x => (char)x).ToArray());

    [OracleFact]
    public void If_skips_and_packed_texts_match_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("skip").EnumerateArray())
        {
            n++;
            var code = Convert.FromHexString(c.GetProperty("code").GetString()!);
            int want = I(c, "pc");
            var rig = Rig();
            rig.Memory.StoreRaw(0x8200, EclOpcodes.IfEq);
            for (int i = 0; i < code.Length; i++)
                rig.Memory.StoreRaw((ushort)(0x8201 + i), code[i]);
            rig.Vm.Pc = 0x8200;
            rig.Vm.Step(); // flags clear after the init: IFEQ is false and skips the instruction at $8201
            int got = rig.Vm.Pc - 0x8201;
            Check(fails, n, got == want, $"skip of opcode {code[0]:X2}: {got} bytes, program {want}");
            // The loader's slots: a packed text (type 0x80) decoded as the operand loader does, a type-0x81 text from
            // empty cells.
            var texts = c.GetProperty("texts").EnumerateArray().Select(x => x.GetString()!).ToArray();
            int p = 1, slot = 0;
            while (p < want && slot < texts.Length)
            {
                byte t = code[p];
                if (t == 0x80)
                {
                    int len = code[p + 1];
                    string got80 = EclText.Slot(EclText.Unpack(code.AsSpan(p + 2, len)));
                    string want80 = Latin(Convert.FromHexString(texts[slot++]));
                    Check(fails, n, got80 == want80, $"packed text {Convert.ToHexString(code, p + 2, len)}: \"{got80}\", program \"{want80}\"");
                    p += 2 + len;
                }
                else
                {
                    if (t == 0x81)
                        slot++;
                    p += t is 1 or 2 or 3 or 0x81 ? 3 : 2;
                }
            }
        }
        Done(fails, n, 500);
    }

    [OracleFact]
    public void Compare_flags_match_the_number_and_string_compares()
    {
        // COMPARE handler tpov_003e:011d: numbers through :1afd (unsigned, operand 1 against operand 2), texts through
        // :1a27 (Pascal string order); flags DS:72E0-72E5 = eq, ne, lt, gt, le, ge.
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("compare").EnumerateArray())
        {
            n++;
            var code = Convert.FromHexString(c.GetProperty("code").GetString()!);
            var rig = Rig();
            foreach (var cell in c.GetProperty("cells").EnumerateObject())
                rig.Memory.StoreRaw(Convert.ToUInt16(cell.Name, 16), (ushort)cell.Value.GetInt32());
            rig.Memory.StoreRaw(0x8400, EclOpcodes.Compare);
            for (int i = 1; i < code.Length; i++)
                rig.Memory.StoreRaw((ushort)(0x8400 + i), code[i]);
            rig.Vm.Pc = 0x8400;
            rig.Vm.Step();
            var want = c.GetProperty("flags").EnumerateArray().Select(x => x.GetInt32() != 0).ToArray();
            var got = rig.Vm.Flags.ToArray();
            Check(fails, n, got.SequenceEqual(want),
                $"COMPARE {Convert.ToHexString(code, 1, code.Length - 1)}: [{string.Join(",", got.Select(x => x ? 1 : 0))}], program [{string.Join(",", want.Select(x => x ? 1 : 0))}]");
            Check(fails, n, rig.Vm.Pc - 0x8400 == I(c, "pc"), $"COMPARE {Convert.ToHexString(code)}: PC +{rig.Vm.Pc - 0x8400}, program +{I(c, "pc")}");
        }
        Done(fails, n, 240);
    }

    [OracleFact]
    public void Gosub_pushes_the_next_pc_and_jumps_to_the_raw_word()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("gosub").EnumerateArray())
        {
            n++;
            var rig = Rig();
            byte[] code = [EclOpcodes.Gosub, (byte)I(c, "type"), (byte)I(c, "lo"), (byte)I(c, "hi")];
            for (int i = 0; i < code.Length; i++)
                rig.Memory.StoreRaw((ushort)(0x8300 + i), code[i]);
            rig.Vm.Pc = 0x8300;
            rig.Vm.Step();
            Check(fails, n, rig.Vm.Pc == I(c, "pc") && rig.Vm.GosubStack.First() == I(c, "saved"),
                $"GOSUB {Convert.ToHexString(code)}: pc {rig.Vm.Pc:X4} saved {rig.Vm.GosubStack.First():X4}, program {I(c, "pc"):X4} {I(c, "saved"):X4}");
        }
        Done(fails, n, 60);
    }

    [OracleFact]
    public void Script_init_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("init").EnumerateArray())
        {
            n++;
            var rig = Rig();
            var m = rig.Memory;
            var script = Convert.FromHexString(c.GetProperty("script").GetString()!);
            for (int i = 0; i < script.Length; i++)
                m.StoreRaw((ushort)(0x8000 + i), script[i]);
            foreach (var b in c.GetProperty("before").EnumerateObject())
                m.StoreRaw(Convert.ToUInt16(b.Name, 16), (ushort)b.Value.GetInt32());
            m.ViewRedrawFlags = ViewRedraw.None;
            m.SpecialWriteValues.Clear();
            rig.Vm.LoadingSave = I(c, "loading") != 0;
            rig.Vm.InitScript();
            foreach (var w in c.GetProperty("after").EnumerateObject())
            {
                ushort a = Convert.ToUInt16(w.Name, 16);
                Check(fails, n, m.Cell(a) == w.Value.GetInt32(), $"init ${a:X4}: {m.Cell(a)}, program {w.Value.GetInt32()}");
            }
            var p = c.GetProperty("prog");
            for (int k = 0; k < 5; k++)
            {
                int want = I(p, $"{0x4B39 + 2 * k:X4}");
                Check(fails, n, rig.Vm.Vectors[k] == want, $"vector {k}: {rig.Vm.Vectors[k]:X4}, program {want:X4}");
            }
            Check(fails, n, rig.Vm.Pc == I(p, "4B43"), $"pc {rig.Vm.Pc:X4}, program {I(p, "4B43"):X4}");
            Check(fails, n, m.SpecialWriteValues[0xC059] == I(p, "72D0") && m.SpecialWriteValues[0xC05F] == I(p, "72D1"),
                "colour bytes");
            Check(fails, n, m.ViewRedrawFlags.HasFlag(ViewRedraw.Backdrop) == (I(p, "884F") != 0), "backdrop flag");
        }
        Done(fails, n, 16);
    }

    /// <summary>
    /// CALL $C01E (<c>tpov_004e:1bed</c>): one square forward with the signed-byte wrap (0 and below to 15, 15 and above
    /// to 0), no move for a facing other than 0/2/4/6, and DS:8850 := 1 (the view redraw owed to the next CALL $2E10:
    /// <see cref="ViewRedraw.Position"/>). The oracle checks the two map readers get the new square and the facing.
    /// </summary>
    [OracleFact]
    public void Step_forward_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("step").EnumerateArray())
        {
            n++;
            var m = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            var host = new EncounterHost(m, new ScriptedEclHost(), new ScriptedEncounterUi(), new RecordingCombatRunner())
            {
                CurrentBlock = () => 1,
            };
            m.Position.X = (byte)I(c, "x");
            m.Position.Y = (byte)I(c, "y");
            m.Position.Facing = (byte)I(c, "facing");
            host.Call(EncounterHost.CallStepForward);
            bool redraw = m.ViewRedrawFlags.HasFlag(ViewRedraw.Position);
            Check(fails, n, m.Position.X == I(c, "nx") && m.Position.Y == I(c, "ny") && redraw == (I(c, "redraw") != 0),
                $"({I(c, "x")}, {I(c, "y")}) facing {I(c, "facing")}: ({m.Position.X}, {m.Position.Y}) redraw {redraw}, "
                + $"program ({I(c, "nx")}, {I(c, "ny")}) {I(c, "redraw")}");
        }
        Done(fails, n, 200);
    }

    private sealed class Walls(Dictionary<(int, int, int), int> walls) : IWallMap
    {
        public int WallType(int x, int y, int face) => walls.GetValueOrDefault((x, y, face));
    }

    /// <summary>
    /// The view distance <c>tpov_004e:04a9</c> (COMBAT's cap on $7EC1) through <see cref="EncounterHost.ViewDistance"/>:
    /// outdoors ($4BE6 = 0) $7EC1 := 2 and 2; else the squares ahead up to two while no wall faces the party (the wall
    /// reader tpov_010b:06a2 trapped in the oracle, answering from the case's table), $7EC1 untouched.
    /// </summary>
    [OracleFact]
    public void View_distance_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("view").EnumerateArray())
        {
            n++;
            var walls = new Dictionary<(int, int, int), int>();
            foreach (var w in c.GetProperty("walls").EnumerateArray())
                walls[(w[0].GetInt32(), w[1].GetInt32(), w[2].GetInt32())] = w[3].GetInt32();
            var m = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            var host = new EncounterHost(m, new ScriptedEclHost(), new ScriptedEncounterUi(), new RecordingCombatRunner())
            {
                CurrentBlock = () => 1,
                Map = new Walls(walls),
            };
            m.Position.X = (byte)I(c, "x");
            m.Position.Y = (byte)I(c, "y");
            m.Position.Facing = (byte)I(c, "facing");
            m.StoreRaw(0x4BE6, (ushort)I(c, "viewflag"));
            EncounterHost.WriteCell(m, EncounterHost.Distance, 0x1234);
            int d = host.ViewDistance();
            int cell = EncounterHost.ReadCell(m, EncounterHost.Distance);
            Check(fails, n, d == I(c, "al") && cell == I(c, "distance"),
                $"({I(c, "x")}, {I(c, "y")}) facing {I(c, "facing")} flag {I(c, "viewflag")}: {d} / {cell:X}, program {I(c, "al")} / {I(c, "distance"):X}");
        }
        Done(fails, n, 240);
    }

    /// <summary>
    /// The movement range <c>tpov_004e:1f8b</c> (ENCMENU's fastest and slowest over the list at DS:609A) against
    /// <see cref="EncounterRules.PartySpeed"/>: movement rec 0x198, doubled (byte shift) with effect 0x27, else halved
    /// with 0x2A, both ends starting from the first record's raw byte.
    /// </summary>
    [OracleFact]
    public void Movement_range_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("speed").EnumerateArray())
        {
            n++;
            var list = new List<EclCharacter>();
            foreach (var r in c.GetProperty("records").EnumerateArray())
            {
                var ch = new EclCharacter(new byte[CokEclMonsters.RecordSize], CokEclMonsters.RecordSize, CreatureLayout.Cok);
                ch[CreatureField.Movement] = (byte)I(r, "move");
                foreach (var id in r.GetProperty("effects").EnumerateArray())
                    ch.Effects.Add([(byte)id.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
                list.Add(ch);
            }
            var (fast, slow) = EncounterRules.PartySpeed(list);
            Check(fails, n, fast == I(c, "fastest") && slow == I(c, "slowest"),
                $"{fast}/{slow}, program {I(c, "fastest")}/{I(c, "slowest")}");
        }
        Done(fails, n, 200);
    }

    /// <summary>
    /// SAVE of a text (<c>tpov_004e:1138</c>): the bytes go to addr, addr+1, ... and a 0 after them in the region's
    /// array, $7C00 itself takes the current character's name (at most 15), other addresses store nothing.
    /// </summary>
    [OracleFact]
    public void Text_saves_match_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Part("savetext").EnumerateArray())
        {
            n++;
            var rig = Rig();
            var m = rig.Memory;
            m.Party = new EclParty { CurrentIndex = 0 };
            m.Party.Members.Add(new EclCharacter { Name = "OLD" });
            ushort a = (ushort)I(c, "addr");
            var bytes = Convert.FromHexString(c.GetProperty("text").GetString()!);
            string text = new(bytes.Select(b => (char)b).ToArray());
            var cells = c.TryGetProperty("cells", out var cs) ? cs.EnumerateArray().Select(v => v.GetInt32()).ToArray() : [];
            for (int j = 0; j < cells.Length; j++)
                m.StoreRaw((ushort)(a + j), 0x5A); // the program's cells were filled before the save; all are rewritten
            m.WriteText(a, text);
            if (c.TryGetProperty("name", out var nm))
            {
                string want = new(Convert.FromHexString(nm.GetString()!).Select(b => (char)b).ToArray());
                Check(fails, n, m.Party.Current!.Name == want, $"${a:X4} name \"{m.Party.Current!.Name}\", program \"{want}\"");
                continue;
            }
            for (int j = 0; j < cells.Length; j++)
                Check(fails, n, m.Cell((ushort)(a + j)) == cells[j], $"${a:X4}+{j}: {m.Cell((ushort)(a + j))}, program {cells[j]}");
        }
        Done(fails, n, 240);
    }
}
