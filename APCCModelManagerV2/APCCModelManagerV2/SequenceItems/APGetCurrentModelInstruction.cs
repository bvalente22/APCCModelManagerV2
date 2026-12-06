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
    public class APGetCurrentModelInstruction : SequenceItem
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public APGetCurrentModelInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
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

                // Show message box if debug mode is enabled
                bool debugMode = Properties.Settings.Default.DebugMode;
                if (debugMode)
                {
                    System.Windows.MessageBox.Show(
                        $"Current model:\n\n{currentModelPath}", 
                        "AP Get Current Model", 
                        System.Windows.MessageBoxButton.OK, 
                        System.Windows.MessageBoxImage.Information);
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
                                 mountName.StartsWith("astrophysics") ||
                                 mountName.StartsWith("astro-physics") ||
                                 mountName.Contains("astrophysics");
                
                if (!isApMount)
                {
                    Logger.Warning("APGetCurrentModelInstruction: Connected mount may not be an Astro-Physics mount");
                }
            }

            Issues = issues;
            return issues.Count == 0;
        }

        public override string ToString()
        {
            return $"Category: {Category}, Item: AP Get Current Model";
        }
    }
}
