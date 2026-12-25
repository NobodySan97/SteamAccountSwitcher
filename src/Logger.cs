using System;
using System.IO;
using System.Text;
using System.Threading;

namespace SteamAccountSwitcher
{
    public static class Logger
    {
        private static readonly object _lock = new object();
        private static string _logPath;

        public static string LogPath
        {
            get
            {
                if (_logPath == null)
                {
                    _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.log");
                }
                return _logPath;
            }
        }

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Error(string message, Exception ex = null)
        {
            if (ex != null)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append(message).Append(" | ").Append(ex.GetType().Name).Append(": ").Append(ex.Message);
                if (ex.InnerException != null)
                    sb.Append(" -> ").Append(ex.InnerException.GetType().Name).Append(": ").Append(ex.InnerException.Message);
                Write("ERROR", sb.ToString());
            }
            else
            {
                Write("ERROR", message);
            }
        }

        private static void Write(string level, string message)
        {
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}\r\n", DateTime.Now, level, message);
            byte[] bytes = new UTF8Encoding(false).GetBytes(line);

            lock (_lock)
            {
                bool acquired = false;
                Mutex mutex = null;
                try
                {
                    try
                    {
                        mutex = new Mutex(false, @"Local\SteamAccountSwitcher_LogMutex");
                        acquired = mutex.WaitOne(500, false);
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }
                    catch
                    {
                        // Fall through to unlocked shared append
                    }

                    if (acquired)
                    {
                        FileInfo fi = new FileInfo(LogPath);
                        if (fi.Exists && fi.Length > 512 * 1024)
                        {
                            string prev = LogPath + ".old";
                            if (File.Exists(prev)) File.Delete(prev);
                            File.Move(LogPath, prev);
                        }
                    }

                    using (FileStream fs = new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                    }
                }
                catch
                {
                    // Logging must never crash the launcher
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
        }
    }
}
