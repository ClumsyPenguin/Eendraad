namespace Eendraad.Tests.Checks;

public class UnsupportedPlanElementTests
{
    [Fact]
    public void UnknownPlanElementsProduceAWarningButStayInTheFile()
    {
        var d = DraadDocument.Parse("""
                                    <Document><RootNodes><StartNode Id="s"><Children/></StartNode></RootNodes>
                                    <Grondplan><Pages><GrondplanPage><Muren/><GrondplanElementen>
                                      <Muur><P1 X="0" Y="0"/><P2 X="1000" Y="0"/></Muur>
                                      <Draaitrap><P1 X="0" Y="0"/><P2 X="500" Y="500"/></Draaitrap>
                                      <Draaitrap><P1 X="0" Y="0"/><P2 X="500" Y="500"/></Draaitrap>
                                    </GrondplanElementen><GrondplanNodes/></GrondplanPage></Pages></Grondplan></Document>
                                    """);
        var f = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(d)), null, FloorPlanReader.Read(d));
        Assert.Contains(f, x => x.Severity == Severity.Warning && x.Where == "Floor plan page 1" && x.Message.Contains("2 element(s) of type 'Draaitrap'"));
        Assert.Equal(2, d.Root.Descendants("Draaitrap").Count());     // nothing is dropped from the document
    }

    [Fact]
    public void SupportedElementsDoNotWarn()
    {
        var d = DraadDocument.CreateNew();
        var f = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(d)), null, FloorPlanReader.Read(d));
        Assert.DoesNotContain(f, x => x.Where.StartsWith("Floor plan"));
    }
}