using System.Globalization;

namespace Eendraad.Core;

public enum Severity { Info, Warning }

public sealed record Finding(Severity Severity, string Where, string Message);

/// <summary>
/// Plausibility hints on the drawn installation. These are drafting aids, not a statement of
/// AREI compliance: the installer and the inspection body remain responsible for that.
/// </summary>
public static class AreiChecks
{
    /// <summary>Typical maximum protective-device rating (A) for a copper cable cross-section (mm²).</summary>
    public static readonly IReadOnlyDictionary<double, int> MaxBreakerForSection = new Dictionary<double, int>
    {
        [1.5] = 16, [2.5] = 20, [4] = 25, [6] = 32, [10] = 40, [16] = 63,
    };

    static double? Section(string cableText)
    {
        // "VOB 3G2,5" -> 2.5 ; "XVB 3x10" -> 10
        var i = cableText.LastIndexOfAny(['G', 'x', 'X']);
        if (i < 0 || i + 1 >= cableText.Length) return null;
        return double.TryParse(cableText[(i + 1)..].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    public static List<Finding> Run(AreiDocument doc, DocumentInfo? info)
    {
        var list = new List<Finding>();

        if (doc.Boards.Count == 0 || !doc.Circuits.Any())
            list.Add(new(Severity.Warning, "Document", "No circuits found: add circuit breakers with a circuit name (NaamKring)."));

        foreach (var board in doc.Boards)
        {
            if (board.Differential == null && board.Circuits.Count > 0)
                list.Add(new(Severity.Warning, "Board", $"Circuits {board.Circuits[0].Letter}–{board.Circuits[^1].Letter} have no differential (residual current) device above them."));

            foreach (var c in board.Circuits)
            {
                var where = $"Circuit {c.Letter} ({c.Name})";
                if (c.CableText.Length == 0 && c.Points.Count > 0)
                    list.Add(new(Severity.Warning, where, "No cable (Leiding) with type and cross-section is drawn."));

                if (Section(c.CableText) is { } s && MaxBreakerForSection.TryGetValue(s, out var max)
                    && int.TryParse(c.Breaker.Attributes.GetValueOrDefault("NominaleStroomsterkte"), out var rating) && rating > max)
                    list.Add(new(Severity.Warning, where,
                        $"Breaker {rating} A is above the usual maximum of {max} A for {s.ToString(CultureInfo.InvariantCulture).Replace('.', ',')} mm² (depends on the installation method)."));

                if (c.Name.Length == 0)
                    list.Add(new(Severity.Warning, where, "Circuit has no name."));

                if (board.Differential?.Attributes.GetValueOrDefault("VerliesStroomsterkte") is { } ma && int.TryParse(ma, out var m) && m > 30
                    && c.Points.Any(p => p.Items.Any(i => i.Node.Kind == "Contactdoos")))
                    list.Add(new(Severity.Info, where,
                        $"Socket circuit on a {m} mA differential: check the residual-current protection required for this type of building."));
            }

            var names = board.Circuits.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Key.Length > 0 && g.Count() > 1);
            foreach (var g in names)
                list.Add(new(Severity.Info, "Board", $"{g.Count()} circuits are named '{g.Key}' ({string.Join(", ", g.Select(c => c.Letter))}); distinct names make the list easier to read."));
        }

        if (info != null)
        {
            if (info.Client.Length == 0) list.Add(new(Severity.Warning, "Document", "Client name is empty (shown in the title block)."));
            if (info.SiteAddress.Length == 0 && info.ClientAddress.Length == 0) list.Add(new(Severity.Warning, "Document", "No address for the installation site."));
            if (info.Installer.Length == 0) list.Add(new(Severity.Warning, "Document", "Installer name is empty."));
        }
        return list;
    }
}
