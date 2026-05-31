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
    public partial class LoadAPModelSimpleInstructionView : ResourceDictionary
    {
        public LoadAPModelSimpleInstructionView()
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
                    string defaultPath = @"C:\ProgramData\Astro-Physics\APCC\Models\";
                    if (System.IO.Directory.Exists(defaultPath))
                    {
                        dialog.InitialDirectory = defaultPath;
                    }
                }

                if (dialog.ShowDialog() == true)
                {
                    var button = sender as Button;
                    if (button != null)
                    {
                        DependencyObject parent = button;
                        while (parent != null)
                        {
                            parent = VisualTreeHelper.GetParent(parent);
                            var frameworkElement = parent as FrameworkElement;
                            if (frameworkElement?.DataContext is LoadAPModelSimpleInstruction instruction)
                            {
                                instruction.ModelFilePath = dialog.FileName;
                                Logger.Info($"Selected model file: {dialog.FileName}");
                                return;
                            }
                        }
                    }
                    
                    Logger.Warning("Could not find LoadAPModelSimpleInstruction in visual tree");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error browsing for model file: {ex.Message}");
                MessageBox.Show($"Failed to open file browser:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void GetCurrentModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                LoadAPModelSimpleInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is LoadAPModelSimpleInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    MessageBox.Show("Could not find instruction context", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                if (instruction.TelescopeMediator == null)
                {
                    MessageBox.Show("Telescope mediator not available.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                var telescopeInfo = instruction.TelescopeMediator.GetInfo();
                
                if (!telescopeInfo.Connected)
                {
                    MessageBox.Show("Mount is not connected.\n\nPlease connect your mount first.",
                        "Mount Not Connected", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var apccService = new APCCCommandService(instruction.TelescopeMediator);
                
                string currentModelPath = await apccService.GetCurrentModelPathAsync(default);

                if (string.IsNullOrEmpty(currentModelPath))
                {
                    MessageBox.Show("Could not get current model from mount.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                instruction.ModelFilePath = currentModelPath;
                Logger.Info($"Got current model: {currentModelPath}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Error getting current model: {ex.Message}");
                MessageBox.Show($"Error getting current model:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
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
                    Properties.Settings.Default.DefaultAllSkyModel = dialog.FileName;
                    Properties.Settings.Default.Save();
                    
                    Logger.Info($"Set default all-sky model: {dialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error selecting default all-sky model: {ex.Message}");
                MessageBox.Show($"Error:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void GetCurrentModelForUseCurrent_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                LoadAPModelSimpleInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is LoadAPModelSimpleInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    MessageBox.Show("Could not find instruction context", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                if (instruction.TelescopeMediator == null)
                {
                    MessageBox.Show("Telescope mediator not available.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                var telescopeInfo = instruction.TelescopeMediator.GetInfo();
                
                if (!telescopeInfo.Connected)
                {
                    MessageBox.Show("Mount is not connected.\n\nPlease connect your mount first.",
                        "Mount Not Connected", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var apccService = new APCCCommandService(instruction.TelescopeMediator);
                
                string currentModelPath = await apccService.GetCurrentModelPathAsync(default);

                if (string.IsNullOrEmpty(currentModelPath))
                {
                    MessageBox.Show("Could not get current model from mount.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                Properties.Settings.Default.CurrentModelPath = currentModelPath;
                Properties.Settings.Default.Save();
                
                instruction.RefreshCurrentModelDisplay();
                Logger.Info($"Stored current model for Use Current mode: {currentModelPath}");
                
                MessageBox.Show($"Current model retrieved and stored:\n\n{System.IO.Path.GetFileName(currentModelPath)}",
                    "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Logger.Error($"Error getting current model: {ex.Message}");
                MessageBox.Show($"Error getting current model:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CheckAutoMatchFromContainer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("Check button clicked - starting model match check");
                
                var button = sender as Button;
                LoadAPModelSimpleInstruction instruction = null;
                TextBlock resultText = null;
                
                if (button != null)
                {
                    DependencyObject current = button;
                    while (current != null)
                    {
                        current = VisualTreeHelper.GetParent(current);
                        var fe = current as FrameworkElement;
                        if (fe?.DataContext is LoadAPModelSimpleInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                    
                    current = button;
                    while (current != null)
                    {
                        current = VisualTreeHelper.GetParent(current);
                        if (current is StackPanel sp && sp.Orientation == Orientation.Vertical)
                        {
                            resultText = FindChildByTag<TextBlock>(sp, "AutoCheckResultText");
                            if (resultText != null) break;
                        }
                    }
                }
                
                if (instruction == null)
                {
                    Logger.Error("Could not find LoadAPModelSimpleInstruction in visual tree");
                    MessageBox.Show("Could not find instruction context", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                double? testDecValue = instruction.TestDeclination;
                
                if (!testDecValue.HasValue)
                {
                    testDecValue = instruction.TargetDeclination;
                    if (testDecValue.HasValue)
                    {
                        instruction.TestDeclination = testDecValue.Value;
                    }
                }
                
                if (!testDecValue.HasValue)
                {
                    string msg = "No target declination available.\nPlace this instruction inside a target container.";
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
                
                var database = APCCModelManagerV2Plugin.Database;
                if (database == null)
                {
                    string msg = "Model database not initialized.\nGo to plugin settings and click 'Refresh Now'.";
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
                    string msg = "No models loaded in database.\nGo to plugin settings and click 'Refresh Now'.";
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
                    
                    if (resultText != null)
                    {
                        resultText.Foreground = System.Windows.Media.Brushes.Orange;
                        resultText.Text = resultMsg;
                    }
                    else
                    {
                        MessageBox.Show($"No matching model found for Dec {testDec:F2}°", 
                            "No Match", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in CheckAutoMatchFromContainer: {ex.Message}");
                MessageBox.Show($"Error checking match:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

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
                
                var result = FindChildByTag<T>(child, tag);
                if (result != null)
                    return result;
            }
            
            return null;
        }
    }
}
