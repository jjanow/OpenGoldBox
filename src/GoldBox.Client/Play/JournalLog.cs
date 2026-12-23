using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace GoldBox.Client.Play;

/// <summary>
/// Where and when the party was when a text named a journal entry: the area script (ECL block), its map (null on the
/// overland or in a text-only area), the square and facing as the position line takes them (the overland's x, y in
/// location types 2–4, <see cref="Core.Explore.Overland.StatusPosition"/>), and the game clock's cells (save-format.md
/// $49C6–$49CC: minutes, hours, days, months, years as the clock holds them).
/// </summary>
public sealed record JournalPlace(int Script, int? Map, int X, int Y, int Facing,
    int Years, int Months, int Days, int Hours, int Minutes)
{
    /// <summary>The place from the game's memory now.</summary>
    public static JournalPlace Of(Data.Games.IGameSession game)
    {
        var ((x, y), t) = (game.Square, game.Time);
        return new JournalPlace(game.Vm.CurrentScript, game.Walk.Map?.Id, x, y, game.Memory.Position.Facing,
            t.Years, t.Months, t.Days, t.Hours, t.Minutes);
    }

    /// <summary>Days since the game's day 0 (30-day months, 12-month years, as <see cref="Core.Explore.GameClock.TotalMinutes"/>).</summary>
    public int DayNumber => (Years * 12 + Months) * 30 + Days;

    /// <summary>The screen's "where" text: the area script, the square and facing, e.g. <c>1 15,4 W</c>.</summary>
    public string WhereText => $"{Script} {X},{Y} {Core.Explore.Facing.Letter((byte)Facing)}";

    /// <summary>The screen's "when" text: the day (from 1) and the clock as the position line shows it.</summary>
    public string WhenText => $"DAY {DayNumber + 1} {Hours:00}:{Minutes:00}";
}

/// <summary>What a journal item is: a numbered entry, a tavern tale (numbered on their own), or one of the council's
/// proclamations (numbered in Roman numerals).</summary>
public enum JournalKind
{
    Entry,
    Proclamation,
    TavernTale,
}

/// <summary>One journal item the game's text sent the party to (<see cref="JournalLog"/>).</summary>
public sealed record JournalEntry(JournalKind Kind, int Number, JournalPlace Place)
{
    /// <summary>The number as the printed journal gives it: digits for an entry, Roman numerals for a proclamation.</summary>
    public string Label => Kind switch
    {
        JournalKind.Proclamation => "PR " + JournalLog.Roman(Number),
        JournalKind.TavernTale => "TALE " + Number.ToString(CultureInfo.InvariantCulture),
        _ => Number.ToString(CultureInfo.InvariantCulture),
    };
}

/// <summary>
/// QoL JOURNAL (docs/journal.md): the journal entries the game's texts name, in the order the party first saw them,
/// with where and when. The game files hold no journal text, only the entry numbers its area texts print (PoR: "...
/// ENTRY n" or "ENTRIES n AND m" in a PRINT / PRINTCLR text, sometimes with the number printed by a PRINT of its own,
/// the tavern tales, "TAVERN TALE n", and the proclamations by Roman numeral, "PROCLAMATION CI"); the player reads the
/// entry in the printed journal. Ours: no original keeps such a list (PoD's and DQK's JOURNAL
/// opcode 0x1F only prints a numbered line, docs/re/survey-pod.md). Fed every script text (<see cref="Printed"/>);
/// records while <see cref="Recording"/> (always for a played game since s207, the journal is standard); kept in the engine save's <c>qol.journal</c> section.
/// </summary>
public sealed partial class JournalLog
{
    /// <summary>The engine save's section key (<see cref="Data.Module.QolSaveSections"/>).</summary>
    public const string SectionKey = "journal";

    private readonly List<JournalEntry> _entries = [];

    /// <summary>The text shown since the last PRINTCLR (the box's message so far), so a number printed on its own joins its words.</summary>
    private string _message = "";

    /// <summary>Entry numbers already taken from <see cref="_message"/> (by the number's place in it).</summary>
    private readonly HashSet<int> _taken = [];

    /// <summary>The longest message kept (older text is dropped from the front; a PRINT holds at most 255 characters).</summary>
    private const int MessageLimit = 1024;

    /// <summary>The entries in the order first seen (each number once).</summary>
    public IReadOnlyList<JournalEntry> Entries => _entries;

    /// <summary>Texts are read for entries (the default). Off (tests only since s207): nothing is recorded, the list is kept
    /// as it is.</summary>
    public bool Recording { get; set; } = true;

    /// <summary>Where and when the party is now (null: no game, nothing is recorded).</summary>
    public Func<JournalPlace?> Where { get; set; } = () => null;

    /// <summary>A recorded entry (for the screen's note), after it was added.</summary>
    public event Action<JournalEntry>? Added;

    /// <summary>A script text: PRINTCLR (<paramref name="clear"/>) starts a new message, PRINT adds to it.</summary>
    public void Printed(string text, bool clear)
    {
        if (clear)
            NewMessage();
        _message += text;
        if (_message.Length > MessageLimit)
        {
            int cut = _message.Length - MessageLimit;
            _message = _message[cut..];
            var kept = _taken.Where(i => i >= cut).Select(i => i - cut).ToList();
            _taken.Clear();
            _taken.UnionWith(kept);
        }
        if (!Recording)
            return;
        foreach (var (at, kind, number) in Find(_message))
        {
            if (!_taken.Add(at) || Where() is not { } place)
                continue;
            var entry = new JournalEntry(kind, number, place);
            Offer(entry);
            if (_entries.Any(e => e.Kind == kind && e.Number == number))
                continue;
            _entries.Add(entry);
            Added?.Invoke(entry);
        }
    }

    /// <summary>The items named last, all at one place (a new list each time: the logic thread names them, the window reads).</summary>
    private volatile IReadOnlyList<JournalEntry> _offered = [];

    private void Offer(JournalEntry entry)
    {
        var now = _offered;
        bool here = now.Count > 0 && SameSquare(now[^1].Place, entry.Place);
        if (!here)
            _offered = [entry];
        else if (!now.Any(e => e.Kind == entry.Kind && e.Number == entry.Number))
            _offered = [.. now, entry];
    }

    private static bool SameSquare(JournalPlace a, JournalPlace b) =>
        (a.Script, a.Map, a.X, a.Y) == (b.Script, b.Map, b.X, b.Y);

    /// <summary>
    /// The items the game has named here, listed before or not, while the party has not left the square and they were not
    /// read (<see cref="TakeOffer"/>): what the screen offers to show from the player's PDF (docs/journal.md).
    /// </summary>
    public IReadOnlyList<JournalEntry> Offered =>
        _offered is { Count: > 0 } o && Where() is { } place && SameSquare(o[^1].Place, place) ? o : [];

    /// <summary>The offer was taken: none until the game names an item again.</summary>
    public void TakeOffer() => _offered = [];

    /// <summary>PRINTRET: a line break in the message (words either side stay apart).</summary>
    public void NewLine() => _message += "\n";

    /// <summary>A new message (PRINTCLR, or the window cleared).</summary>
    public void NewMessage()
    {
        _message = "";
        _taken.Clear();
    }

    /// <summary>A new game or a load: the list as given (null: empty).</summary>
    public void Reset(IEnumerable<JournalEntry>? entries = null)
    {
        _entries.Clear();
        if (entries is not null)
            _entries.AddRange(entries);
        TakeOffer();
        NewMessage();
    }

    [GeneratedRegex(@"\bENTR(?:Y|IES)\s+(\d{1,3})(?:(?:\s*,\s*(?:AND\s+)?|\s+AND\s+|\s*&\s*)(\d{1,3}))*(?!\d)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EntryWords();

    [GeneratedRegex(@"\bTAVERN\s+TALES?\s+(\d{1,3})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TaleWords();

    // \s*: PoR prints the word and the numeral with no space between (block 0 0x138F, then a string variable).
    [GeneratedRegex(@"\bPROCLAMATIONS?\s*([MDCLXVI]+)\b(?:(?:\s*,\s*(?:AND\s+)?|\s+AND\s+)([MDCLXVI]+)\b)*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProclamationWords();

    /// <summary>
    /// The journal items <paramref name="text"/> names, with each number's place: "ENTRY n" or "ENTRIES n AND m" (also
    /// "n, m" and "n, AND m"), "TAVERN TALE n", and "PROCLAMATION CI" or "PROCLAMATIONS LXIV, CIX, AND LIX" (also
    /// with no space before the numeral), in any case; the word ENTRY
    /// with no number after it names none. A number at the end of the text is taken as it stands: the VM prints a number
    /// whole (a PRINT of a value, ecl-format.md), never digit by digit.
    /// </summary>
    public static IEnumerable<(int At, JournalKind Kind, int Number)> Find(string text)
    {
        foreach (Match m in EntryWords().Matches(text))
            for (int g = 1; g <= 2; g++)
                foreach (Capture c in m.Groups[g].Captures)
                    yield return (c.Index, JournalKind.Entry, int.Parse(c.Value, CultureInfo.InvariantCulture));
        foreach (Match m in TaleWords().Matches(text))
            yield return (m.Groups[1].Index, JournalKind.TavernTale, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
        foreach (Match m in ProclamationWords().Matches(text))
            for (int g = 1; g <= 2; g++)
                foreach (Capture c in m.Groups[g].Captures)
                    if (FromRoman(c.Value) is { } n)
                        yield return (c.Index, JournalKind.Proclamation, n);
    }

    private static readonly (int Value, string Digits)[] RomanDigits =
        [(1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")];

    /// <summary>A number in Roman numerals (as the printed journal numbers the proclamations).</summary>
    public static string Roman(int n)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var (v, d) in RomanDigits)
            for (; n >= v; n -= v)
                sb.Append(d);
        return sb.ToString();
    }

    /// <summary>The value of Roman numerals in their usual form (null for any other spelling).</summary>
    public static int? FromRoman(string s)
    {
        s = s.ToUpperInvariant();
        int n = 0, i = 0;
        foreach (var (v, d) in RomanDigits)
            while (s.AsSpan(i).StartsWith(d, StringComparison.Ordinal))
            {
                n += v;
                i += d.Length;
            }
        return i == s.Length && n > 0 && Roman(n) == s ? n : null;
    }

    /// <summary>The save section: <c>{"entries": [{"n": 12, "kind": "entry", "script": 1, "map": 1, "x": 15, "y": 4, "facing": 6,
    /// "years": 0, "months": 0, "days": 3, "hours": 14, "minutes": 5}, …]}</c>; null with no entries (nothing to keep).</summary>
    public JsonNode? ToJson()
    {
        if (_entries.Count == 0)
            return null;
        var list = new JsonArray();
        foreach (var e in _entries)
        {
            var p = e.Place;
            var o = new JsonObject
            {
                ["n"] = e.Number, ["kind"] = e.Kind switch { JournalKind.Proclamation => "proclamation", JournalKind.TavernTale => "tale", _ => "entry" }, ["script"] = p.Script, ["map"] = p.Map, ["x"] = p.X, ["y"] = p.Y, ["facing"] = p.Facing,
                ["years"] = p.Years, ["months"] = p.Months, ["days"] = p.Days, ["hours"] = p.Hours, ["minutes"] = p.Minutes,
            };
            list.Add(o);
        }
        return new JsonObject { ["entries"] = list };
    }

    /// <summary>The entries of a save section (none for null or a section this build cannot read).</summary>
    public static IReadOnlyList<JournalEntry> FromJson(JsonNode? node)
    {
        if (node?["entries"] is not JsonArray list)
            return [];
        var entries = new List<JournalEntry>();
        foreach (var item in list)
        {
            if (item is not JsonObject o)
                continue;
            int I(string k) => o[k] is JsonValue v && v.TryGetValue<int>(out int i) ? i : 0;
            int? map = o["map"] is JsonValue mv && mv.TryGetValue<int>(out int mi) ? mi : null;
            var kind = (o["kind"] is JsonValue kv && kv.TryGetValue<string>(out var k) ? k : null) switch
            {
                "proclamation" => JournalKind.Proclamation,
                "tale" => JournalKind.TavernTale,
                _ => JournalKind.Entry,
            };
            entries.Add(new JournalEntry(kind, I("n"), new JournalPlace(I("script"), map, I("x"), I("y"), I("facing"),
                I("years"), I("months"), I("days"), I("hours"), I("minutes"))));
        }
        return entries;
    }

    /// <summary>The journal of a player's game: records with the game's place and time, and is kept in its saves
    /// (<see cref="Register"/>).</summary>
    public void Follow(Func<Data.Games.IGameSession?> game, Data.Module.QolSaveSections sections)
    {
        Recording = true;
        Where = () => game() is { } g ? JournalPlace.Of(g) : null;
        Register(sections);
    }

    /// <summary>Registers the <c>journal</c> section: a Save keeps the list (whether the option is on or not, so
    /// turning it off loses nothing), a Load or new game takes the save's list (empty when it has none).</summary>
    public void Register(Data.Module.QolSaveSections sections) =>
        sections.Register(SectionKey, ToJson, node => Reset(FromJson(node)));
}
