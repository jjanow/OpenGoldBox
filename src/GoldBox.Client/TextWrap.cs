namespace GoldBox.Client;

/// <summary>Word wrapping for the Client's own text (the OPTIONS page's explanations).</summary>
public static class TextWrap
{
    /// <summary>
    /// <paramref name="text"/> cut into lines of at most <paramref name="width"/> characters at spaces. A newline starts
    /// a new line (an empty line between paragraphs when doubled); a word longer than the width is split across lines.
    /// </summary>
    public static List<string> Lines(string text, int width)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var w = word;
                while (w.Length > width)
                {
                    int room = line.Length == 0 ? width : width - line.Length - 1;
                    if (room < 2)
                    {
                        lines.Add(line);
                        line = "";
                        continue;
                    }
                    line = line.Length == 0 ? w[..room] : line + " " + w[..room];
                    lines.Add(line);
                    line = "";
                    w = w[room..];
                }
                if (line.Length == 0)
                    line = w;
                else if (line.Length + 1 + w.Length <= width)
                    line += " " + w;
                else
                {
                    lines.Add(line);
                    line = w;
                }
            }
            lines.Add(line);
        }
        return lines;
    }
}
