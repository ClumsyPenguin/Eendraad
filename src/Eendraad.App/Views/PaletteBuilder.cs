using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Eendraad.App.Views;

/// <summary>Small helpers for building palettes of picture buttons.</summary>
internal static class PaletteBuilder
{
    /// <summary>A button showing a picture with a tooltip, used for symbols and furniture.</summary>
    public static Button PictureButton(string name, string tip, byte[] png, double width, double height, Action click)
    {
        var button = new Button
        {
            Name = name, Padding = new Avalonia.Thickness(2), Margin = new Avalonia.Thickness(0, 0, 4, 4),
            Width = width + 6, Height = height + 6,
            Content = new Image { Source = new Bitmap(new MemoryStream(png)), Width = width, Height = height, Stretch = Avalonia.Media.Stretch.Uniform },
        };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => click();
        return button;
    }

    public static Expander Group(string title, Control content, bool open = false) =>
        new() { Header = title, IsExpanded = open, Content = content, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
}
