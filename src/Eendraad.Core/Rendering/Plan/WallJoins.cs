namespace Eendraad.Core.Rendering.Plan;

/// <summary>How walls meet, shared by the screen, print and SVG drawings.</summary>
public static class WallJoins
{
    const double Near = 10; // mm

    /// <summary>
    /// The thickness of the wall that turns away from each end of <paramref name="wall"/>, or 0 where none does. A wall is drawn
    /// past such an end by half of that, so a corner is filled instead of notched.
    /// </summary>
    public static (double Start, double End) Corners(PlanElement wall, IReadOnlyList<PlanElement> elements)
    {
        double At(Pt end) => elements
            .Where(o => o.Kind == PlanElementKind.Wall && !ReferenceEquals(o, wall) && !Parallel(o, wall)
                        && (Distance(end, o.P1) < Near || Distance(end, o.P2) < Near))
            .Select(o => o.Thickness).DefaultIfEmpty(0).Max();
        return (At(wall.P1), At(wall.P2));
    }

    /// <summary>The wall's line, lengthened by the given amounts at its two ends.</summary>
    public static (Pt A, Pt B) Extend(PlanElement wall, double start, double end)
    {
        var length = Distance(wall.P1, wall.P2);
        if (length < 1) return (wall.P1, wall.P2);
        double ux = (wall.P2.X - wall.P1.X) / length, uy = (wall.P2.Y - wall.P1.Y) / length;
        return (new Pt(wall.P1.X - ux * start, wall.P1.Y - uy * start), new Pt(wall.P2.X + ux * end, wall.P2.Y + uy * end));
    }

    /// <summary>The thickness of the wall a door stands in (its own when it stands in none), so that its gap cuts right through.</summary>
    public static double GapThickness(PlanElement door, IReadOnlyList<PlanElement> elements)
    {
        var middle = new Pt((door.P1.X + door.P2.X) / 2, (door.P1.Y + door.P2.Y) / 2);
        return elements.Where(w => w.Kind == PlanElementKind.Wall && Parallel(w, door) && DistanceTo(w, middle) < w.Thickness / 2)
            .Select(w => w.Thickness).Append(door.Thickness).Max();
    }

    static double Distance(Pt a, Pt b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    static bool Parallel(PlanElement a, PlanElement b)
    {
        double ax = a.P2.X - a.P1.X, ay = a.P2.Y - a.P1.Y, bx = b.P2.X - b.P1.X, by = b.P2.Y - b.P1.Y;
        return Math.Abs(ax * by - ay * bx) <= 0.1 * Distance(a.P1, a.P2) * Distance(b.P1, b.P2);
    }

    static double DistanceTo(PlanElement w, Pt p)
    {
        double dx = w.P2.X - w.P1.X, dy = w.P2.Y - w.P1.Y, l2 = dx * dx + dy * dy;
        var t = l2 < 1 ? 0 : Math.Clamp(((p.X - w.P1.X) * dx + (p.Y - w.P1.Y) * dy) / l2, 0, 1);
        return Distance(p, new Pt(w.P1.X + t * dx, w.P1.Y + t * dy));
    }
}
