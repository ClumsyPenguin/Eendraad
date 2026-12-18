using Eendraad.Core.Rendering.Schema;

namespace Eendraad.Tests.Document;

public class LabelOffsetEditingTests
{
    const string Xml = """
                       <Document><RootNodes><StartNode Id="s"><Children>
                       <AutomatischeSchakelaar Id="b" NaamKring="K" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                         <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                           <Contactdoos Id="own" Tekst="Zolder"/>
                           <Lichtpunt Id="withNote"><Satellites><Nota Id="note" Tekst="Keuken"/></Satellites></Lichtpunt>
                         </Children></Leiding></Children></AutomatischeSchakelaar>
                       </Children></StartNode></RootNodes></Document>
                       """;

    static AreiCircuit Circuit(DraadDocument d) => AreiBuilder.Build(DiagramReader.Read(d)).Circuits.Single();

    [Fact]
    public void NoteOffsetsGoIntoThePositionOfTheNote()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        ed.SetLabelOffset("withNote", "note", 4.5, -7.25);

        var pos = ed.Find("note")!.Element("Position")!;
        Assert.Equal("4.5", pos.Attribute("X")!.Value);
        Assert.Equal("-7.25", pos.Attribute("Y")!.Value);
        var item = Circuit(d).Points[1].Items[0];
        Assert.Equal(4.5, item.NoteX); Assert.Equal(-7.25, item.NoteY);

        ed.Undo();
        Assert.Null(ed.Find("note")!.Element("Position"));
        Assert.Null(Circuit(d).Points[1].Items[0].NoteX);
    }

    [Fact]
    public void OwnTextOffsetsAreKeptOnTheNodeAndUndoRestoresThem()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        ed.SetLabelOffset("own", "", 3, -5);
        Assert.Equal("3", ed.Find("own")!.Attribute("LabelX")!.Value);
        Assert.Equal(3, Circuit(d).Points[0].Items[0].NoteX);
        Assert.Equal(-5, Circuit(d).Points[0].Items[0].NoteY);

        ed.SetLabelOffset("own", "", 6, -2);             // moving it again replaces the value
        ed.Undo();
        Assert.Equal("3", ed.Find("own")!.Attribute("LabelX")!.Value);
        ed.Undo();
        Assert.Null(ed.Find("own")!.Attribute("LabelX"));
    }

    [Fact]
    public void ClearingReturnsToAutomaticPlacementAndIsUndoable()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        ed.SetLabelOffset("withNote", "note", 1, 1);
        ed.SetLabelOffset("own", "", 2, 2);
        ed.ClearLabelOffset("withNote", "note");
        ed.ClearLabelOffset("own", "");
        Assert.All(Circuit(d).Points.SelectMany(p => p.Items), i => Assert.Null(i.NoteX));
        ed.Undo(); ed.Undo();
        Assert.All(Circuit(d).Points.SelectMany(p => p.Items), i => Assert.NotNull(i.NoteX));
    }

    [Fact]
    public void OffsetFromARectangleRoundTripsThroughTheLayoutUnits()
    {
        var box = new LabelBox("n", "", "x", new SkiaSharp.SKRect(100, 40, 130, 49), true, AnchorX: 110, AnchorY: 60);
        var (nx, ny) = box.ToOffset(box.Rect);
        // centre of the rectangle = anchor + offset * unit
        Assert.Equal(box.Rect.MidX, 110 + nx * LabelPlacement.XUnit, 3);
        Assert.Equal(box.Rect.Bottom - 2, 60 + ny * LabelPlacement.YUnit + 2.3, 3);
    }
}