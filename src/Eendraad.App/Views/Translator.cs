using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Eendraad.App.Views;

/// <summary>
/// Shows the texts written in XAML in the current language. The XAML keeps the English wording (that is the key into <see cref="Loc"/>);
/// this walks a part of the window and swaps the text of labels, buttons, headers, tooltips and placeholders. It remembers each
/// original wording, so switching back and forth is lossless, and it leaves texts alone that the program has changed since.
/// </summary>
internal static class Translator
{
    sealed class Memo { public readonly Dictionary<string, (string Original, string Applied)> Props = new(); }

    static readonly ConditionalWeakTable<AvaloniaObject, Memo> Memos = new();

    public static void Apply(Control root)
    {
        var seen = new HashSet<AvaloniaObject>();
        foreach (var o in root.GetSelfAndLogicalDescendants().Cast<AvaloniaObject>().Concat(root.GetSelfAndVisualDescendants()))
            if (seen.Add(o)) ApplyTo(o);
    }

    static void ApplyTo(AvaloniaObject o)
    {
        switch (o)
        {
            case TextBlock: Handle(o, TextBlock.TextProperty); break;
            case TextBox: Handle(o, TextBox.PlaceholderTextProperty); break;
            case ComboBox: Handle(o, ComboBox.PlaceholderTextProperty); break;
        }
        if (o is ContentControl) Handle(o, ContentControl.ContentProperty);
        if (o is Expander) Handle(o, Expander.HeaderProperty);
        if (o is TabItem) Handle(o, TabItem.HeaderProperty);
        if (o is Control) Handle(o, ToolTip.TipProperty);
    }

    static void Handle(AvaloniaObject o, AvaloniaProperty property)
    {
        if (o.GetValue(property) is not string current || current.Length == 0) return;
        var memo = Memos.GetOrCreateValue(o);
        // a text the program changed since we last touched it is a new original
        var original = memo.Props.TryGetValue(property.Name, out var m) && m.Applied == current ? m.Original : current;
        var shown = Loc.T(original);
        if (shown != current) o.SetValue(property, shown);
        memo.Props[property.Name] = (original, shown);
    }
}
