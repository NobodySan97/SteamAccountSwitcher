using System;
using System.Globalization;

namespace SteamAccountSwitcher
{
    public static class Loc
    {
        private static string _lang;

        public static string Language
        {
            get
            {
                if (string.IsNullOrEmpty(_lang))
                {
                    _lang = DetectSystemLanguage();
                }
                return _lang;
            }
            set
            {
                _lang = Normalize(value);
            }
        }

        public static bool IsItalian
        {
            get { return string.Equals(Language, "it", StringComparison.OrdinalIgnoreCase); }
        }

        public static string DetectSystemLanguage()
        {
            try
            {
                string two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                if (string.Equals(two, "it", StringComparison.OrdinalIgnoreCase))
                    return "it";
            }
            catch { }
            return "en";
        }

        public static string Normalize(string lang)
        {
            if (string.IsNullOrEmpty(lang))
                return DetectSystemLanguage();
            return string.Equals(lang.Trim(), "it", StringComparison.OrdinalIgnoreCase) ? "it" : "en";
        }

        public static void ApplyFromConfig(AppConfig config)
        {
            if (config == null || string.IsNullOrEmpty(config.Language))
                _lang = DetectSystemLanguage();
            else
                _lang = Normalize(config.Language);
        }

        public static string Toggle()
        {
            _lang = IsItalian ? "en" : "it";
            return _lang;
        }

        public static string T(string italian, string english)
        {
            return IsItalian ? italian : english;
        }

        public static string F(string italianFormat, string englishFormat, params object[] args)
        {
            string fmt = IsItalian ? italianFormat : englishFormat;
            return string.Format(fmt, args);
        }
    }
}
