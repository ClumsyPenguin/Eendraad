using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.App.Views;

/// <summary>How the symbol variants are grouped in the palettes (side panel and floor plan).</summary>
internal static class SymbolCategories
{
    public static readonly string[] Order = ["Sockets", "Switches", "Lights", "Appliances"];

    public static string Of(SymbolVariant v) => v.Kind switch
    {
        "Contactdoos" => "Sockets",
        "Schakelaar" => "Switches",
        "Lichtpunt" => "Lights",
        _ => "Appliances",                       // appliances, motor, solar panel, domotics module, meter
    };

    public static string Title(string category) => Loc.T(category == "Appliances" ? "Appliances & equipment" : category);
}
