using HtmlAgilityPack;
using System.Text.RegularExpressions;

namespace DigitalWorkstation.MailReader.Reading;

public sealed record MailTableCell(int Table, int Row, int Column, int RowSpan, int ColumnSpan, bool Header)
{
    internal bool IsValid => Table > 0 && Row >= 0 && Column >= 0 && RowSpan > 0 && ColumnSpan > 0
        && (long)Row + RowSpan <= 512 && (long)Column + ColumnSpan <= 32;
}

internal static class MailTableLayout
{
    // Only promote a leaf table with a recognizable heading row and following data.
    // Presentation wrappers, letterheads and two-column envelope fields use the normal reader.
    internal static Dictionary<HtmlNode, MailTableCell>? Identify(HtmlNode table, int id)
    {
        if (table.GetAttributeValue("role","").Trim().Equals("presentation",StringComparison.OrdinalIgnoreCase))
            return null;
        var rows = table.ChildNodes.SelectMany(n => n.Name is "thead" or "tbody" or "tfoot"
                ? n.ChildNodes.AsEnumerable() : new[] { n })
            .Where(n => n.Name == "tr").Take(513).ToArray();
        if (rows.Length is < 2 or > 512) return null;
        var cells = rows.Select(r => r.ChildNodes.Where(c => c.Name is "td" or "th").ToArray()).ToArray();
        if (cells.Any(r => r.Length > 32)) return null;
        bool Label(HtmlNode c) => !string.IsNullOrWhiteSpace(HtmlEntity.DeEntitize(c.InnerText)) &&
            (c.Name == "th" || c.DescendantsAndSelf().Any(n => n.Name is "b" or "strong" ||
                Regex.IsMatch(n.GetAttributeValue("style",""), @"font-weight\s*:\s*(bold|[6-9]00)", RegexOptions.IgnoreCase)));
        int header = Array.FindIndex(cells, r => r.Length >= 2);
        if (header < 0 || header == rows.Length-1 || header > 1) return null;
        var labels = cells[header];
        if (!(labels.All(Label) || rows[header].ParentNode?.Name == "thead" ||
            (labels.Length >= 3 && (HtmlEntity.DeEntitize(labels[0].InnerText).Trim() == "序号" ||
                header == 1 && cells[0].Length == 1 && cells[0][0].GetAttributeValue("colspan",1) == labels.Length))))
            return null;
        if (table.Descendants("table").Any()) return null;
        var map = new Dictionary<HtmlNode,MailTableCell>();
        var occupiedUntil = new int[32];
        for (int row=0; row<rows.Length; row++)
        {
            int col=0;
            foreach (var cell in cells[row])
            {
                int width = Math.Max(1,cell.GetAttributeValue("colspan",1));
                int height = cell.GetAttributeValue("rowspan",1);
                height = height == 0 ? rows.Length-row : Math.Clamp(height,1,rows.Length-row);
                while (col<32 && occupiedUntil[col]>row) col++;
                if (width>32-col || occupiedUntil.AsSpan(col,width).ContainsAnyExceptInRange(0,row)) return null;
                map.Add(cell,new(id,row,col,height,width,row==header || cell.Name=="th"));
                Array.Fill(occupiedUntil,row+height,col,width);
                col+=width;
            }
        }
        return map;
    }
}
