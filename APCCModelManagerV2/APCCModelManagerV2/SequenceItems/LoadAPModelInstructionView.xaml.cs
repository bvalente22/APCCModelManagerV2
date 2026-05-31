using System;
using System.ComponentModel.Composition;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using NINA.Core.Utility;
using APCCModelManagerV2.Models;
using APCCModelManagerV2.Services;

namespace APCCModelManagerV2.SequenceItems
{
    [Export(typeof(ResourceDictionary))]
    public partial class LoadAPModelInstructionView : ResourceDictionary
    {
        public LoadAPModelInstructionView()
        {
            InitializeComponent();
        }

        private void BrowseModelFile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "Select Pointing Model File",
                    Filter = "Pointing Model Files (*.pnt)|*.pnt|All Files (*.*)|*.*",
                    CheckFileExists = true
                };

                // Try to set initial directory from settings
                try
                {
                    string basePath = Properties.Settings.Default.ModelBasePath;
                    if (!string.IsNullOrEmpty(basePath) && System.IO.Directory.Exists(basePath))
                    {
                        dialog.InitialDirectory = basePath;
                    }
                }
                catch
                {
                    // Use default if settings not available
                    string defaultPath = @"C:\ProgramData\Astro-Physics\APCC\Models\";
                    if (System.IO.Directory.Exists(defaultPath))
                    {
                        dialog.InitialDirectory = defaultPath;
                    }
                }

                if (dialog.ShowDialog() == true)
                {
                    // Walk up visual tree to find instruction DataContext
                    var button = sender as Button;
                    if (button != null)
                    {
                        DependencyObject parent = button;
                        while (parent != null)
                        {
                            parent = VisualTreeHelper.GetParent(parent);
                            var frameworkElement = parent as FrameworkElement;
                            if (frameworkElement?.DataContext is LoadAPModelInstruction instruction)
                            {
                                instruction.ModelFilePath = dialog.FileName;
                                Logger.Info($"Selected model file: {dialog.FileName}");
                                return;
                            }
                        }
                    }
                    
                    Logger.Warning("Could not find LoadAPModelInstruction in visual tree");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error browsing for model file: {ex.Message}");
                MessageBox.Show(
                    $"Failed to open file browser:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private async void GetCurrentModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("═══════════════════════════════════════════════════════");
                Logger.Info("Get Current Model button clicked");
                
                // Find the instruction instance
                var button = sender as Button;
                LoadAPModelInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is LoadAPModelInstruction inst)
                        {
                            instruction = inst;
                            Logger.Info("Found LoadAPModelInstruction in visual tree");
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find LoadAPModelInstruction in visual tree");
                    MessageBox.Show(
                        "Could not find instruction context",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return;
                }

                // Check if telescope mediator is available
                if (instruction.TelescopeMediator == null)
                {
                    Logger.Error("TelescopeMediator is null");
                    MessageBox.Show(
                        "Telescope mediator not available.\n\n" +
                        "This is an internal error - the instruction was not properly initialized.",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return;
                }

                Logger.Info("TelescopeMediator is available");
                
                // Check if telescope is connected
                var telescopeInfo = instruction.TelescopeMediator.GetInfo();
                Logger.Info($"Telescope connected: {telescopeInfo.Connected}");
                Logger.Info($"Telescope name: {telescopeInfo.Name}");
                Logger.Info($"Telescope driver: {telescopeInfo.DriverInfo}");
                
                if (!telescopeInfo.Connected)
                {
                    Logger.Warning("Mount is not connected");
                    MessageBox.Show(
                        "Mount Not Connected\n\n" +
                        "Please connect your Astro-Physics mount in NINA's Equipment tab before using this feature.",
                        "Mount Not Connected",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    Logger.Info("═══════════════════════════════════════════════════════");
                    return;
                }

                // Show waiting message
                button.IsEnabled = false;
                button.Content = "Querying...";
                Logger.Info("Button disabled, showing 'Querying...'");

                try
                {
                    // Create APCC service and query current model
                    Logger.Info("Creating APCCCommandService...");
                    var apccService = new APCCCommandService(instruction.TelescopeMediator);
                    
                    Logger.Info("Calling GetCurrentModelPathAsync...");
                    string currentModel = await apccService.GetCurrentModelPathAsync(System.Threading.CancellationToken.None);

                    Logger.Info($"GetCurrentModelPathAsync returned: [{currentModel ?? "NULL"}]");
                    
                    if (!string.IsNullOrEmpty(currentModel))
                    {
                        instruction.ModelFilePath = currentModel;
                        Logger.Info($"SUCCESS: Set ModelFilePath to: {currentModel}");
                        
                        MessageBox.Show(
                            $"Current model retrieved:\n\n{currentModel}",
                            "Success",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                    else
                    {
                        Logger.Warning("GetCurrentModelPathAsync returned null or empty");
                        MessageBox.Show(
                            "Failed to retrieve current model from APCC.\n\n" +
                            "Possible reasons:\n" +
                            "• No model is currently loaded\n" +
                            "• APCC is not running\n" +
                            "• Mount driver does not support CommandString\n\n" +
                            "Check the NINA log for details.",
                            "Query Failed",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                    }
                }
                finally
                {
                    button.Content = "Current Model";
                    button.IsEnabled = true;
                    Logger.Info("Button re-enabled");
                    Logger.Info("═══════════════════════════════════════════════════════");
                }
            }
            catch (Exception ex)
            {
                Logger.Error("═══════════════════════════════════════════════════════");
                Logger.Error($"EXCEPTION in GetCurrentModel_Click");
                Logger.Error($"  Type: {ex.GetType().Name}");
                Logger.Error($"  Message: {ex.Message}");
                Logger.Error($"  Stack: {ex.StackTrace}");
                Logger.Error("═══════════════════════════════════════════════════════");
                MessageBox.Show(
                    $"An error occurred:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void SelectDefaultAllSky_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "Select Default All-Sky Model",
                    Filter = "Pointing Model Files (*.pnt)|*.pnt|All Files (*.*)|*.*",
                    CheckFileExists = true
                };

                // Try to set initial directory from settings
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
                    // Walk up visual tree to find instruction DataContext
                    var button = sender as Button;
                    if (button != null)
                    {
                        DependencyObject parent = button;
                        while (parent != null)
                        {
                            parent = VisualTreeHelper.GetParent(parent);
                            var frameworkElement = parent as FrameworkElement;
                            if (frameworkElement?.DataContext is LoadAPModelInstruction instruction)
                            {
                                // Save to plugin settings (DefaultAllSkyModelPath is now read-only and reads from settings)
                                Properties.Settings.Default.DefaultAllSkyModel = dialog.FileName;
                                NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);
                                
                                Logger.Info($"Default all-sky model set to: {dialog.FileName}");
                                return;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error selecting default all-sky model: {ex.Message}");
                MessageBox.Show(
                    $"Failed to select model:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private async void GetCurrentModelForUseCurrent_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("Get button clicked (Use Current mode)");
                
                // Find the instruction instance
                var button = sender as Button;
                LoadAPModelInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is LoadAPModelInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find LoadAPModelInstruction in visual tree");
                    MessageBox.Show("Could not find instruction context", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Check if telescope mediator is available
                if (instruction.TelescopeMediator == null)
                {
                    Logger.Error("TelescopeMediator is null");
                    MessageBox.Show("Telescope mediator not available.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                // Check if telescope is connected
                var telescopeInfo = instruction.TelescopeMediator.GetInfo();
                if (!telescopeInfo.Connected)
                {
                    Logger.Warning("Mount is not connected");
                    MessageBox.Show(
                        "Mount Not Connected\n\nPlease connect your Astro-Physics mount in NINA's Equipment tab.",
                        "Mount Not Connected",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                // Show waiting message
                button.IsEnabled = false;
                button.Content = "Getting...";

                try
                {
                    // Create APCC service and query current model
                    var apccService = new APCCCommandService(instruction.TelescopeMediator);
                    string currentModel = await apccService.GetCurrentModelPathAsync(System.Threading.CancellationToken.None);
                    
                    if (!string.IsNullOrEmpty(currentModel))
                    {
                        // Store in plugin settings
                        Properties.Settings.Default.CurrentModelPath = currentModel;
                        NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);
                        
                        // Trigger property change notification
                        instruction.RefreshCurrentModelDisplay();
                        
                        Logger.Info($"Retrieved current model: {currentModel}");
                    }
                    else
                    {
                        Logger.Warning("Failed to retrieve current model");
                        MessageBox.Show(
                            "Failed to retrieve current model from APCC.\n\n" +
                            "Possible reasons:\n" +
                            "• No model is currently loaded\n" +
                            "• APCC is not running\n" +
                            "• Mount driver does not support CommandString",
                            "Query Failed",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                    }
                }
                finally
                {
                    button.Content = "Get";
                    button.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in GetCurrentModelForUseCurrent_Click: {ex.Message}");
                MessageBox.Show($"An error occurred:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadDecFromContainer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                LoadAPModelInstruction instruction = null;
                
                // Find the instruction
                if (button != null)
                {
                    DependencyObject parent = button;
                    
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is LoadAPModelInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find LoadAPModelInstruction in visual tree");
                    MessageBox.Show("Could not find instruction context", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Get declination from container
                var containerDec = instruction.TargetDeclination;
                
                if (containerDec.HasValue)
                {
                    instruction.TestDeclination = containerDec.Value;
                    Logger.Info($"Loaded declination {containerDec.Value:F2}° from target container");
                }
                else
                {
                    MessageBox.Show(
                        "No target container found.\n\n" +
                        "Place this instruction inside a target container such as:\n" +
                        "• Deep Sky Object Sequence\n" +
                        "• Basic Sequence Target\n" +
                        "• Any container with target coordinates",
                        "No Target Found",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in LoadDecFromContainer_Click: {ex.Message}");
                MessageBox.Show($"Error loading declination:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CheckAutoMatchFromContainer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("Check button clicked - starting model match check");
                
                var button = sender as Button;
                LoadAPModelInstruction instruction = null;
                TextBlock resultText = null;
                
                // Find the instruction by walking up the visual tree
                if (button != null)
                {
                    DependencyObject current = button;
                    while (current != null)
                    {
                        current = VisualTreeHelper.GetParent(current);
                        var fe = current as FrameworkElement;
                        if (fe?.DataContext is LoadAPModelInstruction inst)
                        {
                            instruction = inst;
                            Logger.Info($"Found instruction, TestDeclination={instruction.TestDeclination}");
                            break;
                        }
                    }
                    
                    // Now find the result TextBlock - walk up to find the parent StackPanel of the button's row
                    // then look for the sibling TextBlock with Tag="AutoCheckResultText"
                    current = button;
                    while (current != null)
                    {
                        current = VisualTreeHelper.GetParent(current);
                        if (current is StackPanel sp && sp.Orientation == Orientation.Vertical)
                        {
                            // Search this StackPanel's children for the result TextBlock
                            resultText = FindChildByTag<TextBlock>(sp, "AutoCheckResultText");
                            if (resultText != null)
                            {
                                Logger.Info("Found AutoCheckResultText TextBlock");
                                break;
                            }
                        }
                    }
                }
                
                if (instruction == null)
                {
                    Logger.Error("Could not find LoadAPModelInstruction in visual tree");
                    MessageBox.Show("Could not find instruction context", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                // Use TestDeclination (should be auto-populated from container)
                double? testDecValue = instruction.TestDeclination;
                
                // If not set, try to get from container
                if (!testDecValue.HasValue)
                {
                    Logger.Info("TestDeclination not set, trying TargetDeclination");
                    testDecValue = instruction.TargetDeclination;
                    if (testDecValue.HasValue)
                    {
                        instruction.TestDeclination = testDecValue.Value;
                        Logger.Info($"Set TestDeclination to {testDecValue.Value:F2}");
                    }
                }
                
                if (!testDecValue.HasValue)
                {
                    string msg = "No target declination available.\nPlace this instruction inside a target container.";
                    Logger.Warning(msg);
                    if (resultText != null)
                    {
                        resultText.Foreground = System.Windows.Media.Brushes.Orange;
                        resultText.Text = "✗ " + msg;
                    }
                    else
                    {
                        MessageBox.Show(msg, "No Target", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    return;
                }
                
                double testDec = testDecValue.Value;
                Logger.Info($"Checking model match for Dec={testDec:F2}°");
                
                // Get basic settings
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
                
                Logger.Info($"Settings: tolerance={tolerance}, minLines={minLines}, maxAge={maxAgeDays}, minPoints={minPoints}, extendedSearch={useExtendedSearch}");
                
                // Get database
                var database = APCCModelManagerV2Plugin.Database;
                if (database == null)
                {
                    string msg = "Model database not initialized.\nGo to plugin settings and click 'Refresh Now'.";
                    Logger.Error("Database is null");
                    if (resultText != null)
                    {
                        resultText.Foreground = System.Windows.Media.Brushes.Red;
                        resultText.Text = "✗ " + msg;
                    }
                    else
                    {
                        MessageBox.Show(msg, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    return;
                }
                
                if (database.Count == 0)
                {
                    string msg = $"No models loaded in database.\nGo to plugin settings and click 'Refresh Now'.";
                    Logger.Warning($"Database empty, FilesScanned={database.FilesScanned}");
                    if (resultText != null)
                    {
                        resultText.Foreground = System.Windows.Media.Brushes.Orange;
                        resultText.Text = "✗ " + msg;
                    }
                    else
                    {
                        MessageBox.Show(msg, "No Models", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    return;
                }
                
                Logger.Info($"Database has {database.Count} models");
                
                // Build extended criteria description for logging and display
                var extCriteriaList = new System.Collections.Generic.List<string>();
                if (checkAppmVersion) extCriteriaList.Add($"APPM={requiredAppmVersion}");
                if (checkMountType) extCriteriaList.Add($"Mount={requiredMountType}");
                if (checkMountFirmware) extCriteriaList.Add($"Firmware={requiredMountFirmware}");
                if (checkUserName) extCriteriaList.Add($"User={requiredUserName}");
                if (checkSiteLocation) extCriteriaList.Add($"Site={requiredSiteLocation}");
                if (checkTelescopeDesc) extCriteriaList.Add($"Scope={requiredTelescopeDesc}");
                if (checkSiteLatitude) extCriteriaList.Add($"Lat={requiredSiteLatitude:F2}±{siteLatTolerance}");
                if (checkSiteElevation) extCriteriaList.Add($"Elev={requiredSiteElevation:F0}±{siteElevTolerance}");
                string extCriteriaStr = extCriteriaList.Count > 0 ? string.Join(", ", extCriteriaList) : "(none)";
                
                // Find best match
                Models.PointingModel bestMatch;
                if (useExtendedSearch)
                {
                    Logger.Info($"Using extended criteria: {extCriteriaStr}");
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
                
                if (bestMatch != null)
                {
                    var lowerLines = bestMatch.GetLowerDecLines(testDec, tolerance);
                    var upperLines = bestMatch.GetUpperDecLines(testDec, tolerance);
                    
                    string resultMsg = $"✓ Match: {System.IO.Path.GetFileName(bestMatch.FilePath)}\n" +
                                      $"   Points: {bestMatch.TotalPoints}, Age: {bestMatch.AgeDays:F0} days\n" +
                                      $"   Below: {string.Join(", ", lowerLines.Select(d => $"{d:F1}°"))}\n" +
                                      $"   Above: {string.Join(", ", upperLines.Select(d => $"{d:F1}°"))}";
                    
                    if (useExtendedSearch)
                    {
                        resultMsg += $"\n   Extended: {extCriteriaStr}";
                    }
                    
                    Logger.Info($"Match found: {bestMatch.FileName}");
                    
                    if (resultText != null)
                    {
                        resultText.Foreground = System.Windows.Media.Brushes.LightGreen;
                        resultText.Text = resultMsg;
                    }
                    else
                    {
                        MessageBox.Show($"Match found!\n\n{bestMatch.FilePath}\n\nPoints: {bestMatch.TotalPoints}, Age: {bestMatch.AgeDays:F0} days", 
                            "Match Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    string resultMsg = $"✗ No match for Dec {testDec:F2}°\n" +
                                      $"   Criteria: age≤{maxAgeDays}d, pts≥{minPoints}, lines≥{minLines}";
                    
                    if (useExtendedSearch)
                    {
                        resultMsg += $"\n   Extended: {extCriteriaStr}";
                    }
                    
                    Logger.Info($"No match found for Dec {testDec:F2}°");
                    
                    if (resultText != null)
                    {
                        resultText.Foreground = System.Windows.Media.Brushes.Orange;
                        resultText.Text = resultMsg;
                    }
                    else
                    {
                        MessageBox.Show($"No matching model found for Dec {testDec:F2}°\n\n" +
                            $"Criteria:\n• Age ≤ {maxAgeDays} days\n• Points ≥ {minPoints}\n• Dec lines ≥ {minLines}", 
                            "No Match", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in CheckAutoMatchFromContainer: {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show($"Error checking match:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Find a child element by its Tag property
        /// </summary>
        private T FindChildByTag<T>(DependencyObject parent, string tag) where T : FrameworkElement
        {
            if (parent == null) return null;

            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                
                if (child is T element && element.Tag?.ToString() == tag)
                {
                    return element;
                }
                
                // Recurse into children
                var result = FindChildByTag<T>(child, tag);
                if (result != null)
                    return result;
            }
            
            return null;
        }
    }
}
