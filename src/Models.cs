using System;
using System.Collections.Generic;

namespace SteamAccountSwitcher
{
    public class SteamAccount
    {
        public ulong SteamId64 { get; set; }
        public uint AccountId { get; set; }
        public string AccountName { get; set; }
        public string PersonaName { get; set; }
        public bool RememberPassword { get; set; }
        public bool IsAutoLogin { get; set; }
        public bool IsActive { get; set; }
        public long Timestamp { get; set; }

        public string DisplayLabel
        {
            get
            {
                string label;
                if (!string.IsNullOrEmpty(PersonaName) &&
                    !string.Equals(PersonaName, AccountName, StringComparison.OrdinalIgnoreCase))
                {
                    label = string.Format("{0} (@{1})", PersonaName, AccountName);
                }
                else
                {
                    label = AccountName ?? "";
                }
                if (IsActive)
                {
                    label += Loc.T("  • attivo", "  • active");
                }
                return label;
            }
        }

        public string ShortLabel
        {
            get
            {
                if (!string.IsNullOrEmpty(PersonaName) &&
                    !string.Equals(PersonaName, AccountName, StringComparison.OrdinalIgnoreCase))
                {
                    return string.Format("{0} (@{1})", PersonaName, AccountName);
                }
                return AccountName ?? "";
            }
        }
    }

    public class SteamGame
    {
        public string AppId { get; set; }
        public string Name { get; set; }
        public string InstallDir { get; set; }
        public string LibraryPath { get; set; }
        public long SizeOnDisk { get; set; }
        public string HeaderImagePath { get; set; }
        public string SquareImagePath { get; set; }
        public string IconPath { get; set; }
        public bool IsRedistributable { get; set; }

        public string SizeText
        {
            get
            {
                if (SizeOnDisk <= 0) return "";
                double gb = SizeOnDisk / (1024.0 * 1024.0 * 1024.0);
                if (gb >= 1.0) return string.Format("{0:0.0} GB", gb);
                double mb = SizeOnDisk / (1024.0 * 1024.0);
                return string.Format("{0:0} MB", mb);
            }
        }
    }

    public class AppConfig
    {
        public Dictionary<string, string> GameAccounts { get; set; }
        public bool ReplaceSteamUrl { get; set; }
        public bool StartSteamSilent { get; set; }
        public string Language { get; set; }
        public int ShutdownTimeoutSeconds { get; set; }

        public AppConfig()
        {
            GameAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ReplaceSteamUrl = false;
            StartSteamSilent = true;
            Language = "";
            ShutdownTimeoutSeconds = 15;
        }
    }

    public class SwitchResult
    {
        public bool Success { get; set; }
        public bool SwitchedAccount { get; set; }
        public bool Busy { get; set; }
        public string Message { get; set; }
        public string Error { get; set; }
    }
}
