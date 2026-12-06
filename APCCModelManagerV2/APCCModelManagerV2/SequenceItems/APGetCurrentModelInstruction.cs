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
using CommunityToolkit.Mvvm.Input;
using Notification = NINA.Core.Utility.Notification.Notification;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Sequence instruction to get the current AP pointing model
    /// </summary>
    [ExportMetadata("Name", "AP Get Current Model")]
    [ExportMetadata("Description", "Get the current Astro-Physics pointing model path from APCC")]
    [ExportMetadata("Icon", "TelescopeSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class APGetCurrentModelInstruction : SequenceItem, IValidatable
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public APGetCurrentModelInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
            GetCurrentModelCommand = new AsyncRelayCommand(GetCurrentModelNowAsync);
            ClearCurrentModelCommand = new RelayCommand(ClearCurrentModel);
        }

        private APGetCurrentModelInstruction(APGetCurrentModelInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            return new APGetCurrentModelInstruction(this)
            {
                RetrievedModelPath = RetrievedModelPath
            };
        }

        // Expose telescope mediator for the view to use
        public ITelescopeMediator TelescopeMediator => _telescopeMediator;

        #region Properties

        private string _retrievedModelPath = string.Empty;
        [JsonProperty]
        public string RetrievedModelPath
        {
            get => _retrievedModelPath;
            set
            {
                _retrievedModelPath = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>
        /// Notifies the UI to refresh the RetrievedModelPath display
        /// </summary>
        public void RefreshRetrievedModelDisplay()
        {
            RaisePropertyChanged(nameof(RetrievedModelPath));
        }

        #endregion

        #region Editor buttons

        public ICommand GetCurrentModelCommand { get; }
        public ICommand ClearCurrentModelCommand { get; }

        private async Task GetCurrentModelNowAsync()
        {
            try
            {
                string currentModel = await EditorActions.QueryCurrentModelAsync(_telescopeMediator);
                if (currentModel == null)
                    return;

                RetrievedModelPath = currentModel;
                Properties.Settings.Default.CurrentModelPath = currentModel;
                CoreUtil.SaveSettings(Properties.Settings.Default);
                Logger.Info($"AP Get Current Model: Retrieved current model {currentModel}");
            }
            catch (Exception ex)
            {
                Logger.Error($"AP Get Current Model: Error getting current model: {ex.Message}");
                Notification.ShowError($"Error getting current model: {ex.Message}");
            }
        }

        private void ClearCurrentModel()
        {
            RetrievedModelPath = string.Empty;
            Properties.Settings.Default.CurrentModelPath = string.Empty;
            CoreUtil.SaveSettings(Properties.Settings.Default);
            Logger.Info("AP Get Current Model: Cleared current model path");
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
                    throw new SequenceEntityFailedException("Failed to get current model path from APCC");
                }

                // Store the current model path in plugin settings
                Properties.Settings.Default.CurrentModelPath = currentModelPath;
                NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);

                // Store in instruction property for display
                RetrievedModelPath = currentModelPath;

                Logger.Info($"Current model retrieved and stored: {currentModelPath}");

                // Show a notification if debug mode is enabled
                bool debugMode = Properties.Settings.Default.DebugMode;
                if (debugMode)
                {
                    // Non-blocking, so debug mode never holds up an unattended sequence
                    NINA.Core.Utility.Notification.Notification.ShowInformation($"AP Get Current Model: {currentModelPath}");
                }

                progress?.Report(new ApplicationStatus 
                { 
                    Status = $"Current model: {System.IO.Path.GetFileName(currentModelPath)}" 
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
                Logger.Error($"Error getting current AP model: {ex.Message}");
                throw new SequenceEntityFailedException($"Failed to get current AP model: {ex.Message}", ex);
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
            return $"Category: {Category}, Item: AP Get Current Model";
        }
    }
}
