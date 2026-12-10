using DigitalWorkstation.MailReader.Reading;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DigitalWorkstation.MailReader.Prototype;

// These are quoted envelope values in the body, never recipients or timestamps of the current message.
internal sealed record QuotedEnvelope(string Subject, string From, string Date, string To, string Cc)
{
    // Quoted timestamps belong to the original sender. Never infer an offset from this workstation.
    private static readonly Regex ParenthesizedZone = new(@"\s*\([^()]*\(?GMT(?<offset>[+-]\d{2}:?\d{2})\)?\)\s*$", RegexOptions.IgnoreCase);
    private static readonly Regex ExplicitZone = new(@"(?:Z|GMT|UTC|[+-]\d{2}:?\d{2})$", RegexOptions.IgnoreCase);
    public string DisplayDate
    {
        get
        {
            var stamp = ParenthesizedZone.Replace(Date, " ${offset}");
            return !stamp.Contains('\n') && Regex.IsMatch(stamp, @"\b\d{4}\b") && ExplicitZone.IsMatch(stamp) &&
                DateTimeOffset.TryParse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed)
                ? parsed.ToString("yyyy-MM-dd HH:mm:ss 'GMT'zzz", CultureInfo.InvariantCulture) : Date;
        }
    }
    private static readonly Regex Field = new(
        @"^(?<label>From|Date|Sent|To|Cc|Subject|发件人|寄件人|发送时间|发送日期|日期|时间|收件人|抄送人?|主题|主旨)[ \t]*(?:[:：]?[ \t]*\|[ \t]*(?<cell>[\s\S]*?)\s*\||[:：][ \t]*(?<value>.*))$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static (string Kind, string Value)? Parse(string text)
    {
        var match = Field.Match(text.Trim().TrimStart('•', '·', '●', '▪').TrimStart());
        if (!match.Success) return null;
        var kind = match.Groups["label"].Value.ToLowerInvariant() switch
        {
            "from" or "发件人" or "寄件人" => "quoted-from",
            "sent" or "date" or "发送时间" or "发送日期" or "日期" or "时间" => "quoted-date",
            "to" or "收件人" => "quoted-to",
            "cc" or "抄送" or "抄送人" => "quoted-cc",
            _ => "quoted-subject"
        };
        return (kind, (match.Groups["cell"].Success ? match.Groups["cell"] : match.Groups["value"]).Value.Trim());
    }

    // A flattened Outlook header can put several fields on one line. Only split the conventional
    // From + Sent/Date sequence; everything after Subject belongs to the subject, even "To:".
    private static readonly Regex InlineLabel = new(@"(?<=\s)(?:Sent|Date|To|Cc|Subject|发送时间|发送日期|日期|时间|收件人|抄送人?|主题|主旨)\s*[:：]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static List<(string Kind, string Value)>? InlineFields(string line)
    {
        if (Parse(line)?.Kind != "quoted-from") return null;
        var matches = InlineLabel.Matches(line);
        if (matches.Count == 0 || Parse(matches[0].Value)?.Kind != "quoted-date") return null;
        var fields = new List<(string Kind, string Value)>();
        var start = 0;
        foreach (Match m in matches)
        {
            fields.Add(Parse(line[start..m.Index])!.Value);
            start = m.Index;
            if (Parse(m.Value)?.Kind == "quoted-subject") break;
        }
        fields.Add(Parse(line[start..])!.Value);
        return fields.All(f => f.Value.Length > 0) ? fields : null;
    }

    internal static bool IsField(MailBlock block) =>
        block.Kind is "quoted-from" or "quoted-date" or "quoted-subject" or "quoted-to" or "quoted-cc";

    internal static QuotedEnvelope? Collect(IEnumerable<MailBlock> blocks)
    {
        var fields = blocks.Where(IsField).ToLookup(b => b.Kind, b => string.Concat(b.Runs.Select(r => r.Text)));
        if (fields.Count == 0) return null;
        string Values(string key) => string.Join("\n", fields[key]);
        return new(Values("quoted-subject"), Values("quoted-from"), Values("quoted-date"), Values("quoted-to"), Values("quoted-cc"));
    }
}
