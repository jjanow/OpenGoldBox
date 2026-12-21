using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Remove (<c>tpov_00a4:3b0a</c>), Drop (<c>:2668</c>) and Add (<c>:37a2</c>, with the join
/// <c>tpov_009e:1989</c>) as <see cref="EclPartyRules.RemoveCurrent"/>, <see cref="CokStartMenu"/> and
/// <see cref="CokSaveGame.Join"/> port them, against the program run under emulation
/// (<c>tools/scripts/cok_party_oracle.py</c> roster mode, private fixture <c>cok/program-v1.2/roster.json</c>): random
/// parties, current members, answers, roster files and picks.
/// </summary>
public class CokStartMenuProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "roster.json");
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
                Skip = "needs the private fixture cok/program-v1.2/roster.json";
        }
    }

    private static IEnumerable<JsonElement> Cases(string mode) =>
        JsonDocument.Parse(File.ReadAllBytes(File_!)).RootElement.GetProperty("cases").EnumerateArray()
            .Where(c => c.GetProperty("mode").GetString() == mode);

    private sealed record Rig(EclVm Vm, EclParty Party, List<EclCharacter> Start);

    private static Rig Setup(JsonElement k)
    {
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Cok12), new ScriptedEclHost());
        var party = vm.Memory.Party = new EclParty();
        var start = k.GetProperty("party").EnumerateArray()
            .Select(p => new EclCharacter(Convert.FromHexString(p.GetString()!), EclProfiles.Cok12.RecordSize)).ToList();
        party.Members.AddRange(start);
        party.CurrentIndex = k.GetProperty("current_in").ValueKind == JsonValueKind.Null ? -1 : k.GetProperty("current_in").GetInt32();
        SotsbSaveGame.Store(vm.Memory, CokSaveGame.PartySizeCell, (ushort)k.GetProperty("size").GetInt32());
        return new Rig(vm, party, start);
    }

    /// <summary>The members as the fixture lists them (case party index, −1 = joined by Add), the current one the
    /// same way (null = none), and $7F3E.</summary>
    private static string Outcome(Rig r)
    {
        string Id(EclCharacter c) => r.Start.IndexOf(c).ToString();
        var cur = r.Party.Current is { } c ? Id(c) : "null";
        return $"members [{string.Join(",", r.Party.Members.Select(Id))}] current {cur} size {SotsbSaveGame.Stored(r.Vm.Memory, CokSaveGame.PartySizeCell)}";
    }

    private static string Expected(JsonElement k)
    {
        var cur = k.GetProperty("current");
        return $"members [{string.Join(",", k.GetProperty("members").EnumerateArray().Select(m => m.GetInt32()))}] " +
               $"current {(cur.ValueKind == JsonValueKind.Null ? "null" : cur.GetInt32().ToString())} size {k.GetProperty("size_after").GetInt32()}";
    }

    [OracleFact]
    public void Remove_matches_the_program()
    {
        int n = 0;
        foreach (var k in Cases("remove"))
        {
            var cin = k.GetProperty("current_in");
            int listed = k.GetProperty("party").GetArrayLength();
            if (cin.ValueKind == JsonValueKind.Null || cin.GetInt32() >= listed)
            {
                // No current member, or one not in the list: nothing leaves and $7F3E stays; with none, the program
                // makes the head current (the menu offers R only with a current member, so the port has no such path),
                // and a current one not listed stays current
                Assert.Equal(Enumerable.Range(0, listed), k.GetProperty("members").EnumerateArray().Select(m => m.GetInt32()));
                Assert.Equal(k.GetProperty("size").GetInt32(), k.GetProperty("size_after").GetInt32());
                var after = k.GetProperty("current");
                if (cin.ValueKind == JsonValueKind.Null)
                    Assert.Equal<int?>(listed > 0 ? 0 : null, after.ValueKind == JsonValueKind.Null ? null : after.GetInt32());
                else
                    Assert.Equal(-1, after.GetInt32());
                n++;
                continue;
            }
            var r = Setup(k);
            // :3b0a: the fixture's p1 is the decompile's param_2 (0: $7F3E − 1), its p2 param_1 (the icon slot freed,
            // display only): the oracle pushes them in the Pascal order, the decompile lists them the other way
            if (r.Party.Current is not null)
                r.Vm.PartyRules.RemoveCurrent(countDown: k.GetProperty("p1").GetInt32() == 0);
            Assert.Equal(Expected(k), Outcome(r));
            n++;
        }
        Assert.Equal(100, n);
    }

    [OracleFact]
    public void Drop_matches_the_program()
    {
        int n = 0;
        foreach (var k in Cases("drop"))
        {
            var r = Setup(k);
            var log = new List<string>();
            if (r.Party.Current is { } c)
            {
                var a = k.GetProperty("answers").EnumerateArray().Select(x => x.GetString()).ToList();
                log.Add("yesno");
                bool sure = a[0] == "Y";
                if (sure)
                {
                    log.Add("yesno");
                    sure = a[1] == "Y";
                }
                var notice = CokStartMenu.Drop(c, sure);
                log.Add("message " + notice switch
                {
                    CokStartMenu.DropNotice.Dump => "dump",
                    CokStartMenu.DropNotice.Farewell => "farewell",
                    _ => "relief",
                });
                if (sure)
                    r.Vm.PartyRules.RemoveCurrent(countDown: true); // :3b0a(1, 0)
            }
            var want = k.GetProperty("log").EnumerateArray()
                .Where(l => l[0].GetString() is "yesno" or "message")
                .Select(l => l[0].GetString() == "message" ? "message " + l[1].GetString() : "yesno");
            Assert.Equal(string.Join("|", want), string.Join("|", log));
            Assert.Equal(Expected(k), Outcome(r));
            n++;
        }
        Assert.Equal(100, n);
    }

    [OracleFact]
    public void Add_matches_the_program()
    {
        int n = 0, joins = 0, refusals = 0;
        foreach (var k in Cases("add"))
        {
            var r = Setup(k);
            var files = k.GetProperty("files").EnumerateArray().Select(f => Convert.FromHexString(f.GetString()!)).ToList();
            var picks = k.GetProperty("picks").EnumerateArray().Select(p => p.GetInt32()).ToList();
            var marked = new bool[files.Count];
            var state = new CokStartMenu.AddState();
            var log = new List<string>();
            var joined = new List<string>();
            int pcs = 0;
            bool missing = false;
            int at = 0;
            if (files.Count > 0)
            {
                do
                {
                    if (at == picks.Count)
                    {
                        log.Add("menu E");
                        break;
                    }
                    int row = picks[at++];
                    log.Add($"menu {row} {marked[row]}");
                    if (marked[row])
                        continue;
                    log.Add($"load {row}");
                    var c = new EclCharacter(CokSaveGame.LoadRecord(files[row]), EclProfiles.Cok12.RecordSize);
                    marked[row] = true;
                    var (joins_, why, name, p) = CokStartMenu.AddTest(r.Party.Members, c,
                        SotsbSaveGame.Stored(r.Vm.Memory, CokSaveGame.PartySizeCell), state);
                    pcs = p;
                    if (joins_)
                    {
                        if (r.Party.Members.Count == 0)
                            SotsbSaveGame.Store(r.Vm.Memory, CokSaveGame.PartySizeCell, 0);
                        CokSaveGame.Join(r.Vm, r.Party, c, ref missing);
                        log.Add("icons");
                        joined.Add(Convert.ToHexString(c.Record, 0, 16).ToLowerInvariant() + " " + c[CokSaveGame.IconSlot]);
                        joins++;
                        continue;
                    }
                    marked[row] = false;
                    refusals++;
                    if (why is { } w)
                    {
                        log.Add(w switch
                        {
                            AddRefusal.SecondOfKind => "message paladin",
                            AddRefusal.TooMany => "message rangers",
                            _ => "message noevil " + Encoding.Latin1.GetString(name!, 1, name![0]),
                        });
                        if (w == AddRefusal.SecondOfKind)
                            log.Add("pause");
                    }
                    log.Add("freemem");
                }
                while (pcs < 6 && SotsbSaveGame.Stored(r.Vm.Memory, CokSaveGame.PartySizeCell) < 8);
            }
            var want = k.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind switch
                {
                    JsonValueKind.True => "True",
                    JsonValueKind.False => "False",
                    JsonValueKind.Number => x.GetInt32().ToString(),
                    _ => x.GetString(),
                })));
            Assert.Equal(string.Join("|", want), string.Join("|", log));
            var wantJoined = k.GetProperty("joined").EnumerateArray().Select(j => j[0].GetString() + " " + j[1].GetInt32());
            Assert.Equal(string.Join("|", wantJoined), string.Join("|", joined));
            Assert.Equal(Expected(k), Outcome(r));
            n++;
        }
        Assert.Equal(100, n);
        Assert.True(joins > 0 && refusals > 0, $"joins {joins}, refusals {refusals}");
    }

    [Fact]
    public void Roster_list_reads_the_npc_byte_not_the_programs_jewel_byte()
    {
        Assert.Equal(0xE7, CokStartMenu.RosterNpcByte());
        Assert.Equal(0xF7, CokStartMenu.RosterNpcByte(faithful: true));
    }

    [Fact]
    public void Join_takes_the_lowest_free_icon_slot_and_counts_the_party()
    {
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Cok12), new ScriptedEclHost());
        var party = new EclParty();
        bool missing = false;
        var a = new EclCharacter(null, EclProfiles.Cok12.RecordSize) { [CokSaveGame.IconSlot] = 9 };
        var b = new EclCharacter(null, EclProfiles.Cok12.RecordSize) { [0xE7] = 0x80 };
        CokSaveGame.Join(vm, party, a, ref missing);
        Assert.False(missing);
        CokSaveGame.Join(vm, party, b, ref missing);
        Assert.Equal((0, 1), (a[CokSaveGame.IconSlot], b[CokSaveGame.IconSlot]));
        Assert.Equal(2, SotsbSaveGame.Stored(vm.Memory, CokSaveGame.PartySizeCell));
        Assert.Equal(1, party.CurrentIndex);
        Assert.True(missing); // an NPC: tpov_00f7:0433, not attached on this VM
    }
}
