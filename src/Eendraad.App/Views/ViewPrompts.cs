using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Eendraad.App.Dialogs;

namespace Eendraad.App.Views;

/// <summary>
/// The real dialogs and file pickers, shown over a view. On a desktop the unsaved-changes question is a window and files are
/// picked by path. In a browser there are no separate windows and no real paths: the question is shown inside the view, a picked
/// file is copied into the browser's temporary file system, and a saved file is handed to the user as a download.
/// </summary>
public sealed class ViewPrompts(Control owner, Func<string, Task<UnsavedChoice>> askInView) : IUserPrompts
{
    // File name patterns the Open dialog lists as documents.
    static readonly string[] DocumentPatterns = ["*.draad", "*.trik"];

    static bool InBrowser => OperatingSystem.IsBrowser();

    IStorageProvider Storage => TopLevel.GetTopLevel(owner)?.StorageProvider ?? throw new InvalidOperationException("The view is not shown yet.");

    public async Task<UnsavedChoice> AskUnsavedAsync(string documentName)
    {
        if (TopLevel.GetTopLevel(owner) is Window window)
        {
            var dialog = new UnsavedDialog(documentName);
            return await dialog.ShowDialog<UnsavedChoice?>(window) ?? UnsavedChoice.Cancel;
        }
        return await askInView(documentName);
    }

    public async Task<string?> PickOpenPathAsync()
    {
        var files = await Storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("Open document"),
            FileTypeFilter = [new FilePickerFileType(Loc.T("Draad documents")) { Patterns = DocumentPatterns }, new FilePickerFileType(Loc.T("All files")) { Patterns = ["*"] }],
        });
        if (files.Count == 0) return null;
        if (!InBrowser) return files[0].TryGetLocalPath();

        // a browser gives no path: copy the content into the temporary file system and open it from there
        var target = TempPath(files[0].Name);
        await using (var input = await files[0].OpenReadAsync())
        await using (var output = File.Create(target))
            await input.CopyToAsync(output);
        return target;
    }

    public async Task<string?> PickSavePathAsync(string suggestedFileName, string extension)
    {
        // The save dialog comes after the file is written (FinishWriteAsync). Every new document is suggested the same name, so a
        // document gets a free one: otherwise it would replace an earlier document in the browser's storage without asking.
        if (InBrowser) return extension == "draad" ? RecentFiles.FreePath(TempPath(suggestedFileName)) : TempPath(suggestedFileName);

        var file = await Storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            DefaultExtension = extension,
            SuggestedFileName = suggestedFileName,
        });
        return file?.TryGetLocalPath();
    }

    public async Task FinishWriteAsync(string path)
    {
        if (!InBrowser) return;
        if (FileDelivery.Handler != null) { await FileDelivery.Handler(path); return; }      // a normal browser download
        var target = await Storage.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = Path.GetFileName(path) });
        if (target == null) return;
        await using var output = await target.OpenWriteAsync();
        await output.WriteAsync(await File.ReadAllBytesAsync(path));
    }

    static string TempPath(string fileName)
    {
        var dir = Path.Combine(Path.GetTempPath(), "eendraad");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, Path.GetFileName(fileName));
    }
}
