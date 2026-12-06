using System;
using System.ComponentModel.Composition;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Sequencer.SequenceItem;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Core.Utility;
using NINA.Sequencer.Validations;
using APCCModelManagerV2.Services;
using System.Windows.Input;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Sequence instruction to set the default all-sky model from the currently loaded model
    /// </summary>
    [ExportMetadata("Name", "AP Set Default AllSky Model")]
    [ExportMetadata("Description", "Set the default all-sky model to the currently loaded model from APCC")]
    [ExportMetadata("Icon", "TelescopeSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class APSetDefaultAllSkyModelInstruction : SequenceItem, IValidatable
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public APSetDefaultAllSkyModelInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
            
            // Initialize with current default all-sky model setting
            _currentDefaultAllSkyModel = Properties.Settings.Default.DefaultAllSkyModel ?? string.Empty;

            RefreshDisplayCommand = new RelayCommand(RefreshDisplay);
        }

        public ICommand RefreshDisplayCommand { get; }

        private APSetDefaultAllSkyModelInstruction(APSetDefaultAllSkyModelInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            return new APSetDefaultAllSkyModelInstruction(this)
            {
                CurrentDefaultAllSkyModel = CurrentDefaultAllSkyModel
            };
        }

        // Expose telescope mediator for the view to use
        public ITelescopeMediator TelescopeMediator => _telescopeMediator;

        #region Properties

        private string _currentDefaultAllSkyModel = string.Empty;
        [JsonProperty]
        public string CurrentDefaultAllSkyModel
        {
            get => _currentDefaultAllSkyModel;
            set
            {
                _currentDefaultAllSkyModel = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>
        /// Notifies the UI to refresh the CurrentDefaultAllSkyModel display
        /// </summary>
        public void RefreshDisplay()
        {
            // Re-read from settings
            CurrentDefaultAllSkyModel = Properties.Settings.Default.DefaultAllSkyModel ?? string.Empty;
            RaisePropertyChanged(nameof(CurrentDefaultAllSkyModel));
        }

        #endregion

        public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            try
            {
                // Check telescope connection
                var telescopeInfo = _telescopeMediator.GetInfo();
                if (!telescopeInfo.Connected)
                {
                    throw new SequenceEntityFailedException("Mount is not connected. Please connect your mount before running this instruction.");
                }

                progress?.Report(new ApplicationStatus { Status = "Getting current model from APCC..." });

                // Create APCC service and get the current model
                var apccService = new APCCCommandService(_telescopeMediator);
                
                string currentModelPath = await apccService.GetCurrentModelPathAsync(token);

                if (string.IsNullOrWhiteSpace(currentModelPath))
                {
                    throw new SequenceEntityFailedException("Failed to get current model path from APCC. No model may be loaded.");
                }

                // Verify the file exists
                if (!System.IO.File.Exists(currentModelPath))
                {
                    Logger.Warning($"Current model file does not exist: {currentModelPath}");
                }

                // Store the current model path as the default all-sky model
                Properties.Settings.Default.DefaultAllSkyModel = currentModelPath;
                NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);

                // Update the display property
                CurrentDefaultAllSkyModel = currentModelPath;

                Logger.Info($"Default All-Sky Model set to: {currentModelPath}");

                // Show a notification if debug mode is enabled
                bool debugMode = Properties.Settings.Default.DebugMode;
                if (debugMode)
                {
                    // Non-blocking, so debug mode never holds up an unattended sequence
                    NINA.Core.Utility.Notification.Notification.ShowInformation($"AP Set Default AllSky Model: Default All-Sky Model set to {currentModelPath}");
                }

                progress?.Report(new ApplicationStatus 
                { 
                    Status = $"Default All-Sky set to: {System.IO.Path.GetFileName(currentModelPath)}" 
                });
            }
            catch (SequenceEntityFailedException)
            {
                // Re-throw validation failures as-is
                throw;
            }
            catch (OperationCanceledException)
            {
                // Let NINA see the cancellation so the item is not marked finished
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error($"Error setting default all-sky model: {ex.Message}");
                throw new SequenceEntityFailedException($"Failed to set default all-sky model: {ex.Message}", ex);
            }
        }

        public override void AfterParentChanged()
        {
            Validate();
        }

        public System.Collections.Generic.IList<string> Issues { get; set; } = new System.Collections.Generic.List<string>();

        public bool Validate()
        {
            var issues = new System.Collections.Generic.List<string>();

            ApMount.ValidateConnected(_telescopeMediator, issues);

            Issues = issues;
            RaisePropertyChanged(nameof(Issues));
            return issues.Count == 0;
        }

        public override string ToString()
        {
            return $"Category: {Category}, Item: AP Set Default AllSky Model";
        }
    }
}
