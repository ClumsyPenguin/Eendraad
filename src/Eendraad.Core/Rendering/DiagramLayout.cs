namespace Eendraad.Core.Rendering;

public sealed record PlacedNode(DiagramNode Node, double X, double Y, double W, double H, PlacedNode? Parent, bool IsSatellite);

/// <summary>Simple left-to-right tidy tree: depth sets X, leaves stack along Y.</summary>
public static class DiagramLayout
{
    public const double NodeW = 130, NodeH = 36, GapX = 40, GapY = 14;

    public static List<PlacedNode> Layout(IEnumerable<DiagramNode> roots)
    {
        var placed = new List<PlacedNode>();
        double nextY = 0;
        foreach (var r in roots)
        {
            Place(r, 0, null, false, ref nextY, placed);
            nextY += GapY * 2;
        }
        return placed;
    }

    static double Place(DiagramNode n, int depth, PlacedNode? parent, bool sat, ref double nextY, List<PlacedNode> placed)
    {
        var slot = placed.Count;
        placed.Add(null!);
        var kids = n.Children.Select(c => (c, false)).Concat(n.Satellites.Select(c => (c, true))).ToList();
        var ys = new List<double>();
        var self = new PlacedNode(n, depth * (NodeW + GapX), 0, NodeW, NodeH, parent, sat);
        foreach (var (c, s) in kids)
            ys.Add(Place(c, depth + 1, self, s, ref nextY, placed));
        double y;
        if (ys.Count == 0) { y = nextY; nextY += NodeH + GapY; }
        else y = (ys.Min() + ys.Max()) / 2;
        placed[slot] = self with { Y = y };
        // children captured the pre-Y 'self'; fix parent links for connector drawing
        for (var i = slot + 1; i < placed.Count; i++)
            if (ReferenceEquals(placed[i].Parent, self)) placed[i] = placed[i] with { Parent = placed[slot] };
        return y;
    }
}
