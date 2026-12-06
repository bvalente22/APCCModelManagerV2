using System;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using NINA.Core.Utility;

namespace APCCModelManagerV2
{
    /// <summary>
    /// Plugin options page. Everything on it binds to the plugin's settings properties and to
    /// <see cref="ViewModels.OptionsPageViewModel"/> (APCCModelManagerV2Plugin.OptionsPage);
    /// the code-behind only starts/stops the status timer and opens links.
    /// </summary>
    [Export(typeof(ResourceDictionary))]
    public partial class Options : ResourceDictionary
    {
        public Options()
        {
            InitializeComponent();
        }

        private static ViewModels.OptionsPageViewModel PageOf(object sender) =>
            ((sender as FrameworkElement)?.DataContext as APCCModelManagerV2Plugin)?.OptionsPage;

        private void DatabaseSection_Loaded(object sender, RoutedEventArgs e) => PageOf(sender)?.Start();

        private void DatabaseSection_Unloaded(object sender, RoutedEventArgs e) => PageOf(sender)?.Stop();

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
