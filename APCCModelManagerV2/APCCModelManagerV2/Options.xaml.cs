using System;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;
using Microsoft.Win32;
using NINA.Core.Utility;
using APCCModelManagerV2.Models;
using Forms = System.Windows.Forms;

namespace APCCModelManagerV2
{
    [Export(typeof(ResourceDictionary))]
    public partial class Options : ResourceDictionary
    {
        private DispatcherTimer _uiUpdateTimer;
        private DependencyObject _cachedRoot;

        public Options()
        {
            InitializeComponent();
        }

        private void DatabaseSection_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var groupBox = sender as GroupBox;
                if (groupBox == null) return;

                _cachedRoot = FindVisualRoot(groupBox);
                
                // Initialize the status display with current database info
                UpdateStatusFromDatabase(_cachedRoot);
                
                // Populate the extended criteria ComboBoxes
                PopulateExtendedCriteriaComboBoxes(_cachedRoot);
                
                // Start a timer to update the countdown every second
                if (_uiUpdateTimer == null)
                {
                    _uiUpdateTimer = new DispatcherTimer();
                    _uiUpdateTimer.Interval = TimeSpan.FromSeconds(1);
                    _uiUpdateTimer.Tick += UiUpdateTimer_Tick;
                    _uiUpdateTimer.Start();
                    Logger.Debug("APCCModelManagerV2: UI update timer started");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in DatabaseSection_Loaded: {ex.Message}");
            }
        }

        /// <summary>
        /// Stops the 1-second status timer when the options page is closed, so it does not keep
        /// running against a detached visual tree.
        /// </summary>
        private void DatabaseSection_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_uiUpdateTimer != null)
            {
                _uiUpdateTimer.Stop();
                _uiUpdateTimer.Tick -= UiUpdateTimer_Tick;
                _uiUpdateTimer = null;
                Logger.Debug("APCCModelManagerV2: UI update timer stopped");
            }
            _cachedRoot = null;
        }

        private void PopulateExtendedCriteriaComboBoxes(DependencyObject root)
        {
            if (root == null) return;

            var database = APCCModelManagerV2Plugin.Database;
            if (database == null) return;

            try
            {
                // APPM Version
                var appmVersionCombo = FindVisualChild<ComboBox>(root, "AppmVersionCombo");
                if (appmVersionCombo != null)
                {
                    appmVersionCombo.Items.Clear();
                    appmVersionCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueAppmVersions.OrderBy(x => x))
                        appmVersionCombo.Items.Add(v);
                    appmVersionCombo.SelectedIndex = 0;
                }

                // Mount Type
                var mountTypeCombo = FindVisualChild<ComboBox>(root, "MountTypeCombo");
                if (mountTypeCombo != null)
                {
                    mountTypeCombo.Items.Clear();
                    mountTypeCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueMountTypes.OrderBy(x => x))
                        mountTypeCombo.Items.Add(v);
                    mountTypeCombo.SelectedIndex = 0;
                }

                // Mount Firmware
                var mountFirmwareCombo = FindVisualChild<ComboBox>(root, "MountFirmwareCombo");
                if (mountFirmwareCombo != null)
                {
                    mountFirmwareCombo.Items.Clear();
                    mountFirmwareCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueMountFirmwares.OrderBy(x => x))
                        mountFirmwareCombo.Items.Add(v);
                    mountFirmwareCombo.SelectedIndex = 0;
                }

                // User Name
                var userNameCombo = FindVisualChild<ComboBox>(root, "UserNameCombo");
                if (userNameCombo != null)
                {
                    userNameCombo.Items.Clear();
                    userNameCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueUserNames.OrderBy(x => x))
                        userNameCombo.Items.Add(v);
                    userNameCombo.SelectedIndex = 0;
                }

                // Site Location
                var siteLocationCombo = FindVisualChild<ComboBox>(root, "SiteLocationCombo");
                if (siteLocationCombo != null)
                {
                    siteLocationCombo.Items.Clear();
                    siteLocationCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueSiteLocations.OrderBy(x => x))
                        siteLocationCombo.Items.Add(v);
                    siteLocationCombo.SelectedIndex = 0;
                }

                // Telescope Description
                var telescopeDescCombo = FindVisualChild<ComboBox>(root, "TelescopeDescCombo");
                if (telescopeDescCombo != null)
                {
                    telescopeDescCombo.Items.Clear();
                    telescopeDescCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueTelescopeDescs.OrderBy(x => x))
                        telescopeDescCombo.Items.Add(v);
                    telescopeDescCombo.SelectedIndex = 0;
                }

                // Site Latitude
                var siteLatitudeCombo = FindVisualChild<ComboBox>(root, "SiteLatitudeCombo");
                if (siteLatitudeCombo != null)
                {
                    siteLatitudeCombo.Items.Clear();
                    siteLatitudeCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueSiteLatitudes.OrderBy(x => x))
                        siteLatitudeCombo.Items.Add(v.ToString("F4"));
                    siteLatitudeCombo.SelectedIndex = 0;
                }

                // Site Elevation
                var siteElevationCombo = FindVisualChild<ComboBox>(root, "SiteElevationCombo");
                if (siteElevationCombo != null)
                {
                    siteElevationCombo.Items.Clear();
                    siteElevationCombo.Items.Add("(Select)");
                    foreach (var v in database.UniqueSiteElevations.OrderBy(x => x))
                        siteElevationCombo.Items.Add(v.ToString("F1"));
                    siteElevationCombo.SelectedIndex = 0;
                }

                Logger.Debug("APCCModelManagerV2: Extended criteria ComboBoxes populated");
            }
            catch (Exception ex)
            {
                Logger.Warning($"Error populating extended criteria ComboBoxes: {ex.Message}");
            }
        }

        // ComboBox selection changed handlers - copy value to field and reset dropdown
        private void AppmVersionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                if (plugin != null)
                {
                    plugin.RequiredAppmVersion = combo.SelectedItem.ToString();
                }
                else
                {
                    Properties.Settings.Default.RequiredAppmVersion = combo.SelectedItem.ToString();
                    Properties.Settings.Default.Save();
                }
                // Reset dropdown back to "(Select)"
                combo.SelectedIndex = 0;
            }
        }

        private void MountTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                if (plugin != null)
                {
                    plugin.RequiredMountType = combo.SelectedItem.ToString();
                }
                else
                {
                    Properties.Settings.Default.RequiredMountType = combo.SelectedItem.ToString();
                    Properties.Settings.Default.Save();
                }
                combo.SelectedIndex = 0;
            }
        }

        private void MountFirmwareCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                if (plugin != null)
                {
                    plugin.RequiredMountFirmware = combo.SelectedItem.ToString();
                }
                else
                {
                    Properties.Settings.Default.RequiredMountFirmware = combo.SelectedItem.ToString();
                    Properties.Settings.Default.Save();
                }
                combo.SelectedIndex = 0;
            }
        }

        private void UserNameCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                if (plugin != null)
                {
                    plugin.RequiredUserName = combo.SelectedItem.ToString();
                }
                else
                {
                    Properties.Settings.Default.RequiredUserName = combo.SelectedItem.ToString();
                    Properties.Settings.Default.Save();
                }
                combo.SelectedIndex = 0;
            }
        }

        private void SiteLocationCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                if (plugin != null)
                {
                    plugin.RequiredSiteLocation = combo.SelectedItem.ToString();
                }
                else
                {
                    Properties.Settings.Default.RequiredSiteLocation = combo.SelectedItem.ToString();
                    Properties.Settings.Default.Save();
                }
                combo.SelectedIndex = 0;
            }
        }

        private void TelescopeDescCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                if (plugin != null)
                {
                    plugin.RequiredTelescopeDesc = combo.SelectedItem.ToString();
                }
                else
                {
                    Properties.Settings.Default.RequiredTelescopeDesc = combo.SelectedItem.ToString();
                    Properties.Settings.Default.Save();
                }
                combo.SelectedIndex = 0;
            }
        }

        private void SiteLatitudeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                if (double.TryParse(combo.SelectedItem.ToString(), out double lat))
                {
                    var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                    if (plugin != null)
                    {
                        plugin.RequiredSiteLatitude = lat;
                    }
                    else
                    {
                        Properties.Settings.Default.RequiredSiteLatitude = lat;
                        Properties.Settings.Default.Save();
                    }
                }
                combo.SelectedIndex = 0;
            }
        }

        private void SiteElevationCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo?.SelectedIndex > 0)
            {
                if (double.TryParse(combo.SelectedItem.ToString(), out double elev))
                {
                    var plugin = (combo.DataContext as APCCModelManagerV2Plugin);
                    if (plugin != null)
                    {
                        plugin.RequiredSiteElevation = elev;
                    }
                    else
                    {
                        Properties.Settings.Default.RequiredSiteElevation = elev;
                        Properties.Settings.Default.Save();
                    }
                }
                combo.SelectedIndex = 0;
            }
        }

        private void UiUpdateTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                if (_cachedRoot != null)
                {
                    UpdateCountdownDisplay(_cachedRoot);
                }
            }
            catch (Exception ex)
            {
                Logger.Debug($"Error updating countdown: {ex.Message}");
            }
        }

        private void RefreshExtendedCriteria_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("Refreshing extended criteria lists...");
                
                // Re-scan the database to update unique values
                var database = APCCModelManagerV2Plugin.Database;
                if (database != null)
                {
                    // Refresh the database
                    string basePath = Properties.Settings.Default.ModelBasePath;
                    int expirationDays = Properties.Settings.Default.ModelExpirationDays;
                    if (!string.IsNullOrEmpty(basePath) && System.IO.Directory.Exists(basePath))
                    {
                        database.RefreshDatabase(basePath, expirationDays);
                    }
                }
                
                // Repopulate the comboboxes
                if (_cachedRoot != null)
                {
                    PopulateExtendedCriteriaComboBoxes(_cachedRoot);
                    Logger.Info("Extended criteria lists refreshed");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error refreshing extended criteria: {ex.Message}");
                MessageBox.Show($"Error refreshing extended criteria:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateStatusFromDatabase(DependencyObject root)
        {
            if (root == null) return;

            var database = APCCModelManagerV2Plugin.Database;
            
            var statusText = FindVisualChild<TextBlock>(root, "DatabaseStatusText");
            var scanTimeText = FindVisualChild<TextBlock>(root, "DatabaseScanTimeText");
            var autoScanStatusText = FindVisualChild<TextBlock>(root, "AutoScanStatusText");
            var countdownText = FindVisualChild<TextBlock>(root, "CountdownText");
            var lastCheckText = FindVisualChild<TextBlock>(root, "LastCheckText");

            if (database != null && database.LastScanTime > DateTime.MinValue)
            {
                UpdateDatabaseStatusDisplay(statusText, scanTimeText, autoScanStatusText, countdownText, lastCheckText, database);
            }
            else if (database != null)
            {
                // Database exists but hasn't been scanned yet
                if (statusText != null)
                {
                    statusText.Text = "Database not yet scanned - click 'Refresh Now'";
                    statusText.Foreground = System.Windows.Media.Brushes.Orange;
                }
            }
            else
            {
                if (statusText != null)
                {
                    statusText.Text = "Database not initialized";
                    statusText.Foreground = System.Windows.Media.Brushes.Red;
                }
            }
        }

        private void UpdateCountdownDisplay(DependencyObject root)
        {
            var database = APCCModelManagerV2Plugin.Database;
            if (database == null) return;

            var countdownText = FindVisualChild<TextBlock>(root, "CountdownText");
            var lastCheckText = FindVisualChild<TextBlock>(root, "LastCheckText");
            var autoScanStatusText = FindVisualChild<TextBlock>(root, "AutoScanStatusText");

            // Update countdown
            if (countdownText != null)
            {
                DateTime lastAutoScan = database.LastAutoScanTime;
                if (lastAutoScan > DateTime.MinValue)
                {
                    TimeSpan elapsed = DateTime.Now - lastAutoScan;
                    int secondsUntilNext = Math.Max(0, Properties.Settings.Default.PollingIntervalSeconds - (int)elapsed.TotalSeconds);
                    countdownText.Text = $"{secondsUntilNext}s";
                }
                else
                {
                    countdownText.Text = $"~{Properties.Settings.Default.PollingIntervalSeconds}s";
                }
            }

            // Update last check time
            if (lastCheckText != null)
            {
                DateTime lastAutoScan = database.LastAutoScanTime;
                if (lastAutoScan > DateTime.MinValue)
                {
                    lastCheckText.Text = $"Last check: {lastAutoScan:HH:mm:ss}";
                }
            }

            // Update auto-scan status if it has changed
            if (autoScanStatusText != null)
            {
                string autoStatus = database.LastAutoScanStatus;
                if (!string.IsNullOrEmpty(autoStatus))
                {
                    if (autoStatus.StartsWith("Auto-refresh"))
                    {
                        autoScanStatusText.Text = autoStatus;
                        autoScanStatusText.Foreground = System.Windows.Media.Brushes.LightGreen;
                        
                        // Also refresh the main status since the database changed
                        var statusText = FindVisualChild<TextBlock>(root, "DatabaseStatusText");
                        var scanTimeText = FindVisualChild<TextBlock>(root, "DatabaseScanTimeText");
                        if (statusText != null)
                        {
                            statusText.Text = $"Models loaded: {database.Count} (from {database.FilesScanned} files)";
                            statusText.Foreground = System.Windows.Media.Brushes.LightGreen;
                        }
                        if (scanTimeText != null)
                        {
                            scanTimeText.Text = $"Last scan: {database.LastScanTime:yyyy-MM-dd HH:mm:ss}";
                        }
                    }
                    else if (autoStatus.StartsWith("Error"))
                    {
                        autoScanStatusText.Text = autoStatus;
                        autoScanStatusText.Foreground = System.Windows.Media.Brushes.Orange;
                    }
                    else if (autoStatus == "No changes detected")
                    {
                        autoScanStatusText.Text = "Monitoring (no changes)";
                        autoScanStatusText.Foreground = System.Windows.Media.Brushes.Gray;
                    }
                }
            }
        }

        private void BrowseModelFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Forms.FolderBrowserDialog
                {
                    Description = "Select the folder containing your pointing model (.pnt) files",
                    ShowNewFolderButton = false
                };

                // Set initial directory if available
                try
                {
                    string currentPath = Properties.Settings.Default.ModelBasePath;
                    if (!string.IsNullOrEmpty(currentPath) && System.IO.Directory.Exists(currentPath))
                    {
                        dialog.SelectedPath = currentPath;
                    }
                }
                catch (Exception ex) { Logger.Debug($"Could not set dialog initial directory: {ex.Message}"); }

                if (dialog.ShowDialog() == Forms.DialogResult.OK)
                {
                    Properties.Settings.Default.ModelBasePath = dialog.SelectedPath;
                    NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);
                    Logger.Info($"Model base path set to: {dialog.SelectedPath}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error selecting model folder: {ex.Message}");
                MessageBox.Show($"Error selecting folder:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SelectDefaultModel_Click(object sender, RoutedEventArgs e)
        {
            BrowseDefaultAllSkyModel_Click(sender, e);
        }

        private void BrowseDefaultAllSkyModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "Select Default All-Sky Model",
                    Filter = "Pointing Model Files (*.pnt)|*.pnt|All Files (*.*)|*.*",
                    CheckFileExists = true
                };

                // Try to set initial directory
                try
                {
                    string basePath = Properties.Settings.Default.ModelBasePath;
                    if (!string.IsNullOrEmpty(basePath) && System.IO.Directory.Exists(basePath))
                    {
                        dialog.InitialDirectory = basePath;
                    }
                }
                catch (Exception ex) { Logger.Debug($"Could not set dialog initial directory: {ex.Message}"); }

                if (dialog.ShowDialog() == true)
                {
                    // Update the setting
                    Properties.Settings.Default.DefaultAllSkyModel = dialog.FileName;
                    NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);
                    Logger.Info($"Default all-sky model set to: {dialog.FileName}");
                    
                    // Find and update the textbox in the UI
                    var button = sender as Button;
                    if (button != null)
                    {
                        var root = FindVisualRoot(button);
                        if (root != null)
                        {
                            // Find the textbox that displays DefaultAllSkyModel
                            var textBoxes = FindAllVisualChildren<TextBox>(root);
                            foreach (var tb in textBoxes)
                            {
                                // Check if this textbox is bound to DefaultAllSkyModel by checking its binding
                                var binding = tb.GetBindingExpression(TextBox.TextProperty);
                                if (binding != null && binding.ParentBinding?.Path?.Path == "DefaultAllSkyModel")
                                {
                                    tb.Text = dialog.FileName;
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error selecting default model: {ex.Message}");
                MessageBox.Show($"Error selecting model:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RefreshDatabase_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("Refreshing model database...");
                
                // Find UI elements
                var button = sender as Button;
                TextBlock statusText = null;
                TextBlock scanTimeText = null;
                TextBlock autoScanStatusText = null;
                TextBlock countdownText = null;
                TextBlock lastCheckText = null;
                
                if (button != null)
                {
                    var root = FindVisualRoot(button);
                    if (root != null)
                    {
                        statusText = FindVisualChild<TextBlock>(root, "DatabaseStatusText");
                        scanTimeText = FindVisualChild<TextBlock>(root, "DatabaseScanTimeText");
                        autoScanStatusText = FindVisualChild<TextBlock>(root, "AutoScanStatusText");
                        countdownText = FindVisualChild<TextBlock>(root, "CountdownText");
                        lastCheckText = FindVisualChild<TextBlock>(root, "LastCheckText");
                    }
                }
                
                string basePath = Properties.Settings.Default.ModelBasePath;
                if (string.IsNullOrEmpty(basePath) || !System.IO.Directory.Exists(basePath))
                {
                    if (statusText != null)
                    {
                        statusText.Text = "Error: Model base path is not set or does not exist";
                        statusText.Foreground = System.Windows.Media.Brushes.Orange;
                    }
                    return;
                }

                // Refresh the actual model database
                var database = APCCModelManagerV2Plugin.Database;
                if (database != null)
                {
                    int expirationDays = Properties.Settings.Default.ModelExpirationDays;
                    database.RefreshDatabase(basePath, expirationDays);
                    
                    // Update all status displays
                    UpdateDatabaseStatusDisplay(statusText, scanTimeText, autoScanStatusText, countdownText, lastCheckText, database);

                    Logger.Info($"Model database refreshed: {database.FilesScanned} files scanned, {database.Count} models loaded");
                }
                else
                {
                    // Fallback to simple file count
                    var pntFiles = System.IO.Directory.GetFiles(basePath, "*.pnt", System.IO.SearchOption.AllDirectories);
                    int modelCount = pntFiles.Length;
                    
                    if (statusText != null)
                    {
                        statusText.Text = $"Found {modelCount} .pnt files (database not initialized)";
                        statusText.Foreground = System.Windows.Media.Brushes.Orange;
                    }
                    
                    if (scanTimeText != null)
                    {
                        scanTimeText.Text = $"Last scan: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error refreshing model database: {ex.Message}");
                
                // Try to update status text with error
                var button = sender as Button;
                if (button != null)
                {
                    var root = FindVisualRoot(button);
                    if (root != null)
                    {
                        var statusText = FindVisualChild<TextBlock>(root, "DatabaseStatusText");
                        if (statusText != null)
                        {
                            statusText.Text = $"Error: {ex.Message}";
                            statusText.Foreground = System.Windows.Media.Brushes.Red;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Updates all database status display elements
        /// </summary>
        private void UpdateDatabaseStatusDisplay(TextBlock statusText, TextBlock scanTimeText, 
            TextBlock autoScanStatusText, TextBlock countdownText, TextBlock lastCheckText,
            ModelDatabase database)
        {
            if (database == null) return;

            int modelCount = database.Count;
            int filesScanned = database.FilesScanned;
            DateTime scanTime = database.LastScanTime;
            
            // Update main status text
            if (statusText != null)
            {
                statusText.Text = $"Models loaded: {modelCount} (from {filesScanned} files scanned)";
                statusText.Foreground = modelCount > 0 
                    ? System.Windows.Media.Brushes.LightGreen 
                    : System.Windows.Media.Brushes.Orange;
            }
            
            if (scanTimeText != null)
            {
                scanTimeText.Text = $"Last scan: {scanTime:yyyy-MM-dd HH:mm:ss}";
            }

            // Update auto-scan status
            if (autoScanStatusText != null)
            {
                string autoStatus = database.LastAutoScanStatus;
                if (string.IsNullOrEmpty(autoStatus))
                {
                    autoScanStatusText.Text = "Monitoring folder for changes...";
                    autoScanStatusText.Foreground = System.Windows.Media.Brushes.LightBlue;
                }
                else if (autoStatus.StartsWith("Error"))
                {
                    autoScanStatusText.Text = autoStatus;
                    autoScanStatusText.Foreground = System.Windows.Media.Brushes.Orange;
                }
                else if (autoStatus.StartsWith("Auto-refresh"))
                {
                    autoScanStatusText.Text = autoStatus;
                    autoScanStatusText.Foreground = System.Windows.Media.Brushes.LightGreen;
                }
                else
                {
                    autoScanStatusText.Text = autoStatus;
                    autoScanStatusText.Foreground = System.Windows.Media.Brushes.Gray;
                }
            }

            // Update countdown (next check in ~10 seconds from last check)
            if (countdownText != null)
            {
                DateTime lastAutoScan = database.LastAutoScanTime;
                if (lastAutoScan > DateTime.MinValue)
                {
                    TimeSpan elapsed = DateTime.Now - lastAutoScan;
                    int secondsUntilNext = Math.Max(0, Properties.Settings.Default.PollingIntervalSeconds - (int)elapsed.TotalSeconds);
                    countdownText.Text = $"~{secondsUntilNext}s";
                }
                else
                {
                    countdownText.Text = $"~{Properties.Settings.Default.PollingIntervalSeconds}s";
                }
            }

            // Update last check time
            if (lastCheckText != null)
            {
                DateTime lastAutoScan = database.LastAutoScanTime;
                if (lastAutoScan > DateTime.MinValue)
                {
                    lastCheckText.Text = $"Last check: {lastAutoScan:HH:mm:ss}";
                }
                else
                {
                    lastCheckText.Text = "Last check: Not yet checked";
                }
            }
        }

        private void TestMatch_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sb = new StringBuilder();
                
                // Find controls
                var button = sender as Button;
                TextBlock resultsTextBlock = null;
                TextBox decTextBox = null;
                CheckBox verboseCheckBox = null;
                
                if (button != null)
                {
                    var root = FindVisualRoot(button);
                    if (root != null)
                    {
                        resultsTextBlock = FindVisualChild<TextBlock>(root, "TestResultsText");
                        decTextBox = FindVisualChild<TextBox>(root, "TestDeclinationTextBox");
                        verboseCheckBox = FindVisualChild<CheckBox>(root, "VerboseCheckBox");
                    }
                }

                bool verbose = verboseCheckBox?.IsChecked ?? false;
                
                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] TEST MODEL MATCHING STARTED");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                    sb.AppendLine();
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] UI Elements found:");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Results TextBlock: {(resultsTextBlock != null ? "YES" : "NO")}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Declination TextBox: {(decTextBox != null ? "YES" : "NO")}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Verbose CheckBox: {(verboseCheckBox != null ? "YES" : "NO")}");
                    sb.AppendLine();
                }

                // Get test declination
                double testDec = 0;
                string rawInput = decTextBox?.Text ?? "";
                
                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Raw input value: \"{rawInput}\"");
                }
                
                if (!string.IsNullOrWhiteSpace(rawInput))
                {
                    string normalizedInput = rawInput.Trim().Replace(',', '.');
                    
                    if (!double.TryParse(normalizedInput, 
                        System.Globalization.NumberStyles.Float, 
                        System.Globalization.CultureInfo.InvariantCulture, 
                        out testDec))
                    {
                        sb.AppendLine($"ERROR: Could not parse \"{rawInput}\" as a number!");
                        sb.AppendLine($"Please enter a valid declination (e.g., 15.25 or -30.50)");
                        
                        if (resultsTextBlock != null)
                            resultsTextBlock.Text = sb.ToString();
                        else
                            MessageBox.Show(sb.ToString(), "Test Results", MessageBoxButton.OK);
                        return;
                    }
                }

                // Get settings
                double tolerance = Properties.Settings.Default.TargetDecTolerance;
                int minLines = Properties.Settings.Default.MinMatchingLines;
                int maxAgeDays = Properties.Settings.Default.ModelExpirationDays;
                int minPoints = Properties.Settings.Default.MinPointCount;

                // Get extended criteria settings
                bool checkAppmVersion = Properties.Settings.Default.CheckAppmVersion;
                string requiredAppmVersion = Properties.Settings.Default.RequiredAppmVersion;
                bool checkMountType = Properties.Settings.Default.CheckMountType;
                string requiredMountType = Properties.Settings.Default.RequiredMountType;
                bool checkMountFirmware = Properties.Settings.Default.CheckMountFirmware;
                string requiredMountFirmware = Properties.Settings.Default.RequiredMountFirmware;
                bool checkUserName = Properties.Settings.Default.CheckUserName;
                string requiredUserName = Properties.Settings.Default.RequiredUserName;
                bool checkSiteLocation = Properties.Settings.Default.CheckSiteLocation;
                string requiredSiteLocation = Properties.Settings.Default.RequiredSiteLocation;
                bool checkTelescopeDesc = Properties.Settings.Default.CheckTelescopeDesc;
                string requiredTelescopeDesc = Properties.Settings.Default.RequiredTelescopeDesc;
                bool checkSiteLatitude = Properties.Settings.Default.CheckSiteLatitude;
                double requiredSiteLatitude = Properties.Settings.Default.RequiredSiteLatitude;
                double siteLatTolerance = Properties.Settings.Default.SiteLatitudeTolerance;
                bool checkSiteElevation = Properties.Settings.Default.CheckSiteElevation;
                double requiredSiteElevation = Properties.Settings.Default.RequiredSiteElevation;
                double siteElevTolerance = Properties.Settings.Default.SiteElevationTolerance;

                bool useExtendedSearch = checkAppmVersion || checkMountType || checkMountFirmware ||
                                        checkUserName || checkSiteLocation || checkTelescopeDesc ||
                                        checkSiteLatitude || checkSiteElevation;

                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Parsed declination: {testDec:F2}°");
                    sb.AppendLine();
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] BASIC CRITERIA:");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   TargetDecTolerance = {tolerance:F2}°");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   MinMatchingLines = {minLines}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ModelExpirationDays = {maxAgeDays}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   MinPointCount = {minPoints}");
                    sb.AppendLine();
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] EXTENDED CRITERIA (enabled={useExtendedSearch}):");
                    if (checkAppmVersion) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ APPM Version = \"{requiredAppmVersion}\"");
                    if (checkMountType) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Mount Type = \"{requiredMountType}\"");
                    if (checkMountFirmware) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Mount Firmware = \"{requiredMountFirmware}\"");
                    if (checkUserName) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ User Name = \"{requiredUserName}\"");
                    if (checkSiteLocation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Site Location = \"{requiredSiteLocation}\"");
                    if (checkTelescopeDesc) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Telescope Desc = \"{requiredTelescopeDesc}\"");
                    if (checkSiteLatitude) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                    if (checkSiteElevation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                    if (!useExtendedSearch) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   (none enabled)");
                    sb.AppendLine();
                }
                else
                {
                    sb.AppendLine($"Test Declination: {testDec:F2}°");
                    sb.AppendLine($"Tolerance: ±{tolerance:F2}° (valid range: {testDec - tolerance:F2}° to {testDec + tolerance:F2}°)");
                    if (useExtendedSearch)
                    {
                        sb.AppendLine();
                        sb.AppendLine("Extended criteria enabled:");
                        if (checkAppmVersion) sb.AppendLine($"  • APPM Version = \"{requiredAppmVersion}\"");
                        if (checkMountType) sb.AppendLine($"  • Mount Type = \"{requiredMountType}\"");
                        if (checkMountFirmware) sb.AppendLine($"  • Mount Firmware = \"{requiredMountFirmware}\"");
                        if (checkUserName) sb.AppendLine($"  • User Name = \"{requiredUserName}\"");
                        if (checkSiteLocation) sb.AppendLine($"  • Site Location = \"{requiredSiteLocation}\"");
                        if (checkTelescopeDesc) sb.AppendLine($"  • Telescope Desc = \"{requiredTelescopeDesc}\"");
                        if (checkSiteLatitude) sb.AppendLine($"  • Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                        if (checkSiteElevation) sb.AppendLine($"  • Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                    }
                    sb.AppendLine();
                }

                var database = APCCModelManagerV2Plugin.Database;
                if (database == null)
                {
                    sb.AppendLine("ERROR: Model database is NULL!");
                    sb.AppendLine("Please click 'Refresh Model Database' first.");
                    
                    if (resultsTextBlock != null)
                        resultsTextBlock.Text = sb.ToString();
                    else
                        MessageBox.Show(sb.ToString(), "Test Results", MessageBoxButton.OK);
                    return;
                }

                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] DATABASE STATUS");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Models in database: {database.Count}");
                    sb.AppendLine();
                }

                if (database.Count == 0)
                {
                    sb.AppendLine("WARNING: Database is empty!");
                    sb.AppendLine("Please set Model Base Path and click 'Refresh Model Database'");
                    
                    if (resultsTextBlock != null)
                        resultsTextBlock.Text = sb.ToString();
                    else
                        MessageBox.Show(sb.ToString(), "Test Results", MessageBoxButton.OK);
                    return;
                }

                // Analyze models
                int modelIndex = 0;
                int validCount = 0;
                int invalidCount = 0;

                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ANALYZING ALL MODELS");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                    sb.AppendLine();
                }

                foreach (var model in database.Models.OrderByDescending(m => m.DateCreated))
                {
                    modelIndex++;
                    
                    // Check each basic criterion
                    bool ageOk = model.AgeDays <= maxAgeDays;
                    bool pointsOk = model.TotalPoints >= minPoints;
                    int matchingLines = model.GetMatchingDecLineCount(testDec, tolerance);
                    bool linesOk = matchingLines >= minLines;
                    
                    // Get straddling info
                    var lowerLines = model.GetLowerDecLines(testDec, tolerance);
                    var upperLines = model.GetUpperDecLines(testDec, tolerance);
                    bool straddlesOk = lowerLines.Count > 0 && upperLines.Count > 0;
                    
                    // Check extended criteria
                    bool appmVersionOk = !checkAppmVersion || string.Equals(model.AppmVersion, requiredAppmVersion, StringComparison.OrdinalIgnoreCase);
                    bool mountTypeOk = !checkMountType || string.Equals(model.MountType, requiredMountType, StringComparison.OrdinalIgnoreCase);
                    bool mountFirmwareOk = !checkMountFirmware || string.Equals(model.MountFirmware, requiredMountFirmware, StringComparison.OrdinalIgnoreCase);
                    bool userNameOk = !checkUserName || string.Equals(model.UserName, requiredUserName, StringComparison.OrdinalIgnoreCase);
                    bool siteLocationOk = !checkSiteLocation || string.Equals(model.SiteLocation, requiredSiteLocation, StringComparison.OrdinalIgnoreCase);
                    bool telescopeDescOk = !checkTelescopeDesc || string.Equals(model.TelescopeDesc, requiredTelescopeDesc, StringComparison.OrdinalIgnoreCase);
                    bool siteLatOk = !checkSiteLatitude || Math.Abs(model.SiteLatitude - requiredSiteLatitude) <= siteLatTolerance;
                    bool siteElevOk = !checkSiteElevation || Math.Abs(model.SiteElevation - requiredSiteElevation) <= siteElevTolerance;
                    
                    // Authoritative validity uses the SAME methods the loader uses, so the Test
                    // result can never diverge from automatic selection. The per-criterion booleans
                    // above (ageOk, pointsOk, ...) remain for the detailed display only.
                    bool isValid = useExtendedSearch
                        ? model.IsValidForTargetExtended(
                            testDec, tolerance, minLines, maxAgeDays, minPoints,
                            checkAppmVersion, requiredAppmVersion,
                            checkMountType, requiredMountType,
                            checkMountFirmware, requiredMountFirmware,
                            checkUserName, requiredUserName,
                            checkSiteLocation, requiredSiteLocation,
                            checkTelescopeDesc, requiredTelescopeDesc,
                            checkSiteLatitude, requiredSiteLatitude, siteLatTolerance,
                            checkSiteElevation, requiredSiteElevation, siteElevTolerance)
                        : model.IsValidForTarget(testDec, tolerance, minLines, maxAgeDays, minPoints);

                    if (verbose)
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ┌─ MODEL #{modelIndex}: {model.FileName}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Path: {model.FilePath}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Created: {model.DateCreated:yyyy-MM-dd HH:mm:ss}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Age: {model.AgeDays:F1} days");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Total Points: {model.TotalPoints}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Covered Dec Lines: {model.CoveredDecLines.Count}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Dec Range: {model.MinDeclination:F2}° to {model.MaxDeclination:F2}°");
                        
                        // Show metadata
                        if (useExtendedSearch)
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  APPM Version: \"{model.AppmVersion}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Mount Type: \"{model.MountType}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Mount Firmware: \"{model.MountFirmware}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  User Name: \"{model.UserName}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Site Location: \"{model.SiteLocation}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Telescope Desc: \"{model.TelescopeDesc}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Site Latitude: {model.SiteLatitude:F4}°");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Site Elevation: {model.SiteElevation:F1}");
                        }
                        
                        // Show covered dec lines
                        if (model.CoveredDecLines.Count > 0)
                        {
                            var sortedDecLines = model.CoveredDecLines.OrderBy(d => d).ToList();
                            if (sortedDecLines.Count <= 10)
                            {
                                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Dec Lines: {string.Join(", ", sortedDecLines.Select(d => $"{d:F2}°"))}");
                            }
                            else
                            {
                                var first5 = sortedDecLines.Take(5);
                                var last5 = sortedDecLines.Skip(sortedDecLines.Count - 5);
                                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Dec Lines: {string.Join(", ", first5.Select(d => $"{d:F2}°"))} ... {string.Join(", ", last5.Select(d => $"{d:F2}°"))}");
                            }
                        }
                        
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  BASIC VALIDATION CHECKS:");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Age <= {maxAgeDays} days? {model.AgeDays:F1} days → {(ageOk ? "PASS ✓" : "FAIL ✗")}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Points >= {minPoints}? {model.TotalPoints} points → {(pointsOk ? "PASS ✓" : "FAIL ✗")}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Matching lines >= {minLines}? {matchingLines} lines → {(linesOk ? "PASS ✓" : "FAIL ✗")}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  STRADDLE CHECK (lines must be strictly above AND strictly below target {testDec:F2}°):");
                        
                        if (lowerLines.Any())
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines BELOW target (< {testDec:F2}°): {string.Join(", ", lowerLines.Select(d => $"{d:F2}°"))}");
                        }
                        else
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines BELOW target (< {testDec:F2}°): NONE");
                        }
                        
                        if (upperLines.Any())
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines ABOVE target (> {testDec:F2}°): {string.Join(", ", upperLines.Select(d => $"{d:F2}°"))}");
                        }
                        else
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines ABOVE target (> {testDec:F2}°): NONE");
                        }
                        
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Straddles target? → {(straddlesOk ? "PASS ✓" : "FAIL ✗")}");
                        
                        // Show extended criteria checks if enabled
                        if (useExtendedSearch)
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  EXTENDED VALIDATION CHECKS:");
                            if (checkAppmVersion) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    APPM Version = \"{requiredAppmVersion}\"? \"{model.AppmVersion}\" → {(appmVersionOk ? "PASS ✓" : "FAIL ✗")}");
                            if (checkMountType) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Mount Type = \"{requiredMountType}\"? \"{model.MountType}\" → {(mountTypeOk ? "PASS ✓" : "FAIL ✗")}");
                            if (checkMountFirmware) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Mount Firmware = \"{requiredMountFirmware}\"? \"{model.MountFirmware}\" → {(mountFirmwareOk ? "PASS ✓" : "FAIL ✗")}");
                            if (checkUserName) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    User Name = \"{requiredUserName}\"? \"{model.UserName}\" → {(userNameOk ? "PASS ✓" : "FAIL ✗")}");
                            if (checkSiteLocation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Site Location = \"{requiredSiteLocation}\"? \"{model.SiteLocation}\" → {(siteLocationOk ? "PASS ✓" : "FAIL ✗")}");
                            if (checkTelescopeDesc) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Telescope Desc = \"{requiredTelescopeDesc}\"? \"{model.TelescopeDesc}\" → {(telescopeDescOk ? "PASS ✓" : "FAIL ✗")}");
                            if (checkSiteLatitude) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Site Lat = {requiredSiteLatitude:F4}° (±{siteLatTolerance})? {model.SiteLatitude:F4}° → {(siteLatOk ? "PASS ✓" : "FAIL ✗")}");
                            if (checkSiteElevation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Site Elev = {requiredSiteElevation:F1} (±{siteElevTolerance})? {model.SiteElevation:F1} → {(siteElevOk ? "PASS ✓" : "FAIL ✗")}");
                        }
                        
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] └─ OVERALL: {(isValid ? "VALID CANDIDATE ✓" : "NOT VALID ✗")}");
                        sb.AppendLine();
                    }

                    if (isValid) validCount++;
                    else invalidCount++;
                }

                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ANALYSIS SUMMARY");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Total models analyzed: {modelIndex}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Valid candidates: {validCount}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Invalid models: {invalidCount}");
                    sb.AppendLine();
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                    if (useExtendedSearch)
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] RUNNING FindBestMatchExtended() ALGORITHM");
                    else
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] RUNNING FindBestMatch() ALGORITHM");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                    sb.AppendLine();
                }
                else
                {
                    sb.AppendLine($"Models analyzed: {modelIndex}");
                    sb.AppendLine($"Valid candidates: {validCount}");
                    sb.AppendLine();
                }
                
                Models.PointingModel bestMatch;
                if (useExtendedSearch)
                {
                    bestMatch = database.FindBestMatchExtended(
                        testDec, tolerance, minLines, maxAgeDays, minPoints,
                        checkAppmVersion, requiredAppmVersion,
                        checkMountType, requiredMountType,
                        checkMountFirmware, requiredMountFirmware,
                        checkUserName, requiredUserName,
                        checkSiteLocation, requiredSiteLocation,
                        checkTelescopeDesc, requiredTelescopeDesc,
                        checkSiteLatitude, requiredSiteLatitude, siteLatTolerance,
                        checkSiteElevation, requiredSiteElevation, siteElevTolerance);
                }
                else
                {
                    bestMatch = database.FindBestMatch(testDec, tolerance, minLines, maxAgeDays, minPoints);
                }

                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] RESULT");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                }

                if (bestMatch != null)
                {
                    var lowerLines = bestMatch.GetLowerDecLines(testDec, tolerance);
                    var upperLines = bestMatch.GetUpperDecLines(testDec, tolerance);
                    
                    if (verbose)
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ★★★ BEST MATCH FOUND ★★★");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] File: {bestMatch.FileName}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Full Path: {bestMatch.FilePath}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Created: {bestMatch.DateCreated:yyyy-MM-dd HH:mm:ss}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Age: {bestMatch.AgeDays:F1} days");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Total Points: {bestMatch.TotalPoints}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Covered Dec Lines: {bestMatch.CoveredDecLines.Count}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Lines below target: {string.Join(", ", lowerLines.Select(d => $"{d:F2}°"))}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Lines above target: {string.Join(", ", upperLines.Select(d => $"{d:F2}°"))}");
                        if (useExtendedSearch)
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Matched metadata:");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   APPM Version: \"{bestMatch.AppmVersion}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Mount Type: \"{bestMatch.MountType}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Mount Firmware: \"{bestMatch.MountFirmware}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   User Name: \"{bestMatch.UserName}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Site Location: \"{bestMatch.SiteLocation}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Telescope Desc: \"{bestMatch.TelescopeDesc}\"");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Site Latitude: {bestMatch.SiteLatitude:F4}°");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Site Elevation: {bestMatch.SiteElevation:F1}");
                        }
                    }
                    else
                    {
                        sb.AppendLine("═══ BEST MATCH FOUND ═══");
                        sb.AppendLine();
                        sb.AppendLine($"Valid candidates: {validCount} of {modelIndex} models");
                        sb.AppendLine();
                        sb.AppendLine($"Selected: {bestMatch.FileName}");
                        sb.AppendLine($"Path: {bestMatch.FilePath}");
                        sb.AppendLine($"Age: {bestMatch.AgeDays:F1} days");
                        sb.AppendLine($"Total Points: {bestMatch.TotalPoints}");
                        sb.AppendLine();
                        sb.AppendLine($"Straddling dec lines (target = {testDec:F2}°):");
                        sb.AppendLine($"  Below (< {testDec:F2}°): {string.Join(", ", lowerLines.Select(d => $"{d:F2}°"))}");
                        sb.AppendLine($"  Above (> {testDec:F2}°): {string.Join(", ", upperLines.Select(d => $"{d:F2}°"))}");
                        if (useExtendedSearch)
                        {
                            sb.AppendLine();
                            sb.AppendLine("Model metadata:");
                            if (checkAppmVersion) sb.AppendLine($"  APPM Version: \"{bestMatch.AppmVersion}\"");
                            if (checkMountType) sb.AppendLine($"  Mount Type: \"{bestMatch.MountType}\"");
                            if (checkMountFirmware) sb.AppendLine($"  Mount Firmware: \"{bestMatch.MountFirmware}\"");
                            if (checkUserName) sb.AppendLine($"  User Name: \"{bestMatch.UserName}\"");
                            if (checkSiteLocation) sb.AppendLine($"  Site Location: \"{bestMatch.SiteLocation}\"");
                            if (checkTelescopeDesc) sb.AppendLine($"  Telescope Desc: \"{bestMatch.TelescopeDesc}\"");
                            if (checkSiteLatitude) sb.AppendLine($"  Site Latitude: {bestMatch.SiteLatitude:F4}°");
                            if (checkSiteElevation) sb.AppendLine($"  Site Elevation: {bestMatch.SiteElevation:F1}");
                        }
                    }
                }
                else
                {
                    if (verbose)
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ✗✗✗ NO MATCHING MODEL FOUND ✗✗✗");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] No model passed all validation criteria.");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Basic requirements:");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Age <= {maxAgeDays} days");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Points >= {minPoints}");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • At least {minLines} dec lines within ±{tolerance:F2}° of target");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Dec lines must STRADDLE target (one strictly above AND one strictly below)");
                        if (useExtendedSearch)
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Extended requirements:");
                            if (checkAppmVersion) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • APPM Version = \"{requiredAppmVersion}\"");
                            if (checkMountType) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Mount Type = \"{requiredMountType}\"");
                            if (checkMountFirmware) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Mount Firmware = \"{requiredMountFirmware}\"");
                            if (checkUserName) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • User Name = \"{requiredUserName}\"");
                            if (checkSiteLocation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Site Location = \"{requiredSiteLocation}\"");
                            if (checkTelescopeDesc) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Telescope Desc = \"{requiredTelescopeDesc}\"");
                            if (checkSiteLatitude) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                            if (checkSiteElevation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                        }
                    }
                    else
                    {
                        sb.AppendLine("═══ NO MATCHING MODEL FOUND ═══");
                        sb.AppendLine();
                        sb.AppendLine($"Valid candidates: {validCount} of {modelIndex} models");
                        sb.AppendLine();
                        sb.AppendLine("No model met all criteria:");
                        sb.AppendLine($"  • Age <= {maxAgeDays} days");
                        sb.AppendLine($"  • Points >= {minPoints}");
                        sb.AppendLine($"  • At least {minLines} dec lines within ±{tolerance:F2}° of {testDec:F2}°");
                        sb.AppendLine($"  • Dec lines must straddle target (one < {testDec:F2}° AND one > {testDec:F2}°)");
                        if (useExtendedSearch)
                        {
                            sb.AppendLine();
                            sb.AppendLine("Extended criteria (also required):");
                            if (checkAppmVersion) sb.AppendLine($"  • APPM Version = \"{requiredAppmVersion}\"");
                            if (checkMountType) sb.AppendLine($"  • Mount Type = \"{requiredMountType}\"");
                            if (checkMountFirmware) sb.AppendLine($"  • Mount Firmware = \"{requiredMountFirmware}\"");
                            if (checkUserName) sb.AppendLine($"  • User Name = \"{requiredUserName}\"");
                            if (checkSiteLocation) sb.AppendLine($"  • Site Location = \"{requiredSiteLocation}\"");
                            if (checkTelescopeDesc) sb.AppendLine($"  • Telescope Desc = \"{requiredTelescopeDesc}\"");
                            if (checkSiteLatitude) sb.AppendLine($"  • Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                            if (checkSiteElevation) sb.AppendLine($"  • Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                        }
                        sb.AppendLine();
                        sb.AppendLine("Enable 'Verbose output' for detailed analysis.");
                    }
                }

                if (verbose)
                {
                    sb.AppendLine();
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] TEST COMPLETE");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                }

                // Update the TextBlock
                if (resultsTextBlock != null)
                {
                    resultsTextBlock.Text = sb.ToString();
                    Logger.Info($"Test match completed for Dec={testDec:F2}°, Result={(bestMatch != null ? bestMatch.FileName : "No match")}");
                }
                else
                {
                    Logger.Warning("Could not find TestResultsText TextBlock, showing MessageBox instead");
                    MessageBox.Show(sb.ToString(), "Test Match Results", MessageBoxButton.OK);
                }
            }
            catch (Exception ex)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"ERROR: {ex.GetType().Name}");
                sb.AppendLine($"Message: {ex.Message}");
                sb.AppendLine();
                sb.AppendLine("Stack Trace:");
                sb.AppendLine(ex.StackTrace);
                
                Logger.Error($"Error in test match: {ex.Message}");
                MessageBox.Show(sb.ToString(), "Test Match Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Find a visual child by name
        /// </summary>
        private T FindVisualChild<T>(DependencyObject parent, string name) where T : FrameworkElement
        {
            if (parent == null) return null;
            
            int childCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                
                if (child is T typedChild && typedChild.Name == name)
                    return typedChild;
                    
                var result = FindVisualChild<T>(child, name);
                if (result != null)
                    return result;
            }
            
            return null;
        }

        /// <summary>
        /// Find the visual root of an element
        /// </summary>
        private DependencyObject FindVisualRoot(DependencyObject element)
        {
            if (element == null) return null;
            
            var parent = System.Windows.Media.VisualTreeHelper.GetParent(element);
            while (parent != null)
            {
                var nextParent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
                if (nextParent == null)
                    return parent;
                parent = nextParent;
            }
            
            return element;
        }

        /// <summary>
        /// Find all visual children of a specific type
        /// </summary>
        private System.Collections.Generic.List<T> FindAllVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            var results = new System.Collections.Generic.List<T>();
            if (parent == null) return results;
            
            int childCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                
                if (child is T typedChild)
                    results.Add(typedChild);
                    
                results.AddRange(FindAllVisualChildren<T>(child));
            }
            
            return results;
        }

        /// <summary>
        /// Handle hyperlink click to open URL in default browser
        /// </summary>
        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
                e.Handled = true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to open URL: {ex.Message}");
            }
        }

    }
}
