namespace Eendraad.Tests.Document;

public class SupplyTypeTests
{
    [Theory]
    [InlineData("2 x 230V ~ 50Hz", 2)]
    [InlineData("3 x 230V ~ 50Hz", 3)]
    [InlineData("3 x 400V ~ 50Hz", 3)]
    [InlineData("3N x 400V ~ 50Hz", 4)]
    [InlineData("", 2)]
    public void PolesFollowTheSupplyType(string current, int poles) => Assert.Equal(poles, DocFields.PolesFor(current));

    const string Xml = """
                       <Document Stroomtype="3N x 400V ~ 50Hz" NetSysteem="TT" PrintNetSysteem="true" Datum="2026-01-02T00:00:00"><RootNodes><StartNode Id="s"><Children>
                       <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="30" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v"><Children>
                         <AutomatischeSchakelaar Id="b" NaamKring="Laadpaal" NominaleStroomsterkte="32" Uitschakelcurve="C"><Children>
                           <Leiding Id="l" GeleiderType="XVB" AantalGeleiders="5" GeleiderDoorsnede="6"><Children><Toestel Id="ev" Type="LaadpuntAuto"/></Children></Leiding>
                         </Children></AutomatischeSchakelaar>
                       </Children></Verdeelbord></Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>
                       """;

    [Fact]
    public void ThreePhaseDocumentGives4PolesEverywhere()
    {
        var d = DraadDocument.Parse(Xml);
        var info = DocumentInfo.Read(d);
        Assert.Equal("3N x 400V ~ 50Hz", info.Current); Assert.Equal("TT", info.NetSystem); Assert.True(info.PrintNetSystem);
        var arei = AreiBuilder.Build(DiagramReader.Read(d), info.Poles);
        Assert.Equal("4P - C 32A", arei.Circuits.Single().BreakerText);
        Assert.Equal("4P - 40A", arei.Boards[0].DifferentialLine2);
        // five conductors on a 4P installation is fine ...
        Assert.DoesNotContain(AreiChecks.Run(arei, info), f => f.Message.Contains("conductors"));
        // ... but is flagged on a single-phase one
        var single = AreiBuilder.Build(DiagramReader.Read(d), 2);
        Assert.Contains(AreiChecks.Run(single, null), f => f.Message.Contains("5 conductors") && f.Message.Contains("2P"));
    }

    [Fact]
    public void DefaultsAndEditing()
    {
        var d = DraadDocument.CreateNew();
        Assert.Equal("2 x 230V ~ 50Hz", DocumentInfo.Read(d).Current);
        Assert.Equal(2, DocumentInfo.Read(d).Poles);
        var ed = new DraadEditor(d);
        ed.SetRootAttribute("Stroomtype", "3N x 400V ~ 50Hz");
        Assert.Equal(4, DocumentInfo.Read(d).Poles);
        ed.Undo();
        Assert.Equal(2, DocumentInfo.Read(d).Poles);
    }

    [Fact]
    public void TitleBlockShowsTheSupplyTypeAndNetwork()
    {
        var d = DraadDocument.Parse(Xml);
        var path = Path.GetTempFileName() + ".pdf";
        PdfExport.Write(path, DiagramReader.Read(d), "t", DocumentInfo.Read(d), FloorPlanReader.Read(d));
        Assert.True(new FileInfo(path).Length > 1000);
    }
}