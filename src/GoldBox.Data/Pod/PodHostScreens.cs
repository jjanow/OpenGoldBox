using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// The PoD host's screens built from the lanes' Core ports (docs/re/pod-explore.md "Host wiring", s176): each is a
/// <see cref="PodHooks"/> entry that runs on the logic thread through <see cref="IPodPlayer"/> (menus, keys, text). What a
/// screen calls and no lane has ported yet goes to <see cref="IPodPlayer.Refused"/> ("NOT READ YET") or stays a seam.
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>The camp menu's words (codes 0–6, <see cref="PodCampMenu"/>): the catalogue's <c>PodCamp.Menu</c> (DS:32A5);
    /// these command names only for a module without it. The Alter, speed and difficulty words likewise
    /// (<c>PodCamp.Alter</c> DS:32F7, <c>PodCamp.Speed</c> DS:2F11, <c>PodCamp.Difficulty</c> DS:3320 + Exit).</summary>
    public static readonly string[] CampWords = ["SAVE", "VIEW", "MAGIC", "REST", "ALTER", "FIX", "EXIT"];

    /// <summary>The Alter menu's words (codes 0–5, <see cref="PodAlterMenu"/>; word 3 the icon editor).</summary>
    public static readonly string[] AlterWords = ["ORDER", "DROP", "SPEED", "ICON", "LEVEL", "EXIT"];

    /// <summary>The game speed menu's words (<see cref="PodGameSpeed"/>: Faster 0, Slower 1, Exit 2).</summary>
    public static readonly string[] SpeedWords = ["FASTER", "SLOWER", "EXIT"];

    /// <summary>The difficulty menu's words (<see cref="PodDifficulty"/>: 0–4 Novice .. Champion, Exit 5).</summary>
    public static readonly string[] DifficultyWords = ["NOVICE", "SQUIRE", "VETERAN", "ADEPT", "CHAMPION", "EXIT"];

    /// <summary>Sets every hook this class builds that is still null (a lane's own hook, set first, stays).</summary>
    public static void Attach(PodHooks hooks, Action<PodGame>? save = null)
    {
        hooks.Camp ??= g => Camp(g, save);
        hooks.Fight ??= Fight;
    }

    private static string Text(PodGame g, string key, string fallback) =>
        g.Content.ModuleTexts()?.GetValueOrDefault(key) is { Length: > 0 } t ? t : fallback;

    /// <summary>A horizontal menu of <paramref name="words"/> restricted to the <paramref name="offered"/> codes: the code picked.</summary>
    private static int Pick(IPodPlayer p, string[] words, IReadOnlyList<int> offered, string? prompt = null)
    {
        var items = offered.Select(c => c < words.Length ? words[c] : c.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        int i = p.Menu(prompt, items, false);
        return offered[Math.Clamp(i, 0, offered.Count - 1)];
    }

    private static readonly int[] AllAlter = [0, 1, 2, 3, 4, 5], AllDifficulty = [0, 1, 2, 3, 4, 5];

    // ---- Camp ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The camp hook (PoD <c>tpov_0040:1ec2</c>'s menu, PROGRAM 9 and the Encamp word): lane G's camp menu
    /// <see cref="PodCampMenu"/> with Save (<paramref name="save"/>), View (the View hook), Rest = the rest for preparation
    /// (<see cref="PodCampMagic.RestForPreparation"/>) with PoD's rest-time menu (<see cref="PodRestTimeMenu"/>), Alter
    /// (<see cref="PodAlterMenu"/>: Order, Speed, Icon, Difficulty; Drop refused), Fix (<see cref="PodCampFix"/>).
    /// Magic is not ported (refused). Returns true when the rest was interrupted.
    /// </summary>
    public static bool Camp(PodGame g, Action<PodGame>? save = null)
    {
        var p = g.Player;
        var m = g.Memory;
        var rest = NewRest(g);
        var ui = new RestUi(g);
        var campWords = Words(g, "PodCamp.Menu", CampWords);
        var alterWords = Words(g, "PodCamp.Alter", AlterWords);
        var speedWords = Words(g, "PodCamp.Speed", SpeedWords);
        var difficulty = Text(g, "PodCamp.Difficulty", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var difficultyWords = difficulty.Length == 5 ? [.. difficulty, Text(g, "Pick.Exit", "Exit").Trim()] : DifficultyWords;
        var menu = new PodCampMenu(m, g.Camp)
        {
            OnSave = () =>
            {
                if (save is not null)
                    save(g);
                else
                    p.Refused("SAVE");
            },
            OnView = () =>
            {
                if (g.Hooks.View is { } v)
                    v(g);
                else
                    p.Refused("VIEW");
            },
            OnMagic = () => Magic(g, rest, ui),
            Readable = PodScrolls.Readable,
            OnRest = () => new PodCampMagic(id => SpellClass(g, id), g.SpellLevel) { Readable = PodScrolls.Readable }.RestForPreparation(rest, ui),
            OnAlter = () => PodAlterMenu.Run(m, () => (Pick(p, alterWords, AllAlter), false),
                order: () => Order(g), drop: () => p.Refused("DROP"),
                speed: () => PodGameSpeed.Run(m, offered => (Pick(p, speedWords, offered), false)),
                third: () => { if (m.Party?.Current is { } who) IconEditor(g, who); }, // Icon: PoD tpov_0075:3d36 (lane W3)
                difficulty: () => PodDifficulty.Run(m, () => (Pick(p, difficultyWords, AllDifficulty), false))),
            OnFix = () => NewFix(g, rest).Run(ui),
        };
        bool ended = menu.Run(offered => (Pick(p, campWords, offered), false));
        p.ClearText();
        return ended;
    }

    /// <summary>PoD's rest (<see cref="PodCampRest"/>) on the game: its clock, effect removal, rolls and PoD's rest-time menu.</summary>
    public static PodCampRest NewRest(PodGame g)
    {
        var p = g.Player;
        return new PodCampRest(g.Memory, g.Camp, g.SpellLevel)
        {
            // tpov_00e2:212c(0, 1, c): one point, no maximum test [?] the flag's order; lane R's PodRecalc.Heal
            Heal = c => g.Recalc is not null && PodRecalc.Heal(c.Record, 1, false, false),
            Dice = (count, sides) =>
            {
                int t = 0;
                for (int i = 0; i < count; i++)
                    t += g.Rng.Next((ushort)sides) + 1;
                return t;
            },
            RemoveEffect = g.ExpireEffect,
            Readable = PodScrolls.Readable,          // tpov_00bb:6c36 (lane G2)
            SpendScroll = (c, item, spell) => PodScrolls.Spend(c, item, spell), // tpov_00bb:6c6b (lane G2)
            ChooseRestTime = menu => menu.Run(() =>
            {
                var words = Text(g, "Msg.RestMenu", "Rest Days Hours Mins Add Subtract Exit").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return (p.Menu(RestTimeLine(g), words, false), false);
            }),
        };
    }

    /// <summary>PoD's FIX on the game's rest (lane G's <see cref="PodCampFix"/>, the s80 faults fixed).</summary>
    public static PodCampFix NewFix(PodGame g, PodCampRest rest) => new(rest)
    {
        Dice = (count, sides) =>
        {
            int t = 0;
            for (int i = 0; i < count; i++)
                t += g.Rng.Next((ushort)sides) + 1;
            return t;
        },
        Current = () => g.Memory.Party?.Current,
        Said = (c, what) => g.Player.Print($"{c.Name} {what}", false),
    };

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

    /// <summary>The rest's display calls on the player (the messages' own texts not read for PoD yet [?]).</summary>
    private sealed class RestUi(PodGame g) : ICampRestUi
    {
        public bool ChooseRestTime(RestTimeMenu menu) => false; // PoD's own menu runs (PodCampRest.ChooseRestTime)
        public bool StopAsked() => false;                        // no key buffer on the logic thread [?]
        public void ShowRestTime() => g.Player.Print(RestTimeLine(g), true);
        public void PartyHealed(bool anyone) => g.Player.WaitKey();
        public void Memorised(EclCharacter c, int spell) => g.Player.WaitKey();
        public void Scribed(EclCharacter c, int spell) => g.Player.WaitKey();
        public void Interrupted() => g.Player.WaitKey();
    }
}
