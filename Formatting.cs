using System.Globalization;

namespace TempMonitor;

/// <summary>Text shown in the table/tray and lines written to the CSV log.</summary>
public static class Formatting
{
    /// <summary>Rounded value with unit (e.g. "72 °C"), or "—" when the sensor is missing.</summary>
    public static string Format(double? v, string unit) => v.HasValue ? $"{v.Value:0} {unit}" : "—";

    public static string CsvHeader(IEnumerable<(string Label, string Unit)> columns) =>
        string.Join(',', ["time", .. columns.Select(c => $"\"{c.Label} ({c.Unit})\"")]);

    /// <summary>ISO timestamp + one value per metric with one decimal (invariant culture); missing values are empty.</summary>
    public static string CsvRow(DateTime time, IEnumerable<double?> values) =>
        string.Join(',', [time.ToString("s", CultureInfo.InvariantCulture), .. values.Select(v => v?.ToString("0.0", CultureInfo.InvariantCulture) ?? "")]);
}
