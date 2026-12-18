using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Eendraad.Browser;

/// <summary>Hands a file to the user as an ordinary browser download (works on iPad Safari, which has no save dialog for web pages).</summary>
[SupportedOSPlatform("browser")]
internal static partial class Download
{
    [JSImport("globalThis.eendraadDownload")]
    private static partial void Save(string fileName, byte[] bytes);

    public static Task Deliver(string path)
    {
        Save(Path.GetFileName(path), File.ReadAllBytes(path));
        return Task.CompletedTask;
    }
}
