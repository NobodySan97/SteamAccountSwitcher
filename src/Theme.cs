using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace SteamAccountSwitcher
{
    public static class Theme
    {
        public static readonly Color HeaderBg = Color.FromArgb(23, 26, 33);       // #171A21
        public static readonly Color CanvasBg = Color.FromArgb(27, 40, 56);       // #1B2838
        public static readonly Color ToolbarBg = Color.FromArgb(22, 32, 45);      // #16202D
        public static readonly Color CardBg = Color.FromArgb(35, 51, 70);         // #233346
        public static readonly Color CardHoverBg = Color.FromArgb(41, 59, 81);    // #293B51
        public static readonly Color CardBorder = Color.FromArgb(52, 74, 99);     // #344A63
        public static readonly Color InputBg = Color.FromArgb(22, 32, 45);        // #16202D
        public static readonly Color InputBorder = Color.FromArgb(62, 86, 114);   // #3E5672

        public static readonly Color AccentBlue = Color.FromArgb(26, 159, 255);   // #1A9FFF
        public static readonly Color AccentBlueHover = Color.FromArgb(61, 178, 255);
        public static readonly Color AccentCyan = Color.FromArgb(102, 192, 244);  // #66C0F4
        public static readonly Color PlayGreen = Color.FromArgb(92, 126, 16);     // #5C7E10
        public static readonly Color PlayGreenHover = Color.FromArgb(118, 161, 24);
        public static readonly Color Danger = Color.FromArgb(158, 56, 56);
        public static readonly Color DangerHover = Color.FromArgb(196, 68, 68);
        public static readonly Color NeutralBtn = Color.FromArgb(48, 69, 92);
        public static readonly Color NeutralBtnHover = Color.FromArgb(61, 87, 115);

        public static readonly Color TextPrimary = Color.FromArgb(232, 238, 245);
        public static readonly Color TextSecondary = Color.FromArgb(143, 152, 160);
        public static readonly Color TextMuted = Color.FromArgb(105, 118, 130);
        public static readonly Color StatusOnline = Color.FromArgb(139, 195, 74);
        public static readonly Color StatusOffline = Color.FromArgb(230, 175, 65);
        public static readonly Color BadgeOkBg = Color.FromArgb(42, 74, 48);
        public static readonly Color BadgeOkText = Color.FromArgb(164, 224, 120);
        public static readonly Color BadgeMissingBg = Color.FromArgb(43, 55, 69);
        public static readonly Color BadgeMissingText = Color.FromArgb(143, 152, 160);

        public static Font FontTitle = new Font("Segoe UI", 14.5f, FontStyle.Bold);
        public static Font FontSection = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        public static Font FontBody = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        public static Font FontBodyBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static Font FontSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        public static Font FontSmallBold = new Font("Segoe UI", 8.5f, FontStyle.Bold);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            try
            {
                int useDark = 1;
                // Windows 10 20H1+ / Windows 11
                if (DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int)) != 0)
                {
                    // Fallback Windows 10 1903/1909
                    DwmSetWindowAttribute(handle, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
                // Non-Windows 10/11 or DWM unavailable
            }
        }
    }
}
