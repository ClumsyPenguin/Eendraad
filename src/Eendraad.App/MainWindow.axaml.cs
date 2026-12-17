using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Eendraad.Core;

namespace Eendraad.App;

public partial class MainWindow : Window
{
    static readonly IReadOnlyList<string> Kinds = SymbolLibrary.Known.Where(k => k is not "Leiding").ToList();

    IReadOnlyList<PlacedNode> _placed = [];
    DraadEditor? _editor;
    string? _path;
    string? _selected;
    bool _buildingDoc;
    bool _planMode;
    Action? _pendingCommit;
    string? _clipboardXml;
    bool _loadingRecent;
    bool _forceClose;

    /// <summary>Asks what to do with unsaved changes; tests replace this so no dialog is shown.</summary>
    public Func<Task<UnsavedChoice>> AskUnsaved { get; set; }

    string DocumentName => _path == null ? "untitled" : Path.GetFileName(_path);

    async Task<UnsavedChoice> ShowUnsavedDialogAsync()
    {
        var dlg = new UnsavedDialog(DocumentName);
        var choice = await dlg.ShowDialog<UnsavedChoice?>(this);
        return choice ?? UnsavedChoice.Cancel;
    }

    /// <summary>True when it is fine to replace or close the document: nothing unsaved, or the user dealt with it.</summary>
    async Task<bool> ConfirmCanLeaveAsync()
    {
        if (_editor is not { Dirty: true }) return true;
        switch (await AskUnsaved())
        {
            case UnsavedChoice.Save: return await SaveAsync();
            case UnsavedChoice.Discard: return true;
            default: return false;
        }
    }

    // File name patterns the Open dialog lists as documents.
    static readonly string[] DocumentPatterns = ["*.draad", "*.trik"];

    /// <summary>Recently opened files; tests point this at a temporary file.</summary>
    public RecentFiles Recent
    {
        get => _recent;
        set { _recent = value; RefreshRecent(); }
    }

    RecentFiles _recent = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Eendraad", "recent.txt"));

    void RefreshRecent()
    {
        _loadingRecent = true;
        RecentBox.ItemsSource = _recent.Load();
        RecentBox.SelectedItem = null;
        _loadingRecent = false;
    }

    /// <summary>Where favorites are stored; tests point this at a temporary file.</summary>
    public FavoritesStore Favorites
    {
        get => _favorites;
        set { _favorites = value; RefreshFavorites(); }
    }

    FavoritesStore _favorites = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Eendraad", "favorites.json"));

    /// <summary>
    /// Wires a text box so its value is committed on Enter, when it loses focus, and when the user
    /// clicks anywhere outside it (a click on a non-focusable area does not move focus).
    /// </summary>
    void Hook(TextBox box, Action commit)
    {
        box.GotFocus += (_, _) => _pendingCommit = commit;
        box.LostFocus += (_, _) => { commit(); if (_pendingCommit == commit) _pendingCommit = null; };
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { commit(); e.Handled = true; } };
    }

    public MainWindow()
    {
        InitializeComponent();
        AskUnsaved = ShowUnsavedDialogAsync;
        Closing += (_, e) =>
        {
            if (_forceClose || _editor is not { Dirty: true }) return;
            e.Cancel = true;                       // must be decided now; the question is asked afterwards
            _ = CloseAfterConfirmAsync();
        };
        KindBox.ItemsSource = Kinds;
        KindBox.SelectedIndex = 0;
        RecentBox.SelectionChanged += (_, _) =>
        {
            if (_loadingRecent || RecentBox.SelectedItem is not string f) return;
            _ = OpenRecentAsync(f);
        };
        RefreshRecent();
        WireZoom();
        WireLabelDragging();
        NewButton.Click += async (_, _) => { if (await ConfirmCanLeaveAsync()) LoadDocument(DraadDocument.CreateNew(), null); };
        AddPageButton.Click += (_, _) => _editor?.AddPlanPage();
        DelPageButton.Click += (_, _) =>
        {
            var page = CurrentPage();
            if (_editor == null || page == null) return;
            try { _editor.DeletePlanPage(page); PageBox.SelectedIndex = 0; }
            catch (InvalidOperationException ex) { Status.Text = ex.Message; }
        };
        OpenButton.Click += async (_, _) => await OpenAsync();
        SaveButton.Click += async (_, _) => await SaveAsync();
        SaveAsButton.Click += async (_, _) => await SaveAsAsync();
        UndoButton.Click += (_, _) => _editor?.Undo();
        RedoButton.Click += (_, _) => _editor?.Redo();
        SvgButton.Click += async (_, _) => await ExportSvgAsync();
        PdfButton.Click += async (_, _) => await ExportAsync("pdf", p =>
            PdfExport.Write(p, DiagramReader.Read(_editor!.Document), (_path == null ? "untitled" : Path.GetFileNameWithoutExtension(_path)), DocumentInfo.Read(_editor.Document), FloorPlanReader.Read(_editor.Document), PartsCheck.IsChecked == true));
        XlsxButton.Click += async (_, _) => await ExportAsync("xlsx", p =>
            Reports.WriteXlsx(p, DiagramReader.Read(_editor!.Document), DocumentInfo.Read(_editor.Document).SortAlphabetically));
        PartsCheck.IsCheckedChanged += (_, _) => RefreshSchema();
        CurrentBox.ItemsSource = DocFields.CurrentTypes;
        NetBox.ItemsSource = DocFields.NetSystems;
        CurrentBox.SelectionChanged += (_, _) =>
        {
            if (!_buildingDoc && _editor != null && CurrentBox.SelectedItem is string v && DocumentInfo.Read(_editor.Document).Current != v)
                _editor.SetRootAttribute("Stroomtype", v);
        };
        NetBox.SelectionChanged += (_, _) =>
        {
            if (!_buildingDoc && _editor != null && NetBox.SelectedItem is string v && DocumentInfo.Read(_editor.Document).NetSystem != v)
                _editor.SetRootAttribute("NetSysteem", v);
        };
        NetPrintCheck.IsCheckedChanged += (_, _) =>
        {
            if (_buildingDoc || _editor == null) return;
            var want = NetPrintCheck.IsChecked == true;
            if (DocumentInfo.Read(_editor.Document).PrintNetSystem != want) _editor.SetRootAttribute("PrintNetSysteem", want ? "true" : null);
        };
        PaperBox.ItemsSource = DocFields.PaperSizes;
        SortBox.ItemsSource = new[] { "Alphabetical", "Diagram order" };
        PaperBox.SelectionChanged += (_, _) =>
        {
            if (!_buildingDoc && _editor != null && PaperBox.SelectedItem is string sz && DocumentInfo.Read(_editor.Document).Paper != sz)
                _editor.SetRootAttribute("Papierformaat", sz);
        };
        SortBox.SelectionChanged += (_, _) =>
        {
            if (_buildingDoc || _editor == null || SortBox.SelectedItem is not string m) return;
            var alpha = m == "Alphabetical";
            if (DocumentInfo.Read(_editor.Document).SortAlphabetically != alpha)
                _editor.SetRootAttribute("LijstKringenSorteerMethode", alpha ? "Alfabetisch" : null);
        };
        AddButton.Click += (_, _) => AddChild();
        CopyButton.Click += (_, _) => CopySelected();
        PasteButton.Click += (_, _) => PasteIntoSelected();
        FavSaveButton.Click += (_, _) => SaveFavorite();
        FavInsertButton.Click += (_, _) => InsertFavorite();
        FavDeleteButton.Click += (_, _) => RemoveFavorite();
        FavBox.SelectionChanged += (_, _) => FavInsertButton.IsEnabled = FavDeleteButton.IsEnabled = FavBox.SelectedItem != null && _selected != null && _editor != null;
        FavName.TextChanged += (_, _) => FavSaveButton.IsEnabled = _selected != null && !string.IsNullOrWhiteSpace(FavName.Text);
        RefreshFavorites();
        DeleteButton.Click += (_, _) => DeleteSelected();
        View.NodeClicked += n => { _planMode = false; _selected = n?.Node.Id; ShowProps(); };
        PageBox.SelectionChanged += (_, _) => RefreshPlan();
        SchemaPageBox.SelectionChanged += (_, _) => RenderSchema();
        Plan.NodeMoved += (id, x, y) => _editor?.MovePlanNode(id, x, y);
        ToolBox.ItemsSource = Enum.GetNames<FloorPlanView.PlanTool>();
        ToolBox.SelectedIndex = 0;
        ToolBox.SelectionChanged += (_, _) => Plan.Tool = Enum.Parse<FloorPlanView.PlanTool>((string)ToolBox.SelectedItem!);
        Plan.ElementDrawn += (kind, a, b) =>
        {
            var page = CurrentPage();
            if (_editor != null && page != null) _editor.AddPlanElement(page, kind, a, b);
        };
        PlaceButton.Click += (_, _) =>
        {
            var page = CurrentPage();
            if (_editor == null || page == null || _selected == null) { Status.Text = "Select a diagram node first."; return; }
            if (page.Nodes.Any(n => n.NodeId == _selected)) { Status.Text = "Node is already on this page."; return; }
            _editor.PlaceNodeOnPlan(page, _selected, 1000, 1000);
        };
        RotateButton.Click += (_, _) =>
        {
            if (_editor != null && Plan.SelectedNode is { } n) _editor.RotatePlanNode(n, n.RotationRad + Math.PI / 2);
        };
        PlanDeleteButton.Click += (_, _) => DeleteOnPlan();
        Plan.FigureMoved += (f, x, y) => _editor?.MoveFigure(f, x, y);
        FigureButton.Click += async (_, _) => await AddFigureAsync();
        Plan.SelectionChanged += () => { _planMode = Plan.SelectedElement != null; ShowProps(); };
        KeyDown += OnKeyDown;
        // Clicking anywhere that is not a text box ends the edit, so a pending value is committed
        // before the click changes the selection.
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            var inBox = e.Source is Visual v && (v is TextBox || v.FindAncestorOfType<TextBox>() != null);
            if (inBox) return;
            var pending = _pendingCommit;
            _pendingCommit = null;
            pending?.Invoke();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Opened += (_, _) => Root.Focus();
        // Clicking a non-focusable area clears focus; keep it on the root so shortcuts (undo, save, delete) keep working.
        AddHandler(PointerReleasedEvent, (_, _) =>
        {
            if (FocusManager?.GetFocusedElement() is null) Root.Focus();
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        var arg = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(File.Exists);
        if (arg != null) Load(arg);
    }

    void OnKeyDown(object? sender, KeyEventArgs e)
    {
        var cmd = e.KeyModifiers.HasFlag(KeyModifiers.Meta) || e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (_editor != null && !cmd && e.Key is Key.Delete or Key.Back && FocusManager?.GetFocusedElement() is not TextBox)
        {
            if (Plan.IsPointerOver || Plan.SelectedNode != null || Plan.SelectedElement != null) { DeleteOnPlan(); e.Handled = true; return; }
        }
        if (cmd && e.Key is Key.OemPlus or Key.Add) { ZoomActive(1.25); e.Handled = true; return; }
        if (cmd && e.Key is Key.OemMinus or Key.Subtract) { ZoomActive(1 / 1.25); e.Handled = true; return; }
        if (cmd && e.Key is Key.D0 or Key.NumPad0) { ZoomActive(1, fit: true); e.Handled = true; return; }
        if (!cmd || _editor == null) return;
        if (e.Key == Key.Z) { if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) _editor.Redo(); else _editor.Undo(); e.Handled = true; }
        else if (e.Key == Key.S) { _ = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? SaveAsAsync() : SaveAsync(); e.Handled = true; }
        else if (e.Key == Key.C && FocusManager?.GetFocusedElement() is not TextBox) { CopySelected(); e.Handled = true; }
        else if (e.Key == Key.V && FocusManager?.GetFocusedElement() is not TextBox) { PasteIntoSelected(); e.Handled = true; }
    }

    async Task OpenAsync()
    {
        if (!await ConfirmCanLeaveAsync()) return;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open .draad",
            FileTypeFilter = [new FilePickerFileType("Draad documents") { Patterns = DocumentPatterns }, new FilePickerFileType("All files") { Patterns = ["*"] }],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) Load(path);
    }

    /// <summary>Opens a document; used by the command line and by UI tests.</summary>
    public void OpenFile(string path) => Load(path);

    /// <summary>The editor behind the open document (null when nothing is open).</summary>
    public DraadEditor? Editor => _editor;

    void Load(string path)
    {
        try { LoadDocument(DraadDocument.Load(path), path); _recent.Add(path); RefreshRecent(); }
        catch (Exception ex) { Status.Text = "Failed: " + ex.Message; }
    }

    void LoadDocument(DraadDocument doc, string? path)
    {
        try
        {
            _path = path;
            _editor = new DraadEditor(doc);
            _editor.Changed += Refresh;
            _selected = null;
            SvgButton.IsEnabled = PdfButton.IsEnabled = XlsxButton.IsEnabled = true;
            Refresh();
        }
        catch (Exception ex) { Status.Text = "Failed: " + ex.Message; }
    }

    void Refresh()
    {
        if (_editor == null) return;
        _placed = DiagramLayout.Layout(DiagramReader.Read(_editor.Document));
        View.SelectedId = _selected;
        View.SetNodes(_placed);
        UndoButton.IsEnabled = _editor.CanUndo;
        RedoButton.IsEnabled = _editor.CanRedo;
        SaveButton.IsEnabled = _editor.Dirty;
        SaveAsButton.IsEnabled = true;
        Status.Text = $"{DocumentName}{(_editor.Dirty ? " *" : "")} — {_placed.Count} nodes";
        Title = $"{DocumentName}{(_editor.Dirty ? " *" : "")} — Eendraad";
        ShowProps();
        RefreshPlan();
        RefreshDocument();
        RefreshSchema();
        RefreshChecks();
    }

    void RefreshChecks()
    {
        if (_editor == null) return;
        var findings = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(_editor.Document), DocumentInfo.Read(_editor.Document).Poles), DocumentInfo.Read(_editor.Document), FloorPlanReader.Read(_editor.Document));
        var warnings = findings.Count(f => f.Severity == Severity.Warning);
        ChecksSummary.Text = findings.Count == 0 ? "No findings." : $"{warnings} warning(s), {findings.Count - warnings} note(s)";
        ChecksList.ItemsSource = findings
            .OrderBy(f => f.Severity == Severity.Warning ? 0 : 1)
            .Select(f => $"{(f.Severity == Severity.Warning ? "Warning" : "Note")} — {f.Where}: {f.Message}").ToList();
    }

    double _schemaZoom;          // 0 = fit to the window width

    List<AreiPages.LabelBox> _schemaLabels = [];
    AreiPages.LabelBox? _dragLabel;
    Point _dragFrom;
    readonly Border _ghost = new()
    {
        BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#e07000")),
        BorderThickness = new Thickness(1.5),
        Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromArgb(40, 224, 112, 0)),
        IsVisible = false,
    };

    /// <summary>Labels of the schema page being shown, in page points (for tests and dragging).</summary>
    public IReadOnlyList<AreiPages.LabelBox> SchemaLabels => _schemaLabels;

    AreiPages.LabelBox? LabelAt(Point pagePoint) =>
        _schemaLabels.LastOrDefault(l => new Avalonia.Rect(l.Rect.Left - 2, l.Rect.Top - 2, l.Rect.Width + 4, l.Rect.Height + 4).Contains(pagePoint));

    void ShowGhost(SkiaSharp.SKRect rect, double dx = 0, double dy = 0)
    {
        var z = SchemaZoom;
        _ghost.Width = rect.Width * z; _ghost.Height = rect.Height * z;
        Canvas.SetLeft(_ghost, (rect.Left + dx) * z); Canvas.SetTop(_ghost, (rect.Top + dy) * z);
        _ghost.IsVisible = true;
    }

    void WireLabelDragging()
    {
        SchemaOverlay.Children.Add(_ghost);
        SchemaImage.PointerMoved += (_, e) =>
        {
            var p = e.GetPosition(SchemaImage) / SchemaZoom;
            if (_dragLabel is { } drag)
            {
                var d = p - _dragFrom;
                ShowGhost(drag.Rect, d.X, d.Y);
                return;
            }
            var hit = LabelAt(p);
            SchemaImage.Cursor = hit != null ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) : Avalonia.Input.Cursor.Default;
            if (hit != null) ShowGhost(hit.Rect); else _ghost.IsVisible = false;
        };
        SchemaImage.PointerPressed += (_, e) =>
        {
            if (_editor == null) return;
            var hit = LabelAt(e.GetPosition(SchemaImage) / SchemaZoom);
            if (hit == null) return;
            if (e.ClickCount >= 2)
            {
                if (hit.Manual) _editor.ClearLabelOffset(hit.NodeId, hit.NoteId);   // back to automatic placement
                e.Handled = true;
                return;
            }
            _dragLabel = hit;
            _dragFrom = e.GetPosition(SchemaImage) / SchemaZoom;
            e.Pointer.Capture(SchemaImage);
            e.Handled = true;
        };
        SchemaImage.PointerReleased += (_, e) =>
        {
            if (_dragLabel is not { } drag) return;
            _dragLabel = null;
            e.Pointer.Capture(null);
            _ghost.IsVisible = false;
            var d = e.GetPosition(SchemaImage) / SchemaZoom - _dragFrom;
            if (Math.Abs(d.X) < 1 && Math.Abs(d.Y) < 1) return;                       // a click, not a drag
            var moved = new SkiaSharp.SKRect(drag.Rect.Left + (float)d.X, drag.Rect.Top + (float)d.Y, drag.Rect.Right + (float)d.X, drag.Rect.Bottom + (float)d.Y);
            var (nx, ny) = drag.ToOffset(moved);
            _editor?.SetLabelOffset(drag.NodeId, drag.NoteId, nx, ny);
        };
    }

    /// <summary>Effective zoom of the schema preview (1 = one device pixel per point of the page).</summary>
    public double SchemaZoom
    {
        get
        {
            if (_schemaZoom > 0) return _schemaZoom;
            var v = SchemaScroll.Viewport;
            return v.Width > 50 && v.Height > 50 ? Math.Clamp(Math.Min(v.Width / AreiPages.W, v.Height / AreiPages.H), 0.3, 6) : 1.2;
        }
    }

    void SchemaZoomBy(double factor) { _schemaZoom = Math.Clamp(SchemaZoom * factor, 0.3, 6); RenderSchema(); }
    void SchemaFit() { _schemaZoom = 0; RenderSchema(); }

    static Size ViewportOf(ScrollViewer sv) => sv.Viewport.Width > 50 && sv.Viewport.Height > 50 ? sv.Viewport : new Size(900, 600);

    void UpdateZoomLabels()
    {
        SchemaZoomLabel.Text = $"{SchemaZoom * 100:0}%";
        DiagramZoomLabel.Text = $"{View.Zoom * 100:0}%";
        PlanZoomLabel.Text = $"{Plan.Zoom / 0.05 * 100:0}%";
    }

    /// <summary>Zooms whichever tab is showing: factor, or fit to window when <paramref name="fit"/> is set.</summary>
    void ZoomActive(double factor, bool fit = false)
    {
        switch ((Tabs.SelectedItem as TabItem)?.Header as string)
        {
            case "Schema": if (fit) SchemaFit(); else SchemaZoomBy(factor); break;
            case "Diagram": if (fit) View.Fit(ViewportOf(DiagramScroll)); else View.ZoomBy(factor); break;
            case "Floor plan": if (fit) Plan.Fit(ViewportOf(PlanScroll)); else Plan.ZoomBy(factor); break;
        }
        UpdateZoomLabels();
    }

    void WireZoom()
    {
        const double step = 1.25;
        SchemaZoomIn.Click += (_, _) => { SchemaZoomBy(step); UpdateZoomLabels(); };
        SchemaZoomOut.Click += (_, _) => { SchemaZoomBy(1 / step); UpdateZoomLabels(); };
        SchemaZoomFit.Click += (_, _) => { SchemaFit(); UpdateZoomLabels(); };
        DiagramZoomIn.Click += (_, _) => { View.ZoomBy(step); UpdateZoomLabels(); };
        DiagramZoomOut.Click += (_, _) => { View.ZoomBy(1 / step); UpdateZoomLabels(); };
        DiagramZoomFit.Click += (_, _) => { View.Fit(ViewportOf(DiagramScroll)); UpdateZoomLabels(); };
        PlanZoomIn.Click += (_, _) => { Plan.ZoomBy(step); UpdateZoomLabels(); };
        PlanZoomOut.Click += (_, _) => { Plan.ZoomBy(1 / step); UpdateZoomLabels(); };
        PlanZoomFit.Click += (_, _) => { Plan.Fit(ViewportOf(PlanScroll)); UpdateZoomLabels(); };

        // Ctrl/Cmd + wheel anywhere over a scrolled view, and trackpad pinch.
        foreach (var sv in new[] { SchemaScroll, DiagramScroll, PlanScroll })
        {
            var scroll = sv;
            scroll.AddHandler(PointerWheelChangedEvent, (_, e) =>
            {
                if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Meta)) return;
                ZoomActive(e.Delta.Y > 0 ? 1.1 : 1 / 1.1);
                e.Handled = true;
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            double pinch = 1;
            scroll.GestureRecognizers.Add(new PinchGestureRecognizer());
            scroll.AddHandler(PinchEvent, (_, e) => { ZoomActive(e.Scale / pinch); pinch = e.Scale; });
            scroll.AddHandler(PinchEndedEvent, (_, _) => pinch = 1);
        }
        UpdateZoomLabels();
    }

    List<PdfExport.PageSpec> _schemaPages = [];
    DocumentInfo? _schemaInfo;

    void RefreshSchema()
    {
        if (_editor == null) return;
        _schemaInfo = DocumentInfo.Read(_editor.Document);
        _schemaPages = PdfExport.BuildPages(DiagramReader.Read(_editor.Document), _schemaInfo, FloorPlanReader.Read(_editor.Document), PartsCheck.IsChecked == true);
        var keep = SchemaPageBox.SelectedIndex;
        _buildingDoc = true;
        SchemaPageBox.ItemsSource = _schemaPages.Select((p, i) => $"{i + 1}. {p.Type}").ToList();
        SchemaPageBox.SelectedIndex = _schemaPages.Count == 0 ? -1 : Math.Clamp(keep, 0, _schemaPages.Count - 1);
        _buildingDoc = false;
        RenderSchema();
    }

    void RenderSchema()
    {
        var i = SchemaPageBox.SelectedIndex;
        if (_buildingDoc || i < 0 || i >= _schemaPages.Count) { SchemaImage.Source = null; _schemaLabels = []; return; }
        try
        {
            var z = SchemaZoom;
            // Render at the size it is shown (with some headroom) so text stays sharp when zoomed in.
            var png = PdfExport.RenderPng(_schemaPages[i], i + 1, _schemaPages.Count, _schemaInfo, (float)Math.Clamp(z * 1.5, 1.5, 6));
            SchemaImage.Source = new Avalonia.Media.Imaging.Bitmap(new MemoryStream(png));
            SchemaImage.Width = AreiPages.W * z;
            SchemaImage.Height = AreiPages.H * z;
            _schemaLabels = PdfExport.LabelBoxes(_schemaPages[i]);
            _ghost.IsVisible = false;
            UpdateZoomLabels();
        }
        catch (Exception ex) { Status.Text = "Preview failed: " + ex.Message; }
    }

    void RefreshDocument()
    {
        if (_editor == null) return;
        _buildingDoc = true;
        var info = DocumentInfo.Read(_editor.Document);
        PaperBox.SelectedItem = info.Paper;
        SortBox.SelectedIndex = info.SortAlphabetically ? 0 : 1;
        CurrentBox.SelectedItem = DocFields.CurrentTypes.Contains(info.Current) ? info.Current : null;
        NetBox.SelectedItem = info.NetSystem;
        NetPrintCheck.IsChecked = info.PrintNetSystem;
        _buildingDoc = false;
        // Rebuild the field list only when nothing inside it has focus (avoids fighting the user's typing).
        if (DocFieldsPanel.Children.Count > 0 && DocFieldsPanel.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsFocused)) return;
        DocFieldsPanel.Children.Clear();
        string? group = null;
        foreach (var f in DocFields.All)
        {
            if (f.Group != group)
            {
                group = f.Group;
                DocFieldsPanel.Children.Add(new TextBlock { Text = group, FontWeight = Avalonia.Media.FontWeight.Bold, Margin = new Avalonia.Thickness(0, 10, 0, 0) });
            }
            var current = DocumentInfo.Get(_editor.Document, f.Path);
            var box = new TextBox { Text = current, PlaceholderText = f.Label };
            var path = f.Path;
            Hook(box, () =>
            {
                if (_editor != null && box.Text != DocumentInfo.Get(_editor.Document, path))
                    _editor.SetField(path, box.Text ?? "");
            });
            DocFieldsPanel.Children.Add(new StackPanel { Children = { new TextBlock { Text = f.Label, FontSize = 11, Opacity = 0.7 }, box } });
        }
    }

    async Task AddFigureAsync()
    {
        var page = CurrentPage();
        if (_editor == null || page == null) return;
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Add figure (PNG)",
            FileTypeFilter = [new FilePickerFileType("PNG image") { Patterns = ["*.png"] }],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
        try
        {
            var bytes = File.ReadAllBytes(path);
            using var ms = new MemoryStream(bytes);
            var bmp = new Avalonia.Media.Imaging.Bitmap(ms);
            // Fit within 900 mm on the longest side, keeping the aspect ratio.
            double k = 900.0 / Math.Max(bmp.PixelSize.Width, bmp.PixelSize.Height);
            _editor.AddFigure(page, bytes, new Pt(2000, 2000), bmp.PixelSize.Width * k, bmp.PixelSize.Height * k);
        }
        catch (Exception ex) { Status.Text = "Could not add figure: " + ex.Message; }
    }

    PlanPage? CurrentPage()
    {
        if (_editor == null) return null;
        var plan = FloorPlanReader.Read(_editor.Document);
        return plan.Pages.ElementAtOrDefault(Math.Max(0, PageBox.SelectedIndex));
    }

    void DeleteOnPlan()
    {
        if (_editor == null) return;
        if (Plan.SelectedNode is { } n) _editor.RemoveFromPlan(n);
        else if (Plan.SelectedElement is { } e) _editor.DeletePlanElement(e);
    }

    void RefreshPlan()
    {
        if (_editor == null) return;
        var plan = FloorPlanReader.Read(_editor.Document);
        var count = plan.Pages.Count;
        if (PageBox.ItemCount != count)
        {
            PageBox.ItemsSource = Enumerable.Range(1, count).Select(i => $"Page {i}").ToList();
            PageBox.SelectedIndex = count > 0 ? 0 : -1;
        }
        Plan.SetPlan(plan, Math.Max(0, PageBox.SelectedIndex));
        UpdateZoomLabels();
    }

    void ShowPlanProps()
    {
        var el = Plan.SelectedElement!;
        SelTitle.Text = el.Tag;
        AddButton.IsEnabled = false; DeleteButton.IsEnabled = false;
        void Row(string label, Control c) => Props.Children.Add(new StackPanel { Children = { new TextBlock { Text = label, FontSize = 11, Opacity = 0.7 }, c } });
        string Attr(string n) => el.Source?.Attribute(n)?.Value ?? "";

        if (el.Kind == PlanElementKind.Figure)
        {
            void Num(string label, string attr, bool positive)
            {
                var box = new TextBox { Text = Attr(attr) };
                Hook(box, () =>
                {
                    if (double.TryParse(box.Text, System.Globalization.CultureInfo.InvariantCulture, out var v) && (!positive || v > 0) && box.Text != Attr(attr))
                        _editor?.SetPlanElementAttribute(el, attr, v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                });
                Row(label, box);
            }
            Num("Width (mm)", "Breedte", true);
            Num("Height (mm)", "Hoogte", true);
            Num("Rotation (degrees)", "Hoek", false);
        }
        else
        {
            var width = new TextBox { Text = Attr("Breedte") is { Length: > 0 } w ? w : FloorPlanReader.DefaultWallThickness.ToString() };
            Hook(width, () =>
            {
                if (double.TryParse(width.Text, System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0 && width.Text != Attr("Breedte"))
                    _editor?.SetPlanElementAttribute(el, "Breedte", v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            });
            Row(el.Kind == PlanElementKind.Wall ? "Wall thickness (mm)" : el.Kind == PlanElementKind.Stairs ? "Stair width (mm)" : "Thickness (mm)", width);
        }
        if (el.Kind == PlanElementKind.Door)
        {
            var type = new ComboBox { ItemsSource = new[] { "RechtsDraaiend", "LinksDraaiend", "Gat" }, SelectedItem = Attr("Type"), Width = 200 };
            type.SelectionChanged += (_, _) =>
            {
                if (type.SelectedItem is string t && t != Attr("Type")) _editor?.SetPlanElementAttribute(el, "Type", t);
            };
            Row("Door type", type);
            var mirror = new CheckBox { Content = "Mirrored", IsChecked = Attr("Gespiegeld") == "Ja" };
            mirror.IsCheckedChanged += (_, _) =>
            {
                var v = mirror.IsChecked == true ? "Ja" : "Nee";
                if (v != Attr("Gespiegeld")) _editor?.SetPlanElementAttribute(el, "Gespiegeld", v);
            };
            Props.Children.Add(mirror);
        }
    }

    void ShowProps()
    {
        Props.Children.Clear();
        if (_planMode && Plan.SelectedElement != null) { ShowPlanProps(); return; }
        var node = _selected == null ? null : _placed.FirstOrDefault(p => p.Node.Id == _selected)?.Node;
        AddButton.IsEnabled = node != null;
        CopyButton.IsEnabled = node != null && node.Kind != "StartNode";
        PasteButton.IsEnabled = node != null && _clipboardXml != null;
        FavSaveButton.IsEnabled = node != null && node.Kind != "StartNode" && !string.IsNullOrWhiteSpace(FavName.Text);
        FavInsertButton.IsEnabled = FavDeleteButton.IsEnabled = node != null && FavBox.SelectedItem != null;
        DeleteButton.IsEnabled = node != null && node.Kind != "StartNode";
        if (node == null) { SelTitle.Text = "No selection"; return; }
        SelTitle.Text = node.DisplayName;
        foreach (var (key, val) in node.Attributes.Where(a => a.Key != "Id"))
        {
            var box = new TextBox { Text = val };
            var nodeId = node.Id;
            void Commit()
            {
                // Compare with the document's current value so repeated commits never add duplicate undo steps.
                if (_editor?.Find(nodeId) is { } el && box.Text != (el.Attribute(key)?.Value ?? ""))
                    _editor.SetAttribute(nodeId, key, box.Text);
            }
            Hook(box, Commit);
            Props.Children.Add(new StackPanel
            {
                Orientation = Orientation.Vertical,
                Children = { new TextBlock { Text = key, FontSize = 11, Opacity = 0.7 }, box },
            });
        }
    }

    void CopySelected()
    {
        if (_editor == null || _selected == null) return;
        _clipboardXml = _editor.CopySubtree(_selected);
        Status.Text = "Copied.";
        PasteButton.IsEnabled = true;
    }

    void PasteIntoSelected()
    {
        if (_editor == null || _selected == null || _clipboardXml == null) return;
        try { _selected = _editor.PasteSubtree(_selected, _clipboardXml); }
        catch (InvalidOperationException ex) { Status.Text = ex.Message; }
    }

    void RefreshFavorites()
    {
        var names = Favorites.Load().Select(f => f.Name).ToList();
        var keep = FavBox.SelectedItem as string;
        FavBox.ItemsSource = names;
        FavBox.SelectedItem = keep != null && names.Contains(keep) ? keep : null;
    }

    void SaveFavorite()
    {
        if (_editor == null || _selected == null || string.IsNullOrWhiteSpace(FavName.Text)) return;
        Favorites.Add(FavName.Text.Trim(), _editor.CopySubtree(_selected));
        FavName.Text = "";
        RefreshFavorites();
        Status.Text = "Favorite saved.";
    }

    void InsertFavorite()
    {
        if (_editor == null || _selected == null || FavBox.SelectedItem is not string name) return;
        var fav = Favorites.Load().FirstOrDefault(f => f.Name == name);
        if (fav == null) return;
        try { _selected = _editor.PasteSubtree(_selected, fav.Xml); }
        catch (InvalidOperationException ex) { Status.Text = ex.Message; }
    }

    void RemoveFavorite()
    {
        if (FavBox.SelectedItem is not string name) return;
        Favorites.Remove(name);
        RefreshFavorites();
    }

    void AddChild()
    {
        if (_editor == null || _selected == null || KindBox.SelectedItem is not string kind) return;
        _selected = _editor.AddChild(_selected, kind);
        Refresh();
    }

    void DeleteSelected()
    {
        if (_editor == null || _selected == null) return;
        var node = _placed.FirstOrDefault(p => p.Node.Id == _selected);
        _selected = node?.Parent?.Node.Id;
        _editor.Delete(node!.Node.Id);
    }

    async Task CloseAfterConfirmAsync()
    {
        if (await ConfirmCanLeaveAsync()) { _forceClose = true; Close(); }
    }

    async Task OpenRecentAsync(string file)
    {
        if (await ConfirmCanLeaveAsync()) Load(file);
        else { _loadingRecent = true; RecentBox.SelectedItem = null; _loadingRecent = false; }
    }

    /// <summary>Saves to the current path (asking for one for a new document). False when the user backed out.</summary>
    async Task<bool> SaveAsync()
    {
        if (_editor == null) return false;
        if (_path == null) return await SaveAsAsync();
        // Keep a backup of the file as it was before the first overwrite.
        var bak = _path + ".bak";
        if (File.Exists(_path) && !File.Exists(bak)) File.Copy(_path, bak);
        _editor.Save(_path);
        _recent.Add(_path);
        RefreshRecent();
        Refresh();
        return true;
    }

    /// <summary>Saves under a new name. Pass a path to skip the file picker (used by tests).</summary>
    public async Task<bool> SaveAsAsync(string? path = null)
    {
        if (_editor == null) return false;
        if (path == null)
        {
            var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                DefaultExtension = "draad",
                SuggestedFileName = _path == null ? "new.draad" : Path.GetFileNameWithoutExtension(_path) + ".draad",
            });
            if (f?.TryGetLocalPath() is not { } chosen) return false;
            path = chosen;
        }
        _editor.Save(path);
        _path = path;
        _recent.Add(path);
        RefreshRecent();
        Refresh();
        return true;
    }

    async Task ExportAsync(string ext, Action<string> write)
    {
        if (_editor == null) return;
        var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { DefaultExtension = ext, SuggestedFileName = (_path == null ? "untitled" : Path.GetFileNameWithoutExtension(_path)) + "." + ext });
        if (f?.TryGetLocalPath() is not { } p) return;
        try { write(p); Status.Text = "Exported " + Path.GetFileName(p); }
        catch (Exception ex) { Status.Text = "Export failed: " + ex.Message; }
    }

    async Task ExportSvgAsync()
    {
        var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { DefaultExtension = "svg", SuggestedFileName = "diagram.svg" });
        if (f?.TryGetLocalPath() is { } p) File.WriteAllText(p, SvgExport.Render(_placed));
    }
}
