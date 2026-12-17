using System.Text.Json;
using System.Xml.Linq;

namespace Eendraad.Core.Services;

public sealed record Favorite(string Name, string Xml);

/// <summary>Reusable diagram fragments saved as XML in a small JSON file.</summary>
public sealed class FavoritesStore(string path)
{
    public List<Favorite> Load()
    {
        if (!File.Exists(path)) return [];
        try { return JsonSerializer.Deserialize<List<Favorite>>(File.ReadAllText(path)) ?? []; }
        catch (JsonException) { return []; }
    }

    public void Add(string name, string xml)
    {
        var all = Load();
        all.RemoveAll(f => f.Name == name);
        all.Add(new Favorite(name, xml));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(all.OrderBy(f => f.Name).ToList()));
    }

    public void Remove(string name)
    {
        var all = Load();
        if (all.RemoveAll(f => f.Name == name) > 0)
            File.WriteAllText(path, JsonSerializer.Serialize(all));
    }
}
