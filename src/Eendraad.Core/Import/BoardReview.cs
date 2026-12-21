using System.Globalization;

namespace Eendraad.Core.Import;

/// <summary>One value the reader found (or could not find), with whether the user still has to look at it.</summary>
public sealed class ReviewField
{
    readonly Func<string, bool> _valid;

    internal ReviewField(string key, string value, bool needsCheck, bool required, Func<string, bool> valid, params string[] choices)
    {
        Key = key; Value = value; Required = required; _valid = valid; Choices = choices;
        NeedsCheck = needsCheck || (required && value.Length == 0);
    }

    /// <summary>The name of the field in a board description, such as "rating_a".</summary>
    public string Key { get; }
    public string Value { get; private set; }
    /// <summary>True while the user has not confirmed or corrected a value the reader was unsure about or did not find.</summary>
    public bool NeedsCheck { get; private set; }
    /// <summary>A required field cannot be confirmed while it is empty.</summary>
    public bool Required { get; }
    /// <summary>The only values possible, or empty when the value is typed.</summary>
    public IReadOnlyList<string> Choices { get; }

    public event Action? Changed;

    /// <summary>Stores what the user typed; a different value counts as checked. False (and nothing changes) when it is not possible.</summary>
    public bool Set(string? text)
    {
        var value = (text ?? "").Trim();
        if (value == Value) return true;
        if (value.Length > 0 && !_valid(value)) return false;
        Value = value;
        NeedsCheck = Required && value.Length == 0;
        Changed?.Invoke();
        return true;
    }

    /// <summary>The user compared the value with the photo and it is right.</summary>
    public bool Confirm()
    {
        if (Required && Value.Length == 0) return false;
        if (!NeedsCheck) return true;
        NeedsCheck = false;
        Changed?.Invoke();
        return true;
    }

    internal int? Number => int.TryParse(Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    internal string? TextOrNull => Value.Length == 0 ? null : Value;
}

/// <summary>A differential or a circuit on the review list.</summary>
public sealed class ReviewRow
{
    internal ReviewRow(bool isDifferential, int depth, IReadOnlyList<ReviewField> fields, string symbols, bool canSkip)
    {
        IsDifferential = isDifferential; Depth = depth; Fields = fields; Symbols = symbols; CanSkip = canSkip;
    }

    public bool IsDifferential { get; }
    /// <summary>How deep it hangs: a circuit is one deeper than its differential.</summary>
    public int Depth { get; }
    public IReadOnlyList<ReviewField> Fields { get; }
    /// <summary>What hangs on the circuit, for reading along: "1: 2x Contactdoos · 2: Schakelaar, Lichtpunt".</summary>
    public string Symbols { get; }
    /// <summary>Only a plain circuit can be left out; leaving out a differential would take the protection of others away.</summary>
    public bool CanSkip { get; }

    bool _skipped;
    /// <summary>The user says this circuit is not there.</summary>
    public bool Skipped
    {
        get => _skipped;
        set { if (!CanSkip || _skipped == value) return; _skipped = value; Changed?.Invoke(); }
    }

    public event Action? Changed;
    public ReviewField this[string key] => Fields.First(f => f.Key == key);
    public int Open => Skipped ? 0 : Fields.Count(f => f.NeedsCheck);
}

/// <summary>
/// The result of reading a board, for the user to compare with the photo before a document is made of it. What is not confirmed stays
/// marked as uncertain, so it ends up as a note in the document instead of passing for a fact.
/// </summary>
public sealed class BoardReview
{
    static readonly string[] Types = ["Type A", "Type AC", "Type B", "Type F"];
    static readonly string[] Curves = ["B", "C", "D"];

    readonly BoardDescription _source;
    readonly List<ReviewRow> _rows = [];
    readonly List<Func<DifferentialInfo>> _differentials;

    public BoardReview(BoardDescription board)
    {
        _source = board;
        _differentials = board.Differentials.Select(d => AddDifferential(d, 0)).ToList();
    }

    public IReadOnlyList<ReviewRow> Rows => _rows;
    public string Remarks => _source.Remarks?.Trim() ?? "";

    /// <summary>How many values still have to be looked at.</summary>
    public int Open => _rows.Sum(r => r.Open);

    public BoardDescription ToDescription() => _source with { Differentials = _differentials.Select(d => d()).ToList() };

    Func<DifferentialInfo> AddDifferential(DifferentialInfo d, int depth)
    {
        var sensitivity = new ReviewField("sensitivity_ma", d.SensitivityMa is > 0 ? Text(d.SensitivityMa) : "", false, true, IsNumber);
        var type = new ReviewField("type", Types.FirstOrDefault(t => t.Equals(d.Type?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "", false, true, Types.Contains, Types);
        var rating = new ReviewField("rating_a", Text(d.RatingA), false, true, IsNumber);
        _rows.Add(new ReviewRow(true, depth, [sensitivity, type, rating], "", false));
        var circuits = d.Circuits.Select(c => AddCircuit(c, depth + 1)).ToList();
        var nested = d.Differentials.Select(n => AddDifferential(n, depth + 1)).ToList();
        return () => d with
        {
            SensitivityMa = sensitivity.Number, Type = type.TextOrNull, RatingA = rating.Number,
            Circuits = circuits.Select(c => c()).OfType<CircuitInfo>().ToList(),
            Differentials = nested.Select(n => n()).ToList(),
        };
    }

    Func<CircuitInfo?> AddCircuit(CircuitInfo c, int depth)
    {
        ReviewField Field(string key, string? value, bool required, Func<string, bool> valid, params string[] choices) =>
            new(key, value?.Trim() ?? "", c.Uncertain.Contains(key), required, valid, choices);
        var curve = c.Curve?.Trim().ToUpperInvariant();
        ReviewField[] fields =
        [
            Field("name", c.Name, true, _ => true),
            Field("rating_a", Text(c.RatingA), true, IsNumber),
            Field("curve", Curves.Contains(curve) ? curve : "", false, Curves.Contains, Curves),
            Field("cable_type", c.CableType, false, _ => true),
            Field("cross_section_mm2", c.CrossSectionMm2, false, IsSection),
        ];
        var row = new ReviewRow(false, depth, fields, Describe(c), c.Feeds.Count == 0);
        _rows.Add(row);
        var feeds = c.Feeds.Select(f => AddDifferential(f, depth + 1)).ToList();
        return () => row.Skipped ? null : c with
        {
            Name = row["name"].Value, RatingA = row["rating_a"].Number, Curve = row["curve"].TextOrNull,
            CableType = row["cable_type"].TextOrNull, CrossSectionMm2 = row["cross_section_mm2"].TextOrNull,
            Uncertain = fields.Where(f => f.NeedsCheck).Select(f => f.Key).ToList(),
            Feeds = feeds.Select(f => f()).ToList(),
        };
    }

    static string Describe(CircuitInfo c) => string.Join(" · ", c.Points.Select((p, i) => $"{i + 1}: " + string.Join(", ", p.Items.Select(item =>
        (item.Count is > 1 ? $"{item.Count}x " : "") + (item.Kind == "Nota" ? item.Label ?? "?" : DiagramNode.NameFor(item.Kind)) + (string.IsNullOrWhiteSpace(item.Type) ? "" : $" {item.Type}")))));

    static string Text(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? "";
    static bool IsNumber(string s) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is > 0 and <= 5000;
    static bool IsSection(string s) => double.TryParse(s.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) && n is > 0 and <= 500;
}
