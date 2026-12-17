using System.Globalization;
using System.Xml.Linq;

namespace Eendraad.Core.Model;

public readonly record struct Pt(double X, double Y);

public enum PlanElementKind { Wall, Window, Door, Stairs, Figure, Area, GarageDoor, Other }

public sealed record PlanElement(PlanElementKind Kind, string Tag, Pt P1, Pt P2, double Thickness,
    string? DoorType, bool Mirrored, byte[]? Image, double Width, double Height, double AngleDeg, XElement? Source = null,
    int? Color = null, double Transparency = 0);

public sealed record PlanNode(string NodeId, Pt Position, double RotationRad, string Kind, XElement? Source = null, string? Text = null);

public sealed record PlanPage(string Id, List<PlanElement> Elements, List<PlanNode> Nodes, XElement? Source = null);

public sealed record FloorPlan(double Width, double Height, List<PlanPage> Pages);

public static class FloorPlanReader
{
    public const double DefaultWallThickness = 200;

    static double D(string? s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    static Pt P(XElement? e) => e == null ? default : new Pt(D(e.Attribute("X")?.Value), D(e.Attribute("Y")?.Value));

    public static FloorPlan Read(DraadDocument doc)
    {
        var kinds = doc.DiagramNodes().Where(e => e.Attribute("Id") != null)
            .GroupBy(e => e.Attribute("Id")!.Value).ToDictionary(g => g.Key, g => g.First().Name.LocalName);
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
                        kinds.TryGetValue(id, out var k) ? k : "Nota", n, texts.GetValueOrDefault(id));
                }).ToList();
            pages.Add(new PlanPage(pg.Attribute("Id")?.Value ?? "", elements, nodes, pg));
        }
        return new FloorPlan(D(g?.Element("Breedte")?.Value), D(g?.Element("Hoogte")?.Value), pages);
    }
}
