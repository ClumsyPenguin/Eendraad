using SkiaSharp;

namespace Eendraad.Core.Rendering;

/// <summary>
/// The typefaces used for everything drawn with Skia (the preview, the PDF, label measuring). On a desktop these are the system's
/// Helvetica; a host without system fonts, such as the browser, supplies its own through <see cref="Use"/>.
/// </summary>
public static class Fonts
{
    static SKTypeface? _regular, _bold;

    public static SKTypeface Regular => _regular ??= SKTypeface.FromFamilyName("Helvetica") ?? SKTypeface.Default;
    public static SKTypeface Bold => _bold ??= SKTypeface.FromFamilyName("Helvetica", SKFontStyle.Bold) ?? SKTypeface.Default;

    /// <summary>Replaces the typefaces (call once at start-up, before anything is drawn).</summary>
    public static void Use(SKTypeface regular, SKTypeface bold) { _regular = regular; _bold = bold; }
}
