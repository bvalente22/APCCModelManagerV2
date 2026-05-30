using System;
using System.ComponentModel.Composition;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NINA.Core.Utility;
using APCCModelManagerV2.Services;

namespace APCCModelManagerV2.SequenceItems
{
    [Export(typeof(ResourceDictionary))]
    public partial class APGetCurrentModelInstructionView : ResourceDictionary
    {
        public APGetCurrentModelInstructionView()
        {
            InitializeComponent();
        }

        private async void GetCurrentModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("AP Get Current Model: Get button clicked");
                
                // Find the instruction instance
                var button = sender as Button;
                APGetCurrentModelInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APGetCurrentModelInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find APGetCurrentModelInstruction in visual tree");
                    MessageBox.Show(
                        "Could not find instruction context",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                // Check if telescope mediator is available
                if (instruction.TelescopeMediator == null)
                {
                    Logger.Error("TelescopeMediator is null");
                    MessageBox.Show(
                        "Telescope mediator not available.",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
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
                        instruction.RetrievedModelPath = currentModel;
                        
                        // Also store in plugin settings
                        Properties.Settings.Default.CurrentModelPath = currentModel;
                        NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);
                        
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
                Logger.Error($"Error in GetCurrentModel_Click: {ex.Message}");
                MessageBox.Show(
                    $"An error occurred:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void ClearCurrentModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("AP Get Current Model: Clear button clicked");
                
                // Find the instruction instance
                var button = sender as Button;
                APGetCurrentModelInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APGetCurrentModelInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find APGetCurrentModelInstruction in visual tree");
                    return;
                }

                // Clear the retrieved model path
                instruction.RetrievedModelPath = string.Empty;
                
                // Also clear from plugin settings
                Properties.Settings.Default.CurrentModelPath = string.Empty;
                NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);
                
                Logger.Info("Cleared current model path");
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in ClearCurrentModel_Click: {ex.Message}");
            }
        }
    }
}
