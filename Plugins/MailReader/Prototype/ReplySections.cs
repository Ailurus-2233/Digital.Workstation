using DigitalWorkstation.MailReader.Inbox;
using DigitalWorkstation.MailReader.Reading;
using System.Text;
using System.Text.RegularExpressions;
using DigitalWorkstation.MailReader.Resources;

namespace DigitalWorkstation.MailReader.Prototype;

// Sections refer only to content present in this message, never to inferred inbox conversations.
internal static class ReplySections
{
    internal sealed record Section(bool Quoted, string Title, List<MailBlock> Blocks)
    {
        public QuotedEnvelope? Envelope { get; init; }
        public int Depth { get; init; }
        public bool Continuation { get; init; }
        public bool Forward { get; init; }
    }

    private static readonly Regex ReplySubject = new(@"^(?:re|回复|答复)\s*[:：]", RegexOptions.IgnoreCase);
    private static readonly Regex ForwardSubject = new(@"^(?:fw|fwd|转发)\s*[:：]", RegexOptions.IgnoreCase);
    private static readonly Regex Original = new(@"^[-‐–—]{2,}\s*(original message|原始邮件|邮件原文)\s*[-‐–—]{2,}$", RegexOptions.IgnoreCase);
    private static readonly Regex Wrote = new(@"^(?:On\s+.+\bwrote:|.{1,240}(?:写道|写于)[：:])$", RegexOptions.IgnoreCase);
    private static readonly Regex OriginalLabel = new(@"^(?:Original(?: message)?|原始邮件|邮件原文)\s*[:：]$", RegexOptions.IgnoreCase);
    private static readonly Regex ForwardMarker = new(@"^(?:[-‐–—]{2,}\s*(?:forwarded message|转发的原邮件|转发邮件|转发的邮件)\s*[-‐–—]{2,}|(?:begin forwarded message|转发邮件|转发的原邮件)\s*[:：])$", RegexOptions.IgnoreCase);
    private static string HeaderText(string text) => text.Trim().TrimStart('•', '·', '●', '▪').TrimStart();

    // Some clients put the signature, Original: and envelope in one styled paragraph separated by <br>.
    private static IEnumerable<MailBlock> EnvelopeLines(MailBlock block)
    {
        if (block.Cell != null || block.Runs.Length <= 1 || !block.Runs.Any(r => r.Text.Contains('\n')) ||
            QuotedEnvelope.Parse(string.Concat(block.Runs.Select(r => r.Text))) is not null ||
            !string.Concat(block.Runs.Select(r => r.Text)).Split('\n').Any(line => OriginalLabel.IsMatch(HeaderText(line)) || QuotedEnvelope.Parse(line) is not null))
        {
            yield return block;
            yield break;
        }
        var row = new List<MailRun>();
        foreach (var run in block.Runs)
        {
            var pieces = run.Text.Split('\n');
            for (int i = 0; i < pieces.Length; i++)
            {
                if (i != 0)
                {
                    yield return block with { Runs = row.Count > 0 ? row.ToArray() : [new MailRun("")] };
                    row.Clear();
                }
                if (pieces[i].Length > 0) row.Add(run with { Text = pieces[i] });
            }
        }
        if (row.Count > 0) yield return block with { Runs = row.ToArray() };
    }

    public static List<Section>? Split(MailMessage mail, MailBlock[] blocks)
    {
        bool forwardedSubject = ForwardSubject.IsMatch(mail.Subject.TrimStart());
        bool reply = mail.HasReplyHeader || ReplySubject.IsMatch(mail.Subject.TrimStart()) || forwardedSubject;
        var lines = new List<(MailBlock Block, int Depth, string Text, MailBlock? Source)>();
        foreach (var block in blocks.SelectMany(EnvelopeLines))
        {
            var depth = block.QuoteDepth;
            // Older cache snapshots retain "quote" but have no separate quote nesting metadata.
            if (depth == 0 && block.Kind == "quote") depth = 1;
            // A cell is body content, including when its text resembles a reply header.
            var text = block.Cell == null ? string.Concat(block.Runs.Select(r => r.Text)) : "\uFFFC";
            if (block.Cell == null && depth == 0 && block.Kind == "paragraph" && block.Runs is [ { Bold: false, Italic: false, Link: null } run ]
                && (text.Contains('\n') || text.StartsWith('>')))
            {
                foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
                {
                    var line = raw.AsSpan().TrimStart();
                    int d = 0;
                    while (line.StartsWith(">")) { d++; line = line[1..]; if (line.StartsWith(" ")) line = line[1..]; }
                    var value = d > 0 ? line.ToString() : raw;
                    lines.Add((block with { Runs = [run with { Text = value }] }, d, value.Trim(), block));
                }
            }
            else lines.Add((block, depth, text.Trim(), null));
        }
        var sections = new List<Section>();
        int last = -1;
        // Once an original message has been identified, formatting inside it does not start a message.
        // Keep its HTML boundary so replies written after a closing blockquote remain in their original order.
        var scopes = new Stack<(int StartDepth, int SectionDepth)>();
        bool legacyQuotes = blocks.Any(b => b.Kind == "quote" && b.QuoteDepth == 0);
        MailBlock? pending = null;
        var buffer = new StringBuilder();
        void Flush()
        {
            if (pending is null) return;
            sections[^1].Blocks.Add(pending with { Runs = [new MailRun(buffer.ToString())] });
            buffer.Clear();
            pending = null;
        }
        // Match the visible envelope independently of the MIME reply headers, including on old caches.
        var nextContent = new int[lines.Count + 1];
        nextContent[^1] = lines.Count;
        for (int n = lines.Count - 1; n >= 0; n--)
            nextContent[n] = HeaderText(lines[n].Text).Length == 0 && lines[n].Block.Runs.Length > 0 ? nextContent[n + 1] : n;
        bool HasEnvelope(int n)
        {
            if (n >= lines.Count || QuotedEnvelope.Parse(lines[n].Text) is not { } first) return false;
            int following = nextContent[n + 1];
            return following < lines.Count && QuotedEnvelope.Parse(lines[following].Text) is { } second && first.Kind != second.Kind ||
                first.Kind == "quoted-from" && QuotedEnvelope.InlineFields(lines[n].Text) is not null;
        }
        bool inEnvelope = false, sawSender = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var (block, depth, text, source) = lines[i];
            var next = nextContent[i + 1];
            var field = HeaderText(text);
            bool attribution = Wrote.IsMatch(text);
            bool forward = ForwardMarker.IsMatch(field) && HasEnvelope(next);
            bool original = forward || Original.IsMatch(text) || OriginalLabel.IsMatch(field) && HasEnvelope(next);
            if (original) reply = true;
            var parsed = QuotedEnvelope.Parse(field);
            if (inEnvelope && field.Length == 0 && block.Runs.Length > 0 &&
                (text.Length > 0 || !sawSender && next < lines.Count && QuotedEnvelope.Parse(lines[next].Text) is not null)) continue;
            if (inEnvelope && parsed is null && depth == 0 && text.Contains('@') &&
                sections.LastOrDefault()?.Blocks.LastOrDefault() is { Kind: "quoted-to" or "quoted-cc", Runs: [var previous] } prior &&
                previous.Text.Length > 0 && ",;，；".Contains(previous.Text[^1]) && MimeKit.InternetAddressList.TryParse(text, out _))
            {
                sections[^1].Blocks[^1] = prior with { Runs = [new MailRun(previous.Text + " " + text)] };
                continue;
            }
            bool header = reply && (!inEnvelope || sawSender) && parsed?.Kind == "quoted-from" && HasEnvelope(i);
            if (header && forwardedSubject && scopes.Count == 0) forward = true;
            if (original || header) { inEnvelope = true; sawSender = false; }
            else if (parsed is null && (text.Length == 0 || field.Length != 0)) inEnvelope = false;
            bool introducesQuote = attribution && next < lines.Count && lines[next].Depth > depth;
            bool blank = text.Length == 0 && block.Runs.Length != 0;
            // Legacy snapshots still have image indentation but no QuoteDepth. An indented image
            // in an already identified quote must not close its enclosing message.
            if (legacyQuotes && depth == 0 && block.Kind is ("image" or "unsupported-image") &&
                scopes.TryPeek(out var enclosing) && block.Level >= enclosing.StartDepth)
                depth = enclosing.StartDepth;
            while (!blank && scopes.TryPeek(out var ending) && depth < ending.StartDepth)
                scopes.Pop();
            bool opensScope = original || header || (introducesQuote && scopes.Count > 0);
            if (opensScope)
            {
                int start = introducesQuote ? lines[next].Depth : depth;
                while (!forward && scopes.TryPeek(out var sibling) && sibling.StartDepth >= start) scopes.Pop();
                int sectionDepth = scopes.TryPeek(out var parent) ? parent.SectionDepth + 1 :
                    forward && last > 0 && depth >= last ? last + 1 : Math.Max(1, start);
                scopes.Push((start, sectionDepth));
            }
            if (introducesQuote) reply = true;
            int actual = scopes.TryPeek(out var scope) ? scope.SectionDepth :
                introducesQuote ? lines[next].Depth : reply ? depth : 0;
            if (blank && last >= 0) actual = last;
            if (actual != last || opensScope)
            {
                Flush();
                string title = actual == 0 ? MailResources.CurrentReply : forward ? MailResources.ForwardedMessage : MailResources.QuotedReply;
                sections.Add(new(actual != 0, title, []) { Depth = actual, Forward = forward,
                    Continuation = !opensScope && actual > 0 && actual < last });
                last = actual;
            }
            if (original && HasEnvelope(next))
            {
                Flush();
                sections[^1].Blocks.Add(block with { Kind = "quoted-marker" });
            }
            else if (inEnvelope && actual > 0 && parsed is { Value.Length: > 0 } entry)
            {
                Flush();
                foreach (var item in QuotedEnvelope.InlineFields(field) ?? [entry])
                    sections[^1].Blocks.Add(block with { Kind = item.Kind, Runs = [new MailRun(item.Value)], Level = 0 });
                if (entry.Kind == "quoted-from") sawSender = true;
            }
            else if (source is not null)
            {
                if (ReferenceEquals(pending, source)) buffer.AppendLine();
                else { Flush(); pending = source; }
                buffer.Append(block.Runs[0].Text);
            }
            else
            {
                Flush();
                sections[^1].Blocks.Add(block with { Level = Math.Max(0, block.Level - block.QuoteDepth) });
            }
        }
        Flush();
        if (!sections.Any(s => s.Quoted)) return null;
        // Keep readable labels short; the full attribution and original formatting remain in the body.
        return sections.Where(s => s.Blocks.Any(b => b.Runs.Length == 0 || b.Runs.Any(r => !string.IsNullOrWhiteSpace(r.Text))))
            .Select(s =>
            {
                if (QuotedEnvelope.Collect(s.Blocks) is { } envelope)
                {
                    var summary = string.Join(" · ", new[] {envelope.From, envelope.Subject}.Where(v => v.Length > 0)).ReplaceLineEndings(" ");
                    return s with { Envelope = envelope, Title = summary.Length == 0 ? s.Title :
                        $"{s.Title} · {(summary.Length > 72 ? summary[..72] + "…" : summary)}" };
                }
                var lead = s.Blocks.SelectMany(b => string.Concat(b.Runs.Select(r => r.Text)).Split('\n')).Select(t => t.Trim())
                    .Select(HeaderText).FirstOrDefault(t => t.Length > 0 && !Original.IsMatch(t) && !OriginalLabel.IsMatch(t));
                return s.Quoted && lead is { Length: > 0 }
                    ? s with { Title = $"{s.Title} · {(lead.Length > 48 ? lead[..48] + "…" : lead)}" } : s;
            }).ToList();
    }
}
