using System.IO.Compression;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// Death Knights' camp menus and the vault's menu against the program (tools/scripts/dkk_camp_menu_oracle.py, random parties and
/// key scripts; fixture dkk/program-v1.10/camp_menu.json.gz): the moves <c>tpov_0057:1b21</c> / <c>:1c79</c>, Order <c>:1d98</c>,
/// Drop <c>:1f14</c>, Level <c>:2045</c>, Speed <c>:20d3</c>, Scribe <c>:115d</c>, Memorize <c>:0f67</c>, the camp Save's count
/// (<c>:3106</c>) and the vault <c>tpov_0032:000e</c>, through the Client's own screens and the rules they call.
/// </summary>
public sealed class DkkCampMenuProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "camp_menu.json.gz") is var p && File.Exists(p))
                return p;
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute(bool game = false)
        {
            if (File_ is null)
                Skip = "needs the private fixture camp_menu.json.gz";
            else if (game && !DkkData.Present)
                Skip = "GOLDBOX_DKK_DIR not set: needs Death Knights' spell table";
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var z = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        return JsonDocument.Parse(z);
    });

    private static JsonElement[] Trials(params string[] kinds) =>
        [.. Doc.Value.RootElement.GetProperty("trials").EnumerateArray().Where(t => kinds.Contains(t.GetProperty("kind").GetString()))];

    private static int[] Ints(JsonElement t) => [.. t.EnumerateArray().Select(x => x.GetInt32())];
    private static int Int(JsonElement t, string name) => t.GetProperty(name).GetInt32();

    private sealed class Stop : Exception;

    private static TradeContext Trade(Func<PlayerRequest, object?> ask, EclParty party) => new()
    {
        Dialog = new Dialog(ask, new TextWindow()) { SotsbMemberKeys = () => true }, Text = new GameText(), Party = party, Pool = new uint[7],
        Treasure = [], Random = _ => 0, Cotab = true, CokItemRules = true, CokMemberPick = true, Dkk = true, CotabRecalculate = _ => { },
        Effects = new EffectHandlers(_ => 0) { List = () => party.Members, CurrentCharacter = () => party.Current, Cotab = true, Cok = true, Dkk = true },
    };

    private static EclParty Party(int count, int current, Func<int, byte> play)
    {
        var p = new EclParty();
        for (int i = 0; i < count; i++)
        {
            var c = new EclCharacter(new byte[436], 436, CreatureLayout.Dkk) { Name = "M" + i };
            c[0xC8] = play(i);
            p.Members.Add(c);
        }
        p.CurrentIndex = current;
        return p;
    }

    /// <summary>The program's keys as this menu's answers; a key without a meaning here is passed over, as the program asks again.</summary>
    private static int Answer(ChoiceRequest c, Queue<(int Key, bool Ext, int[] Offered)> keys)
    {
        while (keys.TryDequeue(out var k))
        {
            if (!k.Ext)
                return Array.IndexOf(k.Offered, k.Key);
            if (k.Key == 0x1B)
                return c.CancelIndex ?? c.Items.Count - 1;
            if (k.Key == 0x48 && c.UpAnswer is { } up)
                return up;
            if (k.Key == 0x50 && c.DownAnswer is { } down)
                return down;
            if (c.ExtendedKeysPickFirst && c.SotsbMemberKeys)
                return ChoiceRequest.FirstMember;
        }
        throw new Stop();
    }

    private static Queue<(int, bool, int[])> Keys(JsonElement[] log) =>
        new(log.Where(x => x[0].GetString() == "key").Select(x => (x[1].GetInt32(), x[2].GetInt32() != 0, Ints(x[3]))));

    /// <summary>A Death Knights game whose machine the camp's cells live in.</summary>
    private static PorGame NewGame()
    {
        var content = new DkkGameDirectory(DkkData.Dir!);
        PorGame? game = null;
        var player = new ClientPlayer(new ScriptRunner(), () => game!.Memory) { Game = () => game };
        return game = PorGame.CokNewGame(content, PorViewArt.Load(content), new EclParty(), new PorPlayer(player, player, player, player, QuickFight: true, Qol: player.Qol), 1);
    }

    [OracleFact(game: true)]
    public void Order_drop_level_speed_and_the_moves_match_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        var game = NewGame();
        foreach (var t in Trials("up", "down", "order", "drop", "level", "speed"))
        {
            n++;
            string kind = t.GetProperty("kind").GetString()!;
            var log = t.GetProperty("log").EnumerateArray().ToArray();
            var (keys, start, end) = (Keys(log), t.GetProperty("start"), t.GetProperty("end"));
            var answers = new Queue<int>(log.Where(x => x[0].GetString() == "yesno").Select(x => x[1].GetInt32()));
            var play = Ints(t.GetProperty("play"));
            var party = Party(play.Length, Int(start, "current"), i => (byte)play[i]);
            var members = party.Members.ToList();
            var got = new List<string>();
            var trade = Trade(r =>
            {
                if (r is not ChoiceRequest c)
                    return null;
                if (kind != "drop")
                    return Answer(c, keys);
                got.Add("yesno");
                return answers.Dequeue() != 0 ? 0 : 1;
            }, party);
            var basis = CampScreenTests.Camp(trade, new EclMemory(profile: EclProfiles.Dkk110));
            var camp = new CampContext
            {
                Trade = trade, State = basis.State, Spells = basis.Spells, Rest = basis.Rest, Memory = basis.Memory, Cast = basis.Cast,
                Care = new CampCareOptions { Level = () => game.CokLevel, SetLevel = l => game.CokLevel = l }, // ClientPlayer.CokCampCare
                Quit = () =>
                {
                    got.Add("quit");
                    throw new Stop();
                },
            };
            game.Memory.StoreRaw(0x4CF4, (ushort)Int(start, "level"));
            camp.Memory.GameSpeed = (byte)Int(start, "speed");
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
                        ShellAlter.Level(trade.Dialog, CampCare.LevelRule(camp), i => trade.SelectMember(i));
                        break;
                }
            }
            catch (Stop)
            {
            }
            var asked = log.Select(x => x[0].GetString()!).Where(x => x is "yesno" or "quit");
            bool quit = log.Any(x => x[0].GetString() == "quit");
            string want = quit ? "quit" : $"{string.Join(",", Ints(end.GetProperty("order")))}|{Int(end, "current")} {Int(end, "speed")} {Int(end, "level")}";
            string have = got.Contains("quit") ? "quit"
                : $"{string.Join(",", party.Members.Select(m => members.IndexOf(m)))}|{(party.Current is { } cur ? members.IndexOf(cur) : -1)} {camp.Memory.GameSpeed} {game.Memory.Read(0x4CF4)}";
            if (want != have || !asked.SequenceEqual(got))
                fails.Add($"{kind} from {start}: program {want} {string.Join(",", asked)}, client {have} {string.Join(",", got)}; log {string.Join(" ", log)}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}\n" + string.Join("\n", fails.Take(8)));
        Assert.Equal(600, n);
    }

    private static (EclCharacter Who, CampSpells Spells, CokCampSpells Slots) Reader(JsonElement t)
    {
        var table = DkkFight.Kit(new DkkGameDirectory(DkkData.Dir!))!.Spells;
        var c = new EclCharacter(Convert.FromHexString(t.GetProperty("rec").GetString()!), 436, CreatureLayout.Dkk);
        c.Items.AddRange(t.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
        return (c, new CampSpells(table, CokSpellLists.IsScroll) { Cok = true, Dkk = true }, new CokCampSpells(table));
    }

    private static string? Differs(JsonElement t, EclCharacter c)
    {
        var after = Convert.FromHexString(t.GetProperty("recAfter").GetString()!);
        for (int i = 0; i < after.Length; i++)
            if (after[i] != c.Record[i])
                return $"record +0x{i:X}: program {after[i]:X2}, ours {c.Record[i]:X2}";
        string want = string.Join(" ", t.GetProperty("itemsAfter").EnumerateArray().Select(x => x.GetString()));
        string have = string.Join(" ", c.Items.Select(x => Convert.ToHexString(x).ToLowerInvariant()));
        return want == have ? null : $"items: program {want}\nours {have}";
    }

    /// <summary>The program's list answers and yes/no answers given to <see cref="CampScreens.Scribe"/> and <see cref="CampScreens.Memorise"/>:
    /// the same lists, questions and messages in the same order, and the same record and items after.</summary>
    [OracleFact(game: true)]
    public void Scribe_and_memorize_match_the_program()
    {
        var fails = new List<string>();
        var seen = new SortedDictionary<string, int>();
        var res = ClientResources.Load(new DkkGameDirectory(DkkData.Dir!));
        int n = 0;
        foreach (var t in Trials("scribe", "memorize"))
        {
            n++;
            bool scribe = t.GetProperty("kind").GetString() == "scribe";
            var (c, spells, slots) = Reader(t);
            var party = new EclParty();
            party.Members.Add(c);
            party.CurrentIndex = 0;
            // the program's log: one row per pending byte of the spell is one message
            var program = new List<JsonElement>();
            foreach (var e in t.GetProperty("log").EnumerateArray())
                if (!(e[0].GetString() == "row" && program.Count > 0 && program[^1][0].GetString() == "row"))
                    program.Add(e);
            // a special spell picked without a cleric level: :0664 answers a local it never set, so the program's outcome is stack residue
            // (docs/re/original-bugs.md); ours refuses the spell. Those trials have no answer to compare.
            if (!scribe && (sbyte)c[CokCampSpells.ClericLevel] <= 0 && program.Any(e => e[0].GetString() == "list" && e[1].GetInt32() == 1
                    && e[4].GetInt32() is var id and not 0 && spells.Table[id].CastClass == CokCampSpells.SpecialClass))
            {
                seen["unset"] = seen.GetValueOrDefault("unset") + 1;
                continue;
            }
            var have = new List<string>();
            var left = new Queue<JsonElement>(program);
            JsonElement? last = null;
            JsonElement Next(string what)
            {
                have.Add(what);
                if (have.Count > 200 || !left.TryDequeue(out var e) || e[0].GetString() != what)
                    throw new Stop();
                return e;
            }
            var trade = Trade(r =>
            {
                switch (r)
                {
                    case ListRequest l:
                        last = Next("list");
                        var rows = SpellLists.Rows(res, spells, c, (CampSpells.ListKind)last.Value[1].GetInt32()).Rows;
                        var shown = Enumerable.Range(0, l.Rows.Count).Where(i => !l.Labels.Contains(i)).ToList();
                        have[^1] += " " + string.Join(",", rows.Select(x => x.Spell));
                        if (rows.Count != shown.Count)
                            throw new Stop();
                        int pick = last.Value[4].GetInt32(), exit = l.Actions.Count - 1;
                        if (pick == 0 || exit == 0)
                            return new ListAnswer(exit, l.Selected);
                        int at = rows.FindIndex(x => x.Spell == pick);
                        if (at < 0)
                            throw new Stop();
                        return new ListAnswer(0, shown[at]);
                    case ChoiceRequest q when q.Items.SequenceEqual(["YES", "NO"]):
                        // Memorize's pending list answers for itself in the program: a pick keeps it
                        return (scribe ? Next("yesno")[1] : last!.Value[4]).GetInt32() != 0 ? 0 : 1;
                    case DelayRequest d:
                        Next(d.BottomLine is null ? "say" : "row");
                        return null;
                    default:
                        throw new Stop();
                }
            }, party);
            var m = new EclMemory(profile: EclProfiles.Dkk110);
            var basis = CampScreenTests.Camp(trade, m);
            m.GameSpeed = 5;
            var phases = Ints(t.GetProperty("phases"));
            for (int k = 0; k < 3; k++)
                m.StoreRaw((ushort)(CokMoons.PhaseCellBase + 1 + k), (ushort)phases[k]);
            var camp = new CampContext
            {
                Trade = trade, State = basis.State, Spells = spells, CokSpells = slots, Rest = basis.Rest, Memory = m, Resources = res, CotabCast = true,
            };
            // the refusals (:07ff) are DkkCampProgramTests'; the oracle always lets the member in
            var refused = CampSpells.Check(scribe ? CampActivity.Scribe : CampActivity.Memorise, c, m);
            string status = refused == CampRefusal.None ? "in" : "refused";
            seen[status] = seen.GetValueOrDefault(status) + 1;
            if (refused != CampRefusal.None)
                continue;
            try
            {
                if (scribe)
                    CampScreens.Scribe(camp);
                else
                    CampScreens.Memorise(camp);
            }
            catch (Stop)
            {
                have.Add("stopped");
            }
            var want = program.Select(e => e[0].GetString() == "list" ? "list " + string.Join(",", Ints(e[3])) : e[0].GetString()!);
            if (!want.SequenceEqual(have))
                fails.Add($"{n} {(scribe ? "scribe" : "memorize")}: program {string.Join(" ", program)}\nclient {string.Join(" ", have)}");
            else if (Differs(t, c) is { } d)
                fails.Add($"{n}: {d}");
            foreach (var what in have)
                seen[what.Split(' ')[0]] = seen.GetValueOrDefault(what.Split(' ')[0]) + 1;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ of {n} ({string.Join(", ", seen)}):\n" + string.Join("\n", fails.Take(8)));
        Assert.True(n == 600 && seen["unset"] == 9 && seen["in"] == 591 && seen["row"] > 20 && seen["say"] > 5, $"{n} trials: " + string.Join(", ", seen));
    }

    /// <summary>The file of each camp Save holds what the program's writer sees: the count raised (9, then 0), game mode 2 and the previous
    /// mode as the camp found it.</summary>
    [OracleFact(game: true)]
    public void The_camp_save_s_count_matches_the_program()
    {
        int saves = 0;
        var game = NewGame();
        var m = game.Memory;
        foreach (var t in Trials("save"))
        {
            m.StoreRaw(0x4CF6, (ushort)Int(t.GetProperty("start"), "saves"));
            (m.GameMode, m.PreviousGameMode) = (4, (byte)Int(t.GetProperty("start"), "previous"));
            foreach (var e in t.GetProperty("log").EnumerateArray().Where(x => x[0].GetString() == "save"))
            {
                var pty = DkkEngineSave.ToPty(game.CampSaveDkkDocument('A'));
                Assert.Equal((e[1].GetInt32(), e[2].GetInt32(), e[3].GetInt32()), (pty[1 + 0x1F6], pty[DkkSaveGame.OffMode], pty[0xA06]));
                saves++;
            }
            Assert.Equal(Int(t.GetProperty("end"), "saves"), m.Read(0x4CF6));
        }
        Assert.True(saves > 100, $"{saves} saves");
    }

    /// <summary>The vault's line for every member and stock, its member keys and Escape; the commands themselves are cut short on
    /// both sides (Pool, which would empty the party's purses here, ends the case).</summary>
    [OracleFact]
    public void The_vault_s_menu_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, lines = 0;
        foreach (var t in Trials("vault"))
        {
            n++;
            var log = t.GetProperty("log").EnumerateArray().ToArray();
            var coins = t.GetProperty("coins").EnumerateArray().Select(Ints).ToArray();
            var carried = Ints(t.GetProperty("carried"));
            var party = Party(coins.Length, Int(t.GetProperty("start"), "current"), _ => 1);
            for (int i = 0; i < coins.Length; i++)
            {
                for (int k = 0; k < 3; k++)
                    party.Members[i].Record[0x3F + 2 * k] = (byte)coins[i][k];
                for (int k = 0; k < carried[i]; k++)
                    party.Members[i].Items.Add(new byte[0x3F]);
            }
            var keys = Keys(log);
            bool pooled = false;
            var trade = Trade(r =>
            {
                if (r is ListRequest)
                    return new ListAnswer(-1, 0);
                if (r is not ChoiceRequest c)
                    return null;
                var words = c.Items.Select(w => w.ToUpperInvariant()).ToList();
                if (words[0] != "VIEW" || !words.Contains("POOL"))
                    return c.CancelIndex ?? c.Items.Count - 1; // inside a command: out again
                if (keys.TryPeek(out var k))
                {
                    lines++;
                    var want = k.Item3.Select(x => ShellVault.Words[x]);
                    if (!want.SequenceEqual(words))
                        fails.Add($"{n}: program {string.Join(" ", want)}, client {string.Join(" ", words)}");
                    if (k is { Item2: false, Item1: 2 })
                    {
                        pooled = true;
                        throw new Stop();
                    }
                }
                return Answer(c, keys);
            }, party);
            for (int k = 0; k < 3; k++)
                trade.Pool[4 + k] = (uint)Ints(t.GetProperty("pool"))[k];
            for (int k = 0; k < Int(t, "stored"); k++)
                trade.Treasure.Add(new byte[0x3F]);
            try
            {
                VenueScreens.DkkVault(trade);
            }
            catch (Stop)
            {
            }
            if (!pooled && (keys.Count > 0 || party.CurrentIndex != Int(t.GetProperty("end"), "current")))
                fails.Add($"{n}: {keys.Count} keys left, member {party.CurrentIndex}; {t}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}\n" + string.Join("\n", fails.Take(8)));
        Assert.True(n == 200 && lines > 300, $"{n} trials, {lines} lines");
    }
}
