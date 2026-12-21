using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Eendraad.Browser;

/// <summary>
/// A browser's .NET file system lives in memory and is gone after a reload. This keeps a copy of the files the program uses
/// (settings, recent files, favorites, opened and saved documents, the autosave) in the browser's IndexedDB and puts them back
/// at the next start, so the program behaves as if it had a disk.
/// </summary>
[SupportedOSPlatform("browser")]
internal static partial class PersistentFiles
{
    [JSImport("globalThis.eendraadStore.list")] private static partial Task<string> List();
    [JSImport("globalThis.eendraadStore.get")] private static partial Task<string> Get(string key);
    [JSImport("globalThis.eendraadStore.set")] private static partial Task Set(string key, string base64);
    [JSImport("globalThis.eendraadStore.remove")] private static partial Task Remove(string key);

    static readonly string[] Folders =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Eendraad"),
        Path.Combine(Path.GetTempPath(), "eendraad"),
    ];

    static readonly Dictionary<string, (long Length, DateTime Written)> Known = new();

    /// <summary>Writes the stored files back into the in-memory file system. Call once, before the application starts.</summary>
    [RequiresUnreferencedCode("Calls System.Text.Json.JsonSerializer.Deserialize<TValue>(String, JsonSerializerOptions)")]
    public static async Task RestoreAsync()
    {
        try
        {
            var keys = System.Text.Json.JsonSerializer.Deserialize<string[]>(await List()) ?? [];
            foreach (var key in keys)
            {
                var bytes = Convert.FromBase64String(await Get(key));
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(key))!);
                await File.WriteAllBytesAsync(key, bytes);
                var info = new FileInfo(key);
                Known[key] = (info.Length, info.LastWriteTimeUtc);
            }
        }
        catch (Exception ex) { Console.Error.WriteLine("Restoring stored files failed: " + ex.Message); }
    }

    /// <summary>Copies new and changed files to the store every couple of seconds (and forgets deleted ones).</summary>
    public static void Start()
    {
        var timer = new System.Timers.Timer(2000) { AutoReset = false };
        timer.Elapsed += async (_, _) =>
        {
            try { await SyncAsync(); }
            catch (Exception ex) { Console.Error.WriteLine("Storing files failed: " + ex.Message); }
            finally { timer.Start(); }
        };
        timer.Start();
    }

    static async Task SyncAsync()
    {
        var present = new HashSet<string>();
        foreach (var folder in Folders.Where(Directory.Exists))
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                // exports were handed over as downloads: keeping customers' PDFs in the browser would only fill it up
                if (Path.GetExtension(file) is ".pdf" or ".svg" or ".xlsx") continue;
                present.Add(file);
                var info = new FileInfo(file);
                var signature = (info.Length, info.LastWriteTimeUtc);
                if (Known.TryGetValue(file, out var was) && was == signature) continue;
                await Set(file, Convert.ToBase64String(await File.ReadAllBytesAsync(file)));
                Known[file] = signature;
            }
        foreach (var gone in Known.Keys.Where(k => !present.Contains(k)).ToList())
        {
            await Remove(gone);
            Known.Remove(gone);
        }
    }
}
