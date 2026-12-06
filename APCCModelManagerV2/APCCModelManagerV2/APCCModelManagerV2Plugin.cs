using NINA.Plugin;
using NINA.Plugin.Interfaces;
using NINA.Core.Utility;
using System.ComponentModel.Composition;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using APCCModelManagerV2.Models;

namespace APCCModelManagerV2
{
    /// <summary>
    /// This class exports the IPluginManifest interface and will be used by NINA to 
    /// show the plugin in the plugin manager.
    /// </summary>
    [Export(typeof(IPluginManifest))]
    public class APCCModelManagerV2Plugin : PluginBase, INotifyPropertyChanged
    {
        private static ModelDatabase _modelDatabase;

        [ImportingConstructor]
        public APCCModelManagerV2Plugin()
        {
            Logger.Info("APCCModelManagerV2: Plugin constructor starting...");
            
            if (Properties.Settings.Default.UpgradeSettings)
            {
                Properties.Settings.Default.Upgrade();
                Properties.Settings.Default.UpgradeSettings = false;
                CoreUtil.SaveSettings(Properties.Settings.Default);
            }
            
            // Initialize plugin options with defaults if not set
            if (string.IsNullOrEmpty(ModelBasePath))
            {
                ModelBasePath = @"C:\ProgramData\Astro-Physics\APCC\Models\";
                Logger.Info($"APCCModelManagerV2: Set default ModelBasePath: {ModelBasePath}");
            }
            
            if (ModelExpirationDays == 0)
            {
                ModelExpirationDays = 365;
            }

            if (TargetDecTolerance == 0)
            {
                TargetDecTolerance = 2.0;
            }

            if (MinMatchingLines == 0)
            {
                MinMatchingLines = 2;
            }

            if (MinPointCount == 0)
            {
                MinPointCount = 20;
            }

            if (PollingIntervalSeconds == 0)
            {
                PollingIntervalSeconds = 30;
            }

            // Initialize the model database
            _modelDatabase = new ModelDatabase();
            Logger.Info($"APCCModelManagerV2: Model database instance created");

            OptionsPage = new ViewModels.OptionsPageViewModel(this);
            
            Logger.Info("APCCModelManagerV2: Plugin initialization complete");
        }

        /// <summary>
        /// Scans the model folder (which also starts folder monitoring) on a background thread,
        /// so a large model folder does not hold up NINA's startup.
        /// </summary>
        public override System.Threading.Tasks.Task Initialize()
        {
            string basePath = ModelBasePath;
            int expirationDays = ModelExpirationDays;

            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    if (!System.IO.Directory.Exists(basePath))
                    {
                        Logger.Warning($"APCCModelManagerV2: Model folder does not exist: {basePath}");
                        return;
                    }

                    // The scan also starts folder monitoring, so it always runs at startup.
                    Logger.Info($"APCCModelManagerV2: Scanning model database from: {basePath}");
                    _modelDatabase.RefreshDatabase(basePath, expirationDays);
                    Logger.Info($"APCCModelManagerV2: Database initialized with {_modelDatabase.Count} models from {_modelDatabase.FilesScanned} files");
                }
                catch (System.Exception ex)
                {
                    Logger.Error($"APCCModelManagerV2: Startup model scan failed: {ex.Message}");
                }
            });

            return System.Threading.Tasks.Task.CompletedTask;
        }

        public override System.Threading.Tasks.Task Teardown()
        {
            _modelDatabase?.Dispose();
            return System.Threading.Tasks.Task.CompletedTask;
        }

        /// <summary>
        /// Gets the shared model database instance
        /// </summary>
        public static ModelDatabase Database => _modelDatabase;

        /// <summary>Database panel, pickers, buttons and Test Match of the options page.</summary>
        public ViewModels.OptionsPageViewModel OptionsPage { get; }

        #region Plugin Options

        // Every option is stored in Properties.Settings (user.config); each setter saves
        // and notifies the options page.
        private static Properties.Settings S => Properties.Settings.Default;

        private void Saved([CallerMemberName] string propertyName = null)
        {
            CoreUtil.SaveSettings(S);
            RaisePropertyChanged(propertyName);
        }

        public string ModelBasePath
        {
            get => S.ModelBasePath;
            set
            {
                string oldPath = S.ModelBasePath;
                S.ModelBasePath = value;
                Saved();

                // Offer to rescan when the folder changes (the box updates on lost focus,
                // so this doesn't fire for every keystroke)
                if (!string.IsNullOrEmpty(oldPath) && oldPath != value && System.IO.Directory.Exists(value))
                {
                    System.Windows.Application.Current?.Dispatcher?.BeginInvoke(new System.Action(() =>
                    {
                        var result = MessageBox.Show(
                            "Model folder has changed.\n\nWould you like to refresh the model database now?",
                            "Refresh Database?",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);

                        if (result == MessageBoxResult.Yes)
                        {
                            OptionsPage.RefreshDatabaseCommand.Execute(null);
                        }
                    }));
                }
            }
        }

        public int ModelExpirationDays { get => S.ModelExpirationDays; set { S.ModelExpirationDays = value; Saved(); } }
        public string DefaultAllSkyModel { get => S.DefaultAllSkyModel; set { S.DefaultAllSkyModel = value; Saved(); } }
        public double TargetDecTolerance { get => S.TargetDecTolerance; set { S.TargetDecTolerance = value; Saved(); } }
        public int MinMatchingLines { get => S.MinMatchingLines; set { S.MinMatchingLines = value; Saved(); } }
        public int MinPointCount { get => S.MinPointCount; set { S.MinPointCount = value; Saved(); } }
        public bool DebugMode { get => S.DebugMode; set { S.DebugMode = value; Saved(); } }
        public string CurrentModelPath { get => S.CurrentModelPath; set { S.CurrentModelPath = value; Saved(); } }

        /// <summary>How often (seconds) the folder monitor polls for .pnt changes. Default 30.</summary>
        public int PollingIntervalSeconds { get => S.PollingIntervalSeconds; set { S.PollingIntervalSeconds = value; Saved(); } }

        #endregion

        #region Extended Criteria Properties

        public bool CheckAppmVersion { get => S.CheckAppmVersion; set { S.CheckAppmVersion = value; Saved(); } }
        public string RequiredAppmVersion { get => S.RequiredAppmVersion; set { S.RequiredAppmVersion = value; Saved(); } }
        public bool CheckMountType { get => S.CheckMountType; set { S.CheckMountType = value; Saved(); } }
        public string RequiredMountType { get => S.RequiredMountType; set { S.RequiredMountType = value; Saved(); } }
        public bool CheckMountFirmware { get => S.CheckMountFirmware; set { S.CheckMountFirmware = value; Saved(); } }
        public string RequiredMountFirmware { get => S.RequiredMountFirmware; set { S.RequiredMountFirmware = value; Saved(); } }
        public bool CheckUserName { get => S.CheckUserName; set { S.CheckUserName = value; Saved(); } }
        public string RequiredUserName { get => S.RequiredUserName; set { S.RequiredUserName = value; Saved(); } }
        public bool CheckSiteLocation { get => S.CheckSiteLocation; set { S.CheckSiteLocation = value; Saved(); } }
        public string RequiredSiteLocation { get => S.RequiredSiteLocation; set { S.RequiredSiteLocation = value; Saved(); } }
        public bool CheckTelescopeDesc { get => S.CheckTelescopeDesc; set { S.CheckTelescopeDesc = value; Saved(); } }
        public string RequiredTelescopeDesc { get => S.RequiredTelescopeDesc; set { S.RequiredTelescopeDesc = value; Saved(); } }
        public bool CheckSiteLatitude { get => S.CheckSiteLatitude; set { S.CheckSiteLatitude = value; Saved(); } }
        public double RequiredSiteLatitude { get => S.RequiredSiteLatitude; set { S.RequiredSiteLatitude = value; Saved(); } }
        public double SiteLatitudeTolerance { get => S.SiteLatitudeTolerance; set { S.SiteLatitudeTolerance = value; Saved(); } }
        public bool CheckSiteElevation { get => S.CheckSiteElevation; set { S.CheckSiteElevation = value; Saved(); } }
        public double RequiredSiteElevation { get => S.RequiredSiteElevation; set { S.RequiredSiteElevation = value; Saved(); } }
        public double SiteElevationTolerance { get => S.SiteElevationTolerance; set { S.SiteElevationTolerance = value; Saved(); } }
        public bool TryFilenameForAging { get => S.TryFilenameForAging; set { S.TryFilenameForAging = value; Saved(); } }

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected void RaisePropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion
    }
}
