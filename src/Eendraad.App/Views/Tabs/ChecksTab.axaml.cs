using Avalonia.Controls;

namespace Eendraad.App.Views.Tabs;

/// <summary>Lists the plausibility hints for the open document.</summary>
public partial class ChecksTab : UserControl
{
    public ChecksTab() => InitializeComponent();

    public void Refresh(DocumentSession session)
    {
        if (session.Editor is not { } editor) return;
        var info = DocumentInfo.Read(editor.Document);
        var findings = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(editor.Document), info.Poles), info, FloorPlanReader.Read(editor.Document));
        var warnings = findings.Count(f => f.Severity == Severity.Warning);
        ChecksSummary.Text = findings.Count == 0 ? "No findings." : $"{warnings} warning(s), {findings.Count - warnings} note(s)";
        ChecksList.ItemsSource = findings
            .OrderBy(f => f.Severity == Severity.Warning ? 0 : 1)
            .Select(f => $"{(f.Severity == Severity.Warning ? "Warning" : "Note")} — {f.Where}: {f.Message}").ToList();
    }
}
