using Eendraad.Core.Rendering.Page;
using Eendraad.Core.Rendering.Schema;

namespace Eendraad.Tests.Rendering;

public class LabelStaysOnPageTests
{
    [Fact]
    public void NoAutomaticLabelLeavesThePageFrame()
    {
        // first circuit right at the left edge, labelled sockets: the label used to be pushed outside the frame
        var xml = """
                  <Document><RootNodes><StartNode Id="s"><Children>
                  <AutomatischeSchakelaar Id="b" NaamKring="K" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                    <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                      <Contactdoos Id="a" Tekst="Living" Aantal="Twee"/><Contactdoos Id="b2" Tekst="Living"/>
                    </Children></Leiding></Children></AutomatischeSchakelaar>
                  <AutomatischeSchakelaar Id="c" NaamKring="L" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                    <Leiding Id="l2" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="1,5"><Children><Lichtpunt Id="x" Tekst="Hal"/></Children></Leiding>
                  </Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>
                  """;
        var arei = AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(xml)));
        var boxes = new List<LabelBox>();
        using var bmp = new SkiaSharp.SKBitmap(10, 10); using var canvas = new SkiaSharp.SKCanvas(bmp);
        SchemaRenderer.Draw(canvas, SkiaSharp.SKTypeface.Default, SkiaSharp.SKTypeface.Default, SchemaLayout.PlanSchemaPages(arei).Single(), boxes);
        Assert.NotEmpty(boxes);
        Assert.All(boxes.Where(b => !b.Manual), b =>
        {
            Assert.True(b.Rect.Left >= 14 && b.Rect.Right <= PageGeometry.W - 14 && b.Rect.Top >= 14, $"'{b.Text}' sticks out: {b.Rect}");
        });
    }
}