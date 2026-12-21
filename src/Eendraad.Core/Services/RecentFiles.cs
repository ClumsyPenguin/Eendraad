namespace Eendraad.Core.Services;

/// <summary>Most-recently-used file list, newest first, stored one path per line.</summary>
public sealed class RecentFiles(string path, int max = 8)
{
    /// <summary>The path itself when no file has it yet, else the first free one: "new.draad", "new (2).draad", "new (3).draad" ...</summary>
    public static string FreePath(string path)
    {
        var free = path;
        for (var i = 2; File.Exists(free); i++)
            free = Path.Combine(Path.GetDirectoryName(path) ?? "", $"{Path.GetFileNameWithoutExtension(path)} ({i}){Path.GetExtension(path)}");
        return free;
    }

    public List<string> Load()
    {
        if (!File.Exists(path)) return [];
        return File.ReadAllLines(path).Where(l => l.Length > 0 && File.Exists(l)).Take(max).ToList();
    }

    public void Add(string file)
    {
        var full = Path.GetFullPath(file);
        var list = Load();
        list.RemoveAll(p => string.Equals(p, full, StringComparison.Ordinal));
        list.Insert(0, full);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllLines(path, list.Take(max));
    }
}
