using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OmniAudio
{
    internal sealed class MainWindow : Form
    {
        private readonly EndpointManager manager = new EndpointManager();
        private readonly ComboBox source = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 290, AccessibleName = "Capture source" };
        private readonly ComboBox application = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, AccessibleName = "Application capture filter" };
        private readonly DataGridView grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AccessibleName = "Available audio outputs", BackgroundColor = Color.White, BorderStyle = BorderStyle.None };
        private readonly Button start = new Button { Text = "Start routing", AutoSize = true, AccessibleName = "Start routing" };
        private readonly Button pause = new Button { Text = "Pause", AutoSize = true, Enabled = false };
        private readonly Button stop = new Button { Text = "Stop", AutoSize = true, Enabled = false };
        private readonly NumericUpDown master = new NumericUpDown { Minimum = 0, Maximum = 100, Value = 50, Width = 65, AccessibleName = "Forwarded master volume percent" };
        private readonly NumericUpDown eqLow = new NumericUpDown { Minimum = -12, Maximum = 12, Value = 0, Width = 54, AccessibleName = "Selected output bass dB" };
        private readonly NumericUpDown eqMid = new NumericUpDown { Minimum = -12, Maximum = 12, Value = 0, Width = 54, AccessibleName = "Selected output mid dB" };
        private readonly NumericUpDown eqHigh = new NumericUpDown { Minimum = -12, Maximum = 12, Value = 0, Width = 54, AccessibleName = "Selected output treble dB" };
        private readonly Button calibrate = new Button { Text = "Calibrate delay", AutoSize = true, AccessibleName = "Calibrate acoustic delay" };
        private readonly CheckBox adaptive = new CheckBox { Text = "Compensate clock drift", Checked = true, AutoSize = true };
        private readonly CheckBox dark = new CheckBox { Text = "Dark theme", AutoSize = true };
        private readonly Label status = new Label { Text = "Ready • Check Route on one or more outputs, then click Start routing", AutoSize = true, Padding = new Padding(0, 5, 0, 5), AccessibleName = "Routing status" };
        private readonly Label sourceNote = new Label { Text = "The source remains directly audible. It is never forwarded to itself. Controls below affect forwarded audio only.", AutoSize = true, MaximumSize = new Size(1000, 0) };
        private readonly TextBox diagnostics = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 9), AccessibleName = "Live diagnostics" };
        private readonly ComboBox profiles = new ComboBox { Width = 220, AccessibleName = "Profile name", MaxLength = 60 };
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 500 };
        private readonly NotifyIcon tray = new NotifyIcon { Text = "OmniAudio • idle", Icon = SystemIcons.Application, Visible = false };
        private EventWaitHandle activateEvent;
        private RegisteredWaitHandle activateWait;
        private List<Profile> saved = new List<Profile>();
        private readonly Dictionary<string, SavedOutput> settings = new Dictionary<string, SavedOutput>(StringComparer.OrdinalIgnoreCase);
        private WorkerBridge bridge;
        private WorkerStatus lastStatus;
        private bool busy, paused, closing, allowClose, updating;
        private long endpointVersion = -1;
        private string chosenSource;
        private int processId;
        private readonly bool smoke;
        private int ticks;
        private sealed class Choice
        {
            internal string Id, Name;
            public override string ToString() { return Name; }
        }
        internal MainWindow(bool smoke)
        {
            this.smoke = smoke;
            Text = "OmniAudio"; MinimumSize = new Size(900, 650); Size = new Size(1120, 820);
            StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 10); BackColor = Color.FromArgb(245, 247, 249);
            Padding = new Padding(24); Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application;
            tray.Icon = Icon;
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 10 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 46, 36, 48, 48, 48 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.Controls.Add(new Label { Text = "OmniAudio", Font = new Font("Segoe UI Semibold", 23), AutoSize = true }, 0, 0);
            layout.Controls.Add(status, 0, 1);
            FlowLayoutPanel sourceRow = Row(); sourceRow.Controls.Add(LabelFor("Capture from", source)); sourceRow.Controls.Add(source);
            sourceRow.Controls.Add(LabelFor("Application", application)); sourceRow.Controls.Add(application);
            application.Items.Add(new Choice { Id = "0", Name = "All audio on source" }); application.SelectedIndex = 0;
            application.DropDown += delegate { RefreshApplications(); };
            application.SelectedIndexChanged += delegate
            {
                if (application.SelectedItem is Choice item) processId = Int32.Parse(item.Id);
                sourceNote.Text = processId == 0 ? "The source remains directly audible. It is never forwarded to itself. Controls below affect forwarded audio only." :
                    "App capture includes its process tree. Choose its original output above to exclude it; other directly used outputs can still duplicate audio.";
            };
            layout.Controls.Add(sourceRow, 0, 2); layout.Controls.Add(sourceNote, 0, 3);
            FlowLayoutPanel actions = Row(); actions.Controls.AddRange(new Control[] { start, pause, stop, LabelFor("Master %", master), master, adaptive, dark }); layout.Controls.Add(actions, 0, 4);
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Selected", HeaderText = "Route", FillWeight = 35, MinimumWidth = 58 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Device", HeaderText = "Output device", ReadOnly = true, FillWeight = 185, MinimumWidth = 180 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "State", HeaderText = "Connection", ReadOnly = true, FillWeight = 70, MinimumWidth = 86 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Volume", HeaderText = "Volume %", FillWeight = 58, MinimumWidth = 76 });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Muted", HeaderText = "Mute", FillWeight = 35, MinimumWidth = 54 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Delay", HeaderText = "Delay ms", FillWeight = 58, MinimumWidth = 76 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Engine", HeaderText = "Stream", ReadOnly = true, FillWeight = 105, MinimumWidth = 96 });
            grid.RowTemplate.Height = 34; grid.ColumnHeadersHeight = 42;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            layout.Controls.Add(grid, 0, 5);
            FlowLayoutPanel eqRow = Row();
            eqRow.Controls.AddRange(new Control[] { LabelFor("Selected EQ (dB)  Bass", eqLow), eqLow, LabelFor("Mid", eqMid), eqMid, LabelFor("Treble", eqHigh), eqHigh, calibrate });
            layout.Controls.Add(eqRow, 0, 6);
            FlowLayoutPanel profileRow = Row();
            Button save = new Button { Text = "Save profile", AutoSize = true };
            Button load = new Button { Text = "Load", AutoSize = true };
            Button delete = new Button { Text = "Delete", AutoSize = true };
            Button export = new Button { Text = "Export diagnostics", AutoSize = true };
            Button minimize = new Button { Text = "To tray", AutoSize = true };
            profileRow.Controls.AddRange(new Control[] { profiles, save, load, delete, export, minimize }); layout.Controls.Add(profileRow, 0, 7);
            layout.Controls.Add(diagnostics, 0, 8);
            layout.Controls.Add(new Label { Text = "Local processing • No recordings • Acoustic synchronization unmeasured unless calibrated", AutoSize = true, ForeColor = Color.DimGray }, 0, 9);
            Controls.Add(layout);
            source.SelectedIndexChanged += delegate { if (!updating) { chosenSource = (source.SelectedItem as Choice)?.Id; UpdateSourceRows(); } };
            grid.CurrentCellDirtyStateChanged += delegate { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValidating += ValidateCell;
            grid.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e) { if (!updating && e.RowIndex >= 0) ReadRow(grid.Rows[e.RowIndex]); };
            grid.DataError += delegate(object sender, DataGridViewDataErrorEventArgs e) { e.ThrowException = false; status.Text = "Enter volume 0–100 and delay 0–2000 ms."; };
            grid.SelectionChanged += delegate { SyncEqControls(); };
            eqLow.ValueChanged += delegate { ApplyEqControls(); };
            eqMid.ValueChanged += delegate { ApplyEqControls(); };
            eqHigh.ValueChanged += delegate { ApplyEqControls(); };
            calibrate.Click += async delegate { await RunCalibration(); };
            start.Click += async delegate { await StartRouting(); };
            stop.Click += async delegate { await StopRouting(); };
            pause.Click += delegate { paused = !paused; pause.Text = paused ? "Resume" : "Pause"; };
            dark.CheckedChanged += delegate { SetTheme(this, dark.Checked); };
            save.Click += delegate { Guard(SaveProfile); };
            load.Click += delegate { Guard(LoadProfile); };
            delete.Click += delegate { Guard(DeleteProfile); };
            export.Click += delegate { Guard(ExportDiagnostics); };
            minimize.Click += delegate { Hide(); };
            tray.DoubleClick += delegate { Show(); WindowState = FormWindowState.Normal; Activate(); };
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Open OmniAudio", null, delegate { Show(); Activate(); });
            menu.Items.Add("Pause / resume", null, delegate { if (bridge != null) { paused = !paused; pause.Text = paused ? "Resume" : "Pause"; } });
            menu.Items.Add("Stop routing", null, async delegate { await StopRouting(); });
            menu.Items.Add("Exit", null, delegate { Close(); }); tray.ContextMenuStrip = menu;
            timer.Tick += async delegate { await Tick(); };
            FormClosing += OnClosing;
            try { saved = ProfileStore.Read(ProfileStore.FilePath); RefreshProfiles(); }
            catch (Exception ex) { status.Text = "Profiles not loaded: " + ex.Message; }
            Shown += delegate
            {
                tray.Visible = true;
                timer.Start();
            };
            if (!smoke)
            {
                bool created;
                activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, DesktopProgram.ActivateEventName, out created);
                activateWait = ThreadPool.RegisterWaitForSingleObject(activateEvent, delegate
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        try { BeginInvoke(new Action(delegate { Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; TopMost = true; TopMost = false; BringToFront(); Activate(); })); }
                        catch (ObjectDisposedException) { }
                        catch (InvalidOperationException) { }
                    }
                }, null, -1, false);
            }
        }
        private static FlowLayoutPanel Row() { return new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 4, 0, 0) }; }
        private static Label LabelFor(string text, Control control) { return new Label { Text = text, AutoSize = true, Padding = new Padding(4, 6, 4, 0) }; }
        private void Guard(Action action) { try { action(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "OmniAudio", MessageBoxButtons.OK, MessageBoxIcon.Warning); } }
        private void ValidateCell(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.ColumnIndex != 3 && e.ColumnIndex != 5) return;
            int value; int maximum = e.ColumnIndex == 3 ? 100 : 2000;
            if (!Int32.TryParse(Convert.ToString(e.FormattedValue), out value))
            { e.Cancel = true; grid.Rows[e.RowIndex].ErrorText = "Enter 0–" + maximum; return; }
            grid.Rows[e.RowIndex].ErrorText = "";
            int clamped = Math.Max(0, Math.Min(maximum, value));
            if (clamped != value)
            {
                BeginInvoke(new Action(delegate
                {
                    if (e.RowIndex < grid.Rows.Count)
                    {
                        grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = clamped;
                        ReadRow(grid.Rows[e.RowIndex]);
                        status.Text = (e.ColumnIndex == 3 ? "Volume % clamped to " : "Delay ms clamped to ") + clamped;
                    }
                }));
            }
        }
        private void ReadRow(DataGridViewRow row)
        {
            SavedOutput output = settings[(string)row.Tag];
            output.Selected = Convert.ToBoolean(row.Cells[0].Value);
            int vol; if (Int32.TryParse(Convert.ToString(row.Cells[3].Value), out vol)) output.Volume = Math.Max(0, Math.Min(100, vol));
            output.Muted = Convert.ToBoolean(row.Cells[4].Value);
            int delay; if (Int32.TryParse(Convert.ToString(row.Cells[5].Value), out delay)) output.Delay = Math.Max(0, Math.Min(2000, delay));
        }
        private void RefreshEndpoints()
        {
            EndpointSnapshot snapshot = manager.Snapshot;
            if (snapshot.Version == endpointVersion || grid.IsCurrentCellInEditMode) return;
            endpointVersion = snapshot.Version; updating = true;
            try
            {
                source.Items.Clear(); source.Items.Add(new Choice { Name = "Follow Windows multimedia default", Id = null });
                foreach (EndpointInfo endpoint in snapshot.Endpoints)
                    if (endpoint.State == 1 || endpoint.Id == chosenSource) source.Items.Add(new Choice { Id = endpoint.Id, Name = endpoint.Name + (endpoint.State == 1 ? "" : " (disconnected)") });
                source.SelectedIndex = 0;
                for (int i = 1; i < source.Items.Count; i++) if (((Choice)source.Items[i]).Id == chosenSource) source.SelectedIndex = i;
                grid.Rows.Clear();
                foreach (EndpointInfo endpoint in snapshot.Endpoints)
                {
                    SavedOutput output;
                    if (!settings.TryGetValue(endpoint.Id, out output)) { output = new SavedOutput { Id = endpoint.Id }; settings.Add(endpoint.Id, output); }
                    if (endpoint.State != 1 && !output.Selected) continue;
                    int row = grid.Rows.Add(output.Selected, endpoint.Name, Endpoint.StateName(endpoint.State), output.Volume, output.Muted, output.Delay, "Idle");
                    grid.Rows[row].Tag = endpoint.Id;
                    grid.Rows[row].Cells[1].ToolTipText = endpoint.Id + "\n" + endpoint.Adapter + " / " + endpoint.Enumerator;
                }
                UpdateSourceRows();
            }
            finally { updating = false; }
        }
        private void UpdateSourceRows()
        {
            string resolved = chosenSource ?? manager.Snapshot.DefaultIds[1];
            foreach (DataGridViewRow row in grid.Rows)
            {
                bool isSource = String.Equals((string)row.Tag, resolved, StringComparison.OrdinalIgnoreCase);
                row.Cells[0].ReadOnly = isSource;
                row.Cells[3].ReadOnly = isSource;
                row.Cells[4].ReadOnly = isSource;
                row.Cells[5].ReadOnly = isSource;
                string tip = isSource ? "Direct source plays directly through Windows and is never muted or altered by OmniAudio." : "";
                row.Cells[0].ToolTipText = tip; row.Cells[3].ToolTipText = tip; row.Cells[4].ToolTipText = tip; row.Cells[5].ToolTipText = tip;
                row.Cells[6].Value = isSource ? "Direct source (unmodified)" : "Idle";
                row.DefaultCellStyle.ForeColor = isSource ? (dark.Checked ? Color.Silver : Color.DimGray) : (dark.Checked ? Color.WhiteSmoke : Color.FromArgb(30, 40, 50));
            }
        }
        private SavedOutput SelectedRowOutput()
        {
            if (grid.CurrentRow == null || grid.CurrentRow.Tag == null) return null;
            SavedOutput output;
            return settings.TryGetValue((string)grid.CurrentRow.Tag, out output) ? output : null;
        }
        private void SyncEqControls()
        {
            SavedOutput output = SelectedRowOutput();
            string resolved = chosenSource ?? manager.Snapshot.DefaultIds[1];
            bool editable = output != null && !String.Equals(output.Id, resolved, StringComparison.OrdinalIgnoreCase);
            updating = true;
            try
            {
                eqLow.Enabled = editable; eqMid.Enabled = editable; eqHigh.Enabled = editable;
                eqLow.Value = output == null ? 0 : output.EqLow;
                eqMid.Value = output == null ? 0 : output.EqMid;
                eqHigh.Value = output == null ? 0 : output.EqHigh;
            }
            finally { updating = false; }
        }
        private void ApplyEqControls()
        {
            if (updating) return;
            SavedOutput output = SelectedRowOutput();
            if (output == null) return;
            output.EqLow = (int)eqLow.Value; output.EqMid = (int)eqMid.Value; output.EqHigh = (int)eqHigh.Value;
        }
        private async Task RunCalibration()
        {
            if (busy || bridge != null) { status.Text = "Stop live routing before running acoustic delay calibration."; return; }
            List<string> ids = new List<string>();
            string resolved = chosenSource ?? manager.Snapshot.DefaultIds[1];
            if (!String.IsNullOrEmpty(resolved)) ids.Add(resolved);
            foreach (SavedOutput output in settings.Values)
                if (output.Selected && !ids.Contains(output.Id)) ids.Add(output.Id);
            if (ids.Count < 2) { status.Text = "Check at least one forwarded output (with an active source) to calibrate."; return; }
            busy = true; calibrate.Enabled = false; start.Enabled = false;
            status.Text = "Calibrating acoustic delay via default microphone (keep quiet)…";
            try
            {
                List<CalibrationMeasurement> results = await Task.Run(() => AcousticCalibration.Measure(ids.ToArray()));
                StringBuilder report = new StringBuilder();
                report.AppendLine("Acoustic chirp calibration (250 ms, -34 dBFS, default microphone):");
                int applied = 0;
                foreach (CalibrationMeasurement item in results)
                {
                    report.AppendLine("  " + item.EndpointId + ": arrival=" + item.ArrivalMs.ToString("F1") + " ms, SNR=" + item.Snr.ToString("F2") + ", delay=" + item.RecommendedDelayMs + " ms (" + item.Note + ")");
                    if (item.Reliable && !String.Equals(item.EndpointId, resolved, StringComparison.OrdinalIgnoreCase) && settings.ContainsKey(item.EndpointId))
                    {
                        settings[item.EndpointId].Delay = item.RecommendedDelayMs;
                        applied++;
                    }
                }
                diagnostics.Text = report.ToString();
                endpointVersion = -1; RefreshEndpoints();
                status.Text = applied > 0 ? "Calibration complete • Applied delay to " + applied + " output(s)" : "Calibration inconclusive (low SNR or unavailable microphone)";
            }
            catch (Exception ex) { status.Text = "Calibration failed: " + ex.Message; }
            finally { busy = false; calibrate.Enabled = true; start.Enabled = true; }
        }
        private Profile CurrentProfile()
        {
            Profile profile = new Profile { Name = String.IsNullOrWhiteSpace(profiles.Text) ? "My outputs" : profiles.Text, Source = chosenSource, Master = (int)master.Value, Adaptive = adaptive.Checked, ProcessId = processId };
            foreach (SavedOutput output in settings.Values)
                profile.Outputs.Add(new SavedOutput { Id = output.Id, Selected = output.Selected, Volume = output.Volume, Muted = output.Muted, Delay = output.Delay, EqLow = output.EqLow, EqMid = output.EqMid, EqHigh = output.EqHigh });
            return profile;
        }
        private Profile RoutingProfile()
        {
            Profile profile = CurrentProfile(); string resolved = chosenSource ?? manager.Snapshot.DefaultIds[1];
            profile.Master = Math.Max(0, Math.Min(100, profile.Master));
            foreach (SavedOutput output in profile.Outputs)
            {
                output.Volume = Math.Max(0, Math.Min(100, output.Volume));
                output.Delay = Math.Max(0, Math.Min(2000, output.Delay));
                output.EqLow = Math.Max(-12, Math.Min(12, output.EqLow));
                output.EqMid = Math.Max(-12, Math.Min(12, output.EqMid));
                output.EqHigh = Math.Max(-12, Math.Min(12, output.EqHigh));
                if (String.Equals(output.Id, resolved, StringComparison.OrdinalIgnoreCase)) output.Selected = false;
            }
            WorkerHost.Configuration(profile); return profile;
        }
        private async Task StartRouting()
        {
            if (busy || bridge != null) return;
            busy = true;
            try
            {
                grid.EndEdit(); Profile profile = RoutingProfile();
                bridge = new WorkerBridge(); await bridge.Connect();
                lastStatus = await bridge.Exchange(new WorkerRequest { Profile = profile, ProcessId = processId });
                start.Enabled = false; stop.Enabled = true; pause.Enabled = true; status.Text = "Starting live routing…";
            }
            catch (ArgumentException) { bridge?.Dispose(); bridge = null; status.Text = "Check at least one Route box (other than Direct source) before starting."; }
            catch (Exception ex) { bridge?.Dispose(); bridge = null; status.Text = "Start failed: " + ex.Message; }
            finally { busy = false; }
        }
        private async Task StopRouting()
        {
            if (busy || bridge == null) return;
            busy = true;
            try { await bridge.Exchange(new WorkerRequest { Stop = true }); status.Text = "Stopped • Audio resources released"; }
            catch (Exception ex) { status.Text = "Worker terminated; graceful cleanup unconfirmed: " + ex.Message; }
            finally { bridge.Dispose(); bridge = null; paused = false; pause.Text = "Pause"; pause.Enabled = false; stop.Enabled = false; start.Enabled = true; busy = false; tray.Text = "OmniAudio • idle"; }
        }
        private async Task Tick()
        {
            if (busy || closing) return;
            RefreshEndpoints(); ticks++;
            if (smoke && ticks >= 4) { Close(); return; }
            if (bridge == null) return;
            busy = true;
            try
            {
                Profile profile;
                try { profile = RoutingProfile(); }
                catch (ArgumentException)
                {
                    await bridge.Exchange(new WorkerRequest { Stop = true }); bridge.Dispose(); bridge = null;
                    status.Text = "Stopped • No forwarded output selected"; start.Enabled = true; stop.Enabled = false; pause.Enabled = false; return;
                }
                lastStatus = await bridge.Exchange(new WorkerRequest { Profile = profile, Paused = paused, ProcessId = processId });
                status.Text = (paused ? "Paused • " : "Live • ") + lastStatus.State + (lastStatus.Error == null ? "" : " • " + lastStatus.Error);
                tray.Text = paused ? "OmniAudio • paused" : "OmniAudio • routing";
                foreach (DataGridViewRow row in grid.Rows)
                {
                    WorkerOutput output = lastStatus.Outputs.Find(item => item.Id == (string)row.Tag);
                    if (output != null) { row.Cells[6].Value = output.State; row.Cells[6].ToolTipText = output.Error ?? output.Format; }
                }
                diagnostics.Text = DiagnosticText();
            }
            catch (Exception ex)
            {
                status.Text = "Routing stopped: " + ex.Message;
                bridge?.Dispose(); bridge = null; start.Enabled = true; stop.Enabled = false; pause.Enabled = false;
            }
            finally { busy = false; }
        }
        private string DiagnosticText()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("API telemetry — does not prove audible output or acoustic synchronization.");
            if (lastStatus == null) return text.ToString();
            text.AppendLine("Source: " + lastStatus.Source);
            text.AppendLine("Captured frames: " + lastStatus.Captured + " | nonzero samples: " + lastStatus.Nonzero + " | peak: " + lastStatus.Peak.ToString("F4") + " | discontinuities: " + lastStatus.Discontinuities);
            foreach (WorkerOutput output in lastStatus.Outputs)
                text.AppendLine(output.Id + "\r\n  " + output.State + "; queued " + output.Queued + "; dropped " + output.Dropped + "; starved " + output.Starved + "; restarts " + output.Restarts + "; correction " + output.CorrectionPpm.ToString("F1") + " ppm; device/QPC " + output.ClockPpm.ToString("F1") + " ppm" + (output.Error == null ? "" : "\r\n  " + output.Error));
            return text.ToString();
        }
        private void RefreshProfiles() { string name = profiles.Text; profiles.Items.Clear(); foreach (Profile profile in saved) profiles.Items.Add(profile.Name); profiles.Text = name; }
        private void RefreshApplications()
        {
            int selected = processId;
            application.Items.Clear(); application.Items.Add(new Choice { Id = "0", Name = "All audio on source" });
            foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (process.Id != Environment.ProcessId && process.MainWindowHandle != IntPtr.Zero && process.ProcessName != "OmniAudio.Desktop")
                            application.Items.Add(new Choice { Id = process.Id.ToString(), Name = process.ProcessName + " (" + process.Id + ")" });
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
            }
            application.SelectedIndex = 0;
            for (int i = 1; i < application.Items.Count; i++) if (((Choice)application.Items[i]).Id == selected.ToString()) application.SelectedIndex = i;
        }
        private void SaveProfile()
        {
            grid.EndEdit(); Profile profile = CurrentProfile(); profile.Validate();
            saved.RemoveAll(item => item.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase)); saved.Add(profile);
            ProfileStore.Save(ProfileStore.FilePath, saved); RefreshProfiles(); status.Text = "Profile saved locally";
        }
        private void LoadProfile()
        {
            Profile profile = saved.Find(item => item.Name == profiles.Text) ?? throw new InvalidOperationException("Select a saved profile");
            chosenSource = profile.Source; master.Value = profile.Master; adaptive.Checked = profile.Adaptive;
            application.SelectedIndex = 0;
            settings.Clear(); foreach (SavedOutput output in profile.Outputs) settings.Add(output.Id, new SavedOutput { Id = output.Id, Selected = output.Selected, Volume = output.Volume, Muted = output.Muted, Delay = output.Delay, EqLow = output.EqLow, EqMid = output.EqMid, EqHigh = output.EqHigh });
            endpointVersion = -1; RefreshEndpoints(); status.Text = "Profile loaded • Routing changes apply if running";
        }
        private void DeleteProfile() { saved.RemoveAll(item => item.Name == profiles.Text); ProfileStore.Save(ProfileStore.FilePath, saved); profiles.Text = ""; RefreshProfiles(); }
        private void ExportDiagnostics()
        {
            using (SaveFileDialog dialog = new SaveFileDialog { Filter = "Text report|*.txt", FileName = "OmniAudio-diagnostics.txt" })
                if (dialog.ShowDialog(this) == DialogResult.OK) File.WriteAllText(dialog.FileName, "UTC " + DateTime.UtcNow.ToString("O") + "\r\n" + DiagnosticText());
        }
        private void SetTheme(Control control, bool isDark)
        {
            Color bg = isDark ? Color.FromArgb(30, 34, 40) : Color.FromArgb(245, 247, 249);
            Color fg = isDark ? Color.WhiteSmoke : Color.FromArgb(30, 40, 50);
            Color surface = isDark ? Color.FromArgb(42, 47, 56) : Color.White;
            control.BackColor = bg;
            control.ForeColor = fg;
            if (control is Button btn)
            {
                btn.FlatStyle = isDark ? FlatStyle.Flat : FlatStyle.Standard;
                if (isDark) { btn.BackColor = surface; btn.FlatAppearance.BorderColor = Color.FromArgb(75, 84, 98); }
                else btn.UseVisualStyleBackColor = true;
            }
            else if (control is TextBox || control is NumericUpDown || control is ComboBox)
            {
                control.BackColor = surface;
                control.ForeColor = fg;
                if (control is ComboBox cb && cb.DropDownStyle == ComboBoxStyle.DropDownList)
                    cb.FlatStyle = isDark ? FlatStyle.Flat : FlatStyle.Standard;
            }
            else if (control is DataGridView view)
            {
                view.BackgroundColor = bg;
                view.GridColor = isDark ? Color.FromArgb(62, 68, 79) : SystemColors.ControlDark;
                view.DefaultCellStyle.BackColor = bg; view.DefaultCellStyle.ForeColor = fg;
                view.DefaultCellStyle.SelectionBackColor = isDark ? Color.FromArgb(45, 98, 168) : SystemColors.Highlight;
                view.DefaultCellStyle.SelectionForeColor = Color.White;
                view.EnableHeadersVisualStyles = !isDark;
                view.ColumnHeadersDefaultCellStyle.BackColor = surface; view.ColumnHeadersDefaultCellStyle.ForeColor = fg;
            }
            foreach (Control child in control.Controls) SetTheme(child, isDark);
            if (control == this) UpdateSourceRows();
        }
        private async void OnClosing(object sender, FormClosingEventArgs e)
        {
            if (allowClose) return;
            e.Cancel = true;
            if (closing) return;
            closing = true; timer.Stop();
            if (activateWait != null) { activateWait.Unregister(null); activateWait = null; }
            if (activateEvent != null) { activateEvent.Dispose(); activateEvent = null; }
            while (busy) await Task.Delay(100);
            await StopRouting();
            try { await Task.Run(() => manager.Dispose()); }
            catch (Exception ex) { status.Text = "Endpoint cleanup: " + ex.Message; }
            tray.Visible = false; tray.Dispose(); timer.Dispose(); allowClose = true; Close();
        }
    }
}
