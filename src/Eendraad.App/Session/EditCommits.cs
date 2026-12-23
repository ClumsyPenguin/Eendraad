using Avalonia.Input;

namespace Eendraad.App.Session;

/// <summary>
/// Makes typed values stick. A text box commits on Enter, when it loses focus, and when the user clicks anywhere
/// outside it (a click on a non-focusable area does not move focus, so the window calls <see cref="CommitPending"/>).
/// </summary>
public sealed class EditCommits
{
    Action? _pending;

    public void Hook(InputElement box, Action commit)
    {
        box.GotFocus += (_, _) => _pending = commit;
        box.LostFocus += (_, _) => { commit(); if (_pending == commit) _pending = null; };
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { commit(); e.Handled = true; } };
    }

    /// <param name="keep">The box keeps the focus (a keyboard shortcut), so what is typed next must still be committed later.</param>
    public void CommitPending(bool keep = false)
    {
        var pending = _pending;
        if (!keep) _pending = null;
        pending?.Invoke();
    }
}
