using System.Globalization;
using Eendraad.Core.Document;

namespace Eendraad.Core.Import;

/// <summary>Turns a <see cref="BoardDescription"/> into a new document: a board, its differentials and a circuit breaker per circuit.</summary>
public static class BoardImporter
{
    static readonly string[] DifferentialTypes = { "Type A", "Type AC", "Type B", "Type F" };

    public static DraadDocument Build(BoardDescription board)
    {
        var doc = DraadDocument.CreateNew();
        var ed = new DraadEditor(doc);
        var start = doc.Root.Element("RootNodes")!.Elements("StartNode").First().Attribute("Id")!.Value;
        var supply = ed.AddChild(start, "Verdeelbord");
        foreach (var diff in board.Differentials)
        {
            var attrs = new Dictionary<string, string>
            {
                ["VerliesStroomsterkte"] = (diff.SensitivityMa ?? 30).ToString(CultureInfo.InvariantCulture),
                ["VerliesstroomschakelaarType"] = DifferentialTypes.FirstOrDefault(t => t.Equals(diff.Type, StringComparison.OrdinalIgnoreCase)) ?? "Type A",
            };
            if (diff.RatingA is { } r) attrs["NominaleStroomsterkte"] = r.ToString(CultureInfo.InvariantCulture);
            var diffId = ed.AddChild(supply, "AutomatischeSchakelaar", attrs);
            var circuitBoard = ed.AddChild(diffId, "Verdeelbord");
            foreach (var c in diff.Circuits) AddCircuit(ed, circuitBoard, c);
        }
        if (!string.IsNullOrWhiteSpace(board.Remarks)) ed.AddChild(start, "Nota", new Dictionary<string, string> { ["Tekst"] = "Import: " + board.Remarks!.Trim() }, satellite: true);
        return doc;
    }

    static void AddCircuit(DraadEditor ed, string boardId, CircuitInfo c)
    {
        var attrs = new Dictionary<string, string> { ["NaamKring"] = c.Name.Trim() };
        if (c.RatingA is { } a) attrs["NominaleStroomsterkte"] = a.ToString(CultureInfo.InvariantCulture);
        if (c.Curve is { } curve && curve.Trim().ToUpperInvariant() is "B" or "C" or "D") attrs["Uitschakelcurve"] = curve.Trim().ToUpperInvariant();
        var id = ed.AddChild(boardId, "AutomatischeSchakelaar", attrs);

        var cable = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(c.CableType)) cable["GeleiderType"] = c.CableType.Trim();
        if (!string.IsNullOrWhiteSpace(c.CrossSectionMm2)) cable["GeleiderDoorsnede"] = c.CrossSectionMm2.Trim().Replace('.', ',');
        if (cable.Count > 0) ed.AddChild(id, "Leiding", cable);

        // a circuit the reader was unsure about carries a note, so the user checks it in the editor
        if (c.Uncertain.Count > 0)
            ed.AddChild(id, "Nota", new Dictionary<string, string> { ["Tekst"] = "Check: " + string.Join(", ", c.Uncertain) }, satellite: true);
    }
}
