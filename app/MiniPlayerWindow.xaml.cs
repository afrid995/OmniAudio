using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace OmniAudio
{
    public partial class MiniPlayerWindow : Window
    {
        private static readonly IntPtr HwndTopmost = new IntPtr(-1);
        private static readonly IntPtr HwndNoTopmost = new IntPtr(-2);
        private const uint SwpNoMove = 0x0002, SwpNoSize = 0x0001, SwpNoActivate = 0x0010;

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private readonly MainViewModel vm;
        private readonly Action togglePrimary;
        private readonly Action togglePause;
        private readonly Action openMain;
        private readonly Action<double, double, bool> savePosition;
        private ThemePreference activeTheme;

        internal MiniPlayerWindow(MainViewModel vm, ThemePreference theme, bool alwaysOnTop, double? left, double? top,
            Action togglePrimary, Action togglePause, Action openMain, Action<double, double, bool> savePosition)
        {
            this.vm = vm;
            this.togglePrimary = togglePrimary;
            this.togglePause = togglePause;
            this.openMain = openMain;
            this.savePosition = savePosition;
            this.activeTheme = theme;

            InitializeComponent();
            DataContext = vm;
            PinBox.IsChecked = alwaysOnTop;
            Topmost = alwaysOnTop;

            if (left.HasValue && top.HasValue)
            {
                double clampedLeft = Math.Max(SystemParameters.VirtualScreenLeft, Math.Min(SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 360, left.Value));
                double clampedTop = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 200, top.Value));
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = clampedLeft;
                Top = clampedTop;
            }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;

            SourceInitialized += delegate { ApplyTheme(activeTheme); ApplyTopmostWin32(Topmost); };
            vm.PropertyChanged += OnVmChanged;
            UpdateStatusDot();
            Closing += delegate { vm.PropertyChanged -= OnVmChanged; savePosition?.Invoke(Left, Top, Topmost); };
        }

        internal void ApplyTheme(ThemePreference pref)
        {
            activeTheme = pref;
            ThemeManager.Apply(Resources, pref, this);
            UpdateStatusDot();
        }

        internal void SetAlwaysOnTop(bool pin)
        {
            PinBox.IsChecked = pin;
            Topmost = pin;
            ApplyTopmostWin32(pin);
            savePosition?.Invoke(Left, Top, pin);
        }

        private void ApplyTopmostWin32(bool pin)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                SetWindowPos(hwnd, pin ? HwndTopmost : HwndNoTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        }

        private void OnVmChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.StatusLevel)) UpdateStatusDot();
        }

        private void UpdateStatusDot()
        {
            string key = vm.StatusLevel == "Good" ? "StatusGood" : vm.StatusLevel == "Warn" ? "StatusWarn" : vm.StatusLevel == "Error" ? "StatusError" : "StatusIdle";
            MiniStatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, key);
        }

        private void OnPrimaryClick(object sender, RoutedEventArgs e) { togglePrimary?.Invoke(); }
        private void OnPauseClick(object sender, RoutedEventArgs e) { togglePause?.Invoke(); }
        private void OnOpenMainClick(object sender, RoutedEventArgs e) { openMain?.Invoke(); }
        private void OnPinChanged(object sender, RoutedEventArgs e) { SetAlwaysOnTop(PinBox.IsChecked == true); }
    }
}
