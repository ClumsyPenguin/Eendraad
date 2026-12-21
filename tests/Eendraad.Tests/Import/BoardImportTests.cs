using Eendraad.Core.Import;

namespace Eendraad.Tests.Import;

public class BoardImportTests
{
    const string Json = """
    { "differentials": [
        { "rating_a": 40, "sensitivity_ma": 300, "type": "type ac", "circuits": [
            { "name": "Keuken", "rating_a": 16, "curve": "c", "cable_type": "XVB", "cross_section_mm2": "2.5" },
            { "name": "Licht", "rating_a": 10, "uncertain": ["curve", "rating_a"] } ] },
        { "sensitivity_ma": 30, "circuits": [ { "name": "Oven", "rating_a": 20, "curve": "B" } ] } ],
      "remarks": "bottom row hidden" }
    """;

    [Fact]
    public void BuildsBoardWithDifferentialsAndCircuits()
    {
        var doc = BoardImporter.Build(BoardDescription.Parse(Json));
        var all = DiagramReader.Read(doc).Single();
        var flat = Flatten(all).ToList();
        var diffs = flat.Where(n => n.Attributes.ContainsKey("VerliesStroomsterkte")).ToList();
        Assert.Equal(2, diffs.Count);
        Assert.Equal("Type AC", diffs[0].Attributes["VerliesstroomschakelaarType"]);
        Assert.Equal("Type A", diffs[1].Attributes["VerliesstroomschakelaarType"]);   // missing type falls back to the usual one
        var kitchen = flat.Single(n => n.Attributes.GetValueOrDefault("NaamKring") == "Keuken");
        Assert.Equal("C", kitchen.Attributes["Uitschakelcurve"]);
        var cable = kitchen.Children.Single(c => c.Kind == "Leiding");
        Assert.Equal("2,5", cable.Attributes["GeleiderDoorsnede"]);
        var light = flat.Single(n => n.Attributes.GetValueOrDefault("NaamKring") == "Licht");
        Assert.DoesNotContain("Uitschakelcurve", light.Attributes.Keys);
        Assert.Contains(light.Satellites, s => s.Kind == "Nota" && s.Attributes["Tekst"] == "Check: curve, rating_a");
        Assert.Contains(flat, n => n.Kind == "Nota" && n.Attributes["Tekst"].StartsWith("Import: bottom row"));
    }

    [Fact]
    public void ImportedDocumentRendersAndSurvivesRoundTrip()
    {
        var doc = BoardImporter.Build(BoardDescription.Parse(Json));
        var path = Path.GetTempFileName() + ".draad";
        doc.Save(path);
        var again = DraadDocument.Load(path);
        Assert.Contains("<svg", SvgExport.Render(DiagramLayout.Layout(DiagramReader.Read(again))));
    }

    [Fact]
    public void ResponseParserFindsToolInput()
    {
        const string response = """{ "content": [ { "type": "text", "text": "ok" }, { "type": "tool_use", "name": "report_board", "input": { "differentials": [ { "circuits": [ { "name": "A" } ] } ] } } ] }""";
        Assert.Equal("A", AnthropicBoardReader.ParseResponse(response).Differentials.Single().Circuits.Single().Name);
        Assert.Throws<InvalidDataException>(() => AnthropicBoardReader.ParseResponse("""{ "content": [ { "type": "text", "text": "no" } ] }"""));
    }

    [Fact]
    public void APdfIsSentAsADocumentAndACutOffAnswerIsRefused()
    {
        var body = new AnthropicBoardReader(new HttpClient(), "k").BuildRequest(new[] { (new byte[] { 1 }, "application/pdf") });
        Assert.Equal("document", body["messages"]![0]!["content"]![0]!["type"]!.GetValue<string>());
        // half a board must not pass for a whole one
        Assert.Throws<InvalidDataException>(() => AnthropicBoardReader.ParseResponse("""{ "stop_reason": "max_tokens", "content": [ { "type": "tool_use", "input": { "differentials": [] } } ] }"""));
    }

    [Fact]
    public async Task SendsPhotosAndKeyAndForcesTheTool()
    {
        var handler = new Capture();
        var reader = new AnthropicBoardReader(new HttpClient(handler), "sk-test");
        var board = await reader.ReadAsync(new[] { (new byte[] { 1, 2, 3 }, "image/jpeg") });
        Assert.Single(board.Differentials);
        Assert.Equal("sk-test", handler.Key);
        var body = System.Text.Json.Nodes.JsonNode.Parse(handler.Body!)!;
        Assert.Equal("report_board", body["tool_choice"]!["name"]!.GetValue<string>());
        Assert.Equal("image", body["messages"]![0]!["content"]![0]!["type"]!.GetValue<string>());
        Assert.Equal(Convert.ToBase64String(new byte[] { 1, 2, 3 }), body["messages"]![0]!["content"]![0]!["source"]!["data"]!.GetValue<string>());
    }

    [Fact]
    public void SubboardHangsOnTheCableOfItsFeedingBreaker()
    {
        const string json = """
        { "differentials": [ { "sensitivity_ma": 30, "rating_a": 40, "circuits": [
            { "name": "A", "rating_a": 16, "cable_type": "VOB", "cross_section_mm2": "2.5" },
            { "name": "H", "rating_a": 25, "cable_type": "VOB", "cross_section_mm2": "6", "feeds": [
                { "sensitivity_ma": 30, "rating_a": 63, "circuits": [
                    { "name": "K", "rating_a": 20 },
                    { "name": "L", "rating_a": 16, "feeds": [ { "sensitivity_ma": 300, "circuits": [ { "name": "Z", "rating_a": 10 } ] } ] } ] } ] } ] } ] }
        """;
        var doc = BoardImporter.Build(BoardDescription.Parse(json));
        var flat = Flatten(DiagramReader.Read(doc).Single()).ToList();
        var feeder = flat.Single(n => n.Attributes.GetValueOrDefault("NominaleStroomsterkte") == "25");
        Assert.DoesNotContain("NaamKring", feeder.Attributes.Keys);                    // not a circuit of its own
        var cable = feeder.Children.Single(c => c.Kind == "Leiding");
        var sub = cable.Children.Single();
        Assert.Equal("63", sub.Attributes["NominaleStroomsterkte"]);
        Assert.Contains(Flatten(sub), n => n.Attributes.GetValueOrDefault("NaamKring") == "K");
        Assert.Contains(Flatten(sub), n => n.Attributes.GetValueOrDefault("NaamKring") == "Z");   // nesting goes as deep as the board does
        // the model sees the subboard as a board of its own, fed by the 25 A cable
        var arei = AreiBuilder.Build(DiagramReader.Read(doc));
        Assert.Equal(3, arei.Boards.Count);
        Assert.Contains(arei.Boards, b => b.Feeder.Contains("VOB") && b.Differential.Attributes["NominaleStroomsterkte"] == "63");
    }

    [Fact]
    public void UnreadSensitivityIsLeftOutAndFlaggedNeverGuessed()
    {
        const string json = """{ "differentials": [ { "rating_a": 40, "type": "Type A", "circuits": [ { "name": "Keuken" } ] }, { "rating_a": 40, "sensitivity_ma": 300, "type": "Type A", "circuits": [ { "name": "Oven" } ] } ] }""";
        var arei = AreiBuilder.Build(DiagramReader.Read(BoardImporter.Build(BoardDescription.Parse(json))));
        var unread = arei.Boards.Single(b => b.Circuits.Any(c => c.Name == "Keuken")).Differential!;
        Assert.DoesNotContain("VerliesStroomsterkte", unread.Attributes.Keys);
        Assert.Contains(unread.Satellites, s => s.Attributes["Tekst"] == "Check: sensitivity_ma");
        var read = arei.Boards.Single(b => b.Circuits.Any(c => c.Name == "Oven")).Differential!;
        Assert.Equal("300", read.Attributes["VerliesStroomsterkte"]);
        Assert.DoesNotContain(read.Satellites, s => s.Kind == "Nota");
        Assert.Equal(unread.Id, AreiChecks.Run(arei, null).Single(f => f.Message.Contains("sensitivity")).NodeId);   // only the unread one
    }

    [Fact]
    public void CircuitAfterASubboardFeederStaysOnItsOwnDifferential()
    {
        const string json = """
        { "differentials": [ { "sensitivity_ma": 300, "circuits": [
            { "name": "Bord", "feeds": [ { "sensitivity_ma": 30, "circuits": [ { "name": "Tuinhuis" } ] } ] },
            { "name": "Keuken" } ] } ] }
        """;
        var arei = AreiBuilder.Build(DiagramReader.Read(BoardImporter.Build(BoardDescription.Parse(json))));
        var kitchen = arei.Boards.Single(b => b.Circuits.Any(c => c.Name == "Keuken"));
        Assert.Equal("300", kitchen.Differential!.Attributes["VerliesStroomsterkte"]);
        Assert.Single(kitchen.Circuits);
    }

    [Fact]
    public void PointsBecomeSymbolsOnTheCable()
    {
        const string json = """
        { "differentials": [ { "circuits": [ { "name": "B", "rating_a": 20, "cable_type": "VOB", "points": [
            { "items": [ { "kind": "Contactdoos", "count": 2, "flags": ["HalfWaterdicht", "Nonsense"] } ] },
            { "items": [ { "kind": "Schakelaar", "type": "Wissel" }, { "kind": "Lichtpunt", "type": "Spot", "count": 3 } ] },
            { "items": [ { "kind": "Toestel", "type": "Kookfornuis" } ] },
            { "items": [ { "kind": "Nota", "label": "aansluitpunt" } ] },
            { "items": [ { "kind": "Omvormer" }, { "kind": "Zonnepaneel", "count": 3 } ] },
            { "items": [ { "kind": "Ruimtevaart" , "label": "x" } ] } ] } ] } ] }
        """;
        var flat = Flatten(DiagramReader.Read(BoardImporter.Build(BoardDescription.Parse(json))).Single()).ToList();
        var cable = flat.Single(n => n.Kind == "Leiding");
        Assert.Equal(6, cable.Children.Count);                                          // one child per point
        var socket = cable.Children[0];
        Assert.Equal("Twee", socket.Attributes["Aantal"]);
        Assert.Equal("Ja", socket.Attributes["HalfWaterdicht"]);
        Assert.DoesNotContain("Nonsense", socket.Attributes.Keys);                     // unknown marks are dropped, not written
        var light = cable.Children[1].Children.Single();                               // the light hangs on its switch
        Assert.Equal("Lichtpunt", light.Kind);
        Assert.Equal("Spot", light.Attributes["Type"]);
        Assert.Equal("3", light.Attributes["Aantal"]);
        Assert.Equal("Kookfornuis", cable.Children[2].Attributes["Type"]);
        Assert.Equal(3, Flatten(cable.Children[4]).Count(n => n.Kind == "Zonnepaneel"));   // one panel per panel drawn, in a row
        Assert.Equal("Nota", cable.Children[5].Kind);                                  // a kind the format lacks stays visible as a note
        Assert.Contains("Ruimtevaart", cable.Children[5].Attributes["Tekst"]);
        Assert.Equal("B", flat.Single(n => n.Kind == "AutomatischeSchakelaar" && n.Attributes.ContainsKey("NaamKring")).Attributes["VasteLetter"]);
    }

    static IEnumerable<DiagramNode> Flatten(DiagramNode n) =>
        new[] { n }.Concat(n.Children.Concat(n.Satellites).SelectMany(Flatten));

    sealed class Capture : HttpMessageHandler
    {
        public string? Key, Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Key = r.Headers.GetValues("x-api-key").Single();
            Body = await r.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("""{ "content": [ { "type": "tool_use", "input": { "differentials": [ { "circuits": [ { "name": "A" } ] } ] } } ] }"""),
            };
        }
    }
}
