using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Serilog;
using Serilog.Events;

namespace AumoDesktop.Services;

public static class AppLogger
{
    private const string FileName = "crash_log.txt";
    private const int RetentionDays = 30;
    private const long MaxBytes = 200_000;
    public const string EmptyMessage = "Belum ada log.";

    private static readonly object SyncLock = new();
    private static ILogger? _logger;
    private static string? _logFilePath;
    private static bool _initialized;

    public static string LogFilePath => _logFilePath ?? string.Empty;

    /// <summary>
    /// Panggil sekali di App.xaml.cs saat aplikasi mulai.
    /// Aman untuk unpackaged maupun MSIX packaged WinUI 3.
    /// </summary>
    public static void Init(string? customDirectory = null)
    {
        if (_initialized)
        {
            return;
        }

        lock (SyncLock)
        {
            if (_initialized)
            {
                return;
            }

            var baseDir = customDirectory
                ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AumoDesktop",
                    "Logs");

            Directory.CreateDirectory(baseDir);
            _logFilePath = Path.Combine(baseDir, FileName);

            CleanupExpiredLogFiles(baseDir, RetentionDays);

            _logger = CreateFileLogger(_logFilePath);
            Log.Logger = _logger;
            _initialized = true;
        }
    }

    public static void Info(string tag, string message)
    {
        Debug.WriteLine($"[INFO/{tag}] {message}");
        GetLogger().Information("{Message}", message);
    }

    public static void Warn(string tag, string message)
    {
        Debug.WriteLine($"[WARN/{tag}] {message}");
        GetLogger().Warning("{Message}", message);
    }

    public static void Error(string tag, string message, Exception? exception = null)
    {
        // Pembatalan Task/CancellationToken bukan error.
        if (exception is OperationCanceledException)
        {
            return;
        }

        Debug.WriteLine($"[ERROR/{tag}] {message}\n{exception}");
        GetLogger().Error(exception, "{Message}", message);
    }

    /// <summary>
    /// Khusus crash tak tertangani. Di-flush sinkron di thread pemanggil
    /// karena proses bisa segera mati.
    /// </summary>
    public static void Fatal(string tag, string message, Exception? exception = null)
    {
        Debug.WriteLine($"[FATAL/{tag}] {message}\n{exception}");
        try
        {
            GetLogger().Fatal(exception, "{Message}", message);
            FlushAndClose();
        }
        catch
        {
            // Jangan biarkan logging menyebabkan crash tambahan.
        }
    }

    public static void FlushAndClose()
    {
        try
        {
            lock (SyncLock)
            {
                if (_logger is IDisposable disposableLogger)
                {
                    disposableLogger.Dispose();
                }

                if (!string.IsNullOrEmpty(_logFilePath))
                {
                    var dir = Path.GetDirectoryName(_logFilePath);
                    if (!string.IsNullOrEmpty(dir))
                    {
                        CleanupExpiredLogFiles(dir, RetentionDays);
                        _logger = CreateFileLogger(_logFilePath);
                        Log.Logger = _logger;
                    }
                }
            }
        }
        catch
        {
            // Jangan biarkan logging menyebabkan crash tambahan.
        }
    }

    public static void Shutdown()
    {
        try
        {
            lock (SyncLock)
            {
                if (!_initialized)
                {
                    return;
                }

                Log.CloseAndFlush();
                _logger = null;
                _initialized = false;
            }
        }
        catch
        {
            // Jangan biarkan logging menyebabkan crash tambahan.
        }
    }

    public static string Read()
    {
        try
        {
            lock (SyncLock)
            {
                if (string.IsNullOrEmpty(_logFilePath) || !File.Exists(_logFilePath))
                {
                    return EmptyMessage;
                }

                var info = new FileInfo(_logFilePath);
                if (info.Length == 0)
                {
                    return EmptyMessage;
                }

                using var stream = new FileStream(
                    _logFilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return reader.ReadToEnd();
            }
        }
        catch (Exception ex)
        {
            return $"Gagal membaca log: {ex.Message}";
        }
    }

    public static void Clear()
    {
        try
        {
            lock (SyncLock)
            {
                if (!string.IsNullOrEmpty(_logFilePath) && File.Exists(_logFilePath))
                {
                    using var stream = new FileStream(
                        _logFilePath,
                        FileMode.OpenOrCreate,
                        FileAccess.Write,
                        FileShare.ReadWrite);
                    stream.SetLength(0);
                }
            }
        }
        catch
        {
            // Jangan biarkan logging menyebabkan crash tambahan.
        }
    }

    private static ILogger CreateFileLogger(string logFilePath)
    {
        return new LoggerConfiguration()
            .MinimumLevel.Debug()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .WriteTo.File(
                path: logFilePath,
                formatProvider: CultureInfo.InvariantCulture,
                fileSizeLimitBytes: MaxBytes,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: 3,
                shared: true,
                flushToDiskInterval: TimeSpan.FromSeconds(1),
                encoding: Encoding.UTF8,
                outputTemplate: "{NewLine}[{Timestamp:yyyy-MM-dd HH:mm:ss}] {Level:u4}/{SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private static void CleanupExpiredLogFiles(string directory, int maxAgeDays)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            // Batas usia kalender: file dengan tanggal modifikasi lokal lebih lama dari 30 hari kalender.
            DateTime cutoffDate = DateTime.Today.AddDays(-maxAgeDays);

            foreach (string filePath in Directory.EnumerateFiles(directory, "*.log*"))
            {
                try
                {
                    DateTime fileDate = File.GetLastWriteTime(filePath).Date;
                    if (fileDate < cutoffDate)
                    {
                        File.Delete(filePath);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[WARN/AppLogger] Gagal menghapus file log lama '{filePath}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[WARN/AppLogger] Gagal memindai folder log '{directory}': {ex.Message}");
        }
    }

    private static ILogger GetLogger()
    {
        if (!_initialized || _logger is null)
        {
            Init();
        }

        return _logger!.ForContext("SourceContext", "App");
    }
}
