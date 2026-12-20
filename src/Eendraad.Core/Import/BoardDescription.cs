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
}
