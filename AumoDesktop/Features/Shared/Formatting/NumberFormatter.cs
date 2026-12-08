using System;
using System.Globalization;

namespace AumoDesktop.Features.Shared.Formatting;

public static class NumberFormatter
{
    private static readonly CultureInfo IdCulture = new("id-ID");

    /// <summary>
    /// Memformat angka dengan pemisah ribuan (id-ID), nilai nol/null menjadi "-",
    /// dan nilai negatif dibulatkan pada nilai absolutnya tanpa tanda minus.
    /// </summary>
    public static string Format(decimal? n)
    {
        var value = n ?? 0m;
        if (value == 0m)
        {
            return "-";
        }

        var roundedAbs = Math.Round(Math.Abs(value), 0, MidpointRounding.AwayFromZero);
        return roundedAbs.ToString("N0", IdCulture);
    }
}