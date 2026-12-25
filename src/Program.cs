using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SteamAccountSwitcher
{
    static class Program
    {
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [STAThread]
        static int Main(string[] args)
        {
            Application.ThreadException += delegate (object sender, ThreadExceptionEventArgs e)
            {
                Logger.Error("Eccezione UI non gestita", e.Exception);
                MessageBox.Show(Loc.T("Si è verificato un errore:\n", "An error occurred:\n") + e.Exception.Message, "Steam Account Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                Logger.Error("Eccezione fatale non gestita", ex);
            };

            if (args != null && args.Length > 0 && args[0].ToLowerInvariant() == "--kill-steam")
            {
                SteamService svc = new SteamService();
                return svc.ForceKillCurrentSessionSteam();
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Loc.ApplyFromConfig(ConfigStore.Load());
            IconHelper.EnsureAppIcon();

            if (args != null && args.Length > 0)
            {
                string mode = args[0].ToLowerInvariant();
                if (mode == "--launch" && args.Length >= 2)
                {
                    RunLaunchMode(args[1].Trim());
                    return 0;
                }
                if (mode == "--switch" && args.Length >= 2)
                {
                    RunSwitchMode(args[1].Trim());
                    return 0;
                }
                if (mode == "--dump" && args.Length >= 2)
                {
                    RunDumpMode(args[1].Trim());
                    return 0;
                }
                if (mode == "--make-icon")
                {
                    return 0;
                }
            }

            bool createdNew = false;
            Mutex guiMutex = null;
            try
            {
                try
                {
                    guiMutex = new Mutex(true, @"Local\SteamAccountSwitcher_GuiMutex", out createdNew);
                }
                catch (UnauthorizedAccessException ex)
                {
                    Logger.Error("Accesso negato al mutex GUI (istanza elevata?)", ex);
                    createdNew = true;
                }

                if (!createdNew)
                {
                    BringExistingGuiToFront();
                    return 0;
                }

                Application.Run(new MainForm());
            }
            finally
            {
                if (createdNew && guiMutex != null)
                {
                    try { guiMutex.ReleaseMutex(); } catch { }
                }
                if (guiMutex != null)
                {
                    try { guiMutex.Dispose(); } catch { }
                }
            }
            return 0;
        }

        private static void BringExistingGuiToFront()
        {
            try
            {
                int myPid;
                int mySession;
                string myName;
                using (Process current = Process.GetCurrentProcess())
                {
                    myPid = current.Id;
                    mySession = current.SessionId;
                    myName = current.ProcessName;
                }

                Process[] procs = Process.GetProcessesByName(myName);
                foreach (Process p in procs)
                {
                    try
                    {
                        if (p.Id == myPid || p.SessionId != mySession) continue;
                        IntPtr hwnd = p.MainWindowHandle;
                        if (hwnd != IntPtr.Zero)
                        {
                            if (IsIconic(hwnd))
                                ShowWindow(hwnd, SW_RESTORE);
                            SetForegroundWindow(hwnd);
                            return;
                        }
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch { }
        }

        public static bool ConfirmCloseRunningGame(IWin32Window owner, SteamService steam, SteamAccount targetAccount)
        {
            string runningGame = steam.GetRunningGameDisplayName();
            if (string.IsNullOrEmpty(runningGame))
                return true;

            DialogResult ans = MessageBox.Show(owner,
                Loc.F(
                    "Il gioco \"{0}\" risulta attualmente in esecuzione su Steam.\n\nPer passare a {1} Steam verrà chiuso.\nVuoi continuare comunque?",
                    "The game \"{0}\" is currently running on Steam.\n\nSteam will be closed to switch to {1}.\nDo you want to continue anyway?",
                    runningGame,
                    targetAccount != null ? targetAccount.ShortLabel : Loc.T("un altro account", "another account")),
                Loc.T("Gioco Steam in esecuzione", "Steam game running"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            return ans == DialogResult.Yes;
        }

        private static void RunLaunchMode(string appId)
        {
            if (!SteamService.IsValidAppId(appId))
            {
                Logger.Error("AppID non valido passato a --launch: " + (appId ?? ""));
                MessageBox.Show(Loc.T("AppID non valido: ", "Invalid AppID: ") + appId, "Steam Account Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            AppConfig config = ConfigStore.Load();
            Loc.ApplyFromConfig(config);
            SteamService steam = new SteamService();

            if (!steam.IsSteamFound)
            {
                MessageBox.Show(Loc.T("Installazione di Steam non trovata.", "Steam installation not found."), "Steam Account Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string assignedName;
            config.GameAccounts.TryGetValue(appId, out assignedName);
            SteamAccount target = !string.IsNullOrEmpty(assignedName) ? steam.FindAccountByName(assignedName) : null;
            SteamGame game = steam.FindGameByAppId(appId);
            string gameName = game != null ? game.Name : ("App " + appId);

            if (!string.IsNullOrEmpty(assignedName) && target == null)
            {
                Logger.Error("Account assegnato non trovato in loginusers.vdf: " + assignedName);
                DialogResult ans = MessageBox.Show(
                    Loc.F(
                        "L'account assegnato \"{0}\" per {1} non è stato trovato tra gli account Steam salvati.\n\nVuoi avviare comunque il gioco con l'account attuale?",
                        "The assigned account \"{0}\" for {1} was not found among saved Steam accounts.\n\nDo you want to launch the game with the current account instead?",
                        assignedName, gameName),
                    "Steam Account Switcher",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (ans != DialogResult.Yes) return;
                target = null;
            }

            // Fast path: no switch needed -> launch silently without toast flicker
            if (target == null || !steam.NeedsAccountSwitch(target))
            {
                SwitchResult r = steam.SwitchAccountAndLaunchGame(target, appId, config.ShutdownTimeoutSeconds, null, config.StartSteamSilent);
                if (r.Busy)
                {
                    Logger.Info("Avvio ignorato perché cambio account già in corso: " + appId);
                    return;
                }
                if (!r.Success)
                {
                    MessageBox.Show(Loc.T("Impossibile avviare il gioco:\n", "Unable to launch game:\n") + r.Error, "Steam Account Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return;
            }

            if (!ConfirmCloseRunningGame(null, steam, target))
            {
                Logger.Info("Cambio account annullato dall'utente (gioco in esecuzione).");
                return;
            }

            string img = game != null ? (game.IconPath ?? game.SquareImagePath) : IconHelper.AppIconPath;
            SwitchToastForm toast = new SwitchToastForm(
                Loc.T("Avvio di ", "Launching ") + gameName,
                Loc.T("Cambio account verso ", "Switching to ") + target.ShortLabel + "...",
                img);
            toast.RunWork(
                delegate (Action<string> status)
                {
                    return steam.SwitchAccountAndLaunchGame(target, appId, config.ShutdownTimeoutSeconds, status, config.StartSteamSilent);
                },
                null);
            Application.Run(toast);
        }

        private static void RunSwitchMode(string accountName)
        {
            AppConfig config = ConfigStore.Load();
            Loc.ApplyFromConfig(config);
            SteamService steam = new SteamService();
            SteamAccount target = steam.FindAccountByName(accountName);
            if (target == null)
            {
                MessageBox.Show(Loc.T("Account Steam non trovato: ", "Steam account not found: ") + accountName, "Steam Account Switcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!steam.NeedsAccountSwitch(target) && steam.IsSteamRunning())
                return;

            if (!ConfirmCloseRunningGame(null, steam, target))
            {
                Logger.Info("Cambio account annullato dall'utente (gioco in esecuzione).");
                return;
            }

            SwitchToastForm toast = new SwitchToastForm(
                Loc.T("Cambio account Steam", "Switching Steam account"),
                Loc.T("Passaggio a ", "Switching to ") + target.ShortLabel + "...",
                IconHelper.AppIconPath);
            toast.RunWork(
                delegate (Action<string> status)
                {
                    return steam.SwitchAccountAndLaunchGame(target, null, config.ShutdownTimeoutSeconds, status, config.StartSteamSilent);
                },
                null);
            Application.Run(toast);
        }

        private static void RunDumpMode(string outPath)
        {
            try
            {
                SteamService steam = new SteamService();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("SteamFound=" + steam.IsSteamFound);
                sb.AppendLine("SteamPath=" + steam.SteamPath);
                sb.AppendLine("SteamExe=" + steam.SteamExe);
                sb.AppendLine("SteamRunning=" + steam.IsSteamRunning());
                sb.AppendLine("ActiveUser=" + steam.GetActiveUserAccountId());
                sb.AppendLine("AutoLoginUser=" + steam.GetAutoLoginUser());
                sb.AppendLine("RunningGameAppId=" + steam.GetRunningGameAppId());
                sb.AppendLine("AppIcon=" + IconHelper.AppIconPath + " (exists=" + File.Exists(IconHelper.AppIconPath) + ")");
                sb.AppendLine("--- ACCOUNTS ---");
                foreach (SteamAccount a in steam.GetAccounts())
                {
                    sb.AppendLine(string.Format("{0} | {1} | id64={2} | id3={3} | active={4} | auto={5} | rem={6}",
                        a.AccountName, a.PersonaName, a.SteamId64, a.AccountId, a.IsActive, a.IsAutoLogin, a.RememberPassword));
                }
                sb.AppendLine("--- GAMES ---");
                foreach (SteamGame g in steam.GetInstalledGames())
                {
                    sb.AppendLine(string.Format("{0} | {1} | size={2} | redist={3} | header={4} | icon={5} | desktopUrl={6}",
                        g.AppId, g.Name, g.SizeText, g.IsRedistributable,
                        !string.IsNullOrEmpty(g.HeaderImagePath),
                        g.IconPath,
                        ShortcutHelper.FindExistingSteamUrlForAppId(g.AppId)));
                }
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Logger.Error("Errore in modalità --dump", ex);
            }
        }
    }
}
