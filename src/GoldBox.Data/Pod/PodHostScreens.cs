using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

/// <summary>
/// The PoD host's screens built from the lanes' Core ports (docs/re/pod-explore.md "Host wiring", s176): each is a
/// <see cref="PodHooks"/> entry that runs on the logic thread through <see cref="IPodPlayer"/> (menus, keys, text). What a
/// screen needs from the game's program and the module lacks goes to <see cref="IPodPlayer.Refused"/>.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>Sets every hook this class builds that is still null (a lane's own hook, set first, stays).</summary>
    public static void Attach(PodHooks hooks, Action<PodGame>? save = null)
    {
        hooks.Camp ??= g => Camp(g, save);
        hooks.Save ??= save;
        hooks.Fight ??= Fight;
    }

    private static string Text(PodGame g, string key, string fallback) =>
        g.Content.ModuleTexts()?.GetValueOrDefault(key) is { Length: > 0 } t ? t : fallback;

    /// <summary>The member pick PoD <c>tpov_00ec:3497</c>(prompt, a, b, var member) (<see cref="PodMemberPick"/>) with the
    /// words DS:2BB6: the member picked (party index), or null.</summary>
    internal static int? PickMember(PodGame g, string prompt, PodPickArgs args)
    {
        var words = Text(g, "PartyMsg.SotsbPickWords", "Select Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int? k = g.Player.PickMember(prompt, words, args);
        return k is { } i && i >= 0 && i < (g.Memory.Party?.Members.Count ?? 0) ? i : null;
    }

    /// <summary><see cref="PickMember(PodGame, string, PodPickArgs)"/> starting from <paramref name="start"/> (the first
    /// member when not in the party): the member picked, or null.</summary>
    internal static EclCharacter? PickMember(PodGame g, string prompt, EclCharacter? start, Func<int, PodPickArgs> args)
    {
        var members = g.Memory.Party?.Members ?? [];
        int from = start is not null && members.IndexOf(start) is >= 0 and var i ? i : 0;
        return PickMember(g, prompt, args(from)) is { } k ? members[k] : null;
    }

    /// <summary>A word line whose extended keys go to the member keys <c>tpov_00aa:2f7b</c>
    /// (<see cref="IPodPlayer.MemberKeyMenu"/>): (word code, false), or (scan code / click, true).</summary>
    private static (int Code, bool Extended) MemberPick(IPodPlayer p, string[] words, IReadOnlyList<int> offered, string? prompt = null)
    {
        var items = offered.Select(c => c < words.Length ? words[c] : c.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var (a, ext) = p.MemberKeyMenu(prompt, items);
        return ext ? (a, true) : (offered[Math.Clamp(a, 0, offered.Count - 1)], false);
    }

    /// <summary>
    /// PoD's yes / no question <c>tpov_0108:2254</c>(text, lit) on the player (s186 lane S5): DS:AAE5 := lit + 1 (the
    /// caller's default lit: DS:5362 = 0 Yes, DS:5363 = 1 No), the menu <c>tpov_0108:1009</c>(text, "Yes No") until it
    /// answers a word; Escape asks again (<c>tpov_0108:2254</c>). True: Yes. A player that keeps
    /// answering Escape without a key (a scripted one out of answers) gets the lit word after 16 rounds.
    /// </summary>
    internal static bool YesNo(IPodPlayer p, string? text, byte lit, IReadOnlyList<string> words)
    {
        for (int round = 0; round < 16; round++)
        {
            p.SetMenuLit((byte)(lit + 1));
            var (a, ext) = p.KeyMenu(text, words);
            if (!ext && a < 2)
                return a == 0;
        }
        return lit == 0;
    }

    /// <summary>PoD <c>tpov_00aa:2f7b</c>(key) on the game's party (<see cref="Core.Explore.PodMemberKeys.ApplyCode"/>).</summary>
    private static void MemberKey(PodGame g, int code)
    {
        if (g.Memory.Party is { } party)
            Core.Explore.PodMemberKeys.ApplyCode(party, code);
    }

    // ---- Camp ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The camp hook (PoD <c>tpov_0040:1ec2</c>'s menu, PROGRAM 9 and the Encamp word): the shell's camp
    /// (<see cref="ShellCamp"/>, backlog step 18b merge step 6) between PoD's entry and exit (<see cref="PodCampMenu"/>),
    /// with Save (<paramref name="save"/>, then "Quit to DOS"), View (the View hook), the shell's Magic, Rest = the rest
    /// for preparation (<see cref="PodCampMagic.RestForPreparation"/>) with the shell's rest-time menu, the shell's Alter
    /// (<see cref="Alter"/>) and FIX (<see cref="Fix"/>); Rest and FIX left out where the rest encounter is certain. No
    /// LOAD: PoD's load (<c>tpov_006e:203e</c>) runs from the start menu only, the running area script has no way back
    /// from a load yet. Returns true when the rest was interrupted.
    /// </summary>
    public static bool Camp(PodGame g, Action<PodGame>? save = null)
    {
        var p = g.Player;
        var m = g.Memory;
        var rest = NewRest(g);
        var ui = new RestUi(g);
        var menu = new PodCampMenu(m, g.Camp) { Readable = ReadableFor(g) };
        bool saved = false;
        var features = Module.ModuleFeatures.Of(g.Content); // the module's features block (step 18c)
        features.Enforce(DifficultyRule.Pod(m));
        var rules = new CampRules
        {
            Load = g.Hooks.CampLoad is { } load ? () => load(g) : null,
            Saved = () => saved,
            Save = () =>
            {
                if (save is not null)
                {
                    save(g);
                    saved = true;
                }
                else
                    p.Refused("SAVE");
                // tpov_006b:2987: tpov_0108:2254(DS:199F "Quit to DOS ", DS:5363), No lit; Yes: root 0670:0000(0), the
                // program halts (the game ends, as the start menu's Quit)
                if (YesNo(p, Text(g, "PartyMsg.QuitToDos", "Quit to DOS "), 1, YesNoWords(g)))
                    g.Vm.GameEnded = true;
            },
            Ended = () => g.Vm.GameEnded,
            View = () =>
            {
                if (g.Hooks.View is { } v)
                    v(g);
                else
                    p.Refused("VIEW");
            },
            Magic = () => Magic(g, rest, ui),
            Rest = () => new PodCampMagic(id => SpellClass(g, id), g.SpellLevel) { Readable = ReadableFor(g) }.RestForPreparation(rest, ui),
            Alter = () => ShellAlter.Run(p, Alter(g)),
            Fix = features.CampFix ? () => ShellFix.Run(p, Fix(g, rest, ui)) : null,
            RestOffered = () => !menu.RestCertain(),
            MemberKey = c => MemberKey(g, c), // tpov_00aa:2f7b
        };
        // tpov_006b:2866..2892: the redraw tpov_00ec:2ed1 in mode 2 (the Client's: root:153b, PIC 0x80 at (3, 3), the party
        // list), CLEARBOX (1, 17)..(38, 22) (root:1637), DS:214F at (1, 18) in 10 on 0 (root:4b44)
        p.ClearText();
        p.PrintAt(1, 0x12, Text(g, "PodCamp.MakesCamp", "the party makes camp..."), 10);
        bool ended = menu.Run(p, rules);
        p.ClearText();
        return ended;
    }

    /// <summary>
    /// The shell's Alter on Pools of Darkness (backlog step 18b, merge step 3): Order (PoD <c>tpov_006b:1445</c>,
    /// <see cref="Order"/>), Drop (only with more than one member, global 0x1F, as <c>tpov_006b:172b</c>; PoD's drop
    /// <c>tpov_0075:23ca</c>, <see cref="Drop"/>, the start menu's), Speed on global 0x11 (<see cref="SpeedRule.Pod"/>), Icon (the icon
    /// editor <c>tpov_0075:3d36</c>), Level on global 0x26 (<see cref="DifficultyRule.Pod"/>), Anim (the view picture's
    /// colour cycling), the member keys <c>tpov_00aa:2f7b</c>.
    /// </summary>
    public static AlterRules Alter(PodGame g)
    {
        var m = g.Memory;
        return new AlterRules
        {
            Order = () => Order(g),
            Drop = () =>
            {
                if (m.PodGlobals[PodClock.PartySizeGlobal] > 1)
                    Drop(g, () => MemberGate(g, Text(g, "Pick.Select", "Select")));
            },
            Icon = () => { if (m.Party?.Current is { } who) IconEditor(g, who); },
            Speed = SpeedRule.Pod(m),
            Level = Module.ModuleFeatures.Of(g.Content).DifficultyAllowed ? DifficultyRule.Pod(m) : null, // step 18c
            Animation = AnimationRule.Memory(m),
            MemberKey = c => MemberKey(g, c),
        };
    }

    /// <summary>
    /// PoD <c>tpov_00aa:3594</c>, the member gate of Drop and the start menu's member commands: "Pick Character " with
    /// <paramref name="select"/>, the member keys moving the current member; true when Select was taken, false on Escape.
    /// </summary>
    public static bool MemberGate(PodGame g, string select)
    {
        var party = g.Memory.Party ??= new EclParty();
        string prompt = Text(g, "PartyMsg.SotsbPickCharacter", "Pick Character "); // DS:2859
        while (true)
        {
            var (a, ext) = g.Player.MemberKeyMenu(prompt, [select]);
            if (!ext)
                return a == 0;
            if (a == 0x1B)
                return false;
            Core.Explore.PodMemberKeys.ApplyCode(party, a);
        }
    }

    /// <summary>
    /// PoD's Drop <c>tpov_0075:23ca</c> (<see cref="PodDrop"/>, oracle <c>pod_add_oracle.py</c>) on the game: the gate,
    /// the two questions with No lit (<c>:241b</c> / <c>:243d</c>, DS:5363), the farewell or relief message, the removal
    /// <c>tpov_0075:3770</c>(0, 1). The roster keeps every character (ROSTER DELETES removed, user s193): no erase.
    /// The camp's Alter and the start menu both run it.
    /// </summary>
    public static void Drop(PodGame g, Func<bool> gate) => PodDrop.Run(new DropCalls(g, gate));

    private sealed class DropCalls(PodGame g, Func<bool> gate) : IPodDropCalls
    {
        private EclParty Party => g.Memory.Party ??= new EclParty();
        private string Name => Party.Current?.Name ?? "";
        public bool HasCurrent => Party.Current is not null;
        public byte InPlay => Party.Current?.Pools[0x1EE] ?? 0;
        public bool Gate() => gate();

        public bool Ask(PodDropText text) => YesNo(g.Player, text == PodDropText.Question
            ? Text(g, "PartyMsg.Drop", "Drop ") + Name + Text(g, "PartyMsg.Forever", " forever?")
            : Text(g, "PartyMsg.AreYouSure", "Are you sure?"), 1, YesNoWords(g));

        public void Say(PodDropText text)
        {
            string s = text switch
            {
                PodDropText.Dumped => Text(g, "PartyMsg.YouDump", "You dump ") + Name + Text(g, "PartyMsg.OutBack", " out back."),
                PodDropText.Farewell => Name + Text(g, "PartyMsg.BidsFarewell", " bids you farewell."),
                _ => Name + Text(g, "PartyMsg.SighOfRelief", " breathes a sigh of relief."),
            };
            g.Player.Print(s, true);
            g.Player.WaitKey();
        }

        public void Erase() { }
        public void RemoveCurrent() => PodPartyList.Remove(Party, g.Memory.PodGlobals, false, true);
        public void PartyRedraw() { }
    }

    /// <summary>PoD's rest (<see cref="PodCampRest"/>) on the game: its clock, effect removal and rolls; the rest-time menu
    /// is the shell's (<see cref="RestUi.ChooseRestTime"/>).</summary>
    public static PodCampRest NewRest(PodGame g)
    {
        return g.Rest = new PodCampRest(g.Memory, g.Camp, g.SpellLevel)
        {
            // tpov_00b2:0705 → tpov_00e2:212c(c, 1, 0) (pushed at :0734-:073e, s215 W3): one point, flag 0 = no maximum test;
            // 212c's own fight test is DS:880C = 5 (PodRecalc.Heal's inFight)
            Heal = c => g.Recalc is not null && PodRecalc.Heal(c, 1, false, g.Memory.GameMode == 5),
            Dice = (count, sides) =>
            {
                int t = 0;
                for (int i = 0; i < count; i++)
                    t += g.Rng.Next((ushort)sides) + 1;
                return t;
            },
            RemoveEffect = g.ExpireEffect,
            Readable = ReadableFor(g),          // tpov_00bb:6c36 (lane G2)
            SpendScroll = (c, item, spell) => DqkBundles.SpendIn(c, item, spell), // tpov_00bb:6c6b (lane G2)
        };
    }

    /// <summary>
    /// PoD's FIX rule for the shell's FIX (<see cref="ShellFix"/>): its own <c>tpov_006b:26f2</c> on the game's rest
    /// (<see cref="PodCampFix"/>, the s80 faults fixed), not where the area forbids magic (global byte 1); each cure
    /// named through the shell's message with the module's text (<see cref="FixText"/>).
    /// </summary>
    public static FixRules Fix(PodGame g, PodCampRest rest, ICampRestUi ui) => new()
    {
        Missing = () => NewFix(g, rest, (_, _) => { }).Missing(),
        Allowed = () => g.Memory.PodGlobals[1] == 0,
        Run = say => NewFix(g, rest, (c, what) => say(c, FixText(g, what))).Run(ui),
    };

    /// <summary>A FIX cure's text (<c>tpov_006b:203f</c>..<c>:20ba</c>): the module's catalogue entry where it has one,
    /// else these words.</summary>
    public static string FixText(PodGame g, PodCampFix.Message what) => what switch
    {
        PodCampFix.Message.Healed => Text(g, "Msg.SotsbFixHealed", "is made whole."),
        PodCampFix.Message.Flesh => Text(g, "Msg.SotsbFixFlesh", "is flesh once more."),
        PodCampFix.Message.PoisonCured => Text(g, "Msg.SotsbFixDetoxified", "is rid of poison."),
        PodCampFix.Message.Raised => Text(g, "Msg.SotsbFixRaised", "returns to life."),
        PodCampFix.Message.Resurrected => Text(g, "Msg.SotsbFixRaised", "returns to life."),
        PodCampFix.Message.CurseLifted => Text(g, "Msg.SotsbFixCurse", "is freed of a curse."),
        _ => Text(g, "Msg.SotsbFixSight", "can see once more."),
    };

    /// <summary>PoD's FIX on the game's rest (lane G's <see cref="PodCampFix"/>, the s80 faults fixed).</summary>
    public static PodCampFix NewFix(PodGame g, PodCampRest rest, Action<EclCharacter, PodCampFix.Message> said) => new(rest)
    {
        Dice = (count, sides) =>
        {
            int t = 0;
            for (int i = 0; i < count; i++)
                t += g.Rng.Next((ushort)sides) + 1;
            return t;
        },
        Current = () => g.Memory.Party?.Current,
        Said = said,
        // The calls out of tpov_006b (s236: they were left at their stand-ins, so FIX healed nobody): the removal with its
        // handler tpov_00e2:0104, the abilities :186e, the heal :212c(0, n, member) and Restoration.
        RemoveEffect = (c, id, locked) => TempleRemoveEffect(g, c, id, locked),
        Recalc = (c, ability) => g.Recalc?.Abilities(c, (byte)ability),
        Quiet = on => g.Effects.DqkResting = on,
        HealHp = (c, n) => PodTemple.HealRoutine(c, 0, n, g.Memory.GameMode),
        CastRestoration = c =>
        {
            if (g.Recalc is { } r)
                PodRestoration.Restore(c, r.Training(), r);
        },
    };

    /// <summary>PoD <c>tpov_00b2:04fd</c>(highlight) on the player: the text window cleared, then the line's pieces in
    /// their colours (10, the highlighted word 15) from the window's first row (0x11), each at its column.</summary>
    public static void ShowRestTimeLine(PodGame g, int highlight)
    {
        g.Player.ClearFrom(RestTimeRow);
        foreach (var d in PodRestTimeLine.Line(g.Camp.RestTime, highlight))
            g.Player.PutAt(d.X, RestTimeRow, d.Text ?? (d.Id == PodRestTimeLine.LabelText ? Text(g, "Msg.RestTime", "Rest Time:").Trim() : ":"), (byte)d.Colour);
    }

    /// <summary>The text window's first row.</summary>
    private const int RestTimeRow = 17;

    /// <summary>The rest-time line (lane G2's <see cref="PodRestTimeLine.Line"/>, PoD <c>tpov_00b2:04fd</c>) as text: the
    /// label <c>Msg.RestTime</c>, the separators ":"; the colours (the highlighted word 15) are the drawing's.</summary>
    public static string RestTimeLine(PodGame g, int highlight = -1)
    {
        var s = new System.Text.StringBuilder();
        foreach (var d in PodRestTimeLine.Line(g.Camp.RestTime, highlight).OrderBy(d => d.X))
        {
            while (s.Length < d.X - 1)
                s.Append(' ');
            s.Append(d.Text ?? (d.Id == PodRestTimeLine.LabelText ? Text(g, "Msg.RestTime", "Rest Time:").Trim() : ":"));
        }
        return s.ToString();
    }

    /// <summary>A menu line (including the German Dark Queen): each word's hotkey is its first capital or digit (the word's first character, upper-cased, when none).</summary>
    public static string MenuHotkeys(IReadOnlyList<string> words) =>
        string.Concat(words.Select(w => w.FirstOrDefault(ch => ch is >= 'A' and <= 'Z' or >= '0' and <= '9') is var k and not '\0'
            ? k : char.ToUpperInvariant(w.FirstOrDefault())));

    /// <summary>The rest's display calls on the player (the messages' own texts: presentation, not chased: s193).</summary>
    private sealed class RestUi(PodGame g) : ICampRestUi
    {
        /// <summary>The shell's rest-time menu (<see cref="ShellRest"/>) on PoD's words <c>Msg.RestMenu</c> and its rest-time
        /// line (<c>tpov_00b2:04fd</c>, <see cref="ShowRestTimeLine"/>) in the text window's first row. Each word is hot on
        /// its first capital or digit: PoD's menu routine <c>tpov_0108:1009</c> answers any key, upper-cased, that is a
        /// word's hotkey (docs/re/pod-start-menu.md section 9.2, step 5).</summary>
        public bool ChooseRestTime(RestTimeMenu menu)
        {
            var words = Text(g, "Msg.RestMenu", "Rest Days Hours Mins Add Subtract Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return ShellRest.ChooseRestTime(g.Player, menu, highlight => ShowRestTimeLine(g, highlight), words,
                MenuHotkeys(words));
        }


        private bool _lineDrawn;

        /// <summary>
        /// PoD <c>tpov_00b2:0b81</c>'s key check (s186, read at <c>:0c4a</c>-<c>:0c8f</c>): root:6977 a key waiting, then the
        /// line redrawn (<c>:04fd</c>(0x70)) and <c>tpov_0108:2254</c>(CS:0B4D "Stop Resting?", DS:5362 = 0: Yes lit); Yes
        /// stops the rest. The program checks every tick with no wait in the loop; here the key is polled once a drawn
        /// line (each fifth tick, as the other games' rest, CampScreens.StopAsked), so a key is answered within four ticks.
        /// </summary>
        public bool StopAsked()
        {
            if (!_lineDrawn)
                return false;
            _lineDrawn = false;
            if (!g.Player.KeyWaiting())
                return false;
            ShowRestTimeLine(g, 0);
            var words = Text(g, "CombatMsg.YesNo", "Yes No").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return YesNo(g.Player, Text(g, "Msg.StopResting", "Stop Resting? "), 0, words);
        }

        public void ShowRestTime()
        {
            ShowRestTimeLine(g, 0);
            _lineDrawn = true;
        }
        // The programs' lines under the rest time, held for the game speed without a key (s236: a key wait under no text).
        public void PartyHealed(bool anyone) => Say(Text(g, "Msg.PartyHealed", "The party is healed"));
        public void Memorised(EclCharacter c, int spell) => Say($"{c.NameInText} {Text(g, "Msg.HasMemorised", "has learned").Trim()} {Spell(spell)}");
        public void Scribed(EclCharacter c, int spell) => Say($"{c.NameInText} {Text(g, "Msg.HasScribed", "has copied").Trim()} {Spell(spell)}");
        public void Interrupted() => Say(Text(g, "Msg.Interrupted", "The rest is cut short!"));

        private string Spell(int id)
        {
            SpellNames ??= g.Content.ModuleSpellNames();
            return SpellName(id);
        }

        private const int RestLine = 38;

        private void Say(string text)
        {
            ShowRestTimeLine(g, 0);
            // Two rows inside the frame, each blanked to its end: no letters of the line before stay behind a shorter one.
            int cut = text.Length <= RestLine ? text.Length : text.LastIndexOf(' ', RestLine) is > 0 and var space ? space : RestLine;
            g.Player.PutAt(1, 19, text[..cut].PadRight(RestLine), 10);
            string rest = text[cut..].Trim();
            g.Player.PutAt(1, 20, rest[..Math.Min(rest.Length, RestLine)].PadRight(RestLine), 10);
            g.Player.Pause(PodBottomLine.DelayMs(g.Memory.PodGlobals[0x11]));
        }
    }
}
