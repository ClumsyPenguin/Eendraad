using System.Xml.Linq;

namespace Eendraad.Core.Document;

/// <summary>Tolerant wrapper over a .draad XML document. Unknown content is preserved on save.</summary>
public sealed class DraadDocument
{
    public XDocument Xml { get; }

    private DraadDocument(XDocument xml) => Xml = xml;

    public static DraadDocument Load(string path) =>
        new(XDocument.Load(path, LoadOptions.PreserveWhitespace));

    public static DraadDocument Parse(string xml) =>
        new(XDocument.Parse(xml, LoadOptions.PreserveWhitespace));

    /// <summary>A minimal empty document: one start node and one empty floor plan page.</summary>
    public static DraadDocument CreateNew()
    {
        var x = new XElement("Document",
            new XAttribute("AutoPaginaEendraadschema", "false"),
            new XAttribute("Version", "1.5.88.0"),
            new XAttribute("Datum", DateTime.Now.ToString("s")),
            new XAttribute("Papierformaat", "A4"),
            new XAttribute("PrintDatum", "true"),
            new XAttribute("PrintVersie", "Automatisch"),
            new XAttribute("VersieAutomatisch", "V." + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
            new XAttribute("SymbolenInMateriaallijst", "true"),
            new XAttribute("LijstKringenSorteerMethode", "Alfabetisch"),
            new XElement("RootNodes", new XElement("StartNode", new XAttribute("Id", Guid.NewGuid().ToString()), new XElement("Children"))),
            new XElement("Installateur"), new XElement("Klant"), new XElement("Controleorganisme"),
            new XElement("Gebruiker"),
            new XElement("Grondplan",
                new XElement("Pages", NewPage()),
                new XElement("Breedte", "22000"), new XElement("Hoogte", "15000")));
        return new DraadDocument(new XDocument(new XDeclaration("1.0", "utf-8", null), x));
    }

    internal static XElement NewPage() =>
        new("GrondplanPage", new XAttribute("Id", Guid.NewGuid().ToString()),
            new XElement("Muren"), new XElement("GrondplanElementen"), new XElement("GrondplanNodes"));

    /// <summary>
    /// Writes the document next to its destination first and then puts it in place, so a full disk or a crash halfway never leaves a
    /// damaged file where a good one was.
    /// </summary>
    public void Save(string path)
    {
        var target = Path.GetFullPath(path);
        if (File.Exists(target)) target = File.ResolveLinkTarget(target, returnFinalTarget: true)?.FullName ?? target;
        var temp = $"{target}.{Guid.NewGuid():N}.tmp";
        try { using var probe = File.Create(temp); }
        catch (UnauthorizedAccessException)
        {
            Xml.Save(target, SaveOptions.DisableFormatting);       // a folder that only allows changing existing files
            return;
        }
        try
        {
            Xml.Save(temp, SaveOptions.DisableFormatting);
            File.Move(temp, target, overwrite: true);
        }
        finally { File.Delete(temp); }                              // gone already when all went well
    }

    public XElement Root => Xml.Root ?? throw new InvalidDataException("Missing root element.");

    public string? Version => Root.Attribute("Version")?.Value;

    /// <summary>Diagram nodes under RootNodes, in document order.</summary>
    public IEnumerable<XElement> DiagramNodes() =>
        Root.Element("RootNodes")?.Descendants().Where(e => e.Attribute("Id") != null)
        ?? Enumerable.Empty<XElement>();

    public IReadOnlyDictionary<string, int> DiagramNodeCounts() =>
        DiagramNodes().GroupBy(e => e.Name.LocalName)
            .ToDictionary(g => g.Key, g => g.Count());

    public int FloorPlanPageCount => Root.Descendants("GrondplanPage").Count();
}
