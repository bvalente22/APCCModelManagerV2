using System;
using System.ComponentModel.Composition;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using NINA.Core.Utility;

namespace APCCModelManagerV2.SequenceItems
{
    [Export(typeof(ResourceDictionary))]
    public partial class APModelRefreshInstructionView : ResourceDictionary
    {
        public APModelRefreshInstructionView()
        {
            InitializeComponent();
        }

        private void SelectModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "Select Default All-Sky Model File",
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
                    // Find instruction instance
                    var button = sender as Button;
                    if (button != null)
                    {
                        DependencyObject parent = button;
                        while (parent != null)
                        {
                            parent = VisualTreeHelper.GetParent(parent);
                            var frameworkElement = parent as FrameworkElement;
                            if (frameworkElement?.DataContext is APModelRefreshInstruction instruction)
                            {
                                instruction.SetDefaultAllSkyModelPath(dialog.FileName);
                                Logger.Info($"APModelRefreshInstruction: Selected model file: {dialog.FileName}");
                                return;
                            }
                        }
                    }
                    
                    Logger.Warning("APModelRefreshInstruction: Could not find instruction in visual tree");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APModelRefreshInstruction: Error browsing for model file: {ex.Message}");
                MessageBox.Show(
                    $"Failed to open file browser:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void RefreshAge_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Find instruction instance and refresh the age display
                var button = sender as Button;
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APModelRefreshInstruction instruction)
                        {
                            instruction.RefreshAgeDisplay();
                            Logger.Debug("APModelRefreshInstruction: Refreshed model age display");
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"APModelRefreshInstruction: Error refreshing age display: {ex.Message}");
            }
        }
    }
}
