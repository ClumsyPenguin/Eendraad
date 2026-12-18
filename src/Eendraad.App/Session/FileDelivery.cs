namespace Eendraad.App.Session;

/// <summary>
/// How a file the program wrote reaches the user when there is no real file system to put it in (a browser). The host sets
/// <see cref="Handler"/> at start-up; the browser host turns it into a normal download.
/// </summary>
public static class FileDelivery
{
    /// <summary>Called with the path of a finished file; null means files stay where they were written.</summary>
    public static Func<string, Task>? Handler { get; set; }
}
