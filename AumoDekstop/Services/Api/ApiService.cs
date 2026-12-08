using System;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AumoDekstop.Features.Shared.Http;
using AumoDekstop.Services;

namespace AumoDekstop.Services.Api;

public class ApiService : IApiService
{
    private const string DefaultRateLimitMessage = "Terlalu banyak permintaan, tunggu sebentar.";

    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ApiExecutor _executor;

    public ApiService(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = AppJsonContext.Default
        };

        _executor = new ApiExecutor(new ApiResponseParser(_jsonOptions));
    }

    public static string MapStatusMessage(int statusCode, string? responseBody = null, string? fallbackMessage = null)
    {
        return statusCode switch
        {
            0 => "Server tidak dapat dihubungi",
            401 => "Sesi berakhir (ditangani handler)",
            403 => "Akses ditolak",
            404 => "Data tidak ditemukan",
            429 => BuildRateLimitMessage(responseBody),
            >= 500 and <= 599 => "Server bermasalah",
            _ => string.IsNullOrWhiteSpace(fallbackMessage)
                ? $"Permintaan gagal (HTTP {statusCode})"
                : fallbackMessage
        };
    }

    private static string BuildRateLimitMessage(string? responseBody)
    {
        var lockoutText = TryExtractLockoutEnd(responseBody);
        if (!string.IsNullOrWhiteSpace(lockoutText))
        {
            return $"{DefaultRateLimitMessage} Terkunci hingga: {lockoutText}.";
        }

        return DefaultRateLimitMessage;
    }

    private static string? TryExtractLockoutEnd(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (!TryFindPropertyCaseInsensitive(doc.RootElement, "lockoutEnd", out var prop))
            {
                return null;
            }

            if (prop.ValueKind == JsonValueKind.String)
            {
                var raw = prop.GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(raw))
                {
                    return null;
                }

                if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                {
                    return dto.ToLocalTime().ToString("dd MMM yyyy HH:mm:ss", CultureInfo.GetCultureInfo("id-ID"));
                }

                return raw;
            }

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out var unixSeconds))
            {
                var dto = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToLocalTime();
                return dto.ToString("dd MMM yyyy HH:mm:ss", CultureInfo.GetCultureInfo("id-ID"));
            }
        }
        catch (JsonException)
        {
            // Abaikan jika isi respons bukan JSON yang valid
        }

        return null;
    }

    private static bool TryFindPropertyCaseInsensitive(JsonElement element, string targetName, out JsonElement value)
    {
        value = default;

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }

                if (TryFindPropertyCaseInsensitive(property.Value, targetName, out value))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (TryFindPropertyCaseInsensitive(item, targetName, out value))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void SetAuthToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            TokenStore.Instance.Clear();
        }
        else
        {
            TokenStore.Instance.Set(token);
        }
    }

    public async Task<bool> CheckServerHealthAsync(string healthEndpoint = "health", CancellationToken ct = default)
    {
        var normalized = ApiEndpointHelper.Normalize(healthEndpoint);
        try
        {
            using var response = await _httpClient.GetAsync(normalized, ct);
            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                AppLogger.Warn("ApiService", $"Health check GET {normalized} gagal: HTTP {code} ({MapStatusMessage(code)})");
            }
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            AppLogger.Warn("ApiService", $"Health check GET {normalized} exception ({MapStatusMessage(0)}): {ex.Message}");
            return false;
        }
    }

    public Task<ApiResponse<T>> GetAsync<T>(string endpoint, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<T>("GET", path, () => _httpClient.GetAsync(path, ct), isIdempotent: true, ct);
    }

    public Task<ApiResponse<TResponse>> PostAsync<TRequest, TResponse>(string endpoint, TRequest payload, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<TResponse>("POST", path, () => _httpClient.PostAsJsonAsync(path, payload, _jsonOptions, ct), isIdempotent: false, ct);
    }

    public Task<ApiResponse<bool>> PostAsync<TRequest>(string endpoint, TRequest payload, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<bool>("POST", path, () => _httpClient.PostAsJsonAsync(path, payload, _jsonOptions, ct), isIdempotent: false, ct);
    }

    public Task<ApiResponse<TResponse>> PostEmptyAsync<TResponse>(string endpoint, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<TResponse>("POST", path, () => _httpClient.PostAsync(path, content: null, ct), isIdempotent: false, ct);
    }

    public Task<ApiResponse<bool>> PostEmptyAsync(string endpoint, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<bool>("POST", path, () => _httpClient.PostAsync(path, content: null, ct), isIdempotent: false, ct);
    }

    public Task<ApiResponse<TResponse>> PostMultipartAsync<TResponse>(string endpoint, MultipartFormDataContent content, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<TResponse>("POST", path, () => _httpClient.PostAsync(path, content, ct), isIdempotent: false, ct);
    }

    public Task<ApiResponse<TResponse>> PutAsync<TRequest, TResponse>(string endpoint, TRequest payload, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<TResponse>("PUT", path, () => _httpClient.PutAsJsonAsync(path, payload, _jsonOptions, ct), isIdempotent: true, ct);
    }

    public Task<ApiResponse<bool>> PutAsync<TRequest>(string endpoint, TRequest payload, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<bool>("PUT", path, () => _httpClient.PutAsJsonAsync(path, payload, _jsonOptions, ct), isIdempotent: true, ct);
    }

    public Task<ApiResponse<TResponse>> PatchAsync<TRequest, TResponse>(string endpoint, TRequest payload, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<TResponse>("PATCH", path, () => _httpClient.PatchAsJsonAsync(path, payload, _jsonOptions, ct), isIdempotent: false, ct);
    }

    public Task<ApiResponse<bool>> PatchAsync<TRequest>(string endpoint, TRequest payload, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<bool>("PATCH", path, () => _httpClient.PatchAsJsonAsync(path, payload, _jsonOptions, ct), isIdempotent: false, ct);
    }

    public Task<ApiResponse<bool>> DeleteAsync(string endpoint, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<bool>("DELETE", path, () => _httpClient.DeleteAsync(path, ct), isIdempotent: true, ct);
    }

    public Task<ApiResponse<TResponse>> DeleteAsync<TResponse>(string endpoint, CancellationToken ct = default)
    {
        var path = ApiEndpointHelper.Normalize(endpoint);
        return _executor.SendAsync<TResponse>("DELETE", path, () => _httpClient.DeleteAsync(path, ct), isIdempotent: true, ct);
    }
}
