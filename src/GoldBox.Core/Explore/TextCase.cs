using System.Collections.Frozen;
using System.Reflection;

namespace GoldBox.Core.Explore;

/// <summary>
/// Sentence case for the clear letters (backlog step 25): the games' texts are written in capitals only (their fonts have no
/// lower case), so sentence starts, names and abbreviations are found here. The result always has the length of the text
/// given, so a character keeps its screen cell. A word its writer already put in small letters is left as it is. The names are our own list
/// (<c>ProperNames.txt</c>) and the party's.
/// </summary>
public static class TextCase
{
    private static readonly FrozenSet<string> Abbreviations = ("AC HP XP GP PP EP SP CP THAC0 THACO STR INT WIS DEX CON CHA NPC NPCS PC PCS DOS EGA VGA CGA PDF FRUA " +
        "AD&D D&D TSR SSI NW NE SW SE USB RGB ID ECL OK LG NG CG LN TN CN LE CE DM QOL HUD AI CD SB CMS DMG RNG FPS UI GBC L1 R1 L2 R2 L3 R3 LB RB LT RT PGUP PGDN " +
        "II III IV VI VII VIII IX XI XII").Split(' ').ToFrozenSet();

    private static readonly FrozenSet<string> Titles = ("SIR LORD LADY KING QUEEN PRINCE PRINCESS CAPTAIN GENERAL DUKE BARON FATHER BROTHER SISTER BISHOP COUNCILMAN " +
        "COUNCILWOMAN COMMANDER MR MRS DR PROFESSOR MASTER MAYOR EMPEROR HIGHLORD").Split(' ').ToFrozenSet();

    /// <summary>After a name these belong to it: Sokal Keep, Kuto's Well.</summary>
    private static readonly FrozenSet<string> Places = ("KEEP CASTLE GATE TOWER RIVER WELL PLAZA GRAVEYARD MANOR TEMPLE ISLAND ISLE BAY FOREST MOUNTAINS " +
        "HILLS SEA VALLEY INN").Split(' ').ToFrozenSet();

    /// <summary>Before "of" and a god's or a place's name these belong to it: Temple of Tyr.</summary>
    private static readonly FrozenSet<string> PlacesOf = ("TEMPLE TOWER KNIGHT KNIGHTS HALL CASTLE").Split(' ').ToFrozenSet();

    private static readonly FrozenSet<string> Speech = ("SAYS SAID ASKS ASKED CRIES CRIED SHOUTS SHOUTED YELLS YELLED REPLIES REPLIED ANSWERS SCREAMS WHISPERS EXCLAIMS " +
        "GROWLS LAUGHS DEMANDS MUTTERS SNARLS ROARS CALLS GASPS HISSES BELLOWS WARNS ADDS SNEERS MOANS SOBS GRUNTS INQUIRES BEGS PLEADS EXPLAINS CONTINUES THUNDERS WAILS").Split(' ').ToFrozenSet();

    private static readonly FrozenSet<string> Small = ("OF THE AND A AN IN ON TO AT BY FOR FROM").Split(' ').ToFrozenSet();

    /// <summary>A name's first word (capitals) → the names that start with it, the longest first.</summary>
    private static readonly FrozenDictionary<string, (string[] Words, string Written)[]> Names = Load();

    private static FrozenDictionary<string, (string[], string)[]> Load()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProperNames.txt")
            ?? throw new InvalidOperationException("ProperNames.txt is not built in");
        using var r = new StreamReader(s);
        return r.ReadToEnd().Split('\n').Where(l => !l.StartsWith('#')).SelectMany(l => l.Split(','))
            .Select(e => e.Split('=', 2, StringSplitOptions.TrimEntries)).Where(e => e[0].Length > 0)
            .Select(e => (Words: e[0].ToUpperInvariant().Split(' '), Written: e[^1])).Where(e => string.Join(' ', e.Words).Length == e.Written.Length)
            .GroupBy(e => e.Words[0]).ToFrozenDictionary(g => g.Key, g => g.OrderByDescending(e => e.Words.Length).ToArray());
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c);

    /// <summary>A person's name as a list shows it: every word with a capital (SIR BORS OF KEEP: Sir Bors of Keep).</summary>
    public static string Name(string name)
    {
        if (name.Any(char.IsLower))
            return name;
        var o = name.ToCharArray();
        for (int i = 0; i < o.Length;)
        {
            if (!IsWordChar(o[i]))
            {
                i++;
                continue;
            }
            int e = i;
            while (e < o.Length && IsWordChar(o[e]))
                e++;
            string w = name[i..e];
            bool tail = i > 0 && name[i - 1] == '\'' && e - i == 1 && i > 1;           // BOB'S
            bool roman = Abbreviations.Contains(w) && w.All(c => c is 'I' or 'V' or 'X');
            if (!roman)
                for (int k = tail || i > 0 && name[i - 1] == ' ' && Small.Contains(w) ? i : i + 1; k < e; k++)
                    o[k] = char.ToLowerInvariant(o[k]);
            i = e;
        }
        return new string(o);
    }

    private readonly record struct Word(int Start, int End, string Text)
    {
        /// <summary>The word without its 'S (or a closing quote's S' is no matter: the quote is not in the word).</summary>
        public string Base => Text.EndsWith("'S", StringComparison.Ordinal) ? Text[..^2] : Text;
    }

    /// <summary>
    /// <paramref name="text"/> in sentence case. <paramref name="midSentence"/>: it goes on with a sentence begun before it, so
    /// its first word gets no capital of its own. <paramref name="people"/>: names that hold here besides the list (the party's).
    /// </summary>
    public static string Apply(string text, bool midSentence = false, IReadOnlyCollection<string>? people = null)
    {
        string capitals = text.ToUpperInvariant();
        var words = Words(capitals);
        if (words.Count == 0)
            return text;
        var o = text.ToCharArray();
        bool mixed = text.Any(char.IsLower);
        var named = new bool[words.Count];
        MarkNames(capitals, words, o, named, people);
        bool start = !midSentence;
        int from = 0;
        for (int i = 0; i < words.Count; i++)
        {
            var w = words[i];
            start = StartsSentence(capitals, from, w.Start, start, words, i);
            from = w.End;
            var written = text.AsSpan(w.Start, w.End - w.Start);
            if (InPath(text, w))
            {
                written.CopyTo(o.AsSpan(w.Start)); // a folder's name as it is on the disk
                start = false;
                continue;
            }
            // <ENTER>, HOME/END, FIGHTER/THIEF: a key's name, and both sides of a slash alike
            if (w.Start > 0 && (capitals[w.Start - 1] == '<' || capitals[w.Start - 1] == '/' && i > 0 && words[i - 1].End == w.Start - 1 && char.IsUpper(o[words[i - 1].Start])))
                start = true;
            if (mixed && (written.ContainsAnyInRange('a', 'z') || written.Length == 1))
            {
                written.CopyTo(o.AsSpan(w.Start)); // the writer's own case stands, before the list's
                // but for a menu word with its hotkey as a capital inside it (daYs)
                if (char.IsLower(written[0]) && written.ContainsAnyInRange('A', 'Z'))
                    Write(o, w, start);
            }
            else if (!named[i] && !IsLetterName(capitals, words, i))
                WriteWord(o, w, start);
            start = false;
        }
        return new string(o);
    }

    /// <summary>The word stands in a path: a run without spaces that starts at a folder or has a folder's slash and small letters.</summary>
    private static bool InPath(string text, Word w)
    {
        int from = w.Start, to = w.End;
        while (from > 0 && text[from - 1] != ' ')
            from--;
        while (to < text.Length && text[to] != ' ')
            to++;
        var run = text.AsSpan(from, to - from);
        return run.Contains('\\') || run.Length > 1 && run[0] == '/' || run.StartsWith(".../") || run.Contains('/') && run.ContainsAnyInRange('a', 'z');
    }

    /// <summary>A letter that stands for itself (a key, a save slot, a compass point) keeps its capital; A is mostly the article.</summary>
    private static bool IsLetterName(string t, List<Word> words, int i)
    {
        string w = words[i].Text;
        if (w.Length != 1 || !char.IsLetter(w[0]))
            return false;
        if (w == "A" && i + 1 < words.Count && words[i + 1].Text is "KEY" or "BUTTON")
            return false; // PRESS A KEY
        if (w != "A" || i > 0 && words[i - 1].Text is "PRESS" or "SLOT")
            return true;
        if (i + 1 == words.Count)
            return t.Length < 30; // MAP: A; a longer line may go on after its article
        return words[i + 1].Text.Length == 1 && words[i + 1].Text != "I" || t[words[i].End] != ' ';
    }

    /// <summary>Whether text that ends like <paramref name="text"/> leaves a sentence open (the next page goes on with it).</summary>
    public static bool EndsInsideSentence(string text)
    {
        var t = text.TrimEnd(' ', '"', '\'', ')');
        return t.Length > 0 && t[^1] is not ('.' or '!' or '?' or ':');
    }

    private static List<Word> Words(string t)
    {
        var list = new List<Word>();
        for (int i = 0; i < t.Length;)
        {
            if (!IsWordChar(t[i]))
            {
                i++;
                continue;
            }
            int e = i + 1;
            while (e < t.Length && (IsWordChar(t[e]) || t[e] is '\'' or '&' && e + 1 < t.Length && IsWordChar(t[e + 1])))
                e++;
            list.Add(new Word(i, e, t[i..e]));
            i = e;
        }
        return list;
    }

    /// <summary>Whether word <paramref name="i"/> starts a sentence, from what stands between it and the word before it.</summary>
    private static bool StartsSentence(string t, int from, int to, bool start, List<Word> words, int i)
    {
        var gap = t.AsSpan(from, to - from);
        int end = gap.LastIndexOfAny('.', '!', '?');
        if (i > 0 && end >= 0)
        {
            bool dots = end > 0 && gap[end] == '.' && gap[end - 1] == '.';
            bool title = gap[end] == '.' && end == 0 && words[i - 1].Text is "MR" or "MRS" or "DR" or "ST";
            bool spaced = end + 1 < gap.Length; // 1.5, GOLD.BOX: no end of a sentence
            if (spaced && !dots && !title)
                start = !(gap[end] != '.' && gap[(end + 1)..].IndexOfAny('\'', '"') == 0 && Said(t, words, i));
        }
        // A speech opens with a capital: the quote stands after a space (or first) and right before the word.
        if (gap.Length > 0 && gap[^1] is '"' or '\'' && (gap.Length == 1 ? from == 0 && i == 0 : gap[^2] is ' ' or '(') && !(i == 0 && from > 0))
            start = true;
        return start;
    }

    /// <summary>'WHO GOES THERE?' THE GUARD ASKS: the words after the quote go on with its sentence.</summary>
    private static bool Said(string t, List<Word> words, int i)
    {
        for (int k = i; k < words.Count && k < i + 5; k++)
        {
            if (k > i && t.AsSpan(words[k - 1].End, words[k].Start - words[k - 1].End).IndexOfAny(".,!?") >= 0)
                return false;
            if (Speech.Contains(words[k].Text))
                return true;
        }
        return false;
    }

    private static void MarkNames(string text, List<Word> words, char[] o, bool[] named, IReadOnlyCollection<string>? people)
    {
        if (people is not null)
            foreach (var p in people)
            {
                var parts = Words(p.ToUpperInvariant());
                if (parts.Count == 0)
                    continue;
                string written = Name(p); // as its owner wrote it, if in small letters too (Guy de Valois)
                for (int i = 0; i + parts.Count <= words.Count; i++)
                    if (!named[i] && Fits(words, i, parts.Count, k => parts[k].Text))
                        for (int k = 0; k < parts.Count; k++)
                            Copy(o, words[i + k], written[parts[k].Start..parts[k].End], named, i + k);
            }
        for (int i = 0; i < words.Count; i++)
        {
            if (named[i])
                continue;
            // A hyphen joins words of a name too (KIRI-JOLITH): the list's entry is compared on the text itself.
            string first = words[i].Base;
            if (Hyphened(text, words, i) is { } joined && Names.TryGetValue(joined, out var h) && h[0].Words.Length == 1)
            {
                Copy(o, words[i], h[0].Written[..words[i].Text.Length], named, i);
                Copy(o, words[i + 1], h[0].Written[(words[i].Text.Length + 1)..], named, i + 1);
                continue;
            }
            if (!Names.TryGetValue(first, out var list) && !Names.TryGetValue(words[i].Text, out list))
                continue;
            foreach (var (ws, written) in list)
            {
                if (ws[0].Contains('-') || !Fits(words, i, ws.Length, k => ws[k]) || !Spaced(text, words, i, ws.Length))
                    continue;
                if (written == written.ToLowerInvariant())
                    break; // an ordinary word, listed so that it is not taken for a name
                int at = 0;
                for (int k = 0; k < ws.Length; k++)
                {
                    Copy(o, words[i + k], written.Substring(at, ws[k].Length), named, i + k);
                    at += ws[k].Length + 1;
                }
                break;
            }
        }
        // The words that belong to a name beside them.
        var wasNamed = (bool[])named.Clone();
        for (int i = 0; i < words.Count; i++)
        {
            if (wasNamed[i])
                continue;
            string w = words[i].Text;
            bool next = i + 1 < words.Count && wasNamed[i + 1] && Spaced(text, words, i, 2);
            bool before = i > 0 && wasNamed[i - 1] && Spaced(text, words, i - 1, 2);
            bool of = i + 2 < words.Count && words[i + 1].Text == "OF" && wasNamed[i + 2] && Spaced(text, words, i, 3);
            if (next && Titles.Contains(w) || before && Places.Contains(w) || of && PlacesOf.Contains(w))
            {
                Write(o, words[i], capital: true);
                named[i] = true;
            }
        }
    }

    private static string? Hyphened(string t, List<Word> words, int i) =>
        i + 1 < words.Count && words[i + 1].Start == words[i].End + 1 && t[words[i].End] == '-' ? words[i].Text + "-" + words[i + 1].Base : null;

    private static bool Fits(List<Word> words, int i, int count, Func<int, string> want)
    {
        if (i + count > words.Count)
            return false;
        for (int k = 0; k < count; k++)
            if (words[i + k].Text != want(k) && !(k == count - 1 && words[i + k].Base == want(k)))
                return false;
        return true;
    }

    /// <summary>Only spaces stand between the words (one sentence, no comma).</summary>
    private static bool Spaced(string t, List<Word> words, int i, int count)
    {
        for (int k = i; k < i + count - 1; k++)
            if (t.AsSpan(words[k].End, words[k + 1].Start - words[k].End).Trim(' ').Length > 0)
                return false;
        return true;
    }

    /// <summary>The name as written over the word's cells; what is left of the word ('S) in lower case.</summary>
    private static void Copy(char[] o, Word w, string written, bool[] named, int index)
    {
        for (int k = 0; k < w.Text.Length; k++)
            o[w.Start + k] = k < written.Length ? written[k] : char.ToLowerInvariant(w.Text[k]);
        named[index] = true;
    }

    private static void Write(char[] o, Word w, bool capital)
    {
        for (int k = 0; k < w.Text.Length; k++)
            o[w.Start + k] = k == 0 && capital ? char.ToUpperInvariant(w.Text[k]) : char.ToLowerInvariant(w.Text[k]);
    }

    private static void WriteWord(char[] o, Word w, bool start)
    {
        string t = w.Text;
        if (Abbreviations.Contains(w.Base))
        {
            if (w.Base.Length < t.Length)
                o[w.End - 1] = 's';
            return;
        }
        if (char.IsDigit(t[0]))
        {
            // 2ND, 3D6, 10TH: small letters; 2X and other marks too.
            Write(o, w, capital: false);
            return;
        }
        if (t.Any(char.IsDigit))
            return; // F2, SCALE2X
        if (t is "I" || t.StartsWith("I'", StringComparison.Ordinal))
            start = true;
        Write(o, w, start);
    }
}
