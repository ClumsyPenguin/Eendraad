using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Eendraad.App.Views.Tabs;

/// <summary>A tab whose content can be zoomed.</summary>
public interface IZoomTab
{
    void ZoomBy(double factor);
    void Fit();
}

/// <summary>Shared zoom plumbing for scrolled views.</summary>
public static class ZoomSupport
{
    public const double Step = 1.25;

    public static Size ViewportOf(ScrollViewer sv) =>
        sv.Viewport.Width > 50 && sv.Viewport.Height > 50 ? sv.Viewport : new Size(900, 600);

    /// <summary>Ctrl/Cmd + wheel anywhere over the scroll area, and trackpad pinch.</summary>
    public static void WireWheelAndPinch(ScrollViewer scroll, Action<double> zoomBy)
    {
        scroll.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) =>
        {
            if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Meta)) return;
            zoomBy(e.Delta.Y > 0 ? 1.1 : 1 / 1.1);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        double pinch = 1;
        scroll.GestureRecognizers.Add(new PinchGestureRecognizer());
        scroll.AddHandler(InputElement.PinchEvent, (_, e) => { zoomBy(e.Scale / pinch); pinch = e.Scale; });
        scroll.AddHandler(InputElement.PinchEndedEvent, (_, _) => pinch = 1);
    }
}
