using Avalonia.Controls;

namespace Eendraad.App.Views.Tabs;

/// <summary>Lists the plausibility hints for the open document.</summary>
public partial class ChecksTab : UserControl
{
    List<Finding> _shown = [];

    /// <summary>A finding was clicked.</summary>
    public event Action<Finding>? FindingActivated;

    public ChecksTab()
    {
        InitializeComponent();
        ChecksList.SelectionChanged += (_, _) =>
        {
            if (ChecksList.SelectedIndex is >= 0 and var i && i < _shown.Count)
            {
                var f = _shown[i];
                ChecksList.SelectedIndex = -1;                       // so the same finding can be clicked again
                FindingActivated?.Invoke(f);
            }
        };
    }

    public void Refresh(DocumentSession session)
    {
        if (session.Editor is not { } editor) return;
        var info = DocumentInfo.Read(editor.Document);
        var findings = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(editor.Document), info.Poles), info, FloorPlanReader.Read(editor.Document));
        var warnings = findings.Count(f => f.Severity == Severity.Warning);
        ChecksSummary.Text = findings.Count == 0 ? Loc.T("No findings.") : Loc.T("{0} warning(s), {1} note(s)", warnings, findings.Count - warnings);
        _shown = findings.OrderBy(f => f.Severity == Severity.Warning ? 0 : 1).ToList();
        ChecksList.ItemsSource = _shown
            .Select(f => $"{Loc.T(f.Severity == Severity.Warning ? "Warning" : "Note")} — {f.Where}: {f.Message}{(f.NodeId != null || f.Tab != null ? "   ›" : "")}").ToList();
    }
}
