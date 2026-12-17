using System.Reflection;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The fight's effect message START 0x2B8B and the cast message GAME.OVR 0x2A332 against the program itself (view3d.md "Font"):
/// the fixture <c>program-v1.3/messages.json</c> (private, from <c>tools/scripts/por_message_oracle.py</c>) holds both run
/// whole under emulation with their callees trapped and logged in order. The Client's routines (CombatChooser's
/// ShowHit and SayCast, called directly) must make the same message, the same frames with the same delays, the same
/// scroll and the same closing pause; the row-23 spell line as the program writes it.
/// </summary>
public class MessageProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "messages.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/messages.json";
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));

    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private static string Flat(string t) => string.Join(" ", t.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string Hex(JsonElement e) => new([.. Convert.FromHexString(e.GetString()!).Select(b => (char)b)]);

    /// <summary>What the Client does at each wait: its length, the flash (frame number j as 0x257E orders the four frames:
    /// stored, mirrored, + 128 mirrored, + 128), and the panel text from row 11.</summary>
    private sealed record Wait(int Ms, int? Frame, int? Sprite);

    [OracleFact]
    public void Effect_message_matches_0x2B8B_in_a_fight()
    {
        var showHit = typeof(CombatChooser).GetMethod("ShowHit", BindingFlags.NonPublic | BindingFlags.Instance)!;
        int n = 0;
        foreach (var k in Doc.Value.RootElement.GetProperty("effect").EnumerateArray())
        {
            var log = k.GetProperty("log").EnumerateArray().ToList();
            string text = Hex(k.GetProperty("text"));
            if (!k.GetProperty("fight").GetBoolean())
            {
                // Outside a fight: START 0x228C(creature, text cut to 40, colour 10, pause 1) and nothing else
                // (CampScreens.EffectMessage with Cut40, through START 0x16EC with the pause).
                var only = Assert.Single(log);
                Assert.Equal("msg", only[0].GetString());
                Assert.Equal(text.Length > 40 ? text[..40] : text, Hex(only[1]));
                Assert.Equal([10, 1], new[] { only[2].GetInt32(), only[3].GetInt32() });
                // The Client's camp branch (CampScreens' 0x2C540 call: Cut40, then EffectMessage = START 0x16EC with
                // the pause): the cut text in the box under the name, one game-speed pause, then rows 18–22 blank.
                int sp = k.GetProperty("speed").GetInt32();
                var w = new TextWindow();
                var asked = new List<(PlayerRequest R, string Box)>();
                var party = new EclParty();
                var who = new EclCharacter { Name = "ANNA", [0x10D] = 1 };
                party.Members.Add(who);
                var t = new TradeContext
                {
                    Dialog = new Dialog(q => { asked.Add((q, string.Join(" ", w.Lines))); return null; }, w),
                    Text = new GameText(), Party = party, Pool = new uint[7], Treasure = [], Random = _ => 0,
                };
                var camp = CampScreenTests.Camp(t);
                camp.Memory.GameSpeed = (byte)sp;
                var cut40 = typeof(CampScreens).GetMethod("Cut40", BindingFlags.NonPublic | BindingFlags.Static)!;
                CampScreens.EffectMessage(camp, who, (string)cut40.Invoke(null, [text])!);
                var pauses = asked.Where(a => a.R is DelayRequest).ToList();
                if (sp > 0)
                {
                    var (r, box) = Assert.Single(pauses);
                    Assert.Equal(TimeSpan.FromMilliseconds(100 * sp), ((DelayRequest)r).Duration);
                    // The text window's rows 17–22 (a 39- or 40-letter word runs on below the box, as 0x77F8 does).
                    string pw = Hex(only[1]).Replace(" ", ""), cw = Flat(box).Replace("ANNA", "").Replace(" ", "");
                    Assert.StartsWith(cw, pw);
                    Assert.True(cw.Length >= pw.Length - 2, $"{cw} / {pw}");
                }
                Assert.All(w.Lines.Skip(1), l => Assert.Equal("", l.Trim()));
                continue;
            }
            n++;
            bool effect = k.GetProperty("flag").GetInt32() != 0, inView = k.GetProperty("inview").GetInt32() != 0;
            int speed = k.GetProperty("speed").GetInt32(), x = k.GetProperty("x").GetInt32(), y = k.GetProperty("y").GetInt32();

            // The program's sequence.
            Assert.Equal(["autostop", "frames", "inview?"], log.Take(3).Select(e => e[0].GetString()));
            Assert.Equal(effect ? 22 : 23, log[1][1].GetInt32());
            var msg = log.Single(e => e[0].GetString() == "msg");
            Assert.Equal(text.Length > 40 ? text[..40] : text, Hex(msg[1]));
            Assert.Equal([10, 0], new[] { msg[2].GetInt32(), msg[3].GetInt32() });
            bool scrolled = log.Any(e => e[0].GetString() == "scroll");
            Assert.Equal(!inView, scrolled);
            if (scrolled)
            {
                var s = log.Single(e => e[0].GetString() == "scroll");
                Assert.Equal([x, y, 3, 8], new[] { s[1].GetInt32(), s[2].GetInt32(), s[3].GetInt32(), s[4].GetInt32() });
            }
            var program = new List<Wait>();
            int? lastFrame = null;
            bool restore = false; // after a frame's Delay the next sprite draw puts the background back
            foreach (var e in log)
                switch (e[0].GetString())
                {
                    case "sprite":
                        if (restore)
                            restore = false;
                        else
                            lastFrame = e[1].GetInt32();
                        break;
                    case "delay":
                        program.Add(new Wait(e[1].GetInt32(), lastFrame, null));
                        restore = lastFrame is not null;
                        lastFrame = null;
                        break;
                }

            // The Client on a map with the creature at (x, y), in or out of the view as the case says.
            var view = new CombatView { Speed = (byte)speed };
            var waits = new List<Wait>();
            var chooser = new CombatChooser(q =>
            {
                if (q is DelayRequest d)
                {
                    int? frame = view.Flash is { } f ? (f.Sprite >= 128 ? 2 : 0) + (f.Mirror == f.Sprite < 128 ? 1 : 0) : null;
                    waits.Add(new Wait((int)d.Duration.TotalMilliseconds, frame, view.Flash?.Sprite));
                }
                return null;
            }, view);
            var icon = new byte[64];
            Array.Fill(icon, (byte)0xFF);
            icon[8] = 0; icon[9] = 0;
            var map = new CombatMap(new CombatTables(new byte[64 * 4], icon, new byte[16], new byte[16], [7, 2, 3, 6],
                new byte[8], new byte[8], new byte[60]));
            view.Fight = new Fight(new EclMemory(), new EncounterState(),
                new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), map);
            var c = new EclCharacter { Name = "GOBLIN", [FightRules.Hostile] = 1, [FightRules.InPlay] = 1 };
            map.SetSlotCreature(1, c);
            map.SetSlotPosition(1, x, y);
            map.SetSlotSize(1, 1);
            map.SlotCount = 2;
            map.Rebuild();
            (view.ViewX, view.ViewY) = inView ? (x, y) : (x + 20, y + 20);
            var before = (view.ViewX, view.ViewY);
            showHit.Invoke(chooser, [c, text, effect]);
            Assert.Equal(!inView, (view.ViewX, view.ViewY) != before); // ScrollView(its square, 3) only when not in view

            // Waits: 70 ms per frame, four frames a round, DS:49E2 + 1 rounds for an effect, one for damage, then
            // damage's message pause, at the shell's rate (the program's is speed × 225).
            var want = program.Where(w => w.Ms > 0).ToList();
            var got = waits.Where(w => w.Ms > 0).ToList();
            Assert.Equal(want.Select(w => (w.Ms == 225 * speed ? 100 * speed : w.Ms, w.Frame)), got.Select(w => (w.Ms, w.Frame)));
            Assert.All(got.Where(w => w.Frame is not null), w => Assert.Equal((effect ? 9 : 10) + (w.Frame >= 2 ? 128 : 0), w.Sprite));
        }
        Assert.True(n >= 150, $"{n} fight cases");
    }

    /// <summary>
    /// 0x2A332 in a fight: START 0x228C(caster, the program's cast words, 10, pause 1), row 23 blanked, then the spell
    /// label and the spell's name at (0, 23) in green. The Client's SayCast: the same words through Say (the pause), then
    /// the status line (row 23) label + name. Outside a fight: (1, 18)–(38, 22) blanked, the name at (1, 19), the
    /// caller's verb at column name length + 2, the spell name at (1, 20) in 10, PauseOnly, START 0x2383
    /// (CampScreens.CastOne, the same cells; s64 fixed its first blank to start at row 18).
    /// </summary>
    [OracleFact]
    public void Cast_message_matches_0x2A332()
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR");
        CombatText? text = dir is not null && Directory.Exists(dir) ? new CombatText(new PorGameDirectory(dir).Program()) : null;
        int fights = 0, camps = 0;
        foreach (var k in Doc.Value.RootElement.GetProperty("cast").EnumerateArray())
        {
            var log = k.GetProperty("log").EnumerateArray().ToList();
            string name = Hex(k.GetProperty("name")), who = Hex(k.GetProperty("creature")), verb = Hex(k.GetProperty("verb"));
            int speed = k.GetProperty("speed").GetInt32();
            if (k.GetProperty("fight").GetBoolean())
            {
                fights++;
                Assert.Equal(["msg", "blank", "text"], log.Select(e => e[0].GetString()));
                Assert.Equal([10, 1], new[] { log[0][2].GetInt32(), log[0][3].GetInt32() });
                Assert.Equal([0, 23, 39, 23], Enumerable.Range(1, 4).Select(i => log[1][i].GetInt32()));
                Assert.Equal([0, 23, 10], Enumerable.Range(1, 3).Select(i => log[2][i].GetInt32()));
                if (text is not null)
                {
                    Assert.Equal(text[CombatMsg.CastsASpell].ToUpperInvariant(), Hex(log[0][1]).ToUpperInvariant());
                    Assert.Equal(text[CombatMsg.SpellLabel].Trim().ToUpperInvariant() + name, Hex(log[2][4]).ToUpperInvariant());
                    // The Client's SayCast: the words through Say (its pause, row 23 empty meanwhile), then row 23
                    // the label and the spell's name (its own name table; the made-up name is the program's side).
                    var view = new CombatView { Speed = (byte)speed };
                    var seen = new List<(TimeSpan Wait, string Panel, string? Status)>();
                    var chooser = new CombatChooser(q =>
                    {
                        if (q is DelayRequest d)
                            seen.Add((d.Duration, string.Join(" ", view.Panel.Lines), view.StatusLine));
                        return null;
                    }, view) { Text = text };
                    var caster = new EclCharacter { Name = "GOBLIN", [FightRules.Hostile] = 1, [FightRules.InPlay] = 1 };
                    typeof(CombatChooser).GetMethod("SayCast", BindingFlags.NonPublic | BindingFlags.Instance)!
                        .Invoke(chooser, [caster, k.GetProperty("spell").GetInt32()]);
                    var (wait, panel, status) = Assert.Single(seen);
                    Assert.Equal(TimeSpan.FromMilliseconds(100 * speed), wait);
                    Assert.Contains(Flat(Hex(log[0][1])).ToUpperInvariant(), Flat(panel).ToUpperInvariant());
                    Assert.Null(status);
                    Assert.StartsWith(text[CombatMsg.SpellLabel].Trim(), view.StatusLine);
                }
                continue;
            }
            camps++;
            Assert.Equal(["blank", "name", "text", "text", "delay", "clear"], log.Select(e => e[0].GetString()));
            Assert.Equal([1, 18, 38, 22], Enumerable.Range(1, 4).Select(i => log[0][i].GetInt32()));
            Assert.Equal([1, 19], new[] { log[1][1].GetInt32(), log[1][2].GetInt32() });
            Assert.Equal([who.Length + 2, 19, 10], Enumerable.Range(1, 3).Select(i => log[2][i].GetInt32()));
            Assert.Equal(verb, Hex(log[2][4]));
            Assert.Equal([1, 20, 10], Enumerable.Range(1, 3).Select(i => log[3][i].GetInt32()));
            Assert.Equal(name, Hex(log[3][4]));
            Assert.Equal(225 * speed, log[4][1].GetInt32());
            // CastOne's cells (TextWindow: Top 17, Left 1): name row Top + 2, the word at Left + length + 1, the spell
            // row Top + 3, the blank from Top + 1.
            Assert.Equal(19, TextWindow.Top + 2);
            Assert.Equal(who.Length + 2, TextWindow.Left + who.Length + 1);
            Assert.Equal(18, TextWindow.Top + 1);
        }
        Assert.True(fights > 40 && camps > 40, $"{fights} / {camps}");
    }
}
