using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The party menu 0x19AE0 against the program: the fixture <c>program-v1.3/party_menu.json</c> (private, from
/// <c>tools/scripts/por_partymenu_oracle.py</c>) holds generated parties and key scripts run through the menu loop under
/// emulation with every entry trapped and logged. <see cref="PartyMenuFlow.Run"/>, driven by the same keys (as
/// <c>PartyMenuScreen</c> maps them: a letter to the shown entry it starts, Home / End to the member steps, J to the
/// password answer, any other letter to <see cref="PartyMenuFlow.OtherKey"/>, extended keys other than Home / End to
/// nothing) and the same answers, must show the same entries on every pass, run the same entries (each told by the
/// request it raises, answered so it does nothing), and keep the same list, current member and DS:557D. Also the join
/// 0x1F42C (<see cref="PartyMenu.Join"/>) and Drop 0x1B8B6 (<see cref="PartyMenuFlow.Drop"/>).
/// </summary>
public class PartyMenuProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "party_menu.json") : null;

    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/party_menu.json";
            else if (Dir() is null)
                Skip = "needs GOLDBOX_POR_DIR";
        }
    }

    private sealed class Stop : Exception;

    private sealed record Kit(PorProgramData Program, ClientResources Resources, CreationTables Tables, BaseItemTable Items, PartyMenuTexts Texts);

    private static Kit Load()
    {
        var dir = new PorGameDirectory(Dir()!);
        var program = dir.Program()!;
        var resources = ClientResources.Load(dir);
        return new Kit(program, resources, program.CreationTables()!, PorFight.Kit(dir)!.Items, new PartyMenuTexts(program, resources));
    }

    private static EclCharacter Member(JsonElement hex) => new(Convert.FromHexString(hex.GetString()!));

    private static EclParty Party(JsonElement k, out List<EclCharacter> members, int? current)
    {
        members = [.. k.GetProperty("members").EnumerateArray().Select(Member)];
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = current ?? -1;
        return p;
    }

    private static int? Index(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetInt32();

    private static string StateOf(EclParty p, List<EclCharacter> members) =>
        string.Join(",", p.Members.Select(m => members.IndexOf(m))) + "|" + (p.Current is { } c ? members.IndexOf(c) : -1);

    private static string StateOf(JsonElement s) =>
        string.Join(",", s.GetProperty("order").EnumerateArray().Select(x => x.GetInt32())) + "|" + (Index(s.GetProperty("current")) ?? -1);

    [OracleFact]
    public void The_party_menu_0x19AE0_runs_the_program_s_entries_for_each_key()
    {
        var kit = Load();
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var word = kit.Program.Text("Hall.Password");
        var fails = new List<string>();
        int n = 0, calls = 0, otherKeys = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "menu")
                continue;
            n++;
            // The program's trace: shown entries + list + DS:557D on each pass where they changed, the entries run,
            // the yes/no answers, the quit, the end of the script or the return (Begin, Load leaving).
            var want = new List<string>();
            string? lastMenu = null;
            bool stop = false;
            foreach (var x in k.GetProperty("log").EnumerateArray())
            {
                if (stop)
                    break;
                if (x.TryGetProperty("menu", out var en))
                {
                    var on = en.EnumerateArray().Select((v, i) => (v.GetInt32(), i)).Where(t => t.Item1 != 0).Select(t => t.i);
                    var s = x.GetProperty("state");
                    string line = "M" + string.Join(",", on) + "|" + StateOf(s) + "|saved " + s.GetProperty("saved").GetInt32();
                    if (line != lastMenu)
                        want.Add(line);
                    lastMenu = line;
                }
                else if (x.TryGetProperty("call", out var c))
                {
                    var name = c.GetString()!;
                    want.Add("C:" + name);
                    // a Load that sets DS:49F3 leaves the menu: the Client's Load (a slot given up) does not; stop there
                    if (name == "load" && x.GetProperty("set49F3").GetInt32() != 0)
                        stop = true;
                }
                else if (x.TryGetProperty("yesno", out var yn))
                    want.Add("Y:" + yn.GetString());
                else if (x.TryGetProperty("quit", out _))
                    want.Add("Q");
                else if (x.TryGetProperty("returned", out _))
                    want.Add("R");
                else if (x.TryGetProperty("message", out _))
                    want.Add("msg");
            }

            var cur = Index(k.GetProperty("start").GetProperty("current"));
            var party = Party(k, out var members, cur);
            foreach (var m in members)
                for (int i = 0; i < 4; i++)
                    m[0xAC + i] = 0; // no experience: Modify shows its page (the program's Modify is trapped)
            var keys = new Queue<(int Key, int Ext)>(k.GetProperty("keys").EnumerateArray().Select(a => (a[0].GetInt32(), a[1].GetInt32())));
            var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(a => a.GetInt32()));
            int Pop() => answers.Count > 0 ? answers.Dequeue() : 0;
            var roster = Directory.CreateTempSubdirectory("goldbox-pm-");
            try
            {
                var got = new List<string>();
                string? lastLine = null;
                PartyMenuFlow? flow = null;
                bool inEntry = false, dropMessage = false;
                bool saving = false;
                object? Ask(PlayerRequest r)
                {
                    switch (r)
                    {
                        case PartyMenuRequest m:
                        {
                            inEntry = false;
                            // the shell lists the hall's entries in its own order: the program's enabled entries compared as a set (NEW NAME is ours)
                            string line = "M" + string.Join(",", m.Items.Where(i => i.Item != HallEntry.Rename).Select(i => (int)PartyMenuFlow.PorItem(i.Item)!.Value).Order()) + "|" + StateOf(flow!.Party, members)
                                          + "|saved " + (flow.Saved ? 1 : 0);
                            if (line != lastLine)
                                got.Add(line);
                            lastLine = line;
                            while (true)
                            {
                                if (keys.Count == 0)
                                    throw new Stop();
                                var (key, ext) = keys.Dequeue();
                                if (ext != 0)
                                {
                                    if (key == 0x47)
                                        return ChoiceRequest.PreviousMember;
                                    if (key == 0x4F)
                                        return ChoiceRequest.NextMember;
                                    continue; // other extended codes: nothing (no redraw, the same pass)
                                }
                                char ch = (char)key;
                                if (ch == PartyMenuFlow.PasswordAnswer)
                                    return PartyMenuFlow.PasswordAnswer;
                                for (int i = 0; i < m.Items.Count; i++)
                                    if (char.ToUpperInvariant(m.Items[i].Name[0]) == ch)
                                    {
                                        inEntry = true;
                                        if (m.Items[i].Item == HallEntry.Remove)
                                            got.Add("C:saveChar");
                                        return i;
                                    }
                                if (!PartyMenuFlow.MenuHotkeys.Contains(ch) && ch is not ('\0' or ' '))
                                    continue; // the menu routine waits on through a letter its line does not hold
                                otherKeys++;
                                return PartyMenuFlow.OtherKey;
                            }
                        }
                        case PickRequest p:
                            got.Add(p.List is null ? "C:create" : "C:add");
                            return null;
                        case ChoiceRequest c when c.MenuPrompt == kit.Texts.QuitToDos:
                        {
                            bool yes = Pop() != 0;
                            got.Add(yes ? "Y:Y" : "Y:N");
                            return yes ? 0 : 1;
                        }
                        case ChoiceRequest c when c.MenuPrompt == kit.Texts.SaveWhich:
                            got.Add("C:save");
                            saving = true;
                            return kit.Texts.SaveSlots.Hotkeys.IndexOf('A');
                        case ChoiceRequest c when c.MenuPrompt == kit.Texts.LoadWhich:
                            got.Add("C:load");
                            Pop(); // the program's Load stub took its DS:49F3 value (0 here: the menu goes on)
                            return null;
                        case ChoiceRequest c when inEntry && c.MenuPrompt is { } mp && mp.StartsWith(kit.Texts.DropForever("").TrimEnd()[..4], StringComparison.Ordinal):
                            got.Add("C:drop");
                            inEntry = false;
                            dropMessage = true; // No: the sigh of relief, START 0x2233 inside the entry (not logged)
                            return 1;
                        case ChoiceRequest c when c.MenuPrompt is { } op && op.StartsWith("OVERWRITE ", StringComparison.Ordinal):
                            return 0; // ours, at Remove of a name the roster has: the program writes over it without asking
                        case SheetRequest { IsView: true } s:
                            got.Add("C:view");
                            return s.CancelAction;
                        case ModifyRequest:
                            got.Add("C:modify");
                            return ModifyKey.Exit;
                        case DelayRequest { BottomLine: not null } when dropMessage:
                            dropMessage = false;
                            return null;
                        case DelayRequest when !inEntry:
                            got.Add("msg");
                            return null;
                        default:
                            if (inEntry)
                            {
                                got.Add("C:train");
                                inEntry = false;
                            }
                            return r is ChoiceRequest ? 1 : null;
                    }
                }
                flow = new PartyMenuFlow(Ask, kit.Texts, kit.Tables, kit.Items, new PorRoster(roster.FullName), 1)
                {
                    SaveSlots = () => ['A'],
                    LoadGame = (_, _, _) => throw new InvalidOperationException("no load here"),
                    SaveGame = (_, _, _) =>
                    {
                        saving = false;
                        return Pop() != 0 ? null : "not written";
                    },
                    NewGame = (_, _) =>
                    {
                        got.Add("R");
                        throw new Stop();
                    },
                    Quit = () => got.Add("Q"),
                    Resources = kit.Resources,
                    ProgramWord = () => Pop() != 0 ? word : "NOTHING",
                };
                flow.Party = party;
                // the hall's class mask $6DA8 ([DS:49D6]+0x550) as the case set it
                var memory = new EclMemory();
                memory.Write(TrainingHall.HallMaskCell, (ushort)k.GetProperty("mask").GetInt32());
                flow.GameMemory = memory;
                // Add's list needs an entry (an empty roster leaves Add before any request)
                new PorRoster(roster.FullName).Save(new EclCharacter { Name = "ROSTERONE" });
                try
                {
                    flow.Run();
                }
                catch (Stop)
                {
                }
                _ = saving;
                // the program's "end" (script out) has no line; a Begin's return is R on both sides
                var a = string.Join(" / ", want);
                var b = string.Join(" / ", got.Take(want.Count));
                if (a != b)
                    fails.Add($"case {n}: keys {string.Join(",", k.GetProperty("keys").EnumerateArray().Select(t => t[0].GetInt32()))}\n  program {a}\n  client  {string.Join(" / ", got)}");
                calls += want.Count(w => w.StartsWith("C:", StringComparison.Ordinal));
            }
            finally
            {
                roster.Delete(true);
            }
        }
        Assert.True(n > 300, $"{n} menu cases");
        Assert.True(calls > 400 && otherKeys > 30, $"{calls} entries run, {otherKeys} other keys");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    [OracleFact]
    public void The_join_0x1F42C_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        var fails = new List<string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "join")
                continue;
            n++;
            var party = Party(k, out var members, 0);
            var c = Member(k.GetProperty("record"));
            members.Add(c);
            int stats = 0;
            PartyMenu.Join(party, c, x =>
            {
                Assert.Same(c, x);
                stats++;
            });
            // the size word $6E3E goes up by one: in the hall the Client moves it with the list (HallScreens.Run)
            int size = k.GetProperty("size").GetInt32() + 1;
            var slots = string.Join(",", members.Select(m => (int)m[PartyMenu.IconOrder]));
            var want = string.Join(",", k.GetProperty("slots").EnumerateArray().Select(x => x.GetInt32()));
            string got = StateOf(party, members) + " slots " + slots + " size " + size + " stats " + stats;
            string exp = StateOf(k.GetProperty("end")) + " slots " + want + " size " + k.GetProperty("sizeAfter").GetInt32() + " stats 1";
            if (got != exp)
                fails.Add($"case {n}: program {exp}, engine {got}");
        }
        Assert.True(n >= 300, $"{n} join cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    [Fact]
    public void Drop_shows_its_message_on_row_24_in_green_for_the_game_speed_pause_before_the_member_leaves()
    {
        if (Dir() is null)
            return; // needs GOLDBOX_POR_DIR
        var kit = Load();
        foreach (byte speed in new byte[] { 0, 3 })
        {
            var a = new EclCharacter(new byte[EclCharacter.RecordSize]) { Name = "ALIAS" };
            var b = new EclCharacter(new byte[EclCharacter.RecordSize]) { Name = "BRUNO" };
            a[PartyMenu.InPlay] = 1;
            var party = new EclParty();
            party.Members.AddRange([a, b]);
            party.CurrentIndex = 0;
            var memory = new EclMemory { GameSpeed = speed };
            var delays = new List<(DelayRequest Request, int Members)>();
            object? Ask(PlayerRequest r)
            {
                if (r is DelayRequest d)
                {
                    delays.Add((d, party.Members.Count));
                    return null;
                }
                return 0; // Yes, Yes
            }
            var roster = Directory.CreateTempSubdirectory("goldbox-pm-");
            try
            {
                var flow = new PartyMenuFlow(Ask, kit.Texts, kit.Tables, kit.Items, new PorRoster(roster.FullName), 1)
                {
                    Party = party,
                    GameMemory = memory,
                };
                flow.Drop();
                Assert.Null(flow.TakeNotice()); // not the yellow prompt-line notice
                Assert.Equal([b], party.Members);
                if (speed == 0)
                {
                    Assert.Empty(delays); // PauseOnly waits nothing: the row is cleared at once
                    continue;
                }
                var (req, members) = Assert.Single(delays);
                Assert.Equal(TimeSpan.FromMilliseconds(100 * speed), req.Duration);
                Assert.Equal((kit.Texts.BidsFarewell("ALIAS"), TextWindow.ScriptColour), req.BottomLine);
                Assert.Equal(2, members); // START 0x2233 runs before tpov_0078:3291 takes the member off
            }
            finally
            {
                roster.Delete(true);
            }
        }
    }

    [OracleFact]
    public void Drop_0x1B8B6_matches_the_program()
    {
        var kit = Load();
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0, dropped = 0;
        var fails = new List<string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "drop")
                continue;
            n++;
            var cur = Index(k.GetProperty("start").GetProperty("current"));
            var party = Party(k, out var members, cur);
            var inPlay = k.GetProperty("inPlay").EnumerateArray().Select(x => (byte)x.GetInt32()).ToList();
            for (int i = 0; i < members.Count; i++)
                members[i][PartyMenu.InPlay] = inPlay[i];
            var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(a => a.GetInt32()));
            int asked = 0, messages = 0;
            object? Ask(PlayerRequest r)
            {
                if (r is DelayRequest { BottomLine: { } line })
                {
                    // START 0x2233: the row-24 message in colour 10, before the member leaves the list.
                    Assert.Equal(TextWindow.ScriptColour, line.Colour);
                    messages++;
                    return null;
                }
                asked++;
                return answers.Count > 0 && answers.Dequeue() != 0 ? 0 : 1;
            }
            var roster = Directory.CreateTempSubdirectory("goldbox-pm-");
            try
            {
                var flow = new PartyMenuFlow(Ask, kit.Texts, kit.Tables, kit.Items, new PorRoster(roster.FullName), 1)
                {
                    Party = party,
                };
                flow.Drop();
                Assert.Null(flow.TakeNotice());
                int wantAsked = k.GetProperty("log").EnumerateArray().Count(x => x.TryGetProperty("yesno", out _));
                int wantMessages = k.GetProperty("log").EnumerateArray().Count(x => x.TryGetProperty("message", out _));
                string got = StateOf(party, members) + " asked " + asked + " message " + messages
                             + " size " + (members.Count - (members.Count - party.Members.Count)); // the hall's delta (HallScreens.Run)
                string exp = StateOf(k.GetProperty("end")) + " asked " + wantAsked + " message " + wantMessages
                             + " size " + k.GetProperty("sizeAfter").GetInt32();
                if (got != exp)
                    fails.Add($"case {n}: program {exp}, engine {got}");
                if (party.Members.Count < members.Count)
                    dropped++;
            }
            finally
            {
                roster.Delete(true);
            }
        }
        Assert.True(n >= 200 && dropped > 30, $"{n} drop cases, {dropped} dropped");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    /// <summary>
    /// The same routine as the training hall's menu (PROGRAM 0, <see cref="HallScreens.Run"/>) on save A's party: the
    /// fixture's cases whose keys only reach the hooked entries (Create, Drop, Modify, View, Add, Load), Save, Exit and
    /// other letters must run the same entries, the same saves (DS:557D: a save since the last key other than E and S)
    /// and Exit's save loop (0x19E0E: asked again until one is written) before the quit. A save the program's stub
    /// left unwritten is a slot menu given up here.
    /// </summary>
    [OracleFact]
    public void The_training_hall_s_menu_runs_the_same_entries_saves_and_quit()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var dir = new PorGameDirectory(Dir()!);
        var art = PorViewArt.Load(dir);
        int n = 0, quits = 0;
        var fails = new List<string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "menu" || k.GetProperty("members").GetArrayLength() == 0)
                continue;
            var keys = k.GetProperty("keys").EnumerateArray().Select(a => (a[0].GetInt32(), a[1].GetInt32())).ToList();
            if (keys.Any(t => t.Item2 != 0 || "RTJB".Contains((char)t.Item1)))
                continue;
            n++;
            var want = new List<string>();
            foreach (var x in k.GetProperty("log").EnumerateArray())
            {
                if (x.TryGetProperty("call", out var c))
                {
                    want.Add("C:" + c.GetString());
                    if (c.GetString() == "load" && x.GetProperty("set49F3").GetInt32() != 0)
                        break;
                }
                else if (x.TryGetProperty("yesno", out var yn))
                    want.Add("Y:" + yn.GetString());
                else if (x.TryGetProperty("quit", out _))
                    want.Add("Q");
            }
            var got = new List<string>();
            var saves = Directory.CreateTempSubdirectory("goldbox-hall-");
            using var runner = new ScriptRunner();
            try
            {
                PorGame? game = null;
                var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(dir), Game = () => game, SaveFolder = saves.FullName };
                game = PorGame.FromSave(dir, art, dir.Find("SAVGAMA.DAT")!, new PorPlayer(player, player, player, player), 7);
                var h = player.HallHooks;
                h.Create = () => got.Add("C:create");
                h.Drop = () => got.Add("C:drop");
                h.Modify = () => got.Add("C:modify");
                h.Add = () => got.Add("C:add");
                h.View = () => got.Add("C:view");
                bool quit = false;
                player.Quit = () =>
                {
                    got.Add("Q");
                    quit = true;
                };
                var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(a => a.GetInt32()));
                int Pop() => answers.Count > 0 ? answers.Dequeue() : 0;
                h.Load = () =>
                {
                    got.Add("C:load");
                    Pop(); // the program's Load stub takes its DS:49F3 value; the hook loads nothing
                };
                var script = new Queue<(int, int)>(keys);
                runner.Start(() => player.TrainingHall());
                for (int guard = 0; guard < 20000 && runner.Busy && !quit; guard++)
                {
                    switch (runner.Pending)
                    {
                        case null:
                            Thread.Sleep(1);
                            continue;
                        case HallMenuRequest:
                            if (script.Count == 0)
                            {
                                guard = 20000;
                                continue;
                            }
                            char key = (char)script.Dequeue().Item1;
                            runner.Answer(key);
                            break;
                        case ChoiceRequest c when c.Hotkeys is { } hk && hk.Contains('A'):
                            got.Add("C:save");
                            runner.Answer(Pop() != 0 ? hk.IndexOf('A') : null);
                            break;
                        case ChoiceRequest:
                        {
                            bool yes = Pop() != 0;
                            got.Add(yes ? "Y:Y" : "Y:N");
                            runner.Answer(yes ? 0 : 1);
                            break;
                        }
                        default:
                            runner.Answer(null);
                            break;
                    }
                }
                if (quit)
                    quits++;
            }
            finally
            {
                saves.Delete(true);
            }
            var a = string.Join(" / ", want);
            var b = string.Join(" / ", got);
            if (a != b)
                fails.Add($"case {n}: keys {new string(keys.Select(t => (char)t.Item1).ToArray())}\n  program {a}\n  client  {b}");
        }
        Assert.True(n > 40 && quits > 10, $"{n} hall cases, {quits} quits");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    /// <summary>
    /// Creation's portrait pick 0x1CD66 against the program (kind "portrait"): head 0xBB and body 0xBC from edge values,
    /// the keys the menu routine returned (H, B, K: its line's hotkeys); <see cref="PartyMenuFlow.Portrait"/> must end on
    /// the same two bytes.
    /// </summary>
    [OracleFact]
    public void The_portrait_pick_0x1CD66_matches_the_program()
    {
        var kit = Load();
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        var fails = new List<string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "portrait")
                continue;
            n++;
            var keys = new Queue<char>(k.GetProperty("log").EnumerateArray().Where(x => x.TryGetProperty("key", out _))
                .Select(x => (char)x.GetProperty("key").GetInt32()));
            var c = new EclCharacter();
            c[CharacterCreation.PortraitHead] = (byte)k.GetProperty("head").GetInt32();
            c[CharacterCreation.PortraitBody] = (byte)k.GetProperty("body").GetInt32();
            object? Ask(PlayerRequest r) => keys.Dequeue() switch { 'H' => 0, 'B' => 1, _ => 2 };
            var flow = new PartyMenuFlow(Ask, kit.Texts, kit.Tables, kit.Items, new PorRoster(Path.GetTempPath()), 1);
            flow.Portrait(c);
            var after = k.GetProperty("after").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            if (keys.Count != 0 || c[CharacterCreation.PortraitHead] != after[0] || c[CharacterCreation.PortraitBody] != after[1])
                fails.Add($"case {n}: program {after[0]},{after[1]}, client {c[CharacterCreation.PortraitHead]},{c[CharacterCreation.PortraitBody]} ({keys.Count} keys left)");
        }
        Assert.True(n >= 300, $"{n} portrait cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    /// <summary>
    /// Add 0x1C9EC against the program (kind "add"): a party of 0..7, a roster list of names (a member's name marked),
    /// the list routine's keys (A, Return, E, Escape) and rows as the program got them, LoadChar giving each name's
    /// record, the join 0x1F42C run. <see cref="PartyMenuFlow.Add"/> on a roster folder holding the same characters must
    /// end with the same party, in the same order, and read as many keys.
    /// </summary>
    [OracleFact]
    public void Add_0x1C9EC_matches_the_program()
    {
        var kit = Load();
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0, joined = 0;
        var fails = new List<string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "add")
                continue;
            n++;
            var current = k.GetProperty("members").GetArrayLength() > 0 ? (int?)0 : null;
            var party = Party(k, out var members, current);
            var picks = new Queue<(int Key, int Row)>(k.GetProperty("log").EnumerateArray().Where(x => x.TryGetProperty("list", out _))
                .Select(x => (x.GetProperty("list").GetInt32(), x.GetProperty("row").GetInt32())));
            bool ended = k.GetProperty("log").EnumerateArray().Any(x => x.TryGetProperty("end", out _));
            int used = 0;
            var names = members.Select(m => m.Name).ToHashSet();
            int at = 0;
            var shown = k.GetProperty("roster").EnumerateArray().Select(h => names.Contains(Member(h).Name) ? -1 : at++).ToList();
            object? Ask(PlayerRequest r)
            {
                if (r is not PickRequest)
                    return null;
                int key, row;
                do
                {
                    if (picks.Count == 0)
                        throw new Stop();
                    (key, row) = picks.Dequeue();
                    used++;
                }
                // a member's row: the program lists it marked and takes nothing, the shell leaves it out
                while (key is 'A' or 13 && (row = shown[row]) < 0);
                return key switch
                {
                    'A' => new ListAnswer(0, row),
                    13 => new ListAnswer(PickRequest.RowChosen, row),
                    'E' => new ListAnswer(1, row),
                    _ => null,
                };
            }
            var roster = Directory.CreateTempSubdirectory("goldbox-pm-");
            try
            {
                var store = new PorRoster(roster.FullName);
                foreach (var h in k.GetProperty("roster").EnumerateArray())
                    store.Save(Member(h));
                var flow = new PartyMenuFlow(Ask, kit.Texts, kit.Tables, kit.Items, store, 1) { Party = party };
                try
                {
                    flow.Add();
                }
                catch (Stop)
                {
                }
                var got = string.Join(",", party.Members.Select(m => m.Name)) + " keys " + used;
                // a roster of party members only: the program shows it marked, the shell says nobody is there (no key read)
                var want = string.Join(",", k.GetProperty("order").EnumerateArray().Select(x => x.GetString())) + " keys "
                           + (at == 0 ? 0 : k.GetProperty("log").EnumerateArray().Count(x => x.TryGetProperty("list", out _)));
                if (got != want)
                    fails.Add($"case {n}{(ended ? " (script ran out)" : "")}: program {want}, client {got}");
                joined += party.Members.Count - members.Count;
            }
            finally
            {
                roster.Delete(true);
            }
        }
        Assert.True(n >= 400 && joined > 500, $"{n} add cases, {joined} joined");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }
}
