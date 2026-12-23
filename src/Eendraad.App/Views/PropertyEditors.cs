using Avalonia.Controls;

namespace Eendraad.App.Views;

/// <summary>One entry of a drop-down: the value stored in the file and the text shown.</summary>
internal sealed record ChoiceItem(string Value, string Display)
{
    public override string ToString() => Display;
}

/// <summary>Builds the right editing control for a <see cref="PropertyDef"/>: checkbox, drop-down, editable drop-down, number or text.</summary>
internal static class PropertyEditors
{
    const string Default = "(default)";

    /// <param name="read">The attribute's current value in the document (null when absent).</param>
    /// <param name="write">Stores a value; null removes the attribute.</param>
    public static Control Create(PropertyDef def, Func<string?> read, Action<string?> write, EditCommits commits)
    {
        string Name(string prefix) => prefix + def.Attribute;
        void Commit(string? value)
        {
            // Compare with the document's current value so repeated commits never add duplicate undo steps.
            if ((value ?? "") != (read() ?? "")) write(string.IsNullOrEmpty(value) ? null : value);
        }

        switch (def.Kind)
        {
            case PropertyKind.Flag:
            {
                var box = new CheckBox { Name = Name("Prop_"), Content = Loc.T(def.Label), IsChecked = read() == "Ja" };
                box.IsCheckedChanged += (_, _) => Commit(box.IsChecked == true ? "Ja" : "Nee");
                return box;
            }
            case PropertyKind.Choice:
            {
                var items = new List<ChoiceItem> { new("", Loc.T(Default)) };
                items.AddRange(def.Choices!.Select(c => new ChoiceItem(c, Loc.T(PropertyCatalog.ValueName(c)))));
                var current = read() ?? "";
                // A value this program does not know stays visible and selectable, so it is never silently dropped.
                if (current.Length > 0 && items.All(i => i.Value != current)) items.Add(new ChoiceItem(current, current));
                var combo = new ComboBox { Name = Name("Prop_"), ItemsSource = items, SelectedItem = items.First(i => i.Value == current), Width = 220 };
                combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is ChoiceItem c) Commit(c.Value); };
                return Labelled(Loc.T(def.Label), combo);
            }
            case PropertyKind.Suggest:
            {
                var current = read() ?? "";
                var items = def.Choices!.ToList();
                if (current.Length > 0 && !items.Contains(current)) items.Insert(0, current);
                var combo = new ComboBox { Name = Name("Prop_"), ItemsSource = items, IsEditable = true, Text = current, Width = 220 };
                combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is string s) Commit(s); };
                commits.Hook(combo, () => Commit(combo.Text?.Trim()));
                return Labelled(Loc.T(def.Label), combo);
            }
            default:
            {
                var box = new TextBox { Name = Name("Prop_"), Text = read() ?? "" };
                commits.Hook(box, () =>
                {
                    var text = box.Text?.Trim();
                    // Numbers are stored as typed (the file uses a comma or a point), but only real numbers are accepted.
                    if (def.Kind == PropertyKind.Number && !string.IsNullOrEmpty(text)
                        && !double.TryParse(text.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out _)) return;
                    Commit(text);
                });
                return Labelled(Loc.T(def.Label), box);
            }
        }
    }

    public static Control Labelled(string label, Control editor) =>
        new StackPanel { Children = { new TextBlock { Text = label, FontSize = 11, Opacity = 0.7 }, editor } };
}
