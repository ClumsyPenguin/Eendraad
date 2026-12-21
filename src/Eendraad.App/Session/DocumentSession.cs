using Eendraad.App.Dialogs;

namespace Eendraad.App.Session;

/// <summary>What the session needs from the user interface (dialogs and file pickers); replaced in tests.</summary>
public interface IUserPrompts
{
    Task<UnsavedChoice> AskUnsavedAsync(string documentName);
    Task<string?> PickOpenPathAsync();
    Task<string?> PickSavePathAsync(string suggestedFileName, string extension);

    /// <summary>Called after a file was written to a path from <see cref="PickSavePathAsync"/> (or saved in place); a browser uses it to hand the file to the user.</summary>
    Task FinishWriteAsync(string path) => Task.CompletedTask;
}

/// <summary>
/// The open document and everything about it that is not drawing: the editor, the file path, recent files,
/// favorites, the selected diagram node and the "unsaved changes" rules. It has no UI types, so it can be
/// tested without a window.
/// </summary>
public sealed class DocumentSession
{
    static string AppData(string file) => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Eendraad", file);

    RecentFiles _recent = new(AppData("recent.txt"));
    FavoritesStore _favorites = new(AppData("favorites.json"));
    string? _clipboardXml;

    public DraadEditor? Editor { get; private set; }
    public string? Path { get; private set; }
    public string Name => Path == null ? "untitled" : System.IO.Path.GetFileName(Path);
    public bool IsDirty => Editor is { Dirty: true };

    /// <summary>The selected diagram node, or null.</summary>
    public string? SelectedNodeId { get; private set; }

    public IUserPrompts Prompts { get; set; } = null!;

    /// <summary>Asks what to do with unsaved changes; tests replace this so no dialog is shown.</summary>
    public Func<Task<UnsavedChoice>>? AskUnsavedOverride { get; set; }

    /// <summary>Recently opened files; tests point this at a temporary file.</summary>
    public RecentFiles Recent { get => _recent; set { _recent = value; RecentChanged?.Invoke(); } }

    /// <summary>Where favorites are stored; tests point this at a temporary file.</summary>
    public FavoritesStore Favorites { get => _favorites; set { _favorites = value; FavoritesChanged?.Invoke(); } }

    public bool HasClipboard => _clipboardXml != null;

    /// <summary>The document was replaced or edited (including its saved/unsaved state).</summary>
    public event Action? Changed;
    public event Action? SelectionChanged;
    public event Action? RecentChanged;
    public event Action? FavoritesChanged;

    /// <summary>A short message for the status bar.</summary>
    public event Action<string>? Notice;
    public void Say(string message) => Notice?.Invoke(message);

    // ------------------------------------------------------------------ opening

    public void Load(string path)
    {
        try { Attach(DraadDocument.Load(path), path); _recent.Add(path); RecentChanged?.Invoke(); }
        catch (Exception ex) { Say(Loc.T("Failed: {0}", ex.Message)); }
    }

    public void New() => Attach(DraadDocument.CreateNew(), null);

    /// <summary>Opens a document that the program made itself (an import): it has no file yet and counts as unsaved.</summary>
    public void OpenUnsaved(DraadDocument document) { Attach(document, null); Editor!.MarkDirty(); }

    /// <summary>Opens an autosaved copy as an unsaved document that carries the name of the file it came from.</summary>
    public void Restore(string autosavePath, string? originalPath)
    {
        try { Attach(DraadDocument.Load(autosavePath), originalPath); Editor!.MarkDirty(); }
        catch (Exception ex) { Say(Loc.T("Failed: {0}", ex.Message)); }
    }

    void Attach(DraadDocument doc, string? path)
    {
        if (Editor != null) Editor.Changed -= OnEditorChanged;
        Path = path;
        Editor = new DraadEditor(doc);
        Editor.Changed += OnEditorChanged;
        SelectedNodeId = null;
        Changed?.Invoke();
        SelectionChanged?.Invoke();
    }

    void OnEditorChanged()
    {
        // an edit or an undo can remove the selected node: nothing is selected then, so copy, paste and favorites have nothing stale to act on
        var gone = SelectedNodeId != null && Editor!.Find(SelectedNodeId) == null;
        if (gone) SelectedNodeId = null;
        Changed?.Invoke();
        if (gone) SelectionChanged?.Invoke();
    }

    // ------------------------------------------------------------------ leaving and saving

    /// <summary>True when it is fine to replace or close the document: nothing unsaved, or the user dealt with it.</summary>
    public async Task<bool> ConfirmCanLeaveAsync()
    {
        if (!IsDirty) return true;
        var choice = await (AskUnsavedOverride?.Invoke() ?? Prompts.AskUnsavedAsync(Name));
        return choice switch
        {
            UnsavedChoice.Save => await SaveAsync(),
            UnsavedChoice.Discard => true,
            _ => false,
        };
    }

    /// <summary>Saves to the current path (asking for one for a new document). False when the user backed out.</summary>
    public async Task<bool> SaveAsync()
    {
        if (Editor == null) return false;
        if (Path == null) return await SaveAsAsync();
        return await WriteAsync(Path, keepBackup: true);
    }

    /// <summary>Writes the document. When that fails the user is told why, the document stays unsaved and the result is false.</summary>
    async Task<bool> WriteAsync(string path, bool keepBackup)
    {
        try
        {
            // Keep a backup of the file as it was before the first overwrite.
            var bak = path + ".bak";
            if (keepBackup && File.Exists(path) && !File.Exists(bak)) File.Copy(path, bak);
            Editor!.Save(path);
        }
        catch (Exception ex) { Say(Loc.T("Could not save: {0}", ex.Message)); return false; }

        Path = path;
        try { _recent.Add(path); }
        catch (Exception) { /* the document is safe; the list of recent files is not worth failing for */ }
        RecentChanged?.Invoke();
        Changed?.Invoke();
        try { await Prompts.FinishWriteAsync(path); }
        catch (Exception ex)
        {
            Editor.MarkDirty();                                     // the user did not get the file
            Say(Loc.T("Could not save: {0}", ex.Message));
            return false;
        }
        return true;
    }

    /// <summary>Saves under a new name. Pass a path to skip the file picker (used by tests).</summary>
    public async Task<bool> SaveAsAsync(string? path = null)
    {
        if (Editor == null) return false;
        path ??= await Prompts.PickSavePathAsync(Path == null ? "new.draad" : System.IO.Path.GetFileNameWithoutExtension(Path) + ".draad", "draad");
        if (path == null) return false;
        return await WriteAsync(path, keepBackup: false);
    }

    // ------------------------------------------------------------------ selection, copy/paste, favorites

    /// <summary>A node of the installation and the node above it (null for a root), found by id.</summary>
    public (DiagramNode Node, DiagramNode? Parent)? FindNode(string? id)
    {
        if (Editor == null || id == null) return null;
        (DiagramNode, DiagramNode?)? Search(DiagramNode n, DiagramNode? parent)
        {
            if (n.Id == id) return (n, parent);
            foreach (var c in n.Children.Concat(n.Satellites))
                if (Search(c, n) is { } hit) return hit;
            return null;
        }
        foreach (var root in DiagramReader.Read(Editor.Document))
            if (Search(root, null) is { } found) return found;
        return null;
    }

    public void Select(string? nodeId)
    {
        if (SelectedNodeId == nodeId) return;
        SelectedNodeId = nodeId;
        SelectionChanged?.Invoke();
    }

    public void CopySelected()
    {
        if (Editor == null || SelectedNodeId == null) return;
        _clipboardXml = Editor.CopySubtree(SelectedNodeId);
        Say(Loc.T("Copied."));
        SelectionChanged?.Invoke();   // enables Paste
    }

    public void PasteIntoSelected() => PasteInto(_clipboardXml);

    void PasteInto(string? xml)
    {
        if (Editor == null || SelectedNodeId == null || xml == null) return;
        try { Select(Editor.PasteSubtree(SelectedNodeId, xml)); }
        catch (InvalidOperationException ex) { Say(ex.Message); }
    }

    public void SaveFavorite(string name)
    {
        if (Editor == null || SelectedNodeId == null || string.IsNullOrWhiteSpace(name)) return;
        _favorites.Add(name.Trim(), Editor.CopySubtree(SelectedNodeId));
        FavoritesChanged?.Invoke();
        Say(Loc.T("Favorite saved."));
    }

    public void InsertFavorite(string name) => PasteInto(_favorites.Load().FirstOrDefault(f => f.Name == name)?.Xml);

    public void RemoveFavorite(string name)
    {
        _favorites.Remove(name);
        FavoritesChanged?.Invoke();
    }
}
