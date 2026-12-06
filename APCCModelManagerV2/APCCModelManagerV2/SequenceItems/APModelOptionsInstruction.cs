using System;
using System.Collections.Generic;
using System.Linq;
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
    /// Sequence instruction to set AP model options
    /// </summary>
    [ExportMetadata("Name", "AP Set Model Options")]
    [ExportMetadata("Description", "Configure Astro-Physics pointing model options via APCC")]
    [ExportMetadata("Icon", "SettingsSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class APModelOptionsInstruction : SequenceItem, IValidatable
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public APModelOptionsInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
            SetNowCommand = new AsyncRelayCommand(SetNowAsync);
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

                // Stops at the first option APCC rejects
                foreach (var result in await ApplyOptionsAsync(Properties.Settings.Default.DebugMode, stopOnFailure: true, token))
                {
                    if (!result.Success)
                    {
                        throw new SequenceEntityFailedException($"Failed to set {result.Name}: {result.Message}");
                    }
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

        private record OptionResult(string Name, bool Enable, bool Success, string Message);

        /// <summary>
        /// Applies every option that isn't "No Change", in order. With stopOnFailure the
        /// first failure ends the run (and is the last entry).
        /// </summary>
        private async Task<List<OptionResult>> ApplyOptionsAsync(bool debugMode, bool stopOnFailure, CancellationToken token)
        {
            var apccService = new APCCCommandService(_telescopeMediator);
            var steps = new (string Name, ModelOption Option, Func<bool, Task<(bool success, string message)>> Apply)[]
            {
                ("pointing correction", PointingCorrectionOption, enable => apccService.SetPointingCorrectionAsync(enable, debugMode, token)),
                ("tracking rate correction", TrackingRateCorrectionOption, enable => apccService.SetTrackingRateCorrectionAsync(enable, debugMode, token)),
                ("Dec Arc tracking", DecArcTrackingOption, enable => apccService.SetDecArcTrackingAsync(enable, debugMode, token)),
            };

            var results = new List<OptionResult>();
            foreach (var step in steps)
            {
                if (step.Option == ModelOption.NoChange)
                    continue;

                bool enable = step.Option == ModelOption.Enable;
                var (success, message) = await step.Apply(enable);
                results.Add(new OptionResult(step.Name, enable, success, message));

                if (success)
                    Logger.Info($"AP Set Model Options: {step.Name} {(enable ? "enabled" : "disabled")}");
                else if (stopOnFailure)
                    break;
            }
            return results;
        }

        public ICommand SetNowCommand { get; }

        /// <summary>"Set Now" button: applies all options and reports each result.</summary>
        private async Task SetNowAsync()
        {
            if (!EditorActions.EnsureMountConnected(_telescopeMediator))
                return;

            if (PointingCorrectionOption == ModelOption.NoChange &&
                TrackingRateCorrectionOption == ModelOption.NoChange &&
                DecArcTrackingOption == ModelOption.NoChange)
            {
                Notification.ShowInformation("No options selected to change - set at least one option to Enable or Disable");
                return;
            }

            try
            {
                var results = await ApplyOptionsAsync(debugMode: false, stopOnFailure: false, CancellationToken.None);
                string details = string.Join("\n", results.Select(r => r.Success
                    ? $"✓ {r.Name}: {(r.Enable ? "enabled" : "disabled")}"
                    : $"✗ {r.Name}: failed - {r.Message}"));

                if (results.All(r => r.Success))
                    Notification.ShowSuccess($"Model options applied:\n{details}");
                else
                    Notification.ShowWarning($"Some model options failed:\n{details}");

                Logger.Info($"AP Set Model Options: Set Now - {results.Count(r => r.Success)} of {results.Count} applied");
            }
            catch (Exception ex)
            {
                Logger.Error($"AP Set Model Options: Error applying model options: {ex.Message}");
                Notification.ShowError($"Error applying model options: {ex.Message}");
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

            // Check if at least one option is not NoChange
            if (PointingCorrectionOption == ModelOption.NoChange &&
                TrackingRateCorrectionOption == ModelOption.NoChange &&
                DecArcTrackingOption == ModelOption.NoChange)
            {
                issues.Add("At least one option must be set (not all can be 'No Change')");
            }

            Issues = issues;
            RaisePropertyChanged(nameof(Issues));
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
