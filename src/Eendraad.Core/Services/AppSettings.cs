using System.Text.Json;

namespace Eendraad.Core.Services;

/// <summary>User preferences kept between runs: interface language and colour theme.</summary>
public sealed class AppSettings(string path)
{
    public const string Light = "light", Dark = "dark", System = "system";

    public string? Language { get; set; }
    public string Theme { get; set; } = Light;

    /// <summary>True when a settings file existed (so a first run can pick the language from the system).</summary>
    public bool Existed { get; private set; }

    sealed record Stored(string? Language, string? Theme);

    public static AppSettings Load(string path)
    {
        var s = new AppSettings(path);
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Stored>(File.ReadAllText(path)) is { } d)
            {
                s.Existed = true;
                s.Language = d.Language;
                s.Theme = d.Theme is Light or Dark or System ? d.Theme : Light;
            }
        }
        catch (Exception) { /* a damaged settings file just means defaults */ }
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, JsonSerializer.Serialize(new Stored(Language, Theme)));
        }
        catch (Exception) { /* preferences are not worth failing for */ }
    }
}
