using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace SteamAccountSwitcher
{
    public static class ShortcutHelper
    {
        private const int SHCNE_CREATE = 0x00000002;
        private const int SHCNE_DELETE = 0x00000004;
        private const int SHCNE_UPDATEITEM = 0x00002000;
        private const int SHCNE_UPDATEDIR = 0x00001000;
        private const uint SHCNF_PATHW = 0x0005;
        private const uint SHCNF_FLUSH = 0x1000;

        private static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, string dwItem1, string dwItem2);

        private static void NotifyShellDelete(string path)
        {
            try
            {
                SHChangeNotify(SHCNE_DELETE, SHCNF_PATHW | SHCNF_FLUSH, path, null);
                SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSH, DesktopPath, null);
            }
            catch { }
        }

        private static void NotifyShellCreateOrUpdate(string path, bool existedBefore)
        {
            try
            {
                int evt = existedBefore ? SHCNE_UPDATEITEM : SHCNE_CREATE;
                SHChangeNotify(evt, SHCNF_PATHW | SHCNF_FLUSH, path, null);
                SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSH, DesktopPath, null);
            }
            catch { }
        }

        public static string DesktopPath
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.Desktop); }
        }

        public static string AppExePath
        {
            get { return Assembly.GetExecutingAssembly().Location; }
        }

        public static string BackupUrlDir
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup_url"); }
        }

        public static string SanitizeFileName(string name, string fallbackAppId = null)
        {
            string clean = name ?? "";
            char[] invalid = Path.GetInvalidFileNameChars();
            foreach (char ch in invalid)
            {
                clean = clean.Replace(ch, ' ');
            }
            while (clean.Contains("  "))
                clean = clean.Replace("  ", " ");
            clean = clean.Trim(' ', '.');

            if (string.IsNullOrEmpty(clean) || ReservedDeviceNames.Contains(clean))
            {
                return !string.IsNullOrEmpty(fallbackAppId) ? ("App_" + fallbackAppId) : "SteamGame";
            }
            return clean;
        }

        public static string GetShortcutPathForGame(SteamGame game)
        {
            string baseName = SanitizeFileName(game.Name, game.AppId);
            string candidate = Path.Combine(DesktopPath, baseName + ".lnk");

            // Avoid silently overwriting a shortcut that belongs to a different AppID
            string existingAppId = TryGetLaunchAppIdFromShortcut(candidate);
            if (!string.IsNullOrEmpty(existingAppId) &&
                !string.Equals(existingAppId, game.AppId, StringComparison.OrdinalIgnoreCase))
            {
                candidate = Path.Combine(DesktopPath, baseName + " (" + game.AppId + ").lnk");
            }
            return candidate;
        }

        public static Dictionary<string, string> GetAllExistingShortcutsByAppId()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(DesktopPath)) return map;

            string[] lnks;
            try
            {
                lnks = Directory.GetFiles(DesktopPath, "*.lnk");
            }
            catch
            {
                return map;
            }

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return map;

            object shell = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                string exePath = AppExePath;

                foreach (string lnk in lnks)
                {
                    object shortcut = null;
                    try
                    {
                        shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                        Type scType = shortcut.GetType();
                        string target = scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null) as string;
                        string args = scType.InvokeMember("Arguments", BindingFlags.GetProperty, null, shortcut, null) as string;

                        if (string.Equals(target, exePath, StringComparison.OrdinalIgnoreCase))
                        {
                            string appId = ExtractLaunchAppId(args);
                            if (!string.IsNullOrEmpty(appId) && !map.ContainsKey(appId))
                                map[appId] = lnk;
                        }
                    }
                    catch
                    {
                        // Skip unreadable/corrupt .lnk
                    }
                    finally
                    {
                        if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Errore scansione collegamenti Desktop", ex);
            }
            finally
            {
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }

            return map;
        }

        public static string FindExistingShortcutForAppId(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return null;
            string path;
            GetAllExistingShortcutsByAppId().TryGetValue(appId, out path);
            return path;
        }

        private static string TryGetLaunchAppIdFromShortcut(string lnkPath)
        {
            if (!File.Exists(lnkPath)) return null;
            string target, args;
            if (!ReadShortcut(lnkPath, out target, out args)) return null;
            if (!string.Equals(target, AppExePath, StringComparison.OrdinalIgnoreCase)) return null;
            return ExtractLaunchAppId(args);
        }

        private static string ExtractLaunchAppId(string args)
        {
            if (string.IsNullOrEmpty(args)) return null;
            string[] parts = args.Trim().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < parts.Length; i++)
            {
                if (string.Equals(parts[i], "--launch", StringComparison.OrdinalIgnoreCase))
                {
                    string candidate = parts[i + 1].Trim().Trim('"');
                    if (SteamService.IsValidAppId(candidate))
                        return candidate;
                }
            }
            return null;
        }

        public static string FindExistingSteamUrlForAppId(string appId)
        {
            if (string.IsNullOrEmpty(appId) || !Directory.Exists(DesktopPath)) return null;

            string[] urls;
            try
            {
                urls = Directory.GetFiles(DesktopPath, "*.url");
            }
            catch
            {
                return null;
            }

            string needle = "steam://rungameid/" + appId;
            foreach (string url in urls)
            {
                try
                {
                    string[] lines = File.ReadAllLines(url);
                    foreach (string line in lines)
                    {
                        if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(line.Substring(4).Trim(), needle, StringComparison.OrdinalIgnoreCase))
                        {
                            return url;
                        }
                    }
                }
                catch
                {
                    // Skip unreadable .url
                }
            }
            return null;
        }

        public static bool BackupAndRemoveSteamUrl(string urlFilePath)
        {
            try
            {
                if (string.IsNullOrEmpty(urlFilePath) || !File.Exists(urlFilePath))
                    return false;

                if (!Directory.Exists(BackupUrlDir))
                    Directory.CreateDirectory(BackupUrlDir);

                string fileName = Path.GetFileName(urlFilePath);
                string dest = Path.Combine(BackupUrlDir, fileName);
                if (File.Exists(dest))
                {
                    string stem = Path.GetFileNameWithoutExtension(fileName);
                    string ext = Path.GetExtension(fileName);
                    dest = Path.Combine(BackupUrlDir, stem + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ext);
                }

                File.Move(urlFilePath, dest);
                NotifyShellDelete(urlFilePath);
                Logger.Info("Spostato .url originale in backup_url: " + urlFilePath + " -> " + Path.GetFileName(dest));
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error("Impossibile spostare .url in backup", ex);
                return false;
            }
        }

        public static string CreateGameShortcut(SteamGame game, SteamAccount account, string iconPath, bool removeSteamUrl)
        {
            if (removeSteamUrl)
            {
                string urlPath = FindExistingSteamUrlForAppId(game.AppId);
                if (!string.IsNullOrEmpty(urlPath))
                {
                    BackupAndRemoveSteamUrl(urlPath);
                }
            }

            string lnkPath = FindExistingShortcutForAppId(game.AppId);
            if (string.IsNullOrEmpty(lnkPath))
            {
                lnkPath = GetShortcutPathForGame(game);
            }
            bool existed = File.Exists(lnkPath);

            string workDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            string args = "--launch " + game.AppId;
            string desc = account != null
                ? Loc.F("Avvia {0} con account Steam {1}", "Launch {0} with Steam account {1}", game.Name, account.ShortLabel)
                : Loc.F("Avvia {0} tramite Steam Account Switcher", "Launch {0} via Steam Account Switcher", game.Name);

            WriteShortcut(lnkPath, AppExePath, args, workDir, desc, iconPath);
            NotifyShellCreateOrUpdate(lnkPath, existed);
            Logger.Info(string.Format("Collegamento creato: {0} -> {1} ({2})", lnkPath, args, account != null ? account.AccountName : "default"));
            return lnkPath;
        }

        public static bool RemoveGameShortcut(string appId)
        {
            bool removedAny = false;
            while (true)
            {
                string existing = FindExistingShortcutForAppId(appId);
                if (string.IsNullOrEmpty(existing) || !File.Exists(existing))
                    break;
                File.Delete(existing);
                NotifyShellDelete(existing);
                Logger.Info("Collegamento rimosso: " + existing);
                removedAny = true;
            }
            return removedAny;
        }

        public static string CreateAppShortcutOnDesktop(string iconPath)
        {
            string lnkPath = Path.Combine(DesktopPath, "Steam Account Switcher.lnk");
            bool existed = File.Exists(lnkPath);
            string workDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            WriteShortcut(lnkPath, AppExePath, "", workDir, Loc.T("Gestisci account Steam e collegamenti giochi", "Manage Steam accounts and game shortcuts"), iconPath);
            NotifyShellCreateOrUpdate(lnkPath, existed);
            return lnkPath;
        }

        private static void WriteShortcut(string lnkPath, string targetPath, string arguments, string workingDir, string description, string iconPath)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
                throw new InvalidOperationException("WScript.Shell non disponibile su questo sistema.");

            object shell = Activator.CreateInstance(shellType);
            object shortcut = null;
            try
            {
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments ?? "" });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir ?? "" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description ?? "" });
                if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
                {
                    if (iconPath.IndexOf(',') >= 0)
                        Logger.Info("Avviso: percorso icona contiene virgola: " + iconPath);
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconPath + ",0" });
                }
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }
        }

        private static bool ReadShortcut(string lnkPath, out string targetPath, out string arguments)
        {
            targetPath = null;
            arguments = null;
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return false;

            object shell = Activator.CreateInstance(shellType);
            object shortcut = null;
            try
            {
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                targetPath = scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null) as string;
                arguments = scType.InvokeMember("Arguments", BindingFlags.GetProperty, null, shortcut, null) as string;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }
        }
    }
}
