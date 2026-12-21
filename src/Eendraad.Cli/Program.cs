using Eendraad.Core;
using Eendraad.Core.Rendering.Plan;
using Eendraad.Core.Rendering.Symbols;

switch (args)
{
    case ["svg", _, _]:
    {
        var d = DraadDocument.Load(args[1]);
        File.WriteAllText(args[2], SvgExport.Render(DiagramLayout.Layout(DiagramReader.Read(d))));
        return 0;
    }
    case ["plan", _, _, _]:
    {
        var d = DraadDocument.Load(args[1]);
        var plan = FloorPlanReader.Read(d);
        File.WriteAllText(args[3], FloorPlanSvg.Render(plan, int.Parse(args[2])));
        return 0;
    }
}

if (args.Length is 3 or 4 && args[0] is "xlsx" or "pdf")
{
    var d = DraadDocument.Load(args[1]);
    var roots = DiagramReader.Read(d);
    var info = DocumentInfo.Read(d);
    if (args[0] == "xlsx") Reports.WriteXlsx(args[2], roots, info.SortAlphabetically);
    else PdfExport.Write(args[2], roots, Path.GetFileNameWithoutExtension(args[1]), info, FloorPlanReader.Read(d), includePartsList: args.Contains("--parts"));
    return 0;
}
switch (args)
{
    case ["furniture", _]:
        File.WriteAllBytes(args[1], FurnitureLibrary.RenderSheetPng());
        Console.WriteLine($"{FurnitureLibrary.All.Count} items -> {args[1]}");
        return 0;
    case ["gallery", _]:
        File.WriteAllBytes(args[1], SymbolGallery.RenderPng());
        Console.WriteLine($"{SymbolGallery.Count} symbols -> {args[1]}");
        return 0;
    case ["symbols", _]:
    {
        var kinds = SymbolLibrary.Known;
        var sb = new System.Text.StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"" + ((kinds.Count / 8 + 1) * 90) + "\" font-size=\"9\" font-family=\"sans-serif\"><rect width=\"100%\" height=\"100%\" fill=\"white\"/>");
        for (var i = 0; i < kinds.Count; i++)
        {
            int cx = i % 8 * 110 + 20, cy = i / 8 * 90 + 10;
            sb.Append($"<g transform=\"translate({cx},{cy}) scale(2)\" fill=\"none\" stroke=\"#223\" stroke-width=\"1.3\">{string.Join("", SymbolLibrary.Get(kinds[i]).Select(d => $"<path d=\"{d}\"/>"))}</g><text x=\"{cx - 8}\" y=\"{cy + 64}\">{kinds[i]}</text>");
        }
        File.WriteAllText(args[1], sb + "</svg>");
        return 0;
    }
    case ["verify", _]:
    {
        // Load + save without edits, then compare the XML trees ignoring insignificant whitespace.
        var original = System.Xml.Linq.XDocument.Load(args[1]);
        var tmp = Path.GetTempFileName();
        DraadDocument.Load(args[1]).Save(tmp);
        var saved = System.Xml.Linq.XDocument.Load(tmp);
        File.Delete(tmp);
        var same = System.Xml.Linq.XNode.DeepEquals(original.Root, saved.Root);
        Console.WriteLine(same ? "OK: round-trip identical" : "DIFFERENT after round-trip");
        return same ? 0 : 2;
    }
    case ["checks", _]:
    {
        var d = DraadDocument.Load(args[1]);
        var findings = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(d), DocumentInfo.Read(d).Poles), DocumentInfo.Read(d), FloorPlanReader.Read(d));
        foreach (var f in findings) Console.WriteLine($"{f.Severity,-7} {f.Where}: {f.Message}");
        Console.WriteLine($"{findings.Count} finding(s)");
        return 0;
    }
    case ["icon", _]:
    {
        using var bmp = new SkiaSharp.SKBitmap(256, 256);
        using var c = new SkiaSharp.SKCanvas(bmp);
        c.Clear(SkiaSharp.SKColors.Transparent);
        using var bg = new SkiaSharp.SKPaint();
        bg.Color = SkiaSharp.SKColor.Parse("#1f3a68");
        bg.IsAntialias = true;
        c.DrawRoundRect(new SkiaSharp.SKRect(8, 8, 248, 248), 44, 44, bg);
        using var line = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White, IsAntialias = true, Style = SkiaSharp.SKPaintStyle.Stroke, StrokeWidth = 12, StrokeCap = SkiaSharp.SKStrokeCap.Round };
        using var fill = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White, IsAntialias = true };
        c.DrawLine(44, 176, 212, 176, line);                       // busbar
        foreach (var (x, top) in new[] { (84f, 70f), (128f, 52f), (172f, 88f) })
        {
            c.DrawLine(x, 176, x, top, line);                       // circuit
            c.DrawCircle(x, top, 12, fill);                         // point
        }
        using var img = SkiaSharp.SKImage.FromBitmap(bmp);
        File.WriteAllBytes(args[1], img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray());
        return 0;
    }
}

switch (args)
{
    case ["version" or "--version"]:
        Console.WriteLine("eendraad " + (typeof(DraadDocument).Assembly.GetName().Version?.ToString(3) ?? "?"));
        return 0;
    case ["pages", _]:
    {
        var d = DraadDocument.Load(args[1]);
        var pages = PdfExport.BuildPages(DiagramReader.Read(d), DocumentInfo.Read(d), FloorPlanReader.Read(d));
        for (var i = 0; i < pages.Count; i++) Console.WriteLine($"{i + 1,2}. {pages[i].Type}");
        return 0;
    }
}

if (args is ["import", ..] && args.Length >= 3)
{
    var rest = args.Skip(1).ToList();
    var model = Eendraad.Core.Import.AnthropicBoardReader.DefaultModel;
    var mi = rest.IndexOf("--model");
    if (mi >= 0 && mi + 1 < rest.Count) { model = rest[mi + 1]; rest.RemoveRange(mi, 2); }
    string? saveJson = null;
    var ji = rest.IndexOf("--save-json");
    if (ji >= 0 && ji + 1 < rest.Count) { saveJson = rest[ji + 1]; rest.RemoveRange(ji, 2); }
    var output = rest[^1];
    var inputs = rest.Take(rest.Count - 1).ToList();
    Eendraad.Core.Import.BoardDescription board;
    if (inputs is [var only] && only.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        board = Eendraad.Core.Import.BoardDescription.Parse(File.ReadAllText(only));     // offline: a description checked or written by hand
    else
    {
        var key = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        if (string.IsNullOrWhiteSpace(key)) { Console.Error.WriteLine("Set ANTHROPIC_API_KEY to read photos."); return 1; }
        string Media(string f) => Path.GetExtension(f).ToLowerInvariant() switch { ".png" => "image/png", ".webp" => "image/webp", ".gif" => "image/gif", ".pdf" => "application/pdf", _ => "image/jpeg" };
        var photos = inputs.Select(f => (File.ReadAllBytes(f), Media(f))).ToList();
        Console.WriteLine($"Sending {photos.Count} file(s) to {model} ...");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        board = await new Eendraad.Core.Import.AnthropicBoardReader(http, key, model).ReadAsync(photos);
    }
    if (saveJson != null) File.WriteAllText(saveJson, board.ToJson());
    Eendraad.Core.Import.BoardImporter.Build(board).Save(output);
    Console.WriteLine($"{board.Differentials.Count} differential(s), {Count(board.Differentials)} circuit(s) -> {output}. Check it in the editor before using it.");
    return 0;
}

static int Count(IEnumerable<Eendraad.Core.Import.DifferentialInfo> ds) => ds.Sum(d => d.Circuits.Sum(c => 1 + Count(c.Feeds)));

if (args is not ["info", _])
{
    Console.Error.WriteLine("usage: eendraad info <file.draad> | svg <file.draad> <out.svg> | plan <file.draad> <page#> <out.svg> | xlsx|pdf <file.draad> <out> [--parts] | pages <file.draad> | verify <file.draad> | checks <file.draad> | icon <out.png> | symbols <out.svg> | import <photo|pdf>... <out.draad> [--model id] [--save-json f] | import <board.json> <out.draad>");
    return 1;
}

var doc = DraadDocument.Load(args[1]);
Console.WriteLine($"Format version: {doc.Version ?? "?"}");
Console.WriteLine($"Floor plan pages: {doc.FloorPlanPageCount}");
Console.WriteLine("Diagram nodes:");
foreach (var (name, count) in doc.DiagramNodeCounts().OrderByDescending(p => p.Value))
{
    Console.WriteLine($"  {name,-24} {count}");
}
return 0;
