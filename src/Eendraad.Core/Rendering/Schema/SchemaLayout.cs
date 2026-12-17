using SkiaSharp;
using static Eendraad.Core.Rendering.PageGeometry;
using static Eendraad.Core.Rendering.DrawHelpers;
using static Eendraad.Core.Rendering.ItemSymbols;
using static Eendraad.Core.Rendering.SchemaLayout;
using static Eendraad.Core.Rendering.LabelPlacement;

namespace Eendraad.Core.Rendering;

/// <summary>A board (or a slice of one) placed on a page, with its left edge at X.</summary>
public sealed record SchemaBlock(AreiBoard Board, List<AreiCircuit> Circuits, bool First, bool DrawMeter, float X);

/// <summary>One schema page: one or more boards side by side.</summary>
public sealed record SchemaPage(List<SchemaBlock> Blocks);

/// <summary>Decides which circuits go on which page and how wide each column is.</summary>
public static class SchemaLayout
{
    public static List<SchemaPage> PlanSchemaPages(AreiDocument doc)
    {
        var pages = new List<SchemaPage>();
        var blocks = new List<SchemaBlock>();
        float x = Left;
        var meterDone = false;

        void NewPage() { if (blocks.Count > 0) pages.Add(new SchemaPage(blocks)); blocks = []; x = Left; }

        foreach (var board in doc.Boards)
        {
            var all = board.Circuits;
            var total = BlockLead + all.Sum(ColumnWidth);
            if (board.Feeder.Length > 0) total = Math.Max(total, FeederMinWidth);
            // Keep a board whole if it can fit on the current page; otherwise start a fresh page.
            if (blocks.Count > 0 && x + total > Right) NewPage();

            var cur = new List<AreiCircuit>(); float used = BlockLead; var first = true;
            foreach (var circuit in all)
            {
                var w = ColumnWidth(circuit);
                if (cur.Count > 0 && x + used + w > Right - 8)
                {
                    blocks.Add(new SchemaBlock(board, cur, first, first && board.MeterAbove && !meterDone, x));
                    if (first && board.MeterAbove) meterDone = true;
                    NewPage(); cur = []; used = BlockLead; first = false;
                }
                cur.Add(circuit); used += w;
            }
            if (cur.Count > 0 || first)
            {
                var drawMeter = first && board.MeterAbove && !meterDone;
                blocks.Add(new SchemaBlock(board, cur, first, drawMeter, x));
                if (drawMeter) meterDone = true;
                x += used + BlockGap;
            }
        }
        NewPage();
        if (pages.Count == 0) pages.Add(new SchemaPage([]));
        return pages;
    }

    internal static float ItemWidth(DiagramNode n)
    {
        string A(string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";
        return n.Kind switch
        {
            "Contactdoos" => 15 + (A("Aantal") switch { "Twee" => 1, "Drie" => 2, "Vier" => 3, _ => 0 }) * 5.5f,
            "Schakelaar" => 24,
            "Lichtpunt" => A("Type") == "TL" ? 38 : 26,
            "Toestel" => KnownAppliance(n) ? 40 : 32,
            "Nota" => 0,
            _ => 24,
        };
    }

    internal static float ColumnWidth(AreiCircuit c)
    {
        if (c.IsStack) return 92;
        float need = 0;
        foreach (var p in c.Points)
        {
            var chain = p.Items.Sum(i => ItemWidth(i.Node));
            var label = p.Label.Length == 0 ? 0 : Math.Min(p.Label.Length, 24) * 2.9f * 0.42f;
            need = Math.Max(need, chain + label);
        }
        return Math.Max(43f, 14 + need);
    }

    /// <summary>X positions of the circuit wires of a block, and where its busbar ends.</summary>
    internal static (List<float> Xs, float End) LayoutBlock(SchemaBlock block)
    {
        float x = block.X + BlockLead;
        if (block.First && block.Board.Feeder.Length > 0)
            x += Math.Max(0, FeederMinWidth - (BlockLead + block.Circuits.Sum(ColumnWidth)));   // room for the feeder
        var xs = new List<float>();
        foreach (var circuit in block.Circuits) { xs.Add(x); x += ColumnWidth(circuit); }
        return (xs, Math.Max(x - 6, block.X + 120));
    }

    internal const float BlockLead = 16, BlockGap = 56, FeederMinWidth = 215;
}
