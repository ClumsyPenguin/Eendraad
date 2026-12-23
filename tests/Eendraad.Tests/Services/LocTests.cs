using System.Globalization;
using System.Text.RegularExpressions;
using Eendraad.Core.Rendering.Plan;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.Tests.Services;

public class LocTests
{
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    static IEnumerable<string> SourceFiles(string pattern) =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), pattern, SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    /// <summary>Every English text the program shows must have a Dutch translation: this finds them by reading the source.</summary>
    [Fact]
    public void EveryTextTheProgramShowsHasADutchTranslation()
    {
        var needed = new HashSet<string>();

        // Loc.T("...") calls with a literal
        var call = new Regex(@"Loc\.T\(\s*""((?:[^""\\]|\\.)*)""");
        foreach (var file in SourceFiles("*.cs").Where(f => !Path.GetFileName(f).StartsWith("Loc")))
        foreach (Match m in call.Matches(File.ReadAllText(file)))
            needed.Add(m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\"));

        // texts written in XAML
        var xamlAttr = new Regex(@"(?:Text|Content|Header|PlaceholderText|ToolTip\.Tip)=""([^""{][^""]*)""");
        var xamlInner = new Regex(@">([^<>{}]*[A-Za-z][^<>{}]*)</(?:Button|CheckBox|TextBlock|RadioButton)>");
        foreach (var file in SourceFiles("*.axaml"))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in xamlAttr.Matches(text)) needed.Add(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value));
            foreach (Match m in xamlInner.Matches(text)) needed.Add(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value.Trim()));
        }
        needed.Remove("Eendraad");                                              // the product name stays

        // texts that reach Loc.T through a variable or a condition
        foreach (var w in new[] { "Warning", "Note", "Wall thickness (mm)", "Stair width (mm)", "Thickness (mm)", "Appliances", "(default)",
                     "Select", "Wall", "Window", "Door", "Stairs", "Sockets", "Switches", "Lights", "Light", "Dark", "System" })
            needed.Add(w);
        foreach (var f in FurnitureLibrary.All) { needed.Add(f.Name); needed.Add(f.Category); }
        foreach (var c in FurnitureLibrary.Categories) needed.Add(c);
        foreach (var v in SymbolGallery.All) needed.Add(v.Title);
        foreach (var l in PropertyCatalog.AllLabels) needed.Add(l);
        foreach (var v in PropertyCatalog.AllValueNames) needed.Add(v);
        foreach (var f in DocFields.All) { needed.Add(f.Label); needed.Add(f.Group); }

        var missing = needed.Where(n => !Loc.Translations.ContainsKey(n)).OrderBy(n => n).ToList();
        Assert.True(missing.Count == 0, "No Dutch translation for:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void TranslationsKeepTheirPlaceholders()
    {
        var holes = new Regex(@"\{\d+\}");
        foreach (var (english, dutch) in Loc.Translations)
        {
            Assert.False(string.IsNullOrWhiteSpace(dutch), english);
            Assert.Equal(holes.Matches(english).Select(m => m.Value).Order(), holes.Matches(dutch).Select(m => m.Value).Order());
        }
    }

    [Fact]
    public void TranslateDoesNotTouchTheGlobalLanguage()
    {
        Assert.Equal("Opslaan", Loc.Translate("nl", "Save"));
        Assert.Equal("Save", Loc.Translate("en", "Save"));
        Assert.Equal("Something new", Loc.Translate("nl", "Something new"));   // untranslated text falls back to English
        Assert.Equal("{0} waarschuwing(en), {1} opmerking(en)", Loc.Translate("nl", "{0} warning(s), {1} note(s)"));
    }

    [Fact]
    public void LanguageFollowsTheSystemCultureOnFirstRun()
    {
        Assert.Equal("nl", Loc.FromCulture(new CultureInfo("nl-BE")));
        Assert.Equal("nl", Loc.FromCulture(new CultureInfo("nl-NL")));
        Assert.Equal("en", Loc.FromCulture(new CultureInfo("fr-BE")));
        Assert.Equal("en", Loc.FromCulture(new CultureInfo("en-US")));
    }

    [Fact]
    public void SettingsAreSavedAndReloaded_AndADamagedFileMeansDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"settings-{Guid.NewGuid():N}.json");
        Assert.False(AppSettings.Load(path).Existed);
        Assert.Equal("light", AppSettings.Load(path).Theme);                         // light unless chosen otherwise

        new AppSettings(path) { Language = "nl", Theme = "dark" }.Save();
        var back = AppSettings.Load(path);
        Assert.True(back.Existed);
        Assert.Equal("nl", back.Language);
        Assert.Equal("dark", back.Theme);

        File.WriteAllText(path, "{ not json");
        var damaged = AppSettings.Load(path);
        Assert.False(damaged.Existed);
        Assert.Equal("light", damaged.Theme);

        File.WriteAllText(path, "{\"Language\":\"nl\",\"Theme\":\"neon\"}");
        Assert.Equal("light", AppSettings.Load(path).Theme);                         // unknown themes are ignored
    }
}