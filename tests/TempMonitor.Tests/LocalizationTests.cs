using System.Collections;
using System.Globalization;

namespace TempMonitor.Tests;

public class LocalizationTests
{
    static SortedSet<string> Keys(CultureInfo culture)
    {
        var set = L10n.Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
                  ?? throw new Xunit.Sdk.XunitException($"no resources for '{culture.Name}'");
        return new(set.Cast<DictionaryEntry>().Select(e => (string)e.Key), StringComparer.Ordinal);
    }

    public static TheoryData<string> Translations() =>
        [.. L10n.Languages.Select(l => l.Code).Where(c => c != L10n.Default)];

    [Theory]
    [MemberData(nameof(Translations))]
    public void Every_locale_has_the_same_keys_as_the_original(string code) =>
        Assert.Equal(Keys(CultureInfo.InvariantCulture), Keys(CultureInfo.GetCultureInfo(code)));

    static SortedSet<string> Placeholders(string text) =>
        new(System.Text.RegularExpressions.Regex.Matches(text, @"\{(\d+)[^}]*\}").Select(m => m.Groups[1].Value),
            StringComparer.Ordinal);

    [Theory]
    [MemberData(nameof(Translations))]
    public void Every_translation_keeps_the_format_placeholders(string code)
    {
        var culture = CultureInfo.GetCultureInfo(code);
        foreach (var key in Keys(CultureInfo.InvariantCulture))
        {
            var original = L10n.Resources.GetString(key, CultureInfo.InvariantCulture)!;
            var translated = L10n.Resources.GetString(key, culture)!;
            Assert.True(Placeholders(original).SetEquals(Placeholders(translated)),
                $"'{key}' in '{code}' has placeholders {string.Join(",", Placeholders(translated))}, " +
                $"expected {string.Join(",", Placeholders(original))}");
        }
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Every_string_is_a_valid_format_string(string code)
    {
        var culture = CultureInfo.GetCultureInfo(code);
        var args = Enumerable.Repeat<object?>("x", 10).ToArray();
        foreach (var key in Keys(CultureInfo.InvariantCulture))
        {
            var text = L10n.Resources.GetString(key, culture)!;
            if (Placeholders(text).Count == 0) continue;
            var ex = Record.Exception(() => string.Format(culture, text, args));
            Assert.True(ex is null, $"'{key}' in '{code}' is not a valid format string: {ex?.Message}");
        }
    }

    public static TheoryData<string> AllLanguages() => [.. L10n.Languages.Select(l => l.Code)];

    [Fact]
    public void Every_metric_has_a_label() =>
        Assert.All(MainForm.CreateMetrics(), m =>
            Assert.NotNull(L10n.Resources.GetString("metric." + m.Key, CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("ru", "en-US", "ru")]   // saved choice wins
    [InlineData("xx", "en-US", "en")]   // unknown saved value is ignored
    [InlineData(null, "en-GB", "en")]
    [InlineData(null, "pt-PT", "pt-BR")]
    [InlineData(null, "ru-RU", "ru")]
    [InlineData(null, "de-DE", "pt-BR")] // unsupported: the app's original language
    public void Resolve_picks_saved_then_system_then_default(string? saved, string system, string expected) =>
        Assert.Equal(expected, L10n.Resolve(saved, CultureInfo.GetCultureInfo(system)));
}
