using System.Globalization;

namespace TempMonitor.Tests;

public class FormattingTests
{
    [Theory]
    [InlineData(72.4, "°C", "72 °C")]
    [InlineData(72.6, "°C", "73 °C")]
    [InlineData(0, "%", "0 %")]
    [InlineData(105.0, "W", "105 W")]
    public void Format_rounds_and_appends_unit(double v, string unit, string expected) =>
        Assert.Equal(expected, Formatting.Format(v, unit));

    [Fact]
    public void Format_missing_value_is_dash() => Assert.Equal("—", Formatting.Format(null, "°C"));

    [Fact]
    public void CsvHeader_quotes_label_and_unit()
    {
        var header = Formatting.CsvHeader([("CPU uso", "%"), ("GPU temperatura", "°C")]);
        Assert.Equal("time,\"CPU uso (%)\",\"GPU temperatura (°C)\"", header);
    }

    [Fact]
    public void CsvHeader_matches_metrics_column_count()
    {
        var metrics = MainForm.CreateMetrics();
        var header = Formatting.CsvHeader(metrics.Select(m => (m.Label, m.Unit)));
        var row = Formatting.CsvRow(DateTime.Now, new double?[metrics.Count]);
        Assert.Equal(row.Split(',').Length, header.Split(',').Length);
    }

    [Fact]
    public void CsvRow_uses_iso_time_one_decimal_and_empty_for_missing()
    {
        var row = Formatting.CsvRow(new DateTime(2026, 12, 10, 14, 5, 9), [71.26, null, 0, 33.0]);
        Assert.Equal("2026-12-10T14:05:09,71.3,,0.0,33.0", row);
    }

    [Fact]
    public void CsvRow_is_culture_invariant()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
            var row = Formatting.CsvRow(new DateTime(2026, 1, 2, 3, 4, 5), [12.5]);
            Assert.Equal("2026-01-02T03:04:05,12.5", row);
        }
        finally { CultureInfo.CurrentCulture = old; }
    }
}
