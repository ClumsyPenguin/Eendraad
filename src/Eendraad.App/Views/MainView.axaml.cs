using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Eendraad.App.Dialogs;
using Eendraad.App.Views.Import;
using Eendraad.App.Views.Tabs;
using Eendraad.Core.Import;
using Eendraad.Core.Rendering.Schema;

namespace Eendraad.App.Views;

/// <summary>
/// The shell: toolbar, tabs and the side panel. It owns no document logic (that is the <see cref="DocumentSession"/>)
/// and no drawing (that is in the tabs); it connects them and refreshes everything in a fixed order.
/// </summary>
public partial class MainView : UserControl
{
    readonly DocumentSession _session = new();
    readonly EditCommits _commits = new();
    bool _loadingRecent;

    public MainView()
    {
        InitializeComponent();
        _session.Prompts = new ViewPrompts(this, AskInViewAsync);

        SchemaTabView.Bind(_session, () => DocumentTabView.IncludePartsList);
        ListsTabView.Bind(_session, () => DocumentTabView.IncludePartsList);
        PlanTabView.Bind(_session);
        DocumentTabView.Bind(_session, _commits);
        SidePanel.Bind(_session, _commits, PlanTabView);
        SchemaTabView.PaletteSlot.Content = SidePanel.LeftPanel;     // inside the tab, where the floor plan has its palette
        SizeChanged += (_, e) => SidePanel.SetWindowWidth(e.NewSize.Width);
        Tabs.SelectionChanged += (_, e) => { if (ReferenceEquals(e.Source, Tabs)) UpdateTabContext(); };
        ChecksTabView.FindingActivated += JumpTo;
        UpdateTabContext();
        SettingsButton.Flyout = BuildSettingsFlyout();
        Loc.Changed += OnLanguageChanged;
        DetachedFromVisualTree += (_, _) => Loc.Changed -= OnLanguageChanged;
        AttachedToVisualTree += (_, _) => { Loc.Changed -= OnLanguageChanged; Loc.Changed += OnLanguageChanged; };
        Translator.Apply(this);

        _session.Changed += RefreshAll;
        _session.SelectionChanged += () => { SchemaTabView.ShowSelection(); SidePanel.Refresh(); SidePanel.SyncStructureSelection(); };
        _session.RecentChanged += RefreshRecent;
        _session.FavoritesChanged += SidePanel.RefreshFavorites;
        _session.Notice += message => Status.Text = message;
        DocumentTabView.PartsListToggled += () => { SchemaTabView.Refresh(); ListsTabView.Refresh(); };     // it changes the page count of both

        WireToolbar();
        WireWindowBehaviour();
        RefreshRecent();
    }

    // ------------------------------------------------------------------ members used by tests and the command line

    /// <summary>Opens a document; used by the command line and by UI tests.</summary>
    public void OpenFile(string path) => _session.Load(path);

    /// <summary>The editor behind the open document (null when nothing is open).</summary>
    public DraadEditor? Editor => _session.Editor;

    /// <summary>Asks what to do with unsaved changes; tests replace this so no dialog is shown.</summary>
    public Func<Task<UnsavedChoice>>? AskUnsaved { get => _session.AskUnsavedOverride; set => _session.AskUnsavedOverride = value; }

    public RecentFiles Recent { get => _session.Recent; set => _session.Recent = value; }
    public FavoritesStore Favorites { get => _session.Favorites; set => _session.Favorites = value; }

    public Task<bool> SaveAsAsync(string? path = null) => _session.SaveAsAsync(path);

    public double SchemaZoom => SchemaTabView.Zoom;
    public IReadOnlyList<LabelBox> SchemaLabels => SchemaTabView.Labels;

    // ------------------------------------------------------------------ toolbar

    void WireToolbar()
    {
        async void New(object? s, Avalonia.Interactivity.RoutedEventArgs e) { if (await _session.ConfirmCanLeaveAsync()) _session.New(); }
        async void Open(object? s, Avalonia.Interactivity.RoutedEventArgs e) => await OpenAsync();
        NewButton.Click += New; StartNewButton.Click += New;
        OpenButton.Click += Open; StartOpenButton.Click += Open;
        // the reader is called with the user's own key, which has no safe place in a web page
        ImportButton.IsVisible = StartImportButton.IsVisible = !OperatingSystem.IsBrowser();
        async void Import(object? s, Avalonia.Interactivity.RoutedEventArgs e)
        {
            try { if (await PickImportFilesAsync() is { Count: > 0 } files) await ImportAsync(files); }
            catch (Exception ex) { _session.Say(Loc.T("Import failed: {0}", ex.Message)); }
        }
        ImportButton.Click += Import; StartImportButton.Click += Import;
        SaveButton.Click += async (_, _) => await _session.SaveAsync();
        SaveAsButton.Click += async (_, _) => await _session.SaveAsAsync();
        UndoButton.Click += (_, _) => _session.Editor?.Undo();
        RedoButton.Click += (_, _) => _session.Editor?.Redo();
        RecentBox.SelectionChanged += (_, _) =>
        {
            if (_loadingRecent || RecentBox.SelectedItem is not string file) return;
            _ = OpenRecentAsync(file);
        };
        ExportButton.Flyout = BuildExportMenu();
    }

    /// <summary>One "Export" button: what to write is picked from its menu.</summary>
    MenuFlyout BuildExportMenu()
    {
        MenuItem Item(string name, string text, Func<Task> export)
        {
            var item = new MenuItem { Name = name, Header = text };
            item.Click += async (_, _) => await export();
            return item;
        }
        return new MenuFlyout
        {
            Items =
            {
                Item("ExportPdf", Loc.T("PDF, the printable document…"), () => ExportAsync("pdf", null, path =>
                {
                    var editor = _session.Editor!;
                    PdfExport.Write(path, DiagramReader.Read(editor.Document), BaseName(), DocumentInfo.Read(editor.Document),
                        FloorPlanReader.Read(editor.Document), DocumentTabView.IncludePartsList);
                })),
                Item("ExportExcel", Loc.T("Excel, the lists…"), () => ExportAsync("xlsx", null, path =>
                {
                    var editor = _session.Editor!;
                    Reports.WriteXlsx(path, DiagramReader.Read(editor.Document), DocumentInfo.Read(editor.Document).SortAlphabetically);
                })),
                Item("ExportSvg", Loc.T("SVG, the diagram as a drawing…"), () => ExportAsync("svg", "diagram",
                    path => File.WriteAllText(path, SvgExport.Render(DiagramLayout.Layout(DiagramReader.Read(_session.Editor!.Document)))))),
            },
        };
    }

    string BaseName() => _session.Path == null ? "untitled" : Path.GetFileNameWithoutExtension(_session.Path);

    async Task OpenAsync()
    {
        if (!await _session.ConfirmCanLeaveAsync()) return;
        if (await _session.Prompts.PickOpenPathAsync() is { } path) _session.Load(path);
    }

    // ------------------------------------------------------------------ importing a board or an old schema

    string _apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") ?? "";

    /// <summary>Reads the photos; tests replace this so nothing is sent.</summary>
    public BoardReader BoardReader { get; set; } = async (key, files, cancel) =>
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        return await new AnthropicBoardReader(http, key).ReadAsync(files.Select(f => (f.Bytes, f.MediaType)).ToList(), cancel);
    };

    async Task<List<ImportFile>> PickImportFilesAsync()
    {
        var picked = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = Loc.T("Choose photos or a PDF"), AllowMultiple = true,
            FileTypeFilter = [new Avalonia.Platform.Storage.FilePickerFileType(Loc.T("Images and PDF")) { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.pdf"] }],
        });
        var files = new List<ImportFile>();
        foreach (var file in picked)
        {
            await using var stream = await file.OpenReadAsync();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            var bytes = memory.ToArray();
            files.Add(await Task.Run(() => ImportFile.From(file.Name, bytes)));
        }
        return files;
    }

    /// <summary>Has the files read, lets the user compare the result with them, and opens what comes out as a new, unsaved document.</summary>
    public async Task ImportAsync(IReadOnlyList<ImportFile> files)
    {
        if (!await _session.ConfirmCanLeaveAsync()) return;
        var panel = new ImportPanel(files, _apiKey, BoardReader);
        Overlay.Child = new Border
        {
            Background = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark ? new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromRgb(0x24, 0x24, 0x24)) : Avalonia.Media.Brushes.White,
            CornerRadius = new CornerRadius(8), Padding = new Thickness(20), Margin = new Thickness(24), Child = panel,
        };
        Overlay.IsVisible = true;
        BoardDescription? board;
        try { board = await panel.Result; }
        finally { Overlay.IsVisible = false; Overlay.Child = null; _apiKey = panel.ApiKey; }
        if (board == null) return;
        _session.OpenUnsaved(BoardImporter.Build(board));
        ShowTab("Schema");
        _session.Say(Loc.T("Imported. Check the schema before you use it."));
    }

    async Task OpenRecentAsync(string file)
    {
        if (await _session.ConfirmCanLeaveAsync()) _session.Load(file);
        else { _loadingRecent = true; RecentBox.SelectedItem = null; _loadingRecent = false; }
    }

    async Task ExportAsync(string extension, string? fixedName, Action<string> write)
    {
        if (_session.Editor == null) return;
        var path = await _session.Prompts.PickSavePathAsync((fixedName ?? BaseName()) + "." + extension, extension);
        if (path == null) return;
        try { write(path); await _session.Prompts.FinishWriteAsync(path); _session.Say(Loc.T("Exported {0}", Path.GetFileName(path))); }
        catch (Exception ex) { _session.Say(Loc.T("Export failed: {0}", ex.Message)); }
    }

    void RefreshRecent()
    {
        _loadingRecent = true;
        RecentBox.ItemsSource = _session.Recent.Load();
        RecentBox.SelectedItem = null;
        _loadingRecent = false;
    }

    // ------------------------------------------------------------------ language and theme

    /// <summary>Where preferences are saved; null (the default) means they are applied but not saved, as in tests.</summary>
    public AppSettings? Settings { get; set; }

    /// <summary>Switches the language of the interface and remembers the choice.</summary>
    public void SetLanguage(string language)
    {
        Loc.Set(language);
        if (Settings != null) { Settings.Language = Loc.Language; Settings.Save(); }
    }

    public void SetTheme(string theme)
    {
        ApplyTheme(theme);
        if (Settings != null) { Settings.Theme = theme; Settings.Save(); }
    }

    public static void ApplyTheme(string theme)
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = theme switch
            {
                AppSettings.Dark => Avalonia.Styling.ThemeVariant.Dark,
                AppSettings.System => Avalonia.Styling.ThemeVariant.Default,
                _ => Avalonia.Styling.ThemeVariant.Light,
            };
    }

    // ------------------------------------------------------------------ autosave (a browser tab can be thrown away at any moment)

    string? _autosavePath;
    int _revision, _savedRevision;

    /// <summary>
    /// Keeps a copy of unsaved work at <paramref name="path"/> and offers it back at the next start. Used where the program can
    /// disappear without warning, such as a browser tab.
    /// </summary>
    public void EnableAutosave(string path)
    {
        _autosavePath = path;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _session.Changed += () => _revision++;
        var timer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) => WriteAutosave();
        timer.Start();

        // work left from last time comes back as an unsaved document
        var name = path + ".name";
        if (File.Exists(path) && _session.Editor == null)
        {
            _session.Restore(path, File.Exists(name) ? File.ReadAllText(name).Trim() is { Length: > 0 } n ? n : null : null);
            _session.Say(Loc.T("Restored your unsaved work."));
        }
    }

    void WriteAutosave()
    {
        if (_autosavePath == null || _revision == _savedRevision || _session.Editor is not { } editor) return;
        try
        {
            if (editor.Dirty)
            {
                editor.Document.Save(_autosavePath);
                File.WriteAllText(_autosavePath + ".name", _session.Path ?? "");
            }
            else { File.Delete(_autosavePath); File.Delete(_autosavePath + ".name"); }     // saved: nothing to keep
            _savedRevision = _revision;
        }
        catch (Exception) { /* a failed autosave must never disturb the work */ }
    }

    /// <summary>The title the hosting window should show (the document name, an asterisk when unsaved).</summary>
    public event Action<string>? TitleChanged;

    void UpdateTitle() => TitleChanged?.Invoke($"{_session.Name}{(_session.Editor?.Dirty == true ? " *" : "")} — Eendraad");

    public bool IsDirty => _session.IsDirty;

    /// <summary>Stores a value that is still being typed; a host calls this before it decides whether there is anything to lose.</summary>
    public void CommitPending() => _commits.CommitPending(keep: true);

    /// <summary>Asks about unsaved changes when needed; false when the user chose to stay.</summary>
    public Task<bool> ConfirmCanLeaveAsync() => _session.ConfirmCanLeaveAsync();

    IInputElement? Focused => TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

    // ------------------------------------------------------------------ questions inside the view

    /// <summary>"Save changes?" as a panel over the view, for hosts that cannot open a second window.</summary>
    Task<UnsavedChoice> AskInViewAsync(string documentName)
    {
        var done = new TaskCompletionSource<UnsavedChoice>();
        Button Choice(string text, UnsavedChoice choice)
        {
            var b = new Button { Content = text };
            b.Click += (_, _) => { Overlay.IsVisible = false; Overlay.Child = null; done.TrySetResult(choice); };
            return b;
        }
        Overlay.Child = new Border
        {
            Background = Avalonia.Media.Brushes.White, CornerRadius = new CornerRadius(8), Padding = new Thickness(20),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, MaxWidth = 440,
            Child = new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = Loc.T("Save the changes to '{0}' before continuing?", documentName), TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = Avalonia.Media.Brushes.Black },
                    new StackPanel
                    {
                        Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                        Children = { Choice(Loc.T("Save"), UnsavedChoice.Save), Choice(Loc.T("Don't save"), UnsavedChoice.Discard), Choice(Loc.T("Cancel"), UnsavedChoice.Cancel) },
                    },
                },
            },
        };
        Overlay.IsVisible = true;
        return done.Task;
    }

    void OnLanguageChanged()
    {
        try
        {
            Translator.Apply(this);
            SidePanel.Relocalize();
            PlanTabView.Relocalize();
            DocumentTabView.Relocalize();
            SettingsButton.Flyout = BuildSettingsFlyout();
            ExportButton.Flyout = BuildExportMenu();
            RefreshAll();
            Translator.Apply(this);
            UpdateTitle();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    Flyout BuildSettingsFlyout()
    {
        var language = new ComboBox
        {
            Name = "LanguageBox", Width = 200,
            ItemsSource = new[] { new ChoiceItem(Loc.English, "English"), new ChoiceItem(Loc.Dutch, "Nederlands") },
        };
        language.SelectedItem = ((IEnumerable<ChoiceItem>)language.ItemsSource).First(c => c.Value == Loc.Language);
        language.SelectionChanged += (_, _) => { if (language.SelectedItem is ChoiceItem c && c.Value != Loc.Language) SetLanguage(c.Value); };

        var themes = new[] { new ChoiceItem(AppSettings.Light, Loc.T("Light")), new ChoiceItem(AppSettings.Dark, Loc.T("Dark")), new ChoiceItem(AppSettings.System, Loc.T("System")) };
        var theme = new ComboBox { Name = "ThemeBox", Width = 200, ItemsSource = themes };
        theme.SelectedItem = themes.First(t => t.Value == (Settings?.Theme ?? CurrentTheme));
        theme.SelectionChanged += (_, _) => { if (theme.SelectedItem is ChoiceItem c) { CurrentTheme = c.Value; SetTheme(c.Value); } };

        return new Flyout
        {
            Content = new StackPanel
            {
                Spacing = 8, MinWidth = 220,
                Children =
                {
                    PropertyEditors.Labelled(Loc.T("Language"), language),
                    PropertyEditors.Labelled(Loc.T("Theme"), theme),
                },
            },
        };
    }

    string CurrentTheme { get; set; } = AppSettings.Light;

    // ------------------------------------------------------------------ tabs

    /// <summary>The side panel only appears where there is something to edit: schema, diagram and floor plan.</summary>
    void UpdateTabContext()
    {
        var header = TabId(Tabs.SelectedItem as TabItem);
        var open = _session.Editor != null;
        StartPanel.IsVisible = !open;
        SidePanel.IsVisible = open && header is "Schema" or "Floor plan";
        SidePanel.SetTab(header);
        if (_stale.Contains(header) && _session.Editor != null) RefreshTab(header);          // it changed while it was hidden
    }

    /// <summary>The language-independent name of a tab ("Floor plan", ...), whatever its header currently says.</summary>
    static string TabId(TabItem? tab) => tab?.Tag as string ?? tab?.Header as string ?? "";

    public void ShowTab(string header)
    {
        var item = Tabs.Items.OfType<TabItem>().FirstOrDefault(t => TabId(t) == header);
        if (item != null) Tabs.SelectedItem = item;
    }

    /// <summary>A finding on the Checks tab was clicked: go to what it is about.</summary>
    void JumpTo(Finding f)
    {
        if (f.NodeId != null && _diagramHas(f.NodeId))
        {
            _session.Select(f.NodeId);
            ShowTab("Schema");
            Avalonia.Threading.Dispatcher.UIThread.Post(() => SchemaTabView.Reveal(f.NodeId), Avalonia.Threading.DispatcherPriority.Loaded);
        }
        else if (f.Tab != null) ShowTab(f.Tab == "Diagram" ? "Schema" : f.Tab);
    }

    bool _diagramHas(string id) => _session.FindNode(id) != null;

    /// <summary>Selects a node of the installation (its properties show in the side panel); used by the command line and by tests.</summary>
    public void Select(string? nodeId) => _session.Select(nodeId);

    static int CountNodes(IEnumerable<DiagramNode> nodes) => nodes.Sum(n => 1 + CountNodes(n.Children) + CountNodes(n.Satellites));

    // ------------------------------------------------------------------ refreshing

    static readonly string[] LazyTabs = ["Schema", "Floor plan", "Circuit list", "Checks", "Document"];
    readonly HashSet<string> _stale = new();

    void RefreshTab(string id)
    {
        _stale.Remove(id);
        switch (id)
        {
            case "Schema": Perf.Measure("  schema tab", SchemaTabView.Refresh); break;
            case "Circuit list": Perf.Measure("  lists tab", ListsTabView.Refresh); break;
            case "Floor plan": Perf.Measure("  plan tab", PlanTabView.Refresh); break;
            case "Checks": Perf.Measure("  checks tab", () => ChecksTabView.Refresh(_session)); break;
            case "Document": Perf.Measure("  document tab", DocumentTabView.Refresh); break;
        }
    }

    /// <summary>One place that redraws everything after the document changed, in a fixed order.</summary>
    void RefreshAll()
    {
        if (_session.Editor is not { } editor) return;
        if (StartPanel.IsVisible) UpdateTabContext();
        Perf.Measure("refresh all", () =>
        {
            // The diagram and the side panel are needed by everything else and are cheap. The tabs that cost something to draw
            // (schema preview, floor plan, checks, document) are only brought up to date when they are shown.
            Perf.Measure("  structure", SidePanel.RefreshStructure);
            Perf.Measure("  side panel", SidePanel.Refresh);
            var shown = TabId(Tabs.SelectedItem as TabItem);
            foreach (var id in LazyTabs)
                if (id == shown) RefreshTab(id); else _stale.Add(id);
        });

        UndoButton.IsEnabled = editor.CanUndo;
        RedoButton.IsEnabled = editor.CanRedo;
        SaveButton.IsEnabled = editor.Dirty;
        SaveAsButton.IsEnabled = ExportButton.IsEnabled = true;
        var star = editor.Dirty ? " *" : "";
        Status.Text = $"{_session.Name}{star} — " + Loc.T("{0} nodes", CountNodes(DiagramReader.Read(editor.Document)));
        UpdateTitle();
    }

    // ------------------------------------------------------------------ keyboard, focus and closing

    void WireWindowBehaviour()
    {
        KeyDown += OnKeyDown;

        // Clicking anywhere that is not a text box ends the edit, so a pending value is committed
        // before the click changes the selection. This listens on the top level, because a click can land on a layer
        // above the view (such as the one that closes an open drop-down).
        TopLevel? listening = null;
        void CommitOnPress(object? _, PointerPressedEventArgs e)
        {
            var inBox = e.Source is Visual v && (v is TextBox || v.FindAncestorOfType<TextBox>() != null);
            if (!inBox) _commits.CommitPending();
        }
        AttachedToVisualTree += (_, _) =>
        {
            listening = TopLevel.GetTopLevel(this);
            listening?.AddHandler(PointerPressedEvent, CommitOnPress, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        };
        DetachedFromVisualTree += (_, _) => { listening?.RemoveHandler(PointerPressedEvent, CommitOnPress); listening = null; };

        Loaded += (_, _) => Root.Focus();                     // so keyboard shortcuts work from the start
        // Clicking a non-focusable area clears focus; keep it on the root so shortcuts (undo, save, delete) keep working.
        AddHandler(PointerReleasedEvent, (_, _) =>
        {
            if (Focused is null) Root.Focus();
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
    }

    IZoomTab? ActiveZoomTab => (Tabs.SelectedItem as TabItem)?.Content as IZoomTab;

    void ZoomActive(double factor, bool fit = false)
    {
        if (ActiveZoomTab is not { } tab) return;
        if (fit) tab.Fit(); else tab.ZoomBy(factor);
    }

    /// <summary>Keyboard shortcuts; a hosting window also calls this for keys that arrive while nothing inside the view has focus.</summary>
    public void OnKey(KeyEventArgs e) => OnKeyDown(this, e);

    void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (Overlay.IsVisible) return;                                    // a question or an import is in front: the document must not change behind it
        var cmd = e.KeyModifiers.HasFlag(KeyModifiers.Meta) || e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var typing = Focused is TextBox;
        if (_session.Editor != null && !cmd && e.Key is Key.Delete or Key.Back && !typing)
        {
            // only on the plan itself: a symbol selected there earlier must not disappear while another tab is showing
            if (TabId(Tabs.SelectedItem as TabItem) != "Floor plan") return;
            if (PlanTabView.PointerIsOver || PlanTabView.SelectedNode != null || PlanTabView.SelectedElement != null)
            {
                PlanTabView.DeleteSelected(); e.Handled = true; return;
            }
        }
        if (cmd && e.Key is Key.OemPlus or Key.Add) { ZoomActive(ZoomSupport.Step); e.Handled = true; return; }
        if (cmd && e.Key is Key.OemMinus or Key.Subtract) { ZoomActive(1 / ZoomSupport.Step); e.Handled = true; return; }
        if (cmd && e.Key is Key.D0 or Key.NumPad0) { ZoomActive(1, fit: true); e.Handled = true; return; }
        if (!cmd || _session.Editor is not { } editor) return;

        if (e.Key == Key.Z) { if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) editor.Redo(); else editor.Undo(); e.Handled = true; }
        else if (e.Key == Key.S) { CommitPending(); _ = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? _session.SaveAsAsync() : _session.SaveAsync(); e.Handled = true; }
        else if (e.Key == Key.C && !typing) { _session.CopySelected(); e.Handled = true; }
        else if (e.Key == Key.V && !typing) { _session.PasteIntoSelected(); e.Handled = true; }
    }
}
