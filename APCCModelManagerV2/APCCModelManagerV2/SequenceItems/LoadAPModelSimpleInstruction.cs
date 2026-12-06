using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Sequencer.SequenceItem;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Core.Utility;
using NINA.Sequencer.Validations;
using APCCModelManagerV2.Services;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Simple sequence instruction to load an Astro-Physics pointing model.
    /// This version does not contain failure instructions - it simply throws on failure.
    /// </summary>
    [ExportMetadata("Name", "AP Load Model Simple")]
    [ExportMetadata("Description", "Load an Astro-Physics pointing model file via APCC (simple version without failure handling)")]
    [ExportMetadata("Icon", "TelescopeSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class LoadAPModelSimpleInstruction : SequenceItem, IValidatable
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public LoadAPModelSimpleInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
        }

        private LoadAPModelSimpleInstruction(LoadAPModelSimpleInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            return new LoadAPModelSimpleInstruction(this)
            {
                ModelFilePath = ModelFilePath,
                SelectionMode = SelectionMode,
                AutoCreateIfMissing = AutoCreateIfMissing,
                TestDeclination = TestDeclination
            };
        }

        // Expose telescope mediator for the view to use
        public ITelescopeMediator TelescopeMediator => _telescopeMediator;

        #region Properties

        private string _modelFilePath = string.Empty;
        [JsonProperty]
        public string ModelFilePath
        {
            get => _modelFilePath;
            set
            {
                _modelFilePath = value;
                RaisePropertyChanged();
            }
        }

        private ModelSelectionMode _selectionMode = ModelSelectionMode.Manual;
        [JsonProperty]
        public ModelSelectionMode SelectionMode
        {
            get => _selectionMode;
            set
            {
                _selectionMode = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(IsDisabledMode));
                RaisePropertyChanged(nameof(IsManualMode));
                RaisePropertyChanged(nameof(IsAutomaticMode));
                RaisePropertyChanged(nameof(IsDefaultAllSkyMode));
                RaisePropertyChanged(nameof(IsUseCurrentMode));
            }
        }

        private bool _autoCreateIfMissing = false;
        [JsonProperty]
        public bool AutoCreateIfMissing
        {
            get => _autoCreateIfMissing;
            set
            {
                _autoCreateIfMissing = value;
                RaisePropertyChanged();
            }
        }

        public bool IsDisabledMode => SelectionMode == ModelSelectionMode.Disabled;
        public bool IsManualMode => SelectionMode == ModelSelectionMode.Manual;
        public bool IsAutomaticMode => SelectionMode == ModelSelectionMode.Automatic;
        public bool IsDefaultAllSkyMode => SelectionMode == ModelSelectionMode.DefaultAllSky;
        public bool IsUseCurrentMode => SelectionMode == ModelSelectionMode.UseCurrent;

        // Always get the current default all-sky model from plugin settings
        public string DefaultAllSkyModelPath
        {
            get
            {
                return Properties.Settings.Default.DefaultAllSkyModel ?? string.Empty;
            }
        }

        // Get the current model path that was retrieved by AP Get Current Model
        public string CurrentModelPathFromSettings
        {
            get
            {
                string path = Properties.Settings.Default.CurrentModelPath;
                return string.IsNullOrWhiteSpace(path) ? "(Not yet retrieved)" : path;
            }
        }

        /// <summary>
        /// Notifies the UI to refresh the CurrentModelPath display
        /// </summary>
        public void RefreshCurrentModelDisplay()
        {
            RaisePropertyChanged(nameof(CurrentModelPathFromSettings));
        }

        private double? _testDeclination = null;
        [JsonProperty]
        public double? TestDeclination
        {
            get => _testDeclination;
            set
            {
                _testDeclination = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(TestDeclinationDisplay));
            }
        }

        /// <summary>
        /// Declination used for automatic model selection. The live target of the parent
        /// container always wins; the saved TestDeclination is only a fallback for when the
        /// instruction is not inside a target container.
        /// </summary>
        public double? EffectiveDeclination => TargetDeclination ?? TestDeclination;

        public string TestDeclinationDisplay
        {
            get
            {
                var dec = EffectiveDeclination;
                return dec.HasValue ? dec.Value.ToString("F2") : "(No target)";
            }
        }

        public override void AfterParentChanged()
        {
            base.AfterParentChanged();
            
            var containerDec = TargetDeclination;
            if (containerDec.HasValue)
            {
                TestDeclination = containerDec.Value;
                Logger.Info($"LoadAPModelSimple: Auto-populated declination {containerDec.Value:F2}° from container");
            }
            
            RaisePropertyChanged(nameof(TestDeclinationDisplay));
            Validate();
        }

        public void LoadDeclinationFromContainer()
        {
            var containerDec = TargetDeclination;
            if (containerDec.HasValue)
            {
                TestDeclination = containerDec.Value;
                Logger.Info($"LoadAPModelSimple: Loaded declination {containerDec.Value:F2}° from container");
            }
            else
            {
                Logger.Warning("LoadAPModelSimple: No target container found to load declination from");
            }
        }

        public double? TargetDeclination
        {
            get
            {
                try
                {
                    object currentParent = Parent;
                    int depth = 0;
                    
                    while (currentParent != null && depth < 20)
                    {
                        depth++;
                        var parentType = currentParent.GetType();

                        double? dec = TryExtractDecFromObject(currentParent, depth);
                        if (dec.HasValue)
                        {
                            return dec;
                        }

                        var parentProp = parentType.GetProperty("Parent");
                        if (parentProp != null)
                        {
                            currentParent = parentProp.GetValue(currentParent);
                        }
                        else
                        {
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error($"Error getting target declination: {ex.Message}");
                }

                return null;
            }
        }

        private double? TryExtractDecFromObject(object obj, int depth)
        {
            if (obj == null) return null;
            
            var dec = TryGetDecDirect(obj);
            if (dec.HasValue) return dec;

            dec = TryGetDecFromPath(obj, "Coordinates");
            if (dec.HasValue) return dec;

            dec = TryGetDecFromInputCoordinates(obj);
            if (dec.HasValue) return dec;

            dec = TryGetDecFromTargetProperty(obj, "Target");
            if (dec.HasValue) return dec;

            dec = TryGetDecFromPath(obj, "DSO", "Coordinates");
            if (dec.HasValue) return dec;

            dec = TryGetDecFromPath(obj, "DeepSkyObject", "Coordinates");
            if (dec.HasValue) return dec;

            return null;
        }

        private double? TryGetDecDirect(object obj)
        {
            try
            {
                var decProp = obj.GetType().GetProperty("Dec");
                if (decProp != null)
                {
                    var val = decProp.GetValue(obj);
                    if (val is double d) return d;
                }

                var declinationProp = obj.GetType().GetProperty("Declination");
                if (declinationProp != null)
                {
                    var val = declinationProp.GetValue(obj);
                    if (val is double d) return d;
                }
            }
            catch (Exception ex) { Logger.Debug($"Declination reflection probe failed: {ex.Message}"); }
            return null;
        }

        private double? TryGetDecFromInputCoordinates(object obj)
        {
            try
            {
                var inputCoordsProp = obj.GetType().GetProperty("InputCoordinates");
                if (inputCoordsProp != null)
                {
                    var inputCoords = inputCoordsProp.GetValue(obj);
                    if (inputCoords != null)
                    {
                        var coordsProp = inputCoords.GetType().GetProperty("Coordinates");
                        if (coordsProp != null)
                        {
                            var coords = coordsProp.GetValue(inputCoords);
                            if (coords != null)
                            {
                                return TryGetDecDirect(coords);
                            }
                        }
                        
                        var dec = TryGetDecDirect(inputCoords);
                        if (dec.HasValue) return dec;
                    }
                }
            }
            catch (Exception ex) { Logger.Debug($"Declination reflection probe failed: {ex.Message}"); }
            return null;
        }

        private double? TryGetDecFromTargetProperty(object obj, string targetPropName)
        {
            try
            {
                var targetProp = obj.GetType().GetProperty(targetPropName);
                if (targetProp != null)
                {
                    var target = targetProp.GetValue(obj);
                    if (target != null)
                    {
                        var dec = TryGetDecFromInputCoordinates(target);
                        if (dec.HasValue) return dec;

                        dec = TryGetDecFromPath(target, "Coordinates");
                        if (dec.HasValue) return dec;

                        dec = TryGetDecDirect(target);
                        if (dec.HasValue) return dec;
                    }
                }
            }
            catch (Exception ex) { Logger.Debug($"Declination reflection probe failed: {ex.Message}"); }
            return null;
        }

        private double? TryGetDecFromPath(object obj, params string[] propertyPath)
        {
            try
            {
                object current = obj;
                foreach (var propName in propertyPath)
                {
                    if (current == null) return null;
                    var prop = current.GetType().GetProperty(propName);
                    if (prop == null) return null;
                    current = prop.GetValue(current);
                }
                
                if (current != null)
                {
                    return TryGetDecDirect(current);
                }
            }
            catch (Exception ex) { Logger.Debug($"Declination reflection probe failed: {ex.Message}"); }
            return null;
        }

        public string TargetDeclinationDisplay
        {
            get
            {
                var dec = TargetDeclination;
                return dec.HasValue ? $"{dec.Value:F2}°" : "(No target container found)";
            }
        }

        #endregion

        public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            try
            {
                // Check if disabled
                if (SelectionMode == ModelSelectionMode.Disabled)
                {
                    Logger.Info("LoadAPModelSimple: Disabled mode - skipping execution");
                    progress?.Report(new ApplicationStatus { Status = "AP Load Model Simple: Disabled - skipping" });
                    return;
                }

                // Check telescope connection
                var telescopeInfo = _telescopeMediator.GetInfo();
                if (!telescopeInfo.Connected)
                {
                    throw new SequenceEntityFailedException("Mount is not connected. Please connect your mount before running this instruction.");
                }

                progress?.Report(new ApplicationStatus { Status = "Preparing to load pointing model..." });

                string modelToLoad = string.Empty;

                // Determine which model to load
                if (SelectionMode == ModelSelectionMode.Manual)
                {
                    if (string.IsNullOrWhiteSpace(ModelFilePath))
                    {
                        throw new SequenceEntityFailedException("No model file specified. Please select a model file.");
                    }

                    if (!File.Exists(ModelFilePath))
                    {
                        throw new SequenceEntityFailedException($"Model file not found: {ModelFilePath}");
                    }

                    modelToLoad = ModelFilePath;
                    Logger.Info($"Manual mode: Loading model {modelToLoad}");
                }
                else if (SelectionMode == ModelSelectionMode.DefaultAllSky)
                {
                    string defaultModel = DefaultAllSkyModelPath;
                    
                    if (string.IsNullOrWhiteSpace(defaultModel))
                    {
                        throw new SequenceEntityFailedException("No default all-sky model configured. Please set one in plugin settings.");
                    }
                    
                    if (!File.Exists(defaultModel))
                    {
                        throw new SequenceEntityFailedException($"Default all-sky model file not found: {defaultModel}");
                    }
                    
                    modelToLoad = defaultModel;
                    Logger.Info($"Default All-Sky mode: Loading model {modelToLoad}");
                }
                else if (SelectionMode == ModelSelectionMode.UseCurrent)
                {
                    string currentModel = Properties.Settings.Default.CurrentModelPath;
                    
                    if (string.IsNullOrWhiteSpace(currentModel))
                    {
                        throw new SequenceEntityFailedException("No current model available. Please run 'AP Get Current Model' instruction first.");
                    }
                    
                    if (!File.Exists(currentModel))
                    {
                        throw new SequenceEntityFailedException($"Current model file not found: {currentModel}");
                    }
                    
                    modelToLoad = currentModel;
                    Logger.Info($"Use Current mode: Loading model {modelToLoad}");
                }
                else if (SelectionMode == ModelSelectionMode.Automatic)
                {
                    double? decToUse = EffectiveDeclination;
                    
                    if (!decToUse.HasValue)
                    {
                        throw new SequenceEntityFailedException(
                            "No declination available for automatic model selection.\n" +
                            "Place this instruction inside a target container.");
                    }
                    
                    double targetDec = decToUse.Value;
                    Logger.Info($"Automatic mode: Searching for best model for Dec {targetDec:F2}°");
                    
                    // Get basic settings
                    double tolerance = Properties.Settings.Default.TargetDecTolerance;
                    int minLines = Properties.Settings.Default.MinMatchingLines;
                    int maxAgeDays = Properties.Settings.Default.ModelExpirationDays;
                    int minPoints = Properties.Settings.Default.MinPointCount;
                    
                    // Get extended criteria settings
                    bool checkAppmVersion = Properties.Settings.Default.CheckAppmVersion;
                    string requiredAppmVersion = Properties.Settings.Default.RequiredAppmVersion;
                    bool checkMountType = Properties.Settings.Default.CheckMountType;
                    string requiredMountType = Properties.Settings.Default.RequiredMountType;
                    bool checkMountFirmware = Properties.Settings.Default.CheckMountFirmware;
                    string requiredMountFirmware = Properties.Settings.Default.RequiredMountFirmware;
                    bool checkUserName = Properties.Settings.Default.CheckUserName;
                    string requiredUserName = Properties.Settings.Default.RequiredUserName;
                    bool checkSiteLocation = Properties.Settings.Default.CheckSiteLocation;
                    string requiredSiteLocation = Properties.Settings.Default.RequiredSiteLocation;
                    bool checkTelescopeDesc = Properties.Settings.Default.CheckTelescopeDesc;
                    string requiredTelescopeDesc = Properties.Settings.Default.RequiredTelescopeDesc;
                    bool checkSiteLatitude = Properties.Settings.Default.CheckSiteLatitude;
                    double requiredSiteLatitude = Properties.Settings.Default.RequiredSiteLatitude;
                    double siteLatTolerance = Properties.Settings.Default.SiteLatitudeTolerance;
                    bool checkSiteElevation = Properties.Settings.Default.CheckSiteElevation;
                    double requiredSiteElevation = Properties.Settings.Default.RequiredSiteElevation;
                    double siteElevTolerance = Properties.Settings.Default.SiteElevationTolerance;
                    
                    // Build extended criteria description for logging
                    var extCriteriaList = new System.Collections.Generic.List<string>();
                    if (checkAppmVersion) extCriteriaList.Add($"APPM={requiredAppmVersion}");
                    if (checkMountType) extCriteriaList.Add($"Mount={requiredMountType}");
                    if (checkMountFirmware) extCriteriaList.Add($"Firmware={requiredMountFirmware}");
                    if (checkUserName) extCriteriaList.Add($"User={requiredUserName}");
                    if (checkSiteLocation) extCriteriaList.Add($"Site={requiredSiteLocation}");
                    if (checkTelescopeDesc) extCriteriaList.Add($"Scope={requiredTelescopeDesc}");
                    if (checkSiteLatitude) extCriteriaList.Add($"Lat={requiredSiteLatitude:F2}±{siteLatTolerance}");
                    if (checkSiteElevation) extCriteriaList.Add($"Elev={requiredSiteElevation:F0}±{siteElevTolerance}");
                    
                    var database = APCCModelManagerV2Plugin.Database;
                    if (database == null || database.Count == 0)
                    {
                        throw new SequenceEntityFailedException(
                            "Model database is empty or not loaded.\n" +
                            "Please refresh the database in plugin settings.");
                    }
                    
                    // Check if any extended criteria are enabled
                    bool useExtendedSearch = checkAppmVersion || checkMountType || checkMountFirmware ||
                                            checkUserName || checkSiteLocation || checkTelescopeDesc ||
                                            checkSiteLatitude || checkSiteElevation;
                    
                    Models.PointingModel bestMatch;
                    
                    if (useExtendedSearch)
                    {
                        Logger.Info($"Automatic mode: Using extended criteria: {string.Join(", ", extCriteriaList)}");
                        bestMatch = database.FindBestMatchExtended(
                            targetDec, tolerance, minLines, maxAgeDays, minPoints,
                            checkAppmVersion, requiredAppmVersion,
                            checkMountType, requiredMountType,
                            checkMountFirmware, requiredMountFirmware,
                            checkUserName, requiredUserName,
                            checkSiteLocation, requiredSiteLocation,
                            checkTelescopeDesc, requiredTelescopeDesc,
                            checkSiteLatitude, requiredSiteLatitude, siteLatTolerance,
                            checkSiteElevation, requiredSiteElevation, siteElevTolerance);
                    }
                    else
                    {
                        bestMatch = database.FindBestMatch(targetDec, tolerance, minLines, maxAgeDays, minPoints);
                    }
                    
                    if (bestMatch != null)
                    {
                        modelToLoad = bestMatch.FilePath;
                        Logger.Info($"Automatic mode: Found best match {bestMatch.FileName} with {bestMatch.TotalPoints} points");
                    }
                    else
                    {
                        string defaultModel = DefaultAllSkyModelPath;
                        
                        if (!string.IsNullOrWhiteSpace(defaultModel) && File.Exists(defaultModel))
                        {
                            modelToLoad = defaultModel;
                            Logger.Warning($"Automatic mode: No model matches Dec {targetDec:F2}°. Falling back to default all-sky model.");
                        }
                        else
                        {
                            throw new SequenceEntityFailedException(
                                $"No suitable model found for Dec {targetDec:F2}°.\n" +
                                "Consider creating a model for this declination range or setting a default all-sky model.");
                        }
                    }
                }

                progress?.Report(new ApplicationStatus { Status = $"Loading model: {Path.GetFileName(modelToLoad)}" });

                var apccService = new APCCCommandService(_telescopeMediator);
                bool debugMode = Properties.Settings.Default.DebugMode;
                
                var (success, message) = await apccService.LoadModelAsync(modelToLoad, debugMode, token);

                if (!success)
                {
                    throw new SequenceEntityFailedException($"Failed to load model: {message}");
                }

                Logger.Info($"Successfully loaded model: {modelToLoad}");

                progress?.Report(new ApplicationStatus 
                { 
                    Status = $"Model loaded successfully: {Path.GetFileName(modelToLoad)}" 
                });
            }
            catch (SequenceEntityFailedException)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                // Let NINA see the cancellation so the item is not marked finished
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error($"Error loading AP model: {ex.Message}");
                throw new SequenceEntityFailedException($"Failed to load AP model: {ex.Message}", ex);
            }
        }

        public IList<string> Issues { get; set; } = new List<string>();

        public bool Validate()
        {
            var issues = new List<string>();

            if (SelectionMode == ModelSelectionMode.Disabled)
            {
                Issues = issues;
                RaisePropertyChanged(nameof(Issues));
                return true;
            }

            var telescopeInfo = _telescopeMediator?.GetInfo();
            if (telescopeInfo == null || !telescopeInfo.Connected)
            {
                issues.Add("Mount is not connected");
            }
            else
            {
                // Check if it's an AP mount - log warning but don't add to issues
                string driverInfo = telescopeInfo.DriverInfo?.ToLower() ?? "";
                string mountName = telescopeInfo.Name?.ToLower() ?? "";
                
                bool isApMount = driverInfo.Contains("astro-physics") || 
                                 driverInfo.Contains("astrophysics") || 
                                 driverInfo.Contains("ap v2") ||
                                 mountName.Contains("astro-physics") ||
                                 mountName.Contains("astrophysics");
                
                if (!isApMount)
                {
                    Logger.Warning("LoadAPModelSimpleInstruction: Connected mount may not be an Astro-Physics mount");
                }
            }

            switch (SelectionMode)
            {
                case ModelSelectionMode.Manual:
                    if (string.IsNullOrWhiteSpace(ModelFilePath))
                    {
                        issues.Add("No model file selected");
                    }
                    else if (!File.Exists(ModelFilePath))
                    {
                        issues.Add("Selected model file does not exist");
                    }
                    break;

                case ModelSelectionMode.DefaultAllSky:
                    if (string.IsNullOrWhiteSpace(DefaultAllSkyModelPath))
                    {
                        issues.Add("No default all-sky model configured in plugin settings");
                    }
                    else if (!File.Exists(DefaultAllSkyModelPath))
                    {
                        issues.Add("Default all-sky model file does not exist");
                    }
                    break;

                case ModelSelectionMode.UseCurrent:
                    string currentModel = Properties.Settings.Default.CurrentModelPath;
                    if (string.IsNullOrWhiteSpace(currentModel))
                    {
                        issues.Add("No current model stored - run 'AP Get Current Model' first");
                    }
                    else if (!File.Exists(currentModel))
                    {
                        issues.Add("Stored current model file does not exist");
                    }
                    break;

                case ModelSelectionMode.Automatic:
                    double? dec = EffectiveDeclination;
                    if (!dec.HasValue)
                    {
                        issues.Add("No target declination available for automatic selection");
                    }
                    
                    var database = APCCModelManagerV2Plugin.Database;
                    if (database == null || database.Count == 0)
                    {
                        issues.Add("Model database is empty - refresh in plugin settings");
                    }
                    break;
            }

            Issues = issues;
            RaisePropertyChanged(nameof(Issues));
            return issues.Count == 0;
        }

        public override string ToString()
        {
            string modeInfo = SelectionMode switch
            {
                ModelSelectionMode.Disabled => "Disabled",
                ModelSelectionMode.Manual => string.IsNullOrWhiteSpace(ModelFilePath) ? "Manual (no file)" : $"Manual: {Path.GetFileName(ModelFilePath)}",
                ModelSelectionMode.Automatic => "Automatic",
                ModelSelectionMode.DefaultAllSky => "Default All-Sky",
                ModelSelectionMode.UseCurrent => "Use Current",
                _ => "(Unknown)"
            };

            return $"Category: {Category}, Item: AP Load Model Simple - {modeInfo}";
        }
    }
}
