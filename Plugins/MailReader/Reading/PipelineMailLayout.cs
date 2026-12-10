using DigitalWorkstation.MailReader.Inbox;
namespace DigitalWorkstation.MailReader.Reading;

// The HTML reader (and existing disk snapshots) marks the end of each table cell
// with its own run. Image elements can split a single row across several blocks.
internal static class PipelineMailLayout
{
    internal sealed record Row(MailRun[] Label, MailBlock Value);

    internal static List<Row>? Read(MailMessage message, MailBlock[] blocks)
    {
        if (!(message.Subject.Contains("pipeline", StringComparison.OrdinalIgnoreCase) || message.Subject.Contains("流水线")) ||
            !(message.From.Contains("GitLab", StringComparison.OrdinalIgnoreCase) ||
              blocks.Any(b => b.Kind == "image" && b.Description == "GitLab")) ||
            !blocks.Any(b => b.Runs.Any(IsCellEnd))) return null;

        var rows = new List<Row>();
        MailBlock? pending = null;
        foreach (var block in blocks)
        {
            if (block.Kind == "image" && block.ImageId == null)
            {
                var alt = block.Description?.Trim();
                if (string.IsNullOrEmpty(alt) || alt.Equals("GitLab", StringComparison.OrdinalIgnoreCase) ||
                    alt is "✓" or "✔" or "✗" or "✘") continue;
            }
            if (block.Kind is "image" or "unsupported-image" or "pre")
            {
                FlushPending();
                rows.Add(new([],block));
                continue;
            }
            var cells = new List<MailRun[]>();
            var cell = new List<MailRun>();
            void EndCell()
            {
                while (cell.Count > 0 && string.IsNullOrWhiteSpace(cell[0].Text)) cell.RemoveAt(0);
                while (cell.Count > 0 && string.IsNullOrWhiteSpace(cell[^1].Text)) cell.RemoveAt(cell.Count-1);
                if (cell.Count > 0)
                {
                    cell[0] = cell[0] with { Text = cell[0].Text.TrimStart() };
                    cell[^1] = cell[^1] with { Text = cell[^1].Text.TrimEnd() };
                    cells.Add(cell.ToArray());
                }
                cell.Clear();
            }
            foreach (var run in block.Runs)
                if (IsCellEnd(run)) EndCell(); else cell.Add(run);
            EndCell();
            if (cells.Count == 0) continue;
            bool startsWithDivider = block.Runs.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Text)) is {} first && IsCellEnd(first);
            if (pending != null && startsWithDivider && cells.Count == 1)
            {
                rows.Add(new(pending.Runs,block with { Runs=cells[0] }));
                pending = null;
                continue;
            }
            FlushPending();
            if (cells.Count == 2) rows.Add(new(cells[0],block with { Runs=cells[1] }));
            else if (cells.Count == 1 && !startsWithDivider && block.Runs.Any(IsCellEnd))
                pending = block with { Runs=cells[0] };
            else
            {
                // Retain every cell in wider data tables in its original order.
                var runs = cells.SelectMany((c,i) => i == 0 ? c : c.Prepend(new MailRun("  ·  "))).ToArray();
                rows.Add(new([],block with { Runs=runs }));
            }
        }
        FlushPending();
        return rows.Any(r=>r.Label.Length != 0) ? rows : null;

        void FlushPending()
        {
            if (pending != null) rows.Add(new([],pending));
            pending = null;
        }
    }

    private static bool IsCellEnd(MailRun run) => run is { Text: " | ", Bold: false, Italic: false, Link: null };
}
