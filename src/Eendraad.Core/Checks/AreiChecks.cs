using System.Globalization;
using Eendraad.Core.Import;

namespace Eendraad.Core.Checks;

public enum Severity { Info, Warning }

/// <param name="NodeId">The diagram node the finding is about (to select it), or null.</param>
/// <param name="Tab">The tab to show for findings that are not about a diagram node ("Document", "Floor plan", "Diagram").</param>
public sealed record Finding(Severity Severity, string Where, string Message, string? NodeId = null, string? Tab = null);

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

    /// <summary>The smallest usual cross-section (mm², written with a comma as in the cable text) for a breaker of this rating.</summary>
    public static string MinimumSectionFor(int amps)
    {
        var section = MaxBreakerForSection.Where(p => p.Value >= amps).OrderBy(p => p.Key).Select(p => p.Key).DefaultIfEmpty(MaxBreakerForSection.Keys.Max()).First();
        return section.ToString(CultureInfo.InvariantCulture).Replace('.', ',');
    }

    /// <summary>Number of conductors in a cable text such as "XVB 5G6", or null when not stated.</summary>
    static int? ConductorCount(AreiCircuit c)
    {
        var t = c.CableText;
        var i = t.LastIndexOf(' ');
        var tail = i >= 0 ? t[(i + 1)..] : t;
        var k = tail.IndexOfAny(['G', 'x', 'X']);
        return k > 0 && int.TryParse(tail[..k], out var n) ? n : null;
    }

    static double? Section(string cableText)
    {
        // "VOB 3G2,5" -> 2.5 ; "XVB 3x10" -> 10
        var i = cableText.LastIndexOfAny(['G', 'x', 'X']);
        if (i < 0 || i + 1 >= cableText.Length) return null;
        return double.TryParse(cableText[(i + 1)..].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    /// <summary>What an import left in a "Check: ..." note on a breaker, in words (a missing sensitivity has a finding of its own).</summary>
    static string LeftOpen(DiagramNode breaker) => string.Join(", ", breaker.Satellites
        .Where(s => s.Kind == "Nota").Select(s => s.Attributes.GetValueOrDefault("Tekst") ?? "").Where(t => t.StartsWith(BoardImporter.CheckMark, StringComparison.Ordinal))
        .SelectMany(t => t[BoardImporter.CheckMark.Length..].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        .Where(k => k != "sensitivity_ma")
        .Select(k => k switch
        {
            "type" => Loc.T("Type"), "rating_a" => Loc.T("Rating (A)"), "name" => Loc.T("Name"), "curve" => Loc.T("Curve"),
            "cable_type" => Loc.T("Cable type"), "cross_section_mm2" => Loc.T("Section (mm²)"), _ => k,
        }));

    public static List<Finding> Run(AreiDocument doc, DocumentInfo? info, FloorPlan? plan = null)
    {
        var list = new List<Finding>();

        if (doc.Boards.Count == 0 || !doc.Circuits.Any())
            list.Add(new(Severity.Warning, Loc.T("Document"), Loc.T("No circuits found: add circuit breakers with a circuit name (NaamKring)."), Tab: "Schema"));

        foreach (var board in doc.Boards)
        {
            if (board.ProtectedBy == null && board.Circuits.Count > 0)
                list.Add(new(Severity.Warning, Loc.T("Board"), Loc.T("Circuits {0} have no differential (residual current) device above them.", string.Join(", ", board.Circuits.Select(c => c.Letter))), board.Circuits[0].Breaker.Id));
            if (board.Differential is { } differential && string.IsNullOrWhiteSpace(differential.Attributes.GetValueOrDefault("VerliesStroomsterkte")))
                list.Add(new(Severity.Warning, Loc.T("Board"), Loc.T("The sensitivity (mA) of this differential is not filled in: read it on the device."), differential.Id));

            if (board.Differential != null && LeftOpen(board.Differential) is { Length: > 0 } open)
                list.Add(new(Severity.Warning, Loc.T("Board"), Loc.T("Not checked since the import: {0}. Correct it, then delete the note.", open), board.Differential.Id));

            foreach (var c in board.Circuits)
            {
                var where = Loc.T("Circuit {0} ({1})", c.Letter, c.Name);
                if (!ReferenceEquals(c.Breaker, board.Differential) && LeftOpen(c.Breaker) is { Length: > 0 } unsure)
                    list.Add(new(Severity.Warning, where, Loc.T("Not checked since the import: {0}. Correct it, then delete the note.", unsure), c.Breaker.Id));
                if (c.CableText.Length == 0 && c.Points.Count > 0)
                    list.Add(new(Severity.Warning, where, Loc.T("No cable (Leiding) with type and cross-section is drawn."), c.Breaker.Id));

                if (Section(c.CableText) is { } s && MaxBreakerForSection.TryGetValue(s, out var max)
                    && int.TryParse(c.Breaker.Attributes.GetValueOrDefault("NominaleStroomsterkte"), out var rating) && rating > max)
                    list.Add(new(Severity.Warning, where,
                        Loc.T("Breaker {0} A is above the usual maximum of {1} A for {2} mm² (depends on the installation method).", rating, max, s.ToString(CultureInfo.InvariantCulture).Replace('.', ',')), c.Breaker.Id));

                if (ConductorCount(c) is { } cores)
                {
                    var expected = board.Poles switch { 2 => 3, 3 => 4, _ => 5 };
                    if (cores > expected)
                        list.Add(new(Severity.Info, where, Loc.T("Cable has {0} conductors but the installation is set to {1}P: check the supply type on the Document tab.", cores, board.Poles), c.Breaker.Id));
                }

                if (c.Name.Length == 0)
                    list.Add(new(Severity.Warning, where, Loc.T("Circuit has no name."), c.Breaker.Id));

                if (board.ProtectedBy?.Attributes.GetValueOrDefault("VerliesStroomsterkte") is { } ma && int.TryParse(ma, out var m) && m > 30
                    && c.Points.Any(p => p.Items.Any(i => i.Node.Kind == "Contactdoos")))
                    list.Add(new(Severity.Info, where,
                        Loc.T("Socket circuit on a {0} mA differential: check the residual-current protection required for this type of building.", m), c.Breaker.Id));
            }

            var names = board.Circuits.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Key.Length > 0 && g.Count() > 1);
            foreach (var g in names)
                list.Add(new(Severity.Info, Loc.T("Board"), Loc.T("{0} circuits are named '{1}' ({2}); distinct names make the list easier to read.", g.Count(), g.Key, string.Join(", ", g.Select(c => c.Letter))), g.First().Breaker.Id));
        }

        // Floor plan elements this program cannot draw stay in the file but are missing from the printout.
        if (plan != null)
            for (var i = 0; i < plan.Pages.Count; i++)
                foreach (var g in plan.Pages[i].Elements.Where(e => e.Kind == PlanElementKind.Other).GroupBy(e => e.Tag))
                    list.Add(new(Severity.Warning, Loc.T("Floor plan page {0}", i + 1),
                        Loc.T("{0} element(s) of type '{1}' are kept in the file but cannot be drawn here, so they will be missing from the printout.", g.Count(), g.Key), Tab: "Floor plan"));

        if (info != null)
        {
            if (info.Client.Length == 0) list.Add(new(Severity.Warning, Loc.T("Document"), Loc.T("Client name is empty (shown in the title block)."), Tab: "Document"));
            if (info.SiteAddress.Length == 0 && info.ClientAddress.Length == 0) list.Add(new(Severity.Warning, Loc.T("Document"), Loc.T("No address for the installation site."), Tab: "Document"));
            if (info.Installer.Length == 0) list.Add(new(Severity.Warning, Loc.T("Document"), Loc.T("Installer name is empty."), Tab: "Document"));
        }
        return list;
    }
}
