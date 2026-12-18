using System.Xml.Linq;

namespace Eendraad.Core.Model;

public sealed class DiagramNode
{
    public required string Kind { get; init; }
    public string Id { get; init; } = "";
    /// <summary>Offset of a note from its node, when the document stores one (layout units, not millimetres).</summary>
    public double? PosX { get; init; }
    public double? PosY { get; init; }
    public IReadOnlyDictionary<string, string> Attributes { get; init; } = new Dictionary<string, string>();
    public List<DiagramNode> Children { get; } = new();
    public List<DiagramNode> Satellites { get; } = new();

    public string DisplayName => NameFor(Kind);

    public static string NameFor(string kind) => kind switch
    {
        "AutomatischeSchakelaar" => "Automaat",
        "StartNode" => "Start",
        "Verdeelbord" => "Bord",
        "Contactdoos" => "Stopcontact",
        "Aardingsstrip" => "Aardingsstrip",
        "DomoticaModule" => "Domotica",
        "VerdeelbordGrondplan" => "Bord (floor plan)",
        _ => kind,
    };

    public string Label
    {
        get
        {
            string A(string k) => Attributes.TryGetValue(k, out var v) ? v : "";
            return Kind switch
            {
                "AutomatischeSchakelaar" => Join(A("NaamKring"), A("NominaleStroomsterkte") is { Length: > 0 } n ? n + "A" : "", A("Uitschakelcurve")),
                "Leiding" => AreiBuilder.CableText(this),
                "Nota" => A("Tekst").Replace("\\n", " "),
                "Toestel" => A("Type"),
                _ => A("Tekst").Replace("\\n", " "),            // sockets, switches, lights ...: their own label, if they have one
            };
        }
    }

    static string Join(params string[] parts) => string.Join(" ", parts.Where(p => p.Length > 0));
}

public static class DiagramReader
{
    static readonly HashSet<string> Containers = new() { "Children", "Satellites", "Width", "Position", "P1", "P2", "Center" };

    /// <summary>Top-level diagram trees (one per StartNode).</summary>
    public static List<DiagramNode> Read(DraadDocument doc) =>
        (doc.Root.Element("RootNodes")?.Elements() ?? Enumerable.Empty<XElement>())
            .Where(e => !Containers.Contains(e.Name.LocalName)).Select(Convert).ToList();

    static double? Num(string? v) => double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;

    static DiagramNode Convert(XElement e)
    {
        var n = new DiagramNode
        {
            Kind = e.Name.LocalName,
            Id = e.Attribute("Id")?.Value ?? "",
            PosX = Num(e.Element("Position")?.Attribute("X")?.Value),
            PosY = Num(e.Element("Position")?.Attribute("Y")?.Value),
            Attributes = e.Attributes().ToDictionary(a => a.Name.LocalName, a => a.Value),
        };
        foreach (var c in e.Element("Children")?.Elements() ?? Enumerable.Empty<XElement>())
            if (!Containers.Contains(c.Name.LocalName)) n.Children.Add(Convert(c));
        foreach (var c in e.Element("Satellites")?.Elements() ?? Enumerable.Empty<XElement>())
            if (!Containers.Contains(c.Name.LocalName)) n.Satellites.Add(Convert(c));
        return n;
    }
}
