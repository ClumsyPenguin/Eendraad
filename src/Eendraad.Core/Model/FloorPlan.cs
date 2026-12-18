using System.Globalization;
using System.Xml.Linq;

namespace Eendraad.Core.Model;

public readonly record struct Pt(double X, double Y);

public enum PlanElementKind { Wall, Window, Door, Stairs, Figure, Area, GarageDoor, Other }

public sealed record PlanElement(PlanElementKind Kind, string Tag, Pt P1, Pt P2, double Thickness,
    string? DoorType, bool Mirrored, byte[]? Image, double Width, double Height, double AngleDeg, XElement? Source = null,
    int? Color = null, double Transparency = 0)
{
    // A background is a picture (an architect's plan, say) that lies under the drawing, is not printed, and can be locked.
    // These are attributes of our own on the figure; the rest of the file is unchanged.
    public bool IsBackground => Source?.Attribute("Achtergrond")?.Value == "Ja";

    /// <summary>A locked background cannot be selected or moved by accident (the default for a new one).</summary>
    public bool IsLocked => Source?.Attribute("Vergrendeld")?.Value != "Nee";

    /// <summary>0.05 (almost invisible) to 1 (solid); a new background is half transparent so the drawing on top stays readable.</summary>
    public double Opacity => double.TryParse(Source?.Attribute("Dekking")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var o)
        ? Math.Clamp(o / 100, 0.05, 1) : 0.5;
}

/// <summary>Which of a plan symbol's two labels: its circuit reference ("T1") or its text (a note, e.g. "Slpk 1").</summary>
public enum PlanLabelKind { Reference, Text }

/// <param name="RefOffset">Where the reference label was dragged to, relative to the node, in millimetres (null = automatic).</param>
/// <param name="TextOffset">The same for the text label.</param>
public sealed record PlanNode(string NodeId, Pt Position, double RotationRad, string Kind, XElement? Source = null, string? Text = null,
    Pt? RefOffset = null, Pt? TextOffset = null, IReadOnlyDictionary<string, string>? Attributes = null);

public sealed record PlanPage(string Id, List<PlanElement> Elements, List<PlanNode> Nodes, XElement? Source = null);

public sealed record FloorPlan(double Width, double Height, List<PlanPage> Pages);

public static class FloorPlanReader
{
    public const double DefaultWallThickness = 200;

    static double D(string? s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    static Pt P(XElement? e) => e == null ? default : new Pt(D(e.Attribute("X")?.Value), D(e.Attribute("Y")?.Value));

    static Pt? Offset(XElement n, string x, string y) =>
        n.Attribute(x) is { } ax && n.Attribute(y) is { } ay ? new Pt(D(ax.Value), D(ay.Value)) : null;

    public static FloorPlan Read(DraadDocument doc)
    {
        var kinds = doc.DiagramNodes().Where(e => e.Attribute("Id") != null)
            .GroupBy(e => e.Attribute("Id")!.Value).ToDictionary(g => g.Key, g => g.First().Name.LocalName);
        var attrs = doc.DiagramNodes().Where(e => e.Attribute("Id") != null)
            .GroupBy(e => e.Attribute("Id")!.Value).ToDictionary(g => g.Key, g => (IReadOnlyDictionary<string, string>)g.First().Attributes().ToDictionary(a => a.Name.LocalName, a => a.Value));
        var texts = doc.DiagramNodes().Where(e => e.Attribute("Id") != null && e.Attribute("Tekst") != null)
            .GroupBy(e => e.Attribute("Id")!.Value).ToDictionary(g => g.Key, g => g.First().Attribute("Tekst")!.Value.Replace("\\n", "\n"));
        var g = doc.Root.Element("Grondplan");
        var pages = new List<PlanPage>();
        foreach (var pg in g?.Descendants("GrondplanPage") ?? Enumerable.Empty<XElement>())
        {
            var elements = new List<PlanElement>();
            var walls = (pg.Element("Muren")?.Elements() ?? Enumerable.Empty<XElement>())
                .Concat(pg.Element("GrondplanElementen")?.Elements() ?? Enumerable.Empty<XElement>());
            foreach (var e in walls)
            {
                var kind = e.Name.LocalName switch
                {
                    "Muur" => PlanElementKind.Wall, "Raam" => PlanElementKind.Window, "Deur" => PlanElementKind.Door,
                    "Trap" => PlanElementKind.Stairs, "Figuur" => PlanElementKind.Figure,
                    "Vlak" => PlanElementKind.Area, "Garagepoort" => PlanElementKind.GarageDoor, _ => PlanElementKind.Other,
                };
                byte[]? img = null;
                if (e.Attribute("ImageAsBase64") is { } b)
                    try { img = Convert.FromBase64String(b.Value); } catch (FormatException) { }
                var c = P(e.Element("Center"));
                elements.Add(new PlanElement(kind, e.Name.LocalName,
                    e.Element("P1") != null ? P(e.Element("P1")) : c, P(e.Element("P2")),
                    e.Attribute("Breedte") is { } t ? D(t.Value) : DefaultWallThickness,
                    e.Attribute("Type")?.Value, e.Attribute("Gespiegeld")?.Value == "Ja", img,
                    D(e.Attribute("Breedte")?.Value), D(e.Attribute("Hoogte")?.Value), D(e.Attribute("Hoek")?.Value), e,
                    int.TryParse(e.Element("KleurAsInt")?.Value, out var argb) ? argb : null, D(e.Attribute("Transparantie")?.Value)));
            }
            var nodes = (pg.Element("GrondplanNodes")?.Elements("GrondplanNode") ?? Enumerable.Empty<XElement>())
                .Select(n =>
                {
                    var id = n.Element("NodeId")?.Value ?? "";
                    return new PlanNode(id, P(n.Element("Position")), D(n.Element("Rotation")?.Value),
                        kinds.TryGetValue(id, out var k) ? k : "Nota", n, texts.GetValueOrDefault(id),
                        Offset(n, "LabelRefX", "LabelRefY"), Offset(n, "LabelTextX", "LabelTextY"), attrs.GetValueOrDefault(id));
                }).ToList();
            pages.Add(new PlanPage(pg.Attribute("Id")?.Value ?? "", elements, nodes, pg));
        }
        return new FloorPlan(D(g?.Element("Breedte")?.Value), D(g?.Element("Hoogte")?.Value), pages);
    }
}
