using System.Xml.Linq;

namespace Eendraad.Core.Document;

/// <summary>A user-editable document field addressed by path ("Klant/Adres/Straat" or "@Papierformaat" for a root attribute).</summary>
public sealed record DocField(string Group, string Label, string Path);

public static class DocFields
{
    public const string DefaultCurrent = "2 x 230V ~ 50Hz";

    /// <summary>Supported supply types; the number of breaker poles follows from the type.</summary>
    public static readonly string[] CurrentTypes = ["2 x 230V ~ 50Hz", "3 x 230V ~ 50Hz", "3 x 400V ~ 50Hz", "3N x 400V ~ 50Hz"];

    public static readonly string[] NetSystems = ["TN", "TT", "IT"];

    /// <summary>2 for single phase, 3 for three phases without neutral, 4 for three phases with neutral.</summary>
    public static int PolesFor(string current)
    {
        var c = (current ?? "").Trim();
        if (c.StartsWith("3N", StringComparison.OrdinalIgnoreCase) || c.StartsWith("4", StringComparison.Ordinal)) return 4;
        if (c.StartsWith("3", StringComparison.Ordinal)) return 3;
        return 2;
    }

    public static readonly IReadOnlyList<DocField> All =
    [
        new("Installer", "Name", "Installateur/Naam"),
        new("Installer", "Street", "Installateur/Adres/Straat"),
        new("Installer", "Postcode", "Installateur/Adres/Postcode"),
        new("Installer", "Town", "Installateur/Adres/Gemeente"),
        new("Installer", "Country", "Installateur/Adres/Land"),
        new("Client", "Name", "Klant/Naam"),
        new("Client", "Email", "Klant/Email"),
        new("Client", "Street", "Klant/Adres/Straat"),
        new("Client", "Number", "Klant/Adres/Nummer"),
        new("Client", "Postcode", "Klant/Adres/Postcode"),
        new("Client", "Town", "Klant/Adres/Gemeente"),
        new("Client", "Country", "Klant/Adres/Land"),
        new("Site", "Street", "Klant/Werfadres/Straat"),
        new("Site", "Number", "Klant/Werfadres/Nummer"),
        new("Site", "Postcode", "Klant/Werfadres/Postcode"),
        new("Site", "Town", "Klant/Werfadres/Gemeente"),
        new("Inspection body", "Name", "Controleorganisme/Naam"),
        new("User", "Name", "Gebruiker/@Naam"),
    ];

    public static readonly string[] PaperSizes = ["A4", "A3"];
}

public sealed record DocumentInfo(string Paper, bool PrintDate, string Date, string Version, bool SortAlphabetically,
    string Installer, string Client, string ClientAddress, string SiteAddress, string User, bool SymbolsInParts = true, string InstallerAddress = "",
    string Current = DocFields.DefaultCurrent, string NetSystem = "TN", bool PrintNetSystem = false)
{
    /// <summary>Number of poles drawn on breakers, from the supply type.</summary>
    public int Poles => DocFields.PolesFor(Current);

    public static string Get(DraadDocument doc, string path)
    {
        var el = ResolveElement(doc.Root, path, create: false, out var attr);
        if (el == null) return "";
        return attr != null ? el.Attribute(attr)?.Value ?? "" : el.Value;
    }

    internal static XElement? ResolveElement(XElement root, string path, bool create, out string? attr)
    {
        attr = null;
        var parts = path.Split('/');
        var cur = root;
        for (var i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            if (p.StartsWith('@')) { attr = p[1..]; return cur; }
            if (i == 0 && p.StartsWith('@')) { attr = p[1..]; return cur; }
            var next = cur.Element(p);
            if (next == null)
            {
                if (!create) return null;
                next = new XElement(p);
                cur.Add(next);
            }
            cur = next;
        }
        return cur;
    }

    static string Address(DraadDocument d, string prefix)
    {
        string G(string f) => Get(d, $"{prefix}/{f}");
        var street = $"{G("Straat")} {G("Nummer")}".Trim();
        var town = $"{G("Postcode")} {G("Gemeente")}".Trim();
        return string.Join(", ", new[] { street, town }.Where(s => s.Length > 0));
    }

    public static DocumentInfo Read(DraadDocument d)
    {
        var r = d.Root;
        string A(string n) => r.Attribute(n)?.Value ?? "";
        var paper = A("Papierformaat");
        DateTime.TryParse(A("Datum"), System.Globalization.CultureInfo.InvariantCulture, out var date);
        var version = A("PrintVersie") == "Automatisch" ? A("VersieAutomatisch") : A("PrintVersie");
        return new DocumentInfo(
            DocFields.PaperSizes.Contains(paper) ? paper : "A4",
            A("PrintDatum") == "true",
            date == default ? "" : date.ToString("yyyy-MM-dd"),
            version,
            A("LijstKringenSorteerMethode") == "Alfabetisch",
            Get(d, "Installateur/Naam"), Get(d, "Klant/Naam"),
            Address(d, "Klant/Adres"), Address(d, "Klant/Werfadres"), Get(d, "Gebruiker/@Naam"),
            A("SymbolenInMateriaallijst") != "false", Address(d, "Installateur/Adres"),
            A("Stroomtype") is { Length: > 0 } st ? st : Get(d, "Stroomtype") is { Length: > 0 } st2 ? st2 : DocFields.DefaultCurrent,
            A("NetSysteem") is { Length: > 0 } ns ? ns : "TN",
            A("PrintNetSysteem") == "true");
    }
}
