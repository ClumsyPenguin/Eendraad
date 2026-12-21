namespace Eendraad.Core.Model;

/// <summary>One item on a circuit row, e.g. a switch, a socket or a light, with a label.</summary>
/// <param name="NoteId">Id of the note carrying the label, or "" when the label is the node's own text.</param>
public sealed record AreiItem(DiagramNode Node, string Label, double? NoteX = null, double? NoteY = null, string NoteId = "");

/// <summary>A numbered point on a circuit: a chain of items drawn left to right. Number 0 = unnumbered.</summary>
public sealed record AreiPoint(int Number, List<AreiItem> Items, string Label);

public sealed class AreiCircuit
{
    public required string Letter { get; init; }
    public required string Name { get; init; }
    public required DiagramNode Breaker { get; init; }
    public string BreakerText { get; init; } = "";
    public string CableText { get; init; } = "";

    /// <summary>The cable (Leiding) node of this circuit, if there is one.</summary>
    public DiagramNode? Cable { get; init; }
    public string ShortCircuit { get; init; } = "";

    /// <summary>
    /// True for circuits without a cable whose devices sit on the wire one above the other
    /// (meter, inverter, solar panels). Each device is then one point, drawn as a vertical stack.
    /// </summary>
    public bool IsStack { get; init; }

    public List<AreiPoint> Points { get; } = new();
}

public sealed class AreiBoard
{
    public int Poles { get; init; } = AreiBuilder.Poles;

    public DiagramNode? Differential { get; init; }

    /// <summary>Cable text of the feeder (the cable above the differential), e.g. "XVB 3x10".</summary>
    public string Feeder { get; init; } = "";

    /// <summary>True when a meter (Teller) sits above this board in the diagram.</summary>
    public bool MeterAbove { get; init; }

    /// <summary>The meter (Teller) node above this board and the cable (Leiding) node above its differential, when there are any.</summary>
    public DiagramNode? Meter { get; init; }
    public DiagramNode? FeederCable { get; init; }

    /// <summary>The distribution board (Verdeelbord) the circuits hang on: the busbar on the page.</summary>
    public DiagramNode? BoardNode { get; set; }

    public List<AreiCircuit> Circuits { get; } = new();

    public string DifferentialLine1
    {
        get
        {
            if (Differential == null) return "";
            string A(string k) => Differential.Attributes.TryGetValue(k, out var v) ? v : "";
            var ma = A("VerliesStroomsterkte");
            return string.Join(" - ", new[] { A("VerliesstroomschakelaarType"), ma.Length > 0 ? $"Δ{ma}mA" : "" }.Where(s => s.Length > 0));
        }
    }

    public string DifferentialLine2
    {
        get
        {
            if (Differential == null) return "";
            string A(string k) => Differential.Attributes.TryGetValue(k, out var v) ? v : "";
            return $"{Poles}P - {$"{A("Uitschakelcurve")} {A("NominaleStroomsterkte")}A".Trim()}";
        }
    }

    public string DifferentialText => DifferentialLine1 + (DifferentialLine2.Length > 0 ? "  " + DifferentialLine2 : "");
}

/// <summary>Where a diagram node ended up in the AREI schema: circuit letter and point number.</summary>
public sealed record AreiRef(string Letter, int Point, string Label);

public sealed class AreiDocument
{
    public List<AreiBoard> Boards { get; } = new();
    public IEnumerable<AreiCircuit> Circuits => Boards.SelectMany(b => b.Circuits);

    /// <summary>All circuits ordered by letter (A, B, … Z, AA, …), as in the circuit list.</summary>
    public List<AreiCircuit> CircuitsByLetter() =>
        Circuits.OrderBy(c => c.Letter.Length).ThenBy(c => c.Letter, StringComparer.Ordinal).ToList();

    public Dictionary<string, AreiRef> Refs { get; } = new();
}

public static class AreiBuilder
{
    /// <summary>Number of poles shown on breakers (2 for single-phase 230 V).</summary>
    public const int Poles = 2;   // default when the document says nothing else

    /// <summary>Kinds that sit on the wire of a cable-less circuit, drawn one above the other.</summary>
    static readonly HashSet<string> InlineKinds = ["Teller", "DomoticaModule", "Zonnepaneel", "Omvormer"];

    public static string LetterFor(int index)
    {
        var s = "";
        for (var i = index; i >= 0; i = i / 26 - 1) s = (char)('A' + i % 26) + s;
        return s;
    }

    static string A(DiagramNode n, string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";

    /// <summary>
    /// True for a residual current device: a breaker with a sensitivity, or one without a circuit name that only states its
    /// differential type (its sensitivity is not known yet, for example after an import).
    /// </summary>
    public static bool IsDifferential(DiagramNode n) =>
        n.Kind == "AutomatischeSchakelaar"
        && (A(n, "VerliesStroomsterkte").Length > 0 || (A(n, "VerliesstroomschakelaarType").Length > 0 && A(n, "NaamKring").Length == 0));

    public static AreiDocument Build(IEnumerable<DiagramNode> roots, int poles = Poles)
    {
        var doc = new AreiDocument();
        var pending = new List<(AreiBoard Board, DiagramNode Breaker)>();
        AreiBoard? unprotected = null;                       // holds the circuits that have no differential above them

        // "above" is the board of the closest differential above the node. It is passed down, not remembered, so a circuit drawn
        // after a differential (or after a subboard) is never counted as protected by it.
        void Walk(DiagramNode n, DiagramNode? parent, DiagramNode? meter, AreiBoard? above)
        {
            if (n.Kind == "Teller") meter = n;
            if (IsDifferential(n))
            {
                above = new AreiBoard
                {
                    Differential = n,
                    Feeder = parent?.Kind == "Leiding" ? CableText(parent) : "",
                    MeterAbove = meter != null,
                    Meter = meter,
                    FeederCable = parent?.Kind == "Leiding" ? parent : null,
                    Poles = poles,
                };
                doc.Boards.Add(above);
            }
            else if (n.Kind == "AutomatischeSchakelaar" && A(n, "NaamKring").Length > 0)
            {
                var board = above ?? unprotected;
                if (board == null) { board = unprotected = new AreiBoard { Poles = poles }; doc.Boards.Add(board); }
                board.BoardNode ??= parent;
                pending.Add((board, n));
                return;
            }
            foreach (var c in n.Children.Concat(n.Satellites)) Walk(c, n, meter, above);
        }
        foreach (var r in roots) Walk(r, null, null, null);

        // Letters: a fixed letter (VasteLetter) is kept; every other circuit takes the first free letter.
        var taken = new HashSet<string>(pending.Select(p => A(p.Breaker, "VasteLetter")).Where(l => l.Length > 0), StringComparer.OrdinalIgnoreCase);
        var next = 0;
        foreach (var (board, breaker) in pending)
        {
            var fixedLetter = A(breaker, "VasteLetter");
            string letter;
            if (fixedLetter.Length > 0) letter = fixedLetter.ToUpperInvariant();
            else
            {
                while (taken.Contains(LetterFor(next))) next++;
                letter = LetterFor(next);
                taken.Add(letter);
            }
            board.Circuits.Add(BuildCircuit(breaker, letter, doc, board.Poles));
        }
        return doc;
    }

    static double? NodeOffset(DiagramNode n, string attribute) =>
        n.Attributes.TryGetValue(attribute, out var v) && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;

    static string NoteText(DiagramNode n)
    {
        var note = n.Satellites.Concat(n.Children).FirstOrDefault(x => x.Kind == "Nota");
        var text = note != null ? A(note, "Tekst") : n.Kind != "Nota" ? A(n, "Tekst") : "";
        return text.Replace("\\n", "\n");
    }

    static AreiCircuit BuildCircuit(DiagramNode breaker, string letter, AreiDocument doc, int poles)
    {
        var cable = breaker.Children.FirstOrDefault(c => c.Kind == "Leiding");
        var stack = cable == null && breaker.Children.Any(c => InlineKinds.Contains(c.Kind));
        var c = new AreiCircuit
        {
            Letter = letter,
            Name = A(breaker, "NaamKring").Trim(),
            Breaker = breaker,
            BreakerText = string.Join(" - ", new[]
            {
                $"{poles}P",
                $"{A(breaker, "Uitschakelcurve")} {A(breaker, "NominaleStroomsterkte")}A".Trim(),
            }),
            CableText = cable == null ? "" : CableText(cable),
            Cable = cable,
            ShortCircuit = A(breaker, "Kortsluitstroom"),
            IsStack = stack,
        };

        if (stack)
        {
            // Meter, inverter and panels sit on the wire: one numbered point each (panels are unnumbered).
            var number = 0;
            for (var n = breaker.Children.FirstOrDefault(x => x.Kind != "Nota"); n != null; n = n.Children.FirstOrDefault(x => x.Kind != "Nota"))
            {
                var label = NoteText(n);
                var num = n.Kind == "Zonnepaneel" ? 0 : ++number;
                c.Points.Add(new AreiPoint(num, [new AreiItem(n, label)], label));
                // On situation plans the meter is not drawn and the remaining devices are numbered 1, 2, ...
                if (n.Id.Length > 0 && n.Kind != "Teller") doc.Refs[n.Id] = new AreiRef(letter, c.Points.Count - c.Points.Count(p => p.Items[0].Node.Kind == "Teller"), label.Replace("\n", " "));
            }
            return c;
        }

        var rowsRoot = cable ?? breaker;
        var pointNo = 0;
        foreach (var row in rowsRoot.Children)
        {
            if (row.Kind == "Nota") continue; // a bare note under the cable is a label, not a point
            var items = new List<AreiItem>();
            var label = "";
            for (var n = row; n != null; n = n.Children.FirstOrDefault(x => x.Kind != "Nota"))
            {
                var note = n.Satellites.Concat(n.Children).FirstOrDefault(x => x.Kind == "Nota");
                var text = NoteText(n);
                if (A(n, "HalfWaterdicht") == "Ja" && n.Kind is "Contactdoos" or "Lichtpunt" or "Toestel")
                    text = text.Length > 0 ? text + ", h" : "h";
                if (text.Length > 0) label = text;
                // Offset of a dragged label: stored on the note when there is one, otherwise on the node itself.
                double? ox = note?.PosX ?? NodeOffset(n, "LabelX"), oy = note?.PosY ?? NodeOffset(n, "LabelY");
                items.Add(new AreiItem(n, text, ox, oy, note?.Id ?? ""));
            }
            pointNo++;
            c.Points.Add(new AreiPoint(pointNo, items, label));
            foreach (var it in items) if (it.Node.Id.Length > 0) doc.Refs[it.Node.Id] = new AreiRef(letter, pointNo, it.Label.Replace("\n", " "));
        }
        // Notes directly under the cable (e.g. "Bord garage") label the whole circuit end.
        foreach (var note in rowsRoot.Children.Where(x => x.Kind == "Nota"))
        {
            var text = A(note, "Tekst").Replace("\\n", " ");
            c.Points.Add(new AreiPoint(++pointNo, [new AreiItem(note, text)], text));
            if (note.Id.Length > 0) doc.Refs[note.Id] = new AreiRef(letter, pointNo, text);
        }
        return c;
    }

    /// <summary>"VOB 3G2,5": G when the cable carries a protective conductor, x when it does not.</summary>
    public static string CableText(DiagramNode cable)
    {
        var type = A(cable, "GeleiderType");
        var n = A(cable, "AantalGeleiders");
        var s = A(cable, "GeleiderDoorsnede");
        var earth = A(cable, "Beschermingsgeleider");
        var sep = earth == "Nee" ? "x" : "G";
        return string.Join(" ", new[] { type, n.Length > 0 && s.Length > 0 ? $"{n}{sep}{s}" : "" }.Where(t => t.Length > 0));
    }
}
