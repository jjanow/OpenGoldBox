using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// CoK's camp Alter against the program (<c>tools/scripts/cok_campalter_oracle.py</c>, random parties and key scripts):
/// the moves <c>tpov_009a:1cea</c> / <c>:1e42</c>, Order <c>:1fc1</c>, Drop <c>:2126</c>, Level <c>:2272</c> and Speed
/// <c>:2384</c>, run through the Client's own screens on a CoK trade context.
/// </summary>
public sealed class CokCampAlterProgramTests
{
    private static string? File_
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (Path.Combine(d.FullName, "tests/fixtures-private/cok/program-v1.2/campalter.json") is var p && File.Exists(p))
                    return p;
            return null;
        }
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture campalter.json";
        }
    }

    private sealed class Stop : Exception;

    private static string Text(IEnumerable<int> order, int current, int speed, int level) =>
        string.Join(",", order) + "|" + current + " speed " + speed + " level " + level;

    [OracleFact]
    public void Order_drop_speed_level_and_the_moves_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        var kinds = new Dictionary<string, int>();
        int n = 0;
        foreach (var t in doc.RootElement.GetProperty("trials").EnumerateArray())
        {
            n++;
            string kind = t.GetProperty("kind").GetString()!;
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            var log = t.GetProperty("log").EnumerateArray().ToList();
            var keys = new Queue<(int Key, bool Ext)>(log.Where(x => x[0].GetString() == "key").Select(x => (x[1].GetInt32(), x[2].GetInt32() != 0)));
            var answers = new Queue<string>(log.Where(x => x[0].GetString() == "yesno").Select(x => x[1].GetString()!));
            var members = t.GetProperty("play").EnumerateArray().Select((p, i) =>
            {
                var c = new EclCharacter(new byte[CreatureLayout.Cok.RecordSize], CreatureLayout.Cok.RecordSize, CreatureLayout.Cok) { Name = "M" + i };
                c[0x189] = p.GetByte();
                return c;
            }).ToList();
            var start = t.GetProperty("start");
            var got = new List<string>();
            object? Ask(PlayerRequest r)
            {
                if (r is not ChoiceRequest c)
                    return null;
                if (kind is not ("speed" or "level") && c.Hotkeys is null or "YN")
                {
                    got.Add("yesno");
                    return answers.Dequeue() == "Y" ? 0 : 1;
                }
                while (keys.TryDequeue(out var k))
                {
                    if (!k.Ext)
                        return k.Key == 0 ? c.CancelIndex ?? c.Items.Count - 1
                            : (c.Hotkeys ?? string.Concat(c.Items.Select(w => w[0]))).IndexOf((char)k.Key);
                    if (k.Key == 0x48 && c.UpAnswer is { } up)
                        return up;
                    if (k.Key == 0x50 && c.DownAnswer is { } down)
                        return down;
                    if (c.ExtendedKeysPickFirst && c.SotsbMemberKeys)
                        return ChoiceRequest.FirstMember;
                    // no meaning on this menu: the program redraws and asks again
                }
                throw new Stop();
            }
            var party = new EclParty();
            party.Members.AddRange(members);
            party.CurrentIndex = start.GetProperty("current").GetInt32();
            var trade = new TradeContext
            {
                Dialog = new Dialog(Ask, new TextWindow()) { SotsbMemberKeys = () => true }, Text = new GameText(), Party = party,
                Pool = new uint[7], Treasure = [], Random = _ => 0, CokItemRules = true,
            };
            var basis = CampScreenTests.Camp(trade, new EclMemory(profile: EclProfiles.Cok12));
            var camp = new CampContext
            {
                Trade = trade, State = basis.State, Spells = basis.Spells, Rest = basis.Rest, Memory = basis.Memory, Cast = basis.Cast,
                Quit = () =>
                {
                    got.Add("quit");
                    throw new Stop();
                },
            };
            int level = start.GetProperty("level").GetInt32();
            camp.Memory.GameSpeed = start.GetProperty("speed").GetByte();
            try
            {
                switch (kind)
                {
                    case "up": CampParty.MoveUp(party); break;
                    case "down": CampParty.MoveDown(party); break;
                    case "order": CampScreens.Order(camp); break;
                    case "drop": CampScreens.Drop(camp); break;
                    case "speed": CampScreens.Speed(camp); break;
                    default:
                        // the shipped LEVEL menu; a level outside 1-5 never occurs here
                        GoldBox.Core.Shell.ShellAlter.Level(trade.Dialog,
                            new DifficultyRule(() => (DifficultyLevel)(level - 1), l => level = (int)l + 1), i => trade.SelectMember(i));
                        break;
                }
            }
            catch (Stop)
            {
            }
            var end = t.GetProperty("end");
            bool quit = log.Any(x => x[0].GetString() == "quit");
            var wantLog = log.Select(x => x[0].GetString()!).Where(x => x is "yesno" or "quit");
            // The quit's removal is done before the halt; nothing reads the list after it.
            string want = quit ? "quit" : Text(end.GetProperty("order").EnumerateArray().Select(x => x.GetInt32()),
                end.GetProperty("current").GetInt32(), end.GetProperty("speed").GetInt32(), end.GetProperty("level").GetInt32());
            string have = got.Contains("quit") ? "quit" : Text(party.Members.Select(m => members.IndexOf(m)), party.Current is { } cur ? members.IndexOf(cur) : -1, camp.Memory.GameSpeed, level);
            if (want != have || !wantLog.SequenceEqual(got))
                fails.Add($"{n} {kind} from {start}: program {want} {string.Join(",", wantLog)}, client {have} {string.Join(",", got)}; log {string.Join(" ", log)}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}\n" + string.Join("\n", fails.Take(8)));
        Assert.Equal(6, kinds.Count);
        Assert.Equal(900, n);
    }
}
