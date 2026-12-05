using System.Text;

namespace ClapSlate.Core;

/// <summary>Builds RFC 4180 CSV from the take log.</summary>
public static class CsvExport
{
    public static readonly string[] Header =
        ["Show", "Date", "Time", "Timecode", "TC Mode", "Scene", "Shot", "Take", "FPS", "Notes"];

    public static string Build(IEnumerable<TakeRecord> takes, bool use24Hour = true)
    {
        var sb = new StringBuilder();
        AppendRow(sb, Header);
        foreach (var t in takes.OrderBy(t => t.ClappedAt))
        {
            AppendRow(sb,
            [
                t.Show, t.DateText, SlateFormat.Time(t.ClappedAt, use24Hour), t.TimecodeText, t.TimecodeModeText,
                t.Scene, t.Shot, t.Take.ToString(System.Globalization.CultureInfo.InvariantCulture),
                t.FpsText, t.Notes,
            ]);
        }
        return sb.ToString();
    }

    /// <summary>UTF-8 with BOM so Excel opens accented characters correctly.</summary>
    public static byte[] BuildBytes(IEnumerable<TakeRecord> takes, bool use24Hour = true) =>
        [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Build(takes, use24Hour))];

    public static string SuggestedFileName(DateTime now) =>
        $"slate-log_{now:yyyy.MM.dd_HHmmss}.csv";

    static void AppendRow(StringBuilder sb, IReadOnlyList<string> fields)
    {
        for (int i = 0; i < fields.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Escape(fields[i]));
        }
        sb.Append("\r\n");
    }

    public static string Escape(string? field)
    {
        field ??= "";
        // Leading =,+,-,@ can be executed as formulas by spreadsheet apps; neutralize them.
        if (field.Length > 0 && "=+-@".Contains(field[0]) && !double.TryParse(field, out _))
            field = "'" + field;
        bool quote = field.IndexOfAny([',', '"', '\r', '\n']) >= 0 || field != field.Trim();
        return quote ? "\"" + field.Replace("\"", "\"\"") + "\"" : field;
    }
}
