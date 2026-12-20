using System.Text.Json;
using System.Text.Json.Serialization;

namespace Eendraad.Core.Import;

/// <summary>What a reader found on a photo of a distribution board: differentials and the circuit breakers under them.</summary>
public sealed record BoardDescription
{
    [JsonPropertyName("differentials")] public List<DifferentialInfo> Differentials { get; init; } = new();
    /// <summary>Anything the reader wants the user to know (a hidden row, an unreadable label ...).</summary>
    [JsonPropertyName("remarks")] public string? Remarks { get; init; }

    public static BoardDescription Parse(string json) =>
        JsonSerializer.Deserialize<BoardDescription>(json, Options) ?? throw new InvalidDataException("Empty board description.");

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    internal static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
}

public sealed record DifferentialInfo
{
    [JsonPropertyName("rating_a")] public int? RatingA { get; init; }
    [JsonPropertyName("sensitivity_ma")] public int? SensitivityMa { get; init; }
    /// <summary>"Type A", "Type AC", "Type B" or "Type F".</summary>
    [JsonPropertyName("type")] public string? Type { get; init; }
    [JsonPropertyName("circuits")] public List<CircuitInfo> Circuits { get; init; } = new();
    /// <summary>A kWh meter is drawn directly above this differential.</summary>
    [JsonPropertyName("meter")] public bool Meter { get; init; }
    /// <summary>Differentials on the same board that serve only some of the circuits (the others hang straight on this one).</summary>
    [JsonPropertyName("differentials")] public List<DifferentialInfo> Differentials { get; init; } = new();
}

public sealed record CircuitInfo
{
    /// <summary>The label on the board ("keuken", "lichten boven" ...), as written.</summary>
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("rating_a")] public int? RatingA { get; init; }
    /// <summary>"B", "C" or "D".</summary>
    [JsonPropertyName("curve")] public string? Curve { get; init; }
    [JsonPropertyName("cable_type")] public string? CableType { get; init; }
    [JsonPropertyName("cross_section_mm2")] public string? CrossSectionMm2 { get; init; }
    /// <summary>The fields the reader is not sure about (names from this record), so the editor can flag them.</summary>
    [JsonPropertyName("uncertain")] public List<string> Uncertain { get; init; } = new();
    /// <summary>Differentials fed by this breaker, when it feeds a subboard rather than a point of use. They nest as deep as the board does.</summary>
    [JsonPropertyName("feeds")] public List<DifferentialInfo> Feeds { get; init; } = new();
    /// <summary>The numbered positions along the circuit, in order (the small 1, 2, 3 above the symbols on the drawing).</summary>
    [JsonPropertyName("points")] public List<PointInfo> Points { get; init; } = new();
}

/// <summary>One position on a circuit: the symbols stacked at it, top to bottom (a switch, then the lights it controls).</summary>
public sealed record PointInfo
{
    [JsonPropertyName("items")] public List<ItemInfo> Items { get; init; } = new();
}

public sealed record ItemInfo
{
    /// <summary>A symbol kind of the format (Contactdoos, Schakelaar, Lichtpunt ...); "Nota" for anything else, with the text in <see cref="Label"/>.</summary>
    [JsonPropertyName("kind")] public string Kind { get; init; } = "";
    /// <summary>How many sockets or lights the symbol stands for, when it shows more than one.</summary>
    [JsonPropertyName("count")] public int? Count { get; init; }
    /// <summary>The variant, as the format names it (Wissel, Spot, Kookfornuis ...).</summary>
    [JsonPropertyName("type")] public string? Type { get; init; }
    [JsonPropertyName("label")] public string? Label { get; init; }
    /// <summary>Extra marks on the symbol, named as the format names them (Dimmer, Verklikkerlamp, Trekschakelaar ...).</summary>
    [JsonPropertyName("flags")] public List<string> Flags { get; init; } = new();
}
