using ClosedXML.Excel;

namespace Eendraad.Core.Output;

public sealed record CircuitRow(string Name, string Breaker, string Cable, string Points);
public sealed record PartRow(string Kind, string Description, int Count);

sealed class NaturalComparer : IComparer<string>
{
    public static readonly NaturalComparer Instance = new();
    public int Compare(string? a, string? b) => string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase) switch
    {
        var c when c != 0 => Natural(a ?? "", b ?? ""),
        _ => 0,
    };

    static int Natural(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
            {
                int si = i, sj = j;
                while (i < a.Length && char.IsDigit(a[i])) i++;
                while (j < b.Length && char.IsDigit(b[j])) j++;
                var na = long.Parse(a[si..i]); var nb = long.Parse(b[sj..j]);
                if (na != nb) return na.CompareTo(nb);
            }
            else
            {
                var c = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                if (c != 0) return c;
                i++; j++;
            }
        }
        return (a.Length - i).CompareTo(b.Length - j);
    }
}

public static class Reports
{
    static readonly string[] PointKinds = ["Contactdoos", "Lichtpunt", "Schakelaar", "Toestel", "Motor", "Zonnepaneel"];

    static IEnumerable<DiagramNode> Walk(DiagramNode n)
    {
        yield return n;
        foreach (var c in n.Children.Concat(n.Satellites).SelectMany(Walk)) yield return c;
    }

    static string A(DiagramNode n, string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";

    public static List<CircuitRow> Circuits(IEnumerable<DiagramNode> roots, bool sortAlphabetically = false)
    {
        var rows = new List<CircuitRow>();
        foreach (var n in roots.SelectMany(Walk).Where(n => n.Kind == "AutomatischeSchakelaar" && A(n, "NaamKring").Length > 0))
        {
            var below = n.Children.Concat(n.Satellites).SelectMany(Walk).ToList();
            var breaker = string.Join(" ", new[] { A(n, "NominaleStroomsterkte") is { Length: > 0 } r ? r + "A" : "", A(n, "Uitschakelcurve") }.Where(s => s.Length > 0));
            var cable = below.FirstOrDefault(d => d.Kind == "Leiding");
            var cableText = cable == null ? "" : cable.Label;
            var points = string.Join(", ", below.Where(d => PointKinds.Contains(d.Kind))
                .GroupBy(d => d.DisplayName).Select(g => $"{g.Count()}x {g.Key}"));
            rows.Add(new CircuitRow(A(n, "NaamKring"), breaker, cableText, points));
        }
        return sortAlphabetically ? rows.OrderBy(r => r.Name, NaturalComparer.Instance).ToList() : rows;
    }

    static string Describe(DiagramNode n)
    {
        var name = A(n, "NaamKring");
        return (name.Length == 0 ? n.Label : n.Label.Replace(name, "")).Trim();
    }

    public static List<PartRow> Parts(IEnumerable<DiagramNode> roots) =>
        roots.SelectMany(Walk).Where(n => n.Kind is not ("StartNode" or "Nota"))
            .GroupBy(n => (n.Kind, Desc: n.Kind is "AutomatischeSchakelaar" or "Leiding" ? Describe(n) : ""))
            .Select(g => new PartRow(g.Key.Kind, g.Key.Desc, g.Count()))
            .OrderBy(p => p.Kind).ThenBy(p => p.Description).ToList();

    public static void WriteXlsx(string path, IEnumerable<DiagramNode> roots, bool sortAlphabetically = false)
    {
        roots = roots.ToList();
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Circuits");
        string[] h = ["Circuit", "Breaker", "Cable", "Points"];
        for (var i = 0; i < h.Length; i++) { ws.Cell(1, i + 1).Value = h[i]; ws.Cell(1, i + 1).Style.Font.Bold = true; }
        var r = 2;
        foreach (var c in Circuits(roots, sortAlphabetically)) { ws.Cell(r, 1).Value = c.Name; ws.Cell(r, 2).Value = c.Breaker; ws.Cell(r, 3).Value = c.Cable; ws.Cell(r, 4).Value = c.Points; r++; }
        ws.Columns().AdjustToContents();

        var wp = wb.AddWorksheet("Parts");
        string[] h2 = ["Item", "Description", "Count"];
        for (var i = 0; i < h2.Length; i++) { wp.Cell(1, i + 1).Value = h2[i]; wp.Cell(1, i + 1).Style.Font.Bold = true; }
        r = 2;
        foreach (var p in Parts(roots)) { wp.Cell(r, 1).Value = p.Kind; wp.Cell(r, 2).Value = p.Description; wp.Cell(r, 3).Value = p.Count; r++; }
        wp.Columns().AdjustToContents();
        wb.SaveAs(path);
    }
}
