using System;
using AumoDesktop.Features.Auth.Services;
using AumoDesktop.Features.Auth.Views;
using AumoDesktop.Features.Periods.Views;
using AumoDesktop.Features.Shared.Http;
using AumoDesktop.Services;
using AumoDesktop.Services.Api;
using AumoDesktop.Shell.Updates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace AumoDesktop;
// Bagian lain dari kelas ini ada di folder Shell/Window:
//   MainWindow.Auth.cs        -> login, masuk aplikasi, keluar
//   MainWindow.Navigation.cs  -> perpindahan halaman & tab ribbon
//   MainWindow.Commands.cs    -> aksi tombol ribbon
public sealed partial class MainWindow : Window
{
    private const string LogContext = "MainWindow";

    private bool _hasCheckedUpdate;
    private bool _isHandlingSessionExpired;
    private readonly UpdateCoordinator _updates;
    private readonly ApiService _api = App.Current.Services.GetRequiredService<ApiService>();
    private readonly ITokenStore _tokenStore = App.Current.Services.GetRequiredService<ITokenStore>();

    // Halaman Periods dibuat lewat DI (konstruktor membutuhkan ViewModel), lalu disimpan agar tidak dimuat ulang.
    private PeriodsPage? _periodsPage;
    private LoginPage? _loginPage;

    private readonly IAuthService _auth = App.Current.Services.GetRequiredService<IAuthService>();

    public MainWindow()
    {
        InitializeComponent();
        RibbonHost.Visibility = Visibility.Collapsed;
        _updates = new UpdateCoordinator(SetStatus);
        GitHubUpdateService.CleanupOldExecutable();

        _tokenStore.SessionExpired += TokenStore_SessionExpired;
        Closed += MainWindow_Closed;

        // Event Loaded pada Content menjamin XamlRoot sudah siap
        if (Content is FrameworkElement rootElement)
        {
            rootElement.Loaded += RootElement_Loaded;
        }
    }

    private void OnMenuRequested(object? sender, EventArgs e)
    {
        MainNavigation.IsPaneOpen = !MainNavigation.IsPaneOpen;
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        AppLogger.Info("MainWindow ditutup, melakukan flush log.", LogContext);
        _tokenStore.SessionExpired -= TokenStore_SessionExpired;
        AppLogger.FlushAndClose();
    }

    private void TokenStore_SessionExpired(object? sender, EventArgs e)
    {
        // Pemanggilan HTTP sering berjalan di background thread; pastikan manipulasi UI masuk ke UI thread
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isHandlingSessionExpired)
            {
                return;
            }

            _isHandlingSessionExpired = true;
            try
            {
                const string message = "Sesi berakhir, silakan masuk kembali.";
                AppLogger.Warn("TokenStore SessionExpired terpicu; membersihkan sesi dan mengarahkan ke Login.", LogContext);
                _auth.ClearSession();
                SessionStorageService.ClearSession();
                ShowLogin(message);
                SetStatus($"● {message}");
            }
            finally
            {
                _isHandlingSessionExpired = false;
            }
        });
    }

    private async void RootElement_Loaded(object sender, RoutedEventArgs e)
    {
        if (_hasCheckedUpdate)
        {
            return;
        }

        _hasCheckedUpdate = true;

        AppLogger.Info("Memulai pemulihan sesi saat startup.", LogContext);
        SetStatus("● Memulihkan sesi...");

        var (isRestored, errorMessage) = await _auth.RestoreSessionAsync();

        if (isRestored)
        {
            AppLogger.Info("Pemulihan sesi berhasil, masuk ke aplikasi.", LogContext);
            EnterApp();
        }
        else
        {
            AppLogger.Warn($"Pemulihan sesi gagal (isRestored=false). Error={errorMessage ?? "<none>"}", LogContext);
            ShowLogin(errorMessage);
        }

        await _updates.CheckAndPromptAsync(Content?.XamlRoot, isManualCheck: false);
    }

    private void SetStatus(string text)
    {
        if (AppStatusBar is not null)
        {
            AppStatusBar.SetStatus(text);
        }
    }
}