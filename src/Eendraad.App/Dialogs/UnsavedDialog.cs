using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Eendraad.App.Dialogs;

public enum UnsavedChoice { Save, Discard, Cancel }

/// <summary>Small modal dialog: "Save changes to X?" with Save, Don't save and Cancel.</summary>
public sealed class UnsavedDialog : Window
{
    public UnsavedDialog(string documentName)
    {
        Title = Loc.T("Unsaved changes");
        Width = 440; Height = 160;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var save = new Button { Content = Loc.T("Save"), IsDefault = true };
        var discard = new Button { Content = Loc.T("Don't save") };
        var cancel = new Button { Content = Loc.T("Cancel"), IsCancel = true };
        save.Click += (_, _) => Close(UnsavedChoice.Save);
        discard.Click += (_, _) => Close(UnsavedChoice.Discard);
        cancel.Click += (_, _) => Close(UnsavedChoice.Cancel);

        Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 18,
            Children =
            {
                new TextBlock { Text = Loc.T("Save the changes to '{0}' before continuing?", documentName), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { save, discard, cancel } },
            },
        };
    }
}
