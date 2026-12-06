using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Utility;
using NINA.Sequencer.Validations;
using APCCModelManagerV2.Services;
using Newtonsoft.Json;
using Notification = NINA.Core.Utility.Notification.Notification;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Model selection modes for AP Load Model instructions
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
    /// Everything "AP Load Model" and "AP Load Model Simple" share: the saved settings, how
    /// the model is chosen for each mode, validation, loading through APCC, and the editor
    /// buttons. The two instructions differ only in what happens when no model can be loaded
    /// (run the contained instructions, or fail / fall back to the default all-sky model).
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public abstract class LoadAPModelInstructionBase : SequenceItem, IValidatable
    {
        protected readonly ITelescopeMediator _telescopeMediator;

        protected LoadAPModelInstructionBase(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));

            BrowseModelFileCommand = new RelayCommand(BrowseModelFile);
            GetCurrentModelCommand = new AsyncRelayCommand(GetCurrentModelForManualAsync);
            SelectDefaultAllSkyCommand = new RelayCommand(SelectDefaultAllSky);
            GetCurrentModelForUseCurrentCommand = new AsyncRelayCommand(GetCurrentModelForUseCurrentAsync);
            CheckAutoMatchCommand = new RelayCommand(CheckAutoMatch);
        }

        /// <summary>Copies the saved settings onto a clone.</summary>
        protected T CopySettingsTo<T>(T clone) where T : LoadAPModelInstructionBase
        {
            clone.ModelFilePath = ModelFilePath;
            clone.SelectionMode = SelectionMode;
            clone.AutoCreateIfMissing = AutoCreateIfMissing;
            clone.TestDeclination = TestDeclination;
            return clone;
        }

        public ITelescopeMediator TelescopeMediator => _telescopeMediator;

        protected string LogName => GetType().Name;

        #region Saved settings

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

        // Unused, but kept: it is stored in existing sequence files.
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

        private double? _testDeclination = null;
        /// <summary>
        /// Last target declination seen in a target container. Only used for automatic
        /// selection when the instruction is not inside a target container.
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

        #endregion

        #region Display

        public bool IsDisabledMode => SelectionMode == ModelSelectionMode.Disabled;
        public bool IsManualMode => SelectionMode == ModelSelectionMode.Manual;
        public bool IsAutomaticMode => SelectionMode == ModelSelectionMode.Automatic;
        public bool IsDefaultAllSkyMode => SelectionMode == ModelSelectionMode.DefaultAllSky;
        public bool IsUseCurrentMode => SelectionMode == ModelSelectionMode.UseCurrent;
        public bool IsSkipToInstructionsMode => SelectionMode == ModelSelectionMode.SkipToInstructions;

        /// <summary>The default all-sky model from the plugin settings.</summary>
        public string DefaultAllSkyModelPath => Properties.Settings.Default.DefaultAllSkyModel ?? string.Empty;

        /// <summary>The model path stored by "AP Get Current Model" (or the Get button).</summary>
        public string CurrentModelPathFromSettings
        {
            get
            {
                string path = Properties.Settings.Default.CurrentModelPath;
                return string.IsNullOrWhiteSpace(path) ? "(Not yet retrieved)" : path;
            }
        }

        public void RefreshCurrentModelDisplay()
        {
            RaisePropertyChanged(nameof(CurrentModelPathFromSettings));
        }

        /// <summary>
        /// Target declination of the enclosing target container, found the same way NINA's
        /// own Slew and Center instructions find their target.
        /// </summary>
        public double? TargetDeclination
        {
            get
            {
                try
                {
                    return ItemUtility.RetrieveContextCoordinates(Parent)?.Coordinates?.Dec;
                }
                catch (Exception ex)
                {
                    Logger.Debug($"{LogName}: Could not get target declination: {ex.Message}");
                    return null;
                }
            }
        }

        /// <summary>
        /// Declination used for automatic model selection. The live target of the parent
        /// container always wins; the saved TestDeclination is only a fallback.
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

        private string _autoCheckResult = string.Empty;
        /// <summary>Result of the "Check" button in automatic mode.</summary>
        public string AutoCheckResult
        {
            get => _autoCheckResult;
            private set
            {
                _autoCheckResult = value;
                RaisePropertyChanged();
            }
        }

        private Brush _autoCheckResultBrush = Brushes.Gray;
        public Brush AutoCheckResultBrush
        {
            get => _autoCheckResultBrush;
            private set
            {
                _autoCheckResultBrush = value;
                RaisePropertyChanged();
            }
        }

        public override void AfterParentChanged()
        {
            base.AfterParentChanged();

            var containerDec = TargetDeclination;
            if (containerDec.HasValue)
            {
                TestDeclination = containerDec.Value;
                Logger.Debug($"{LogName}: Declination {containerDec.Value:F2}° from target container");
            }

            RaisePropertyChanged(nameof(TestDeclinationDisplay));
        }

        protected string ModeSummary => SelectionMode switch
        {
            ModelSelectionMode.Disabled => "Disabled",
            ModelSelectionMode.Manual => string.IsNullOrWhiteSpace(ModelFilePath) ? "Manual (no file)" : $"Manual: {Path.GetFileName(ModelFilePath)}",
            ModelSelectionMode.Automatic => "Automatic",
            ModelSelectionMode.DefaultAllSky => "Default All-Sky",
            ModelSelectionMode.UseCurrent => "Use Current",
            ModelSelectionMode.SkipToInstructions => "Skip to Instructions",
            _ => "(Unknown)"
        };

        #endregion

        #region Choosing and loading the model

        /// <summary>
        /// The model a mode resolves to, or why it couldn't. NoAutomaticMatch is set when
        /// automatic mode found no suitable model (as opposed to a configuration problem).
        /// </summary>
        protected sealed class ModelChoice
        {
            public string Path { get; init; }
            public string Failure { get; init; }
            public bool NoAutomaticMatch { get; init; }
            public bool Succeeded => Failure == null;

            public static ModelChoice Ok(string path) => new ModelChoice { Path = path };
            public static ModelChoice Fail(string reason) => new ModelChoice { Failure = reason };
        }

        protected bool IsMountConnected => _telescopeMediator.GetInfo()?.Connected == true;

        /// <summary>Resolves the model file for the current selection mode.</summary>
        protected ModelChoice ChooseModel()
        {
            switch (SelectionMode)
            {
                case ModelSelectionMode.Manual:
                    return ExistingFile(ModelFilePath,
                        "No model file specified",
                        "Model file not found");

                case ModelSelectionMode.DefaultAllSky:
                    return ExistingFile(DefaultAllSkyModelPath,
                        "No default all-sky model configured in plugin settings",
                        "Default all-sky model not found");

                case ModelSelectionMode.UseCurrent:
                    return ExistingFile(Properties.Settings.Default.CurrentModelPath,
                        "No current model stored - run 'AP Get Current Model' first",
                        "Current model file not found");

                case ModelSelectionMode.Automatic:
                    return ChooseAutomaticModel();

                default:
                    return ModelChoice.Fail($"Mode '{SelectionMode}' does not load a model");
            }
        }

        private ModelChoice ExistingFile(string path, string whenMissing, string whenNotFound)
        {
            if (string.IsNullOrWhiteSpace(path))
                return ModelChoice.Fail(whenMissing);
            if (!File.Exists(path))
                return ModelChoice.Fail($"{whenNotFound}: {path}");

            Logger.Info($"{LogName}: {SelectionMode} mode: model {path}");
            return ModelChoice.Ok(path);
        }

        private ModelChoice ChooseAutomaticModel()
        {
            double? dec = EffectiveDeclination;
            if (!dec.HasValue)
                return ModelChoice.Fail("No target declination for automatic selection - place this instruction inside a target container");

            var database = APCCModelManagerV2Plugin.Database;
            if (database == null || database.Count == 0)
                return ModelChoice.Fail("Model database is empty - refresh it in the plugin settings");

            var criteria = ModelSelection.CriteriaFromSettings();
            var best = database.FindBestMatch(dec.Value, criteria);
            if (best == null)
            {
                return new ModelChoice
                {
                    Failure = $"No suitable model for Dec {dec.Value:F2}° (extended criteria: {criteria.DescribeExtended()})",
                    NoAutomaticMatch = true
                };
            }

            Logger.Info($"{LogName}: Automatic mode: model {best.FilePath} for Dec {dec.Value:F2}°");
            return ModelChoice.Ok(best.FilePath);
        }

        /// <summary>Loads a model through APCC. Returns APCC's result.</summary>
        protected async Task<(bool success, string message)> LoadModelAsync(string modelPath, IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            progress?.Report(new ApplicationStatus { Status = $"Loading model: {Path.GetFileName(modelPath)}..." });

            var apccService = new APCCCommandService(_telescopeMediator);
            var result = await apccService.LoadModelAsync(modelPath, Properties.Settings.Default.DebugMode, token);

            if (result.Item1)
            {
                Logger.Info($"{LogName}: Loaded model {modelPath}");
                progress?.Report(new ApplicationStatus { Status = $"Model loaded successfully: {Path.GetFileName(modelPath)}" });
            }
            return result;
        }

        #endregion

        #region Validation

        public IList<string> Issues { get; set; } = new List<string>();

        public abstract bool Validate();

        /// <summary>
        /// Mount and mode checks shared by both instructions. Disabled and Skip to
        /// Instructions modes don't load a model, so they add nothing.
        /// </summary>
        protected void ValidateModelSelection(List<string> issues)
        {
            if (SelectionMode == ModelSelectionMode.Disabled || SelectionMode == ModelSelectionMode.SkipToInstructions)
                return;

            ApMount.ValidateConnected(_telescopeMediator, issues);

            switch (SelectionMode)
            {
                case ModelSelectionMode.Manual:
                    if (string.IsNullOrWhiteSpace(ModelFilePath))
                        issues.Add("No model file selected");
                    else if (!File.Exists(ModelFilePath))
                        issues.Add("Selected model file does not exist");
                    break;

                case ModelSelectionMode.DefaultAllSky:
                    if (string.IsNullOrWhiteSpace(DefaultAllSkyModelPath))
                        issues.Add("No default all-sky model configured in plugin settings");
                    else if (!File.Exists(DefaultAllSkyModelPath))
                        issues.Add("Default all-sky model file does not exist");
                    break;

                case ModelSelectionMode.UseCurrent:
                    string currentModel = Properties.Settings.Default.CurrentModelPath;
                    if (string.IsNullOrWhiteSpace(currentModel))
                        issues.Add("No current model stored - run 'AP Get Current Model' first");
                    else if (!File.Exists(currentModel))
                        issues.Add("Stored current model file does not exist");
                    break;

                case ModelSelectionMode.Automatic:
                    if (!EffectiveDeclination.HasValue)
                        issues.Add("No target declination available for automatic selection");

                    var database = APCCModelManagerV2Plugin.Database;
                    if (database == null || database.Count == 0)
                        issues.Add("Model database is empty - refresh in plugin settings");
                    break;
            }
        }

        protected bool PublishIssues(List<string> issues)
        {
            Issues = issues;
            RaisePropertyChanged(nameof(Issues));
            return issues.Count == 0;
        }

        #endregion

        #region Editor buttons

        public ICommand BrowseModelFileCommand { get; }
        public ICommand GetCurrentModelCommand { get; }
        public ICommand SelectDefaultAllSkyCommand { get; }
        public ICommand GetCurrentModelForUseCurrentCommand { get; }
        public ICommand CheckAutoMatchCommand { get; }

        /// <summary>
        /// Whether automatic mode falls back to the default all-sky model when nothing
        /// matches (only shown in the Check result).
        /// </summary>
        protected virtual bool FallsBackToDefaultAllSky => false;

        private static string PickModelFile(string title)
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

        private void BrowseModelFile()
        {
            try
            {
                string file = PickModelFile("Select Pointing Model File");
                if (file != null)
                {
                    ModelFilePath = file;
                    Logger.Info($"{LogName}: Selected model file {file}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"{LogName}: Error browsing for model file: {ex.Message}");
                Notification.ShowError($"Failed to open file browser: {ex.Message}");
            }
        }

        private void SelectDefaultAllSky()
        {
            try
            {
                string file = PickModelFile("Select Default All-Sky Model");
                if (file != null)
                {
                    Properties.Settings.Default.DefaultAllSkyModel = file;
                    CoreUtil.SaveSettings(Properties.Settings.Default);
                    RaisePropertyChanged(nameof(DefaultAllSkyModelPath));
                    Logger.Info($"{LogName}: Default all-sky model set to {file}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"{LogName}: Error selecting default all-sky model: {ex.Message}");
                Notification.ShowError($"Failed to select model: {ex.Message}");
            }
        }

        /// <summary>Asks APCC for the loaded model; null (with a notification) on failure.</summary>
        private async Task<string> QueryCurrentModelAsync()
        {
            if (!IsMountConnected)
            {
                Notification.ShowWarning("Mount is not connected - connect the Astro-Physics mount in NINA's Equipment tab first");
                return null;
            }

            string currentModel = await new APCCCommandService(_telescopeMediator).GetCurrentModelPathAsync(CancellationToken.None);
            if (string.IsNullOrEmpty(currentModel))
            {
                Notification.ShowWarning("Could not get the current model from APCC (no model loaded, APCC not running, or the driver doesn't support CommandString). See the NINA log.");
                return null;
            }
            return currentModel;
        }

        private async Task GetCurrentModelForManualAsync()
        {
            try
            {
                string currentModel = await QueryCurrentModelAsync();
                if (currentModel != null)
                {
                    ModelFilePath = currentModel;
                    Logger.Info($"{LogName}: Model file set to the current model {currentModel}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"{LogName}: Error getting current model: {ex.Message}");
                Notification.ShowError($"Error getting current model: {ex.Message}");
            }
        }

        private async Task GetCurrentModelForUseCurrentAsync()
        {
            try
            {
                string currentModel = await QueryCurrentModelAsync();
                if (currentModel != null)
                {
                    Properties.Settings.Default.CurrentModelPath = currentModel;
                    CoreUtil.SaveSettings(Properties.Settings.Default);
                    RefreshCurrentModelDisplay();
                    Logger.Info($"{LogName}: Stored current model {currentModel}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"{LogName}: Error getting current model: {ex.Message}");
                Notification.ShowError($"Error getting current model: {ex.Message}");
            }
        }

        /// <summary>Shows which model automatic mode would load, without loading it.</summary>
        private void CheckAutoMatch()
        {
            try
            {
                double? dec = EffectiveDeclination;
                if (!dec.HasValue)
                {
                    ShowCheckResult("✗ No target declination available.\nPlace this instruction inside a target container.", Brushes.Orange);
                    return;
                }

                var database = APCCModelManagerV2Plugin.Database;
                if (database == null)
                {
                    ShowCheckResult("✗ Model database not initialized.\nGo to plugin settings and click 'Refresh Now'.", Brushes.Red);
                    return;
                }
                if (database.Count == 0)
                {
                    ShowCheckResult("✗ No models loaded in database.\nGo to plugin settings and click 'Refresh Now'.", Brushes.Orange);
                    return;
                }

                var criteria = ModelSelection.CriteriaFromSettings();
                var best = database.FindBestMatch(dec.Value, criteria);
                string extended = criteria.HasExtendedCriteria ? $"\n   Extended: {criteria.DescribeExtended()}" : "";

                if (best != null)
                {
                    var below = best.GetLowerDecLines(dec.Value, criteria.DecTolerance);
                    var above = best.GetUpperDecLines(dec.Value, criteria.DecTolerance);
                    ShowCheckResult(
                        $"✓ Match: {Path.GetFileName(best.FilePath)}\n" +
                        $"   Points: {best.TotalPoints}, Age: {best.AgeDays:F0} days\n" +
                        $"   Below: {string.Join(", ", below.Select(d => $"{d:F1}°"))}\n" +
                        $"   Above: {string.Join(", ", above.Select(d => $"{d:F1}°"))}" + extended,
                        Brushes.LightGreen);
                }
                else
                {
                    string fallback = FallsBackToDefaultAllSky && File.Exists(DefaultAllSkyModelPath)
                        ? $"\n   Will fall back to the default all-sky model: {Path.GetFileName(DefaultAllSkyModelPath)}"
                        : "";
                    ShowCheckResult(
                        $"✗ No match for Dec {dec.Value:F2}°\n" +
                        $"   Criteria: age≤{criteria.MaxAgeDays}d, pts≥{criteria.MinPoints}, lines≥{criteria.MinLines}" + extended + fallback,
                        Brushes.Orange);
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"{LogName}: Error checking match: {ex.Message}");
                ShowCheckResult($"✗ Error checking match: {ex.Message}", Brushes.Red);
            }
        }

        private void ShowCheckResult(string text, Brush brush)
        {
            AutoCheckResultBrush = brush;
            AutoCheckResult = text;
        }

        #endregion
    }
}
