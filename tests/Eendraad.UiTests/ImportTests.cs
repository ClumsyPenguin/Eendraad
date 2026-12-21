using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Headless;
using Eendraad.Core.Import;
using Xunit;

namespace Eendraad.UiTests;

public class ImportTests
{
    static ImportFile Photo()
    {
        using var bmp = new SkiaSharp.SKBitmap(400, 300);
        using (var c = new SkiaSharp.SKCanvas(bmp)) c.Clear(SkiaSharp.SKColors.LightGray);
        using var img = SkiaSharp.SKImage.FromBitmap(bmp);
        return ImportFile.From("bord.png", img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray());
    }

    static BoardDescription Board() => BoardDescription.Parse("""
        { "differentials": [ { "rating_a": 40, "type": "Type A", "circuits": [
            { "name": "Keuken", "rating_a": 20, "curve": "C", "uncertain": ["rating_a"] }, { "name": "Spook", "rating_a": 16 } ] } ] }
        """);

    static (MainWindow Window, MainView View, Task Import) Start(BoardReaderFake reader)
    {
        var w = Ui.OpenApp();
        var view = w.Descendants<MainView>().First();
        view.BoardReader = reader.Read;
        var import = view.ImportAsync([Photo()]);
        Ui.Settle();
        w.Find<TextBox>("ImportKey").Text = "sk-test";
        Ui.Settle();
        return (w, view, import);
    }

    sealed class BoardReaderFake(Func<BoardDescription> answer)
    {
        public string? Key; public int Files;
        public Task<BoardDescription> Read(string key, IReadOnlyList<ImportFile> files, CancellationToken cancel)
        {
            Key = key; Files = files.Count;
            return Task.FromResult(answer());
        }
    }

    [AvaloniaFact]
    public async Task NothingIsSentBeforeTheUserAgreesAndTheResultIsCheckedBesideThePhoto()
    {
        var reader = new BoardReaderFake(Board);
        var (w, view, import) = Start(reader);
        Assert.Null(reader.Key);
        w.Click(w.Find<Button>("ImportRead"));
        Assert.Equal("sk-test", reader.Key);
        Assert.Equal(1, reader.Files);

        Assert.NotNull(w.Find<Image>("ImportPhoto").Source);                 // the photo stays beside the result
        Assert.StartsWith("2 still to check", w.Find<TextBlock>("ImportCount").Text);
        Assert.False(w.Find<Button>("ImpOk_0_sensitivity_ma").IsVisible);   // an empty value cannot be called correct
        w.Screenshot("import-review");

        w.TypeInto(w.Find<TextBox>("Imp_0_sensitivity_ma"), "300", leaveTo: w.Find<TextBox>("Imp_0_rating_a"));
        Assert.StartsWith("1 still to check", w.Find<TextBlock>("ImportCount").Text);
        w.Click(w.Find<Button>("ImpOk_1_rating_a"));
        Assert.Equal("Everything is checked.", w.Find<TextBlock>("ImportCount").Text);
        w.Click(w.Find<CheckBox>("ImpSkip_2"));                             // a circuit that is not on the photo
        w.Click(w.Find<Button>("ImportCreate"));
        await import;
        Ui.Settle();

        Assert.True(w.Editor!.Dirty);
        var arei = AreiBuilder.Build(DiagramReader.Read(w.Editor.Document));
        Assert.Equal("Keuken", Assert.Single(arei.Circuits).Name);
        Assert.Equal("300", arei.Boards[0].Differential!.Attributes["VerliesStroomsterkte"]);
        Assert.DoesNotContain(w.Editor.Document.Root.Descendants("Nota"), n => n.Attribute("Tekst")!.Value.StartsWith("Check:"));
    }

    [AvaloniaFact]
    public async Task AFailedReadingSaysWhyAndCancellingLeavesTheDocumentAlone()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        var view = w.Descendants<MainView>().First();
        view.BoardReader = (_, _, _) => throw new HttpRequestException("no", null, System.Net.HttpStatusCode.Unauthorized);
        var before = w.Editor;
        var import = view.ImportAsync([Photo()]);
        Ui.Settle();
        w.Find<TextBox>("ImportKey").Text = "wrong";
        Ui.Settle();
        w.Click(w.Find<Button>("ImportRead"));
        Assert.Contains("not accepted", w.Find<TextBlock>("ImportProblem").Text);
        w.Click(w.Find<Button>("ImportCancel"));
        await import;
        Assert.Same(before, w.Editor);
        Assert.False(w.Editor!.Dirty);
    }

    [AvaloniaFact]
    public void AnImportedSubboardIsDrawnWithTheCircuitThatFeedsIt()
    {
        var board = BoardDescription.Parse("""
            { "differentials": [ { "rating_a": 40, "sensitivity_ma": 300, "type": "Type A", "circuits": [ { "name": "Keuken", "rating_a": 20, "cable_type": "XVB" } ] } ] }
            """);
        var doc = BoardImporter.Build(board);
        var ed = new DraadEditor(doc);
        var kitchen = AreiBuilder.Build(DiagramReader.Read(doc)).Circuits.Single();
        var sub = ed.AddChild(kitchen.Cable!.Id, "Verdeelbord");
        ed.AddNodeToCircuit(ed.AddChild(sub, "AutomatischeSchakelaar", new Dictionary<string, string> { ["NaamKring"] = "Poort", ["NominaleStroomsterkte"] = "16" }), "Lichtpunt");
        var diff = ed.AddChild(sub, "AutomatischeSchakelaar", new Dictionary<string, string> { ["VerliesStroomsterkte"] = "30", ["NominaleStroomsterkte"] = "25" });
        ed.AddNodeToCircuit(ed.AddChild(ed.AddChild(diff, "Verdeelbord"), "AutomatischeSchakelaar", new Dictionary<string, string> { ["NaamKring"] = "Werkbank", ["NominaleStroomsterkte"] = "20" }), "Contactdoos");
        var path = Ui.WriteXml(doc.Root.ToString());
        var w = Ui.OpenApp(path);
        w.Screenshot("subboard");
        Assert.Equal(["", "A", "A"], AreiBuilder.Build(DiagramReader.Read(w.Editor!.Document)).Boards.Select(b => b.FedByLetter));
    }
}
