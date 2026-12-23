using Avalonia.Controls;
using Eendraad.App.Dialogs;
using Eendraad.Core.Rendering.Schema;

namespace Eendraad.App.Views;

/// <summary>
/// The desktop window around <see cref="MainView"/>: title, closing with a question about unsaved changes, and a document
/// given on the command line. Everything else is in the view, which a browser host shows without a window.
/// </summary>
public partial class MainWindow : Window
{
    bool _forceClose;

    public MainWindow()
    {
        InitializeComponent();
        Main.TitleChanged += title => Title = title;

        KeyDown += (_, e) => Main.OnKey(e);                 // keys that arrive when nothing inside the view has focus

        Closing += (_, e) =>
        {
            if (_forceClose) return;
            Main.CommitPending();
            if (!Main.IsDirty) return;
            e.Cancel = true;                       // must be decided now; the question is asked afterwards
            _ = CloseAfterConfirmAsync();
        };

        var arg = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(File.Exists);
        if (arg != null) Main.OpenFile(arg);
    }

    async Task CloseAfterConfirmAsync()
    {
        if (await Main.ConfirmCanLeaveAsync()) { _forceClose = true; Close(); }
    }

    // ------------------------------------------------------------------ members used by tests and the command line (they live in the view)

    public void OpenFile(string path) => Main.OpenFile(path);
    public DraadEditor? Editor => Main.Editor;
    public Func<Task<UnsavedChoice>>? AskUnsaved { get => Main.AskUnsaved; set => Main.AskUnsaved = value; }
    public RecentFiles Recent { get => Main.Recent; set => Main.Recent = value; }
    public FavoritesStore Favorites { get => Main.Favorites; set => Main.Favorites = value; }
    public Task<bool> SaveAsAsync(string? path = null) => Main.SaveAsAsync(path);
    public double SchemaZoom => Main.SchemaZoom;
    public IReadOnlyList<LabelBox> SchemaLabels => Main.SchemaLabels;
    public AppSettings? Settings { get => Main.Settings; set => Main.Settings = value; }
    public void SetLanguage(string language) => Main.SetLanguage(language);
    public void SetTheme(string theme) => Main.SetTheme(theme);
    public void ShowTab(string id) => Main.ShowTab(id);
    public void Select(string? nodeId) => Main.Select(nodeId);
    public static void ApplyTheme(string theme) => MainView.ApplyTheme(theme);
}
