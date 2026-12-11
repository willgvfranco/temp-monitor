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
