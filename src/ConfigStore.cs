using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace SteamAccountSwitcher
{
    public static class ConfigStore
    {
        private static readonly object _saveLock = new object();

        public static string ConfigPath
        {
            get
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
            }
        }

        public static string BackupConfigPath
        {
            get { return ConfigPath + ".bak"; }
        }

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                    return new AppConfig();

                string json = ReadAllTextWithRetry(ConfigPath);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                AppConfig cfg = serializer.Deserialize<AppConfig>(json);
                if (cfg == null)
                    throw new InvalidDataException("config.json contiene un valore null.");

                if (cfg.GameAccounts == null)
                {
                    cfg.GameAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in cfg.GameAccounts)
                    {
                        if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value))
                            normalized[kv.Key] = kv.Value;
                    }
                    cfg.GameAccounts = normalized;
                }

                if (cfg.ShutdownTimeoutSeconds < 5)
                    cfg.ShutdownTimeoutSeconds = 15;

                return cfg;
            }
            catch (Exception ex)
            {
                Logger.Error("Errore lettura config.json", ex);
                // Preserve unreadable file for recovery instead of silently losing assignments
                try
                {
                    if (File.Exists(ConfigPath))
                    {
                        string corruptPath = ConfigPath + ".corrupt." + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                        File.Copy(ConfigPath, corruptPath, true);
                        Logger.Info("Copia di sicurezza config corrotta salvata in: " + corruptPath);
                    }
                }
                catch { }
                return new AppConfig();
            }
        }

        public static bool Save(AppConfig config)
        {
            if (config == null) return false;

            lock (_saveLock)
            {
                string temp = ConfigPath + ".tmp." + Guid.NewGuid().ToString("N");
                try
                {
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    string raw = serializer.Serialize(config);
                    string pretty = FormatJson(raw);
                    byte[] bytes = new UTF8Encoding(false).GetBytes(pretty);

                    using (FileStream fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(true);
                    }

                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        try
                        {
                            if (File.Exists(ConfigPath))
                                File.Replace(temp, ConfigPath, BackupConfigPath, true);
                            else
                                File.Move(temp, ConfigPath);
                            return true;
                        }
                        catch (IOException)
                        {
                            if (attempt == 2) throw;
                            Thread.Sleep(150);
                        }
                    }
                    return false;
                }
                catch (Exception ex)
                {
                    Logger.Error("Errore salvataggio config.json", ex);
                    return false;
                }
                finally
                {
                    try
                    {
                        if (File.Exists(temp)) File.Delete(temp);
                    }
                    catch { }
                }
            }
        }

        private static string ReadAllTextWithRetry(string path)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (StreamReader sr = new StreamReader(fs, new UTF8Encoding(false), true))
                    {
                        return sr.ReadToEnd();
                    }
                }
                catch (IOException)
                {
                    if (attempt == 2) throw;
                    Thread.Sleep(120);
                }
            }
            return File.ReadAllText(path, new UTF8Encoding(false));
        }

        private static bool IsEscapedQuote(string s, int index)
        {
            int backslashes = 0;
            for (int i = index - 1; i >= 0 && s[i] == '\\'; i--)
                backslashes++;
            return (backslashes % 2) == 1;
        }

        private static string FormatJson(string json)
        {
            StringBuilder sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && !IsEscapedQuote(json, i))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                }
                else if (inQuotes)
                {
                    sb.Append(ch);
                }
                else if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    if (i + 1 < json.Length && json[i + 1] != '}' && json[i + 1] != ']')
                    {
                        sb.Append("\r\n");
                        indent++;
                        sb.Append(' ', indent * 2);
                    }
                }
                else if (ch == '}' || ch == ']')
                {
                    if (i > 0 && json[i - 1] != '{' && json[i - 1] != '[')
                    {
                        sb.Append("\r\n");
                        indent = Math.Max(0, indent - 1);
                        sb.Append(' ', indent * 2);
                    }
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.Append("\r\n");
                    sb.Append(' ', indent * 2);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
