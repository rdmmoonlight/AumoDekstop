using System;
using System.Net.Http;
using AumoDesktop.Features.Auth.Services;
using AumoDesktop.Features.Auth.ViewModels;
using AumoDesktop.Features.ChartOfAccounts;
using AumoDesktop.Features.ChartOfAccounts.Services;
using AumoDesktop.Features.ChartOfAccounts.Views;
using AumoDesktop.Features.JournalEntry.Services;
using AumoDesktop.Features.JournalEntry.ViewModels;
using AumoDesktop.Features.Periods.Services;
using AumoDesktop.Features.Periods.ViewModels;
using AumoDesktop.Features.Reports.FinancialStatements.Services;
using AumoDesktop.Features.Reports.FinancialStatements.ViewModels;
using AumoDesktop.Features.Reports.FinancialStatements.Views;
using AumoDesktop.Features.Reports.GeneralLedgers;
using AumoDesktop.Features.Reports.TrialBalances.Services;
using AumoDesktop.Features.Reports.TrialBalances.ViewModels;
using AumoDesktop.Features.Reports.TrialBalances.Views;
using AumoDesktop.Features.Reports.Worksheet;
using AumoDesktop.Features.Shared.Http;
using AumoDesktop.Services;
using AumoDesktop.Services.Api;
using Microsoft.Extensions.DependencyInjection;

namespace AumoDesktop.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddAumoServices(this IServiceCollection services)
    {
        // 0. Penyimpanan token terpusat & handler autentikasi HTTP
        services.AddSingleton<ITokenStore>(_ => TokenStore.Instance);
        services.AddTransient<AuthHeaderHandler>();

        // 1. Named HttpClient untuk backend Render (tanpa ColdStartRetryHandler, retry dikelola ApiService)
        services.AddHttpClient("AumoApi", client =>
        {
            client.BaseAddress = new Uri(ApiConfig.BaseUrl);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"AumoDesktop/{GitHubUpdateService.GetCurrentVersionString()}");
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-Client-Platform", "Windows-Desktop");

            // Timeout per-request cukup 30-45 detik karena retry loop dikelola di level ApiService
            client.Timeout = TimeSpan.FromSeconds(45);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        })
        .AddHttpMessageHandler<AuthHeaderHandler>();

        // 2. Satu-satunya pintu akses HTTP (tepat satu CreateClient("AumoApi"))
        services.AddSingleton<ApiService>(sp =>
            new ApiService(sp.GetRequiredService<IHttpClientFactory>().CreateClient("AumoApi")));
        services.AddSingleton<IApiService>(sp => sp.GetRequiredService<ApiService>());

        // 3. Autentikasi & Google OAuth
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IGoogleAuthProvider, DesktopGoogleAuthProvider>();

        // 4. Periods
        services.AddSingleton<IPeriodsService, PeriodsService>();

        // 5. Chart Of Accounts
        services.AddSingleton<IChartOfAccountsService, ChartOfAccountsService>();
        services.AddTransient<ChartOfAccountsViewModel>();
        services.AddTransient<ChartOfAccountsPage>();

        // 6. Journal Entry
        services.AddSingleton<IJournalEntryService, JournalEntryService>();
        services.AddTransient<JournalEntryFormViewModel>();

        // 7. Auth & Periods ViewModels
        services.AddTransient<GoogleSignInViewModel>();
        services.AddTransient<LoginViewModel>();
        services.AddTransient<RegisterViewModel>();
        services.AddTransient<PeriodsPageViewModel>();

        // 8. General Ledgers, Trial Balances & Worksheet
        services.AddSingleton<IGeneralLedgersService, GeneralLedgersService>();
        services.AddSingleton<ITrialBalancesApiService, TrialBalancesApiService>();
        services.AddSingleton<IWorksheetService, WorksheetService>();
        services.AddTransient<WorksheetPageViewModel>();
        services.AddTransient<WorksheetPage>();
        services.AddTransient<UnadjustedTrialBalanceViewModel>();
        services.AddTransient<AdjustedTrialBalanceViewModel>();
        services.AddTransient<PostClosingTrialBalanceViewModel>();
        services.AddTransient<UnadjustedTrialBalancePage>();
        services.AddTransient<AdjustedTrialBalancePage>();
        services.AddTransient<PostClosingTrialBalancePage>();

        // 9. Financial Statements
        services.AddSingleton<IFinancialStatementsApiService, FinancialStatementsApiService>();
        services.AddTransient<IncomeStatementViewModel>();
        services.AddTransient<RetainedEarningsViewModel>();
        services.AddTransient<StatementOfCashFlowViewModel>();
        services.AddTransient<StatementOfFinancialPositionViewModel>();
        services.AddTransient<IncomeStatementPage>();
        services.AddTransient<RetainedEarningsPage>();
        services.AddTransient<StatementOfCashFlowPage>();
        services.AddTransient<StatementOfFinancialPositionPage>();

        return services;
    }
}
