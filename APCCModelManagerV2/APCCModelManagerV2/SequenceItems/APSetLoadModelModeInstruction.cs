using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Container;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Core.Utility;
using APCCModelManagerV2.Services;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Defines the manual mode sub-options
    /// </summary>
    public enum ManualModeOption
    {
        CurrentModel = 0,   // Use the currently active model from mount
        SpecifiedModel = 1  // Use a user-specified model path
    }

    /// <summary>
    /// Sequence instruction that sets the mode of all AP Load Model instructions
    /// within the same target container to a specified mode.
    /// Only affects AP Load Model instructions, not AP Load Model Simple.
    /// </summary>
    [ExportMetadata("Name", "AP Set Load Model Mode")]
    [ExportMetadata("Description", "Sets the mode of all AP Load Model instructions in the same target container")]
    [ExportMetadata("Icon", "SettingsSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class APSetLoadModelModeInstruction : SequenceItem
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public APSetLoadModelModeInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
            SetNowCommand = new AsyncRelayCommand(() => SetModeOnTargetInstructions());
            SelectModelCommand = new RelayCommand(SelectModel);
        }

        public ICommand SetNowCommand { get; }
        public ICommand SelectModelCommand { get; }

        private void SelectModel()
        {
            try
            {
                string file = EditorActions.PickModelFile("Select Pointing Model File");
                if (file != null)
                {
                    ManualModelPath = file;
                    Logger.Info($"APSetLoadModelMode: Selected model file {file}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APSetLoadModelMode: Error selecting model file: {ex.Message}");
                NINA.Core.Utility.Notification.Notification.ShowError($"Error selecting model file: {ex.Message}");
            }
        }

        private APSetLoadModelModeInstruction(APSetLoadModelModeInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            return new APSetLoadModelModeInstruction(this)
            {
                TargetMode = TargetMode,
                ManualOption = ManualOption,
                ManualModelPath = ManualModelPath
            };
        }

        // Expose telescope mediator for the view
        public ITelescopeMediator TelescopeMediator => _telescopeMediator;

        #region Properties

        private ModelSelectionMode _targetMode = ModelSelectionMode.Automatic;
        
        /// <summary>
        /// The mode to set on all AP Load Model instructions in the same container
        /// </summary>
        [JsonProperty]
        public ModelSelectionMode TargetMode
        {
            get => _targetMode;
            set
            {
                _targetMode = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(TargetModeDisplay));
                RaisePropertyChanged(nameof(IsManualMode));
            }
        }

        private ManualModeOption _manualOption = ManualModeOption.CurrentModel;

        /// <summary>
        /// Sub-option for Manual mode: use current model or specified model
        /// </summary>
        [JsonProperty]
        public ManualModeOption ManualOption
        {
            get => _manualOption;
            set
            {
                _manualOption = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(IsManualCurrentModel));
                RaisePropertyChanged(nameof(IsManualSpecifiedModel));
                RaisePropertyChanged(nameof(TargetModeDisplay));
            }
        }

        private string _manualModelPath = string.Empty;

        /// <summary>
        /// The model path to use when ManualOption is SpecifiedModel
        /// </summary>
        [JsonProperty]
        public string ManualModelPath
        {
            get => _manualModelPath;
            set
            {
                _manualModelPath = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>
        /// True when Manual mode is selected
        /// </summary>
        public bool IsManualMode => TargetMode == ModelSelectionMode.Manual;

        /// <summary>
        /// True when Manual mode with Current Model option is selected
        /// </summary>
        public bool IsManualCurrentModel
        {
            get => ManualOption == ManualModeOption.CurrentModel;
            set { if (value) ManualOption = ManualModeOption.CurrentModel; }
        }

        /// <summary>
        /// True when Manual mode with Specified Model option is selected
        /// </summary>
        public bool IsManualSpecifiedModel
        {
            get => ManualOption == ManualModeOption.SpecifiedModel;
            set { if (value) ManualOption = ManualModeOption.SpecifiedModel; }
        }

        /// <summary>
        /// Display string for the target mode
        /// </summary>
        public string TargetModeDisplay
        {
            get
            {
                if (TargetMode == ModelSelectionMode.Manual)
                {
                    return ManualOption == ManualModeOption.CurrentModel 
                        ? "Manual (Current Model)" 
                        : "Manual (Specified)";
                }

                return TargetMode switch
                {
                    ModelSelectionMode.Disabled => "Disabled",
                    ModelSelectionMode.Automatic => "Automatic",
                    ModelSelectionMode.DefaultAllSky => "Default All-Sky",
                    ModelSelectionMode.UseCurrent => "Use Current",
                    _ => "(Unknown)"
                };
            }
        }

        /// <summary>
        /// Result message from the last execution
        /// </summary>
        private string _lastResult = "";
        public string LastResult
        {
            get => _lastResult;
            set
            {
                _lastResult = value;
                RaisePropertyChanged();
            }
        }

        #endregion

        #region Execution

        public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            if (!await SetModeOnTargetInstructions(progress, token))
            {
                // Fail so NINA applies this instruction's "on error" behaviour; otherwise the
                // AP Load Model instructions would silently run with their previous mode.
                throw new SequenceEntityFailedException(LastResult.TrimStart('✗', ' '));
            }
        }

        /// <summary>
        /// Sets the mode on all AP Load Model instructions in the same target container.
        /// This method can be called directly for the "Set Now" button.
        /// Returns false (with the reason in LastResult) when nothing could be changed.
        /// </summary>
        public async Task<bool> SetModeOnTargetInstructions(IProgress<ApplicationStatus> progress = null, CancellationToken token = default)
        {
            try
            {
                Logger.Info($"APSetLoadModelMode: Setting mode to {TargetMode}");
                progress?.Report(new ApplicationStatus { Status = $"Setting AP Load Model mode to {TargetModeDisplay}..." });

                // For Manual mode, determine the model path to use
                string modelPathForManual = null;
                if (TargetMode == ModelSelectionMode.Manual)
                {
                    if (ManualOption == ManualModeOption.CurrentModel)
                    {
                        // Get the current model from the mount
                        var telescopeInfo = _telescopeMediator?.GetInfo();
                        if (telescopeInfo == null || !telescopeInfo.Connected)
                        {
                            string msg = "Mount is not connected. Cannot get current model.";
                            Logger.Warning($"APSetLoadModelMode: {msg}");
                            LastResult = $"✗ {msg}";
                            return false;
                        }

                        var apccService = new APCCCommandService(_telescopeMediator);
                        modelPathForManual = await apccService.GetCurrentModelPathAsync(token);

                        if (string.IsNullOrEmpty(modelPathForManual))
                        {
                            string msg = "Could not get current model from mount.";
                            Logger.Warning($"APSetLoadModelMode: {msg}");
                            LastResult = $"✗ {msg}";
                            return false;
                        }

                        Logger.Info($"APSetLoadModelMode: Got current model: {modelPathForManual}");
                    }
                    else // SpecifiedModel
                    {
                        if (string.IsNullOrWhiteSpace(ManualModelPath))
                        {
                            string msg = "No model path specified for Manual mode.";
                            Logger.Warning($"APSetLoadModelMode: {msg}");
                            LastResult = $"✗ {msg}";
                            return false;
                        }

                        if (!File.Exists(ManualModelPath))
                        {
                            string msg = $"Specified model file not found: {ManualModelPath}";
                            Logger.Warning($"APSetLoadModelMode: {msg}");
                            LastResult = $"✗ {msg}";
                            return false;
                        }

                        modelPathForManual = ManualModelPath;
                        Logger.Info($"APSetLoadModelMode: Using specified model: {modelPathForManual}");
                    }
                }

                // Find the parent target container
                var targetContainer = FindTargetContainer();
                
                if (targetContainer == null)
                {
                    string msg = "No target container found. Place this instruction inside a target sequence.";
                    Logger.Warning($"APSetLoadModelMode: {msg}");
                    LastResult = $"✗ {msg}";
                    return false;
                }

                Logger.Info($"APSetLoadModelMode: Found target container: {targetContainer.GetType().Name}");

                // Find and set all AP Load Model instructions in the container
                int count = SetModeOnInstructionsInContainer(targetContainer, modelPathForManual);

                if (count == 0)
                {
                    string msg = "No AP Load Model instructions found in the target container.";
                    Logger.Warning($"APSetLoadModelMode: {msg}");
                    LastResult = $"✗ {msg}";
                    return false;
                }

                string successMsg = $"Set {count} AP Load Model instruction(s) to {TargetModeDisplay} mode";
                if (TargetMode == ModelSelectionMode.Manual && !string.IsNullOrEmpty(modelPathForManual))
                {
                    successMsg += $" with {Path.GetFileName(modelPathForManual)}";
                }
                Logger.Info($"APSetLoadModelMode: {successMsg}");
                LastResult = $"✓ {successMsg}";
                progress?.Report(new ApplicationStatus { Status = successMsg });
                return true;
            }
            catch (OperationCanceledException)
            {
                // Let NINA see the cancellation so the item is not marked finished
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error($"APSetLoadModelMode: Error: {ex.Message}");
                LastResult = $"✗ Error: {ex.Message}";
                return false;
            }
        }

        /// <summary>
        /// Recursively sets the mode on all AP Load Model instructions in a container.
        /// Only affects LoadAPModelInstruction, NOT LoadAPModelSimpleInstruction.
        /// </summary>
        private int SetModeOnInstructionsInContainer(ISequenceContainer container, string modelPathForManual)
        {
            int count = 0;
            
            if (container?.Items == null)
                return count;

            foreach (var item in container.Items)
            {
                // Only check for LoadAPModelInstruction (container version)
                // Do NOT affect LoadAPModelSimpleInstruction
                if (item is LoadAPModelInstruction loadModel)
                {
                    loadModel.SelectionMode = TargetMode;
                    
                    // If Manual mode, also set the model path
                    if (TargetMode == ModelSelectionMode.Manual && !string.IsNullOrEmpty(modelPathForManual))
                    {
                        loadModel.ModelFilePath = modelPathForManual;
                    }
                    
                    count++;
                    Logger.Info($"APSetLoadModelMode: Set mode to {TargetMode} on '{loadModel.Name}'");
                }

                // Recurse into child containers
                if (item is ISequenceContainer childContainer)
                {
                    count += SetModeOnInstructionsInContainer(childContainer, modelPathForManual);
                }
            }

            return count;
        }

        /// <summary>
        /// Finds the parent target container (Deep Sky Object Sequence, Basic Sequence Target, etc.)
        /// </summary>
        private ISequenceContainer FindTargetContainer()
        {
            object current = Parent;
            int depth = 0;

            while (current != null && depth < 20)
            {
                depth++;
                var typeName = current.GetType().Name;
                Logger.Debug($"APSetLoadModelMode: [{depth}] Checking parent: {typeName}");

                // Check if this is a target container by looking for coordinate-related properties
                var currentType = current.GetType();
                
                // Look for properties that indicate this is a target container
                bool hasCoordinates = currentType.GetProperty("InputCoordinates") != null ||
                                     currentType.GetProperty("Coordinates") != null ||
                                     currentType.GetProperty("Target") != null ||
                                     currentType.GetProperty("DSO") != null;

                // Also check the type name for common patterns
                bool isTargetType = typeName.Contains("DeepSkyObject") ||
                                   typeName.Contains("Target") ||
                                   typeName.Contains("DSO");

                if ((hasCoordinates || isTargetType) && current is ISequenceContainer container)
                {
                    Logger.Info($"APSetLoadModelMode: Found target container at depth {depth}: {typeName}");
                    return container;
                }

                // Move to parent
                var parentProp = currentType.GetProperty("Parent");
                if (parentProp != null)
                {
                    current = parentProp.GetValue(current);
                }
                else
                {
                    break;
                }
            }

            return null;
        }

        #endregion

        public override string ToString()
        {
            return $"Category: {Category}, Item: AP Set Load Model Mode - {TargetModeDisplay}";
        }
    }
}
