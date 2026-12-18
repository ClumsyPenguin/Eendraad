namespace Eendraad.Tests.Checks;

public class ChecksTests
{
    static AreiDocument Doc(string breakerA, string section, bool diff = true, string name = "Kring") => AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse($$"""
          <Document><RootNodes><StartNode Id="s"><Children>
          {{(diff ? """<AutomatischeSchakelaar Id="d" VerliesStroomsterkte="300" NominaleStroomsterkte="40"><Children>""" : "")}}
          <AutomatischeSchakelaar Id="b" NaamKring="{{name}}" NominaleStroomsterkte="{{breakerA}}" Uitschakelcurve="C"><Children>
            <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="{{section}}"><Children><Contactdoos Id="c"/></Children></Leiding>
          </Children></AutomatischeSchakelaar>
          {{(diff ? "</Children></AutomatischeSchakelaar>" : "")}}
          </Children></StartNode></RootNodes></Document>
          """)));

    [Fact]
    public void FlagsBreakerTooLargeForCable()
    {
        var f = AreiChecks.Run(Doc("20", "1,5"), null);
        Assert.Contains(f, x => x.Severity == Severity.Warning && x.Message.Contains("above the usual maximum of 16 A for 1,5 mm²"));
        Assert.DoesNotContain(AreiChecks.Run(Doc("20", "2,5"), null), x => x.Message.Contains("above the usual maximum"));
        Assert.DoesNotContain(AreiChecks.Run(Doc("16", "1,5"), null), x => x.Message.Contains("above the usual maximum"));
    }

    [Fact]
    public void FlagsMissingDifferentialAndSocketOn300mA()
    {
        Assert.Contains(AreiChecks.Run(Doc("16", "2,5", diff: false), null), x => x.Message.Contains("no differential"));
        Assert.Contains(AreiChecks.Run(Doc("16", "2,5"), null), x => x.Severity == Severity.Info && x.Message.Contains("300 mA"));
    }

    [Fact]
    public void FlagsMissingIdentification()
    {
        var info = new DocumentInfo("A4", true, "", "", false, "", "", "", "", "");
        var f = AreiChecks.Run(Doc("16", "2,5"), info);
        Assert.Contains(f, x => x.Message.Contains("Client name"));
        Assert.Contains(f, x => x.Message.Contains("Installer name"));
    }

    [Fact]
    public void FindingsSayWhereToGo()
    {
        var f = AreiChecks.Run(Doc("20", "1,5"), null);
        var tooBig = f.Single(x => x.Message.Contains("above the usual maximum"));
        Assert.False(string.IsNullOrEmpty(tooBig.NodeId));                      // a circuit finding names the breaker to select

        var info = AreiChecks.Run(Doc("16", "2,5"), DocumentInfo.Read(DraadDocument.CreateNew()));
        Assert.All(info.Where(x => x.Where == "Document"), x => Assert.Equal("Document", x.Tab));   // document findings name the tab
    }
}