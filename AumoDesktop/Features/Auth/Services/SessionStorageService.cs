using System;
using AumoDesktop.Services;
using Windows.Security.Credentials;

namespace AumoDesktop.Features.Auth.Services;

public static class SessionStorageService
{
    private const string VaultResourceName = "AumoDesktopAuthToken";
    private const string RememberMeKey = "IsRememberMe";
    private const string SavedEmailKey = "SavedUserEmail";

    public static void SaveSession(string email, string authToken, bool rememberMe)
    {
        AppLocalSettings.SetBool(RememberMeKey, rememberMe);

        // Hapus kredensial lama jika ada
        ClearVault();

        if (rememberMe && !string.IsNullOrWhiteSpace(authToken))
        {
            string safeUserName = string.IsNullOrWhiteSpace(email) ? "user" : email;
            AppLocalSettings.SetString(SavedEmailKey, safeUserName);

            try
            {
                var vault = new PasswordVault();
                vault.Add(new PasswordCredential(VaultResourceName, safeUserName, authToken));
                AppLogger.Info(
                    "SessionStorage",
                    $"SaveSession: rememberMe=true, user={safeUserName}, tokenLen={authToken.Length}, vaultSaved=true");
            }
            catch (Exception ex)
            {
                AppLogger.Error(
                    "SessionStorage",
                    $"SaveSession: gagal menyimpan ke PasswordVault untuk user={safeUserName}",
                    ex);
            }
        }
        else
        {
            AppLocalSettings.Remove(SavedEmailKey);
            AppLogger.Info(
                "SessionStorage",
                $"SaveSession: rememberMe={rememberMe}, hasToken={!string.IsNullOrWhiteSpace(authToken)}");
        }
    }

    public static (string? Email, string? Token) GetSavedSession()
    {
        bool isRemembered = AppLocalSettings.GetBool(RememberMeKey, false);
        string? savedEmail = AppLocalSettings.GetString(SavedEmailKey);

        if (!isRemembered)
        {
            AppLogger.Info(
                "SessionStorage",
                $"GetSavedSession: isRemembered=false (savedEmail={savedEmail ?? "null"}) -> kembalikan null");
            return (null, null);
        }

        try
        {
            var vault = new PasswordVault();
            var credentials = vault.FindAllByResource(VaultResourceName);
            var credential = credentials.Count > 0 ? credentials[0] : null;

            if (credential is not null)
            {
                credential.RetrievePassword();
                bool hasToken = !string.IsNullOrWhiteSpace(credential.Password);
                AppLogger.Info(
                    "SessionStorage",
                    $"GetSavedSession: isRemembered=true, vaultCount={credentials.Count}, user={credential.UserName}, hasToken={hasToken}, tokenLen={credential.Password?.Length ?? 0}");
                return (credential.UserName, credential.Password);
            }

            AppLogger.Warn(
                "SessionStorage",
                $"GetSavedSession: isRemembered=true, savedEmail={savedEmail ?? "null"}, tetapi credential di PasswordVault kosong (count={credentials.Count})");
        }
        catch (Exception ex)
        {
            AppLogger.Error(
                "SessionStorage",
                $"GetSavedSession: exception saat membaca PasswordVault (savedEmail={savedEmail ?? "null"})",
                ex);
        }

        return (null, null);
    }

    public static void ClearSession()
    {
        AppLocalSettings.SetBool(RememberMeKey, false);
        AppLocalSettings.Remove(SavedEmailKey);
        ClearVault();
        AppLogger.Info("SessionStorage", "ClearSession: sesi lokal dibersihkan.");
    }

    private static void ClearVault()
    {
        try
        {
            var vault = new PasswordVault();
            var credentials = vault.FindAllByResource(VaultResourceName);
            int removedCount = 0;

            foreach (var cred in credentials)
            {
                vault.Remove(cred);
                removedCount++;
            }

            if (removedCount > 0)
            {
                AppLogger.Info("SessionStorage", $"ClearVault: menghapus {removedCount} kredensial lama.");
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("SessionStorage", $"ClearVault: gagal/kosong saat membersihkan vault ({ex.Message})");
        }
    }
}