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
    /// Sequence instruction to set AP model options
    /// </summary>
    [ExportMetadata("Name", "AP Set Model Options")]
    [ExportMetadata("Description", "Configure Astro-Physics pointing model options via APCC")]
    [ExportMetadata("Icon", "SettingsSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class APModelOptionsInstruction : SequenceItem
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public APModelOptionsInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
        }

        private APModelOptionsInstruction(APModelOptionsInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            return new APModelOptionsInstruction(this)
            {
                PointingCorrectionOption = PointingCorrectionOption,
                TrackingRateCorrectionOption = TrackingRateCorrectionOption,
                DecArcTrackingOption = DecArcTrackingOption
            };
        }

        #region Properties

        private ModelOption _pointingCorrectionOption = ModelOption.NoChange;
        [JsonProperty]
        public ModelOption PointingCorrectionOption
        {
            get => _pointingCorrectionOption;
            set
            {
                _pointingCorrectionOption = value;
                RaisePropertyChanged();
            }
        }

        private ModelOption _trackingRateCorrectionOption = ModelOption.NoChange;
        [JsonProperty]
        public ModelOption TrackingRateCorrectionOption
        {
            get => _trackingRateCorrectionOption;
            set
            {
                _trackingRateCorrectionOption = value;
                RaisePropertyChanged();
            }
        }

        private ModelOption _decArcTrackingOption = ModelOption.NoChange;
        [JsonProperty]
        public ModelOption DecArcTrackingOption
        {
            get => _decArcTrackingOption;
            set
            {
                _decArcTrackingOption = value;
                RaisePropertyChanged();
            }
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

                progress?.Report(new ApplicationStatus { Status = "Setting model options..." });

                // Create APCC service
                var apccService = new APCCCommandService(_telescopeMediator);
                
                // Get debug mode from settings
                bool debugMode = Properties.Settings.Default.DebugMode;

                // Apply pointing correction if not set to NoChange
                if (PointingCorrectionOption != ModelOption.NoChange)
                {
                    bool enable = PointingCorrectionOption == ModelOption.Enable;
                    var (success, message) = await apccService.SetPointingCorrectionAsync(enable, debugMode, token);
                    
                    if (!success)
                    {
                        throw new SequenceEntityFailedException($"Failed to set pointing correction: {message}");
                    }
                    
                    Logger.Info($"Pointing correction {(enable ? "enabled" : "disabled")}");
                }

                // Apply tracking rate correction if not set to NoChange
                if (TrackingRateCorrectionOption != ModelOption.NoChange)
                {
                    bool enable = TrackingRateCorrectionOption == ModelOption.Enable;
                    var (success, message) = await apccService.SetTrackingRateCorrectionAsync(enable, debugMode, token);
                    
                    if (!success)
                    {
                        throw new SequenceEntityFailedException($"Failed to set tracking rate correction: {message}");
                    }
                    
                    Logger.Info($"Tracking rate correction {(enable ? "enabled" : "disabled")}");
                }

                // Apply Dec Arc tracking if not set to NoChange
                if (DecArcTrackingOption != ModelOption.NoChange)
                {
                    bool enable = DecArcTrackingOption == ModelOption.Enable;
                    var (success, message) = await apccService.SetDecArcTrackingAsync(enable, debugMode, token);
                    
                    if (!success)
                    {
                        throw new SequenceEntityFailedException($"Failed to set Dec Arc tracking: {message}");
                    }
                    
                    Logger.Info($"Dec Arc tracking {(enable ? "enabled" : "disabled")}");
                }

                progress?.Report(new ApplicationStatus { Status = "Model options applied successfully" });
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
                Logger.Error($"Error setting AP model options: {ex.Message}");
                throw new SequenceEntityFailedException($"Failed to set AP model options: {ex.Message}", ex);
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
                if (!driverInfo.Contains("astro-physics") && 
                    !driverInfo.Contains("astrophysics") && 
                    !driverInfo.Contains("ap v2"))
                {
                    Logger.Warning("APModelOptionsInstruction: Connected mount may not be an Astro-Physics mount");
                }
            }

            // Check if at least one option is not NoChange
            if (PointingCorrectionOption == ModelOption.NoChange &&
                TrackingRateCorrectionOption == ModelOption.NoChange &&
                DecArcTrackingOption == ModelOption.NoChange)
            {
                issues.Add("At least one option must be set (not all can be 'No Change')");
            }

            Issues = issues;
            return issues.Count == 0;
        }

        public override string ToString()
        {
            var options = new System.Collections.Generic.List<string>();
            
            if (PointingCorrectionOption != ModelOption.NoChange)
                options.Add($"PC:{PointingCorrectionOption}");
            if (TrackingRateCorrectionOption != ModelOption.NoChange)
                options.Add($"TRC:{TrackingRateCorrectionOption}");
            if (DecArcTrackingOption != ModelOption.NoChange)
                options.Add($"DecArc:{DecArcTrackingOption}");

            string optionsStr = options.Count > 0 ? string.Join(", ", options) : "No Changes";
            return $"Category: {Category}, Item: AP Set Model Options - {optionsStr}";
        }
    }

    public enum ModelOption
    {
        NoChange = 0,
        Enable = 1,
        Disable = 2
    }
}
