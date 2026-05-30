using System;
using System.ComponentModel.Composition;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NINA.Core.Utility;

namespace APCCModelManagerV2.SequenceItems
{
    [Export(typeof(ResourceDictionary))]
    public partial class APSetDefaultAllSkyModelInstructionView : ResourceDictionary
    {
        public APSetDefaultAllSkyModelInstructionView()
        {
            InitializeComponent();
        }

        private void RefreshDisplay_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("AP Set Default AllSky Model: Refresh button clicked");
                
                // Find the instruction instance
                var button = sender as Button;
                APSetDefaultAllSkyModelInstruction instruction = null;
                
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APSetDefaultAllSkyModelInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("Could not find APSetDefaultAllSkyModelInstruction in visual tree");
                    return;
                }

                // Refresh the display from current settings
                instruction.RefreshDisplay();
                
                Logger.Info($"Refreshed display: {instruction.CurrentDefaultAllSkyModel}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Error in RefreshDisplay_Click: {ex.Message}");
            }
        }
    }
}
