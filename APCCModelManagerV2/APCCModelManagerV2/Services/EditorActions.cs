using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using NINA.Equipment.Interfaces.Mediator;
using Notification = NINA.Core.Utility.Notification.Notification;

namespace APCCModelManagerV2.Services
{
    /// <summary>
    /// Small pieces shared by the instruction editors' buttons. Problems are reported as
    /// NINA notifications rather than modal pop-ups.
    /// </summary>
    public static class EditorActions
    {
        /// <summary>Lets the user pick a .pnt file, starting in the model folder. Null if cancelled.</summary>
        public static string PickModelFile(string title)
        {
            var dialog = new OpenFileDialog
            {
                Title = title,
                Filter = "Pointing Model Files (*.pnt)|*.pnt|All Files (*.*)|*.*",
                CheckFileExists = true
            };

            string basePath = Properties.Settings.Default.ModelBasePath;
            if (!string.IsNullOrEmpty(basePath) && Directory.Exists(basePath))
                dialog.InitialDirectory = basePath;

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        /// <summary>True when the mount is connected; otherwise shows a notification.</summary>
        public static bool EnsureMountConnected(ITelescopeMediator telescopeMediator)
        {
            if (telescopeMediator?.GetInfo()?.Connected == true)
                return true;

            Notification.ShowWarning("Mount is not connected - connect the Astro-Physics mount in NINA's Equipment tab first");
            return false;
        }

        /// <summary>Asks APCC for the loaded model; null (with a notification) on failure.</summary>
        public static async Task<string> QueryCurrentModelAsync(ITelescopeMediator telescopeMediator)
        {
            if (!EnsureMountConnected(telescopeMediator))
                return null;

            string currentModel = await new APCCCommandService(telescopeMediator).GetCurrentModelPathAsync(CancellationToken.None);
            if (string.IsNullOrEmpty(currentModel))
            {
                Notification.ShowWarning("Could not get the current model from APCC (no model loaded, APCC not running, or the driver doesn't support CommandString). See the NINA log.");
                return null;
            }
            return currentModel;
        }
    }
}
