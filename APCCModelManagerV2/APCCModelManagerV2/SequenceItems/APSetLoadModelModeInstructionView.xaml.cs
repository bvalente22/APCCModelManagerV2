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
    public partial class APSetLoadModelModeInstructionView : ResourceDictionary
    {
        public APSetLoadModelModeInstructionView()
        {
            InitializeComponent();
        }

        private async void SetNow_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                APSetLoadModelModeInstruction instruction = null;

                // Find the instruction in the visual tree
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APSetLoadModelModeInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("APSetLoadModelModeInstructionView: Could not find instruction in visual tree");
                    MessageBox.Show("Could not find instruction context", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Execute the mode change immediately (now async)
                Logger.Info($"APSetLoadModelModeInstructionView: Set Now clicked, mode = {instruction.TargetMode}");
                await instruction.SetModeOnTargetInstructions(null);

                // Show result to user if there's a message
                if (!string.IsNullOrEmpty(instruction.LastResult))
                {
                    if (instruction.LastResult.StartsWith("✓"))
                    {
                        // Success - just let the UI show the result
                        Logger.Info($"APSetLoadModelModeInstructionView: {instruction.LastResult}");
                    }
                    else
                    {
                        // Error or warning - optionally show a message box
                        Logger.Warning($"APSetLoadModelModeInstructionView: {instruction.LastResult}");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APSetLoadModelModeInstructionView: Error in SetNow_Click: {ex.Message}");
                MessageBox.Show($"Error setting mode:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ManualOption_Checked(object sender, RoutedEventArgs e)
        {
            try
            {
                var radioButton = sender as RadioButton;
                if (radioButton == null) return;

                APSetLoadModelModeInstruction instruction = null;

                // Find the instruction in the visual tree
                DependencyObject parent = radioButton;
                while (parent != null)
                {
                    parent = VisualTreeHelper.GetParent(parent);
                    var frameworkElement = parent as FrameworkElement;
                    if (frameworkElement?.DataContext is APSetLoadModelModeInstruction inst)
                    {
                        instruction = inst;
                        break;
                    }
                }

                if (instruction == null) return;

                // Set the ManualOption based on which radio button was checked
                string tag = radioButton.Tag?.ToString();
                if (tag == "CurrentModel")
                {
                    instruction.ManualOption = ManualModeOption.CurrentModel;
                    Logger.Info("APSetLoadModelModeInstructionView: Manual option set to CurrentModel");
                }
                else if (tag == "SpecifiedModel")
                {
                    instruction.ManualOption = ManualModeOption.SpecifiedModel;
                    Logger.Info("APSetLoadModelModeInstructionView: Manual option set to SpecifiedModel");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APSetLoadModelModeInstructionView: Error in ManualOption_Checked: {ex.Message}");
            }
        }

        private void SelectModel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                APSetLoadModelModeInstruction instruction = null;

                // Find the instruction in the visual tree
                if (button != null)
                {
                    DependencyObject parent = button;
                    while (parent != null)
                    {
                        parent = VisualTreeHelper.GetParent(parent);
                        var frameworkElement = parent as FrameworkElement;
                        if (frameworkElement?.DataContext is APSetLoadModelModeInstruction inst)
                        {
                            instruction = inst;
                            break;
                        }
                    }
                }

                if (instruction == null)
                {
                    Logger.Error("APSetLoadModelModeInstructionView: Could not find instruction in visual tree");
                    MessageBox.Show("Could not find instruction context", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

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
                    instruction.ManualModelPath = dialog.FileName;
                    Logger.Info($"APSetLoadModelModeInstructionView: Selected model file: {dialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APSetLoadModelModeInstructionView: Error in SelectModel_Click: {ex.Message}");
                MessageBox.Show($"Error selecting model file:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
