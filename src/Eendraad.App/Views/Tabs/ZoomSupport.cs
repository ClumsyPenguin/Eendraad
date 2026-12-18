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
    public static void WireWheelAndPinch(ScrollViewer scroll, Action<double> zoomBy, Func<Point, PointerType, bool>? emptyAt = null)
    {
        scroll.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) =>
        {
            if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Meta)) return;
            zoomBy(e.Delta.Y > 0 ? 1.1 : 1 / 1.1);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        WireMiddleButtonPan(scroll, emptyAt);
        double pinch = 1;
        scroll.GestureRecognizers.Add(new PinchGestureRecognizer());
        scroll.AddHandler(InputElement.PinchEvent, (_, e) => { zoomBy(e.Scale / pinch); pinch = e.Scale; });
        scroll.AddHandler(InputElement.PinchEndedEvent, (_, _) => pinch = 1);
    }

    /// <summary>
    /// Moves the picture by dragging: with the middle mouse button anywhere, or with the left button on empty canvas
    /// (<paramref name="emptyAt"/> says whether a point of the content is empty for the kind of pointer: a pen never pans, it acts). A left press that does not move is still an ordinary click.
    /// </summary>
    public static void WireMiddleButtonPan(ScrollViewer scroll, Func<Point, PointerType, bool>? emptyAt = null)
    {
        Point? start = null; Vector from = default; bool middle = false, moving = false;
        const Avalonia.Interactivity.RoutingStrategies both = Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble;
        scroll.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            var props = e.GetCurrentPoint(scroll).Properties;
            middle = props.IsMiddleButtonPressed;
            var left = props.IsLeftButtonPressed && emptyAt != null && scroll.Content is Visual content && emptyAt(e.GetPosition(content), e.Pointer.Type);
            if (!middle && !left) return;
            start = e.GetPosition(scroll); from = scroll.Offset; moving = middle;
            if (middle) { e.Pointer.Capture(scroll); scroll.Cursor = new Cursor(StandardCursorType.SizeAll); e.Handled = true; }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        scroll.AddHandler(InputElement.PointerMovedEvent, (_, e) =>
        {
            if (start is not { } s) return;
            var d = e.GetPosition(scroll) - s;
            if (!moving)
            {
                if (Math.Abs(d.X) < 4 && Math.Abs(d.Y) < 4) return;       // still a click
                moving = true; e.Pointer.Capture(scroll); scroll.Cursor = new Cursor(StandardCursorType.SizeAll);
            }
            scroll.Offset = new Vector(
                Math.Clamp(from.X - d.X, 0, Math.Max(0, scroll.Extent.Width - scroll.Viewport.Width)),
                Math.Clamp(from.Y - d.Y, 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));
            e.Handled = true;
        }, both, handledEventsToo: true);
        scroll.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
        {
            if (start == null) return;
            var wasMoving = moving;
            start = null; moving = false;
            if (!wasMoving) return;
            e.Pointer.Capture(null);
            scroll.Cursor = Cursor.Default;
            e.Handled = true;
        }, both, handledEventsToo: true);
    }
}
