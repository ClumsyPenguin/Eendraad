using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Eendraad.Core;
using Xunit;

namespace Eendraad.UiTests;

/// <summary>Work must not get lost: failed saves, stale selections, leftover plan symbols and half-typed values.</summary>
public class DataSafetyTests
{
    static TextBox ClientBox(MainWindow w)
    {
        w.SelectTab("Document");
        return w.Find<WrapPanel>("DocFieldsPanel").Descendants<TextBox>().First(t => t.Text == "Jan" || t.Text == "Piet");
    }

    static void Retype(MainWindow w, TextBox box, string text)
    {
        w.Click(box);
        box.SelectAll();
        w.KeyTextInput(text);
        Ui.Settle();
    }

    static void CtrlS(MainWindow w)
    {
        w.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, "s");
        Ui.Settle();
    }

    [AvaloniaFact]
    public async Task ASaveThatFailsIsReportedAndLeavesTheFileAndTheWorkAlone()
    {
        var path = Ui.WriteSample();
        var w = Ui.OpenApp(path);
        w.Editor!.SetAttribute("b1", "NominaleStroomsterkte", "25");
        var before = File.ReadAllText(path);
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            w.Click(w.Find<Button>("SaveButton"));
            Assert.False(await w.SaveAsAsync(Path.Combine(path + "-missing-folder", "x.draad")));
            Assert.True(w.Editor!.Dirty);
            Assert.Equal(before, File.ReadAllText(path));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".*.tmp"));
        }
        finally { File.SetAttributes(path, FileAttributes.Normal); }
    }

    [AvaloniaFact]
    public void CopyAndPasteAfterUndoingTheSelectedNodeDoNothing()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Select("l1"); Ui.Settle();
        var added = w.Editor!.AddChild("l1", "Lichtpunt");
        w.Select(added); Ui.Settle();

        w.Editor!.Undo(); Ui.Settle();
        w.KeyPress(Key.C, RawInputModifiers.Control, PhysicalKey.C, "c");
        w.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, "v");
        Ui.Settle();

        Assert.False(w.Find<Button>("CopyButton").IsEnabled);
        Assert.Empty(w.Editor!.Document.Root.Descendants("Lichtpunt"));
    }

    [AvaloniaFact]
    public void DeletingANodeAlsoTakesItOffThePlanAndUndoBringsBothBack()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        w.Editor!.Delete("l1"); Ui.Settle();                       // the socket below this cable is on the plan
        Assert.Empty(w.Editor!.Document.Root.Descendants("GrondplanNode"));

        w.Editor!.Undo(); Ui.Settle();
        Assert.NotNull(w.Editor!.Find("c1"));
        Assert.Equal("c1", Assert.Single(w.Editor!.Document.Root.Descendants("GrondplanNode")).Element("NodeId")!.Value);
    }

    [AvaloniaFact]
    public void CtrlSSavesWhatIsStillBeingTyped()
    {
        var path = Ui.WriteSample();
        var w = Ui.OpenApp(path);
        var box = ClientBox(w);
        Retype(w, box, "Piet");
        CtrlS(w);
        Assert.Contains("<Naam>Piet</Naam>", File.ReadAllText(path));

        w.KeyTextInput("er");                                        // the field still has the focus
        CtrlS(w);
        Assert.Contains("<Naam>Pieter</Naam>", File.ReadAllText(path));
    }

    [AvaloniaFact]
    public void ClosingWhileTypingAsksAboutTheChange()
    {
        var w = Ui.OpenApp(Ui.WriteSample());
        var asked = 0;
        w.AskUnsaved = () => { asked++; return Task.FromResult(UnsavedChoice.Cancel); };
        Retype(w, ClientBox(w), "Piet");

        w.Close(); Ui.Settle();

        Assert.Equal(1, asked);
        Assert.True(w.IsVisible);
        Assert.Equal("Piet", DocumentInfo.Get(w.Editor!.Document, "Klant/Naam"));
    }
}
