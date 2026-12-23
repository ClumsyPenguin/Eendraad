using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Eendraad.App.Views;

/// <summary>Small helpers for building palettes of picture buttons.</summary>
internal static class PaletteBuilder
{
    /// <summary>The picture on a white tile, so black drawings stay readable in the dark theme too.</summary>
    static Border Picture(byte[] png, double width, double height) => new()
    {
        Background = Avalonia.Media.Brushes.White, CornerRadius = new Avalonia.CornerRadius(3), Width = width, Height = height,
        Child = new Image { Source = new Bitmap(new MemoryStream(png)), Stretch = Avalonia.Media.Stretch.Uniform },
    };

    /// <summary>A button showing a picture with a tooltip, used for symbols and furniture.</summary>
    public static Button PictureButton(string name, string tip, byte[] png, double width, double height, Action click, string? caption = null)
    {
        Control content = Picture(png, width, height);
        if (caption != null)
        {
            // the name under the picture, so a tile can be recognised without hovering
            var stack = new StackPanel { Spacing = 1, Width = width };
            stack.Children.Add(content);
            stack.Children.Add(new TextBlock { Text = caption, FontSize = 9.5, Opacity = 0.8, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, TextAlignment = Avalonia.Media.TextAlignment.Center });
            content = stack;
        }
        var button = new Button
        {
            Name = name, Padding = new Avalonia.Thickness(2), Margin = new Avalonia.Thickness(0, 0, 4, 4),
            Width = width + 6, Height = height + 6 + (caption != null ? 14 : 0),
            Content = content,
        };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>A full-width row: picture on the left, name on the right.</summary>
    public static Button LabelledButton(string name, string text, byte[] png, double imageWidth, double imageHeight, Action click)
    {
        // a grid, not a horizontal stack: the name gets the width that is left and wraps in it (Dutch names are long)
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
        row.Children.Add(Picture(png, imageWidth, imageHeight));
        var label = new TextBlock { Text = text, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        var button = new Button
        {
            Name = name, Content = row, Padding = new Avalonia.Thickness(4, 2),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
        };
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>Format of the text a palette button carries when dragged: "furn:&lt;id&gt;" or "node:&lt;id&gt;".</summary>
    public const string FurniturePrefix = "furn:", NodePrefix = "node:", SymbolPrefix = "sym:";

    /// <summary>Lets a palette button be dragged onto a drop target; a plain click still works because a drag needs a few pixels of movement.</summary>
    public static void EnableDrag(Control c, string payload)
    {
        Avalonia.Input.PointerPressedEventArgs? pressed = null;
        Avalonia.Point start = default;
        c.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent, (_, e) =>
        {
            if (e.GetCurrentPoint(c).Properties.IsLeftButtonPressed) { pressed = e; start = e.GetPosition(c); }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        c.AddHandler(Avalonia.Input.InputElement.PointerReleasedEvent, (_, _) => pressed = null,
            Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        c.AddHandler(Avalonia.Input.InputElement.PointerMovedEvent, async (_, e) =>
        {
            if (pressed is not { } press) return;
            var d = e.GetPosition(c) - start;
            if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
            pressed = null;
            var data = new Avalonia.Input.DataTransfer();
            data.Add(Avalonia.Input.DataTransferItem.CreateText(payload));
            await Avalonia.Input.DragDrop.DoDragDropAsync(press, data, Avalonia.Input.DragDropEffects.Copy);
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
    }

    public static Expander Group(string title, Control content, bool open = false) =>
        new() { Header = title, IsExpanded = open, Content = content, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
}
