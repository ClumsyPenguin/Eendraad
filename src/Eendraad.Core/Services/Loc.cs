using System.Globalization;

namespace Eendraad.Core.Services;

/// <summary>
/// The language of the user interface (English or Dutch). Texts are looked up by their English wording; anything without a
/// translation is shown in English. The printed documents are not affected: they follow the Dutch AREI forms whatever this is set to.
/// </summary>
public static partial class Loc
{
    public const string English = "en", Dutch = "nl";

    public static string Language { get; private set; } = English;

    /// <summary>Raised after <see cref="Set"/> changed the language.</summary>
    public static event Action? Changed;

    public static void Set(string language)
    {
        language = language == Dutch ? Dutch : English;
        if (language == Language) return;
        Language = language;
        Changed?.Invoke();
    }

    /// <summary>The text in the current language.</summary>
    public static string T(string english) => Translate(Language, english);

    /// <summary>A text with {0}, {1} ... placeholders in the current language.</summary>
    public static string T(string english, params object[] args) => string.Format(CultureInfo.CurrentCulture, T(english), args);

    /// <summary>Translation without touching the current language (for tests and tools).</summary>
    public static string Translate(string language, string english) =>
        language == Dutch && Nl.TryGetValue(english, out var dutch) ? dutch : english;

    /// <summary>All Dutch translations, keyed by the English text.</summary>
    public static IReadOnlyDictionary<string, string> Translations => Nl;

    /// <summary>The language to start with when nothing has been chosen yet: Dutch on a Dutch-speaking system.</summary>
    public static string FromCulture(CultureInfo culture) => culture.TwoLetterISOLanguageName == "nl" ? Dutch : English;
}
