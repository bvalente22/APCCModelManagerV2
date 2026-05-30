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
    public partial class APHorizonLimitInstructionView : ResourceDictionary
    {
        public APHorizonLimitInstructionView()
        {
            InitializeComponent();
        }

        private async void ApplyNow_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("AP Set Horizon Limit: Apply Now clicked");
                
                // Find the instruction instance
                var button = sender as Button;
                APHorizonLimitInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APHorizonLimitInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find APHorizonLimitInstruction in visual tree");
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
                string originalContent = button.Content?.ToString() ?? "Apply Now";
                button.Content = "Applying...";

                try
                {
                    // Use APCC service to set horizon limits
                    var apccService = new APCCCommandService(instruction.TelescopeMediator);
                    var (success, message) = await apccService.SetHorizonLimitsAsync(
                        instruction.EnableHorizonLimits, 
                        false, // Don't show debug message boxes from service
                        System.Threading.CancellationToken.None);

                    string statusText = instruction.EnableHorizonLimits ? "enabled" : "disabled";
                    
                    if (success)
                    {
                        instruction.LastResult = $"Horizon limits {statusText} successfully";
                        Logger.Info($"AP Set Horizon Limit: Horizon limits {statusText} successfully");
                        
                        MessageBox.Show(
                            $"Horizon limits have been {statusText}.",
                            "Success",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                    else
                    {
                        instruction.LastResult = $"Failed: {message}";
                        Logger.Warning($"AP Set Horizon Limit: Failed to set horizon limits - {message}");
                        
                        MessageBox.Show(
                            $"Failed to set horizon limits:\n\n{message}",
                            "Error",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }
                finally
                {
                    button.Content = originalContent;
                    button.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in ApplyNow_Click: {ex.Message}");
                MessageBox.Show(
                    $"An error occurred:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private async void GetStatus_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("AP Set Horizon Limit: Get Status clicked");
                
                // Find the instruction instance
                var button = sender as Button;
                APHorizonLimitInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APHorizonLimitInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find APHorizonLimitInstruction in visual tree");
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
                string originalContent = button.Content?.ToString() ?? "Get Status";
                button.Content = "Querying...";

                try
                {
                    // Use APCC service to get horizon limits status
                    var apccService = new APCCCommandService(instruction.TelescopeMediator);
                    bool? status = await apccService.GetHorizonLimitsStatusAsync(System.Threading.CancellationToken.None);
                    
                    if (status.HasValue)
                    {
                        string statusText = status.Value ? "ENABLED" : "DISABLED";
                        instruction.LastResult = $"Current status: Horizon limits are {statusText}";
                        Logger.Info($"AP Set Horizon Limit: Current status is {statusText}");
                    }
                    else
                    {
                        instruction.LastResult = "Could not determine current status";
                        Logger.Warning("AP Set Horizon Limit: Could not determine current status");
                    }
                }
                finally
                {
                    button.Content = originalContent;
                    button.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in GetStatus_Click: {ex.Message}");
                MessageBox.Show(
                    $"An error occurred:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
