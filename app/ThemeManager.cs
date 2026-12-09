using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace OmniAudio
{
    internal static class ThemeManager
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        internal static bool IsSystemDark()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object val = key?.GetValue("AppsUseLightTheme");
                    if (val is int i) return i == 0;
                }
            }
            catch { }
            return false;
        }

        internal static bool ResolveDark(ThemePreference pref)
        {
            return pref == ThemePreference.Dark || (pref == ThemePreference.System && IsSystemDark());
        }

        internal static void Apply(ResourceDictionary resources, ThemePreference pref, Window window = null)
        {
            bool dark = ResolveDark(pref);
            SetBrush(resources, "BgCanvas", dark ? "#141619" : "#F4F5F7");
            SetBrush(resources, "BgSurface", dark ? "#1C1F24" : "#FFFFFF");
            SetBrush(resources, "BgSubtle", dark ? "#23272E" : "#ECEEF2");
            SetBrush(resources, "BgHover", dark ? "#2B3039" : "#E4E7EC");
            SetBrush(resources, "BorderHairline", dark ? "#2F3540" : "#D4D8E0");
            SetBrush(resources, "TextPrimary", dark ? "#F1F3F5" : "#14171C");
            SetBrush(resources, "TextSecondary", dark ? "#A8B0BC" : "#4B5563");
            SetBrush(resources, "TextMuted", dark ? "#7D8594" : "#6B7280");
            SetBrush(resources, "AccentPrimary", dark ? "#4F8BFF" : "#2563EB");
            SetBrush(resources, "AccentHover", dark ? "#689CFF" : "#1D4ED8");
            SetBrush(resources, "AccentText", dark ? "#0D1117" : "#FFFFFF");
            SetBrush(resources, "StatusGood", dark ? "#22C55E" : "#15803D");
            SetBrush(resources, "StatusWarn", dark ? "#F59E0B" : "#B45309");
            SetBrush(resources, "StatusError", dark ? "#EF4444" : "#B91C1C");
            SetBrush(resources, "StatusIdle", dark ? "#64748B" : "#94A3B8");
            if (window != null) ApplyWindowFrame(window, dark);
        }

        internal static void ApplyWindowFrame(Window window, bool dark)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int value = dark ? 1 : 0;
            try
            {
                DwmSetWindowAttribute(hwnd, 20, ref value, sizeof(int));
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0027 /* SWP_NOSIZE|SWP_NOMOVE|SWP_NOZORDER|SWP_FRAMECHANGED */);
            }
            catch { }
        }

        private static void SetBrush(ResourceDictionary resources, string key, string hex)
        {
            Color color = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            resources[key] = brush;
        }
    }
}
