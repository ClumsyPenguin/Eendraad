using System.Globalization;
using System.Xml.Linq;
using Eendraad.Core.Rendering.Plan;

namespace Eendraad.Core.Document;

/// <summary>Undoable edits on a .draad document. Operates on the underlying XML so nothing unknown is lost.</summary>
public sealed class DraadEditor
{
    interface IEdit { void Apply(); void Revert(); }

    readonly Stack<IEdit> _undo = new();
    readonly Stack<IEdit> _redo = new();

    public DraadDocument Document { get; }
    public bool Dirty { get; private set; }
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public event Action? Changed;

    public DraadEditor(DraadDocument doc) => Document = doc;

    public XElement? Find(string id) =>
        Document.Root.Descendants().FirstOrDefault(e => e.Attribute("Id")?.Value == id && e.Ancestors("RootNodes").Any());

    public void SetAttribute(string id, string name, string? value)
    {
        var e = Find(id) ?? throw new KeyNotFoundException(id);
        Do(new SetAttr(e, name, value));
    }

    public string AddChild(string parentId, string kind, IDictionary<string, string>? attrs = null, bool satellite = false)
    {
        var parent = Find(parentId) ?? throw new KeyNotFoundException(parentId);
        var id = Guid.NewGuid().ToString();
        var el = new XElement(kind, new XAttribute("Id", id));
        foreach (var (k, v) in attrs ?? new Dictionary<string, string>()) el.SetAttributeValue(k, v);
        Do(new AddNode(parent, el, satellite ? "Satellites" : "Children"));
        return id;
    }

    // ------------------------------------------------------------------ building the installation from the floor plan

    /// <summary>
    /// Adds a circuit (a circuit breaker with a name) to the distribution board, and returns its id. A document that has no board
    /// yet gets one, with a 30 mA differential above it, so the first circuit can simply be asked for.
    /// </summary>
    public string AddCircuit(string name, int amps = 16, string curve = "C")
    {
        var id = "";
        Batch(() =>
        {
            var board = FindOrCreateCircuitBoard();
            id = AddChild(board, "AutomatischeSchakelaar", new Dictionary<string, string>
            {
                ["NaamKring"] = name, ["NominaleStroomsterkte"] = amps.ToString(CultureInfo.InvariantCulture), ["Uitschakelcurve"] = curve,
            });
        });
        return id;
    }

    /// <summary>The board the circuits hang on: the one that already holds circuits, else the one below the differential, else a new one.</summary>
    string FindOrCreateCircuitBoard()
    {
        bool InDiagram(XElement e) => e.Ancestors("RootNodes").Any();
        var circuit = Document.Root.Descendants("AutomatischeSchakelaar")
            .FirstOrDefault(e => InDiagram(e) && !string.IsNullOrWhiteSpace(e.Attribute("NaamKring")?.Value));
        if (circuit?.Parent?.Parent is { Name.LocalName: "Verdeelbord" } holder) return holder.Attribute("Id")!.Value;

        var differential = Document.Root.Descendants("AutomatischeSchakelaar").FirstOrDefault(e => InDiagram(e)
            && (e.Attribute("VerliesStroomsterkte") != null || !string.IsNullOrEmpty(e.Attribute("VerliesstroomschakelaarType")?.Value)));   // the sensitivity may still be unknown
        if (differential == null)
        {
            var start = Document.Root.Element("RootNodes")?.Elements("StartNode").FirstOrDefault() ?? throw new InvalidOperationException("The document has no start node.");
            var supplyBoard = AddChild(start.Attribute("Id")!.Value, "Verdeelbord");
            var diffId = AddChild(supplyBoard, "AutomatischeSchakelaar", new Dictionary<string, string>
            {
                ["VerliesStroomsterkte"] = "30", ["VerliesstroomschakelaarType"] = "Type A", ["NominaleStroomsterkte"] = "40",
            });
            return AddChild(diffId, "Verdeelbord");
        }
        var below = differential.Element("Children")?.Elements("Verdeelbord").FirstOrDefault();
        return below != null ? below.Attribute("Id")!.Value : AddChild(differential.Attribute("Id")!.Value, "Verdeelbord");
    }

    /// <summary>
    /// Adds a component (a socket, a light ...) to a circuit as a new point, below the circuit's cable; a circuit without a cable
    /// gets one first, with a cross-section that suits the breaker. Returns the id of the new node.
    /// </summary>
    public string AddNodeToCircuit(string breakerId, string kind, IDictionary<string, string>? attrs = null)
    {
        var breaker = Find(breakerId) ?? throw new KeyNotFoundException(breakerId);
        var id = "";
        Batch(() =>
        {
            var cable = breaker.Element("Children")?.Elements("Leiding").FirstOrDefault();
            string cableId;
            if (cable != null) cableId = cable.Attribute("Id")!.Value;
            else
            {
                int.TryParse(breaker.Attribute("NominaleStroomsterkte")?.Value, out var amps);
                cableId = AddChild(breakerId, "Leiding", new Dictionary<string, string>
                {
                    ["GeleiderType"] = "VOB", ["AantalGeleiders"] = "3", ["GeleiderDoorsnede"] = AreiChecks.MinimumSectionFor(amps > 0 ? amps : 16),
                });
            }
            id = AddChild(cableId, kind, attrs);
        });
        return id;
    }

    /// <summary>
    /// Adds a component after another one on the same point, at the end of its chain (a light after its switch, a second light after
    /// the first), and returns its id. Notes hanging on a component are not part of the chain.
    /// </summary>
    public string AddNodeAfter(string nodeId, string kind, IDictionary<string, string>? attrs = null)
    {
        var node = Find(nodeId) ?? throw new KeyNotFoundException(nodeId);
        var last = node;
        for (var next = NextInChain(last); next != null; next = NextInChain(last)) last = next;
        return AddChild(last.Attribute("Id")!.Value, kind, attrs);

        static XElement? NextInChain(XElement e) => e.Element("Children")?.Elements().FirstOrDefault(c => c.Name.LocalName != "Nota");
    }

    /// <summary>Creates a component after another one (see <see cref="AddNodeAfter"/>) and puts it on the plan, as one undo step.</summary>
    public string PlaceNewSymbolAfter(PlanPage page, string afterNodeId, string kind, IDictionary<string, string>? attrs, Pt at)
    {
        var id = "";
        Batch(() =>
        {
            id = AddNodeAfter(afterNodeId, kind, attrs);
            PlaceNodeOnPlan(page, id, at.X, at.Y);
        });
        return id;
    }

    /// <summary>The circuit breaker that a node belongs to (the closest circuit-named breaker above it), or null.</summary>
    public string? CircuitOf(string nodeId) =>
        Find(nodeId)?.AncestorsAndSelf("AutomatischeSchakelaar").FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.Attribute("NaamKring")?.Value))?.Attribute("Id")?.Value;

    /// <summary>Creates a component on a circuit and puts it on the plan at a spot, as one undo step: the plan-first way of working.</summary>
    public string PlaceNewSymbol(PlanPage page, string breakerId, string kind, IDictionary<string, string>? attrs, Pt at)
    {
        var id = "";
        Batch(() =>
        {
            id = AddNodeToCircuit(breakerId, kind, attrs);
            PlaceNodeOnPlan(page, id, at.X, at.Y);
        });
        return id;
    }

    /// <summary>Serialises a node and everything below it, for copy or favorites.</summary>
    public string CopySubtree(string id) =>
        (Find(id) ?? throw new KeyNotFoundException(id)).ToString(SaveOptions.DisableFormatting);

    /// <summary>Inserts a copied subtree under a node. Every Id gets a fresh value; returns the new root id.</summary>
    public string PasteSubtree(string parentId, string xml, bool satellite = false)
    {
        var parent = Find(parentId) ?? throw new KeyNotFoundException(parentId);
        var el = XElement.Parse(xml);
        if (el.Name.LocalName == "StartNode") throw new InvalidOperationException("Cannot paste a start node.");
        foreach (var e in el.DescendantsAndSelf().Where(e => e.Attribute("Id") != null))
            e.SetAttributeValue("Id", Guid.NewGuid().ToString());
        Do(new AddNode(parent, el, satellite ? "Satellites" : "Children"));
        return el.Attribute("Id")!.Value;
    }

    public void Delete(string id)
    {
        var e = Find(id) ?? throw new KeyNotFoundException(id);
        if (e.Name.LocalName == "StartNode") throw new InvalidOperationException("Cannot delete a start node.");
        // the markers of the removed nodes leave the floor plan too, in the same undo step
        var ids = e.DescendantsAndSelf().Select(n => n.Attribute("Id")?.Value).OfType<string>().ToHashSet();
        var markers = Document.Root.Descendants("GrondplanNode").Where(n => n.Element("NodeId") is { } r && ids.Contains(r.Value)).ToList();
        Batch(() =>
        {
            foreach (var marker in markers) Do(new RemoveNode(marker));
            Do(new RemoveNode(e));
        });
    }

    /// <summary>Moves a node's marker on the floor plan (position in millimetres).</summary>
    public void MovePlanNode(string nodeId, double x, double y)
    {
        var el = Document.Root.Descendants("GrondplanNode").FirstOrDefault(n => n.Element("NodeId")?.Value == nodeId)
                 ?? throw new KeyNotFoundException(nodeId);
        var pos = el.Element("Position") ?? throw new InvalidDataException("GrondplanNode without Position");
        Do(new MovePos(pos, x, y));
    }

    static string F(double v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);

    static XElement PtEl(string name, double x, double y) =>
        new(name, new XAttribute("X", F(x)), new XAttribute("Y", F(y)));

    /// <summary>Adds a wall, window, door or stairs element to a floor plan page.</summary>
    public XElement AddPlanElement(PlanPage page, PlanElementKind kind, Pt p1, Pt p2)
    {
        var src = page.Source ?? throw new ArgumentException("Page has no source.");
        var el = kind switch
        {
            PlanElementKind.Wall => new XElement("Muur"),
            PlanElementKind.Window => new XElement("Raam", new XAttribute("Breedte", "140")),
            PlanElementKind.Door => new XElement("Deur", new XAttribute("Breedte", "140"),
                new XAttribute("Type", "RechtsDraaiend"), new XAttribute("Gespiegeld", "Nee")),
            PlanElementKind.Stairs => new XElement("Trap", new XAttribute("Breedte", "800")),
            _ => throw new ArgumentException("Unsupported kind."),
        };
        el.Add(PtEl("P1", p1.X, p1.Y), PtEl("P2", p2.X, p2.Y));
        Do(new AddNode(src, el, "GrondplanElementen"));
        return el;
    }

    /// <summary>Adds a furniture image (PNG bytes) centred at the given point, sized in millimetres.</summary>
    public XElement AddFigure(PlanPage page, byte[] png, Pt center, double width, double height)
    {
        var src = page.Source ?? throw new ArgumentException("Page has no source.");
        var el = new XElement("Figuur",
            new XAttribute("Breedte", F(width)), new XAttribute("Hoek", "0"), new XAttribute("Hoogte", F(height)),
            new XAttribute("ImageAsBase64", Convert.ToBase64String(png)),
            PtEl("Center", center.X, center.Y));
        Do(new AddNode(src, el, "GrondplanElementen"));
        return el;
    }

    /// <summary>
    /// Adds a picture (an architect's plan, a photo) as a background: under everything else, half transparent, locked, not printed.
    /// Any common image format is accepted; it is stored as PNG, scaled down when very large. Until the scale is set it is given a
    /// size of <paramref name="longSideMm"/> on its longer side. A page has one background: an earlier one is replaced, in the same
    /// undo step. A picture that cannot be read changes nothing.
    /// </summary>
    public XElement AddBackgroundImage(PlanPage page, byte[] image, Pt? center = null, double longSideMm = 10000)
    {
        var src = page.Source ?? throw new ArgumentException("Page has no source.");
        var (png, w, h) = PlanImages.Prepare(image);
        var k = longSideMm / Math.Max(w, h);
        var el = new XElement("Figuur",
            new XAttribute("Breedte", F(w * k)), new XAttribute("Hoek", "0"), new XAttribute("Hoogte", F(h * k)),
            new XAttribute("Achtergrond", "Ja"), new XAttribute("Vergrendeld", "Ja"), new XAttribute("Dekking", "50"),
            new XAttribute("ImageAsBase64", Convert.ToBase64String(png)),
            PtEl("Center", center?.X ?? w * k / 2, center?.Y ?? h * k / 2));        // by default its top-left corner is the origin of the plan
        var old = src.Element("GrondplanElementen")?.Elements("Figuur").Where(f => f.Attribute("Achtergrond")?.Value == "Ja").ToList() ?? [];
        Batch(() =>
        {
            foreach (var f in old) Do(new RemoveNode(f));
            Do(new AddNode(src, el, "GrondplanElementen", first: true));
        });
        return el;
    }

    /// <summary>
    /// Sets the true scale of a picture from a known distance: <paramref name="a"/> and <paramref name="b"/> are two points on the
    /// picture (in plan millimetres) that are really <paramref name="realMm"/> apart. The picture is enlarged or reduced about the
    /// first point, so that point stays where it is. One undo step.
    /// </summary>
    public void CalibrateFigure(PlanElement fig, Pt a, Pt b, double realMm)
    {
        var shown = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
        if (shown < 1) throw new ArgumentException("The two points are the same.");
        if (realMm <= 0) throw new ArgumentException("The distance must be more than zero.");
        var k = realMm / shown;
        ResizeFigure(fig, fig.Width * k, fig.Height * k, a.X + (fig.P1.X - a.X) * k, a.Y + (fig.P1.Y - a.Y) * k);
    }

    /// <summary>Puts a library furniture item on a plan page, centred at the given point (millimetres).</summary>
    public XElement AddFurniture(PlanPage page, FurnitureItem item, Pt center) =>
        AddFigure(page, FurnitureLibrary.RenderPng(item), center, item.WidthMm, item.HeightMm);

    /// <summary>Resizes a figure (and moves its centre, since dragging one edge shifts it) as a single undo step.</summary>
    public void ResizeFigure(PlanElement fig, double width, double height, double centerX, double centerY)
    {
        var src = fig.Source ?? throw new ArgumentException("No source.");
        var c = src.Element("Center") ?? throw new InvalidDataException("Figure without Center.");
        Do(new ResizeFig(src, c, F(width), F(height), centerX, centerY));
    }

    public void MoveFigure(PlanElement fig, double x, double y)
    {
        var c = fig.Source?.Element("Center") ?? throw new InvalidDataException("Figure without Center.");
        Do(new MovePos(c, x, y));
    }

    public void DeletePlanElement(PlanElement e) => Do(new RemoveNode(e.Source ?? throw new ArgumentException("No source.")));

    /// <summary>Puts a diagram node on a floor plan page.</summary>
    public XElement PlaceNodeOnPlan(PlanPage page, string nodeId, double x, double y)
    {
        var src = page.Source ?? throw new ArgumentException("Page has no source.");
        if (Find(nodeId) == null) throw new KeyNotFoundException(nodeId);
        var el = new XElement("GrondplanNode", new XElement("NodeId", nodeId), PtEl("Position", x, y), new XElement("Rotation", "0"));
        Do(new AddNode(src, el, "GrondplanNodes"));
        return el;
    }

    public void RemoveFromPlan(PlanNode n) => Do(new RemoveNode(n.Source ?? throw new ArgumentException("No source.")));

    public void RotatePlanNode(PlanNode n, double radians)
    {
        var rot = n.Source?.Element("Rotation") ?? throw new InvalidDataException("No Rotation element.");
        Do(new SetText(rot, F(radians)));
    }

    public void SetPlanElementAttribute(PlanElement e, string name, string? value) =>
        Do(new SetAttr(e.Source ?? throw new ArgumentException("No source."), name, value));

    /// <summary>Sets a document field by path; creates missing elements. Pass "@Name" as the last part for an attribute.</summary>
    public void SetField(string path, string value) => Do(new SetPath(Document.Root, path, value));

    public void SetRootAttribute(string name, string? value) => Do(new SetAttr(Document.Root, name, value));

    public void AddPlanPage()
    {
        var pages = Document.Root.Element("Grondplan")?.Element("Pages") ?? throw new InvalidDataException("No floor plan.");
        Do(new AddNode(pages.Parent!, DraadDocument.NewPage(), "Pages"));
    }

    public void DeletePlanPage(PlanPage page)
    {
        if (FloorPlanReader.Read(Document).Pages.Count <= 1) throw new InvalidOperationException("Keep at least one page.");
        Do(new RemoveNode(page.Source ?? throw new ArgumentException("No source.")));
    }

    /// <summary>
    /// Stores where a label has been dragged to. With a note the offset goes into the note's Position (the place
    /// other tools also read it from); a node's own text keeps it in LabelX/LabelY attributes on the node.
    /// </summary>
    public void SetLabelOffset(string nodeId, string noteId, double x, double y)
    {
        if (noteId.Length > 0)
        {
            var note = Find(noteId) ?? throw new KeyNotFoundException(noteId);
            Do(new SetNotePosition(note, x, y));
        }
        else
        {
            var node = Find(nodeId) ?? throw new KeyNotFoundException(nodeId);
            Do(new SetOffsetAttributes(node, F(x), F(y)));
        }
    }

    /// <summary>Removes a dragged position so the label goes back to automatic placement.</summary>
    public void ClearLabelOffset(string nodeId, string noteId)
    {
        if (noteId.Length > 0)
        {
            var note = Find(noteId) ?? throw new KeyNotFoundException(noteId);
            Do(new SetNotePosition(note, null, null));
        }
        else
        {
            var node = Find(nodeId) ?? throw new KeyNotFoundException(nodeId);
            Do(new SetOffsetAttributes(node, null, null));
        }
    }

    static (string X, string Y) LabelAttributes(PlanLabelKind kind) =>
        kind == PlanLabelKind.Reference ? ("LabelRefX", "LabelRefY") : ("LabelTextX", "LabelTextY");

    /// <summary>Stores where a plan label was dragged to (millimetres from its symbol).</summary>
    public void SetPlanLabelOffset(PlanNode node, PlanLabelKind kind, double xMm, double yMm)
    {
        var (ax, ay) = LabelAttributes(kind);
        Do(new SetOffsetAttributes(node.Source ?? throw new ArgumentException("No source."), F(xMm), F(yMm), ax, ay));
    }

    /// <summary>Puts a plan label back to automatic placement.</summary>
    public void ClearPlanLabelOffset(PlanNode node, PlanLabelKind kind)
    {
        var (ax, ay) = LabelAttributes(kind);
        Do(new SetOffsetAttributes(node.Source ?? throw new ArgumentException("No source."), null, null, ax, ay));
    }

    public void Undo()
    {
        if (_undo.Count == 0) return;
        var e = _undo.Pop(); e.Revert(); _redo.Push(e); Dirty = true; Changed?.Invoke();
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;
        var e = _redo.Pop(); e.Apply(); _undo.Push(e); Dirty = true; Changed?.Invoke();
    }

    public void Save(string path) { Document.Save(path); Dirty = false; }

    /// <summary>Marks the document as having unsaved changes (for a document restored from an autosave).</summary>
    public void MarkDirty() { Dirty = true; Changed?.Invoke(); }

    List<IEdit>? _batch;

    void Do(IEdit e)
    {
        e.Apply();
        if (_batch != null) { _batch.Add(e); return; }          // inside Batch: collected, announced once at the end
        _undo.Push(e); _redo.Clear(); Dirty = true; Changed?.Invoke();
    }

    /// <summary>Runs several edits as one undo step (and one change notification).</summary>
    public void Batch(Action work)
    {
        if (_batch != null) { work(); return; }                // already inside a batch
        _batch = new List<IEdit>();
        try { work(); }
        finally
        {
            var done = _batch; _batch = null;
            if (done.Count > 0) { _undo.Push(new Composite(done)); _redo.Clear(); Dirty = true; Changed?.Invoke(); }
        }
    }

    sealed class Composite(List<IEdit> edits) : IEdit
    {
        public void Apply() { foreach (var e in edits) e.Apply(); }
        public void Revert() { for (var i = edits.Count - 1; i >= 0; i--) edits[i].Revert(); }
    }

    sealed class SetAttr(XElement el, string name, string? value) : IEdit
    {
        string? _old;
        public void Apply() { _old = el.Attribute(name)?.Value; el.SetAttributeValue(name, value); }
        public void Revert() => el.SetAttributeValue(name, _old);
    }

    sealed class AddNode(XElement parent, XElement child, string container, bool first = false) : IEdit
    {
        bool _createdContainer;
        public void Apply()
        {
            var c = parent.Element(container);
            if (c == null)
            {
                c = new XElement(container);
                // Children precede Satellites; both precede other bookkeeping elements.
                if (container == "Satellites" && parent.Element("Children") is { } ch) ch.AddAfterSelf(c);
                else parent.AddFirst(c);
                _createdContainer = true;
            }
            if (first) c.AddFirst(child); else c.Add(child);
        }
        public void Revert()
        {
            var c = child.Parent;
            child.Remove();
            if (_createdContainer && c != null && !c.HasElements) c.Remove();
            _createdContainer = false;
        }
    }

    sealed class RemoveNode(XElement el) : IEdit
    {
        XElement? _parent; XNode? _prev;
        public void Apply() { _parent = el.Parent; _prev = el.PreviousNode; el.Remove(); }
        public void Revert()
        {
            if (_parent == null) return;
            if (_prev != null) _prev.AddAfterSelf(el); else _parent.AddFirst(el);
        }
    }

    sealed class ResizeFig(XElement fig, XElement center, string w, string h, double cx, double cy) : IEdit
    {
        string? _ow, _oh, _ox, _oy;
        static string N(double v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
        public void Apply()
        {
            _ow = fig.Attribute("Breedte")?.Value; _oh = fig.Attribute("Hoogte")?.Value;
            _ox = center.Attribute("X")?.Value; _oy = center.Attribute("Y")?.Value;
            fig.SetAttributeValue("Breedte", w); fig.SetAttributeValue("Hoogte", h);
            center.SetAttributeValue("X", N(cx)); center.SetAttributeValue("Y", N(cy));
        }
        public void Revert()
        {
            fig.SetAttributeValue("Breedte", _ow); fig.SetAttributeValue("Hoogte", _oh);
            center.SetAttributeValue("X", _ox); center.SetAttributeValue("Y", _oy);
        }
    }

    sealed class MovePos(XElement pos, double x, double y) : IEdit
    {
        string? _ox, _oy;
        static string F(double v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
        public void Apply() { _ox = pos.Attribute("X")?.Value; _oy = pos.Attribute("Y")?.Value; pos.SetAttributeValue("X", F(x)); pos.SetAttributeValue("Y", F(y)); }
        public void Revert() { pos.SetAttributeValue("X", _ox); pos.SetAttributeValue("Y", _oy); }
    }

    sealed class SetText(XElement el, string value) : IEdit
    {
        string _old = "";
        public void Apply() { _old = el.Value; el.Value = value; }
        public void Revert() => el.Value = _old;
    }

    sealed class SetPath(XElement root, string path, string value) : IEdit
    {
        string? _old; bool _had; XElement? _created; XElement? _createdParent;
        public void Apply()
        {
            var parts = path.Split('/');
            var cur = root; _created = null; _createdParent = null;
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i].StartsWith('@'))
                {
                    var an = parts[i][1..];
                    _had = cur.Attribute(an) != null; _old = cur.Attribute(an)?.Value;
                    cur.SetAttributeValue(an, value);
                    return;
                }
                var next = cur.Element(parts[i]);
                if (next == null) { next = new XElement(parts[i]); cur.Add(next); _created ??= next; _createdParent ??= cur; }
                cur = next;
            }
            _old = cur.Value; _had = true;
            cur.Value = value;
        }
        public void Revert()
        {
            if (_created != null) { _created.Remove(); return; }
            var el = DocumentInfo.ResolveElement(root, path, false, out var attr);
            if (el == null) return;
            if (attr != null) el.SetAttributeValue(attr, _had ? _old : null); else el.Value = _old ?? "";
        }
    }

    sealed class SetNotePosition(XElement note, double? x, double? y) : IEdit
    {
        XElement? _old; XElement? _new;
        static string Fmt(double v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
        public void Apply()
        {
            _old = note.Element("Position");
            _old?.Remove();
            if (x is { } px && y is { } py)
            {
                _new = new XElement("Position", new XAttribute("X", Fmt(px)), new XAttribute("Y", Fmt(py)));
                // Position follows the note's other child elements, as in documents written by other tools.
                note.Add(_new);
            }
        }
        public void Revert()
        {
            _new?.Remove(); _new = null;
            if (_old != null) note.Add(_old);
        }
    }

    sealed class SetOffsetAttributes(XElement node, string? x, string? y, string xName = "LabelX", string yName = "LabelY") : IEdit
    {
        string? _ox, _oy;
        public void Apply() { _ox = node.Attribute(xName)?.Value; _oy = node.Attribute(yName)?.Value; node.SetAttributeValue(xName, x); node.SetAttributeValue(yName, y); }
        public void Revert() { node.SetAttributeValue(xName, _ox); node.SetAttributeValue(yName, _oy); }
    }
}
