using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Eendraad.App.Dialogs;

namespace Eendraad.App.Views;

/// <summary>The real dialogs and file pickers, shown over a window.</summary>
public sealed class WindowPrompts(Window owner) : IUserPrompts
{
    // File name patterns the Open dialog lists as documents.
    static readonly string[] DocumentPatterns = ["*.draad", "*.trik"];

    public async Task<UnsavedChoice> AskUnsavedAsync(string documentName)
    {
        var dialog = new UnsavedDialog(documentName);
        return await dialog.ShowDialog<UnsavedChoice?>(owner) ?? UnsavedChoice.Cancel;
    }

    public async Task<string?> PickOpenPathAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("Open document"),
            FileTypeFilter = [new FilePickerFileType(Loc.T("Draad documents")) { Patterns = DocumentPatterns }, new FilePickerFileType(Loc.T("All files")) { Patterns = ["*"] }],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickSavePathAsync(string suggestedFileName, string extension)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            DefaultExtension = extension,
            SuggestedFileName = suggestedFileName,
        });
        return file?.TryGetLocalPath();
    }
}
