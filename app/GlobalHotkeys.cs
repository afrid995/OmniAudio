using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace OmniAudio
{
    internal sealed class GlobalHotkeyManager : IDisposable
    {
        private const int WmHotKey = 0x0312;
        private const uint ModAlt = 0x0001, ModControl = 0x0002, ModShift = 0x0004, ModWin = 0x0008, ModNoRepeat = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly Dictionary<int, string> registered = new Dictionary<int, string>();
        private HwndSource source;
        private IntPtr hwnd;
        private Action<string> handler;

        internal void Attach(IntPtr windowHandle, Action<string> onAction)
        {
            hwnd = windowHandle;
            handler = onAction;
            source = HwndSource.FromHwnd(hwnd);
            if (source != null) source.AddHook(WndProc);
        }

        internal List<string> Apply(bool enabled, IList<HotkeySetting> bindings)
        {
            UnregisterAll();
            List<string> conflicts = new List<string>();
            if (!enabled || hwnd == IntPtr.Zero || bindings == null) return conflicts;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int id = 1;
            foreach (HotkeySetting binding in bindings)
            {
                if (binding == null || String.IsNullOrWhiteSpace(binding.Action) || String.IsNullOrWhiteSpace(binding.Gesture)) continue;
                uint mod, vk; string norm;
                if (!TryParseGesture(binding.Gesture, out mod, out vk, out norm))
                {
                    conflicts.Add(binding.Action + ": invalid shortcut '" + binding.Gesture + "'");
                    continue;
                }
                if (!seen.Add(norm))
                {
                    conflicts.Add(binding.Action + ": duplicate shortcut '" + norm + "'");
                    continue;
                }
                if (!RegisterHotKey(hwnd, id, mod | ModNoRepeat, vk))
                {
                    int err = Marshal.GetLastWin32Error();
                    conflicts.Add(binding.Action + " (" + norm + "): already in use by another app (Win32 " + err + ")");
                    id++;
                    continue;
                }
                registered[id] = binding.Action;
                id++;
            }
            return conflicts;
        }

        internal static bool TryParseGesture(string text, out uint modifiers, out uint vk, out string normalized)
        {
            modifiers = 0; vk = 0; normalized = "";
            if (String.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Split('+');
            Key key = Key.None;
            List<string> mods = new List<string>();
            foreach (string raw in parts)
            {
                string token = raw.Trim();
                if (token.Length == 0) return false;
                if (token.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || token.Equals("Control", StringComparison.OrdinalIgnoreCase))
                {
                    if ((modifiers & ModControl) == 0) { modifiers |= ModControl; mods.Add("Ctrl"); }
                }
                else if (token.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                {
                    if ((modifiers & ModAlt) == 0) { modifiers |= ModAlt; mods.Add("Alt"); }
                }
                else if (token.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                {
                    if ((modifiers & ModShift) == 0) { modifiers |= ModShift; mods.Add("Shift"); }
                }
                else if (token.Equals("Win", StringComparison.OrdinalIgnoreCase))
                {
                    if ((modifiers & ModWin) == 0) { modifiers |= ModWin; mods.Add("Win"); }
                }
                else
                {
                    if (key != Key.None) return false;
                    if (token.Equals("Up", StringComparison.OrdinalIgnoreCase)) key = Key.Up;
                    else if (token.Equals("Down", StringComparison.OrdinalIgnoreCase)) key = Key.Down;
                    else if (token.Equals("Left", StringComparison.OrdinalIgnoreCase)) key = Key.Left;
                    else if (token.Equals("Right", StringComparison.OrdinalIgnoreCase)) key = Key.Right;
                    else if (!Enum.TryParse(token, true, out key) || key == Key.None) return false;
                }
            }
            if (modifiers == 0 || key == Key.None) return false;
            vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            if (vk == 0) return false;
            normalized = String.Join("+", mods) + "+" + key.ToString();
            return true;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmHotKey)
            {
                string action;
                if (registered.TryGetValue(wParam.ToInt32(), out action))
                {
                    handled = true;
                    handler?.Invoke(action);
                }
            }
            return IntPtr.Zero;
        }

        internal void UnregisterAll()
        {
            if (hwnd != IntPtr.Zero)
                foreach (int id in registered.Keys) UnregisterHotKey(hwnd, id);
            registered.Clear();
        }

        public void Dispose()
        {
            UnregisterAll();
            if (source != null) { source.RemoveHook(WndProc); source = null; }
            hwnd = IntPtr.Zero;
        }
    }
}
