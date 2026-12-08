using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AumoDesktop.Features.Periods.Models;
using AumoDesktop.Services;
using AumoDesktop.Services.Api;

namespace AumoDesktop.Features.Periods.Services;

public interface IPeriodsService
{
    event EventHandler? PeriodContextChanged;

    Task<GetPeriodsResponse> GetPeriodsAsync(CancellationToken cancellationToken = default);
    Task<PeriodsOpenInfo> GetPeriodsOpenInfoAsync(CancellationToken cancellationToken = default);
    Task<CreatePeriodResult> CreatePeriodAsync(CreatePeriodRequest createPeriodRequest, CancellationToken cancellationToken = default);
    Task SelectPeriodAsync(int id, CancellationToken cancellationToken = default);
    Task ClearPeriodSelectionAsync(CancellationToken cancellationToken = default);
    Task ClosePeriodAsync(int id, CancellationToken cancellationToken = default);
}

public sealed class PeriodsService : IPeriodsService
{
    private const string SourceContext = "PeriodsService";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ApiService _apiService;

    public event EventHandler? PeriodContextChanged;

    public PeriodsService(ApiService apiService)
    {
        _apiService = apiService ?? throw new ArgumentNullException(nameof(apiService));
    }

    private void NotifyPeriodChanged() => PeriodContextChanged?.Invoke(this, EventArgs.Empty);

    // Mendukung 3 bentuk respons API: PeriodItem[], { items: [...] }, atau GetPeriodsResponse
    public async Task<GetPeriodsResponse> GetPeriodsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _apiService.GetAsync<JsonElement>("api/v1/periods", cancellationToken);

            if (!response.IsSuccess)
            {
                string message = response.ErrorMessage ?? "Gagal memuat daftar periode.";
                AppLogger.Warn(SourceContext, $"GetPeriodsAsync gagal (StatusCode={response.StatusCode}): {message}");
                throw new InvalidOperationException(message);
            }

            var root = response.Data;

            if (root.ValueKind == JsonValueKind.Array)
            {
                var list = root.Deserialize<List<PeriodItem>>(JsonOptions) ?? new List<PeriodItem>();
                AppLogger.Info(SourceContext, $"GetPeriodsAsync sukses (array): jumlah={list.Count}.");
                return new GetPeriodsResponse { Periods = list };
            }

            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("items", out var itemsProp) &&
                itemsProp.ValueKind == JsonValueKind.Array)
            {
                var list = itemsProp.Deserialize<List<PeriodItem>>(JsonOptions) ?? new List<PeriodItem>();
                AppLogger.Info(SourceContext, $"GetPeriodsAsync sukses (items): jumlah={list.Count}.");
                return new GetPeriodsResponse { Periods = list };
            }

            var parsed = root.Deserialize<GetPeriodsResponse>(JsonOptions) ?? new GetPeriodsResponse();
            AppLogger.Info(SourceContext, $"GetPeriodsAsync sukses (object): jumlah={parsed.Periods.Count}.");
            return parsed;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, "Terjadi kesalahan saat memuat daftar periode.", ex);
            throw;
        }
    }

    public async Task<PeriodsOpenInfo> GetPeriodsOpenInfoAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _apiService.GetAsync<PeriodsOpenInfo>("api/v1/periods/open-info", cancellationToken);

            if (!response.IsSuccess)
            {
                string message = response.ErrorMessage ?? "Gagal memuat informasi pembukaan periode.";
                AppLogger.Warn(SourceContext, $"GetPeriodsOpenInfoAsync gagal (StatusCode={response.StatusCode}): {message}");
                throw new InvalidOperationException(message);
            }

            AppLogger.Info(SourceContext, "GetPeriodsOpenInfoAsync sukses.");
            return response.Data ?? new PeriodsOpenInfo();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, "Terjadi kesalahan saat memuat informasi pembukaan periode.", ex);
            throw;
        }
    }

    public async Task<CreatePeriodResult> CreatePeriodAsync(CreatePeriodRequest createPeriodRequest, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(createPeriodRequest);

        try
        {
            var response = await _apiService.PostAsync<CreatePeriodRequest, CreatePeriodResult>(
                "api/v1/periods",
                createPeriodRequest,
                cancellationToken);

            if (!response.IsSuccess)
            {
                string message = response.ErrorMessage ?? response.Data?.Message ?? "Gagal membuat periode baru.";
                AppLogger.Warn(SourceContext, $"CreatePeriodAsync gagal (StatusCode={response.StatusCode}): {message}");
                throw new InvalidOperationException(message);
            }

            AppLogger.Info(SourceContext, "CreatePeriodAsync sukses. Memicu PeriodContextChanged.");
            NotifyPeriodChanged();
            return response.Data ?? new CreatePeriodResult { Success = true };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, "Terjadi kesalahan saat membuat periode baru.", ex);
            throw;
        }
    }

    public async Task SelectPeriodAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _apiService.PostEmptyAsync<JsonElement>(
                $"api/v1/periods/select/{id}",
                cancellationToken);

            if (!response.IsSuccess)
            {
                string message = response.ErrorMessage ?? "Gagal memilih periode.";
                AppLogger.Warn(SourceContext, $"SelectPeriodAsync gagal untuk id={id} (StatusCode={response.StatusCode}): {message}");
                throw new InvalidOperationException(message);
            }

            AppLogger.Info(SourceContext, $"SelectPeriodAsync sukses untuk id={id}. Memicu PeriodContextChanged.");
            NotifyPeriodChanged();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, $"Terjadi kesalahan saat memilih periode id={id}.", ex);
            throw;
        }
    }

    public async Task ClearPeriodSelectionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _apiService.PostEmptyAsync<JsonElement>(
                "api/v1/periods/clear-selection",
                cancellationToken);

            if (!response.IsSuccess)
            {
                string message = response.ErrorMessage ?? "Gagal menghapus pilihan periode.";
                AppLogger.Warn(SourceContext, $"ClearPeriodSelectionAsync gagal (StatusCode={response.StatusCode}): {message}");
                throw new InvalidOperationException(message);
            }

            AppLogger.Info(SourceContext, "ClearPeriodSelectionAsync sukses. Memicu PeriodContextChanged.");
            NotifyPeriodChanged();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, "Terjadi kesalahan saat menghapus pilihan periode.", ex);
            throw;
        }
    }

    public async Task ClosePeriodAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _apiService.PostEmptyAsync<JsonElement>(
                $"api/v1/periods/close/{id}",
                cancellationToken);

            if (!response.IsSuccess)
            {
                string message = response.ErrorMessage ?? "Gagal menutup periode.";
                AppLogger.Warn(SourceContext, $"ClosePeriodAsync gagal untuk id={id} (StatusCode={response.StatusCode}): {message}");
                throw new InvalidOperationException(message);
            }

            AppLogger.Info(SourceContext, $"ClosePeriodAsync sukses untuk id={id}. Memicu PeriodContextChanged.");
            NotifyPeriodChanged();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, $"Terjadi kesalahan saat menutup periode id={id}.", ex);
            throw;
        }
    }
}
