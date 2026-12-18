namespace Eendraad.Core.Rendering.Symbols;

/// <summary>
/// Original single-line symbols drawn for this project, loosely following common
/// AREI/IEC conventions. Each symbol is stroke-only path data in a 24x24 box.
/// </summary>
// Socket, boiler and the fluorescent-tube convention follow the geometry of Stein Heselmans'
// openscad-AREI library (MIT, https://github.com/SteinHeselmans/openscad-AREI); see THIRD_PARTY_NOTICES.md.
public static class SymbolLibrary
{
    public const double Size = 24;

    static readonly Dictionary<string, string[]> Symbols = new();

    static SymbolLibrary()
    {
        Symbols["AutomatischeSchakelaar"] = ["M12,2 V8", "M12,8 L18,16", "M9,16 H15", "M12,16 V22"];
        Symbols["Verdeelbord"] = ["M3,3 H21 V21 H3 Z", "M3,12 H21", "M8,6 V9", "M12,6 V9", "M16,6 V9"];
        Symbols["Teller"] = ["M3,3 H21 V21 H3 Z", "M8,16 V8 L12,13 L16,8 V16"];
        Symbols["Contactdoos"] = ["M2,12 H5", "M5,6 V18", "M11.5,5.5 A6.5,6.5 0 0 0 11.5,18.5", "M11.5,4.5 V6", "M11.5,18 V19.5"];
        Symbols["Schakelaar"] = ["M2,16 H8", "M11,16 m-3,0 a3,3 0 1,0 6,0 a3,3 0 1,0 -6,0", "M13,14 L19,5 H22", "M14,16 H22"];
        Symbols["Lichtpunt"] = ["M5,5 L19,19", "M19,5 L5,19"];
        Symbols["Motor"] = ["M12,12 m-9,0 a9,9 0 1,0 18,0 a9,9 0 1,0 -18,0", "M7,16 V8 L12,13 L17,8 V16"];
        Symbols["Aarding"] = ["M12,2 V10", "M5,10 H19", "M8,14 H16", "M11,18 H13"];
        Symbols["Aardingsstrip"] = ["M3,12 H21", "M6,12 V19", "M12,12 V19", "M18,12 V19"];
        Symbols["Leiding"] = ["M2,12 H22", "M8,8 L12,16", "M12,8 L16,16"];
        Symbols["Zonnepaneel"] = ["M3,5 H21 V19 H3 Z", "M3,12 H21", "M9,5 V19", "M15,5 V19"];
        Symbols["Toestel"] = ["M3,5 H21 V19 H3 Z", "M7,12 H17"];
        Symbols["DomoticaModule"] = ["M3,5 H21 V19 H3 Z", "M7,15 L12,8 L17,15 Z"];
        Symbols["Nota"] = ["M4,6 H20", "M4,12 H20", "M4,18 H14"];

        const string Circle = "M12,12 m-8,0 a8,8 0 1,0 16,0 a8,8 0 1,0 -16,0";
        Symbols["Batterij"] = ["M3,8 H21 V16 H3 Z", "M6,12 H10", "M8,10 V14", "M14,12 H18"];
        Symbols["Bewegingsdetector"] = ["M4,18 A8,8 0 0 1 20,18", "M4,18 H20", "M12,18 V10"];
        Symbols["Branddetector"] = ["M12,4 L21,20 H3 Z", "M12,10 V15", "M12,17.5 V18"];
        Symbols["Camera"] = ["M3,8 H15 V16 H3 Z", "M15,12 L21,8 V16 Z"];
        Symbols["Deurslot"] = ["M4,10 H20 V20 H4 Z", "M8,10 V7 A4,4 0 0 1 16,7 V10"];
        Symbols["Drukknop"] = [Circle, "M12,12 m-3,0 a3,3 0 1,0 6,0 a3,3 0 1,0 -6,0"];
        Symbols["Energiebron"] = [Circle, "M12,4 V8", "M12,16 V20", "M8,12 H16"];
        Symbols["Garagepoort"] = ["M3,20 V8 L12,3 L21,8 V20", "M7,20 V12 H17 V20", "M7,15 H17"];
        Symbols["Intercom"] = ["M4,4 H20 V20 H4 Z", "M8,9 H16", "M8,13 H16", "M8,17 H12"];
        Symbols["Ketel"] = ["M4,4 H20 V20 H4 Z", "M9,17 Q9,12 12,7 Q15,12 15,17 Z"];
        Symbols["Luidspreker"] = ["M4,9 H9 L15,4 V20 L9,15 H4 Z"];
        Symbols["Geluidsbron"] = ["M4,10 H8 V14 H4 Z", "M8,10 L14,6 V18 L8,14", "M17,9 A4,4 0 0 1 17,15"];
        Symbols["Microfoon"] = ["M9,4 H15 V12 A3,3 0 0 1 9,12 Z", "M5,12 A7,7 0 0 0 19,12", "M12,19 V22"];
        Symbols["Monitor"] = ["M3,5 H21 V16 H3 Z", "M9,20 H15", "M12,16 V20"];
        Symbols["Touchscreen"] = ["M3,5 H21 V16 H3 Z", "M9,20 H15", "M12,16 V20", "M10,8 L14,12"];
        Symbols["Omvormer"] = ["M3,5 H21 V19 H3 Z", "M3,19 L21,5", "M6,9 H10", "M13,17 Q15,14 17,17"];
        Symbols["Overspanningsbeveiliging"] = ["M3,6 H21 V18 H3 Z", "M13,7 L9,13 H15 L11,19"];
        Symbols["Pomp"] = [Circle, "M12,4 L20,12", "M12,20 L20,12"];
        Symbols["Relais"] = ["M3,8 H21 V16 H3 Z", "M3,8 L21,16"];
        Symbols["Smeltveiligheid"] = ["M2,12 H22", "M6,9 H18 V15 H6 Z"];
        Symbols["Stekker"] = ["M7,8 H17 V14 A5,5 0 0 1 7,14 Z", "M9,3 V8", "M15,3 V8"];
        Symbols["Transformator"] = ["M9,12 m-6,0 a6,6 0 1,0 12,0 a6,6 0 1,0 -12,0", "M15,12 m-6,0 a6,6 0 1,0 12,0 a6,6 0 1,0 -12,0"];
        Symbols["Ventiel"] = ["M4,6 L20,18 V6 L4,18 Z"];
        Symbols["Verwarmingstoestel"] = ["M3,4 H21 V20 H3 Z", "M5,12 L8,8 L11,16 L14,8 L17,16 L19,12"];
        Symbols["Voorschakelapparaat"] = ["M3,8 H21 V16 H3 Z", "M6,12 H18"];
        Symbols["Aansluitklem"] = ["M12,12 m-4,0 a4,4 0 1,0 8,0 a4,4 0 1,0 -8,0", "M2,12 H8", "M16,12 H22"];
        Symbols["Aftakkast"] = ["M4,4 H20 V20 H4 Z", "M4,12 H20", "M12,12 V20"];
        Symbols["Kiezer"] = [Circle, "M7,17 L12,12 L17,7"];
        Symbols["Beveiligingscontact"] = ["M3,3 H21 V21 H3 Z", "M5,16 H10 L16,8", "M16,16 H19"];
        Symbols["Trillingsdetector"] = ["M3,12 H7 L9,6 L12,18 L15,6 L17,12 H21"];
        Symbols["Boiler"] = ["M12,12 m-9,0 a9,9 0 1,0 18,0 a9,9 0 1,0 -18,0", "M7,7 V17", "M12,3 V21", "M17,7 V17"];
        Symbols["Slot"] = ["M4,10 H20 V20 H4 Z", "M8,10 V7 A4,4 0 0 1 16,7 V10"];
    }

    /// <summary>Kinds that have a dedicated symbol, sorted by name.</summary>
    public static IReadOnlyList<string> Known => Symbols.Keys.Order().ToList();

    public static IReadOnlyList<string> Get(string kind) =>
        Symbols.TryGetValue(kind, out var s) ? s : ["M3,3 H21 V21 H3 Z"];
}
