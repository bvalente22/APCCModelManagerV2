using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Container;
using NINA.Sequencer.Container.ExecutionStrategy;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Trigger;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Core.Utility;
using NINA.Sequencer.Validations;
using APCCModelManagerV2.Services;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Model selection modes for AP Load Model instruction
    /// </summary>
    public enum ModelSelectionMode
    {
        Disabled = 0,
        Manual = 1,
        Automatic = 2,
        DefaultAllSky = 3,
        UseCurrent = 4,
        SkipToInstructions = 5
    }

    /// <summary>
    /// Sequence instruction to load an Astro-Physics pointing model.
    /// Uses the SequenceItem + ISequenceContainer pattern for a cleaner instructions-only container.
    /// </summary>
    [ExportMetadata("Name", "AP Load Model")]
    [ExportMetadata("Description", "Load an Astro-Physics pointing model file via APCC. Contains failure instructions that run if loading fails.")]
    [ExportMetadata("Icon", "TelescopeSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceContainer))]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class LoadAPModelInstruction : SequenceItem, ISequenceContainer, IValidatable
    {
        private readonly ITelescopeMediator _telescopeMediator;
        private bool _lastLoadWasSuccessful = false;

        [ImportingConstructor]
        public LoadAPModelInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
            
            // Initialize inner instruction container
            Instructions = new InstructionContainer();
            Instructions.AttachNewParent(Parent);
            Instructions.PseudoParent = this;
        }

        private LoadAPModelInstruction(LoadAPModelInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            var clone = new LoadAPModelInstruction(this)
            {
                ModelFilePath = ModelFilePath,
                SelectionMode = SelectionMode,
                AutoCreateIfMissing = AutoCreateIfMissing,
                TestDeclination = TestDeclination
            };
            
            // Clone the instructions container
            clone.Instructions = (InstructionContainer)Instructions.Clone();
            clone.Instructions.AttachNewParent(clone.Parent);
            clone.Instructions.PseudoParent = clone;
            
            return clone;
        }

        // Expose telescope mediator for the view to use
        public ITelescopeMediator TelescopeMediator => _telescopeMediator;

        #region Inner Container

        /// <summary>
        /// Inner container that holds the failure/skip instructions.
        /// This allows us to have a container UI without triggers and conditions.
        /// </summary>
        [JsonProperty]
        public InstructionContainer Instructions { get; set; }

        #endregion

        #region ISequenceContainer Implementation

        /// <summary>
        /// Exposes Items from the inner Instructions container
        /// </summary>
        public IList<ISequenceItem> Items => Instructions?.Items;

        public bool IsExpanded
        {
            get => Instructions?.IsExpanded ?? true;
            set
            {
                if (Instructions != null)
                    Instructions.IsExpanded = value;
            }
        }

        public int Iterations
        {
            get => Instructions?.Iterations ?? 1;
            set
            {
                if (Instructions != null)
                    Instructions.Iterations = value;
            }
        }

        public IExecutionStrategy Strategy => Instructions?.Strategy;

        public void Add(ISequenceItem item)
        {
            Instructions?.Add(item);
            RaisePropertyChanged(nameof(FailureInstructionCount));
        }

        public void MoveUp(ISequenceItem item)
        {
            Instructions?.MoveUp(item);
        }

        public void MoveDown(ISequenceItem item)
        {
            Instructions?.MoveDown(item);
        }

        public bool Remove(ISequenceItem item)
        {
            var result = Instructions?.Remove(item) ?? false;
            RaisePropertyChanged(nameof(FailureInstructionCount));
            return result;
        }

        public bool Remove(ISequenceCondition item)
        {
            return Instructions?.Remove(item) ?? false;
        }

        public bool Remove(ISequenceTrigger item)
        {
            return Instructions?.Remove(item) ?? false;
        }

        public void ResetAll()
        {
            Instructions?.ResetAll();
            // Resets Status to CREATED but leaves a DISABLED instruction disabled
            base.ResetProgress();
        }

        public Task Interrupt()
        {
            return Instructions?.Interrupt() ?? Task.CompletedTask;
        }

        public ICollection<ISequenceItem> GetItemsSnapshot()
        {
            return Instructions?.GetItemsSnapshot() ?? new List<ISequenceItem>();
        }

        #endregion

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
                RaisePropertyChanged(nameof(IsSkipToInstructionsMode));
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
        public bool IsSkipToInstructionsMode => SelectionMode == ModelSelectionMode.SkipToInstructions;

        // Always get the current default all-sky model from plugin settings
        public string DefaultAllSkyModelPath
        {
            get
            {
                // Always use the current setting from the plugin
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
        /// <summary>
        /// Test declination for checking model matches.
        /// Auto-populated from target container when instruction is placed in sequence.
        /// </summary>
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

        /// <summary>
        /// Display string for the declination automatic selection will use (live target first)
        /// </summary>
        public string TestDeclinationDisplay
        {
            get
            {
                var dec = EffectiveDeclination;
                return dec.HasValue ? dec.Value.ToString("F2") : "(No target)";
            }
        }

        /// <summary>
        /// Called when the parent container changes - auto-populate declination
        /// </summary>
        public override void AfterParentChanged()
        {
            base.AfterParentChanged();
            
            // Update the inner container's parent
            if (Instructions != null)
            {
                Instructions.AttachNewParent(Parent);
                Instructions.PseudoParent = this;
                
                // Also update child items
                foreach (var item in Instructions.Items)
                {
                    item.AfterParentChanged();
                }
            }
            
            // Auto-populate TestDeclination from the target container
            var containerDec = TargetDeclination;
            if (containerDec.HasValue)
            {
                TestDeclination = containerDec.Value;
                Logger.Info($"LoadAPModelInstruction: Auto-populated declination {containerDec.Value:F2}° from container");
            }
            
            // Notify UI to update display
            RaisePropertyChanged(nameof(TestDeclinationDisplay));
        }

        /// <summary>
        /// Gets the target declination from the parent Deep Sky Object container, if available
        /// </summary>
        public double? TargetDeclination
        {
            get
            {
                try
                {
                    // Walk up the parent chain looking for a DSO container
                    var container = Parent;
                    while (container != null)
                    {
                        if (container is IDeepSkyObjectContainer dsoContainer)
                        {
                            var target = dsoContainer.Target;
                            if (target?.InputCoordinates?.Coordinates != null)
                            {
                                return target.InputCoordinates.Coordinates.Dec;
                            }
                        }
                        container = container.Parent;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Debug($"LoadAPModelInstruction: Could not get target declination: {ex.Message}");
                }
                return null;
            }
        }

        /// <summary>
        /// Display string for target declination from container
        /// </summary>
        public string TargetDeclinationFromContainer
        {
            get
            {
                var dec = TargetDeclination;
                return dec.HasValue ? $"{dec.Value:F2}°" : "(No target container found)";
            }
        }

        /// <summary>
        /// Whether the last load attempt was successful
        /// </summary>
        public bool LastLoadWasSuccessful
        {
            get => _lastLoadWasSuccessful;
            private set
            {
                _lastLoadWasSuccessful = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>
        /// Number of failure instructions in the container
        /// </summary>
        public int FailureInstructionCount => Items?.Count ?? 0;

        #endregion

        public override void ResetProgress()
        {
            base.ResetProgress();
            if (Instructions != null)
            {
                Instructions.ResetAll();
                foreach (var item in Instructions.Items)
                {
                    item.ResetProgress();
                }
            }
        }

        public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            try
            {
                // Check if disabled
                if (SelectionMode == ModelSelectionMode.Disabled)
                {
                    Logger.Info("LoadAPModelInstruction: Disabled mode - skipping execution");
                    progress?.Report(new ApplicationStatus { Status = "AP Load Model: Disabled - skipping" });
                    LastLoadWasSuccessful = true; // Don't run failure instructions
                    return;
                }

                // Skip to Instructions mode - just run the contained instructions directly
                if (SelectionMode == ModelSelectionMode.SkipToInstructions)
                {
                    Logger.Info("LoadAPModelInstruction: Skip to Instructions mode - running contained instructions");
                    progress?.Report(new ApplicationStatus { Status = "AP Load Model: Running instructions..." });
                    
                    // Execute contained instructions
                    await ExecuteContainedInstructions(progress, token);
                    
                    LastLoadWasSuccessful = true;
                    return;
                }

                // Check telescope connection
                var telescopeInfo = _telescopeMediator.GetInfo();
                if (!telescopeInfo.Connected)
                {
                    Logger.Warning("LoadAPModelInstruction: Mount not connected");
                    progress?.Report(new ApplicationStatus { Status = "Mount not connected - executing failure instructions" });
                    LastLoadWasSuccessful = false;
                    await ExecuteFailureInstructions(progress, token);
                    return;
                }

                progress?.Report(new ApplicationStatus { Status = "Preparing to load pointing model..." });

                string modelToLoad = string.Empty;
                bool loadFailed = false;
                string failureReason = string.Empty;

                // Determine which model to load
                if (SelectionMode == ModelSelectionMode.Manual)
                {
                    if (string.IsNullOrWhiteSpace(ModelFilePath))
                    {
                        loadFailed = true;
                        failureReason = "No model file specified";
                    }
                    else if (!File.Exists(ModelFilePath))
                    {
                        loadFailed = true;
                        failureReason = $"Model file not found: {ModelFilePath}";
                    }
                    else
                    {
                        modelToLoad = ModelFilePath;
                        Logger.Info($"Manual mode: Loading model {modelToLoad}");
                    }
                }
                else if (SelectionMode == ModelSelectionMode.DefaultAllSky)
                {
                    string defaultModel = DefaultAllSkyModelPath;
                    
                    if (string.IsNullOrWhiteSpace(defaultModel))
                    {
                        loadFailed = true;
                        failureReason = "No default all-sky model configured";
                    }
                    else if (!File.Exists(defaultModel))
                    {
                        loadFailed = true;
                        failureReason = $"Default all-sky model not found: {defaultModel}";
                    }
                    else
                    {
                        modelToLoad = defaultModel;
                        Logger.Info($"Default All-Sky mode: Loading model {modelToLoad}");
                    }
                }
                else if (SelectionMode == ModelSelectionMode.UseCurrent)
                {
                    string currentModel = Properties.Settings.Default.CurrentModelPath;
                    
                    if (string.IsNullOrWhiteSpace(currentModel))
                    {
                        loadFailed = true;
                        failureReason = "No current model available - run 'AP Get Current Model' first";
                    }
                    else if (!File.Exists(currentModel))
                    {
                        loadFailed = true;
                        failureReason = $"Current model file not found: {currentModel}";
                    }
                    else
                    {
                        modelToLoad = currentModel;
                        Logger.Info($"Use Current mode: Loading model {modelToLoad}");
                    }
                }
                else if (SelectionMode == ModelSelectionMode.Automatic)
                {
                    // Live target declination wins; saved TestDeclination is only a fallback
                    double? decToUse = EffectiveDeclination;
                    
                    if (!decToUse.HasValue)
                    {
                        loadFailed = true;
                        failureReason = "No declination available for automatic model selection";
                    }
                    else
                    {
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
                        var extCriteriaList = new List<string>();
                        if (checkAppmVersion) extCriteriaList.Add($"APPM={requiredAppmVersion}");
                        if (checkMountType) extCriteriaList.Add($"Mount={requiredMountType}");
                        if (checkMountFirmware) extCriteriaList.Add($"Firmware={requiredMountFirmware}");
                        if (checkUserName) extCriteriaList.Add($"User={requiredUserName}");
                        if (checkSiteLocation) extCriteriaList.Add($"Site={requiredSiteLocation}");
                        if (checkTelescopeDesc) extCriteriaList.Add($"Scope={requiredTelescopeDesc}");
                        if (checkSiteLatitude) extCriteriaList.Add($"Lat={requiredSiteLatitude:F2}±{siteLatTolerance:F2}");
                        if (checkSiteElevation) extCriteriaList.Add($"Elev={requiredSiteElevation:F0}±{siteElevTolerance:F0}");
                        
                        string extCriteriaDesc = extCriteriaList.Count > 0 ? string.Join(", ", extCriteriaList) : "(none)";
                        Logger.Info($"Extended criteria: {extCriteriaDesc}");
                        
                        var database = APCCModelManagerV2Plugin.Database;
                        if (database == null || database.Count == 0)
                        {
                            loadFailed = true;
                            failureReason = "Model database is empty";
                        }
                        else
                        {
                            var bestModel = database.FindBestMatchExtended(
                                targetDec, tolerance, minLines, maxAgeDays, minPoints,
                                checkAppmVersion, requiredAppmVersion,
                                checkMountType, requiredMountType,
                                checkMountFirmware, requiredMountFirmware,
                                checkUserName, requiredUserName,
                                checkSiteLocation, requiredSiteLocation,
                                checkTelescopeDesc, requiredTelescopeDesc,
                                checkSiteLatitude, requiredSiteLatitude, siteLatTolerance,
                                checkSiteElevation, requiredSiteElevation, siteElevTolerance);
                            
                            if (bestModel == null)
                            {
                                loadFailed = true;
                                failureReason = $"No suitable model found for Dec {targetDec:F2}° with extended criteria: {extCriteriaDesc}";
                                Logger.Warning(failureReason);
                            }
                            else
                            {
                                modelToLoad = bestModel.FilePath;
                                Logger.Info($"Automatic mode: Selected model {modelToLoad}");
                            }
                        }
                    }
                }

                // Handle load failure
                if (loadFailed)
                {
                    Logger.Warning($"LoadAPModelInstruction: {failureReason}. Executing failure instructions.");
                    progress?.Report(new ApplicationStatus { Status = failureReason + " - executing failure instructions" });
                    LastLoadWasSuccessful = false;
                    await ExecuteFailureInstructions(progress, token);
                    return;
                }

                // Load the model via APCC
                var apccService = new APCCCommandService(_telescopeMediator);
                progress?.Report(new ApplicationStatus { Status = $"Loading model: {Path.GetFileName(modelToLoad)}..." });
                
                bool debugMode = Properties.Settings.Default.DebugMode;
                
                var (success, message) = await apccService.LoadModelAsync(modelToLoad, debugMode, token);

                if (!success)
                {
                    Logger.Warning($"LoadAPModelInstruction: Failed to load model: {message}. Executing failure instructions.");
                    progress?.Report(new ApplicationStatus { Status = "Model load failed - executing failure instructions" });
                    LastLoadWasSuccessful = false;
                    await ExecuteFailureInstructions(progress, token);
                    return;
                }

                Logger.Info($"Successfully loaded model: {modelToLoad}");
                LastLoadWasSuccessful = true;

                progress?.Report(new ApplicationStatus 
                { 
                    Status = $"Model loaded successfully: {Path.GetFileName(modelToLoad)}" 
                });
            }
            catch (OperationCanceledException)
            {
                // Let NINA see the cancellation so the item is not marked finished
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error($"LoadAPModelInstruction: Error: {ex.Message}");
                progress?.Report(new ApplicationStatus { Status = "Error loading model - executing failure instructions" });
                LastLoadWasSuccessful = false;
                await ExecuteFailureInstructions(progress, token);
            }
        }

        /// <summary>
        /// Executes all child items (failure instructions)
        /// </summary>
        private async Task ExecuteFailureInstructions(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            if (Items == null || Items.Count == 0)
            {
                Logger.Info("LoadAPModelInstruction: No failure instructions to execute");
                return;
            }

            Logger.Info($"LoadAPModelInstruction: Executing {Items.Count} failure instruction(s)");

            // Run the children through NINA's own container strategy so error behaviours
            // ("skip instruction set", "abort"), block init/teardown, triggers and
            // cancellation work the same as in a built-in container.
            Instructions.ResetAll();
            await Instructions.Run(progress, token);
        }

        /// <summary>
        /// Execute contained instructions for Skip to Instructions mode
        /// </summary>
        private async Task ExecuteContainedInstructions(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            if (Items == null || Items.Count == 0)
            {
                Logger.Info("LoadAPModelInstruction: No instructions to execute");
                return;
            }

            Logger.Info($"LoadAPModelInstruction: Executing {Items.Count} contained instruction(s)");

            // Run the children through NINA's own container strategy so error behaviours
            // ("skip instruction set", "abort"), block init/teardown, triggers and
            // cancellation work the same as in a built-in container.
            Instructions.ResetAll();
            await Instructions.Run(progress, token);

            Logger.Info("LoadAPModelInstruction: All contained instructions completed");
        }

        public IList<string> Issues { get; set; } = new List<string>();

        private static string _nonApMountWarnedFor;

        public bool Validate()
        {
            var issues = new List<string>();
            bool childrenValid = true;

            // Validate child instructions
            if (Instructions != null)
            {
                if (Instructions.Parent != Parent)
                {
                    Instructions.AttachNewParent(Parent);
                }
                
                foreach (var item in Instructions.Items)
                {
                    // Validate every child so its own issue badge updates; only enabled
                    // children count against this container.
                    if (item is IValidatable val && !val.Validate()
                        && item.Status != NINA.Core.Enum.SequenceEntityStatus.DISABLED)
                    {
                        childrenValid = false;
                    }
                }
            }

            // In "Disabled (Skip)" mode the contained instructions never run, so they don't count
            if (!childrenValid && SelectionMode != ModelSelectionMode.Disabled)
            {
                issues.Add("One or more contained instructions have issues");
            }

            // Disabled mode and Skip to Instructions mode always validate
            if (SelectionMode == ModelSelectionMode.Disabled || SelectionMode == ModelSelectionMode.SkipToInstructions)
            {
                Issues = issues;
                RaisePropertyChanged(nameof(Issues));
                return issues.Count == 0;
            }

            // Check telescope connection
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
                
                // Validate() runs repeatedly, so warn only once per connected mount
                if (!isApMount && _nonApMountWarnedFor != telescopeInfo.Name)
                {
                    _nonApMountWarnedFor = telescopeInfo.Name;
                    Logger.Warning($"LoadAPModelInstruction: Connected mount '{telescopeInfo.Name}' may not be an Astro-Physics mount");
                }
            }

            // Mode-specific validation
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
                ModelSelectionMode.SkipToInstructions => "Skip to Instructions",
                _ => "(Unknown)"
            };

            int failureCount = Items?.Count ?? 0;
            string failureInfo = failureCount > 0 ? $" ({failureCount} instruction(s))" : "";

            return $"Category: {Category}, Item: AP Load Model - {modeInfo}{failureInfo}";
        }
    }
}
