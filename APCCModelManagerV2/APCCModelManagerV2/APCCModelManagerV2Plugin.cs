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
                ModelExpirationDays = 90;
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
            bool autoScan = AutoScanOnStartup;

            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    if (!System.IO.Directory.Exists(basePath))
                    {
                        Logger.Warning($"APCCModelManagerV2: Model folder does not exist: {basePath}");
                        return;
                    }

                    // The scan also sets up the folder watcher, so it runs even when auto-scan is off.
                    Logger.Info(autoScan
                        ? $"APCCModelManagerV2: Auto-scanning model database from: {basePath}"
                        : "APCCModelManagerV2: Auto-scan on startup is disabled, initializing folder watcher only");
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

        #region Plugin Options

        public string ModelBasePath
        {
            get => Properties.Settings.Default.ModelBasePath;
            set
            {
                string oldPath = Properties.Settings.Default.ModelBasePath;
                Properties.Settings.Default.ModelBasePath = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
                
                // Prompt to refresh database if path changed
                if (!string.IsNullOrEmpty(oldPath) && oldPath != value && System.IO.Directory.Exists(value))
                {
                    // Use dispatcher to show dialog on UI thread
                    System.Windows.Application.Current?.Dispatcher?.BeginInvoke(new System.Action(() =>
                    {
                        var result = MessageBox.Show(
                            "Model folder has changed.\n\nWould you like to refresh the model database now?",
                            "Refresh Database?",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);
                        
                        if (result == MessageBoxResult.Yes)
                        {
                            _modelDatabase?.RefreshDatabase(value, ModelExpirationDays);
                            Logger.Info($"APCCModelManagerV2: Database refreshed after folder change: {_modelDatabase?.Count ?? 0} models");
                        }
                    }));
                }
            }
        }

        public int ModelExpirationDays
        {
            get => Properties.Settings.Default.ModelExpirationDays;
            set
            {
                Properties.Settings.Default.ModelExpirationDays = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string DefaultAllSkyModel
        {
            get => Properties.Settings.Default.DefaultAllSkyModel;
            set
            {
                Properties.Settings.Default.DefaultAllSkyModel = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public double TargetDecTolerance
        {
            get => Properties.Settings.Default.TargetDecTolerance;
            set
            {
                Properties.Settings.Default.TargetDecTolerance = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public int MinMatchingLines
        {
            get => Properties.Settings.Default.MinMatchingLines;
            set
            {
                Properties.Settings.Default.MinMatchingLines = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public int MinPointCount
        {
            get => Properties.Settings.Default.MinPointCount;
            set
            {
                Properties.Settings.Default.MinPointCount = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool DebugMode
        {
            get => Properties.Settings.Default.DebugMode;
            set
            {
                Properties.Settings.Default.DebugMode = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string CurrentModelPath
        {
            get => Properties.Settings.Default.CurrentModelPath;
            set
            {
                Properties.Settings.Default.CurrentModelPath = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool AutoScanOnStartup
        {
            get => Properties.Settings.Default.AutoScanOnStartup;
            set
            {
                Properties.Settings.Default.AutoScanOnStartup = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        /// <summary>
        /// How often (seconds) the folder monitor polls for .pnt changes. Default 30.
        /// </summary>
        public int PollingIntervalSeconds
        {
            get => Properties.Settings.Default.PollingIntervalSeconds;
            set
            {
                Properties.Settings.Default.PollingIntervalSeconds = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        #endregion

        #region Extended Criteria Properties

        public bool CheckAppmVersion
        {
            get => Properties.Settings.Default.CheckAppmVersion;
            set
            {
                Properties.Settings.Default.CheckAppmVersion = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string RequiredAppmVersion
        {
            get => Properties.Settings.Default.RequiredAppmVersion;
            set
            {
                Properties.Settings.Default.RequiredAppmVersion = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool CheckMountType
        {
            get => Properties.Settings.Default.CheckMountType;
            set
            {
                Properties.Settings.Default.CheckMountType = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string RequiredMountType
        {
            get => Properties.Settings.Default.RequiredMountType;
            set
            {
                Properties.Settings.Default.RequiredMountType = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool CheckMountFirmware
        {
            get => Properties.Settings.Default.CheckMountFirmware;
            set
            {
                Properties.Settings.Default.CheckMountFirmware = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string RequiredMountFirmware
        {
            get => Properties.Settings.Default.RequiredMountFirmware;
            set
            {
                Properties.Settings.Default.RequiredMountFirmware = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool CheckUserName
        {
            get => Properties.Settings.Default.CheckUserName;
            set
            {
                Properties.Settings.Default.CheckUserName = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string RequiredUserName
        {
            get => Properties.Settings.Default.RequiredUserName;
            set
            {
                Properties.Settings.Default.RequiredUserName = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool CheckSiteLocation
        {
            get => Properties.Settings.Default.CheckSiteLocation;
            set
            {
                Properties.Settings.Default.CheckSiteLocation = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string RequiredSiteLocation
        {
            get => Properties.Settings.Default.RequiredSiteLocation;
            set
            {
                Properties.Settings.Default.RequiredSiteLocation = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool CheckTelescopeDesc
        {
            get => Properties.Settings.Default.CheckTelescopeDesc;
            set
            {
                Properties.Settings.Default.CheckTelescopeDesc = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public string RequiredTelescopeDesc
        {
            get => Properties.Settings.Default.RequiredTelescopeDesc;
            set
            {
                Properties.Settings.Default.RequiredTelescopeDesc = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool CheckSiteLatitude
        {
            get => Properties.Settings.Default.CheckSiteLatitude;
            set
            {
                Properties.Settings.Default.CheckSiteLatitude = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public double RequiredSiteLatitude
        {
            get => Properties.Settings.Default.RequiredSiteLatitude;
            set
            {
                Properties.Settings.Default.RequiredSiteLatitude = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public double SiteLatitudeTolerance
        {
            get => Properties.Settings.Default.SiteLatitudeTolerance;
            set
            {
                Properties.Settings.Default.SiteLatitudeTolerance = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool CheckSiteElevation
        {
            get => Properties.Settings.Default.CheckSiteElevation;
            set
            {
                Properties.Settings.Default.CheckSiteElevation = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public double RequiredSiteElevation
        {
            get => Properties.Settings.Default.RequiredSiteElevation;
            set
            {
                Properties.Settings.Default.RequiredSiteElevation = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public double SiteElevationTolerance
        {
            get => Properties.Settings.Default.SiteElevationTolerance;
            set
            {
                Properties.Settings.Default.SiteElevationTolerance = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

        public bool TryFilenameForAging
        {
            get => Properties.Settings.Default.TryFilenameForAging;
            set
            {
                Properties.Settings.Default.TryFilenameForAging = value;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                RaisePropertyChanged();
            }
        }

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
