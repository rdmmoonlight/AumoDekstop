using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AumoDesktop.Services;

namespace AumoDesktop.Services.Api;

internal sealed class ApiResponseParser
{
    private readonly JsonSerializerOptions _jsonOptions;

    public ApiResponseParser(JsonSerializerOptions jsonOptions)
    {
        ArgumentNullException.ThrowIfNull(jsonOptions);
        _jsonOptions = jsonOptions;
    }

    public async Task<ApiResponse<T>> BuildAsync<T>(
        string method,
        string path,
        HttpResponseMessage response,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(response);

        int statusCode = (int)response.StatusCode;

        if (response.IsSuccessStatusCode)
        {
            if (typeof(T) == typeof(bool))
            {
                return new ApiResponse<T>
                {
                    IsSuccess = true,
                    StatusCode = statusCode,
                    Data = (T)(object)true
                };
            }

            if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
            {
                return new ApiResponse<T>
                {
                    IsSuccess = true,
                    StatusCode = statusCode
                };
            }

            string rawSuccess = await response.Content.ReadAsStringAsync(ct);
            if (string.IsNullOrWhiteSpace(rawSuccess))
            {
                return new ApiResponse<T>
                {
                    IsSuccess = true,
                    StatusCode = statusCode
                };
            }

            try
            {
                T? data = JsonSerializer.Deserialize<T>(rawSuccess, _jsonOptions);
                return new ApiResponse<T>
                {
                    IsSuccess = true,
                    StatusCode = statusCode,
                    Data = data
                };
            }
            catch (NotSupportedException ex)
            {
                string message = $"Metadata JSON untuk tipe '{typeof(T).FullName}' belum terdaftar di JsonSerializerOptions/AppJsonContext.";
                AppLogger.Error("ApiService", $"Gagal mendeserialisasi respons {method} {path} (HTTP {statusCode}): {message}\n{ex}");

                return new ApiResponse<T>
                {
                    IsSuccess = false,
                    StatusCode = statusCode,
                    ErrorMessage = message
                };
            }
            catch (JsonException ex)
            {
                string snippet = rawSuccess.Length > 500 ? $"{rawSuccess[..500]}..." : rawSuccess;
                string message = $"Format JSON tidak valid pada {method} {path} (HTTP {statusCode}).";
                AppLogger.Error("ApiService", $"{message} Detail: {ex.Message}\nBody: {snippet}");

                return new ApiResponse<T>
                {
                    IsSuccess = false,
                    StatusCode = statusCode,
                    ErrorMessage = message
                };
            }
        }

        string errorBody = await response.Content.ReadAsStringAsync(ct);
        string trimmed = errorBody.TrimStart();

        string friendlyMessage = ApiErrorMapper.ExtractFriendlyErrorMessage(statusCode, response.ReasonPhrase, trimmed);
        string bodySnippet = trimmed.Length > 500 ? $"{trimmed[..500]}..." : trimmed;

        AppLogger.Error(
            "ApiService",
            $"HTTP {statusCode} ({response.ReasonPhrase}) pada {method} {path} -> {friendlyMessage}" +
            (string.IsNullOrWhiteSpace(bodySnippet) ? string.Empty : $"\nBody: {bodySnippet}"));

        return new ApiResponse<T>
        {
            IsSuccess = false,
            StatusCode = statusCode,
            ErrorMessage = friendlyMessage
        };
    }
}
