namespace Eendraad.Core.Rendering.Page;

/// <summary>Fixed geometry of a printed page, in points (A4 landscape; A3 is the same drawing scaled).</summary>
public static class PageGeometry
{
    public const float W = 842, H = 595;
    internal const float Left = 24, Right = 828, BusY = 352;
    internal const float PageMargin = 14;
}
