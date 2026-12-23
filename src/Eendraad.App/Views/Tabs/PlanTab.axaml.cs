using Eendraad.Core.Rendering.Symbols;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Platform.Storage;
using Eendraad.App.Controls;
using Eendraad.Core.Rendering.Plan;

namespace Eendraad.App.Views.Tabs;

/// <summary>The floor plan: drawing tools, placing and moving symbols, figures and pages.</summary>
public partial class PlanTab : UserControl, IZoomTab
{
    DocumentSession _session = null!;

    /// <summary>Where the shell puts the favorites while this tab shows, under the palette.</summary>
    public Panel FavoritesSlot => FavoritesHost;

    public PlanTab() => InitializeComponent();

    DraadEditor? Editor => _session.Editor;

    /// <summary>The plan control (for tests).</summary>
    public FloorPlanView Canvas => Plan;

    public PlanNode? SelectedNode => Plan.SelectedNode;
    public PlanElement? SelectedElement => Plan.SelectedElement;

    /// <summary>The selection on the plan changed (a node, a wall, a door ...).</summary>
    public event Action? SelectionChanged;

    public void Bind(DocumentSession session)
    {
        _session = session;
        Plan.SelectionChanged += () => { SelectionChanged?.Invoke(); UpdateSelectionButtons(); OnPlanSelectionChanged(); };
        Plan.NodeSelected += id => { if (_session.SelectedNodeId != id) _session.Select(id); };
        PageBox.SelectionChanged += (_, _) => Refresh();
        BuildPalette();
        SetTool(FloorPlanView.PlanTool.Select);
        UpdateSelectionButtons();
        Plan.PaletteDropped += OnPaletteDropped;
        Plan.CalibrationPicked += OnCalibrationPicked;

        Plan.NodeMoved += (id, x, y) => Editor?.MovePlanNode(id, x, y);
        Plan.LabelMoved += (label, x, y) => Editor?.SetPlanLabelOffset(label.Node, label.Kind, x, y);
        Plan.LabelReset += label => Editor?.ClearPlanLabelOffset(label.Node, label.Kind);
        Plan.FigureMoved += (f, x, y) => Editor?.MoveFigure(f, x, y);
        Plan.FigureResized += (f, w, h, x, y) => Editor?.ResizeFigure(f, w, h, x, y);
        Plan.ElementDrawn += (kind, a, b) =>
        {
            var page = CurrentPage();
            if (Editor != null && page != null) Editor.AddPlanElement(page, kind, a, b);
        };

        AddPageButton.Click += (_, _) => Editor?.AddPlanPage();
        DelPageButton.Click += (_, _) =>
        {
            var page = CurrentPage();
            if (Editor == null || page == null) return;
            try { Editor.DeletePlanPage(page); PageBox.SelectedIndex = 0; }
            catch (InvalidOperationException ex) { _session.Say(ex.Message); }
        };
        RotateButton.Click += (_, _) =>
        {
            if (Editor == null) return;
            if (Plan.SelectedNode is { } n) Editor.RotatePlanNode(n, n.RotationRad + Math.PI / 2);
            else if (Plan.SelectedElement is { Kind: PlanElementKind.Figure } fig)
                Editor.SetPlanElementAttribute(fig, "Hoek", ((fig.AngleDeg + 90) % 360).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        };
        PlanDeleteButton.Click += (_, _) => DeleteSelected();
        FigureButton.Click += async (_, _) => await AddFigureAsync();

        PlanZoomIn.Click += (_, _) => ZoomBy(ZoomSupport.Step);
        PlanZoomOut.Click += (_, _) => ZoomBy(1 / ZoomSupport.Step);
        PlanZoomFit.Click += (_, _) => Fit();
        ZoomSupport.WireWheelAndPinch(PlanScroll, ZoomBy, (p, t) => Plan.IsEmptyAt(p, t));
        UpdateLabel();
    }

    public void ZoomBy(double factor) { Plan.ZoomBy(factor); UpdateLabel(); }
    public void Fit() { Plan.Fit(ZoomSupport.ViewportOf(PlanScroll)); UpdateLabel(); }
    void UpdateLabel() => PlanZoomLabel.Text = $"{Plan.Zoom / 0.05 * 100:0}%";

    // ---------------------------------------------------------------- palette

    /// <summary>Rebuilds the palette (names and tooltips) after the language changed.</summary>
    public void Relocalize() { BuildPalette(); SetTool(Plan.Tool); Refresh(); }

    StackPanel? _unplaced;
    readonly Dictionary<FloorPlanView.PlanTool, ToggleButton> _toolButtons = new();

    /// <summary>Chooses what dragging on the plan does; the palette shows the active tool and the hint says what to do.</summary>
    public void SetTool(FloorPlanView.PlanTool tool)
    {
        Plan.Tool = tool;
        foreach (var (t, button) in _toolButtons) button.IsChecked = t == tool;
        PlanHint.Text = tool switch
        {
            FloorPlanView.PlanTool.Wall => Loc.T("Drag on the plan to draw a wall"),
            FloorPlanView.PlanTool.Window => Loc.T("Drag on the plan to draw a window"),
            FloorPlanView.PlanTool.Door => Loc.T("Drag on the plan to draw a door"),
            FloorPlanView.PlanTool.Stairs => Loc.T("Drag on the plan to draw stairs"),
            FloorPlanView.PlanTool.Calibrate => Loc.T("Click two points whose real distance you know"),
            _ => Loc.T("Drag to move; drag empty space to pan"),
        };
        if (_scaleButton != null) _scaleButton.IsChecked = tool == FloorPlanView.PlanTool.Calibrate;
        if (tool != FloorPlanView.PlanTool.Calibrate) { Plan.ClearCalibration(); if (_scalePanel != null) _scalePanel.IsVisible = false; }
    }

    /// <summary>Rotate and delete only make sense with something selected.</summary>
    void UpdateSelectionButtons()
    {
        RotateButton.IsEnabled = Plan.SelectedNode != null || Plan.SelectedElement is { Kind: PlanElementKind.Figure };
        PlanDeleteButton.IsEnabled = Plan.SelectedNode != null || Plan.SelectedElement != null;
    }

    void BuildPalette()
    {
        Palette.Children.Clear();

        // drawing tools
        var tools = new WrapPanel();
        _toolButtons.Clear();
        foreach (var tool in Enum.GetValues<FloorPlanView.PlanTool>().Where(t => t != FloorPlanView.PlanTool.Calibrate))     // "set scale" lives with the background
        {
            var t = tool;
            var b = new ToggleButton { Name = "Tool_" + t, Content = Loc.T(t.ToString()), Margin = new Avalonia.Thickness(0, 0, 4, 4), IsChecked = Plan.Tool == t };
            b.Click += (_, _) => SetTool(t);
            _toolButtons[t] = b;
            tools.Children.Add(b);
        }
        Palette.Children.Add(PaletteBuilder.Group(Loc.T("Draw"), tools, open: true));

        // plan first: create symbols straight on the plan, on a chosen circuit
        _circuitHost = new StackPanel { Spacing = 6 };
        _circuitHost.Children.Add(BuildCircuitChooser());
        foreach (var category in SymbolCategories.Order)
        {
            var wrap = new WrapPanel();
            foreach (var variant in SymbolGallery.All.Select((v, i) => (v, i)).Where(x => SymbolCategories.Of(x.v) == category))
            {
                var (v, index) = variant;
                var button = PaletteBuilder.PictureButton("PlanSym_" + index, Loc.T(v.Title) + " — " + Loc.T("click to place, or drag onto the plan"), SymbolGallery.Thumbnail(v), 70, 38, () => PlaceSymbol(v, null), Loc.T(v.Title));
                PaletteBuilder.EnableDrag(button, PaletteBuilder.SymbolPrefix + index);
                wrap.Children.Add(button);
            }
            _circuitHost.Children.Add(PaletteBuilder.Group(SymbolCategories.Title(category), wrap, open: category is "Sockets" or "Switches" or "Lights"));
        }
        Palette.Children.Add(PaletteBuilder.Group(Loc.T("Draw the installation"), _circuitHost, open: true));

        // symbols that belong on the plan but are not on this page yet
        _unplaced = new StackPanel { Spacing = 2 };
        Palette.Children.Add(PaletteBuilder.Group(Loc.T("Not on plan yet"), _unplaced, open: true));

        // an architect's plan (or a photo) to draw over
        _background = new StackPanel { Spacing = 6 };
        Palette.Children.Add(PaletteBuilder.Group(Loc.T("Background"), _background, open: true));

        // furniture and fixtures
        foreach (var category in FurnitureLibrary.Categories)
        {
            var wrap = new WrapPanel();
            foreach (var item in FurnitureLibrary.All.Where(i => i.Category == category))
            {
                var it = item;
                var button = PaletteBuilder.PictureButton("Furn_" + it.Id, Loc.T("{0} ({1} x {2} cm): click to add, or drag onto the plan", Loc.T(it.Name), $"{it.WidthMm / 10:0}", $"{it.HeightMm / 10:0}"),
                    FurnitureLibrary.Thumbnail(it, 76, 60), 70, 54, () => AddFurniture(it));
                PaletteBuilder.EnableDrag(button, PaletteBuilder.FurniturePrefix + it.Id);
                wrap.Children.Add(button);
            }
            Palette.Children.Add(PaletteBuilder.Group(Loc.T(category), wrap, open: category == "Living"));
        }
    }

    // ---------------------------------------------------------------- plan first: symbols created on the plan, on a circuit

    StackPanel? _circuitHost, _newCircuitPanel;
    ComboBox? _circuitBox;
    TextBlock? _circuitHint;
    CheckBox? _chainCheck;
    string? _activeCircuit;                                  // id of the circuit breaker that new symbols are added to
    bool _fillingCircuits;

    Control BuildCircuitChooser()
    {
        _circuitBox = new ComboBox { Name = "PlanCircuitBox", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        _circuitBox.SelectionChanged += (_, _) =>
        {
            if (_fillingCircuits || _circuitBox.SelectedItem is not ChoiceItem c) return;
            _activeCircuit = c.Value;
            if (_chainCheck != null) _chainCheck.IsChecked = false;           // choosing a circuit yourself means: start a new point there
        };
        _circuitHint = new TextBlock { Opacity = 0.65, FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        _chainCheck = new CheckBox { Name = "PlanChainCheck", Content = Loc.T("Connect after the selected symbol"), IsEnabled = false };
        ToolTip.SetTip(_chainCheck, Loc.T("The new symbol joins the selected one on the same point, for example a light after its switch."));

        var name = new TextBox { Name = "PlanCircuitName" };
        var preset = new ComboBox { Name = "PlanCircuitPreset", ItemsSource = CircuitPresets.Labels, SelectedIndex = 1, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        var add = new Button { Name = "PlanCircuitAdd", Content = Loc.T("Add") };
        var cancel = new Button { Name = "PlanCircuitCancel", Content = Loc.T("Cancel") };
        _newCircuitPanel = new StackPanel
        {
            Spacing = 4, IsVisible = false,
            Children =
            {
                PropertyEditors.Labelled(Loc.T("Circuit name"), name), PropertyEditors.Labelled(Loc.T("Type"), preset),
                new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6, Children = { add, cancel } },
            },
        };
        var newButton = new Button { Name = "PlanNewCircuitButton", Content = Loc.T("New circuit"), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        newButton.Click += (_, _) => { _newCircuitPanel.IsVisible = !_newCircuitPanel.IsVisible; name.Focus(); };
        cancel.Click += (_, _) => _newCircuitPanel.IsVisible = false;
        add.Click += (_, _) =>
        {
            if (Editor == null) return;
            var amps = CircuitPresets.AmpsAt(preset.SelectedIndex);
            _activeCircuit = Editor.AddCircuit(string.IsNullOrWhiteSpace(name.Text) ? NextCircuitName() : name.Text.Trim(), amps);
            name.Text = ""; _newCircuitPanel.IsVisible = false;
        };

        return new StackPanel
        {
            Spacing = 6,
            Children = { PropertyEditors.Labelled(Loc.T("Place on circuit"), _circuitBox), _circuitHint, _chainCheck, newButton, _newCircuitPanel },
        };
    }

    /// <summary>The circuits of the installation, for the chooser (letter and name).</summary>
    IReadOnlyList<(string BreakerId, string Letter, string Name)> Circuits()
    {
        if (Editor == null) return [];
        var info = DocumentInfo.Read(Editor.Document);
        return AreiBuilder.Build(DiagramReader.Read(Editor.Document), info.Poles).Circuits.Select(c => (c.Breaker.Id, c.Letter, c.Name)).ToList();
    }

    string NextCircuitName() => Editor == null ? "Kring 1" : CircuitPresets.NextName(Editor);

    void RefreshCircuits()
    {
        if (_circuitBox == null) return;
        var circuits = Circuits();
        _fillingCircuits = true;
        var items = circuits.Select(c => new ChoiceItem(c.BreakerId, $"{c.Letter}  {c.Name}")).ToList();
        _circuitBox.ItemsSource = items;
        var chosen = items.FirstOrDefault(i => i.Value == _activeCircuit) ?? items.FirstOrDefault();
        _circuitBox.SelectedItem = chosen;
        _activeCircuit = chosen?.Value;
        _fillingCircuits = false;
        if (_circuitHint != null)
            _circuitHint.Text = circuits.Count == 0 ? Loc.T("No circuit yet: the first symbol you place creates one.") : Loc.T("A symbol you place is added to this circuit and appears in the schema.");
    }

    /// <summary>
    /// Creates a symbol on the chosen circuit (a first circuit is made when there is none) and puts it on the plan, as one undo step.
    /// <paramref name="at"/> null means the middle of the plan.
    /// </summary>
    void PlaceSymbol(SymbolVariant variant, Pt? at)
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        var newId = "";
        var attributes = new Dictionary<string, string>(variant.Attributes);
        var where = at ?? ViewCenter(page);
        // "connect after the selected symbol": it joins that symbol's point (a light after its switch) instead of starting a new one
        var after = _chainCheck?.IsChecked == true && Plan.SelectedNode is { } selected && Editor.Find(selected.NodeId) != null ? selected.NodeId : null;
        Editor.Batch(() =>
        {
            if (after != null) { newId = Editor.PlaceNewSymbolAfter(page, after, variant.Kind, attributes, where); return; }
            var breaker = _activeCircuit != null && Editor.Find(_activeCircuit) != null ? _activeCircuit : Circuits().FirstOrDefault().BreakerId;
            breaker ??= Editor.AddCircuit(NextCircuitName(), variant.Kind == "Contactdoos" ? 20 : 16);
            _activeCircuit = breaker;
            newId = Editor.PlaceNewSymbol(page, breaker, variant.Kind, attributes, where);
        });
        Plan.SelectedNodeId = newId;
        _session.Select(newId);                              // its properties are shown in the side panel
        OnPlanSelectionChanged();
    }

    /// <summary>
    /// A symbol was selected on the plan: new symbols go to its circuit from now on, and "connect after the selected symbol" becomes
    /// available (and is on for a switch, the usual case).
    /// </summary>
    void OnPlanSelectionChanged()
    {
        if (Editor == null || _chainCheck == null) return;
        var id = Plan.SelectedNode?.NodeId;
        _chainCheck.IsEnabled = id != null;
        _chainCheck.IsChecked = id != null && Editor.Find(id)?.Name.LocalName == "Schakelaar";
        if (id != null && Editor.CircuitOf(id) is { } breaker && breaker != _activeCircuit)
        {
            _activeCircuit = breaker;
            RefreshCircuits();
        }
    }

    // ---------------------------------------------------------------- background (an architect's plan to draw over)

    StackPanel? _background, _scalePanel;
    ToggleButton? _scaleButton;
    Pt _calA, _calB;

    PlanElement? Background(PlanPage? page) => page?.Elements.FirstOrDefault(e => e.IsBackground);

    void RefreshBackground(PlanPage? page)
    {
        if (_background == null) return;
        _background.Children.Clear();
        _scaleButton = null; _scalePanel = null;
        var bg = Background(page);

        var import = new Button { Name = "BgImportButton", Content = Loc.T(bg == null ? "Import image…" : "Replace image…"), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        import.Click += async (_, _) => await ImportBackgroundAsync();
        _background.Children.Add(import);
        if (bg == null)
        {
            _background.Children.Add(new TextBlock { Text = Loc.T("Import a picture or PDF of the building, set its scale, then draw over it."), TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.65, FontSize = 12 });
            return;
        }

        // how much of the picture shows through, and whether it can be selected by accident
        _background.Children.Add(PropertyEditors.Labelled(Loc.T("Opacity"), BuildOpacitySlider(bg)));
        var locked = new CheckBox { Name = "BgLocked", Content = Loc.T("Locked"), IsChecked = bg.IsLocked };
        locked.IsCheckedChanged += (_, _) =>
        {
            if (Background(CurrentPage()) is { } current && (locked.IsChecked == true) != current.IsLocked)
                Editor?.SetPlanElementAttribute(current, "Vergrendeld", locked.IsChecked == true ? "Ja" : "Nee");
        };
        _background.Children.Add(locked);

        // the scale: click two points whose distance is known, then type it
        _scaleButton = new ToggleButton { Name = "BgScaleButton", Content = Loc.T("Set scale"), IsChecked = Plan.Tool == FloorPlanView.PlanTool.Calibrate };
        _scaleButton.Click += (_, _) => SetTool(_scaleButton!.IsChecked == true ? FloorPlanView.PlanTool.Calibrate : FloorPlanView.PlanTool.Select);
        _background.Children.Add(_scaleButton);

        var distance = new TextBox { Name = "BgDistance", PlaceholderText = "0,0" };
        var apply = new Button { Name = "BgApply", Content = Loc.T("Apply") };
        var cancel = new Button { Name = "BgCancel", Content = Loc.T("Cancel") };
        apply.Click += (_, _) => ApplyScale(distance.Text);
        distance.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { ApplyScale(distance.Text); e.Handled = true; } };
        cancel.Click += (_, _) => { Plan.ClearCalibration(); _scalePanel!.IsVisible = false; };
        _scalePanel = new StackPanel
        {
            Name = "BgScalePanel", Spacing = 4, IsVisible = false,
            Children =
            {
                new TextBlock { Text = Loc.T("Distance between the two points (m)"), TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 },
                distance,
                new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6, Children = { apply, cancel } },
            },
        };
        _background.Children.Add(_scalePanel);

        var remove = new Button { Name = "BgRemove", Content = Loc.T("Remove background") };
        remove.Click += (_, _) => { if (Background(CurrentPage()) is { } current) Editor?.DeletePlanElement(current); };
        _background.Children.Add(remove);
        _background.Children.Add(new TextBlock { Text = Loc.T("The background is not printed."), Opacity = 0.65, FontSize = 12 });
    }

    Slider BuildOpacitySlider(PlanElement bg)
    {
        var slider = new Slider { Name = "BgOpacity", Minimum = 10, Maximum = 100, Value = Math.Round(bg.Opacity * 100) };
        // one undo step per drag, not one per pixel: the value is stored when the pointer is released
        slider.PointerCaptureLost += (_, _) => SetBackgroundOpacity(slider.Value);
        slider.KeyUp += (_, _) => SetBackgroundOpacity(slider.Value);
        return slider;
    }

    /// <summary>How much of the background shows (10 to 100 percent).</summary>
    public void SetBackgroundOpacity(double percent)
    {
        if (Background(CurrentPage()) is not { } bg || Editor == null) return;
        var value = Math.Clamp(Math.Round(percent), 10, 100);
        if (Math.Abs(value - Math.Round(bg.Opacity * 100)) >= 1)
            Editor.SetPlanElementAttribute(bg, "Dekking", value.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
    }

    async Task ImportBackgroundAsync()
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        var bytes = await PickImageAsync(Loc.T("Import background"), includePdf: true);
        if (bytes != null) await ImportBackgroundAsync(bytes);
    }

    /// <summary>Sets the picture (PNG, JPG, or the first page of a PDF) as the background of the current page, replacing an earlier one.</summary>
    public async Task ImportBackgroundAsync(byte[] bytes)
    {
        var page = CurrentPage();
        if (Editor is not { } editor || page == null) return;
        try
        {
            if (PdfImport.IsPdf(bytes))
            {
                try { bytes = await PdfImport.ToImageAsync(bytes); }
                catch (NotSupportedException) { _session.Say(Loc.T("PDF import is not available here: save the plan as PNG or JPG first.")); return; }
            }
            editor.AddBackgroundImage(page, bytes);      // replaces an earlier one, in one undo step
            _session.Say(Loc.T("Background added. Set its scale next."));
        }
        catch (Exception ex) { _session.Say(Loc.T("Could not import image: {0}", ex.Message)); }
    }

    /// <summary>Lets the user pick a PNG or JPG and returns its bytes (a stream is used, so it also works where there are no file paths).</summary>
    async Task<byte[]?> PickImageAsync(string title, bool includePdf = false)
    {
        var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            FileTypeFilter = [new FilePickerFileType(Loc.T(includePdf ? "Images and PDF" : "Images")) { Patterns = includePdf ? ["*.png", "*.jpg", "*.jpeg", "*.pdf"] : ["*.png", "*.jpg", "*.jpeg"] }],
        });
        if (files.Count == 0) return null;
        await using var stream = await files[0].OpenReadAsync();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return memory.ToArray();
    }

    void OnCalibrationPicked(Pt a, Pt b)
    {
        _calA = a; _calB = b;
        if (_scalePanel == null) return;
        _scalePanel.IsVisible = true;
        _scalePanel.Children.OfType<TextBox>().FirstOrDefault()?.Focus();
    }

    /// <summary>Sets the scale of the background from the distance (in metres) between the two points that were clicked.</summary>
    public void ApplyScale(string? metres)
    {
        if (Background(CurrentPage()) is not { } bg || Editor == null) return;
        if (!double.TryParse((metres ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var m) || m <= 0)
        {
            _session.Say(Loc.T("Type the distance in metres, for example 4,5"));
            return;
        }
        try
        {
            Editor.CalibrateFigure(bg, _calA, _calB, m * 1000);
            SetTool(FloorPlanView.PlanTool.Select);
            _session.Say(Loc.T("Scale set."));
        }
        catch (ArgumentException ex) { _session.Say(ex.Message); }
    }

    /// <summary>Adds a library item to the middle of what is currently on the plan page.</summary>
    public void AddFurniture(FurnitureItem item)
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        Editor.AddFurniture(page, item, ViewCenter(page));
    }

    /// <summary>A palette item was dropped on the plan: furniture is added, an electrical symbol is placed, centred on the drop point.</summary>
    void OnPaletteDropped(string payload, Pt at)
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        if (payload.StartsWith(PaletteBuilder.FurniturePrefix) && FurnitureLibrary.Find(payload[PaletteBuilder.FurniturePrefix.Length..]) is { } item)
            Editor.AddFurniture(page, item, at);
        else if (payload.StartsWith(PaletteBuilder.SymbolPrefix) && int.TryParse(payload[PaletteBuilder.SymbolPrefix.Length..], out var symbolIndex) && symbolIndex >= 0 && symbolIndex < SymbolGallery.All.Count)
            PlaceSymbol(SymbolGallery.All[symbolIndex], at);
        else if (payload.StartsWith(PaletteBuilder.NodePrefix))
        {
            var id = payload[PaletteBuilder.NodePrefix.Length..];
            if (!page.Nodes.Any(n => n.NodeId == id)) Editor.PlaceNodeOnPlan(page, id, at.X, at.Y);
        }
    }

    static Pt ViewCenter(PlanPage page) =>
        PlanGeometry.For(page) is { } v ? new Pt((v.X0 + v.X1) / 2, (v.Y0 + v.Y1) / 2) : new Pt(2000, 2000);

    static readonly HashSet<string> PlanKinds = ["Contactdoos", "Schakelaar", "Lichtpunt", "Toestel", "Motor", "Zonnepaneel", "Omvormer", "DomoticaModule", "Nota"];

    void RefreshUnplaced(FloorPlan plan, PlanPage? page)
    {
        if (_unplaced == null) return;
        _unplaced.Children.Clear();
        if (Editor == null || page == null) return;
        var onPlan = plan.Pages.SelectMany(p => p.Nodes).Select(n => n.NodeId).ToHashSet();
        var all = new List<DiagramNode>();
        // notes hanging on a symbol are its label text, not something to put on the plan
        void Walk(DiagramNode n) { all.Add(n); foreach (var c in n.Children) Walk(c); foreach (var c in n.Satellites.Where(x => x.Kind != "Nota")) Walk(c); }
        foreach (var r in DiagramReader.Read(Editor.Document)) Walk(r);
        var free = all.Where(n => PlanKinds.Contains(n.Kind) && !onPlan.Contains(n.Id)).Take(60).ToList();
        if (free.Count == 0) { _unplaced.Children.Add(new TextBlock { Text = Loc.T("Everything is on the plan."), Opacity = 0.6, FontSize = 11 }); return; }
        foreach (var n in free)
        {
            var node = n;
            var text = node.Attributes.TryGetValue("Tekst", out var t) && t.Length > 0 ? $"{node.DisplayName}: {t}" : node.DisplayName;
            var b = new Button { Name = "Place_" + node.Id, Content = text, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, FontSize = 12 };
            b.Click += (_, _) => { if (CurrentPage() is { } pg) { Editor?.PlaceNodeOnPlan(pg, node.Id, ViewCenter(pg).X, ViewCenter(pg).Y); } };
            PaletteBuilder.EnableDrag(b, PaletteBuilder.NodePrefix + node.Id);
            _unplaced.Children.Add(b);
        }
    }

    public PlanPage? CurrentPage()
    {
        if (Editor == null) return null;
        return FloorPlanReader.Read(Editor.Document).Pages.ElementAtOrDefault(Math.Max(0, PageBox.SelectedIndex));
    }

    public bool PointerIsOver => Plan.IsPointerOver;

    /// <summary>Deletes the selected symbol (removes it from the plan only) or wall/door/window/stairs/figure.</summary>
    public void DeleteSelected()
    {
        if (Editor == null) return;
        if (Plan.SelectedNode is { } n) Editor.RemoveFromPlan(n);
        else if (Plan.SelectedElement is { } e) Editor.DeletePlanElement(e);
    }

    public void Refresh()
    {
        if (Editor is not { } editor) return;
        var plan = FloorPlanReader.Read(editor.Document);
        var count = plan.Pages.Count;
        if (PageBox.ItemCount != count)
        {
            PageBox.ItemsSource = Enumerable.Range(1, count).Select(i => Loc.T("Page {0}", i)).ToList();
            PageBox.SelectedIndex = count > 0 ? 0 : -1;
        }
        var index = Math.Max(0, PageBox.SelectedIndex);
        Plan.SetPlan(plan, index);
        UpdateSelectionButtons();
        RefreshUnplaced(plan, plan.Pages.ElementAtOrDefault(index));
        RefreshBackground(plan.Pages.ElementAtOrDefault(index));
        RefreshCircuits();

        // labels come from the same layout the printout uses
        var info = DocumentInfo.Read(editor.Document);
        var roots = DiagramReader.Read(editor.Document);
        if (plan.Pages.ElementAtOrDefault(index) is { } page && PlanGeometry.For(page) is { } view)
            Plan.SetLabels(PlanLabelLayout.Compute(page, AreiBuilder.Build(roots, info.Poles), PlanRenderer.IndexById(roots)), view.Scale);
        else Plan.SetLabels([], 0.05f);
        UpdateLabel();
    }

    async Task AddFigureAsync()
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        var bytes = await PickImageAsync(Loc.T("Add figure (PNG)"));
        if (bytes != null) AddFigure(bytes);
    }

    /// <summary>Adds a picture (PNG or JPG) as a figure on the current page, processed like a background.</summary>
    public void AddFigure(byte[] image)
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        try
        {
            var (png, w, h) = PlanImages.Prepare(image);
            // Fit within 900 mm on the longest side, keeping the aspect ratio.
            double k = 900.0 / Math.Max(w, h);
            Editor.AddFigure(page, png, new Pt(2000, 2000), w * k, h * k);
        }
        catch (Exception ex) { _session.Say(Loc.T("Could not add figure: {0}", ex.Message)); }
    }
}
