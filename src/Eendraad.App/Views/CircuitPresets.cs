namespace Eendraad.App.Views;

/// <summary>The kinds of circuit offered when adding one: what it is for, and the breaker rating that goes with it.</summary>
internal static class CircuitPresets
{
    public static readonly (string Label, int Amps)[] All = [("Lighting (16 A)", 16), ("Sockets (20 A)", 20), ("Cooker (32 A)", 32), ("Other (16 A)", 16)];

    public static IReadOnlyList<string> Labels => All.Select(p => Loc.T(p.Label)).ToList();

    /// <summary>"Kring 3": the name for the next circuit when none is typed (Dutch, because it is printed on the schema).</summary>
    public static string NextName(DraadEditor editor)
    {
        var info = DocumentInfo.Read(editor.Document);
        return $"Kring {AreiBuilder.Build(DiagramReader.Read(editor.Document), info.Poles).Circuits.Count() + 1}";
    }

    public static int AmpsAt(int index) => All[Math.Clamp(index, 0, All.Length - 1)].Amps;
}
