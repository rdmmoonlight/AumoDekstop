using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using AumoDesktop.Services;
using AumoDesktop.Services.Api;

namespace AumoDesktop.Features.ChartOfAccounts.Services;

public record GetChartOfAccountsParams(
    string? Search = null,
    string? Category = null
);

public class CreateAccountRequest
{
    [JsonPropertyName("referenceNumber")]
    public int ReferenceNumber { get; set; }

    [JsonPropertyName("accountName")]
    public string AccountName { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public AccountType Type { get; set; }

    [JsonPropertyName("role")]
    public AccountRole Role { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;
}

public class UpdateAccountRequest
{
    [JsonPropertyName("referenceNumber")]
    public int ReferenceNumber { get; set; }

    [JsonPropertyName("accountName")]
    public string AccountName { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public AccountType Type { get; set; }

    [JsonPropertyName("role")]
    public AccountRole Role { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }
}

[JsonSerializable(typeof(List<Account>))]
[JsonSerializable(typeof(ChartOfAccountsList))]
internal partial class ChartOfAccountsJsonContext : JsonSerializerContext
{
}

public interface IChartOfAccountsService
{
    Task<ChartOfAccountsList> GetChartOfAccountsAsync(GetChartOfAccountsParams? parameters = null, CancellationToken cancellationToken = default);
    Task CreateChartOfAccountAsync(CreateAccountRequest request, CancellationToken cancellationToken = default);
    Task UpdateChartOfAccountAsync(int id, UpdateAccountRequest request, CancellationToken cancellationToken = default);
    Task DeleteChartOfAccountAsync(int id, CancellationToken cancellationToken = default);
}

public class ChartOfAccountsService : IChartOfAccountsService
{
    private const string BaseEndpoint = "api/v1/chart-of-accounts";
    private const string SourceContext = "ChartOfAccountsService";

    private readonly ApiService _apiService;

    public ChartOfAccountsService(ApiService apiService)
    {
        _apiService = apiService ?? throw new ArgumentNullException(nameof(apiService));
    }

    public async Task<ChartOfAccountsList> GetChartOfAccountsAsync(
        GetChartOfAccountsParams? parameters = null,
        CancellationToken cancellationToken = default)
    {
        var queryParts = new List<string>();

        if (!string.IsNullOrWhiteSpace(parameters?.Search))
        {
            queryParts.Add($"Search={Uri.EscapeDataString(parameters.Search)}");
        }

        if (!string.IsNullOrWhiteSpace(parameters?.Category))
        {
            queryParts.Add($"Category={Uri.EscapeDataString(parameters.Category)}");
        }

        var url = queryParts.Count > 0
            ? $"{BaseEndpoint}?{string.Join("&", queryParts)}"
            : BaseEndpoint;

        AppLogger.Info(SourceContext, $"Mengambil daftar akun dari '{url}'.");

        var response = await _apiService.GetAsync<JsonElement>(url, cancellationToken);
        EnsureSuccess(response, $"GET {url}");

        var result = NormalizeList(response.Data);
        AppLogger.Info(SourceContext, $"Daftar akun dimuat: {result.Accounts.Count} akun.");
        return result;
    }

    public async Task CreateChartOfAccountAsync(
        CreateAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        AppLogger.Info(SourceContext, $"Menambah akun baru (ref={request.ReferenceNumber}, type={request.Type}).");

        var response = await _apiService.PostAsync(BaseEndpoint, request, cancellationToken);
        EnsureSuccess(response, $"POST {BaseEndpoint}");

        AppLogger.Info(SourceContext, $"Akun baru berhasil dibuat (ref={request.ReferenceNumber}).");
    }

    public async Task UpdateChartOfAccountAsync(
        int id,
        UpdateAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        AppLogger.Info(SourceContext, $"Memperbarui akun id={id} (ref={request.ReferenceNumber}, active={request.IsActive}).");

        var response = await _apiService.PutAsync($"{BaseEndpoint}/{id}", request, cancellationToken);
        EnsureSuccess(response, $"PUT {BaseEndpoint}/{id}");

        AppLogger.Info(SourceContext, $"Akun id={id} berhasil diperbarui.");
    }

    public async Task DeleteChartOfAccountAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        AppLogger.Info(SourceContext, $"Menghapus akun id={id}.");

        var response = await _apiService.DeleteAsync($"{BaseEndpoint}/{id}", cancellationToken);
        EnsureSuccess(response, $"DELETE {BaseEndpoint}/{id}");

        AppLogger.Info(SourceContext, $"Akun id={id} berhasil dihapus.");
    }

    /// <summary>
    /// Menormalkan respons JSON agar mendukung bentuk array langsung maupun objek pembungkus
    /// { success, selectedPeriodName, accounts }.
    /// </summary>
    private ChartOfAccountsList NormalizeList(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            var accounts = root.Deserialize(ChartOfAccountsJsonContext.Default.ListAccount)
                           ?? new List<Account>();
            return new ChartOfAccountsList
            {
                Success = true,
                SelectedPeriodName = null,
                Accounts = accounts
            };
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            var list = root.Deserialize(ChartOfAccountsJsonContext.Default.ChartOfAccountsList);
            return list ?? new ChartOfAccountsList { Success = true };
        }

        AppLogger.Warn(
            SourceContext,
            $"Bentuk JSON tidak dikenali ({root.ValueKind}), mengembalikan daftar kosong.");
        return new ChartOfAccountsList { Success = true };
    }

    private static void EnsureSuccess<T>(ApiResponse<T> response, string operation)
    {
        if (!response.IsSuccess)
        {
            string message = response.ErrorMessage ?? "Permintaan ke server gagal.";
            AppLogger.Error(
                SourceContext,
                $"Gagal pada {operation} (StatusCode={response.StatusCode}): {message}");
            throw new InvalidOperationException(message);
        }
    }
}
