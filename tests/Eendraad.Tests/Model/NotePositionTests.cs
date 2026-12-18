namespace Eendraad.Tests.Model;

public class NotePositionTests
{
    [Fact]
    public void NoteOffsetsAndOwnTextLabelsAreRead()
    {
        var d = DraadDocument.Parse("""
                                    <Document><RootNodes><StartNode Id="s"><Children>
                                    <AutomatischeSchakelaar Id="b" NaamKring="K" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                                      <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                                        <Contactdoos Id="c1" Tekst="Zolder"/>
                                        <Lichtpunt Id="p"><Satellites><Nota Id="n" Tekst="Keuken"><Position X="4.5" Y="-7.5"/></Nota></Satellites></Lichtpunt>
                                      </Children></Leiding></Children></AutomatischeSchakelaar>
                                    </Children></StartNode></RootNodes></Document>
                                    """);
        var c = AreiBuilder.Build(DiagramReader.Read(d)).Circuits.Single();
        Assert.Equal("Zolder", c.Points[0].Label);                 // the socket's own text
        Assert.Null(c.Points[0].Items[0].NoteX);                   // no stored offset
        var light = c.Points[1].Items[0];
        Assert.Equal("Keuken", light.Label);
        Assert.Equal(4.5, light.NoteX);
        Assert.Equal(-7.5, light.NoteY);
    }
}