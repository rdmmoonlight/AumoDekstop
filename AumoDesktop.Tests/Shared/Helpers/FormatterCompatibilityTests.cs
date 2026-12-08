using System;
using System.Collections.Generic;
using AumoDekstop.Features.JournalEntries.Helpers;
using AumoDekstop.Features.Periods.Helpers;
using AumoDekstop.Features.Reports.FinancialStatements.Helpers;
using AumoDekstop.Features.Reports.TrialBalances.Helpers;
using AumoDekstop.Features.Shared.Formatting;
using FluentAssertions;
using Xunit;

namespace AumoDekstop.Tests.Shared.Helpers;

public class FormatterCompatibilityTests
{
    public static TheoryData<decimal?> LargeAndEdgeDecimalCases => new()
    {
        null,
        0m,
        -0.00m,
        -100m,
        -12500.75m,
        -9876543210.25m,
        -999999999999999999999999999m,
        9876543210.6m,
        999999999999999999999999999m
    };

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-12500.75)]
    [InlineData(-1500000000.4)]
    [InlineData(9876543210.6)]
    public void CurrencyFormatter_Format_MatchesFinancialStatementFormatter(double? rawValue)
    {
        decimal? value = rawValue.HasValue ? Convert.ToDecimal(rawValue.Value) : null;

        var expected = FinancialStatementFormatter.FormatCurrency(value);
        var actual = CurrencyFormatter.Format(value);

        actual.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(LargeAndEdgeDecimalCases))]
    public void CurrencyFormatter_Format_MatchesFinancialStatementFormatter_Decimal(decimal? value)
    {
        var expected = FinancialStatementFormatter.FormatCurrency(value);
        var actual = CurrencyFormatter.Format(value);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-12.345)]
    [InlineData(-100.0)]
    [InlineData(123456.789)]
    public void CurrencyFormatter_FormatPercent_MatchesFinancialStatementFormatter(double? rawValue)
    {
        decimal? value = rawValue.HasValue ? Convert.ToDecimal(rawValue.Value) : null;

        var expected = FinancialStatementFormatter.FormatPercent(value);
        var actual = CurrencyFormatter.FormatPercent(value);

        actual.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(LargeAndEdgeDecimalCases))]
    public void CurrencyFormatter_FormatPercent_MatchesFinancialStatementFormatter_Decimal(decimal? value)
    {
        var expected = FinancialStatementFormatter.FormatPercent(value);
        var actual = CurrencyFormatter.FormatPercent(value);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-250000.5)]
    [InlineData(-9876543210.25)]
    [InlineData(123456789012.75)]
    public void NumberFormatter_Format_MatchesTrialBalanceFormatter(double? rawValue)
    {
        decimal? value = rawValue.HasValue ? Convert.ToDecimal(rawValue.Value) : null;

        var expected = TrialBalanceFormatter.FormatNumber(value);
        var actual = NumberFormatter.Format(value);

        actual.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(LargeAndEdgeDecimalCases))]
    public void NumberFormatter_Format_MatchesTrialBalanceFormatter_Decimal(decimal? value)
    {
        var expected = TrialBalanceFormatter.FormatNumber(value);
        var actual = NumberFormatter.Format(value);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2026-12-07T14:45:00+07:00")]
    [InlineData("2026-12-07T07:45:00Z")]
    [InlineData("99999999999999999999999999999")]
    public void DateFormatter_FormatDate_MatchesJournalEntriesHelpers(string? input)
    {
        var expected = JournalEntriesHelpers.FormatDate(input);
        var actual = DateFormatter.FormatDate(input);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2026-11-01T00:00:00Z")]
    [InlineData("2026-12-07T23:30:00+07:00")]
    [InlineData("99999999999999999999999999999")]
    public void DateFormatter_FormatPeriod_MatchesPeriodFormatter(string? input)
    {
        var expected = PeriodFormatter.FormatPeriodDate(input);
        var actual = DateFormatter.FormatPeriod(input);

        actual.Should().Be(expected);
    }
}