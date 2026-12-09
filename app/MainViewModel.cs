using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;

namespace OmniAudio
{
    internal enum WorkspaceTab
    {
        Overview = 0,
        Devices = 1,
        Audio = 2,
        Profiles = 3,
        Diagnostics = 4,
        Settings = 5
    }

    internal sealed class ChoiceItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public override string ToString() { return Name; }
    }

    internal sealed class OutputDeviceItem : INotifyPropertyChanged
    {
        private bool selected, muted, isSource, isExpanded;
        private int volume = 50, delay, eqLow, eqMid, eqHigh;
        private uint state;
        private string streamState = "Idle", streamError, streamFormat, adapter, enumerator;
        private long queued, dropped, starved, restarts;
        private double clockPpm, correctionPpm;

        public string Id { get; set; }
        public string Name { get; set; }
        public uint? FormFactor { get; set; }
        public string DeviceIconKey => FormFactor == 3 || FormFactor == 5 ? "IconHeadphones" : FormFactor == 8 || FormFactor == 9 ? "IconDisplay" : "IconSpeaker";
        public uint State { get => state; set { if (state != value) { state = value; OnPropertyChanged(); OnPropertyChanged(nameof(StateText)); OnPropertyChanged(nameof(IsActive)); } } }
        public bool IsActive => State == 1;
        public string StateText => Endpoint.StateName(State);
        public string Adapter { get => adapter; set { adapter = value; OnPropertyChanged(); } }
        public string Enumerator { get => enumerator; set { enumerator = value; OnPropertyChanged(); } }
        public bool IsSource { get => isSource; set { if (isSource != value) { isSource = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanRoute)); } } }
        public bool CanRoute => !IsSource;
        public bool IsExpanded { get => isExpanded; set { if (isExpanded != value) { isExpanded = value; OnPropertyChanged(); } } }
        public bool Selected { get => selected; set { if (selected != value) { selected = value; OnPropertyChanged(); } } }
        public int Volume { get => volume; set { int v = Math.Max(0, Math.Min(100, value)); if (volume != v) { volume = v; OnPropertyChanged(); } } }
        public bool Muted { get => muted; set { if (muted != value) { muted = value; OnPropertyChanged(); } } }
        public int Delay { get => delay; set { int v = Math.Max(0, Math.Min(2000, value)); if (delay != v) { delay = v; OnPropertyChanged(); } } }
        public int EqLow { get => eqLow; set { int v = Math.Max(-12, Math.Min(12, value)); if (eqLow != v) { eqLow = v; OnPropertyChanged(); } } }
        public int EqMid { get => eqMid; set { int v = Math.Max(-12, Math.Min(12, value)); if (eqMid != v) { eqMid = v; OnPropertyChanged(); } } }
        public int EqHigh { get => eqHigh; set { int v = Math.Max(-12, Math.Min(12, value)); if (eqHigh != v) { eqHigh = v; OnPropertyChanged(); } } }
        public string StreamState { get => streamState; set { if (streamState != value) { streamState = value; OnPropertyChanged(); } } }
        public string StreamError { get => streamError; set { if (streamError != value) { streamError = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasError)); } } }
        public bool HasError => !String.IsNullOrEmpty(StreamError);
        public string StreamFormat { get => streamFormat; set { if (streamFormat != value) { streamFormat = value; OnPropertyChanged(); } } }
        public long Queued { get => queued; set { if (queued != value) { queued = value; OnPropertyChanged(); } } }
        public long Dropped { get => dropped; set { if (dropped != value) { dropped = value; OnPropertyChanged(); } } }
        public long Starved { get => starved; set { if (starved != value) { starved = value; OnPropertyChanged(); } } }
        public long Restarts { get => restarts; set { if (restarts != value) { restarts = value; OnPropertyChanged(); } } }
        public double ClockPpm { get => clockPpm; set { if (Math.Abs(clockPpm - value) > 0.01) { clockPpm = value; OnPropertyChanged(); } } }
        public double CorrectionPpm { get => correctionPpm; set { if (Math.Abs(correctionPpm - value) > 0.01) { correctionPpm = value; OnPropertyChanged(); } } }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string name = null) { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name)); }
    }

    internal sealed class ProfileDisplayItem
    {
        public string Name { get; set; }
        public string Summary { get; set; }
        public string UnavailableNote { get; set; }
        public bool HasUnavailable => !String.IsNullOrEmpty(UnavailableNote);
        public Profile SourceProfile { get; set; }
    }

    internal sealed class MainViewModel : INotifyPropertyChanged
    {
        private WorkspaceTab activeTab = WorkspaceTab.Overview;
        private string statusText = "Ready • Select one or more outputs to begin";
        private string statusLevel = "Idle"; // Idle, Good, Warn, Error
        private string resolvedSourceName = "Windows multimedia default";
        private string chosenSourceId;
        private int processId;
        private int masterVolume = 50;
        private int preMuteMaster = 50;
        private bool masterMuted;
        private bool adaptiveDrift = true;
        private bool isRunning, isPaused, isBusy;
        private float capturePeak;
        private long capturedFrames, nonzeroSamples, discontinuities;
        private string diagnosticReport = "API telemetry — start routing to inspect live capture and render counters.";
        private string calibrationReport = "No acoustic calibration run yet. Stop routing and click Calibrate delay in a quiet room.";
        private string profileNameInput = "My outputs";
        private ThemePreference themePreference = ThemePreference.System;
        private bool minimizeToTrayOnClose;
        private bool globalHotkeysEnabled = true;
        private string hotkeyConflictNote;
        private bool autoCheckUpdates;
        private bool includePrereleaseUpdates;
        private int updateTimeoutSeconds = 8;
        private bool isCheckingUpdates;
        private bool updateAvailable;
        private bool canDownloadVerifiedInstaller;
        private string availableVersion = "—";
        private string updateStatus = "Not checked yet (offline-safe; check manually when needed).";
        private string updateReleaseNotes = "";
        private string updateReleaseUrl = UpdateChecker.ReleasesPageUrl;
        private OutputDeviceItem selectedAudioDevice;

        public ObservableCollection<ChoiceItem> SourceChoices { get; } = new ObservableCollection<ChoiceItem>();
        public ObservableCollection<ChoiceItem> AppChoices { get; } = new ObservableCollection<ChoiceItem>();
        public ObservableCollection<OutputDeviceItem> ForwardableOutputs { get; } = new ObservableCollection<OutputDeviceItem>();
        public ObservableCollection<OutputDeviceItem> AllDevices { get; } = new ObservableCollection<OutputDeviceItem>();
        public ObservableCollection<ProfileDisplayItem> SavedProfiles { get; } = new ObservableCollection<ProfileDisplayItem>();
        public ObservableCollection<HotkeySetting> Hotkeys { get; } = new ObservableCollection<HotkeySetting>(AppPreferences.DefaultHotkeys());
        internal readonly Dictionary<string, SavedOutput> SavedSettings = new Dictionary<string, SavedOutput>(StringComparer.OrdinalIgnoreCase);

        public WorkspaceTab ActiveTab { get => activeTab; set { if (activeTab != value) { activeTab = value; OnPropertyChanged(); } } }
        public string StatusText { get => statusText; set { if (statusText != value) { statusText = value; OnPropertyChanged(); } } }
        public string StatusLevel { get => statusLevel; set { if (statusLevel != value) { statusLevel = value; OnPropertyChanged(); } } }
        public string ResolvedSourceName { get => resolvedSourceName; set { if (resolvedSourceName != value) { resolvedSourceName = value; OnPropertyChanged(); } } }
        public string ChosenSourceId { get => chosenSourceId; set { if (chosenSourceId != value) { chosenSourceId = value; OnPropertyChanged(); } } }
        public int ProcessId { get => processId; set { if (processId != value) { processId = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsProcessFiltered)); } } }
        public bool IsProcessFiltered => ProcessId > 0;
        public int MasterVolume
        {
            get => masterVolume;
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (masterVolume != v) { masterVolume = v; if (v > 0 && masterMuted) masterMuted = false; OnPropertyChanged(); OnPropertyChanged(nameof(MasterMuted)); }
            }
        }
        public bool MasterMuted
        {
            get => masterMuted;
            set
            {
                if (masterMuted == value) return;
                masterMuted = value;
                if (value) { if (masterVolume > 0) preMuteMaster = masterVolume; masterVolume = 0; }
                else { masterVolume = preMuteMaster > 0 ? preMuteMaster : 50; }
                OnPropertyChanged(); OnPropertyChanged(nameof(MasterVolume));
            }
        }
        public bool AdaptiveDrift { get => adaptiveDrift; set { if (adaptiveDrift != value) { adaptiveDrift = value; OnPropertyChanged(); } } }
        public bool IsRunning { get => isRunning; set { if (isRunning != value) { isRunning = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanStart)); OnPropertyChanged(nameof(CanCalibrate)); OnPropertyChanged(nameof(PrimaryActionText)); } } }
        public bool IsPaused { get => isPaused; set { if (isPaused != value) { isPaused = value; OnPropertyChanged(); OnPropertyChanged(nameof(PauseActionText)); } } }
        public bool IsBusy { get => isBusy; set { if (isBusy != value) { isBusy = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanStart)); OnPropertyChanged(nameof(CanCalibrate)); } } }
        public bool CanStart => !IsBusy;
        public bool CanCalibrate => !IsBusy && !IsRunning;
        public string PrimaryActionText => IsRunning ? "Stop routing" : "Start routing";
        public string PauseActionText => IsPaused ? "Resume" : "Pause";
        public float CapturePeak { get => capturePeak; set { if (Math.Abs(capturePeak - value) > 0.001f) { capturePeak = value; OnPropertyChanged(); OnPropertyChanged(nameof(CapturePeakPercent)); } } }
        public int CapturePeakPercent => (int)Math.Min(100, Math.Round(CapturePeak * 100));
        public long CapturedFrames { get => capturedFrames; set { if (capturedFrames != value) { capturedFrames = value; OnPropertyChanged(); } } }
        public long NonzeroSamples { get => nonzeroSamples; set { if (nonzeroSamples != value) { nonzeroSamples = value; OnPropertyChanged(); } } }
        public long Discontinuities { get => discontinuities; set { if (discontinuities != value) { discontinuities = value; OnPropertyChanged(); } } }
        public string DiagnosticReport { get => diagnosticReport; set { if (diagnosticReport != value) { diagnosticReport = value; OnPropertyChanged(); } } }
        public string CalibrationReport { get => calibrationReport; set { if (calibrationReport != value) { calibrationReport = value; OnPropertyChanged(); } } }
        public string ProfileNameInput { get => profileNameInput; set { if (profileNameInput != value) { profileNameInput = value; OnPropertyChanged(); } } }
        public ThemePreference ThemePreference { get => themePreference; set { if (themePreference != value) { themePreference = value; OnPropertyChanged(); } } }
        public bool MinimizeToTrayOnClose { get => minimizeToTrayOnClose; set { if (minimizeToTrayOnClose != value) { minimizeToTrayOnClose = value; OnPropertyChanged(); } } }
        public bool GlobalHotkeysEnabled { get => globalHotkeysEnabled; set { if (globalHotkeysEnabled != value) { globalHotkeysEnabled = value; OnPropertyChanged(); } } }
        public string HotkeyConflictNote { get => hotkeyConflictNote; set { if (hotkeyConflictNote != value) { hotkeyConflictNote = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasHotkeyConflicts)); } } }
        public bool HasHotkeyConflicts => !String.IsNullOrEmpty(HotkeyConflictNote);
        public string InstalledVersion => "0.5.0";
        public bool AutoCheckUpdates { get => autoCheckUpdates; set { if (autoCheckUpdates != value) { autoCheckUpdates = value; OnPropertyChanged(); } } }
        public bool IncludePrereleaseUpdates { get => includePrereleaseUpdates; set { if (includePrereleaseUpdates != value) { includePrereleaseUpdates = value; OnPropertyChanged(); } } }
        public int UpdateTimeoutSeconds { get => updateTimeoutSeconds; set { int v = Math.Max(2, Math.Min(30, value)); if (updateTimeoutSeconds != v) { updateTimeoutSeconds = v; OnPropertyChanged(); } } }
        public bool IsCheckingUpdates { get => isCheckingUpdates; set { if (isCheckingUpdates != value) { isCheckingUpdates = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanCheckUpdates)); } } }
        public bool CanCheckUpdates => !IsCheckingUpdates;
        public bool UpdateAvailable { get => updateAvailable; set { if (updateAvailable != value) { updateAvailable = value; OnPropertyChanged(); } } }
        public bool CanDownloadVerifiedInstaller { get => canDownloadVerifiedInstaller; set { if (canDownloadVerifiedInstaller != value) { canDownloadVerifiedInstaller = value; OnPropertyChanged(); } } }
        public string AvailableVersion { get => availableVersion; set { if (availableVersion != value) { availableVersion = value; OnPropertyChanged(); } } }
        public string UpdateStatus { get => updateStatus; set { if (updateStatus != value) { updateStatus = value; OnPropertyChanged(); } } }
        public string UpdateReleaseNotes { get => updateReleaseNotes; set { if (updateReleaseNotes != value) { updateReleaseNotes = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasUpdateNotes)); } } }
        public bool HasUpdateNotes => !String.IsNullOrEmpty(UpdateReleaseNotes);
        public string UpdateReleaseUrl { get => updateReleaseUrl; set { if (updateReleaseUrl != value) { updateReleaseUrl = value; OnPropertyChanged(); } } }
        internal UpdateCheckResult LatestUpdateResult { get; set; }
        public OutputDeviceItem SelectedAudioDevice { get => selectedAudioDevice; set { if (selectedAudioDevice != value) { selectedAudioDevice = value; OnPropertyChanged(); } } }
        public bool HasSelectedOutputs
        {
            get
            {
                foreach (OutputDeviceItem item in ForwardableOutputs) if (item.Selected) return true;
                return false;
            }
        }

        internal void ApplySnapshot(EndpointSnapshot snapshot)
        {
            string resolved = ChosenSourceId ?? snapshot.DefaultIds[1];
            string prevAudioId = SelectedAudioDevice?.Id;

            SourceChoices.Clear();
            SourceChoices.Add(new ChoiceItem { Id = null, Name = "Follow Windows multimedia default" });
            foreach (EndpointInfo ep in snapshot.Endpoints)
            {
                if (ep.State == 1 || String.Equals(ep.Id, ChosenSourceId, StringComparison.OrdinalIgnoreCase))
                    SourceChoices.Add(new ChoiceItem { Id = ep.Id, Name = ep.Name + (ep.State == 1 ? "" : " (disconnected)") });
                if (String.Equals(ep.Id, resolved, StringComparison.OrdinalIgnoreCase))
                    ResolvedSourceName = ep.Name + (ChosenSourceId == null ? " (Windows default)" : "");
            }
            if (String.IsNullOrEmpty(resolved)) ResolvedSourceName = "No active default source";

            SyncSavedSettingsFromView();
            ForwardableOutputs.Clear();
            AllDevices.Clear();
            foreach (EndpointInfo ep in snapshot.Endpoints)
            {
                SavedOutput saved;
                if (!SavedSettings.TryGetValue(ep.Id, out saved))
                {
                    saved = new SavedOutput { Id = ep.Id };
                    SavedSettings[ep.Id] = saved;
                }
                if (ep.State != 1 && !saved.Selected) continue;
                bool isSrc = String.Equals(ep.Id, resolved, StringComparison.OrdinalIgnoreCase);
                OutputDeviceItem item = new OutputDeviceItem
                {
                    Id = ep.Id, Name = ep.Name, State = ep.State, Adapter = ep.Adapter ?? "Unknown adapter",
                    Enumerator = ep.Enumerator ?? "Windows", FormFactor = ep.FormFactor, IsSource = isSrc,
                    Selected = !isSrc && saved.Selected, Volume = saved.Volume, Muted = saved.Muted,
                    Delay = saved.Delay, EqLow = saved.EqLow, EqMid = saved.EqMid, EqHigh = saved.EqHigh,
                    StreamState = isSrc ? "Direct source" : "Idle"
                };
                AllDevices.Add(item);
                if (!isSrc) ForwardableOutputs.Add(item);
            }

            OutputDeviceItem match = null;
            foreach (OutputDeviceItem item in ForwardableOutputs)
                if (item.Id == prevAudioId) { match = item; break; }
            SelectedAudioDevice = match ?? (ForwardableOutputs.Count > 0 ? ForwardableOutputs[0] : null);
            OnPropertyChanged(nameof(HasSelectedOutputs));
        }

        internal void SyncSavedSettingsFromView()
        {
            foreach (OutputDeviceItem item in AllDevices)
            {
                SavedOutput saved;
                if (!SavedSettings.TryGetValue(item.Id, out saved)) { saved = new SavedOutput { Id = item.Id }; SavedSettings[item.Id] = saved; }
                if (!item.IsSource) saved.Selected = item.Selected;
                saved.Volume = item.Volume; saved.Muted = item.Muted; saved.Delay = item.Delay;
                saved.EqLow = item.EqLow; saved.EqMid = item.EqMid; saved.EqHigh = item.EqHigh;
            }
        }

        internal Profile BuildProfile(bool forRouting)
        {
            SyncSavedSettingsFromView();
            Profile profile = new Profile
            {
                Name = String.IsNullOrWhiteSpace(ProfileNameInput) ? "My outputs" : ProfileNameInput.Trim(),
                Source = ChosenSourceId,
                Master = Math.Max(0, Math.Min(100, MasterVolume)),
                Adaptive = AdaptiveDrift,
                ProcessId = ProcessId
            };
            foreach (SavedOutput saved in SavedSettings.Values)
            {
                bool include = !forRouting || saved.Selected;
                if (!include) continue;
                if (forRouting)
                {
                    OutputDeviceItem match = null;
                    foreach (OutputDeviceItem d in ForwardableOutputs) if (String.Equals(d.Id, saved.Id, StringComparison.OrdinalIgnoreCase)) { match = d; break; }
                    if (match == null) continue;
                }
                profile.Outputs.Add(new SavedOutput
                {
                    Id = saved.Id, Selected = saved.Selected,
                    Volume = Math.Max(0, Math.Min(100, saved.Volume)),
                    Muted = saved.Muted,
                    Delay = Math.Max(0, Math.Min(2000, saved.Delay)),
                    EqLow = Math.Max(-12, Math.Min(12, saved.EqLow)),
                    EqMid = Math.Max(-12, Math.Min(12, saved.EqMid)),
                    EqHigh = Math.Max(-12, Math.Min(12, saved.EqHigh))
                });
            }
            if (forRouting) WorkerHost.Configuration(profile);
            return profile;
        }

        private WorkerStatus lastStatus;
        internal void ApplyWorkerStatus(WorkerStatus status, bool formatDiagnostics)
        {
            if (status == null) return;
            lastStatus = status;
            CapturePeak = status.Peak;
            CapturedFrames = status.Captured;
            NonzeroSamples = status.Nonzero;
            Discontinuities = status.Discontinuities;
            StatusText = (IsPaused ? "Paused • " : "Live • ") + status.State + (String.IsNullOrEmpty(status.Error) ? "" : " • " + status.Error);
            StatusLevel = !String.IsNullOrEmpty(status.Error) ? "Warn" : IsPaused ? "Warn" : "Good";

            foreach (WorkerOutput wo in status.Outputs)
            {
                foreach (OutputDeviceItem item in AllDevices)
                {
                    if (String.Equals(item.Id, wo.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        item.StreamState = wo.State; item.StreamError = wo.Error; item.StreamFormat = wo.Format;
                        item.Queued = wo.Queued; item.Dropped = wo.Dropped; item.Starved = wo.Starved;
                        item.Restarts = wo.Restarts; item.ClockPpm = wo.ClockPpm; item.CorrectionPpm = wo.CorrectionPpm;
                    }
                }
            }
            if (formatDiagnostics) RebuildDiagnosticReport();
        }

        internal void RebuildDiagnosticReport()
        {
            if (lastStatus == null) return;
            StringBuilder diag = new StringBuilder();
            diag.AppendLine("API telemetry — does not prove audible output or acoustic synchronization.");
            diag.AppendLine("Source: " + lastStatus.Source);
            diag.AppendLine("Captured frames: " + lastStatus.Captured + " | nonzero: " + lastStatus.Nonzero + " | peak: " + lastStatus.Peak.ToString("F4") + " | discontinuities: " + lastStatus.Discontinuities);
            foreach (WorkerOutput wo in lastStatus.Outputs)
                diag.AppendLine(wo.Id + "\r\n  " + wo.State + " | " + wo.Format + " | queued " + wo.Queued + " | dropped " + wo.Dropped + " | starved " + wo.Starved + " | restarts " + wo.Restarts + " | correction " + wo.CorrectionPpm.ToString("F1") + " ppm | device/QPC " + wo.ClockPpm.ToString("F1") + " ppm" + (wo.Error == null ? "" : "\r\n  Error: " + wo.Error));
            DiagnosticReport = diag.ToString();
        }

        internal void RefreshProfileDisplay(List<Profile> profiles, EndpointSnapshot snapshot)
        {
            SavedProfiles.Clear();
            foreach (Profile p in profiles)
            {
                int selectedCount = 0;
                List<string> missing = new List<string>();
                foreach (SavedOutput so in p.Outputs)
                {
                    if (!so.Selected) continue;
                    selectedCount++;
                    EndpointInfo found = null;
                    if (snapshot != null) foreach (EndpointInfo ep in snapshot.Endpoints) if (String.Equals(ep.Id, so.Id, StringComparison.OrdinalIgnoreCase)) { found = ep; break; }
                    if (found == null || found.State != 1) missing.Add(found == null ? so.Id : found.Name + " (" + Endpoint.StateName(found.State) + ")");
                }
                SavedProfiles.Add(new ProfileDisplayItem
                {
                    Name = p.Name,
                    Summary = selectedCount + " output(s) • Master " + p.Master + "% • " + (p.Adaptive ? "Drift servo on" : "Drift servo off"),
                    UnavailableNote = missing.Count > 0 ? "Unavailable now: " + String.Join(", ", missing) : null,
                    SourceProfile = p
                });
            }
        }

        internal void LoadProfile(Profile profile)
        {
            ProfileNameInput = profile.Name;
            ChosenSourceId = profile.Source;
            MasterVolume = profile.Master;
            AdaptiveDrift = profile.Adaptive;
            ProcessId = 0;
            SavedSettings.Clear();
            foreach (SavedOutput so in profile.Outputs)
            {
                SavedSettings[so.Id] = new SavedOutput
                {
                    Id = so.Id, Selected = so.Selected, Volume = so.Volume, Muted = so.Muted,
                    Delay = so.Delay, EqLow = so.EqLow, EqMid = so.EqMid, EqHigh = so.EqHigh
                };
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        internal void Notify(string name) { OnPropertyChanged(name); }
        private void OnPropertyChanged([CallerMemberName] string name = null) { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name)); }
    }
}
