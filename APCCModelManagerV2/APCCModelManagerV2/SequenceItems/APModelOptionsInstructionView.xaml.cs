using System;
using System.ComponentModel.Composition;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using APCCModelManagerV2.Services;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;

namespace APCCModelManagerV2.SequenceItems
{
    [Export(typeof(ResourceDictionary))]
    public partial class APModelOptionsInstructionView : ResourceDictionary
    {
        public APModelOptionsInstructionView()
        {
            InitializeComponent();
        }

        private async void SetNow_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                var instruction = button?.DataContext as APModelOptionsInstruction;
                
                if (instruction == null)
                {
                    Logger.Error("APModelOptionsInstructionView: Could not find instruction context");
                    MessageBox.Show(
                        "Could not find instruction context",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                // Get telescope mediator via reflection from the instruction
                var telescopeMediatorField = typeof(APModelOptionsInstruction).GetField("_telescopeMediator", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var telescopeMediator = telescopeMediatorField?.GetValue(instruction) as ITelescopeMediator;

                if (telescopeMediator == null)
                {
                    Logger.Error("APModelOptionsInstructionView: Could not get telescope mediator");
                    MessageBox.Show(
                        "Telescope mediator not available",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                // Check if telescope is connected
                var telescopeInfo = telescopeMediator.GetInfo();
                if (!telescopeInfo.Connected)
                {
                    MessageBox.Show(
                        "Mount is not connected.\n\nPlease connect your mount in NINA's Equipment tab.",
                        "Mount Not Connected",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                // Check if at least one option is set
                if (instruction.PointingCorrectionOption == ModelOption.NoChange &&
                    instruction.TrackingRateCorrectionOption == ModelOption.NoChange &&
                    instruction.DecArcTrackingOption == ModelOption.NoChange)
                {
                    MessageBox.Show(
                        "No options selected to change.\n\nPlease set at least one option to Enable or Disable.",
                        "No Changes",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                // Create APCC service
                var apccService = new APCCCommandService(telescopeMediator);
                var ct = CancellationToken.None;

                var results = new StringBuilder();
                bool allSuccess = true;
                int changesApplied = 0;

                // Apply pointing correction if not set to NoChange
                if (instruction.PointingCorrectionOption != ModelOption.NoChange)
                {
                    bool enable = instruction.PointingCorrectionOption == ModelOption.Enable;
                    var (success, message) = await apccService.SetPointingCorrectionAsync(enable, false, ct);
                    
                    if (success)
                    {
                        results.AppendLine($"✓ Pointing Correction: {(enable ? "Enabled" : "Disabled")}");
                        changesApplied++;
                    }
                    else
                    {
                        results.AppendLine($"✗ Pointing Correction: Failed - {message}");
                        allSuccess = false;
                    }
                }

                // Apply tracking rate correction if not set to NoChange
                if (instruction.TrackingRateCorrectionOption != ModelOption.NoChange)
                {
                    bool enable = instruction.TrackingRateCorrectionOption == ModelOption.Enable;
                    var (success, message) = await apccService.SetTrackingRateCorrectionAsync(enable, false, ct);
                    
                    if (success)
                    {
                        results.AppendLine($"✓ Tracking Rate Correction: {(enable ? "Enabled" : "Disabled")}");
                        changesApplied++;
                    }
                    else
                    {
                        results.AppendLine($"✗ Tracking Rate Correction: Failed - {message}");
                        allSuccess = false;
                    }
                }

                // Apply Dec Arc tracking if not set to NoChange
                if (instruction.DecArcTrackingOption != ModelOption.NoChange)
                {
                    bool enable = instruction.DecArcTrackingOption == ModelOption.Enable;
                    var (success, message) = await apccService.SetDecArcTrackingAsync(enable, false, ct);
                    
                    if (success)
                    {
                        results.AppendLine($"✓ Dec Arc Tracking: {(enable ? "Enabled" : "Disabled")}");
                        changesApplied++;
                    }
                    else
                    {
                        results.AppendLine($"✗ Dec Arc Tracking: Failed - {message}");
                        allSuccess = false;
                    }
                }

                // Show result message box
                string title = allSuccess ? "Success" : "Partial Failure";
                MessageBoxImage icon = allSuccess ? MessageBoxImage.Information : MessageBoxImage.Warning;
                
                string summary = allSuccess 
                    ? $"All {changesApplied} option(s) applied successfully.\n\n"
                    : $"Some options failed to apply.\n\n";
                
                MessageBox.Show(
                    summary + results.ToString(),
                    title,
                    MessageBoxButton.OK,
                    icon);

                Logger.Info($"APModelOptionsInstruction Set Now: {(allSuccess ? "Success" : "Partial failure")} - {changesApplied} changes applied");
            }
            catch (Exception ex)
            {
                Logger.Error($"APModelOptionsInstructionView SetNow_Click error: {ex.Message}");
                MessageBox.Show(
                    $"Error applying model options:\n\n{ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
