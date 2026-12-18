using System.Globalization;
using System.Net;
using System.Text;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.Core.Rendering;

public static class SvgExport
{
    public static string Render(IReadOnlyList<PlacedNode> nodes)
    {
        var inv = CultureInfo.InvariantCulture;
        double w = nodes.Count == 0 ? 100 : nodes.Max(n => n.X + n.W) + 20;
        double h = nodes.Count == 0 ? 100 : nodes.Max(n => n.Y + n.H) + 20;
        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{w.ToString("0", inv)}\" height=\"{h.ToString("0", inv)}\" font-family=\"sans-serif\" font-size=\"10\">");
        sb.AppendLine("<rect width=\"100%\" height=\"100%\" fill=\"white\"/>");
        foreach (var n in nodes.Where(n => n.Parent != null))
        {
            var p = n.Parent!;
            var x1 = 10 + p.X + p.W; var y1 = 10 + p.Y + p.H / 2; var x2 = 10 + n.X; var y2 = 10 + n.Y + n.H / 2;
            var dash = n.IsSatellite ? " stroke-dasharray=\"4 3\"" : "";
            sb.AppendLine($"<path d=\"M{x1.ToString("0.#", inv)},{y1.ToString("0.#", inv)} H{((x1 + x2) / 2).ToString("0.#", inv)} V{y2.ToString("0.#", inv)} H{x2.ToString("0.#", inv)}\" fill=\"none\" stroke=\"#444\"{dash}/>");
        }
        foreach (var n in nodes)
        {
            var x = (10 + n.X).ToString("0.#", inv); var y = (10 + n.Y).ToString("0.#", inv);
            sb.AppendLine($"<rect x=\"{x}\" y=\"{y}\" width=\"{n.W}\" height=\"{n.H}\" rx=\"4\" fill=\"#f4f6fa\" stroke=\"#335\"/>");
            var sy = (10 + n.Y + 6).ToString("0.#", inv); var sx = (10 + n.X + 4).ToString("0.#", inv);
            sb.AppendLine($"<g transform=\"translate({sx},{sy}) scale(1)\" fill=\"none\" stroke=\"#223\" stroke-width=\"1.3\">{string.Join("", SymbolLibrary.Get(n.Node.Kind).Select(d => $"<path d=\"{d}\"/>"))}</g>");
            sb.AppendLine($"<text x=\"{(10 + n.X + 32).ToString("0.#", inv)}\" y=\"{(10 + n.Y + 14).ToString("0.#", inv)}\" font-weight=\"bold\">{WebUtility.HtmlEncode(n.Node.DisplayName)}</text>");
            if (n.Node.Label.Length > 0)
                sb.AppendLine($"<text x=\"{(10 + n.X + 32).ToString("0.#", inv)}\" y=\"{(10 + n.Y + 28).ToString("0.#", inv)}\">{WebUtility.HtmlEncode(Trunc(n.Node.Label, 18))}</text>");
        }
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    static string Trunc(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}
