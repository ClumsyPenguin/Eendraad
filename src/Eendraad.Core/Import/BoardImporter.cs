using System.Globalization;
using Eendraad.Core.Document;
using Eendraad.Core.Model;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.Core.Import;

/// <summary>Turns a <see cref="BoardDescription"/> into a new document: a board, its differentials and a circuit breaker per circuit.</summary>
public static class BoardImporter
{
    /// <summary>How a note starts that lists what still has to be checked after an import.</summary>
    public const string CheckMark = "Check: ";

    static readonly string[] DifferentialTypes = { "Type A", "Type AC", "Type B", "Type F" };

    public static DraadDocument Build(BoardDescription board)
    {
        var doc = DraadDocument.CreateNew();
        var ed = new DraadEditor(doc);
        var start = doc.Root.Element("RootNodes")!.Elements("StartNode").First().Attribute("Id")!.Value;
        var supply = ed.AddChild(start, "Verdeelbord");
        foreach (var diff in board.Differentials) AddDifferential(ed, supply, diff);
        if (!string.IsNullOrWhiteSpace(board.Remarks)) ed.AddChild(start, "Nota", new Dictionary<string, string> { ["Tekst"] = "Import: " + board.Remarks!.Trim() }, satellite: true);
        return doc;
    }

    /// <summary>Adds a differential under <paramref name="parentId"/> (a board, or the cable of a breaker that feeds a subboard) with its circuits.</summary>
    static void AddDifferential(DraadEditor ed, string parentId, DifferentialInfo diff)
    {
        var attrs = new Dictionary<string, string>
        {
            ["VerliesstroomschakelaarType"] = DifferentialTypes.FirstOrDefault(t => t.Equals(diff.Type, StringComparison.OrdinalIgnoreCase)) ?? "Type A",
        };
        // an unread sensitivity is left out, never guessed: 30 mA on paper that is 300 mA on the wall is dangerous
        if (diff.SensitivityMa is { } ma and > 0) attrs["VerliesStroomsterkte"] = ma.ToString(CultureInfo.InvariantCulture);
        if (diff.RatingA is { } r) attrs["NominaleStroomsterkte"] = r.ToString(CultureInfo.InvariantCulture);
        if (diff.Meter) parentId = ed.AddChild(parentId, "Teller");
        var diffId = ed.AddChild(parentId, "AutomatischeSchakelaar", attrs);
        // what was not read is said in a note (the default type is a guess)
        var check = new List<string>();
        if (diff.SensitivityMa is not > 0) check.Add("sensitivity_ma");
        if (!DifferentialTypes.Any(t => t.Equals(diff.Type, StringComparison.OrdinalIgnoreCase))) check.Add("type");
        if (diff.RatingA is null) check.Add("rating_a");
        if (check.Count > 0)
            ed.AddChild(diffId, "Nota", new Dictionary<string, string> { ["Tekst"] = CheckMark + string.Join(", ", check) }, satellite: true);
        var circuitBoard = ed.AddChild(diffId, "Verdeelbord");
        foreach (var c in diff.Circuits) AddCircuit(ed, circuitBoard, c);
        foreach (var sub in diff.Differentials) AddDifferential(ed, circuitBoard, sub);
    }

    static void AddCircuit(DraadEditor ed, string boardId, CircuitInfo c)
    {
        // a breaker that feeds a subboard is not a circuit of its own: it has no name, and its cable ends in the subboard's differential
        var attrs = new Dictionary<string, string>();
        if (c.Feeds.Count == 0) attrs["NaamKring"] = c.Name.Trim();
        // the letter on the drawing is kept, so a breaker that feeds a subboard does not shift every letter after it
        if (c.Feeds.Count == 0 && System.Text.RegularExpressions.Regex.IsMatch(c.Name.Trim(), "^[A-Za-z]{1,2}$")) attrs["VasteLetter"] = c.Name.Trim().ToUpperInvariant();
        if (c.RatingA is { } a) attrs["NominaleStroomsterkte"] = a.ToString(CultureInfo.InvariantCulture);
        if (c.Curve is { } curve && curve.Trim().ToUpperInvariant() is "B" or "C" or "D") attrs["Uitschakelcurve"] = curve.Trim().ToUpperInvariant();
        var id = ed.AddChild(boardId, "AutomatischeSchakelaar", attrs);

        var cable = new Dictionary<string, string>();
        if (!string.IsNullOrWhiteSpace(c.CableType)) cable["GeleiderType"] = c.CableType.Trim();
        if (!string.IsNullOrWhiteSpace(c.CrossSectionMm2)) cable["GeleiderDoorsnede"] = c.CrossSectionMm2.Trim().Replace('.', ',');
        // points hang on the cable even when nothing of it could be read; the cable is then left empty rather than guessed
        string? cableId = cable.Count > 0 || c.Feeds.Count > 0 || c.Points.Count > 0 ? ed.AddChild(id, "Leiding", cable) : null;
        foreach (var sub in c.Feeds) AddDifferential(ed, cableId!, sub);
        foreach (var point in c.Points) AddPoint(ed, cableId!, point);

        // a circuit the reader was unsure about carries a note, so the user checks it in the editor
        if (c.Uncertain.Count > 0)
            ed.AddChild(id, "Nota", new Dictionary<string, string> { ["Tekst"] = CheckMark + string.Join(", ", c.Uncertain) }, satellite: true);
    }

    static readonly string[] CountWords = ["Een", "Twee", "Drie", "Vier", "Vijf", "Zes", "Zeven", "Acht", "Negen", "Tien"];

    /// <summary>A point: its first symbol hangs on the cable, every next one on the symbol above it.</summary>
    static void AddPoint(DraadEditor ed, string cableId, PointInfo point)
    {
        var parent = cableId;
        foreach (var item in point.Items)
        {
            var kind = item.Kind;
            Dictionary<string, string> attrs;
            if (kind == "Nota" || !SymbolLibrary.Known.Contains(kind))
            {
                // a symbol the format has no editor for yet is kept as a note, so nothing the reader saw is lost silently
                attrs = new() { ["Tekst"] = kind is "Nota" ? item.Label ?? "" : $"{kind} {item.Label}".Trim() };
                kind = "Nota";
            }
            else attrs = Attributes(item, PropertyCatalog.For(kind));
            // a symbol without a number field of its own (solar panels) that is drawn several times becomes that many symbols in a row
            var repeat = kind != "Nota" && item.Count is { } n and > 1 && PropertyCatalog.For(kind).All(d => d.Attribute != "Aantal") ? Math.Min(n, 50) : 1;
            for (var i = 0; i < repeat; i++) parent = ed.AddChild(parent, kind, attrs);
        }
    }

    static Dictionary<string, string> Attributes(ItemInfo item, IReadOnlyList<PropertyDef> defs)
    {
        var attrs = new Dictionary<string, string>();
        PropertyDef? Def(string name) => defs.FirstOrDefault(d => d.Attribute == name);
        if (item.Count is { } n and > 1 && Def("Aantal") is { } count)
            attrs["Aantal"] = count.Kind == PropertyKind.Choice ? CountWords[Math.Min(n, CountWords.Length) - 1] : n.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(item.Type) && Def("Type") is { } type && (type.Choices == null || type.Choices.Contains(item.Type.Trim())))
            attrs["Type"] = item.Type.Trim();
        foreach (var flag in item.Flags)
            if (Def(flag) is { Kind: PropertyKind.Flag }) attrs[flag] = "Ja";
        if (!string.IsNullOrWhiteSpace(item.Label) && Def("Tekst") != null) attrs["Tekst"] = item.Label.Trim();
        return attrs;
    }
}
