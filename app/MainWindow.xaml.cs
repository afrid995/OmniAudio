using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace OmniAudio
{
    public partial class MainWindow : Window
    {
        private readonly EndpointManager manager = new EndpointManager();
        private readonly MainViewModel vm = new MainViewModel();
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        private readonly System.Windows.Forms.NotifyIcon tray = new System.Windows.Forms.NotifyIcon { Text = "OmniAudio • idle", Visible = false };
        private readonly System.Windows.Forms.ToolStripMenuItem trayStartStop = new System.Windows.Forms.ToolStripMenuItem("Start routing");
        private readonly System.Windows.Forms.ToolStripMenuItem trayPause = new System.Windows.Forms.ToolStripMenuItem("Pause");
        private readonly System.Windows.Forms.ToolStripMenuItem trayMute = new System.Windows.Forms.ToolStripMenuItem("Master mute");
        private readonly System.Windows.Forms.ToolStripMenuItem trayProfiles = new System.Windows.Forms.ToolStripMenuItem("Profiles");

        private List<Profile> savedProfiles = new List<Profile>();
        private WorkerBridge bridge;
        private EventWaitHandle activateEvent;
        private RegisteredWaitHandle activateWait;
        private long endpointVersion = -1;
        private bool closing, allowClose, suppressUiEvents, capturedOnce;
        private readonly bool smoke;
        private readonly string captureDir;
        private int smokeTicks;

        public MainWindow() : this(false, null) { }

        public MainWindow(bool smoke, string captureDir = null)
        {
            this.smoke = smoke;
            this.captureDir = captureDir;
            InitializeComponent();
            DataContext = vm;
            vm.PropertyChanged += OnViewModelPropertyChanged;

            LoadSavedState();
            InitShortcuts();
            InitTray();

            SourceInitialized += delegate { ThemeManager.Apply(Resources, vm.ThemePreference, this); };
            Loaded += delegate
            {
                tray.Visible = !smoke;
                timer.Tick += async delegate { await Tick(); };
                UpdateTimerInterval();
                timer.Start();
            };
            IsVisibleChanged += delegate { UpdateTimerInterval(); };
            StateChanged += delegate { UpdateTimerInterval(); };
            Closing += OnClosing;
            SystemEvents.UserPreferenceChanged += OnSystemThemeChanged;

            if (!smoke)
            {
                bool created;
                activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, DesktopProgram.ActivateEventName, out created);
                activateWait = ThreadPool.RegisterWaitForSingleObject(activateEvent, delegate
                {
                    Dispatcher.BeginInvoke(new Action(RestoreFromTray));
                }, null, -1, false);
            }
        }

        private void LoadSavedState()
        {
            try
            {
                AppPreferences prefs = PreferencesStore.Read(PreferencesStore.FilePath);
                vm.ThemePreference = prefs.Theme;
                vm.MinimizeToTrayOnClose = prefs.MinimizeToTrayOnClose;
            }
            catch { }
            suppressUiEvents = true;
            ThemeSystem.IsChecked = vm.ThemePreference == ThemePreference.System;
            ThemeLight.IsChecked = vm.ThemePreference == ThemePreference.Light;
            ThemeDark.IsChecked = vm.ThemePreference == ThemePreference.Dark;
            suppressUiEvents = false;
            ThemeManager.Apply(Resources, vm.ThemePreference);

            try { savedProfiles = ProfileStore.Read(ProfileStore.FilePath); }
            catch (Exception ex) { vm.StatusText = "Profiles not loaded: " + ex.Message; vm.StatusLevel = "Warn"; }
            vm.AppChoices.Add(new ChoiceItem { Id = "0", Name = "All audio on source" });
            AppCombo.SelectedIndex = 0;
            vm.RefreshProfileDisplay(savedProfiles, manager.Snapshot);
            RebuildTrayProfiles();
        }

        private void InitShortcuts()
        {
            BindKey(Key.D1, ModifierKeys.Control, delegate { SwitchTab(WorkspaceTab.Overview); });
            BindKey(Key.D2, ModifierKeys.Control, delegate { SwitchTab(WorkspaceTab.Devices); });
            BindKey(Key.D3, ModifierKeys.Control, delegate { SwitchTab(WorkspaceTab.Audio); });
            BindKey(Key.D4, ModifierKeys.Control, delegate { SwitchTab(WorkspaceTab.Profiles); });
            BindKey(Key.D5, ModifierKeys.Control, delegate { SwitchTab(WorkspaceTab.Diagnostics); });
            BindKey(Key.D6, ModifierKeys.Control, delegate { SwitchTab(WorkspaceTab.Settings); });
            BindKey(Key.R, ModifierKeys.Control, async delegate { await TogglePrimary(); });
            BindKey(Key.P, ModifierKeys.Control, delegate { if (vm.IsRunning) OnPauseClick(this, new RoutedEventArgs()); });
            BindKey(Key.M, ModifierKeys.Control, delegate { vm.MasterMuted = !vm.MasterMuted; });
        }

        private void BindKey(Key key, ModifierKeys mod, Action action)
        {
            RoutedCommand cmd = new RoutedCommand();
            CommandBindings.Add(new CommandBinding(cmd, delegate { action(); }));
            InputBindings.Add(new KeyBinding(cmd, key, mod));
        }

        private void InitTray()
        {
            try { tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? System.Drawing.SystemIcons.Application; }
            catch { tray.Icon = System.Drawing.SystemIcons.Application; }
            tray.DoubleClick += delegate { Dispatcher.Invoke(RestoreFromTray); };

            System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open OmniAudio", null, delegate { Dispatcher.Invoke(RestoreFromTray); });
            trayStartStop.Click += async delegate { await Dispatcher.InvokeAsync(TogglePrimary); };
            trayPause.Click += delegate { Dispatcher.Invoke(delegate { if (vm.IsRunning) OnPauseClick(this, new RoutedEventArgs()); }); };
            trayMute.Click += delegate { Dispatcher.Invoke(delegate { vm.MasterMuted = !vm.MasterMuted; }); };
            trayPause.Enabled = false;
            menu.Items.Add(trayStartStop);
            menu.Items.Add(trayPause);
            menu.Items.Add(trayMute);
            menu.Items.Add(trayProfiles);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Dispatcher.Invoke(delegate { allowClose = false; vm.MinimizeToTrayOnClose = false; Close(); }); });
            tray.ContextMenuStrip = menu;
        }

        private void RebuildTrayProfiles()
        {
            trayProfiles.DropDownItems.Clear();
            if (savedProfiles.Count == 0) { trayProfiles.Enabled = false; return; }
            trayProfiles.Enabled = true;
            foreach (Profile p in savedProfiles)
            {
                Profile captured = p;
                trayProfiles.DropDownItems.Add(p.Name, null, delegate
                {
                    Dispatcher.Invoke(delegate { LoadProfileObject(captured); });
                });
            }
        }

        private void RestoreFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Topmost = true; Topmost = false;
            Activate();
        }

        private void OnSystemThemeChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (vm.ThemePreference == ThemePreference.System)
                Dispatcher.BeginInvoke(new Action(delegate { ThemeManager.Apply(Resources, vm.ThemePreference, this); }));
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.StatusLevel)) UpdateStatusDot();
            else if (e.PropertyName == nameof(MainViewModel.MasterMuted)) trayMute.Checked = vm.MasterMuted;
            else if (e.PropertyName == nameof(MainViewModel.IsRunning) || e.PropertyName == nameof(MainViewModel.IsPaused))
            {
                trayStartStop.Text = vm.IsRunning ? "Stop routing" : "Start routing";
                trayPause.Enabled = vm.IsRunning;
                trayPause.Text = vm.IsPaused ? "Resume" : "Pause";
                tray.Text = !vm.IsRunning ? "OmniAudio • idle" : vm.IsPaused ? "OmniAudio • paused" : "OmniAudio • live";
            }
        }

        private void UpdateStatusDot()
        {
            string key = vm.StatusLevel == "Good" ? "StatusGood" : vm.StatusLevel == "Warn" ? "StatusWarn" : vm.StatusLevel == "Error" ? "StatusError" : "StatusIdle";
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, key);
        }

        private void UpdateTimerInterval()
        {
            if (smoke) { timer.Interval = TimeSpan.FromMilliseconds(250); return; }
            bool activeView = IsVisible && WindowState != WindowState.Minimized;
            if (bridge != null) timer.Interval = TimeSpan.FromMilliseconds(activeView ? 500 : 2000);
            else timer.Interval = TimeSpan.FromMilliseconds(activeView ? 2000 : 5000);
        }
        private void SwitchTab(WorkspaceTab tab)
        {
            vm.ActiveTab = tab;
            if (tab == WorkspaceTab.Diagnostics) vm.RebuildDiagnosticReport();
            PageOverview.Visibility = tab == WorkspaceTab.Overview ? Visibility.Visible : Visibility.Collapsed;
            PageDevices.Visibility = tab == WorkspaceTab.Devices ? Visibility.Visible : Visibility.Collapsed;
            PageAudio.Visibility = tab == WorkspaceTab.Audio ? Visibility.Visible : Visibility.Collapsed;
            PageProfiles.Visibility = tab == WorkspaceTab.Profiles ? Visibility.Visible : Visibility.Collapsed;
            PageDiagnostics.Visibility = tab == WorkspaceTab.Diagnostics ? Visibility.Visible : Visibility.Collapsed;
            PageSettings.Visibility = tab == WorkspaceTab.Settings ? Visibility.Visible : Visibility.Collapsed;

            NavOverview.IsChecked = tab == WorkspaceTab.Overview;
            NavDevices.IsChecked = tab == WorkspaceTab.Devices;
            NavAudio.IsChecked = tab == WorkspaceTab.Audio;
            NavProfiles.IsChecked = tab == WorkspaceTab.Profiles;
            NavDiagnostics.IsChecked = tab == WorkspaceTab.Diagnostics;
            NavSettings.IsChecked = tab == WorkspaceTab.Settings;
        }

        private void OnNavClick(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && Enum.TryParse(Convert.ToString(rb.Tag), out WorkspaceTab tab)) SwitchTab(tab);
        }

        private void OnSourceSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressUiEvents) return;
            if (SourceCombo.SelectedItem is ChoiceItem choice)
            {
                vm.ChosenSourceId = choice.Id;
                endpointVersion = -1;
                RefreshEndpoints();
            }
        }

        private void OnAppDropDownOpened(object sender, EventArgs e)
        {
            int selected = vm.ProcessId;
            vm.AppChoices.Clear();
            vm.AppChoices.Add(new ChoiceItem { Id = "0", Name = "All audio on source" });
            foreach (Process p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        if (p.Id != Environment.ProcessId && p.MainWindowHandle != IntPtr.Zero && p.ProcessName != "OmniAudio.Desktop")
                            vm.AppChoices.Add(new ChoiceItem { Id = p.Id.ToString(), Name = p.ProcessName + " (" + p.Id + ")" });
                    }
                    catch { }
                }
            }
            suppressUiEvents = true;
            AppCombo.SelectedIndex = 0;
            foreach (ChoiceItem c in vm.AppChoices) if (c.Id == selected.ToString()) { AppCombo.SelectedItem = c; break; }
            suppressUiEvents = false;
        }

        private void OnAppSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressUiEvents) return;
            if (AppCombo.SelectedItem is ChoiceItem choice && Int32.TryParse(choice.Id, out int pid)) vm.ProcessId = pid;
        }

        private void RefreshEndpoints()
        {
            EndpointSnapshot snapshot = manager.Snapshot;
            if (snapshot.Version == endpointVersion) return;
            endpointVersion = snapshot.Version;
            suppressUiEvents = true;
            vm.ApplySnapshot(snapshot);
            SourceCombo.SelectedIndex = 0;
            foreach (ChoiceItem c in vm.SourceChoices)
                if (c.Id == vm.ChosenSourceId) { SourceCombo.SelectedItem = c; break; }
            vm.RefreshProfileDisplay(savedProfiles, snapshot);
            suppressUiEvents = false;
        }

        private async Task TogglePrimary() { if (vm.IsRunning) await StopRouting(); else await StartRouting(); }
        private async void OnPrimaryClick(object sender, RoutedEventArgs e) { await TogglePrimary(); }
        private void OnPauseClick(object sender, RoutedEventArgs e) { vm.IsPaused = !vm.IsPaused; }
        private void OnToTrayClick(object sender, RoutedEventArgs e) { Hide(); }

        private async Task StartRouting()
        {
            if (vm.IsBusy || bridge != null) return;
            vm.IsBusy = true;
            try
            {
                Profile profile = vm.BuildProfile(true);
                bridge = new WorkerBridge();
                await bridge.Connect();
                WorkerStatus st = await bridge.Exchange(new WorkerRequest { Profile = profile, ProcessId = vm.ProcessId });
                vm.IsRunning = true;
                UpdateTimerInterval();
                vm.ApplyWorkerStatus(st, vm.ActiveTab == WorkspaceTab.Diagnostics && IsVisible);
            }
            catch (ArgumentException) { bridge?.Dispose(); bridge = null; vm.StatusText = "Select at least one forwarded output before starting."; vm.StatusLevel = "Warn"; }
            catch (Exception ex) { bridge?.Dispose(); bridge = null; vm.StatusText = "Start failed: " + ex.Message; vm.StatusLevel = "Error"; }
            finally { vm.IsBusy = false; }
        }

        private async Task StopRouting()
        {
            if (vm.IsBusy || bridge == null) return;
            vm.IsBusy = true;
            try
            {
                await bridge.Exchange(new WorkerRequest { Stop = true });
                vm.StatusText = "Stopped • Audio resources released";
                vm.StatusLevel = "Idle";
            }
            catch (Exception ex)
            {
                vm.StatusText = "Worker terminated: " + ex.Message;
                vm.StatusLevel = "Warn";
            }
            finally
            {
                bridge.Dispose(); bridge = null;
                vm.IsRunning = false; vm.IsPaused = false; vm.IsBusy = false;
                vm.CapturePeak = 0;
                UpdateTimerInterval();
                endpointVersion = -1; RefreshEndpoints();
            }
        }

        private async Task Tick()
        {
            if (vm.IsBusy || closing) return;
            RefreshEndpoints();
            smokeTicks++;
            if (captureDir != null && !capturedOnce && smokeTicks >= 2)
            {
                capturedOnce = true;
                CaptureAllWorkspaces(captureDir);
            }
            if (smoke && smokeTicks >= 4) { allowClose = true; Close(); return; }
            if (bridge == null) return;

            vm.IsBusy = true;
            try
            {
                Profile profile;
                try { profile = vm.BuildProfile(true); }
                catch (ArgumentException)
                {
                    await bridge.Exchange(new WorkerRequest { Stop = true });
                    bridge.Dispose(); bridge = null;
                    vm.IsRunning = false; vm.IsPaused = false; vm.CapturePeak = 0;
                    vm.StatusText = "Stopped • No forwarded output selected";
                    vm.StatusLevel = "Idle";
                    return;
                }
                WorkerStatus st = await bridge.Exchange(new WorkerRequest { Profile = profile, Paused = vm.IsPaused, ProcessId = vm.ProcessId });
                vm.ApplyWorkerStatus(st, vm.ActiveTab == WorkspaceTab.Diagnostics && IsVisible);
            }
            catch (Exception ex)
            {
                bridge?.Dispose(); bridge = null;
                vm.IsRunning = false; vm.IsPaused = false; vm.CapturePeak = 0;
                vm.StatusText = "Routing stopped: " + ex.Message;
                vm.StatusLevel = "Error";
            }
            finally { vm.IsBusy = false; }
        }

        private void OnResetEqClick(object sender, RoutedEventArgs e)
        {
            if (vm.SelectedAudioDevice == null) return;
            vm.SelectedAudioDevice.EqLow = 0; vm.SelectedAudioDevice.EqMid = 0; vm.SelectedAudioDevice.EqHigh = 0;
        }

        private async void OnCalibrateClick(object sender, RoutedEventArgs e)
        {
            if (vm.IsBusy || bridge != null) return;
            List<string> ids = new List<string>();
            string resolved = vm.ChosenSourceId ?? manager.Snapshot.DefaultIds[1];
            if (!String.IsNullOrEmpty(resolved)) ids.Add(resolved);
            foreach (OutputDeviceItem item in vm.ForwardableOutputs) if (item.Selected && !ids.Contains(item.Id)) ids.Add(item.Id);
            if (ids.Count < 2) { vm.StatusText = "Select at least one forwarded output (with an active source) to calibrate."; vm.StatusLevel = "Warn"; return; }

            vm.IsBusy = true;
            vm.StatusText = "Calibrating acoustic delay via default microphone (keep quiet)…";
            vm.StatusLevel = "Warn";
            try
            {
                List<CalibrationMeasurement> results = await Task.Run(() => AcousticCalibration.Measure(ids.ToArray()));
                string report = "Acoustic chirp calibration (250 ms, -34 dBFS, default microphone):\r\n";
                int applied = 0;
                foreach (CalibrationMeasurement m in results)
                {
                    report += "  " + m.EndpointId + ": arrival=" + m.ArrivalMs.ToString("F1") + " ms, SNR=" + m.Snr.ToString("F2") + ", delay=" + m.RecommendedDelayMs + " ms (" + m.Note + ")\r\n";
                    if (m.Reliable)
                    {
                        foreach (OutputDeviceItem item in vm.ForwardableOutputs)
                            if (String.Equals(item.Id, m.EndpointId, StringComparison.OrdinalIgnoreCase)) { item.Delay = m.RecommendedDelayMs; applied++; }
                    }
                }
                vm.CalibrationReport = report;
                vm.StatusText = applied > 0 ? "Calibration complete • Applied delay to " + applied + " output(s)" : "Calibration inconclusive (low SNR or unavailable microphone)";
                vm.StatusLevel = applied > 0 ? "Good" : "Warn";
            }
            catch (Exception ex) { vm.StatusText = "Calibration failed: " + ex.Message; vm.StatusLevel = "Error"; }
            finally { vm.IsBusy = false; }
        }

        private void OnSaveProfileClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Profile profile = vm.BuildProfile(false);
                profile.Validate();
                savedProfiles.RemoveAll(p => p.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
                savedProfiles.Add(profile);
                ProfileStore.Save(ProfileStore.FilePath, savedProfiles);
                vm.RefreshProfileDisplay(savedProfiles, manager.Snapshot);
                RebuildTrayProfiles();
                vm.StatusText = "Profile saved locally"; vm.StatusLevel = "Good";
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Save profile", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void OnRenameProfileClick(object sender, RoutedEventArgs e)
        {
            string newName = vm.ProfileNameInput?.Trim();
            if (String.IsNullOrWhiteSpace(newName)) return;
            Profile existing = savedProfiles.Find(p => p.Name.Equals(newName, StringComparison.OrdinalIgnoreCase));
            if (existing != null) { MessageBox.Show(this, "A profile with that name already exists.", "Rename profile", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (savedProfiles.Count == 0) return;
            savedProfiles[0].Name = newName;
            ProfileStore.Save(ProfileStore.FilePath, savedProfiles);
            vm.RefreshProfileDisplay(savedProfiles, manager.Snapshot);
            RebuildTrayProfiles();
            vm.StatusText = "Profile renamed"; vm.StatusLevel = "Good";
        }

        private void OnLoadProfileClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is ProfileDisplayItem item) LoadProfileObject(item.SourceProfile);
        }

        private void LoadProfileObject(Profile profile)
        {
            vm.LoadProfile(profile);
            endpointVersion = -1; RefreshEndpoints();
            vm.StatusText = "Loaded profile: " + profile.Name; vm.StatusLevel = "Good";
        }

        private void OnDeleteProfileClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is ProfileDisplayItem item)
            {
                savedProfiles.RemoveAll(p => p.Name.Equals(item.Name, StringComparison.OrdinalIgnoreCase));
                ProfileStore.Save(ProfileStore.FilePath, savedProfiles);
                vm.RefreshProfileDisplay(savedProfiles, manager.Snapshot);
                RebuildTrayProfiles();
            }
        }

        private void OnExportDiagnosticsClick(object sender, RoutedEventArgs e)
        {
            vm.RebuildDiagnosticReport();
            SaveFileDialog dlg = new SaveFileDialog { Filter = "Text report|*.txt", FileName = "OmniAudio-diagnostics.txt" };
            if (dlg.ShowDialog(this) == true) File.WriteAllText(dlg.FileName, "UTC " + DateTime.UtcNow.ToString("O") + "\r\n" + vm.DiagnosticReport);
        }

        private void OnThemeRadioClick(object sender, RoutedEventArgs e)
        {
            if (suppressUiEvents) return;
            if (sender is RadioButton rb && Enum.TryParse(Convert.ToString(rb.Tag), out ThemePreference pref))
            {
                vm.ThemePreference = pref;
                ThemeManager.Apply(Resources, pref, this);
                SavePrefs();
            }
        }

        private void OnPrefsChanged(object sender, RoutedEventArgs e) { if (!suppressUiEvents) SavePrefs(); }
        private void SavePrefs()
        {
            try { PreferencesStore.Save(PreferencesStore.FilePath, new AppPreferences { Theme = vm.ThemePreference, MinimizeToTrayOnClose = vm.MinimizeToTrayOnClose }); }
            catch { }
        }

        private void CaptureAllWorkspaces(string dir)
        {
            Directory.CreateDirectory(dir);
            ThemeManager.Apply(Resources, ThemePreference.Light, this);
            SaveVisual(Path.Combine(dir, "v030-overview-light.png"));
            ThemeManager.Apply(Resources, ThemePreference.Dark, this);
            SaveVisual(Path.Combine(dir, "v030-overview-dark.png"));
            SwitchTab(WorkspaceTab.Devices); SaveVisual(Path.Combine(dir, "v030-devices-dark.png"));
            SwitchTab(WorkspaceTab.Audio); SaveVisual(Path.Combine(dir, "v030-audio-dark.png"));
            SwitchTab(WorkspaceTab.Profiles); SaveVisual(Path.Combine(dir, "v030-profiles-dark.png"));
            SwitchTab(WorkspaceTab.Diagnostics); SaveVisual(Path.Combine(dir, "v030-diagnostics-dark.png"));
            SwitchTab(WorkspaceTab.Settings); SaveVisual(Path.Combine(dir, "v030-settings-dark.png"));
            SwitchTab(WorkspaceTab.Overview);
            Width = 780; Height = 560; UpdateLayout();
            SaveVisual(Path.Combine(dir, "v030-overview-min-780x560.png"));
        }
        private void SaveVisual(string path)
        {
            FrameworkElement root = Content as FrameworkElement;
            if (root == null) return;
            root.UpdateLayout();
            int w = Math.Max(1, (int)Math.Round(root.ActualWidth * 1.25));
            int h = Math.Max(1, (int)Math.Round(root.ActualHeight * 1.25));
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 120, 120, PixelFormats.Pbgra32);
            rtb.Render(root);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(path)) enc.Save(fs);
        }
        private async void OnClosing(object sender, CancelEventArgs e)
        {
            if (allowClose) return;
            if (!smoke && vm.MinimizeToTrayOnClose) { e.Cancel = true; Hide(); return; }
            e.Cancel = true;
            if (closing) return;
            closing = true; timer.Stop();
            SystemEvents.UserPreferenceChanged -= OnSystemThemeChanged;
            if (activateWait != null) { activateWait.Unregister(null); activateWait = null; }
            if (activateEvent != null) { activateEvent.Dispose(); activateEvent = null; }
            while (vm.IsBusy) await Task.Delay(100);
            await StopRouting();
            try { await Task.Run(() => manager.Dispose()); } catch { }
            tray.Visible = false; tray.Dispose();
            allowClose = true; Close();
        }
    }
}
