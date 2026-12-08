using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AumoDesktop.Services;

[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSourceGenerationOptions(WriteIndented = true)]
internal partial class AppLocalSettingsJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Penyimpanan pengaturan lokal berbasis file JSON di %LOCALAPPDATA%\AumoDesktop\settings.json.
/// Menggunakan JsonSerializerContext (source generator) agar aman saat reflection-based serialization dinonaktifkan.
/// </summary>
public static class AppLocalSettings
{
    private const string AppFolderName = "AumoDesktop";
    private const string SettingsFileName = "settings.json";
    private const string SourceContext = "AppLocalSettings";

    private static readonly object _lock = new();
    private static readonly string _folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppFolderName);
    private static readonly string _filePath = Path.Combine(_folder, SettingsFileName);

    private static Dictionary<string, string>? _cache;

    public static string FolderPath => _folder;
    public static string FilePath => _filePath;

    public static string? GetString(string key)
    {
        lock (_lock)
        {
            var data = Load();
            return data.TryGetValue(key, out var value) ? value : null;
        }
    }

    public static bool GetBool(string key, bool defaultValue = false)
    {
        var raw = GetString(key);
        return bool.TryParse(raw, out var parsed) ? parsed : defaultValue;
    }

    public static void SetString(string key, string value)
    {
        lock (_lock)
        {
            var data = Load();
            data.TryGetValue(key, out var previousValue);
            bool existed = data.ContainsKey(key);

            data[key] = value;

            if (!Save(data))
            {
                if (existed && previousValue is not null)
                {
                    data[key] = previousValue;
                }
                else
                {
                    data.Remove(key);
                }
            }
        }
    }

    public static void SetBool(string key, bool value) => SetString(key, value.ToString());

    public static void Remove(string key)
    {
        lock (_lock)
        {
            var data = Load();
            if (!data.TryGetValue(key, out var previousValue))
            {
                return;
            }

            data.Remove(key);

            if (!Save(data))
            {
                data[key] = previousValue;
            }
        }
    }

    private static Dictionary<string, string> Load()
    {
        if (_cache is not null)
        {
            return _cache;
        }

        try
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                _cache = JsonSerializer.Deserialize(
                             json,
                             AppLocalSettingsJsonContext.Default.DictionaryStringString)
                         ?? new Dictionary<string, string>(StringComparer.Ordinal);
                return _cache;
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, $"Gagal membaca settings.json dari '{_filePath}'.", ex);
        }

        _cache = new Dictionary<string, string>(StringComparer.Ordinal);
        return _cache;
    }

    private static bool Save(Dictionary<string, string> data)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            var json = JsonSerializer.Serialize(
                data,
                AppLocalSettingsJsonContext.Default.DictionaryStringString);
            File.WriteAllText(_filePath, json);
            return true;
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, $"Gagal menyimpan settings.json ke '{_filePath}'.", ex);
            return false;
        }
    }
}
