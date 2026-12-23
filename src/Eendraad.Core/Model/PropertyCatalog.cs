namespace Eendraad.Core.Model;

public enum PropertyKind
{
    /// <summary>One of a fixed set of values defined by the file format; nothing else is offered.</summary>
    Choice,
    /// <summary>A suggestion list; other values may be typed.</summary>
    Suggest,
    /// <summary>"Ja" / "Nee".</summary>
    Flag,
    /// <summary>A number written as text.</summary>
    Number,
    /// <summary>Free text.</summary>
    Text,
}

/// <summary>One editable property of a diagram node: which attribute, how to label it and what it can be.</summary>
public sealed record PropertyDef(string Attribute, string Label, PropertyKind Kind, IReadOnlyList<string>? Choices = null);

/// <summary>
/// What can be edited on each kind of node, with the allowed values taken from the file format.
/// The side panel builds its controls from this, so adding a property here is all that is needed.
/// </summary>
public static class PropertyCatalog
{
    static PropertyDef Choice(string attr, string label, params string[] values) => new(attr, label, PropertyKind.Choice, values);
    static PropertyDef Suggest(string attr, string label, params string[] values) => new(attr, label, PropertyKind.Suggest, values);
    static PropertyDef Flag(string attr, string label) => new(attr, label, PropertyKind.Flag);
    static PropertyDef Text(string attr, string label) => new(attr, label, PropertyKind.Text);
    static PropertyDef Number(string attr, string label) => new(attr, label, PropertyKind.Number);

    static readonly PropertyDef Placement = Choice("PlaatsingOpLeiding", "Placement on the cable", "Haaks", "Evenwijdig");
    static readonly PropertyDef Label = Text("Tekst", "Label");
    static readonly PropertyDef Splash = Flag("HalfWaterdicht", "Half waterproof");

    static readonly Dictionary<string, PropertyDef[]> ByKind = new()
    {
        ["Contactdoos"] =
        [
            Choice("Aantal", "Number of sockets", "Een", "Twee", "Drie", "Vier", "Vijf", "Zes", "Zeven", "Acht", "Negen", "Tien"),
            Splash, Placement, Label,
            Choice("IngebouwdeSchakelaar", "Built-in switch", "NietGespecifieerd", "Enkelpolig", "Dubbelpolig"), Flag("IngebouwdeTransformator", "Built-in transformer"),
        ],
        ["Schakelaar"] =
        [
            Choice("Type", "Type", "Gewoon", "Wissel", "Kruis", "DubbeleAansteking", "DubbeleWissel"),
            Choice("AantalPolen", "Poles", "Enkelpolig", "Dubbelpolig", "Driepolig", "Vierpolig"),
            Flag("Dimmer", "Dimmer"), Flag("Trekschakelaar", "Pull switch"), Flag("Verklikkerlamp", "Indicator lamp"),
            Flag("VertraagdeOpening", "Delayed opening"), Flag("Signalisatielamp", "Signal lamp"),
            Splash, Placement, Label,
        ],
        ["Drukknop"] =
        [
            Flag("Verklikkerlamp", "Indicator lamp"), Flag("Afgeschermd", "Guarded (break glass)"), Flag("Dimmer", "Dimmer"), Flag("Rolluikdrukknop", "Shutter button"),
            Number("AantalKnoppen", "Number of buttons"), Splash, Label,
        ],
        ["Geluidsbron"] = [Choice("Type", "Type", "Bel", "Zoemer", "Hoorn", "Sirene"), Flag("Autonoom", "Stand-alone"), Number("Aantal", "Number"), Label],
        ["Verwarmingstoestel"] = [Flag("Accumulatie", "Heat storage"), Flag("Ventilator", "Built-in fan"), Label],
        ["Smeltveiligheid"] = [Suggest("Type", "Type", "gG", "aM", "gL"), Suggest("NominaleStroomsterkte", "Rating (A)", "6", "10", "16", "20", "25", "32", "40", "63"), Choice("AantalPolen", "Poles", "Enkelpolig", "Dubbelpolig", "Driepolig", "Vierpolig")],
        ["Slot"] = [Choice("Type", "Type", "Codeslot", "Inschakelslot", "Tijdslot"), Number("Aantal", "Number"), Label],
        ["Bewegingsdetector"] = [Choice("Type", "Type", "Gericht", "Gespreid", "Rondom", "Algemeen"), Flag("Infrarood", "Infrared"), Flag("Ultrasoon", "Ultrasonic"), Flag("Radar", "Radar"), Number("Aantal", "Number"), Label],
        ["Transformator"] = [Flag("Beschermingstransformator", "Isolating transformer"), Flag("Kortsluitvast", "Short-circuit proof"), Label],
        ["Boiler"] = [Flag("Accumulatie", "Heat storage"), Label],
        ["Lichtpunt"] =
        [
            Choice("Type", "Type", "TL", "Spot", "LED", "LEDStrip", "Signalisatielamp"),
            Number("Aantal", "Number of lights"),
            Flag("Wandverlichting", "Wall light"), Splash, Flag("IngebouwdeSchakelaar", "Built-in switch"),
            Choice("NoodverlivhtingType", "Emergency lighting", "Nee", "Centraal", "Decentraal"),
            Choice("IngebouwdeSensor", "Built-in sensor", "Geen", "Infrarood"),
            Label,
        ],
        ["Toestel"] =
        [
            Choice("Type", "Appliance", "Kookfornuis", "Microgolfoven", "ElektrischeOven", "Wasmachine", "Droogkast", "Vaatwasmachine",
                "Koelkast", "Diepvriezer", "Ventilator", "Stoomoven", "LaadpuntAuto", "LaadpuntAuto2"),
            Placement, Label,
        ],
        ["Leiding"] =
        [
            Suggest("GeleiderType", "Cable type", "VOB", "XVB", "EXVB", "XVB-F2", "EXVB-F2", "XVB Cca", "EXVB Cca", "EAXVB", "XGB", "H07V-U", "H07V-R", "H07V-K", "H07RN-F", "H05VV-F", "YMvK", "EXAS"),
            Suggest("AantalGeleiders", "Conductors", "2", "3", "4", "5"),
            Suggest("GeleiderDoorsnede", "Cross-section (mm²)", "1,5", "2,5", "4", "6", "10", "16", "25", "35"),
            Choice("Plaatsing", "Installation", "Ondergronds", "Luchtleiding", "InWand", "OpWand"),
            Flag("InBuis", "In conduit"), Flag("Beschermingsgeleider", "Protective conductor"), Flag("Nulgeleider", "Neutral conductor"),
        ],
        ["AutomatischeSchakelaar"] =
        [
            Text("NaamKring", "Circuit name"),
            Suggest("NominaleStroomsterkte", "Rating (A)", "6", "10", "16", "20", "25", "32", "40", "50", "63"),
            Suggest("Uitschakelcurve", "Curve", "B", "C", "D"),
            Suggest("Kortsluitstroom", "Breaking capacity (A)", "3000", "4500", "6000", "10000"),
            Suggest("VerliesStroomsterkte", "Differential (mA)", "10", "30", "100", "300", "500"),
            Suggest("VerliesstroomschakelaarType", "Differential type", "Type A", "Type AC", "Type B", "Type F"),
            Text("VasteLetter", "Fixed letter"),
            Flag("StartNieuwePagina", "Start a new page"),
        ],
        ["DomoticaModule"] =
        [
            Choice("SymboolIngang", "Input symbol", "Geen", "AC", "DC"),
            Choice("SymboolUitgangen", "Output symbol", "Geen", "AC", "DC"),
            Label,
        ],
        ["StartNode"] = [],
        ["Nota"] = [Text("Tekst", "Text"), Suggest("TekstGrootte", "Text size", "3", "4", "5", "6")],
    };

    static readonly Dictionary<string, string> ValueNames = new()
    {
        ["Een"] = "1",
        ["Twee"] = "2",
        ["Drie"] = "3",
        ["Vier"] = "4",
        ["Vijf"] = "5",
        ["Zes"] = "6",
        ["Zeven"] = "7",
        ["Acht"] = "8",
        ["Negen"] = "9",
        ["Tien"] = "10",
        ["NietGespecifieerd"] = "Not specified",
        ["Enkelpolig"] = "1-pole",
        ["Dubbelpolig"] = "2-pole",
        ["Driepolig"] = "3-pole",
        ["Vierpolig"] = "4-pole",
        ["Haaks"] = "Perpendicular",
        ["Evenwijdig"] = "Parallel",
        ["Gewoon"] = "Single switch",
        ["Wissel"] = "Two-way",
        ["Kruis"] = "Intermediate",
        ["DubbeleAansteking"] = "Double switch",
        ["DubbeleWissel"] = "Double two-way",
        ["Bel"] = "Bell",
        ["Zoemer"] = "Buzzer",
        ["Hoorn"] = "Horn",
        ["Sirene"] = "Siren",
        ["Codeslot"] = "Code lock",
        ["Inschakelslot"] = "Switch-on lock",
        ["Tijdslot"] = "Time lock",
        ["Gericht"] = "Directional",
        ["Gespreid"] = "Wide angle",
        ["Rondom"] = "All round",
        ["Algemeen"] = "General",
        ["TL"] = "Fluorescent tube",
        ["LEDStrip"] = "LED strip",
        ["Signalisatielamp"] = "Signal lamp",
        ["Nee"] = "No",
        ["Centraal"] = "Central",
        ["Decentraal"] = "Self-contained",
        ["Geen"] = "None",
        ["Infrarood"] = "Infrared",
        ["Kookfornuis"] = "Cooker",
        ["Microgolfoven"] = "Microwave",
        ["ElektrischeOven"] = "Electric oven",
        ["Wasmachine"] = "Washing machine",
        ["Droogkast"] = "Tumble dryer",
        ["Vaatwasmachine"] = "Dishwasher",
        ["Koelkast"] = "Fridge",
        ["Diepvriezer"] = "Freezer",
        ["Ventilator"] = "Fan",
        ["Stoomoven"] = "Steam oven",
        ["LaadpuntAuto"] = "Car charging point",
        ["LaadpuntAuto2"] = "Car charging point (2)",
        ["Ondergronds"] = "Underground",
        ["Luchtleiding"] = "Overhead line",
        ["InWand"] = "In the wall",
        ["OpWand"] = "On the wall",
        ["RechtsDraaiend"] = "Opens to the right",
        ["LinksDraaiend"] = "Opens to the left",
        ["Gat"] = "Opening without a door",
    };

    /// <summary>What a stored value is called on screen (in English, before translation). The file keeps its own words.</summary>
    public static string ValueName(string value) => ValueNames.GetValueOrDefault(value, value);

    /// <summary>Every such name (for the translation completeness test).</summary>
    public static IEnumerable<string> AllValueNames => ValueNames.Values.Where(v => !int.TryParse(v, out _)).Distinct();

    /// <summary>Attributes that are layout bookkeeping and not worth showing.</summary>
    public static readonly IReadOnlySet<string> Hidden = new HashSet<string> { "Id", "Width", "Height", "LabelX", "LabelY" };

    /// <summary>Every label shown in the property panel (for the translation completeness test).</summary>
    public static IEnumerable<string> AllLabels => ByKind.Values.SelectMany(d => d).Select(d => d.Label).Distinct();

    /// <summary>The editable properties of a kind (a plain label for kinds without a specific list).</summary>
    public static IReadOnlyList<PropertyDef> For(string kind) =>
        ByKind.TryGetValue(kind, out var defs) ? defs : [Label];
}
