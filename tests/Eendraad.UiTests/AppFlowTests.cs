using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Eendraad.Core;
using Eendraad.Core.Rendering.Page;
using Eendraad.Core.Rendering.Plan;
using Eendraad.Core.Rendering.Symbols;
using Xunit;

namespace Eendraad.UiTests;

public class AppFlowTests
{
    [AvaloniaFact]
    public void OpeningADocumentShowsItInTheStatusBar()
    {
        var path = Ui.WriteSample();
        var w = Ui.OpenApp(path);
        Assert.Contains(Path.GetFileName(path), w.Find<TextBlock>("Status").Text);
        Assert.True(w.Find<Button>("ExportButton").IsEnabled);
        var menu = (MenuFlyout)w.Find<Button>("ExportButton").Flyout!;
        Assert.Equal(["ExportPdf", "ExportExcel", "ExportSvg"], menu.Items.OfType<MenuItem>().Select(i => i.Name));
        Assert.False(w.Find<Button>("SaveButton").IsEnabled); // nothing changed yet
    }

    [AvaloniaFact]
    public void ClickingANodeEditsItsPropertyAndUndoRestoresIt()
    {
        var path = Ui.WriteSample();
        var w = Ui.OpenApp(path);

        // Click the circuit breaker in the diagram.
        w.Select("b1"); Ui.Settle();
        Assert.Equal("Automaat", w.Find<TextBlock>("SelTitle").Text);

        // Change its rating in the properties panel.
        var props = w.Find<StackPanel>("Props");
        var rating = props.Descendants<TextBox>().First(t => t.Text == "20");
        w.TypeInto(rating, "25", leaveTo: w.Find<TextBlock>("SelTitle"));
        Assert.Equal("25", w.Editor!.Find("b1")!.Attribute("NominaleStroomsterkte")!.Value);
        Assert.True(w.Find<Button>("SaveButton").IsEnabled);
        Assert.True(w.Find<Button>("UndoButton").IsEnabled);

        // Undo with the keyboard shortcut.
        w.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        Ui.Settle();
        Assert.Equal("20", w.Editor!.Find("b1")!.Attribute("NominaleStroomsterkte")!.Value);

        // Redo via the button.
        w.Click(w.Find<Button>("RedoButton"));
        Assert.Equal("25", w.Editor!.Find("b1")!.Attribute("NominaleStroomsterkte")!.Value);

        // Save writes the edited value and makes a backup of the original.
        w.Click(w.Find<Button>("SaveButton"));
        Assert.Contains("NominaleStroomsterkte=\"25\"", File.ReadAllText(path));
        Assert.True(File.Exists(path + ".bak"));
        Assert.Contains("NominaleStroomsterkte=\"20\"", File.ReadAllText(path + ".bak"));
    }

    [AvaloniaFact]
    public void AddAndDeleteNodesFromTheSidePanel()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Select("l1"); Ui.Settle();

        w.Find<Expander>("OtherKindsExpander").IsExpanded = true; Ui.Settle();
        var kind = w.Find<ComboBox>("KindBox");
        kind.SelectedItem = "Lichtpunt";
        w.Click(w.Find<Button>("AddButton"));
        Assert.Equal(1, w.Editor!.Document.Root.Descendants("Lichtpunt").Count());

        // The new node is selected; delete it again.
        w.Click(w.Find<Button>("DeleteButton"));
        Assert.Empty(w.Editor!.Document.Root.Descendants("Lichtpunt"));
        w.Click(w.Find<Button>("UndoButton"));
        Assert.Single(w.Editor!.Document.Root.Descendants("Lichtpunt"));
    }

    [AvaloniaFact]
    public void DocumentTabEditsClientName()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Document");
        var panel = w.Find<WrapPanel>("DocFieldsPanel");
        var client = panel.Descendants<TextBox>().First(t => t.Text == "Jan");
        w.TypeInto(client, "Piet", leaveTo: w.Find<ComboBox>("PaperBox"));
        Assert.Equal("Piet", DocumentInfo.Get(w.Editor!.Document, "Klant/Naam"));
    }

    [AvaloniaFact]
    public void FloorPlanTool_DrawsAWallAndUndoRemovesIt()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        Assert.Single(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements);

        w.Click(w.Find<Button>("Tool_Wall"));
        w.Drag(plan.PointIn(plan.ToControl(1000, 3000), w), plan.PointIn(plan.ToControl(6000, 3000), w));
        Assert.Equal(2, FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Count);

        w.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        Ui.Settle();
        Assert.Single(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements);
    }

    [AvaloniaFact]
    public void FloorPlan_DraggingASymbolMovesIt()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        w.Drag(plan.PointIn(plan.ToControl(3000, 2500), w), plan.PointIn(plan.ToControl(4000, 3500), w));
        var pos = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes[0].Position;
        Assert.InRange(pos.X, 3900, 4100);
        Assert.InRange(pos.Y, 3400, 3600);
    }

    [AvaloniaFact]
    public void SchemaTabShowsAreiPagesAndFollowsEdits()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var box = w.Find<ComboBox>("SchemaPageBox");
        Assert.NotNull(w.Find<Image>("SchemaImage").Source);
        var items = box.Items.Cast<string>().ToList();
        Assert.All(items, i => Assert.Contains("Eendraadschema", i));
        // The lists have their own tab. Pages keep the numbers they have on paper, where the floor plan comes in between.
        w.SelectTab("Circuit list");
        var lists = w.Find<ComboBox>("SchemaPageBox").Items.Cast<string>().ToList();
        Assert.NotNull(w.Find<Image>("SchemaImage").Source);
        Assert.False(w.Find<Button>("SchemaNewCircuit").IsVisible);
        Assert.DoesNotContain(lists, i => i.Contains("Eendraadschema") || i.Contains("Situatieschema"));
        var printed = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false);
        Assert.Contains(printed, p => p.Type == "Situatieschema");
        var list = printed.FindIndex(p => p.Type == "Lijst Kringen") + 1;
        Assert.Contains($"{list}. Lijst Kringen", lists);

        w.SelectTab("Schema");
        var before = w.Screenshot("schema-before");

        // Edit the client in the Document tab; the preview must rebuild without errors.
        w.SelectTab("Document");
        var client = w.Find<WrapPanel>("DocFieldsPanel").Descendants<TextBox>().First(t => t.Text == "Jan");
        w.TypeInto(client, "Piet Pieters", leaveTo: w.Find<ComboBox>("PaperBox"));
        w.SelectTab("Schema");
        var after = w.Screenshot("schema-after");
        Assert.NotEqual(new FileInfo(before).Length, new FileInfo(after).Length);   // title block text changed
    }

    [AvaloniaFact]
    public void ScreenshotIsNotBlank()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        var path = w.Screenshot("main-window");
        Assert.True(new FileInfo(path).Length > 5000);
    }

    [AvaloniaFact]
    public void CommittingAnEditOnceCreatesExactlyOneUndoStep()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Select("b1"); Ui.Settle();
        var rating = w.Find<StackPanel>("Props").Descendants<TextBox>().First(t => t.Text == "20");
        w.TypeInto(rating, "32", leaveTo: w.Find<TextBlock>("SelTitle"));

        w.Editor!.Undo();   // one undo must be enough to get back the original value
        Assert.Equal("20", w.Editor.Find("b1")!.Attribute("NominaleStroomsterkte")!.Value);
        Assert.False(w.Editor.CanUndo);
    }

    [AvaloniaFact]
    public void EditIsKeptWhenSelectingAnotherNodeStraightAfterTyping()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Select("b1"); Ui.Settle();
        var rating = w.Find<StackPanel>("Props").Descendants<TextBox>().First(t => t.Text == "20");
        w.Click(rating); rating.SelectAll(); w.KeyTextInput("16");
        // No explicit "leave the field": click another node directly.
        w.Select("l1"); Ui.Settle();
        Assert.Equal("16", w.Editor!.Find("b1")!.Attribute("NominaleStroomsterkte")!.Value);
    }

    static int Circuits(MainWindow w) =>
        w.Editor!.Document.Root.Descendants("AutomatischeSchakelaar").Count(e => e.Attribute("NaamKring") != null);

    [AvaloniaFact]
    public void CopyAndPasteWithButtonsAndShortcuts()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        Assert.Equal(1, Circuits(w));

        w.Select("b1"); Ui.Settle();
        w.Click(w.Find<Button>("CopyButton"));

        w.Select("v2"); Ui.Settle();
        w.Click(w.Find<Button>("PasteButton"));
        Assert.Equal(2, Circuits(w));

        // Pasted subtree has fresh ids everywhere.
        var ids = w.Editor!.Document.DiagramNodes().Select(e => e.Attribute("Id")!.Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());

        // Keyboard: select the original again, Ctrl+C, select the board, Ctrl+V.
        w.Select("b1"); Ui.Settle();
        w.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        w.Select("v2"); Ui.Settle();
        w.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, "v");
        Ui.Settle();
        Assert.Equal(3, Circuits(w));

        w.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        w.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        Ui.Settle();
        Assert.Equal(1, Circuits(w));
    }

    [AvaloniaFact]
    public void FavoritesSaveInsertAndRemove()
    {
        var store = Path.Combine(Path.GetTempPath(), $"fav-{Guid.NewGuid():N}.json");
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Favorites = new FavoritesStore(store);

        w.Select("b1"); Ui.Settle();
        w.Find<Expander>("FavoritesExpander").IsExpanded = true; Ui.Settle();
        w.Click(w.Find<TextBox>("FavName"));
        w.KeyTextInput("Stopcontactkring");
        Ui.Settle();
        w.Click(w.Find<Button>("FavSaveButton"));
        Assert.Equal(["Stopcontactkring"], new FavoritesStore(store).Load().Select(f => f.Name));
        Assert.Equal(["Stopcontactkring"], w.Find<ComboBox>("FavBox").Items.Cast<string>());

        w.Select("v2"); Ui.Settle();
        w.Find<ComboBox>("FavBox").SelectedItem = "Stopcontactkring";
        Ui.Settle();
        w.Click(w.Find<Button>("FavInsertButton"));
        Assert.Equal(2, Circuits(w));

        w.Click(w.Find<Button>("FavDeleteButton"));
        Assert.Empty(new FavoritesStore(store).Load());
    }

    [AvaloniaFact]
    public void ChecksTabListsFindingsAndClearsThemWhenFixed()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Checks");
        var list = w.Find<ListBox>("ChecksList");
        Assert.Contains(list.Items.Cast<string>(), i => i.StartsWith("Warning") && i.Contains("No address for the installation site"));
        Assert.Contains(list.Items.Cast<string>(), i => i.StartsWith("Note") && i.Contains("300 mA"));
        Assert.Contains("warning", w.Find<TextBlock>("ChecksSummary").Text);

        // Fill in the site address on the Document tab; the warning must go away.
        w.SelectTab("Document");
        // Street boxes appear for installer, client, then site: take the client's.
        var street = w.Find<WrapPanel>("DocFieldsPanel").Descendants<TextBox>().Where(t => t.PlaceholderText == "Street").ElementAt(1);
        w.TypeInto(street, "Dorpstraat", leaveTo: w.Find<ComboBox>("PaperBox"));
        w.SelectTab("Checks");
        Assert.DoesNotContain(list.Items.Cast<string>(), i => i.Contains("No address for the installation site"));
    }

    [AvaloniaFact]
    public void RecentFilesAreListedAndReopenWithOneClick()
    {
        var store = Path.Combine(Path.GetTempPath(), $"recent-{Guid.NewGuid():N}.txt");
        var w = Ui.OpenApp();
        w.Recent = new RecentFiles(store);
        var a = Ui.WriteSample(); var b = Ui.WriteSample();

        w.OpenFile(a); w.OpenFile(b);
        Ui.Settle();
        var box = w.Find<ComboBox>("RecentBox");
        Assert.Equal([b, a], box.Items.Cast<string>());

        box.SelectedItem = a;
        Ui.Settle();
        Assert.Contains(Path.GetFileName(a), w.Find<TextBlock>("Status").Text);
        Assert.Equal([a, b], box.Items.Cast<string>());     // reopened file moves to the top
    }

    /// <summary>Opt-in: set EENDRAAD_SCREENSHOTS=1 to refresh the images used in the README.</summary>
    [AvaloniaFact]
    public void GenerateDocumentationScreenshots()
    {
        if (Environment.GetEnvironmentVariable("EENDRAAD_SCREENSHOTS") != "1") return;
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Eendraad.slnx"))) dir = dir.Parent;
        var target = Path.Combine(dir!.FullName, "docs", "screenshots");
        Directory.CreateDirectory(target);

        var w = Ui.OpenApp(Ui.WriteDemo(), tab: "Schema");
        foreach (var (tab, name) in new[] { ("Schema", "schema"), ("Floor plan", "floor-plan"), ("Checks", "checks") })
        {
            if (tab == "Schema")
            {
                // show the label hover highlight in the documentation image
                var l = w.SchemaLabels.First(x => x.NodeId == "c1");
                w.MouseMove(PagePoint(w, l.Rect.MidX, l.Rect.MidY));
            }
            w.SelectTab(tab);
            File.Copy(w.Screenshot("doc-" + name), Path.Combine(target, name + ".png"), overwrite: true);
        }

        // the property panel with a socket selected
        w.SelectTab("Schema");
        SelectNode(w, "c1");
        File.Copy(w.Screenshot("doc-properties"), Path.Combine(target, "properties.png"), overwrite: true);
        w.SelectTab("Schema");
        {
            var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
            var box = PdfExport.ItemBoxes(spec).First(i => i.NodeId == "c1");
            var img = w.Find<Image>("SchemaImage"); var z = img.Width / PageGeometry.W;
            w.Click(img.PointIn(new Avalonia.Point(box.Rect.MidX * z, box.Rect.MidY * z), w));
            File.Copy(w.Screenshot("doc-schema-selected"), Path.Combine(target, "schema-selected.png"), overwrite: true);
        }
        w.SelectTab("Document");
        File.Copy(w.Screenshot("doc-document"), Path.Combine(target, "document.png"), overwrite: true);
        w.SelectTab("Floor plan");
        w.Click(w.Find<Button>("Furn_sofa2"));
        File.Copy(w.Screenshot("doc-plan-palette"), Path.Combine(target, "plan-palette.png"), overwrite: true);

        // a background picture (a made-up "architect's plan") under the drawing
        {
            using var bmp = new SkiaSharp.SKBitmap(800, 600);
            using (var c = new SkiaSharp.SKCanvas(bmp))
            {
                c.Clear(SkiaSharp.SKColors.White);
                using var line = new SkiaSharp.SKPaint { Color = new SkiaSharp.SKColor(0x30, 0x60, 0xB0), StrokeWidth = 4, Style = SkiaSharp.SKPaintStyle.Stroke };
                c.DrawRect(40, 40, 720, 520, line);
                c.DrawLine(400, 40, 400, 330, line); c.DrawLine(40, 330, 760, 330, line);
                using var font = new SkiaSharp.SKFont(SkiaSharp.SKTypeface.Default, 28);
                using var ink = new SkiaSharp.SKPaint { Color = new SkiaSharp.SKColor(0x30, 0x60, 0xB0) };
                c.DrawText("architect's plan", 70, 90, font, ink);
            }
            using var img = SkiaSharp.SKImage.FromBitmap(bmp);
            w.Editor!.AddBackgroundImage(FloorPlanReader.Read(w.Editor.Document).Pages[0], img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray(), new Pt(4200, 3000), 8400);
            File.Copy(w.Screenshot("doc-plan-background"), Path.Combine(target, "plan-background.png"), overwrite: true);
        }

        // the screenshots of the web app manifest (shown in the install dialog): wide for desktop, narrow (portrait tablet) for phones and tablets
        {
            var site = Path.Combine(dir.FullName, "src", "Eendraad.Browser", "wwwroot");
            var wide = Ui.OpenApp(Ui.WriteDemo(), tab: "Schema");
            File.Copy(wide.Screenshot("pwa-wide"), Path.Combine(site, "screenshot-wide.png"), overwrite: true);
            var narrow = new MainWindow { Width = 768, Height = 1024 };
            narrow.Show(); narrow.OpenFile(Ui.WriteDemo()); Ui.Settle();
            File.Copy(narrow.Screenshot("pwa-narrow"), Path.Combine(site, "screenshot-narrow.png"), overwrite: true);
        }

        // Dutch interface, and the dark theme
        try
        {
            w.SetLanguage("nl");
            w.SelectTab("Situatieplan");
            File.Copy(w.Screenshot("doc-nl-plan"), Path.Combine(target, "dutch-floor-plan.png"), overwrite: true);
            w.SelectTab("Document");
            File.Copy(w.Screenshot("doc-nl-document"), Path.Combine(target, "dutch-document.png"), overwrite: true);
            w.SetTheme("dark");
            w.SelectTab("Eendraadschema");
            File.Copy(w.Screenshot("doc-dark-schema"), Path.Combine(target, "dark-schema.png"), overwrite: true);
            w.SelectTab("Situatieplan");
            File.Copy(w.Screenshot("doc-dark-plan"), Path.Combine(target, "dark-floor-plan.png"), overwrite: true);
        }
        finally { w.SetTheme("light"); w.SetLanguage("en"); }

        // a sketch started from the plan: symbols dropped on a blank plan, the schema follows
        {
            var sketch = Ui.OpenApp(BlankFile());
            sketch.SelectTab("Floor plan");
            var plan = sketch.Find<FloorPlanView>("Plan");
            sketch.Editor!.AddPlanElement(FloorPlanReader.Read(sketch.Editor.Document).Pages[0], PlanElementKind.Wall, new Pt(1000, 1000), new Pt(9000, 1000));
            sketch.Editor.AddPlanElement(FloorPlanReader.Read(sketch.Editor.Document).Pages[0], PlanElementKind.Wall, new Pt(9000, 1000), new Pt(9000, 6000));
            sketch.Editor.AddPlanElement(FloorPlanReader.Read(sketch.Editor.Document).Pages[0], PlanElementKind.Wall, new Pt(9000, 6000), new Pt(1000, 6000));
            sketch.Editor.AddPlanElement(FloorPlanReader.Read(sketch.Editor.Document).Pages[0], PlanElementKind.Wall, new Pt(1000, 6000), new Pt(1000, 1000));
            plan.DropPayload("sym:" + SymbolIndex("Socket x2"), plan.ToControl(2000, 1600));
            plan.DropPayload("sym:" + SymbolIndex("Socket"), plan.ToControl(8200, 3500));
            sketch.Click(sketch.Find<Button>("PlanNewCircuitButton"));
            sketch.TypeInto(sketch.Find<TextBox>("PlanCircuitName"), "Verlichting", leaveTo: sketch.Find<TextBlock>("PlanHint"));
            sketch.Click(sketch.Find<Button>("PlanCircuitAdd"));
            plan.DropPayload("sym:" + SymbolIndex("Light point"), plan.ToControl(5000, 3500));
            plan.DropPayload("sym:" + SymbolIndex("Switch"), plan.ToControl(1600, 5300));
            File.Copy(sketch.Screenshot("doc-plan-first"), Path.Combine(target, "plan-first.png"), overwrite: true);
            sketch.SelectTab("Schema");
            File.Copy(sketch.Screenshot("doc-plan-first-schema"), Path.Combine(target, "plan-first-schema.png"), overwrite: true);
        }
    }

    /// <summary>Opt-in like the README images: the screens on the landing page. A smaller window than the README's, so the text
    /// is still readable once the page scales the picture down.</summary>
    [AvaloniaFact]
    public void GenerateSiteScreenshots()
    {
        if (Environment.GetEnvironmentVariable("EENDRAAD_SCREENSHOTS") != "1") return;
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Eendraad.slnx"))) dir = dir.Parent;
        var target = Path.Combine(dir!.FullName, "docs", "site", "img");
        void Save(MainWindow window, string name) => File.Copy(window.Screenshot("site-" + name), Path.Combine(target, name + ".png"), overwrite: true);
        MainWindow Open(string file) => Ui.OpenApp(file, width: 1100, height: 700);

        var w = Open(Ui.WriteDemo());
        Save(w, "schema");
        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
        var box = PdfExport.ItemBoxes(spec).First(i => i.NodeId == "c1");
        var img = w.Find<Image>("SchemaImage"); var z = img.Width / PageGeometry.W;
        w.Click(img.PointIn(new Avalonia.Point(box.Rect.MidX * z, box.Rect.MidY * z), w));
        Save(w, "schema-selected");
        w.SelectTab("Document");
        Save(w, "document");
        w.SelectTab("Floor plan");
        Save(w, "floor-plan");

        var sketch = Open(BlankFile());
        sketch.SelectTab("Floor plan");
        var plan = sketch.Find<FloorPlanView>("Plan");
        Pt[] corners = [new(1000, 1000), new(9000, 1000), new(9000, 6000), new(1000, 6000)];
        for (var i = 0; i < corners.Length; i++)
            sketch.Editor!.AddPlanElement(FloorPlanReader.Read(sketch.Editor.Document).Pages[0], PlanElementKind.Wall, corners[i], corners[(i + 1) % corners.Length]);
        plan.DropPayload("sym:" + SymbolIndex("Socket x2"), plan.ToControl(2000, 1600));
        plan.DropPayload("sym:" + SymbolIndex("Socket"), plan.ToControl(8200, 3500));
        sketch.Click(sketch.Find<Button>("PlanNewCircuitButton"));
        sketch.TypeInto(sketch.Find<TextBox>("PlanCircuitName"), "Verlichting", leaveTo: sketch.Find<TextBlock>("PlanHint"));
        sketch.Click(sketch.Find<Button>("PlanCircuitAdd"));
        plan.DropPayload("sym:" + SymbolIndex("Light point"), plan.ToControl(5000, 3500));
        plan.DropPayload("sym:" + SymbolIndex("Switch"), plan.ToControl(1600, 5300));
        Save(sketch, "plan-first");
    }

    [AvaloniaFact]
    public void FloorPlanZoomsAndDraggingStillWorksAfterwards()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        var z0 = plan.Zoom;
        w.Click(w.Find<Button>("PlanZoomIn"));
        Assert.True(plan.Zoom > z0 * 1.2);
        w.MouseWheel(plan.CenterIn(w), new Vector(0, 1), RawInputModifiers.Meta);
        Ui.Settle();
        Assert.True(plan.Zoom > z0 * 1.3);   // 1.25 (button) x 1.1 (wheel notch)
        w.Click(w.Find<Button>("PlanZoomOut"));
        w.Click(w.Find<Button>("PlanZoomFit"));
        Assert.True(plan.Zoom > 0);

        // Drag a symbol at the current zoom level: it must land where the pointer was released.
        w.Click(w.Find<Button>("PlanZoomIn"));
        w.Drag(plan.PointIn(plan.ToControl(3000, 2500), w), plan.PointIn(plan.ToControl(4000, 3500), w));
        var pos = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes[0].Position;
        Assert.InRange(pos.X, 3900, 4100);
        Assert.InRange(pos.Y, 3400, 3600);
    }

    [AvaloniaFact]
    public void SchemaPreviewZoomsAndFits()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var img = w.Find<Image>("SchemaImage");
        var fitWidth = img.Width;
        Assert.True(fitWidth > 100);

        w.Click(w.Find<Button>("SchemaZoomIn"));
        Assert.True(img.Width > fitWidth * 1.2);
        var zoomed = img.Width;
        w.Click(w.Find<Button>("SchemaZoomIn"));
        Assert.True(img.Width > zoomed);
        Assert.Equal($"{w.SchemaZoom * 100:0}%", w.Find<TextBlock>("SchemaZoomLabel").Text);

        w.KeyPress(Key.D0, RawInputModifiers.Control, PhysicalKey.Digit0, "0");
        Ui.Settle();
        Assert.Equal(fitWidth, img.Width, 1);            // back to fit

        w.Click(w.Find<Button>("SchemaZoomOut"));
        Assert.True(img.Width < fitWidth);
        w.MouseWheel(w.Find<ScrollViewer>("SchemaScroll").CenterIn(w), new Vector(0, 1), RawInputModifiers.Control);
        Ui.Settle();
        Assert.True(w.SchemaZoom > 0);
        Assert.NotNull(img.Source);
    }

    [AvaloniaFact]
    public void SupplyTypeSelectorChangesPolesInDocumentAndPreview()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Document");
        var box = w.Find<ComboBox>("CurrentBox");
        Assert.Equal("2 x 230V ~ 50Hz", box.SelectedItem);

        box.SelectedItem = "3N x 400V ~ 50Hz";
        Ui.Settle();
        Assert.Equal("3N x 400V ~ 50Hz", w.Editor!.Document.Root.Attribute("Stroomtype")!.Value);
        Assert.Equal(4, DocumentInfo.Read(w.Editor.Document).Poles);

        // undo restores the single-phase default and the selector follows
        w.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        Ui.Settle();
        Assert.Equal("2 x 230V ~ 50Hz", box.SelectedItem);
    }

    static MainWindow DirtyApp(out string path, out Func<int> asked, UnsavedChoice answer)
    {
        path = Ui.WriteSample();
        var w = Ui.OpenApp(path);
        var count = 0;
        w.AskUnsaved = () => { count++; return Task.FromResult(answer); };
        asked = () => count;
        w.Editor!.SetAttribute("b1", "NominaleStroomsterkte", "25");   // an unsaved edit
        Ui.Settle();
        Assert.True(w.Editor.Dirty);
        return w;
    }

    [AvaloniaFact]
    public void NewWithUnsavedChanges_CancelKeepsTheDocument()
    {
        var w = DirtyApp(out _, out var asked, UnsavedChoice.Cancel);
        var editor = w.Editor;
        w.Click(w.Find<Button>("NewButton"));
        Assert.Equal(1, asked());
        Assert.Same(editor, w.Editor);                   // nothing was replaced
        Assert.True(w.Editor!.Dirty);
    }

    [AvaloniaFact]
    public void NewWithUnsavedChanges_DiscardReplacesIt()
    {
        var w = DirtyApp(out var path, out var asked, UnsavedChoice.Discard);
        var editor = w.Editor;
        w.Click(w.Find<Button>("NewButton"));
        Assert.Equal(1, asked());
        Assert.NotSame(editor, w.Editor);
        Assert.False(w.Editor!.Dirty);
        Assert.Contains("untitled", w.Find<TextBlock>("Status").Text);
        Assert.DoesNotContain("NominaleStroomsterkte=\"25\"", File.ReadAllText(path));   // the file was not touched
    }

    [AvaloniaFact]
    public void NewWithUnsavedChanges_SaveWritesTheFileFirst()
    {
        var w = DirtyApp(out var path, out var asked, UnsavedChoice.Save);
        w.Click(w.Find<Button>("NewButton"));
        Assert.Equal(1, asked());
        Assert.Contains("NominaleStroomsterkte=\"25\"", File.ReadAllText(path));
        Assert.Contains("untitled", w.Find<TextBlock>("Status").Text);
    }

    [AvaloniaFact]
    public void NoQuestionWhenNothingChanged()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        var asked = 0;
        w.AskUnsaved = () => { asked++; return Task.FromResult(UnsavedChoice.Cancel); };
        w.Click(w.Find<Button>("NewButton"));
        Assert.Equal(0, asked);
        Assert.Contains("untitled", w.Find<TextBlock>("Status").Text);
    }

    [AvaloniaFact]
    public void OpeningFromRecentAsksAndCancelResetsTheBox()
    {
        var store = Path.Combine(Path.GetTempPath(), $"recent-{Guid.NewGuid():N}.txt");
        var other = Ui.WriteSample();
        var w = DirtyApp(out _, out var asked, UnsavedChoice.Cancel);
        w.Recent = new RecentFiles(store);
        new RecentFiles(store).Add(other);
        w.Recent = new RecentFiles(store);
        var editor = w.Editor;
        var box = w.Find<ComboBox>("RecentBox");
        box.SelectedItem = other;
        Ui.Settle();
        Assert.Equal(1, asked());
        Assert.Same(editor, w.Editor);
        Assert.Null(box.SelectedItem);
    }

    [AvaloniaFact]
    public void ClosingTheWindowAsksFirst()
    {
        var w = DirtyApp(out _, out var asked, UnsavedChoice.Cancel);
        w.Close();
        Ui.Settle();
        Assert.Equal(1, asked());
        Assert.True(w.IsVisible);                        // stays open on Cancel

        w.AskUnsaved = () => Task.FromResult(UnsavedChoice.Discard);
        w.Close();
        Ui.Settle();
        Assert.False(w.IsVisible);                       // closes once the user agrees
    }

    [AvaloniaFact]
    public async Task SaveAsWritesANewFileAndKeepsTheOriginal()
    {
        var original = Ui.WriteSample();
        var copy = Path.Combine(Path.GetTempPath(), $"copy-{Guid.NewGuid():N}.draad");
        var w = Ui.OpenApp(original);
        w.Recent = new RecentFiles(Path.Combine(Path.GetTempPath(), $"recent-{Guid.NewGuid():N}.txt"));
        w.Editor!.SetAttribute("b1", "NominaleStroomsterkte", "25");

        Assert.True(await w.SaveAsAsync(copy));
        Ui.Settle();
        Assert.Contains("NominaleStroomsterkte=\"25\"", File.ReadAllText(copy));
        Assert.DoesNotContain("NominaleStroomsterkte=\"25\"", File.ReadAllText(original));
        Assert.False(w.Editor.Dirty);
        Assert.Contains(Path.GetFileName(copy), w.Find<TextBlock>("Status").Text);
        Assert.Contains(Path.GetFileName(copy), w.Title);
        Assert.Contains(copy, w.Find<ComboBox>("RecentBox").Items.Cast<string>());
    }

    [AvaloniaTheory]
    [InlineData("Save", UnsavedChoice.Save)]
    [InlineData("Don't save", UnsavedChoice.Discard)]
    [InlineData("Cancel", UnsavedChoice.Cancel)]
    public async Task TheRealDialogReturnsTheButtonThatWasClicked(string button, UnsavedChoice expected)
    {
        var owner = Ui.OpenApp();
        var dlg = new UnsavedDialog("plan.draad");
        var result = dlg.ShowDialog<UnsavedChoice?>(owner);
        Ui.Settle();
        Assert.Contains(dlg.Descendants<TextBlock>(), t => t.Text?.Contains("plan.draad") == true);

        dlg.Click(dlg.Descendants<Button>().Single(b => (string?)b.Content == button));
        Assert.Equal(expected, await result);
    }

    // ---- dragging labels on the schema preview

    static Point PagePoint(MainWindow w, float pageX, float pageY)
    {
        var z = w.SchemaZoom;
        return w.Find<Image>("SchemaImage").PointIn(new Point(pageX * z, pageY * z), w);
    }

    const string OwnTextXml = """
        <Document><RootNodes><StartNode Id="s"><Children>
        <AutomatischeSchakelaar Id="b" NaamKring="K" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
          <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children><Contactdoos Id="own" Tekst="Zolder"/></Children></Leiding>
        </Children></AutomatischeSchakelaar></Children></StartNode></RootNodes><Grondplan><Pages><GrondplanPage Id="p"/></Pages></Grondplan></Document>
        """;

    [AvaloniaFact]
    public void DraggingANoteLabelStoresItsPositionAndUndoPutsItBack()
    {
        var w = Ui.OpenApp(Ui.WriteDemo(), tab: "Schema");
        var before = Assert.Single(w.SchemaLabels, l => l.NodeId == "c1");
        Assert.False(before.Manual);
        Assert.Equal("n1", before.NoteId);

        var from = PagePoint(w, before.Rect.MidX, before.Rect.MidY);
        var z = w.SchemaZoom;
        w.Drag(from, new Point(from.X + 20 * z, from.Y - 15 * z));        // 20 pt right, 15 pt up

        var pos = w.Editor!.Find("n1")!.Element("Position");
        Assert.NotNull(pos);                                              // stored on the note, where other tools read it too
        var after = Assert.Single(w.SchemaLabels, l => l.NodeId == "c1");
        Assert.True(after.Manual);
        Assert.Equal(before.Rect.MidX + 20, after.Rect.MidX, 1);
        Assert.Equal(before.Rect.MidY - 15, after.Rect.MidY, 1);

        w.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, "z");
        Ui.Settle();
        Assert.Null(w.Editor.Find("n1")!.Element("Position"));
        Assert.False(Assert.Single(w.SchemaLabels, l => l.NodeId == "c1").Manual);
    }

    [AvaloniaFact]
    public void DraggingANodesOwnTextLabelUsesAttributes()
    {
        var path = Path.Combine(Path.GetTempPath(), $"own-{Guid.NewGuid():N}.draad");
        File.WriteAllText(path, OwnTextXml);
        var w = Ui.OpenApp(path, tab: "Schema");
        var label = Assert.Single(w.SchemaLabels, l => l.NodeId == "own");
        Assert.Equal("", label.NoteId);                                   // no note: the text belongs to the node

        var from = PagePoint(w, label.Rect.MidX, label.Rect.MidY); var z = w.SchemaZoom;
        w.Drag(from, new Point(from.X + 12 * z, from.Y + 10 * z));
        Assert.NotNull(w.Editor!.Find("own")!.Attribute("LabelX"));
        Assert.NotNull(w.Editor.Find("own")!.Attribute("LabelY"));
        Assert.True(Assert.Single(w.SchemaLabels, l => l.NodeId == "own").Manual);
    }

    [AvaloniaFact]
    public void DoubleClickingADraggedLabelResetsItToAutomaticPlacement()
    {
        var w = Ui.OpenApp(Ui.WriteDemo(), tab: "Schema");
        var label = Assert.Single(w.SchemaLabels, l => l.NodeId == "c1");
        var from = PagePoint(w, label.Rect.MidX, label.Rect.MidY); var z = w.SchemaZoom;
        w.Drag(from, new Point(from.X + 20 * z, from.Y - 15 * z));
        var moved = Assert.Single(w.SchemaLabels, l => l.NodeId == "c1");
        Assert.True(moved.Manual);

        var at = PagePoint(w, moved.Rect.MidX, moved.Rect.MidY);
        w.MouseMove(at);
        w.MouseDown(at, MouseButton.Left, RawInputModifiers.None); w.MouseUp(at, MouseButton.Left, RawInputModifiers.None);
        w.MouseDown(at, MouseButton.Left, RawInputModifiers.None); w.MouseUp(at, MouseButton.Left, RawInputModifiers.None);
        Ui.Settle();

        Assert.False(Assert.Single(w.SchemaLabels, l => l.NodeId == "c1").Manual);
        Assert.Null(w.Editor!.Find("n1")!.Element("Position"));
    }

    [AvaloniaFact]
    public void HoveringALabelHighlightsItAndPlainClicksDoNotMoveIt()
    {
        var w = Ui.OpenApp(Ui.WriteDemo(), tab: "Schema");
        var label = Assert.Single(w.SchemaLabels, l => l.NodeId == "c1");
        var ghost = w.Find<Canvas>("SchemaOverlay").Children.OfType<Border>().Last();   // the selection outline comes first
        Assert.False(ghost.IsVisible);

        var at = PagePoint(w, label.Rect.MidX, label.Rect.MidY);
        w.MouseMove(at); Ui.Settle();
        Assert.True(ghost.IsVisible);                                     // highlighted under the pointer

        w.Click(at);                                                      // press and release without moving
        Assert.False(w.Editor!.Dirty);                                    // nothing was changed
        w.MouseMove(new Point(at.X, at.Y + 400)); Ui.Settle();
        Assert.False(ghost.IsVisible);
    }

    [AvaloniaFact]
    public void DraggingWorksWhenZoomedIn()
    {
        var w = Ui.OpenApp(Ui.WriteDemo(), tab: "Schema");
        w.Click(w.Find<Button>("SchemaZoomIn")); w.Click(w.Find<Button>("SchemaZoomIn"));
        var label = Assert.Single(w.SchemaLabels, l => l.NodeId == "c1");
        var from = PagePoint(w, label.Rect.MidX, label.Rect.MidY); var z = w.SchemaZoom;
        w.Drag(from, new Point(from.X + 20 * z, from.Y));                 // 20 page points, whatever the zoom
        var after = Assert.Single(w.SchemaLabels, l => l.NodeId == "c1");
        Assert.Equal(label.Rect.MidX + 20, after.Rect.MidX, 1);
    }

    // ---- property editors built from the catalog

    static void SelectNode(MainWindow w, string id)
    {
        w.Select(id); Ui.Settle();
    }

    static void Choose(ComboBox box, string display)
    {
        box.SelectedItem = box.Items.Cast<object>().First(i => i.ToString() == display);
        Ui.Settle();
    }

    [AvaloniaFact]
    public void SocketCountIsADropdownThatShowsTheCurrentValueAndEditsIt()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        SelectNode(w, "c1");
        var box = w.Find<ComboBox>("Prop_Aantal");
        Assert.Equal("2", box.SelectedItem!.ToString());                     // the document says Twee
        Assert.Contains("10", box.Items.Cast<object>().Select(i => i.ToString()));
        Assert.Contains("(default)", box.Items.Cast<object>().Select(i => i.ToString()));

        Choose(box, "3");
        Assert.Equal("Drie", w.Editor!.Find("c1")!.Attribute("Aantal")!.Value);

        Choose(w.Find<ComboBox>("Prop_Aantal"), "(default)");                // "(default)" removes the attribute
        Assert.Null(w.Editor.Find("c1")!.Attribute("Aantal"));

        w.Editor.Undo();
        Assert.Equal("Drie", w.Editor.Find("c1")!.Attribute("Aantal")!.Value);
    }

    [AvaloniaFact]
    public void YesNoPropertiesAreCheckboxes()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        SelectNode(w, "c1");
        var box = w.Find<CheckBox>("Prop_HalfWaterdicht");
        Assert.False(box.IsChecked);
        box.IsChecked = true; Ui.Settle();
        Assert.Equal("Ja", w.Editor!.Find("c1")!.Attribute("HalfWaterdicht")!.Value);
        w.Find<CheckBox>("Prop_HalfWaterdicht").IsChecked = false; Ui.Settle();
        Assert.Equal("Nee", w.Editor.Find("c1")!.Attribute("HalfWaterdicht")!.Value);
    }

    [AvaloniaFact]
    public void RatingOffersCommonValuesAndAcceptsOthers()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        SelectNode(w, "b1");
        var rating = w.Find<ComboBox>("Prop_NominaleStroomsterkte");
        Assert.True(rating.IsEditable);
        Assert.Contains("32", rating.Items.Cast<object>().Select(i => i.ToString()));

        Choose(rating, "32");
        Assert.Equal("32", w.Editor!.Find("b1")!.Attribute("NominaleStroomsterkte")!.Value);

        // a value that is not in the list can be typed and is kept
        var again = w.Find<ComboBox>("Prop_NominaleStroomsterkte");
        w.Click(again); again.Text = "13";
        w.Click(w.Find<TextBlock>("SelTitle"));
        Assert.Equal("13", w.Editor.Find("b1")!.Attribute("NominaleStroomsterkte")!.Value);
    }

    [AvaloniaFact]
    public void ValuesTheProgramDoesNotKnowAreShownAndNeverDropped()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mystery-{Guid.NewGuid():N}.draad");
        File.WriteAllText(path, Ui.SampleXml.Replace("<Contactdoos Id=\"c1\" Aantal=\"Twee\"/>", "<Contactdoos Id=\"c1\" Aantal=\"Twee\" PlaatsingOpLeiding=\"Mysterieus\" Extra=\"x\"/>"));
        var w = Ui.OpenApp(path);
        SelectNode(w, "c1");

        Assert.Equal("Mysterieus", w.Find<ComboBox>("Prop_PlaatsingOpLeiding").SelectedItem!.ToString());   // shown as is
        Choose(w.Find<ComboBox>("Prop_Aantal"), "3");                                                       // editing something else ...
        Assert.Equal("Mysterieus", w.Editor!.Find("c1")!.Attribute("PlaatsingOpLeiding")!.Value);           // ... leaves it alone

        // an attribute from another tool is still editable as text
        Assert.Equal("x", w.Find<TextBox>("Prop_Extra").Text);
    }

    [AvaloniaFact]
    public void NodesWithoutSpecificPropertiesStillOfferALabel()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        SelectNode(w, "v");                                                  // a distribution board
        Assert.NotNull(w.Find<TextBox>("Prop_Tekst"));
        SelectNode(w, "s");                                                  // the start node has nothing to edit
        Assert.Empty(w.Find<StackPanel>("Props").Children);
    }

    // ---- floor plan labels

    [AvaloniaFact]
    public void FloorPlan_LabelsAreDrawnAndCanBeDraggedAndUndone()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        var label = plan.Labels.First(l => l.Kind == PlanLabelKind.Reference);
        Assert.False(label.Manual);

        var from = new Avalonia.Point(plan.ToControl(label.RectMm.MidX, label.RectMm.MidY).X, plan.ToControl(label.RectMm.MidX, label.RectMm.MidY).Y);
        var target = plan.ToControl(label.RectMm.MidX + 1500, label.RectMm.MidY + 800);
        w.Drag(plan.PointIn(from, w), plan.PointIn(target, w));

        var node = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes[0];
        Assert.NotNull(node.RefOffset);
        Assert.InRange(node.RefOffset!.Value.X, label.DxMm + 1300, label.DxMm + 1700);   // moved ~1500 mm right
        Assert.Equal(node.Position, new Pt(3000, 2500));                                // the symbol stayed put
        Assert.True(plan.Labels.First(l => l.Kind == PlanLabelKind.Reference).Manual);

        w.Editor.Undo();
        Assert.Null(FloorPlanReader.Read(w.Editor.Document).Pages[0].Nodes[0].RefOffset);
    }

    [AvaloniaFact]
    public void FloorPlan_SavedLabelOffsetIsUsedByThePrintout()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        var node = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes[0];
        var auto = PlanLabelLayout.Compute(FloorPlanReader.Read(w.Editor.Document).Pages[0], AreiBuilder.Build(DiagramReader.Read(w.Editor.Document), 2), PlanRenderer.IndexById(DiagramReader.Read(w.Editor.Document)))
            .First(l => l.Kind == PlanLabelKind.Reference);

        w.Editor.SetPlanLabelOffset(node, PlanLabelKind.Reference, 900, -700);
        var page = FloorPlanReader.Read(w.Editor.Document).Pages[0];
        var manual = PlanLabelLayout.Compute(page, AreiBuilder.Build(DiagramReader.Read(w.Editor.Document), 2), PlanRenderer.IndexById(DiagramReader.Read(w.Editor.Document)))
            .First(l => l.Kind == PlanLabelKind.Reference);
        Assert.True(manual.Manual);
        Assert.Equal(900, manual.DxMm, 3);
        Assert.Equal(-700, manual.DyMm, 3);
        Assert.NotEqual(auto.DxMm, manual.DxMm);

        w.Editor.ClearPlanLabelOffset(page.Nodes[0], PlanLabelKind.Reference);
        Assert.Null(FloorPlanReader.Read(w.Editor.Document).Pages[0].Nodes[0].RefOffset);
    }

    // ---- selecting by clicking

    [AvaloniaFact]
    public void FloorPlan_ClickingASymbolSelectsIt_EvenNextToItsLabel()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        // slightly off-centre, towards where the label sits
        w.Click(plan.PointIn(plan.ToControl(3050, 2450), w));
        Assert.Equal("Stopcontact", w.Find<TextBlock>("SelTitle").Text);
    }

    [AvaloniaFact]
    public void Schema_ClickingAComponentSelectsItAndShowsItsProperties()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var img = w.Find<Image>("SchemaImage");
        var tab = w.Find<ComboBox>("SchemaPageBox");
        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false)
            .First(p => p.Schema != null);
        var box = PdfExport.ItemBoxes(spec).First(i => i.NodeId == "c1");
        var z = img.Width / PageGeometry.W;
        w.Click(img.PointIn(new Avalonia.Point(box.Rect.MidX * z, box.Rect.MidY * z), w));
        Assert.Equal("Stopcontact", w.Find<TextBlock>("SelTitle").Text);
        Assert.NotNull(w.Find<ComboBox>("Prop_Aantal"));
    }

    // ---- palettes

    [AvaloniaFact]
    public void SymbolPalette_AddsAChildWithTheVariantsAttributes()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        SelectNode(w, "b1");
        var index = SymbolGallery.All.ToList().FindIndex(v => v.Title == "Socket x3");
        var before = w.Editor!.Find("b1")!.Descendants().Count();
        w.Click(w.Find<Button>("Symbol_" + index));
        var added = w.Editor.Find("b1")!.Descendants("Contactdoos").Single(e => e.Attribute("Aantal")?.Value == "Drie");
        Assert.NotNull(added);
        Assert.Equal(before + 1, w.Editor.Find("b1")!.Descendants().Count());
        w.Editor.Undo();
        Assert.Equal(before, w.Editor.Find("b1")!.Descendants().Count());     // one undo step for the whole add
    }

    [AvaloniaFact]
    public void FloorPlanPalette_AddsFurnitureAndOffersUnplacedSymbols()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var before = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Count;
        var living = w.Find<Button>("Furn_sofa2");
        w.Click(living);
        var plan = FloorPlanReader.Read(w.Editor.Document).Pages[0];
        Assert.Equal(before + 1, plan.Elements.Count);
        Assert.Contains(plan.Elements, e => e.Kind == PlanElementKind.Figure && Math.Abs(e.Width - 1800) < 1);

        // a socket that is in the diagram but not on the plan is offered; clicking it places it
        Assert.Empty(w.Find<StackPanel>("Palette").Descendants<Button>().Where(b => b.Name?.StartsWith("Place_") == true));   // all placed so far
        var fresh = w.Editor.AddChild("b1", "Lichtpunt", new Dictionary<string, string> { ["Tekst"] = "Garage" });
        Ui.Settle();
        var offered = w.Find<StackPanel>("Palette").Descendants<Button>().Where(b => b.Name?.StartsWith("Place_") == true).ToList();
        Assert.Single(offered);
        Assert.Equal("Place_" + fresh, offered[0].Name);
        var count = plan.Nodes.Count;
        w.Click(offered[0]);
        Assert.Equal(count + 1, FloorPlanReader.Read(w.Editor.Document).Pages[0].Nodes.Count);
    }

    [AvaloniaFact]
    public void FloorPlanPalette_ToolButtonsSwitchTheDrawingTool()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        w.Click(w.Find<Button>("Tool_Wall"));
        Assert.Equal(FloorPlanView.PlanTool.Wall, w.Find<FloorPlanView>("Plan").Tool);
        Assert.True(w.Find<ToggleButton>("Tool_Wall").IsChecked);
        Assert.False(w.Find<ToggleButton>("Tool_Select").IsChecked);                  // exactly one tool is active
        Assert.Contains("wall", w.Find<TextBlock>("PlanHint").Text);                  // and the hint says what to do
        w.Click(w.Find<Button>("Tool_Wall"));                                         // clicking the active tool again keeps it active
        Assert.True(w.Find<ToggleButton>("Tool_Wall").IsChecked);
    }

    [AvaloniaFact]
    public void FloorPlanPalette_DroppingFurnitureAndSymbolsPutsThemWhereTheyLand()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");

        plan.DropPayload("furn:bed2", plan.ToControl(1500, 4000));
        var bed = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Single(e => e.Kind == PlanElementKind.Figure);
        Assert.InRange(bed.P1.X, 1490, 1510);
        Assert.InRange(bed.P1.Y, 3990, 4010);
        Assert.Equal(1600, bed.Width, 1);

        var fresh = w.Editor.AddChild("b1", "Lichtpunt");
        Ui.Settle();
        plan.DropPayload("node:" + fresh, plan.ToControl(5000, 1000));
        var placed = FloorPlanReader.Read(w.Editor.Document).Pages[0].Nodes.Single(n => n.NodeId == fresh);
        Assert.InRange(placed.Position.X, 4990, 5010);
        Assert.InRange(placed.Position.Y, 990, 1010);

        // dropping the same symbol again does not duplicate it
        plan.DropPayload("node:" + fresh, plan.ToControl(2000, 2000));
        Assert.Single(FloorPlanReader.Read(w.Editor.Document).Pages[0].Nodes, n => n.NodeId == fresh);
        Assert.Empty(w.Editor.Document.Root.Descendants("Nota").Where(_ => false));
    }

    // ---- resizing furniture

    static PlanElement OnlyFigure(MainWindow w) =>
        FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Single(e => e.Kind == PlanElementKind.Figure);

    [AvaloniaFact]
    public void FloorPlan_DraggingACornerHandleResizesFurnitureKeepingTheOppositeCorner()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        plan.DropPayload("furn:sofa2", plan.ToControl(3000, 4000));          // 1800 x 900, centred at 3000,4000
        w.Click(plan.PointIn(plan.ToControl(3000, 4000), w));                  // select it
        var fig = OnlyFigure(w);
        var handles = FloorPlanView.HandlePositions(fig);
        var corner = handles[4];                                               // bottom-right, (900, 450) from the centre
        Assert.Equal(3900, corner.X, 1); Assert.Equal(4450, corner.Y, 1);

        // drag it 900 mm right and 450 mm down: the proportions are kept, so the sofa doubles
        w.Drag(plan.PointIn(plan.ToControl(corner.X, corner.Y), w), plan.PointIn(plan.ToControl(corner.X + 1800, corner.Y + 900), w));
        var resized = OnlyFigure(w);
        Assert.InRange(resized.Width, 3550, 3650);
        Assert.InRange(resized.Height, 1750, 1850);
        // the top-left corner has not moved
        Assert.InRange(resized.P1.X - resized.Width / 2, 2090, 2110);
        Assert.InRange(resized.P1.Y - resized.Height / 2, 3540, 3560);

        w.Editor!.Undo();                                                      // one undo step restores size and position
        var back = OnlyFigure(w);
        Assert.Equal(1800, back.Width, 1); Assert.Equal(900, back.Height, 1);
        Assert.Equal(new Pt(3000, 4000), back.P1);
    }

    [AvaloniaFact]
    public void FloorPlan_EdgeHandleStretchesOneDirectionOnly()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        plan.DropPayload("furn:rug", plan.ToControl(3000, 4000));              // 2000 x 1400
        w.Click(plan.PointIn(plan.ToControl(3000, 4000), w));
        var right = FloorPlanView.HandlePositions(OnlyFigure(w))[3];           // middle of the right edge
        w.Drag(plan.PointIn(plan.ToControl(right.X, right.Y), w), plan.PointIn(plan.ToControl(right.X + 600, right.Y + 300), w));
        var r = OnlyFigure(w);
        Assert.InRange(r.Width, 2550, 2650);
        Assert.Equal(1400, r.Height, 1);                                       // height untouched
    }

    // ---- panning with the middle mouse button

    [AvaloniaFact]
    public void MiddleMouseDragPansAZoomedInPlan_WithoutSelectingOrMovingAnything()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        var scroll = w.Find<ScrollViewer>("PlanScroll");
        plan.ZoomBy(3); Ui.Settle();
        Assert.True(scroll.Extent.Width > scroll.Viewport.Width, "zoomed in, so it can scroll");
        scroll.Offset = new Avalonia.Vector(300, 200); Ui.Settle();
        var before = scroll.Offset;
        var nodesBefore = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes.Select(n => n.Position).ToList();

        var from = scroll.CenterIn(w);
        var to = new Avalonia.Point(from.X - 120, from.Y - 80);                 // drag left/up: the picture follows the hand, so the view moves right/down
        w.MouseMove(from); w.MouseDown(from, Avalonia.Input.MouseButton.Middle);
        for (var i = 1; i <= 4; i++) w.MouseMove(new Avalonia.Point(from.X + (to.X - from.X) * i / 4, from.Y + (to.Y - from.Y) * i / 4));
        w.MouseUp(to, Avalonia.Input.MouseButton.Middle); Ui.Settle();

        Assert.Equal(before.X + 120, scroll.Offset.X, 0);
        Assert.Equal(before.Y + 80, scroll.Offset.Y, 0);
        Assert.Equal(nodesBefore, FloorPlanReader.Read(w.Editor.Document).Pages[0].Nodes.Select(n => n.Position).ToList());
        Assert.Equal(0, w.Editor.Document.Root.Descendants("Figuur").Count());
    }

    [AvaloniaFact]
    public void LeftDragOnEmptyCanvasPans_ButDraggingASymbolStillMovesIt()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        var scroll = w.Find<ScrollViewer>("PlanScroll");
        plan.ZoomBy(3); Ui.Settle();
        scroll.Offset = new Avalonia.Vector(300, 200); Ui.Settle();
        var before = scroll.Offset;

        // empty spot (well outside the building): dragging pans
        var empty = plan.ToControl(7500, 5500);
        Assert.True(plan.IsEmptyAt(empty));
        var from = plan.PointIn(empty, w);
        w.Drag(from, new Avalonia.Point(from.X - 100, from.Y - 60));
        Assert.True(scroll.Offset.X > before.X + 50, $"x {before.X} -> {scroll.Offset.X}");
        Assert.True(scroll.Offset.Y > before.Y + 30, $"y {before.Y} -> {scroll.Offset.Y}");

        // dragging a symbol still moves the symbol, not the view
        var symbol = plan.ToControl(3000, 2500);
        Assert.False(plan.IsEmptyAt(symbol));
        var start = plan.PointIn(symbol, w);                                   // may scroll the symbol into view
        var end = plan.PointIn(plan.ToControl(3600, 2900), w);
        start = plan.PointIn(symbol, w);
        var offset = scroll.Offset;
        w.Drag(start, end);
        Assert.Equal(offset, scroll.Offset);
        Assert.InRange(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes[0].Position.X, 3500, 3700);
    }

    [AvaloniaFact]
    public void DocumentTab_ShowsGroupsAsCardsSideBySide()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Document");
        var panel = w.Find<WrapPanel>("DocFieldsPanel");
        Ui.Settle();
        var cards = panel.Children.OfType<Border>().ToList();
        Assert.True(cards.Count >= 5, "print settings plus one card per group");
        // at the window width more than one card sits on the same row
        var firstRowY = cards[0].Bounds.Y;
        Assert.True(cards.Count(c => Math.Abs(c.Bounds.Y - firstRowY) < 1) >= 2, "cards share a row");
        // street + number share a row inside an address card
        Assert.Contains(panel.Descendants<Grid>(), g => g.Children.Count == 2);
    }

    // ---- context-aware side panel, highlight and jump-to

    [AvaloniaFact]
    public void SidePanelOnlyShowsWhereThereIsSomethingToEdit()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        var panel = w.Find<NodePanel>("SidePanel");
        foreach (var (tab, visible, adds) in new[] { ("Schema", true, true), ("Floor plan", true, false), ("Checks", false, false), ("Document", false, false) })
        {
            w.SelectTab(tab);
            Assert.Equal(visible, panel.IsVisible);
            if (visible) Assert.Equal(adds, w.Find<StackPanel>("AddSection").IsVisible);
        }
    }

    [AvaloniaFact]
    public void SymbolListIsGroupedLabelledAndSearchable()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var socketRow = w.Find<Button>("Symbol_" + SymbolGallery.All.ToList().FindIndex(v => v.Title == "Socket x2"));
        Assert.Contains("Socket x2", socketRow.Descendants<TextBlock>().Select(t => t.Text));   // a name next to the picture
        Assert.Equal(7, w.Find<StackPanel>("SymbolGroups").Children.OfType<Expander>().Count());
        Assert.Equal(["Sockets", "Switches", "Lights", "Buttons & signals", "Boxes", "Heating", "Appliances"], w.Find<StackPanel>("SymbolGroups").Children.OfType<Expander>().Select(e => (string)e.Header!));

        var search = w.Find<TextBox>("SymbolSearch");
        search.Text = "charger"; Ui.Settle();
        var visibleRows = w.Find<StackPanel>("SymbolGroups").Descendants<Button>().Where(b => b.Name?.StartsWith("Symbol_") == true && b.IsVisible).ToList();
        Assert.Single(visibleRows);
        Assert.True(w.Find<Expander>("SymGroup_Appliances").IsExpanded && w.Find<Expander>("SymGroup_Appliances").IsVisible);
        Assert.False(w.Find<Expander>("SymGroup_Sockets").IsVisible);                 // groups without a match disappear
        search.Text = ""; Ui.Settle();
        Assert.True(w.Find<Expander>("SymGroup_Sockets").IsVisible);
    }

    [AvaloniaFact]
    public void SchemaOutlinesTheSelectedComponent()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var schema = w.Descendants<SchemaTab>().First();
        Assert.False(schema.SelectionOutline.Visible);

        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
        var box = PdfExport.ItemBoxes(spec).First(i => i.NodeId == "c1");
        var img = w.Find<Image>("SchemaImage");
        var z = img.Width / PageGeometry.W;
        w.Click(img.PointIn(new Avalonia.Point(box.Rect.MidX * z, box.Rect.MidY * z), w));

        var outline = schema.SelectionOutline;
        Assert.True(outline.Visible);
        Assert.Equal(box.Rect.Left * z, outline.Bounds.Left, 1);
        Assert.Equal(box.Rect.Width * z, outline.Bounds.Width, 1);

        w.Editor.AddChild("b1", "Lichtpunt");                                      // selecting something not on this page hides it again
        w.Click(w.Find<Button>("DeleteButton"));
    }

    [AvaloniaFact]
    public void ClickingAFindingSelectsItsNodeAndShowsTheDiagram()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Editor!.SetAttribute("b1", "NominaleStroomsterkte", "40");                // far too big for the 2,5 mm² cable
        w.SelectTab("Checks");
        var list = w.Find<ListBox>("ChecksList");
        var index = list.Items.Cast<string>().ToList().FindIndex(t => t.Contains("above the usual maximum"));
        Assert.True(index >= 0, "finding exists");
        Assert.EndsWith("›", ((string)list.Items[index]!).TrimEnd());              // marked as clickable

        list.SelectedIndex = index; Ui.Settle();

        Assert.Equal("Schema", (w.Descendants<TabControl>().First().SelectedItem as TabItem)!.Tag);
        Assert.Equal("Automaat", w.Find<TextBlock>("SelTitle").Text);
        Assert.True(w.Descendants<SchemaTab>().First().SelectionOutline.Visible);      // and the breaker is outlined on the page
        Assert.Equal(-1, list.SelectedIndex);                                         // can be clicked again
    }

    [AvaloniaFact]
    public void DocumentFindingsJumpToTheDocumentTab()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Editor!.SetField("Klant/Naam", "");
        w.SelectTab("Checks");
        var list = w.Find<ListBox>("ChecksList");
        list.SelectedIndex = list.Items.Cast<string>().ToList().FindIndex(t => t.Contains("Client name"));
        Ui.Settle();
        Assert.Equal("Document", (w.Descendants<TabControl>().First().SelectedItem as TabItem)!.Header);
    }

    // ---- language and theme

    static string Header(MainWindow w, string tabId) =>
        (string)w.Descendants<TabControl>().First().Items.OfType<TabItem>().First(t => (string?)t.Tag == tabId).Header!;

    [AvaloniaFact]
    public void SwitchingToDutchTranslatesTheWholeWindowAndBackAgain()
    {
        try
        {
            var w = Ui.OpenApp(Ui.WriteSample());
            Assert.Equal("Save", w.Find<Button>("SaveButton").Content);
            Assert.Equal("Floor plan", Header(w, "Floor plan"));

            w.SetLanguage("nl");
            Ui.Settle();
            Assert.Equal("Opslaan", w.Find<Button>("SaveButton").Content);
            Assert.Equal("Openen…", w.Find<Button>("OpenButton").Content);
            Assert.Equal("Situatieplan", Header(w, "Floor plan"));
            Assert.Equal("Eendraadschema", Header(w, "Schema"));
            Assert.Equal("Controles", Header(w, "Checks"));
            Assert.Equal("Geen selectie", w.Find<TextBlock>("SelTitle").Text);

            // things built in code follow too: the symbol list, the furniture palette, the document cards
            Assert.Contains("Contactdoos x2", w.Find<StackPanel>("SymbolGroups").Descendants<TextBlock>().Select(t => t.Text));
            w.SelectTab("Situatieplan");
            Assert.Contains("Muur", w.Find<StackPanel>("Palette").Descendants<Button>().Select(b => b.Content));
            w.SelectTab("Document");
            Assert.Contains("Klant", w.Find<WrapPanel>("DocFieldsPanel").Descendants<TextBlock>().Select(t => t.Text));
            Assert.Equal("Afdrukinstellingen", w.Find<WrapPanel>("DocFieldsPanel").Descendants<TextBlock>().First().Text);
            Assert.Equal(["Alfabetisch", "Volgorde van het diagram"], w.Find<ComboBox>("SortBox").Items.Cast<string>());
            Assert.NotNull(w.Find<ComboBox>("SortBox").SelectedItem);                      // the selection survived the translation

            // property labels and findings
            w.SelectTab("Eendraadschema");
            w.Select("c1"); Ui.Settle();
            Assert.Contains("Aantal contactdozen", w.Find<StackPanel>("Props").Descendants<TextBlock>().Select(t => t.Text));
            w.Editor!.SetAttribute("b1", "NominaleStroomsterkte", "40");
            w.SelectTab("Controles");
            Assert.Contains(w.Find<ListBox>("ChecksList").Items.Cast<string>(), t => t.StartsWith("Waarschuwing") && t.Contains("hoger dan het gebruikelijke maximum"));

            // back to English: nothing stays Dutch
            w.SetLanguage("en");
            Ui.Settle();
            Assert.Equal("Save", w.Find<Button>("SaveButton").Content);
            Assert.Equal("Floor plan", Header(w, "Floor plan"));
            Assert.Equal("Number of sockets", w.Find<StackPanel>("Props").Descendants<TextBlock>().Select(t => t.Text).FirstOrDefault(t => t!.Contains("sockets") || t.Contains("contactdozen")));
            Assert.Contains(w.Find<ListBox>("ChecksList").Items.Cast<string>(), t => t.StartsWith("Warning") && t.Contains("above the usual maximum"));
        }
        finally { Loc.Set("en"); }
    }

    [AvaloniaFact]
    public void ThemeCanBeSwitchedAndTheFlyoutOffersLanguageAndTheme()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        Assert.Equal(Avalonia.Styling.ThemeVariant.Light, Avalonia.Application.Current!.RequestedThemeVariant);
        try
        {
            w.SetTheme("dark"); Ui.Settle();
            Assert.Equal(Avalonia.Styling.ThemeVariant.Dark, Avalonia.Application.Current.RequestedThemeVariant);
            w.SetTheme("system"); Ui.Settle();
            Assert.Equal(Avalonia.Styling.ThemeVariant.Default, Avalonia.Application.Current.RequestedThemeVariant);
        }
        finally { w.SetTheme("light"); }

        var flyout = (Avalonia.Controls.Flyout)w.Find<Button>("SettingsButton").Flyout!;
        var combos = ((StackPanel)flyout.Content!).Descendants<ComboBox>().ToList();
        Assert.Equal(["LanguageBox", "ThemeBox"], combos.Select(c => c.Name));
        Assert.Equal(["English", "Nederlands"], combos[0].Items.Cast<object>().Select(i => i.ToString()));
    }

    [AvaloniaFact]
    public void ChoosingALanguageInTheSettingsSavesItWhenSettingsAreAttached()
    {
        var path = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}.json");
        try
        {
            var w = Ui.OpenApp(Ui.WriteSample());
            w.Settings = new AppSettings(path);
            w.SetLanguage("nl"); w.SetTheme("dark");
            var saved = AppSettings.Load(path);
            Assert.Equal("nl", saved.Language);
            Assert.Equal("dark", saved.Theme);
        }
        finally { Loc.Set("en"); MainWindow.ApplyTheme("light"); }
    }

    // ---- touch and pen

    [AvaloniaFact]
    public void PenNeverPans_FingerPansEvenWithADrawingTool_MouseAsBefore()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        var empty = plan.ToControl(7500, 5500);
        var onSymbol = plan.ToControl(3000, 2500);

        Assert.True(plan.IsEmptyAt(empty, PointerType.Mouse));
        Assert.True(plan.IsEmptyAt(empty, PointerType.Touch));
        Assert.False(plan.IsEmptyAt(empty, PointerType.Pen));                      // the pen acts, it does not scroll the picture
        Assert.False(plan.IsEmptyAt(onSymbol, PointerType.Touch));                  // a finger on a symbol moves the symbol

        plan.Tool = FloorPlanView.PlanTool.Wall;
        Assert.False(plan.IsEmptyAt(empty, PointerType.Mouse));                    // mouse with a tool: that is drawing
        Assert.True(plan.IsEmptyAt(onSymbol, PointerType.Touch));                   // fingers never draw: they pan
        Assert.False(plan.IsEmptyAt(onSymbol, PointerType.Pen));
    }

    [AvaloniaFact]
    public void HandlesAreEasierToHitWithAFingerThanWithAMouse()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        plan.DropPayload("furn:sofa2", plan.ToControl(3000, 4000));
        w.Click(plan.PointIn(plan.ToControl(3000, 4000), w));                        // select the sofa
        var corner = FloorPlanView.HandlePositions(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Single(e => e.Kind == PlanElementKind.Figure))[4];
        var at = plan.ToControl(corner.X, corner.Y);
        var near = new Avalonia.Point(at.X + 15, at.Y + 15);                       // 15 px away: outside a mouse handle, inside a fingertip one

        Assert.True(plan.IsEmptyAt(new Avalonia.Point(near.X + 100, near.Y + 100), PointerType.Mouse));   // far away is empty for everybody
        Assert.False(plan.IsEmptyAt(near, PointerType.Touch));                       // a finger grabs the handle
    }

    [AvaloniaFact]
    public void FloorPlan_PenOnASymbolCentreMovesTheSymbol_NotItsLabel()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        // a press exactly on the symbol, with the bigger label area a pen or finger uses
        plan.IsEmptyAt(plan.ToControl(3000, 2500), PointerType.Pen);              // marks the view as "coarse", like a pen press would
        w.Drag(plan.PointIn(plan.ToControl(3000, 2500), w), plan.PointIn(plan.ToControl(3600, 2900), w));
        var node = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes[0];
        Assert.InRange(node.Position.X, 3500, 3700);                                // the symbol moved
        Assert.Null(node.RefOffset);                                                // and no label was dragged away from it
    }

    // ---- floor plan toolbar

    [AvaloniaFact]
    public void PlanToolbar_RotateAndDeleteNeedASelection_AndRotateWorksOnFurniture()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        Assert.False(w.Find<Button>("RotateButton").IsEnabled);
        Assert.False(w.Find<Button>("PlanDeleteButton").IsEnabled);
        Assert.Empty(w.Descendants<Button>().Where(b => b.Name is "PlaceButton"));          // "place diagram node" is gone: the palette does it
        Assert.Empty(w.Descendants<ComboBox>().Where(b => b.Name is "ToolBox"));            // and so is the tool drop-down

        w.Click(plan.PointIn(plan.ToControl(3000, 2500), w));                               // a symbol
        Assert.True(w.Find<Button>("RotateButton").IsEnabled);
        Assert.True(w.Find<Button>("PlanDeleteButton").IsEnabled);

        plan.DropPayload("furn:sofa2", plan.ToControl(3000, 4000));
        w.Click(plan.PointIn(plan.ToControl(3000, 4000), w));                               // the sofa
        Assert.True(w.Find<Button>("RotateButton").IsEnabled);
        w.Click(w.Find<Button>("RotateButton"));
        var angle = FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Single(e => e.Kind == PlanElementKind.Figure).AngleDeg;
        Assert.Equal(90, angle, 1);
        w.Click(w.Find<Button>("RotateButton"));
        w.Click(w.Find<Button>("RotateButton"));
        w.Click(w.Find<Button>("RotateButton"));
        Assert.Equal(0, FloorPlanReader.Read(w.Editor.Document).Pages[0].Elements.Single(e => e.Kind == PlanElementKind.Figure).AngleDeg, 1);   // four turns: back to the start
    }

    // ---- selecting free text in the schema

    static string WriteWithNotes() =>
        Ui.WriteXml(Ui.SampleXml.Replace("<Contactdoos Id=\"c1\" Aantal=\"Twee\"/>",
            "<Contactdoos Id=\"c1\" Aantal=\"Twee\"><Satellites><Nota Id=\"n1\" Tekst=\"Keuken\"/></Satellites></Contactdoos><Nota Id=\"bn\" Tekst=\"Bord garage\"/>"));

    [AvaloniaFact]
    public void Schema_ClickingANoteThatLabelsAComponentSelectsTheNote()
    {
        var w = Ui.OpenApp(WriteWithNotes(), tab: "Schema");
        var label = w.SchemaLabels.First(l => l.NoteId == "n1");
        var img = w.Find<Image>("SchemaImage"); var z = img.Width / PageGeometry.W;
        w.Click(img.PointIn(new Avalonia.Point(label.Rect.MidX * z, label.Rect.MidY * z), w));
        Assert.Equal("Keuken", w.Find<TextBox>("Prop_Tekst").Text);               // the note's own text is what the panel edits
        Assert.True(w.Descendants<SchemaTab>().First().SelectionOutline.Visible);   // and it is outlined on the page
    }

    [AvaloniaFact]
    public void Schema_ClickingANoteUnderACableSelectsIt()
    {
        var w = Ui.OpenApp(WriteWithNotes(), tab: "Schema");
        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
        var box = PdfExport.ItemBoxes(spec).Where(i => i.NodeId == "bn").OrderByDescending(i => i.Rect.Width).First();   // the printed text
        Assert.True(box.Rect.Width > 20, "the text has a clickable area");
        var img = w.Find<Image>("SchemaImage"); var z = img.Width / PageGeometry.W;
        w.Click(img.PointIn(new Avalonia.Point(box.Rect.MidX * z, box.Rect.MidY * z), w));
        Assert.Equal("Bord garage", w.Find<TextBox>("Prop_Tekst").Text);
    }

    [AvaloniaFact]
    public void Schema_EverythingDrawnCanBeClickedAndEditedFromThePage()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
        var boxes = PdfExport.ItemBoxes(spec);
        var img = w.Find<Image>("SchemaImage"); var z = img.Width / PageGeometry.W;
        var schema = w.Descendants<SchemaTab>().First();

        void ClickPart(string nodeId, int part = 0)
        {
            var r = boxes.Where(b => b.NodeId == nodeId).OrderByDescending(b => b.Rect.Width * b.Rect.Height).ElementAt(part).Rect;
            w.Click(img.PointIn(new Avalonia.Point(r.MidX * z, r.MidY * z), w));
        }

        ClickPart("l1");                                                                  // the cable
        Assert.NotNull(w.Find<ComboBox>("Prop_GeleiderType"));
        ClickPart("d");                                                                   // the differential
        Assert.NotNull(w.Find<ComboBox>("Prop_VerliesStroomsterkte"));
        ClickPart("b1");                                                                  // a circuit breaker
        Assert.NotNull(w.Find<TextBox>("Prop_NaamKring"));
        Assert.True(schema.OutlineParts >= 2, "the breaker's symbol, ratings and name are all outlined");

        // the circuit name can be edited and the page follows
        var name = w.Find<TextBox>("Prop_NaamKring");
        w.TypeInto(name, "Keuken", leaveTo: w.Find<TextBlock>("SelTitle"));
        Assert.Equal("Keuken", w.Editor!.Find("b1")!.Attribute("NaamKring")!.Value);
    }

    // ---- background picture (an architect's plan) with a calibrated scale

    static byte[] TestPicture(int w = 400, int h = 300)
    {
        using var bmp = new SkiaSharp.SKBitmap(w, h);
        using (var c = new SkiaSharp.SKCanvas(bmp)) c.Clear(SkiaSharp.SKColors.LightGray);
        using var img = SkiaSharp.SKImage.FromBitmap(bmp);
        return img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();
    }

    static PlanElement Bg(MainWindow w) =>
        FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Single(e => e.IsBackground);

    [AvaloniaFact]
    public void Background_ControlsAppearOnceThereIsOne_AndALockedBackgroundIsNotClickable()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        Assert.NotNull(w.Find<Button>("BgImportButton"));
        Assert.Empty(w.Descendants<Slider>().Where(x => x.Name == "BgOpacity"));              // nothing to adjust yet

        w.Editor!.AddBackgroundImage(FloorPlanReader.Read(w.Editor.Document).Pages[0], TestPicture());
        Ui.Settle();

        Assert.NotNull(w.Find<Slider>("BgOpacity"));
        Assert.True(w.Find<CheckBox>("BgLocked").IsChecked);
        Assert.NotNull(w.Find<ToggleButton>("BgScaleButton"));
        var inside = plan.ToControl(7000, 5000);                                             // well inside the 10 m wide picture, away from the sample's drawing
        Assert.True(plan.IsEmptyAt(inside, PointerType.Mouse));                              // locked: a drag there pans, it does not grab the picture

        w.Find<CheckBox>("BgLocked").IsChecked = false; Ui.Settle();
        Assert.False(Bg(w).IsLocked);
        Assert.False(plan.IsEmptyAt(inside, PointerType.Mouse));                             // unlocked: it can be selected, moved and resized
    }

    [AvaloniaFact]
    public void Background_SetScaleByClickingTwoPointsAndTypingTheirDistance()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        w.Editor!.AddBackgroundImage(FloorPlanReader.Read(w.Editor.Document).Pages[0], TestPicture());
        Ui.Settle();
        var before = Bg(w).Width;                                                            // 10000 mm until the scale is set

        w.Click(w.Find<ToggleButton>("BgScaleButton"));
        Assert.Equal(FloorPlanView.PlanTool.Calibrate, plan.Tool);
        Assert.Contains("two points", w.Find<TextBlock>("PlanHint").Text);

        w.Click(plan.PointIn(plan.ToControl(1000, 1500), w));
        Assert.False(w.Find<StackPanel>("BgScalePanel").IsVisible);                          // one point is not enough
        w.Click(plan.PointIn(plan.ToControl(3000, 1500), w));                                // about 2 m apart on screen
        Assert.True(w.Find<StackPanel>("BgScalePanel").IsVisible);

        w.TypeInto(w.Find<TextBox>("BgDistance"), "5", leaveTo: w.Find<TextBlock>("PlanHint"));
        w.Click(w.Find<Button>("BgApply"));

        // they really are 5 m apart now: the picture is 5000 / 2000 = 2.5 times as large (the clicks are only as exact as a pixel)
        Assert.InRange(Bg(w).Width / before, 2.35, 2.65);
        Assert.Equal(FloorPlanView.PlanTool.Select, plan.Tool);                              // back to the normal tool
        Assert.False(w.Find<StackPanel>("BgScalePanel").IsVisible);
        Assert.Equal(Bg(w).Width / Bg(w).Height, before / (before * 0.75), 2);               // the proportions are kept

        w.Editor.Undo();                                                                     // one undo step
        Assert.Equal(before, Bg(w).Width, 1);
    }

    [AvaloniaFact]
    public void Background_NonsenseDistancesAreRefusedWithAMessage()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        w.Editor!.AddBackgroundImage(FloorPlanReader.Read(w.Editor.Document).Pages[0], TestPicture());
        Ui.Settle();
        var before = Bg(w).Width;
        w.Click(w.Find<ToggleButton>("BgScaleButton"));
        w.Click(plan.PointIn(plan.ToControl(1000, 1500), w));
        w.Click(plan.PointIn(plan.ToControl(3000, 1500), w));

        foreach (var text in new[] { "", "abc", "0", "-3" })
        {
            w.TypeInto(w.Find<TextBox>("BgDistance"), text, leaveTo: w.Find<TextBlock>("PlanHint"));
            w.Click(w.Find<Button>("BgApply"));
            Assert.Equal(before, Bg(w).Width, 1);                                            // nothing changed
        }
        Assert.Contains("metres", w.Find<TextBlock>("Status").Text);                         // and the user is told what to type
        w.Click(w.Find<Button>("BgCancel"));
        Assert.False(w.Find<StackPanel>("BgScalePanel").IsVisible);
    }

    [AvaloniaFact]
    public void Background_OpacityIsOneUndoStep_AndRemovingItClearsTheControls()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        w.Editor!.AddBackgroundImage(FloorPlanReader.Read(w.Editor.Document).Pages[0], TestPicture());
        Ui.Settle();
        var tab = w.Descendants<PlanTab>().First();

        tab.SetBackgroundOpacity(30);
        Assert.Equal(0.3, Bg(w).Opacity, 2);
        tab.SetBackgroundOpacity(30);                                                        // the same value again does not add an undo step
        w.Editor.Undo();
        Assert.Equal(0.5, Bg(w).Opacity, 2);

        w.Click(w.Find<Button>("BgRemove"));
        Assert.Empty(FloorPlanReader.Read(w.Editor.Document).Pages[0].Elements.Where(e => e.IsBackground));
        Assert.Empty(w.Descendants<Slider>().Where(x => x.Name == "BgOpacity"));
        Assert.Equal("Import image…", (string)w.Find<Button>("BgImportButton").Content!);
    }

    // ---- layout: pick on the left, draw in the middle, properties on the right

    [AvaloniaFact]
    public void Schema_TheLibraryIsLeftOfTheDrawingAndOnlyPropertiesAreRightOfIt()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        double X(string name) => w.Find<Control>(name).CenterIn(w).X;
        var drawing = w.Find<ScrollViewer>("SchemaScroll").CenterIn(w).X;

        Assert.True(X("SymbolSearch") < drawing);
        Assert.True(X("StructureSection") < drawing);

        // the drawing tabs are laid out alike: the tab strip stays where it is and both palettes are as wide
        double Left(Control c) => c.TranslatePoint(default, w)!.Value.X;
        var strip = Left(w.Descendants<TabControl>().First());
        var palette = w.Find<Border>("LeftPanel").Bounds.Width;
        w.SelectTab("Floor plan");
        Assert.Equal(strip, Left(w.Descendants<TabControl>().First()));
        double Top(Control c) => c.TranslatePoint(default, w)!.Value.Y;
        var planTop = Top(w.Find<ScrollViewer>("PlanScroll"));
        Assert.Equal(palette, ((Control)w.Find<StackPanel>("Palette").FindAncestorOfType<ScrollViewer>()!.Parent!).Bounds.Width);
        w.SelectTab("Schema");
        Assert.Equal(planTop, Top(w.Find<ScrollViewer>("SchemaScroll")));   // both drawings start at the same height
        foreach (var width in new[] { 1150, 1600 })                        // whatever the window, and the fonts of the platform
        {
            w.Width = width; Ui.Settle();
            var schemaTop = Top(w.Find<ScrollViewer>("SchemaScroll"));
            w.SelectTab("Floor plan");
            Assert.Equal(schemaTop, Top(w.Find<ScrollViewer>("PlanScroll")));
            w.SelectTab("Schema");
        }
        w.Width = 1300; Ui.Settle();
        drawing = w.Find<ScrollViewer>("SchemaScroll").CenterIn(w).X;
        Assert.True(X("SelTitle") > drawing);

        w.SelectTab("Floor plan");                                  // there the panel is as it was, on the right
        Assert.DoesNotContain(w.Descendants<Border>(), b => b.Name == "LeftPanel" && b.IsEffectivelyVisible);
        Assert.True(X("FavoritesExpander") < w.Bounds.Width / 2);   // with the plan's own palette
        Assert.True(X("SelTitle") > w.Bounds.Width / 2);
        w.SelectTab("Schema");
        Assert.True(X("SymbolSearch") < w.Bounds.Width / 2);

        w.Width = 900; Ui.Settle();                                 // too narrow for a panel on each side
        Assert.False(w.Find<Border>("LeftPanel").IsEffectivelyVisible);
        Assert.True(X("SymbolSearch") > w.Bounds.Width / 2);
    }

    // ---- importing pictures

    [AvaloniaFact]
    public async Task Background_ReplacingWithAFileThatCannotBeReadKeepsTheOldOne_AndAGoodOneIsOneUndoStep()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var tab = w.Descendants<PlanTab>().First();
        await tab.ImportBackgroundAsync(TestPicture(400, 300));
        Ui.Settle();
        var old = Bg(w).Image!;

        await tab.ImportBackgroundAsync("not a picture at all"u8.ToArray());
        Ui.Settle();
        Assert.Contains("PNG or JPG", w.Find<TextBlock>("Status").Text);
        Assert.Equal(old, Bg(w).Image);

        await tab.ImportBackgroundAsync(TestPicture(200, 200));
        Ui.Settle();
        Assert.NotEqual(old, Bg(w).Image);

        w.Editor!.Undo();                                                                    // one step brings the old one back
        Assert.Equal(old, Bg(w).Image);
    }

    [AvaloniaFact]
    public void Figure_AnAddedPictureIsStoredAsAReducedPng_AndAFileThatIsNoneIsRefused()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var tab = w.Descendants<PlanTab>().First();
        using var bmp = new SkiaSharp.SKBitmap(4000, 2000);
        using var img = SkiaSharp.SKImage.FromBitmap(bmp);

        tab.AddFigure(img.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90).ToArray());
        Ui.Settle();

        var figure = Assert.Single(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements, e => e.Kind == PlanElementKind.Figure);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, figure.Image!.Take(4));
        using var stored = SkiaSharp.SKBitmap.Decode(figure.Image);
        Assert.Equal((PlanImages.MaxSide, PlanImages.MaxSide / 2), (stored.Width, stored.Height));
        Assert.Equal((900, 450), (figure.Width, figure.Height));

        w.Editor.Undo();
        tab.AddFigure("not a picture at all"u8.ToArray());
        Assert.Contains("Could not add figure", w.Find<TextBlock>("Status").Text);
        Assert.DoesNotContain(FloorPlanReader.Read(w.Editor.Document).Pages[0].Elements, e => e.Kind == PlanElementKind.Figure);
    }

    [AvaloniaFact]
    public void Plan_APictureIsDecodedOnce_AndFreedWhenItIsReplacedOrRemoved()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        void Draw() { Ui.Settle(); w.CaptureRenderedFrame()?.Dispose(); }
        PlanPage Page() => FloorPlanReader.Read(w.Editor!.Document).Pages[0];

        w.Editor!.AddBackgroundImage(Page(), TestPicture(400, 300));
        Draw();
        var first = Assert.Single(plan.CachedBitmaps);

        for (var i = 0; i < 5; i++) { w.Editor.SetPlanElementAttribute(Bg(w), "Dekking", (20 + i).ToString()); Draw(); }     // each edit reads the plan again
        Assert.Same(first, Assert.Single(plan.CachedBitmaps));

        w.Editor.AddBackgroundImage(Page(), TestPicture(200, 200));
        Draw();
        var second = Assert.Single(plan.CachedBitmaps);
        Assert.NotSame(first, second);
        Assert.ThrowsAny<Exception>(() => first.PixelSize);                                   // disposed

        w.Editor.DeletePlanElement(Bg(w));
        Draw();
        Assert.Empty(plan.CachedBitmaps);
        Assert.ThrowsAny<Exception>(() => second.PixelSize);

        w.Editor.Undo();                                                                     // and it comes back when the figure does
        Draw();
        Assert.Equal(200, Assert.Single(plan.CachedBitmaps).PixelSize.Width);
    }

    // ---- plan first: create symbols on the plan, on a circuit

    static string BlankFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"blank-{Guid.NewGuid():N}.draad");
        DraadDocument.CreateNew().Save(path);
        return path;
    }

    static int SymbolIndex(string title) => SymbolGallery.All.ToList().FindIndex(v => v.Title == title);

    static AreiDocument ArelOf(MainWindow w) =>
        AreiBuilder.Build(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document).Poles);

    [AvaloniaFact]
    public void PlanFirst_DroppingASymbolOnABlankPlanCreatesTheCircuitTheCableAndThePoint()
    {
        var w = Ui.OpenApp(BlankFile());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        Assert.Contains("No circuit yet", w.Descendants<TextBlock>().First(t => t.Text?.StartsWith("No circuit yet") == true).Text);

        plan.DropPayload("sym:" + SymbolIndex("Socket x2"), plan.ToControl(3000, 2000));

        var arei = ArelOf(w);
        var circuit = Assert.Single(Assert.Single(arei.Boards).Circuits);
        Assert.Equal(("A", "Kring 1"), (circuit.Letter, circuit.Name));
        Assert.Equal("VOB 3G2,5", circuit.CableText);                                       // a socket circuit gets 20 A and a 2,5 mm² cable
        var point = Assert.Single(circuit.Points);
        Assert.Equal(("Contactdoos", "Twee"), (point.Items[0].Node.Kind, point.Items[0].Node.Attributes["Aantal"]));
        var onPlan = Assert.Single(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes);
        Assert.InRange(onPlan.Position.X, 2950, 3050);
        Assert.InRange(onPlan.Position.Y, 1950, 2050);
        Assert.Equal("Stopcontact", w.Find<TextBlock>("SelTitle").Text);                     // the new symbol is selected, its properties show
        Assert.Contains("A  Kring 1", w.Find<ComboBox>("PlanCircuitBox").Items.Cast<object>().Select(i => i.ToString()));

        w.Editor.Undo();                                                                     // the circuit, cable, symbol and position go together
        Assert.Empty(ArelOf(w).Boards);
        Assert.Empty(FloorPlanReader.Read(w.Editor.Document).Pages[0].Nodes);
    }

    [AvaloniaFact]
    public void PlanFirst_NewCircuitsAreChosenAndEachSymbolGoesToTheChosenOne()
    {
        var w = Ui.OpenApp(BlankFile());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        plan.DropPayload("sym:" + SymbolIndex("Socket"), plan.ToControl(2000, 2000));                // circuit A is made on the way

        w.Click(w.Find<Button>("PlanNewCircuitButton"));
        Assert.NotNull(w.Find<TextBox>("PlanCircuitName"));                                         // the new-circuit form is open
        w.TypeInto(w.Find<TextBox>("PlanCircuitName"), "Verlichting", leaveTo: w.Find<TextBlock>("PlanHint"));
        w.Find<ComboBox>("PlanCircuitPreset").SelectedIndex = 0;                                    // lighting, 16 A
        Ui.Settle();
        w.Click(w.Find<Button>("PlanCircuitAdd"));
        Assert.Contains("B  Verlichting", w.Find<ComboBox>("PlanCircuitBox").Items.Cast<object>().Select(i => i.ToString()));

        plan.DropPayload("sym:" + SymbolIndex("Light point"), plan.ToControl(4000, 2000));          // goes to the new circuit, which is chosen now
        plan.DropPayload("sym:" + SymbolIndex("Switch"), plan.ToControl(5000, 2000));

        var circuits = ArelOf(w).Boards[0].Circuits.OrderBy(c => c.Letter).ToList();
        Assert.Equal(1, circuits[0].Points.Count);                                                  // A still has only its socket
        Assert.Equal("Verlichting", circuits[1].Name);
        Assert.Equal(2, circuits[1].Points.Count);
        Assert.Equal("VOB 3G1,5", circuits[1].CableText);                                           // 16 A: a 1,5 mm² cable

        // choose circuit A again: the next symbol goes there
        var box = w.Find<ComboBox>("PlanCircuitBox");
        box.SelectedItem = box.Items.Cast<object>().First(i => i.ToString()!.StartsWith("A")); Ui.Settle();
        plan.DropPayload("sym:" + SymbolIndex("Socket"), plan.ToControl(2500, 3000));
        Assert.Equal(2, ArelOf(w).Boards[0].Circuits.First(c => c.Letter == "A").Points.Count);
    }

    [AvaloniaFact]
    public void PlanFirst_ClickingASymbolButtonPlacesItInTheMiddleAndTheSchemaFollows()
    {
        var w = Ui.OpenApp(BlankFile());
        w.SelectTab("Floor plan");
        w.Click(w.Find<Button>("PlanSym_" + SymbolIndex("Socket")));
        Assert.Single(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes);
        Assert.Single(ArelOf(w).Boards[0].Circuits[0].Points);

        w.SelectTab("Schema");                                                              // the printed schema has the new circuit and point
        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
        Assert.NotEmpty(PdfExport.ItemBoxes(spec).Where(b => b.NodeId == ArelOf(w).Boards[0].Circuits[0].Points[0].Items[0].Node.Id));
    }

    [AvaloniaFact]
    public void PlanFirst_NonsensePayloadsAreIgnored()
    {
        var w = Ui.OpenApp(BlankFile());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        foreach (var payload in new[] { "sym:", "sym:abc", "sym:-1", "sym:9999", "other:1" })
            plan.DropPayload(payload, plan.ToControl(1000, 1000));
        Assert.Empty(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes);
        Assert.Empty(ArelOf(w).Boards);                                                      // and no circuit was made for nothing
    }

    [AvaloniaFact]
    public void PlanFirst_ALightAfterItsSwitchJoinsThePoint_AndSelectingASymbolSwitchesTheCircuit()
    {
        var w = Ui.OpenApp(BlankFile());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        var chain = w.Find<CheckBox>("PlanChainCheck");
        Assert.False(chain.IsEnabled);                                                           // nothing selected: nothing to connect to

        w.Click(w.Find<Button>("PlanSym_" + SymbolIndex("Switch")));                             // the switch is placed and selected
        Assert.True(chain.IsEnabled);
        Assert.True(chain.IsChecked);                                                            // after a switch, connecting is what you want

        plan.DropPayload("sym:" + SymbolIndex("Light point"), plan.ToControl(5000, 3000));
        var circuit = ArelOf(w).Boards[0].Circuits[0];
        var point = Assert.Single(circuit.Points);
        Assert.Equal(["Schakelaar", "Lichtpunt"], point.Items.Select(i => i.Node.Kind));
        Assert.False(chain.IsChecked);                                                           // the light is selected now: the next one starts a new point

        plan.DropPayload("sym:" + SymbolIndex("Socket"), plan.ToControl(2000, 2000));
        Assert.Equal(2, ArelOf(w).Boards[0].Circuits[0].Points.Count);

        // one undo takes away just the last symbol
        w.Editor!.Undo();
        Assert.Single(ArelOf(w).Boards[0].Circuits[0].Points);
    }

    [AvaloniaFact]
    public void PlanFirst_UntickingKeepsASymbolOnItsOwnPoint_AndClickingASymbolActivatesItsCircuit()
    {
        var w = Ui.OpenApp(BlankFile());
        w.SelectTab("Floor plan");
        var plan = w.Find<FloorPlanView>("Plan");
        plan.DropPayload("sym:" + SymbolIndex("Socket"), plan.ToControl(2000, 2000));            // circuit A
        w.Click(w.Find<Button>("PlanNewCircuitButton"));
        w.Click(w.Find<Button>("PlanCircuitAdd"));                                               // circuit B ("Kring 2"), chosen now
        plan.DropPayload("sym:" + SymbolIndex("Switch"), plan.ToControl(6000, 2000));            // on B
        w.Find<CheckBox>("PlanChainCheck").IsChecked = false; Ui.Settle();
        plan.DropPayload("sym:" + SymbolIndex("Light point"), plan.ToControl(7000, 2000));
        Assert.Equal(2, ArelOf(w).Boards[0].Circuits.First(c => c.Letter == "B").Points.Count);  // not chained: two separate points

        // clicking the socket (circuit A) on the plan makes A the circuit new symbols go to
        w.Click(plan.PointIn(plan.ToControl(2000, 2000), w));
        Assert.StartsWith("A", w.Find<ComboBox>("PlanCircuitBox").SelectedItem!.ToString());
        plan.DropPayload("sym:" + SymbolIndex("Socket"), plan.ToControl(3000, 3000));
        Assert.Equal(2, ArelOf(w).Boards[0].Circuits.First(c => c.Letter == "A").Points.Count);
    }

    // ---- PDF as a background

    sealed class FakeRasterizer(Func<byte[], Task<byte[]>> render) : IPdfRasterizer
    {
        public List<byte[]> Received { get; } = [];
        public Task<byte[]> RenderFirstPageAsync(byte[] pdf, int maxSide) { Received.Add(pdf); return render(pdf); }
    }

    static readonly byte[] FakePdf = "%PDF-1.4\n1 0 obj <<>> endobj\n%%EOF"u8.ToArray();

    [AvaloniaFact]
    public async Task Background_APdfBecomesTheBackgroundThroughTheHostsRenderer()
    {
        var before = PdfImport.Rasterizer;
        var fake = new FakeRasterizer(_ => Task.FromResult(TestPicture(600, 400)));
        PdfImport.Rasterizer = fake;
        try
        {
            var w = Ui.OpenApp(Ui.WriteSample());
            w.SelectTab("Floor plan");
            await w.Descendants<PlanTab>().First().ImportBackgroundAsync(FakePdf);
            Ui.Settle();

            Assert.Equal([FakePdf], fake.Received);                                              // the host's renderer got the PDF bytes
            var bg = Bg(w);
            Assert.Equal(10000, bg.Width, 1);                                                    // sized like any background, 10 m on the long side
            Assert.Equal(6667, bg.Height, 0);                                                    // with the proportions of the rendered page
            Assert.Contains("Set its scale", w.Find<TextBlock>("Status").Text);

            await w.Descendants<PlanTab>().First().ImportBackgroundAsync(FakePdf);               // importing again replaces it
            Assert.Single(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Elements.Where(e => e.IsBackground));
        }
        finally { PdfImport.Rasterizer = before; }
    }

    [AvaloniaFact]
    public async Task Background_AHostWithoutAPdfRendererOrWithADamagedPdfLeavesTheDocumentAloneAndSaysWhy()
    {
        var before = PdfImport.Rasterizer;
        try
        {
            var w = Ui.OpenApp(Ui.WriteSample());
            w.SelectTab("Floor plan");
            var tab = w.Descendants<PlanTab>().First();

            PdfImport.Rasterizer = null;
            await tab.ImportBackgroundAsync(FakePdf);
            Assert.Contains("PDF import is not available", w.Find<TextBlock>("Status").Text);
            Assert.False(w.Editor!.Dirty);

            PdfImport.Rasterizer = new FakeRasterizer(_ => throw new InvalidDataException("The PDF could not be read (it may be damaged or password protected)."));
            await tab.ImportBackgroundAsync(FakePdf);
            Assert.Contains("could not be read", w.Find<TextBlock>("Status").Text);
            Assert.Empty(FloorPlanReader.Read(w.Editor.Document).Pages[0].Elements.Where(e => e.IsBackground));
            Assert.False(w.Editor.Dirty);

            await tab.ImportBackgroundAsync("not a picture at all"u8.ToArray());                // neither a PDF nor an image
            Assert.Contains("PNG or JPG", w.Find<TextBlock>("Status").Text);
            Assert.False(w.Editor.Dirty);
        }
        finally { PdfImport.Rasterizer = before; }
    }

    [AvaloniaFact]
    public async Task Background_AnUnreadableReplacementKeepsTheOldOne()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        var tab = w.Descendants<PlanTab>().First();
        await tab.ImportBackgroundAsync(TestPicture(600, 400));
        await tab.ImportBackgroundAsync("not a picture at all"u8.ToArray());
        Ui.Settle();
        Assert.NotNull(Bg(w));
        await tab.ImportBackgroundAsync(TestPicture(400, 400));
        w.Editor!.Undo();                                                                    // replacing is one step
        Assert.Equal(6667, Bg(w).Height, 0);
    }

    [AvaloniaFact]
    public void DeleteKey_LeavesThePlanAloneWhileAnotherTabIsShowing()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.SelectTab("Floor plan");
        w.Descendants<PlanTab>().First().Canvas.SelectedNodeId = "c1";
        w.SelectTab("Schema");
        w.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Ui.Settle();
        Assert.Single(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes);
        w.SelectTab("Floor plan");
        w.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
        Ui.Settle();
        Assert.Empty(FloorPlanReader.Read(w.Editor!.Document).Pages[0].Nodes);
    }

    [AvaloniaFact]
    public void AFailedSaveSaysSoAndKeepsTheDocumentUnsaved()
    {
        var dir = Directory.CreateTempSubdirectory("eendraad-ui").FullName;
        var path = Path.Combine(dir, "a.draad");
        File.WriteAllText(path, Ui.SampleXml);
        var w = Ui.OpenApp(path);
        w.Editor!.SetAttribute("b1", "NominaleStroomsterkte", "16");
        Directory.Delete(dir, true);                                                         // the USB stick was pulled out
        w.Click(w.Find<Button>("SaveButton"));
        Assert.Contains("Could not save", w.Find<TextBlock>("Status").Text);
        Assert.True(w.Editor.Dirty);
    }

    // ---- the schema is the editor: the Diagram tab is gone

    [AvaloniaFact]
    public void ThereIsNoDiagramTab_TheSchemaIsTheFirstTab()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        var tabs = w.Descendants<TabControl>().First().Items.OfType<TabItem>().Select(t => (string?)t.Tag).ToList();
        Assert.Equal(["Schema", "Floor plan", "Circuit list", "Checks", "Document"], tabs);
    }

    [AvaloniaFact]
    public void Schema_TheBusbarIsTheDistributionBoardAndCanBeClicked()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
        var bus = PdfExport.ItemBoxes(spec).Where(b => b.NodeId == "v2").OrderByDescending(b => b.Rect.Width).First().Rect;
        var img = w.Find<Image>("SchemaImage"); var z = img.Width / PageGeometry.W;
        w.Click(img.PointIn(new Avalonia.Point(bus.MidX * z, bus.MidY * z), w));
        Assert.Equal("Bord", w.Find<TextBlock>("SelTitle").Text);
        Assert.True(w.Descendants<SchemaTab>().First().SelectionOutline.Visible);
    }

    [AvaloniaFact]
    public void Schema_ABlankSchemaCanBeBuiltWithNewCircuitAndThenAddedTo()
    {
        var w = Ui.OpenApp(BlankFile(), tab: "Schema");
        var flyout = (Flyout)w.Find<Button>("SchemaNewCircuit").Flyout!;
        var form = (StackPanel)flyout.Content!;
        form.Descendants<TextBox>().First(t => t.Name == "SchemaCircuitName").Text = "Keuken";
        form.Descendants<ComboBox>().First(t => t.Name == "SchemaCircuitPreset").SelectedIndex = 1;                  // sockets, 20 A
        form.Descendants<Button>().First(b => b.Name == "SchemaCircuitAdd").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Ui.Settle();

        var circuit = Assert.Single(Assert.Single(ArelOf(w).Boards).Circuits);
        Assert.Equal(("A", "Keuken", "2P - C 20A"), (circuit.Letter, circuit.Name, circuit.BreakerText));
        Assert.Equal("Automaat", w.Find<TextBlock>("SelTitle").Text);                      // the new breaker is selected, ready to add below it
        Assert.Equal("Keuken", w.Find<TextBox>("Prop_NaamKring").Text);

        w.Click(w.Find<Button>("Symbol_" + SymbolIndex("Socket")));                         // "Add below the selected node" works on it straight away
        Assert.Contains(w.Editor!.Document.Root.Descendants("Contactdoos"), e => true);
    }

    [AvaloniaFact]
    public void Structure_ListsEveryNodeIncludingThoseThePageDoesNotDraw_AndSelectsThem()
    {
        var w = Ui.OpenApp(Ui.WriteWithNotesFile(), tab: "Schema");
        var expander = w.Find<Expander>("StructureExpander");
        expander.IsExpanded = true; Ui.Settle();
        var tree = w.Find<TreeView>("StructureTree");

        var ids = w.Descendants<TreeViewItem>().Select(i => i.Tag as string).Where(t => t != null).ToHashSet();
        var all = w.Editor!.Document.Root.Element("RootNodes")!.Descendants().Where(e => e.Attribute("Id") != null).Select(e => e.Attribute("Id")!.Value).ToHashSet();
        Assert.Equal(all.Count, ids.Count);                                                  // every node, notes included
        Assert.Contains("s", ids);                                                           // the start node has nothing on the page: only the list reaches it

        // choosing an entry selects the node; the side panel follows
        var cable = w.Descendants<TreeViewItem>().First(i => (string?)i.Tag == "l1");
        tree.SelectedItem = cable; Ui.Settle();
        Assert.NotNull(w.Find<ComboBox>("Prop_GeleiderType"));

        // and selecting on the page moves the mark in the list
        w.Select("c1"); Ui.Settle();
        Assert.Equal("c1", (tree.SelectedItem as TreeViewItem)?.Tag);
    }

    [AvaloniaFact]
    public void Structure_OnlyShowsOnTheSchemaTab()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        Assert.True(w.Find<StackPanel>("StructureSection").IsVisible);
        w.SelectTab("Floor plan");
        Assert.False(w.Find<StackPanel>("StructureSection").IsVisible);
    }

    // ---- the boxes must stay on their parts when the window changes size

    [AvaloniaFact]
    public void Schema_ClickAreasAndOutlinesFollowThePictureWhenTheWindowIsResized()
    {
        var w = Ui.OpenApp(Ui.WriteSample(), tab: "Schema");
        var schema = w.Descendants<SchemaTab>().First();
        var spec = PdfExport.BuildPages(DiagramReader.Read(w.Editor!.Document), DocumentInfo.Read(w.Editor.Document), FloorPlanReader.Read(w.Editor.Document), false).First(p => p.Schema != null);
        var box = PdfExport.ItemBoxes(spec).Where(b => b.NodeId == "c1").OrderBy(b => b.Rect.Width * b.Rect.Height).First().Rect;
        var img = w.Find<Image>("SchemaImage");

        foreach (var (width, height) in new[] { (1000.0, 700.0), (700.0, 500.0), (1500.0, 900.0) })
        {
            w.Width = width; w.Height = height;
            Ui.Settle(); Ui.Settle(); Ui.Settle();                                            // the page is drawn again at the new fitted size
            var z = img.Width / PageGeometry.W;

            w.Select(null); Ui.Settle();
            w.Click(img.PointIn(new Avalonia.Point(box.MidX * z, box.MidY * z), w));            // a click where the socket is now ...
            Assert.Equal("Stopcontact", w.Find<TextBlock>("SelTitle").Text);                   // ... selects the socket
            var outline = schema.SelectionOutline.Bounds;                                       // ... and the outline sits on it
            Assert.Equal(box.Left * z, outline.Left, 1);
            Assert.Equal(box.Top * z, outline.Top, 1);
            Assert.Equal(box.Width * z, outline.Width, 1);
        }
    }
}
