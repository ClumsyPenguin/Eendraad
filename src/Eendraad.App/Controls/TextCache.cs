using System.Globalization;
using Avalonia.Media;

namespace Eendraad.App.Controls;

/// <summary>
/// Remembers laid-out texts. Shaping a text is one of the more expensive things a redraw does, and the same few hundred labels are
/// drawn again and again while the picture is dragged or scrolled.
/// </summary>
internal sealed class TextCache
{
    readonly Dictionary<(string Text, double Size, FontWeight Weight, uint Color), FormattedText> _items = new();
    readonly Dictionary<uint, SolidColorBrush> _brushes = new();

    public FormattedText Get(string text, FontFamily family, FontWeight weight, double size, Color color)
    {
        // texts at slightly different sizes (zooming) would fill the cache with near-duplicates: share the nearest 1/100
        size = Math.Round(size, 2);
        var key = (text, size, weight, color.ToUInt32());
        if (_items.TryGetValue(key, out var hit)) return hit;
        if (_items.Count > 2000) _items.Clear();
        if (!_brushes.TryGetValue(key.Item4, out var brush)) _brushes[key.Item4] = brush = new SolidColorBrush(color);
        return _items[key] = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, weight), size, brush);
    }
}
