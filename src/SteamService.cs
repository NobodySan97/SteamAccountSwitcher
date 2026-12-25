using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace SteamAccountSwitcher
{
    public class SteamService
    {
        private const ulong SteamId64Base = 76561197960265728UL;

        private static readonly HashSet<string> KnownRedistributables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "228980",  // Steamworks Common Redistributables
            "1070560", // Steam Linux Runtime
            "1391110", // Steam Linux Runtime - Soldier
            "1628350", // Steam Linux Runtime - Sniper
            "1493710", // Proton Experimental
            "2348590", // Proton 8.0
            "2805730"  // Proton 9.0
        };

        public string SteamPath { get; private set; }
        public string SteamExe { get; private set; }

        public bool IsSteamFound
        {
            get { return !string.IsNullOrEmpty(SteamPath) && !string.IsNullOrEmpty(SteamExe) && File.Exists(SteamExe); }
        }

        public SteamService()
        {
            DetectSteam();
        }

        public static string NormalizeDirPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            string p = path.Replace('/', '\\');
            string root = Path.GetPathRoot(p);
            if (!string.IsNullOrEmpty(root) && string.Equals(p.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                return root; // Keep "D:\" instead of "D:"
            }
            return p.TrimEnd('\\');
        }

        public static bool IsValidAppId(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return false;
            for (int i = 0; i < appId.Length; i++)
            {
                if (appId[i] < '0' || appId[i] > '9') return false;
            }
            uint parsed;
            return uint.TryParse(appId, out parsed) && parsed > 0;
        }

        public void DetectSteam()
        {
            SteamPath = null;
            SteamExe = null;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam", false))
                {
                    if (key != null)
                    {
                        string sp = key.GetValue("SteamPath") as string;
                        string se = key.GetValue("SteamExe") as string;
                        if (!string.IsNullOrEmpty(sp))
                        {
                            string norm = NormalizeDirPath(sp);
                            if (Directory.Exists(norm))
                                SteamPath = norm;
                        }
                        if (!string.IsNullOrEmpty(se))
                        {
                            string normExe = se.Replace('/', '\\');
                            if (File.Exists(normExe))
                                SteamExe = normExe;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Errore lettura registro Steam", ex);
            }

            if (!string.IsNullOrEmpty(SteamPath) && string.IsNullOrEmpty(SteamExe))
            {
                string candidateExe = Path.Combine(SteamPath, "steam.exe");
                if (File.Exists(candidateExe))
                    SteamExe = candidateExe;
            }

            if (string.IsNullOrEmpty(SteamPath) || string.IsNullOrEmpty(SteamExe) || !File.Exists(SteamExe))
            {
                string[] candidates = new string[]
                {
                    @"C:\Program Files (x86)\Steam",
                    @"C:\Program Files\Steam"
                };
                foreach (string c in candidates)
                {
                    string exe = Path.Combine(c, "steam.exe");
                    if (File.Exists(exe))
                    {
                        SteamPath = c;
                        SteamExe = exe;
                        break;
                    }
                }
            }
        }

        private List<int> GetCurrentSessionSteamPids()
        {
            List<int> pids = new List<int>();
            int currentSession;
            using (Process me = Process.GetCurrentProcess())
            {
                currentSession = me.SessionId;
            }

            Process[] procs = Process.GetProcessesByName("steam");
            foreach (Process p in procs)
            {
                try
                {
                    if (p.SessionId == currentSession)
                        pids.Add(p.Id);
                }
                catch { }
                finally
                {
                    p.Dispose();
                }
            }
            return pids;
        }

        public bool IsSteamRunning()
        {
            return GetCurrentSessionSteamPids().Count > 0;
        }

        public uint GetActiveUserAccountId()
        {
            List<int> steamPids = GetCurrentSessionSteamPids();
            if (steamPids.Count == 0)
                return 0;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess", false))
                {
                    if (key != null)
                    {
                        object pidObj = key.GetValue("pid");
                        int activePid = 0;
                        if (pidObj is int) activePid = (int)pidObj;
                        else if (pidObj != null) int.TryParse(pidObj.ToString(), out activePid);

                        // Verify ActiveProcess\pid belongs to a currently running Steam process
                        if (activePid <= 0 || !steamPids.Contains(activePid))
                            return 0;

                        object val = key.GetValue("ActiveUser");
                        if (val != null)
                        {
                            if (val is int) return unchecked((uint)(int)val);
                            uint parsed;
                            if (uint.TryParse(val.ToString(), out parsed)) return parsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Errore lettura ActiveUser", ex);
            }
            return 0;
        }

        public string GetAutoLoginUser()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam", false))
                {
                    if (key != null)
                        return key.GetValue("AutoLoginUser") as string;
                }
            }
            catch
            {
                // Ignore
            }
            return null;
        }

        public string GetRunningGameAppId()
        {
            if (!IsSteamRunning())
                return null;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("RunningAppID");
                        if (val != null)
                        {
                            uint id = 0;
                            if (val is int) id = unchecked((uint)(int)val);
                            else uint.TryParse(val.ToString(), out id);
                            if (id > 0) return id.ToString();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Errore lettura RunningAppID", ex);
            }
            return null;
        }

        public string GetRunningGameDisplayName()
        {
            string runningId = GetRunningGameAppId();
            if (string.IsNullOrEmpty(runningId)) return null;

            SteamGame g = FindGameByAppId(runningId);
            if (g != null && !string.IsNullOrEmpty(g.Name))
                return g.Name + " (AppID " + runningId + ")";
            return "AppID " + runningId;
        }

        public string LoginUsersPath
        {
            get { return string.IsNullOrEmpty(SteamPath) ? null : Path.Combine(SteamPath, "config", "loginusers.vdf"); }
        }

        public List<SteamAccount> GetAccounts()
        {
            List<SteamAccount> list = new List<SteamAccount>();
            string path = LoginUsersPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return list;

            uint activeAccountId = GetActiveUserAccountId();
            string autoLoginUser = GetAutoLoginUser();
            bool steamRunning = IsSteamRunning();

            try
            {
                VdfNode root = VdfParser.ParseFile(path);
                VdfNode users = root.Find("users");
                if (users != null && users.Children != null)
                {
                    foreach (VdfNode userNode in users.Children)
                    {
                        if (!userNode.IsSection) continue;
                        ulong steamId64;
                        if (!ulong.TryParse(userNode.Key, out steamId64)) continue;

                        uint accountId = 0;
                        if (steamId64 >= SteamId64Base)
                        {
                            ulong diff = steamId64 - SteamId64Base;
                            if (diff <= uint.MaxValue)
                                accountId = (uint)diff;
                        }

                        string accName = userNode.GetString("AccountName", "");
                        string persona = userNode.GetString("PersonaName", accName);
                        bool remember = userNode.GetString("RememberPassword", "0") == "1";
                        bool autoLogin = userNode.GetString("AutoLogin", userNode.GetString("AllowAutoLogin", "0")) == "1";
                        long ts;
                        long.TryParse(userNode.GetString("timestamp", userNode.GetString("Timestamp", "0")), out ts);

                        bool isActive = false;
                        if (steamRunning && activeAccountId != 0)
                        {
                            isActive = (accountId == activeAccountId);
                        }
                        else if (!string.IsNullOrEmpty(autoLoginUser))
                        {
                            isActive = string.Equals(accName, autoLoginUser, StringComparison.OrdinalIgnoreCase);
                        }

                        list.Add(new SteamAccount
                        {
                            SteamId64 = steamId64,
                            AccountId = accountId,
                            AccountName = accName,
                            PersonaName = persona,
                            RememberPassword = remember,
                            IsAutoLogin = autoLogin,
                            IsActive = isActive,
                            Timestamp = ts
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Errore parsing loginusers.vdf", ex);
            }

            // Active first, then most recent timestamp
            list.Sort(delegate (SteamAccount a, SteamAccount b)
            {
                if (a.IsActive != b.IsActive) return a.IsActive ? -1 : 1;
                int tsCmp = b.Timestamp.CompareTo(a.Timestamp);
                if (tsCmp != 0) return tsCmp;
                return string.Compare(a.ShortLabel, b.ShortLabel, StringComparison.OrdinalIgnoreCase);
            });

            return list;
        }

        public SteamAccount FindAccountByName(string accountName)
        {
            if (string.IsNullOrEmpty(accountName)) return null;
            foreach (SteamAccount acc in GetAccounts())
            {
                if (string.Equals(acc.AccountName, accountName, StringComparison.OrdinalIgnoreCase))
                    return acc;
            }
            return null;
        }

        public List<SteamGame> GetInstalledGames()
        {
            Dictionary<string, SteamGame> map = new Dictionary<string, SteamGame>(StringComparer.OrdinalIgnoreCase);
            if (!IsSteamFound) return new List<SteamGame>();

            List<string> libraries = GetLibraryFolders();
            foreach (string lib in libraries)
            {
                string steamapps = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(steamapps)) continue;

                string[] manifests;
                try
                {
                    manifests = Directory.GetFiles(steamapps, "appmanifest_*.acf");
                }
                catch
                {
                    continue;
                }

                foreach (string acf in manifests)
                {
                    SteamGame game = ParseGameManifest(acf, lib, true);
                    if (game != null && !map.ContainsKey(game.AppId))
                    {
                        map[game.AppId] = game;
                    }
                }
            }

            List<SteamGame> result = new List<SteamGame>(map.Values);
            result.Sort(delegate (SteamGame a, SteamGame b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        public SteamGame FindGameByAppId(string appId)
        {
            if (!IsSteamFound || !IsValidAppId(appId)) return null;

            foreach (string lib in GetLibraryFolders())
            {
                string acf = Path.Combine(lib, "steamapps", "appmanifest_" + appId + ".acf");
                if (File.Exists(acf))
                {
                    SteamGame game = ParseGameManifest(acf, lib, true);
                    if (game != null) return game;
                }
            }
            return null;
        }

        private SteamGame ParseGameManifest(string acfPath, string lib, bool resolveIcon)
        {
            try
            {
                VdfNode root = VdfParser.ParseFile(acfPath);
                VdfNode appState = root.Find("AppState");
                if (appState == null || !appState.IsSection) return null;

                string appId = appState.GetString("appid", "");
                string name = appState.GetString("name", "");
                if (!IsValidAppId(appId) || string.IsNullOrEmpty(name)) return null;

                long size;
                long.TryParse(appState.GetString("SizeOnDisk", "0"), out size);
                string installDir = appState.GetString("installdir", "");

                SteamGame game = new SteamGame
                {
                    AppId = appId,
                    Name = name,
                    InstallDir = installDir,
                    LibraryPath = lib,
                    SizeOnDisk = size,
                    IsRedistributable = IsRedistributableGame(appId, name)
                };

                PopulateGameImages(game);
                if (resolveIcon)
                    game.IconPath = IconHelper.ResolveGameIcon(SteamPath, game);
                return game;
            }
            catch (Exception ex)
            {
                Logger.Error("Errore lettura manifest: " + acfPath, ex);
                return null;
            }
        }

        private bool IsRedistributableGame(string appId, string name)
        {
            if (KnownRedistributables.Contains(appId)) return true;
            if (!string.IsNullOrEmpty(name))
            {
                string low = name.ToLowerInvariant();
                if (low.Contains("redistributable") || low.Contains("steam linux runtime") || low.StartsWith("proton "))
                    return true;
            }
            return false;
        }

        private List<string> GetLibraryFolders()
        {
            List<string> libs = new List<string>();
            if (!string.IsNullOrEmpty(SteamPath))
                libs.Add(SteamPath);

            string libVdf = Path.Combine(SteamPath, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(libVdf)) return libs;

            try
            {
                VdfNode root = VdfParser.ParseFile(libVdf);
                VdfNode section = root.Find("libraryfolders");
                if (section != null && section.Children != null)
                {
                    foreach (VdfNode child in section.Children)
                    {
                        string path = null;
                        if (child.IsSection)
                            path = child.GetString("path", null);
                        else
                        {
                            int dummy;
                            if (int.TryParse(child.Key, out dummy) && !string.IsNullOrEmpty(child.Value))
                                path = child.Value;
                        }

                        if (!string.IsNullOrEmpty(path))
                        {
                            string clean = NormalizeDirPath(path);
                            bool exists = false;
                            foreach (string existing in libs)
                            {
                                if (string.Equals(existing, clean, StringComparison.OrdinalIgnoreCase))
                                {
                                    exists = true;
                                    break;
                                }
                            }
                            if (!exists && Directory.Exists(clean))
                                libs.Add(clean);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Errore lettura libraryfolders.vdf", ex);
            }

            return libs;
        }

        private void PopulateGameImages(SteamGame game)
        {
            string cacheDir = Path.Combine(SteamPath, "appcache", "librarycache", game.AppId);
            if (!Directory.Exists(cacheDir)) return;

            try
            {
                foreach (string f in Directory.GetFiles(cacheDir, "*.jpg"))
                {
                    string name = Path.GetFileName(f).ToLowerInvariant();
                    if (name == "library_header.jpg" || name == "header.jpg")
                    {
                        game.HeaderImagePath = f;
                    }
                    else if (!name.Contains("library_hero") && !name.Contains("library_capsule") && string.IsNullOrEmpty(game.SquareImagePath))
                    {
                        game.SquareImagePath = f;
                    }
                }

                if (string.IsNullOrEmpty(game.HeaderImagePath))
                {
                    string[] headers = Directory.GetFiles(cacheDir, "library_header.jpg", SearchOption.AllDirectories);
                    if (headers.Length > 0)
                        game.HeaderImagePath = headers[0];
                }
                if (string.IsNullOrEmpty(game.HeaderImagePath))
                {
                    string[] headers = Directory.GetFiles(cacheDir, "header.jpg", SearchOption.AllDirectories);
                    if (headers.Length > 0)
                        game.HeaderImagePath = headers[0];
                }
            }
            catch
            {
                // Non-fatal
            }
        }

        public bool NeedsAccountSwitch(SteamAccount targetAccount)
        {
            if (targetAccount == null) return false;
            bool running = IsSteamRunning();
            if (running)
            {
                uint activeId = GetActiveUserAccountId();
                return activeId != targetAccount.AccountId;
            }
            else
            {
                string autoLogin = GetAutoLoginUser();
                return !string.Equals(autoLogin, targetAccount.AccountName, StringComparison.OrdinalIgnoreCase) || !targetAccount.IsAutoLogin;
            }
        }

        public SwitchResult SwitchAccountAndLaunchGame(
            SteamAccount targetAccount,
            string appId,
            int shutdownTimeoutSeconds,
            Action<string> onStatus,
            bool startSilent = true)
        {
            if (!IsSteamFound)
            {
                return new SwitchResult { Success = false, Error = Loc.T("Installazione di Steam non trovata.", "Steam installation not found.") };
            }

            if (!string.IsNullOrEmpty(appId) && !IsValidAppId(appId))
            {
                return new SwitchResult { Success = false, Error = Loc.T("AppID non valido: ", "Invalid AppID: ") + appId };
            }

            const string mutexName = @"Local\SteamAccountSwitcher_SwitchMutex";
            bool acquired = false;
            Mutex mutex = null;

            try
            {
                try
                {
                    mutex = new Mutex(false, mutexName);
                    acquired = mutex.WaitOne(0, false);
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }
                catch (UnauthorizedAccessException ex)
                {
                    Logger.Error("Accesso negato al mutex di cambio account (istanza elevata?)", ex);
                    return new SwitchResult { Success = false, Error = Loc.T("Un'altra istanza elevata (Amministratore) è già in esecuzione.", "Another elevated (Administrator) instance is already running.") };
                }

                if (!acquired)
                {
                    Logger.Info("Cambio account già in corso, richiesta ignorata per app " + (appId ?? "none"));
                    return new SwitchResult
                    {
                        Success = false,
                        SwitchedAccount = false,
                        Busy = true,
                        Message = Loc.T("Cambio account già in corso...", "Account switch already in progress...")
                    };
                }

                // Case 1: No specific account assigned -> just launch game
                if (targetAccount == null)
                {
                    Logger.Info("Avvio gioco senza cambio account: " + appId);
                    LaunchGameProtocol(appId);
                    return new SwitchResult { Success = true, SwitchedAccount = false, Message = Loc.T("Gioco avviato.", "Game launched.") };
                }

                bool steamRunning = IsSteamRunning();
                uint activeId = steamRunning ? GetActiveUserAccountId() : 0;

                // Case 2: Already running and logged into the right account -> launch immediately
                if (steamRunning && activeId == targetAccount.AccountId && activeId != 0)
                {
                    Logger.Info(string.Format("Account già attivo ({0}), avvio immediato app {1}", targetAccount.AccountName, appId));
                    LaunchGameProtocol(appId);
                    return new SwitchResult { Success = true, SwitchedAccount = false, Message = Loc.F("Gioco avviato con {0}", "Game launched with {0}", targetAccount.ShortLabel) };
                }

                // Case 3: Steam closed and already configured for target -> just start Steam
                bool needsConfigChange = NeedsAccountSwitch(targetAccount);
                if (steamRunning)
                {
                    Report(onStatus, Loc.T("Chiusura di Steam in corso...", "Closing Steam..."));
                    Logger.Info(string.Format("Chiusura Steam per cambio account verso {0}...", targetAccount.AccountName));
                    string closeErr = CloseSteamGracefully(shutdownTimeoutSeconds, onStatus);
                    if (!string.IsNullOrEmpty(closeErr))
                    {
                        return new SwitchResult { Success = false, Error = closeErr };
                    }
                }

                if (needsConfigChange)
                {
                    Report(onStatus, Loc.F("Impostazione account {0}...", "Setting account {0}...", targetAccount.ShortLabel));
                    ApplyAccountSwitch(targetAccount);
                }

                // Do not hide Steam window if account does not have saved credentials
                bool effectiveSilent = startSilent && targetAccount.RememberPassword;
                if (startSilent && !targetAccount.RememberPassword)
                {
                    Logger.Info("RememberPassword=0 per " + targetAccount.AccountName + ": avvio visibile per consentire il login.");
                }

                string steamArgs = effectiveSilent ? "-silent" : "";
                if (!string.IsNullOrEmpty(appId))
                {
                    steamArgs = string.IsNullOrEmpty(steamArgs)
                        ? ("-applaunch " + appId)
                        : (steamArgs + " -applaunch " + appId);
                    Report(onStatus, effectiveSilent
                        ? Loc.T("Avvio di Steam nel tray e del gioco...", "Starting Steam in tray and launching game...")
                        : Loc.T("Avvio di Steam e del gioco...", "Starting Steam and launching game..."));
                }
                else
                {
                    Report(onStatus, effectiveSilent
                        ? Loc.T("Avvio di Steam nel tray...", "Starting Steam in tray...")
                        : Loc.T("Avvio di Steam...", "Starting Steam..."));
                }

                Logger.Info(string.Format("Avvio steam.exe {0} per {1}", steamArgs, targetAccount.AccountName));
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = SteamExe,
                    Arguments = steamArgs,
                    WorkingDirectory = SteamPath,
                    UseShellExecute = true
                };
                using (Process started = Process.Start(psi))
                {
                    // Brief hold so accidental double-clicks right after Process.Start don't immediately kill the new Steam
                    if (needsConfigChange || !steamRunning)
                        Thread.Sleep(2500);
                }

                return new SwitchResult
                {
                    Success = true,
                    SwitchedAccount = true,
                    Message = Loc.F("Passato a {0}", "Switched to {0}", targetAccount.ShortLabel)
                };
            }
            catch (Exception ex)
            {
                Logger.Error("Errore durante il cambio account / avvio", ex);
                return new SwitchResult { Success = false, Error = ex.Message };
            }
            finally
            {
                if (acquired && mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
                if (mutex != null)
                {
                    try { mutex.Dispose(); } catch { }
                }
            }
        }

        public int ForceKillCurrentSessionSteam()
        {
            List<int> pids = GetCurrentSessionSteamPids();
            if (pids.Count == 0) return 0;

            foreach (int pid in pids)
            {
                try
                {
                    using (Process p = Process.GetProcessById(pid))
                    {
                        p.Kill();
                        p.WaitForExit(4000);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error("Helper elevato: impossibile chiudere Steam PID " + pid, ex);
                }
            }
            return GetCurrentSessionSteamPids().Count == 0 ? 0 : 1;
        }

        private string CloseSteamGracefully(int timeoutSeconds, Action<string> onStatus)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = SteamExe,
                    Arguments = "-shutdown",
                    WorkingDirectory = SteamPath,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi)) { }
            }
            catch (Exception ex)
            {
                Logger.Error("Errore invio -shutdown a Steam", ex);
            }

            DateTime deadline = DateTime.UtcNow.AddSeconds(Math.Max(5, timeoutSeconds));
            while (DateTime.UtcNow < deadline)
            {
                if (GetCurrentSessionSteamPids().Count == 0)
                    break;
                Thread.Sleep(250);
            }

            bool accessDenied = false;
            List<int> remainingPids = GetCurrentSessionSteamPids();
            if (remainingPids.Count > 0)
            {
                Logger.Info("Steam ancora attivo dopo timeout, chiusura forzata...");
                foreach (int pid in remainingPids)
                {
                    try
                    {
                        using (Process p = Process.GetProcessById(pid))
                        {
                            p.Kill();
                            p.WaitForExit(3000);
                        }
                    }
                    catch (System.ComponentModel.Win32Exception ex)
                    {
                        accessDenied = true;
                        Logger.Error("Permessi insufficienti per chiudere Steam PID " + pid, ex);
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        accessDenied = true;
                        Logger.Error("Accesso negato chiudendo Steam PID " + pid, ex);
                    }
                    catch (Exception ex)
                    {
                        Logger.Error("Impossibile chiudere Steam PID " + pid, ex);
                    }
                }
            }

            if (GetCurrentSessionSteamPids().Count > 0 && accessDenied)
            {
                System.Windows.Forms.DialogResult ans = System.Windows.Forms.MessageBox.Show(
                    Loc.T(
                        "Steam sembra avviato come Amministratore.\n\nVuoi concedere temporaneamente i permessi di Amministratore per chiuderlo e completare il cambio account?\n(Dopo la chiusura, Steam verrà riavviato normalmente.)",
                        "Steam appears to be running as Administrator.\n\nDo you want to temporarily grant Administrator privileges to close it and complete the account switch?\n(Steam will be restarted normally afterwards.)"),
                    Loc.T("Permessi necessari", "Permissions required"),
                    System.Windows.Forms.MessageBoxButtons.YesNo,
                    System.Windows.Forms.MessageBoxIcon.Question,
                    System.Windows.Forms.MessageBoxDefaultButton.Button1,
                    System.Windows.Forms.MessageBoxOptions.ServiceNotification);

                if (ans != System.Windows.Forms.DialogResult.Yes)
                {
                    return Loc.T("Operazione annullata: Steam è ancora aperto come Amministratore.", "Operation cancelled: Steam is still running as Administrator.");
                }

                Report(onStatus, Loc.T("Richiesta permessi di Amministratore...", "Requesting Administrator privileges..."));
                try
                {
                    ProcessStartInfo elevPsi = new ProcessStartInfo
                    {
                        FileName = ShortcutHelper.AppExePath,
                        Arguments = "--kill-steam",
                        WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
                        Verb = "runas",
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    using (Process helper = Process.Start(elevPsi))
                    {
                        if (helper != null)
                            helper.WaitForExit(15000);
                    }
                }
                catch (System.ComponentModel.Win32Exception ex)
                {
                    if (ex.NativeErrorCode == 1223)
                        return Loc.T("Operazione annullata: permessi di Amministratore non concessi.", "Operation cancelled: Administrator privileges were not granted.");
                    Logger.Error("Errore avvio helper elevato --kill-steam", ex);
                    return Loc.T("Impossibile avviare la richiesta di permessi: ", "Could not start elevation request: ") + ex.Message;
                }
                catch (Exception ex)
                {
                    Logger.Error("Errore avvio helper elevato --kill-steam", ex);
                    return Loc.T("Impossibile ottenere i permessi di Amministratore: ", "Could not obtain Administrator privileges: ") + ex.Message;
                }
            }

            if (GetCurrentSessionSteamPids().Count > 0)
            {
                return Loc.T(
                    "Impossibile chiudere Steam (potrebbe essere avviato come Amministratore). Chiudilo manualmente e riprova.",
                    "Unable to close Steam (it may be running as Administrator). Close it manually and try again.");
            }

            Thread.Sleep(900);
            return null;
        }

        private void ApplyAccountSwitch(SteamAccount targetAccount)
        {
            string vdfPath = LoginUsersPath;
            if (string.IsNullOrEmpty(vdfPath) || !File.Exists(vdfPath))
                throw new FileNotFoundException("File loginusers.vdf non trovato: " + vdfPath);

            // 1. Parse and validate loginusers.vdf BEFORE changing anything
            VdfNode root = VdfParser.ParseFile(vdfPath);
            VdfNode users = root.Find("users");
            if (users == null || users.Children == null)
                throw new InvalidDataException("Struttura loginusers.vdf non valida (sezione 'users' mancante).");

            long nowUnix = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            bool foundTarget = false;
            string targetIdStr = targetAccount.SteamId64.ToString();

            foreach (VdfNode userNode in users.Children)
            {
                if (!userNode.IsSection) continue;
                bool isTarget = targetAccount.SteamId64 > 0
                    ? string.Equals(userNode.Key, targetIdStr, StringComparison.Ordinal)
                    : string.Equals(userNode.GetString("AccountName", ""), targetAccount.AccountName, StringComparison.OrdinalIgnoreCase);

                if (isTarget)
                {
                    foundTarget = true;
                    userNode.SetString("AutoLogin", "1");
                    userNode.SetString("RememberPassword", targetAccount.RememberPassword ? "1" : "0");
                    userNode.SetString("AllowAutoLogin", targetAccount.RememberPassword ? "1" : "0");
                    userNode.SetString("MostRecent", "1");

                    if (userNode.Find("timestamp") != null)
                        userNode.SetString("timestamp", nowUnix.ToString());
                    else if (userNode.Find("Timestamp") != null)
                        userNode.SetString("Timestamp", nowUnix.ToString());
                    else
                        userNode.SetString("timestamp", nowUnix.ToString());
                }
                else
                {
                    if (userNode.Find("AutoLogin") != null)
                        userNode.SetString("AutoLogin", "0");
                    if (userNode.Find("AllowAutoLogin") != null)
                        userNode.SetString("AllowAutoLogin", "0");
                    if (userNode.Find("MostRecent") != null)
                        userNode.SetString("MostRecent", "0");
                }
            }

            if (!foundTarget)
                throw new InvalidOperationException("Account non trovato in loginusers.vdf: " + targetAccount.AccountName);

            // 2. Backup the verified-valid loginusers.vdf before writing
            try
            {
                string bakDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup_vdf");
                if (!Directory.Exists(bakDir)) Directory.CreateDirectory(bakDir);
                string bakPath = Path.Combine(bakDir, "loginusers.vdf.bak");
                File.Copy(vdfPath, bakPath, true);
            }
            catch (Exception ex)
            {
                Logger.Error("Avviso: backup loginusers.vdf fallito", ex);
            }

            // 3. Write VDF atomically FIRST
            VdfParser.WriteFileAtomic(vdfPath, root);

            // 4. Update registry ONLY AFTER VDF write succeeded
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Valve\Steam"))
            {
                if (key != null)
                {
                    key.SetValue("AutoLoginUser", targetAccount.AccountName, RegistryValueKind.String);
                    key.SetValue("RememberPassword", targetAccount.RememberPassword ? 1 : 0, RegistryValueKind.DWord);
                }
            }

            Logger.Info("Aggiornati loginusers.vdf e registro per: " + targetAccount.AccountName);
        }

        private void LaunchGameProtocol(string appId)
        {
            if (!IsValidAppId(appId)) return;
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "steam://rungameid/" + appId,
                UseShellExecute = true
            };
            using (Process p = Process.Start(psi)) { }
        }

        private static void Report(Action<string> callback, string msg)
        {
            if (callback != null)
            {
                try { callback(msg); } catch { }
            }
        }
    }
}
