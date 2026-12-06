using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using NINA.Core.Utility;
using APCCModelManagerV2.Models;
using APCCModelManagerV2.Services;
using Forms = System.Windows.Forms;
using Notification = NINA.Core.Utility.Notification.Notification;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace APCCModelManagerV2.ViewModels
{
    /// <summary>
    /// The plugin options page's model-database panel, extended-criteria pickers, buttons and
    /// Test Match. The settings themselves are bound straight to the plugin's properties.
    /// </summary>
    public class OptionsPageViewModel : BaseINPC
    {
        private readonly APCCModelManagerV2Plugin _plugin;
        private DispatcherTimer _statusTimer;
        private DateTime _pickersBuiltFrom = DateTime.MinValue;

        public OptionsPageViewModel(APCCModelManagerV2Plugin plugin)
        {
            _plugin = plugin;

            AppmVersionPicker = new ValuePicker(v => _plugin.RequiredAppmVersion = v);
            MountTypePicker = new ValuePicker(v => _plugin.RequiredMountType = v);
            MountFirmwarePicker = new ValuePicker(v => _plugin.RequiredMountFirmware = v);
            UserNamePicker = new ValuePicker(v => _plugin.RequiredUserName = v);
            SiteLocationPicker = new ValuePicker(v => _plugin.RequiredSiteLocation = v);
            TelescopeDescPicker = new ValuePicker(v => _plugin.RequiredTelescopeDesc = v);
            SiteLatitudePicker = new ValuePicker(v => { if (double.TryParse(v, out double lat)) _plugin.RequiredSiteLatitude = lat; });
            SiteElevationPicker = new ValuePicker(v => { if (double.TryParse(v, out double elev)) _plugin.RequiredSiteElevation = elev; });

            BrowseModelFolderCommand = new RelayCommand(BrowseModelFolder);
            BrowseDefaultAllSkyCommand = new RelayCommand(BrowseDefaultAllSky);
            RefreshDatabaseCommand = new AsyncRelayCommand(RefreshDatabaseAsync);
            TestMatchCommand = new RelayCommand(TestMatch);
        }

        private static ModelDatabase Database => APCCModelManagerV2Plugin.Database;

        #region Page lifetime

        /// <summary>Called when the options page is shown: fills the panel and starts the 1 s status timer.</summary>
        public void Start()
        {
            UpdateStatus();
            if (_statusTimer == null)
            {
                _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _statusTimer.Tick += StatusTimer_Tick;
                _statusTimer.Start();
            }
        }

        /// <summary>Called when the options page is closed.</summary>
        public void Stop()
        {
            if (_statusTimer != null)
            {
                _statusTimer.Stop();
                _statusTimer.Tick -= StatusTimer_Tick;
                _statusTimer = null;
            }
        }

        private void StatusTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                UpdateStatus();
            }
            catch (Exception ex)
            {
                Logger.Debug($"APCCModelManagerV2: Error updating options status: {ex.Message}");
            }
        }

        #endregion

        #region Database status

        private string _databaseStatus = "Initializing...";
        public string DatabaseStatus { get => _databaseStatus; private set { _databaseStatus = value; RaisePropertyChanged(); } }

        private Brush _databaseStatusBrush = Brushes.LightGreen;
        public Brush DatabaseStatusBrush { get => _databaseStatusBrush; private set { _databaseStatusBrush = value; RaisePropertyChanged(); } }

        private string _scanTime = string.Empty;
        public string ScanTime { get => _scanTime; private set { _scanTime = value; RaisePropertyChanged(); } }

        private string _monitorStatus = "Monitoring folder for changes...";
        public string MonitorStatus { get => _monitorStatus; private set { _monitorStatus = value; RaisePropertyChanged(); } }

        private Brush _monitorStatusBrush = Brushes.LightBlue;
        public Brush MonitorStatusBrush { get => _monitorStatusBrush; private set { _monitorStatusBrush = value; RaisePropertyChanged(); } }

        private string _countdown = "--";
        public string Countdown { get => _countdown; private set { _countdown = value; RaisePropertyChanged(); } }

        private string _lastCheck = string.Empty;
        public string LastCheck { get => _lastCheck; private set { _lastCheck = value; RaisePropertyChanged(); } }

        private void UpdateStatus()
        {
            var db = Database;
            if (db == null)
            {
                DatabaseStatus = "Database not initialized";
                DatabaseStatusBrush = Brushes.Red;
                return;
            }

            if (db.LastScanTime == DateTime.MinValue)
            {
                DatabaseStatus = "Database not yet scanned - click 'Refresh Now'";
                DatabaseStatusBrush = Brushes.Orange;
                ScanTime = string.Empty;
            }
            else
            {
                DatabaseStatus = $"Models loaded: {db.Count} (from {db.FilesScanned} files scanned)";
                DatabaseStatusBrush = db.Count > 0 ? Brushes.LightGreen : Brushes.Orange;
                ScanTime = $"Last scan: {db.LastScanTime:yyyy-MM-dd HH:mm:ss}";
            }

            string autoStatus = db.LastAutoScanStatus;
            if (string.IsNullOrEmpty(autoStatus))
            {
                MonitorStatus = "Monitoring folder for changes...";
                MonitorStatusBrush = Brushes.LightBlue;
            }
            else if (autoStatus.StartsWith("Error"))
            {
                MonitorStatus = autoStatus;
                MonitorStatusBrush = Brushes.Orange;
            }
            else if (autoStatus.StartsWith("Auto-refresh"))
            {
                MonitorStatus = autoStatus;
                MonitorStatusBrush = Brushes.LightGreen;
            }
            else
            {
                MonitorStatus = autoStatus == "No changes detected" ? "Monitoring (no changes)" : autoStatus;
                MonitorStatusBrush = Brushes.Gray;
            }

            int interval = Properties.Settings.Default.PollingIntervalSeconds;
            DateTime lastAutoScan = db.LastAutoScanTime;
            if (lastAutoScan > DateTime.MinValue)
            {
                int secondsUntilNext = Math.Max(0, interval - (int)(DateTime.Now - lastAutoScan).TotalSeconds);
                Countdown = $"{secondsUntilNext}s";
                LastCheck = $"Last check: {lastAutoScan:HH:mm:ss}";
            }
            else
            {
                Countdown = $"~{interval}s";
                LastCheck = "Last check: Not yet checked";
            }

            // Rebuild the pickers whenever the database has been rescanned
            if (db.LastScanTime != _pickersBuiltFrom)
            {
                _pickersBuiltFrom = db.LastScanTime;
                RefreshPickers(db);
            }
        }

        #endregion

        #region Extended criteria pickers

        public ValuePicker AppmVersionPicker { get; }
        public ValuePicker MountTypePicker { get; }
        public ValuePicker MountFirmwarePicker { get; }
        public ValuePicker UserNamePicker { get; }
        public ValuePicker SiteLocationPicker { get; }
        public ValuePicker TelescopeDescPicker { get; }
        public ValuePicker SiteLatitudePicker { get; }
        public ValuePicker SiteElevationPicker { get; }

        private void RefreshPickers(ModelDatabase db)
        {
            AppmVersionPicker.SetValues(db.UniqueAppmVersions);
            MountTypePicker.SetValues(db.UniqueMountTypes);
            MountFirmwarePicker.SetValues(db.UniqueMountFirmwares);
            UserNamePicker.SetValues(db.UniqueUserNames);
            SiteLocationPicker.SetValues(db.UniqueSiteLocations);
            TelescopeDescPicker.SetValues(db.UniqueTelescopeDescs);
            SiteLatitudePicker.SetValues(db.UniqueSiteLatitudes.OrderBy(x => x).Select(x => x.ToString("F4")), sort: false);
            SiteElevationPicker.SetValues(db.UniqueSiteElevations.OrderBy(x => x).Select(x => x.ToString("F1")), sort: false);
        }

        #endregion

        #region Buttons

        public ICommand BrowseModelFolderCommand { get; }
        public ICommand BrowseDefaultAllSkyCommand { get; }
        public ICommand RefreshDatabaseCommand { get; }
        public ICommand TestMatchCommand { get; }

        private void BrowseModelFolder()
        {
            try
            {
                using var dialog = new Forms.FolderBrowserDialog
                {
                    Description = "Select the folder containing your pointing model (.pnt) files",
                    ShowNewFolderButton = false
                };

                string currentPath = _plugin.ModelBasePath;
                if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath))
                    dialog.SelectedPath = currentPath;

                if (dialog.ShowDialog() == Forms.DialogResult.OK)
                {
                    // Through the plugin property, so the box updates and the refresh prompt appears
                    _plugin.ModelBasePath = dialog.SelectedPath;
                    Logger.Info($"APCCModelManagerV2: Model base path set to {dialog.SelectedPath}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APCCModelManagerV2: Error selecting model folder: {ex.Message}");
                Notification.ShowError($"Error selecting folder: {ex.Message}");
            }
        }

        private void BrowseDefaultAllSky()
        {
            try
            {
                string file = EditorActions.PickModelFile("Select Default All-Sky Model");
                if (file != null)
                {
                    _plugin.DefaultAllSkyModel = file;
                    Logger.Info($"APCCModelManagerV2: Default all-sky model set to {file}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APCCModelManagerV2: Error selecting default model: {ex.Message}");
                Notification.ShowError($"Error selecting model: {ex.Message}");
            }
        }

        /// <summary>"Refresh Now" and "Refresh Lists": rescans the model folder off the UI thread.</summary>
        private async Task RefreshDatabaseAsync()
        {
            var db = Database;
            string basePath = _plugin.ModelBasePath;
            if (db == null)
            {
                Notification.ShowError("Model database not initialized");
                return;
            }
            if (string.IsNullOrEmpty(basePath) || !Directory.Exists(basePath))
            {
                Notification.ShowWarning("The model folder is not set or does not exist");
                return;
            }

            try
            {
                DatabaseStatus = "Scanning...";
                int expirationDays = _plugin.ModelExpirationDays;
                await Task.Run(() => db.RefreshDatabase(basePath, expirationDays));
                Logger.Info($"APCCModelManagerV2: Model database refreshed: {db.FilesScanned} files scanned, {db.Count} models loaded");
            }
            catch (Exception ex)
            {
                Logger.Error($"APCCModelManagerV2: Error refreshing model database: {ex.Message}");
                Notification.ShowError($"Error refreshing model database: {ex.Message}");
            }
            finally
            {
                _pickersBuiltFrom = DateTime.MinValue;
                UpdateStatus();
            }
        }

        #endregion

        #region Test Match

        private string _testDeclinationText = "0";
        public string TestDeclinationText { get => _testDeclinationText; set { _testDeclinationText = value; RaisePropertyChanged(); } }

        private bool _verboseTest;
        public bool VerboseTest { get => _verboseTest; set { _verboseTest = value; RaisePropertyChanged(); } }

        private string _testResults = "Click 'Test Match' to run the algorithm...";
        public string TestResults { get => _testResults; private set { _testResults = value; RaisePropertyChanged(); } }

        private void TestMatch()
        {
            try
            {
                TestResults = MatchReport.Build(Database?.Models, ModelSelection.CriteriaFromSettings(), TestDeclinationText, VerboseTest);
                Logger.Info($"APCCModelManagerV2: Test match run for Dec '{TestDeclinationText}'");
            }
            catch (Exception ex)
            {
                Logger.Error($"APCCModelManagerV2: Error in test match: {ex.Message}");
                TestResults = $"ERROR: {ex.GetType().Name}\nMessage: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
            }
        }

        #endregion
    }

    /// <summary>
    /// A "(Select)" drop-down of values found in the model files. Picking one copies it into
    /// the matching setting, then the drop-down shows "(Select)" again.
    /// </summary>
    public class ValuePicker : BaseINPC
    {
        public const string Prompt = "(Select)";
        private readonly Action<string> _apply;

        public ValuePicker(Action<string> apply)
        {
            _apply = apply;
        }

        private IReadOnlyList<string> _items = new[] { Prompt };
        public IReadOnlyList<string> Items { get => _items; private set { _items = value; RaisePropertyChanged(); } }

        public void SetValues(IEnumerable<string> values, bool sort = true)
        {
            var list = (values ?? Enumerable.Empty<string>()).Where(v => !string.IsNullOrEmpty(v));
            if (sort)
                list = list.OrderBy(v => v);
            Items = new[] { Prompt }.Concat(list).ToList();
        }

        public string Selected
        {
            get => Prompt;
            set
            {
                if (string.IsNullOrEmpty(value) || value == Prompt)
                    return;

                _apply(value);
                // Put "(Select)" back once WPF has finished this selection change
                Application.Current?.Dispatcher.BeginInvoke(new Action(() => RaisePropertyChanged(nameof(Selected))));
            }
        }
    }
}
