using Eendraad.Core.Rendering.Schema;

namespace Eendraad.Tests.Rendering;

public class LabelPlacementTests
{
    // Several sockets with labels in neighbouring circuits, which used to overlap each other and the circuit names.
    const string Xml = """
                       <Document><RootNodes><StartNode Id="s"><Children>
                       <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="30" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v"><Children>
                         <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten keuken en berging" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                           <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                             <Contactdoos Id="a1" Tekst="Keuken"/><Contactdoos Id="a2" Tekst="Keuken boven"/><Contactdoos Id="a3" Tekst="Quooker"/>
                           </Children></Leiding></Children></AutomatischeSchakelaar>
                         <AutomatischeSchakelaar Id="b2" NaamKring="Stopcontacten slaapkamers" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                           <Leiding Id="l2" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                             <Contactdoos Id="c1" Tekst="Badkamer boven"/><Contactdoos Id="c2" Tekst="Slpk 1"/><Contactdoos Id="c3" Tekst="Slpk 2"/>
                           </Children></Leiding></Children></AutomatischeSchakelaar>
                       </Children></Verdeelbord></Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>
                       """;

    [Fact]
    public void AutomaticLabelsDoNotOverlapEachOther()
    {
        var arei = AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(Xml)));
        var page = SchemaLayout.PlanSchemaPages(arei).Single();
        var boxes = new List<LabelBox>();
        using var bmp = new SkiaSharp.SKBitmap(10, 10); using var canvas = new SkiaSharp.SKCanvas(bmp);
        SchemaRenderer.Draw(canvas, SkiaSharp.SKTypeface.Default, SkiaSharp.SKTypeface.Default, page, boxes);

        Assert.Equal(6, boxes.Count);
        for (var i = 0; i < boxes.Count; i++)
        for (var j = i + 1; j < boxes.Count; j++)
        {
            var inter = SkiaSharp.SKRect.Intersect(boxes[i].Rect, boxes[j].Rect);
            Assert.True(inter.Width <= 0 || inter.Height <= 0, $"'{boxes[i].Text}' overlaps '{boxes[j].Text}'");
        }
    }

    [Fact]
    public void StoredOffsetsAreHonouredAndMarkedManual()
    {
        var xml = Xml.Replace("<Contactdoos Id=\"a1\" Tekst=\"Keuken\"/>", "<Contactdoos Id=\"a1\"><Satellites><Nota Id=\"na\" Tekst=\"Keuken\"><Position X=\"4\" Y=\"-6\"/></Nota></Satellites></Contactdoos>");
        var arei = AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(xml)));
        var boxes = new List<LabelBox>();
        using var bmp = new SkiaSharp.SKBitmap(10, 10); using var canvas = new SkiaSharp.SKCanvas(bmp);
        SchemaRenderer.Draw(canvas, SkiaSharp.SKTypeface.Default, SkiaSharp.SKTypeface.Default, SchemaLayout.PlanSchemaPages(arei).Single(), boxes);
        var manual = Assert.Single(boxes, b => b.Manual);
        Assert.Equal("a1", manual.NodeId);
    }
}