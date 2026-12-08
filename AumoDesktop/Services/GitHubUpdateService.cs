using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace AumoDesktop.Services;

public sealed class UpdateInfo
{
    public string VersionTag { get; set; } = string.Empty;
    public string ReleaseNotes { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
}

[JsonSerializable(typeof(GitHubRelease[]))]
[JsonSerializable(typeof(GitHubRelease))]
[JsonSerializable(typeof(GitHubAsset[]))]
[JsonSerializable(typeof(GitHubAsset))]
internal partial class GitHubUpdateJsonContext : JsonSerializerContext
{
}

public class GitHubUpdateService
{
    private const string RepoOwner = "rdmmoonlight";
    private const string RepoName = "AumoDesktopApp";
    private const string SourceContext = "GitHubUpdateService";

    private static readonly HttpClient _httpClient = new()
    {
        DefaultRequestHeaders =
        {
            // GitHub API wajib menyertakan User-Agent
            { "User-Agent", "AumoDesktop-Installer-Updater" }
        }
    };

    /// <summary>
    /// Membersihkan sisa file executable lama (.old) dari proses update sebelumnya.
    /// Panggil method ini di constructor MainWindow().
    /// </summary>
    public static void CleanupOldExecutable()
    {
        try
        {
            string? currentExe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(currentExe))
            {
                string oldExe = currentExe + ".old";
                if (File.Exists(oldExe))
                {
                    File.Delete(oldExe);
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn(SourceContext, $"Gagal menghapus file .old: {ex.Message}");
        }
    }

    /// <summary>
    /// Mengambil versi aplikasi saat ini dari InformationalVersion (contoh: 26.11.1.PC)
    /// </summary>
    public static string GetCurrentVersionString()
    {
        var infoVersion = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion ?? "0.0.0.PC";

        // Bersihkan metadata commit hash (+abc1234) jika ada
        int plusIndex = infoVersion.IndexOf('+');
        return plusIndex >= 0 ? infoVersion[..plusIndex] : infoVersion;
    }

    /// <summary>
    /// Mengecek apakah ada versi .PC (installer) yang lebih baru di GitHub Releases.
    /// </summary>
    public static async Task<UpdateInfo?> CheckForUpdateAsync()
    {
        try
        {
            string apiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases?per_page=15";
            using var response = await _httpClient.GetAsync(apiUrl);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var releases = JsonSerializer.Deserialize(
                json,
                GitHubUpdateJsonContext.Default.GitHubReleaseArray);

            if (releases is null || releases.Length == 0)
            {
                AppLogger.Info(SourceContext, "Tidak ada rilis ditemukan di GitHub Releases.");
                return null;
            }

            // Cari rilis pertama (terbaru) yang bukan draft/prerelease dan berakhiran .PC
            var latestPcRelease = releases.FirstOrDefault(r =>
                !r.Draft &&
                !r.Prerelease &&
                r.TagName.EndsWith(".PC", StringComparison.OrdinalIgnoreCase));

            if (latestPcRelease is null)
            {
                AppLogger.Info(SourceContext, "Tidak ada rilis publik berakhiran .PC yang ditemukan.");
                return null;
            }

            Version currentVersion = ParseCalVer(GetCurrentVersionString());
            Version latestVersion = ParseCalVer(latestPcRelease.TagName);

            if (latestVersion > currentVersion)
            {
                // Cari file installer (Setup*.exe) pada aset rilis
                var portableAsset = latestPcRelease.Assets.FirstOrDefault(a =>
                    a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                    a.Name.StartsWith("Setup", StringComparison.OrdinalIgnoreCase));

                if (portableAsset is not null)
                {
                    AppLogger.Info(
                        SourceContext,
                        $"Update tersedia: {latestPcRelease.TagName} (aset: {portableAsset.Name}).");

                    return new UpdateInfo
                    {
                        VersionTag = latestPcRelease.TagName,
                        ReleaseNotes = latestPcRelease.Body ?? "Pembaruan versi terbaru tersedia.",
                        DownloadUrl = portableAsset.BrowserDownloadUrl,
                        FileName = portableAsset.Name
                    };
                }

                AppLogger.Warn(
                    SourceContext,
                    $"Rilis {latestPcRelease.TagName} lebih baru, tetapi aset Setup*.exe tidak ditemukan.");
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, "Gagal mengecek update dari GitHub Releases.", ex);
        }

        return null;
    }

    /// <summary>
    /// Mengunduh installer terbaru ke folder sementara, lalu menjalankannya secara silent.
    /// Installer (Inno Setup) menutup aplikasi, memperbarui file, dan membuka ulang aplikasi.
    /// </summary>
    public static async Task DownloadAndInstallAsync(UpdateInfo update, IProgress<double>? progress = null)
    {
        string installerPath = Path.Combine(Path.GetTempPath(), update.FileName);

        try
        {
            // 1. Unduh installer ke folder Temp
            using var response = await _httpClient.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            long? totalBytes = response.Content.Headers.ContentLength;
            await using var contentStream = await response.Content.ReadAsStreamAsync();
            await using (var fileStream = new FileStream(installerPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
            {
                var buffer = new byte[8192];
                long totalRead = 0;
                int bytesRead;

                while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                    totalRead += bytesRead;

                    if (totalBytes.HasValue && totalBytes.Value > 0)
                    {
                        double percentage = (double)totalRead / totalBytes.Value * 100;
                        progress?.Report(percentage);
                    }
                }
            }

            // 2. Jalankan installer (butuh Administrator, sehingga muncul UAC) lalu tutup aplikasi ini
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                    UseShellExecute = true,
                    Verb = "runas"
                });
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                AppLogger.Warn(SourceContext, "Pemasangan dibatalkan: izin Administrator tidak diberikan.");
                throw new InvalidOperationException("Pemasangan dibatalkan: izin Administrator tidak diberikan.");
            }

            AppLogger.FlushAndClose();
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            AppLogger.Error(SourceContext, $"Gagal mengunduh atau menjalankan installer '{update.FileName}'.", ex);

            // Bersihkan installer yang gagal/korup
            if (File.Exists(installerPath))
            {
                try { File.Delete(installerPath); } catch { }
            }
            throw;
        }
    }

    private static Version ParseCalVer(string tag)
    {
        // Ubah "v26.11.2.PC" -> "26.11.2" agar bisa dibandingkan dengan class Version C#
        string clean = tag.TrimStart('v', 'V');
        if (clean.EndsWith(".PC", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean[..^3];
        }

        return Version.TryParse(clean, out var parsed) ? parsed : new Version(0, 0, 0);
    }

    // Model JSON GitHub API
    internal sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string TagName { get; set; } = string.Empty;

        [JsonPropertyName("body")]
        public string? Body { get; set; }

        [JsonPropertyName("draft")]
        public bool Draft { get; set; }

        [JsonPropertyName("prerelease")]
        public bool Prerelease { get; set; }

        [JsonPropertyName("assets")]
        public GitHubAsset[] Assets { get; set; } = [];
    }

    internal sealed class GitHubAsset
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("browser_download_url")]
        public string BrowserDownloadUrl { get; set; } = string.Empty;
    }
}
