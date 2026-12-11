using System.Globalization;
using System.Resources;
using Microsoft.Win32;

// Resources/Strings.resx holds the original pt-BR text; Strings.<lang>.resx hold the translations.
[assembly: NeutralResourcesLanguage("pt-BR")]

namespace TempMonitor;

/// <summary>UI language: translated strings, the active culture and the saved choice.</summary>
public static class L10n
{
    public sealed record Language(string Code, string NativeName);

    /// <summary>Supported languages, each shown in its own name.</summary>
    public static readonly Language[] Languages =
    [
        new("pt-BR", "Português (Brasil)"),
        new("en", "English"),
        new("ru", "Русский"),
    ];

    /// <summary>The app's original language, used when the system language is not supported.</summary>
    public const string Default = "pt-BR";

    const string RegistryKey = @"Software\TempMonitor";
    const string RegistryValue = "Language";

    internal static readonly ResourceManager Resources = new("TempMonitor.Resources.Strings", typeof(L10n).Assembly);

    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo(Default);

    /// <summary>Raised after <see cref="Set"/> changes the language.</summary>
    public static event Action? Changed;

    public static string T(string key) => Resources.GetString(key, Culture) ?? key;

    public static string T(string key, params object?[] args) => string.Format(Culture, T(key), args);

    /// <summary>Saved choice if supported, else the system UI language if supported, else <see cref="Default"/>.</summary>
    public static string Resolve(string? saved, CultureInfo system)
    {
        if (saved != null && Languages.Any(l => l.Code == saved)) return saved;
        for (var c = system; !string.IsNullOrEmpty(c.Name); c = c.Parent)
        {
            var hit = Languages.FirstOrDefault(l => string.Equals(l.Code, c.Name, StringComparison.OrdinalIgnoreCase))
                   ?? Languages.FirstOrDefault(l => l.Code.Split('-')[0] == c.TwoLetterISOLanguageName);
            if (hit != null) return hit.Code;
        }
        return Default;
    }

    /// <summary>Picks the startup language from the saved choice or the system language.</summary>
    public static void Init() => Apply(Resolve(Load(), CultureInfo.CurrentUICulture));

    /// <summary>Switches the UI language and remembers the choice for the next start.</summary>
    public static void Set(string code)
    {
        if (code == Culture.Name) return;
        Apply(code);
        Save(code);
        Changed?.Invoke();
    }

    static void Apply(string code)
    {
        Culture = CultureInfo.GetCultureInfo(code);
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = Culture;
    }

    static string? Load()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKey);
            return key?.GetValue(RegistryValue) as string;
        }
        catch (Exception) { return null; }
    }

    static void Save(string code)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryKey);
            key.SetValue(RegistryValue, code);
        }
        catch (Exception) { } // Not being able to remember the choice must not break the app.
    }
}
