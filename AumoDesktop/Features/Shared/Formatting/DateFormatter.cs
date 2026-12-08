
using System;
using System.Globalization;

namespace AumoDesktop.Features.Shared.Formatting;

public static class DateFormatter
{
    private static readonly CultureInfo IndonesianCulture = new("id-ID");

    /// <summary>
    /// Memformat string tanggal menjadi format Indonesia ("d MMMM yyyy").
    /// Mengembalikan string kosong jika null, kosong/whitespace, atau gagal diparsing.
    /// </summary>
    public static string FormatDate(string? dateString)
    {
        if (string.IsNullOrWhiteSpace(dateString))
        {
            return string.Empty;
        }

        if (DateTimeOffset.TryParse(dateString, out var date))
        {
            return date.ToString("d MMMM yyyy", IndonesianCulture);
        }

        return string.Empty;
    }

    /// <summary>
    /// Memformat tanggal periode ISO dari API (UTC) menjadi format Indonesia ("d MMMM yyyy").
    /// Mengembalikan "-" jika null/kosong, atau mengembalikan nilai asli jika gagal diparsing.
    /// </summary>
    public static string FormatPeriod(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "-";
        }

        if (!DateTimeOffset.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var date))
        {
            return value;
        }

        return date.UtcDateTime.ToString("d MMMM yyyy", IndonesianCulture);
    }
}