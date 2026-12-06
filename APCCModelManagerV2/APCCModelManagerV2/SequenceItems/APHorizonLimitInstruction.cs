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
    /// Sequence instruction to enable or disable APCC horizon limits
    /// </summary>
    [ExportMetadata("Name", "AP Set Horizon Limit")]
    [ExportMetadata("Description", "Enable or disable Astro-Physics APCC horizon limits")]
    [ExportMetadata("Icon", "TelescopeSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class APHorizonLimitInstruction : SequenceItem, IValidatable
    {
        private readonly ITelescopeMediator _telescopeMediator;

        [ImportingConstructor]
        public APHorizonLimitInstruction(ITelescopeMediator telescopeMediator)
        {
            _telescopeMediator = telescopeMediator ?? throw new ArgumentNullException(nameof(telescopeMediator));
            ApplyNowCommand = new AsyncRelayCommand(ApplyNowAsync);
            GetStatusCommand = new AsyncRelayCommand(GetStatusAsync);
        }

        private APHorizonLimitInstruction(APHorizonLimitInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            return new APHorizonLimitInstruction(this)
            {
                EnableHorizonLimits = EnableHorizonLimits
            };
        }

        // Expose telescope mediator for the view to use
        public ITelescopeMediator TelescopeMediator => _telescopeMediator;

        #region Properties

        private bool _enableHorizonLimits = true;
        /// <summary>
        /// Whether to enable (true) or disable (false) horizon limits
        /// </summary>
        [JsonProperty]
        public bool EnableHorizonLimits
        {
            get => _enableHorizonLimits;
            set
            {
                _enableHorizonLimits = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(EnableHorizonLimitsDisplay));
            }
        }

        /// <summary>
        /// Display text for current setting
        /// </summary>
        public string EnableHorizonLimitsDisplay => EnableHorizonLimits ? "Enabled" : "Disabled";

        private string _lastResult = string.Empty;
        /// <summary>
        /// Result of the last operation (for display)
        /// </summary>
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

                string action = EnableHorizonLimits ? "Enabling" : "Disabling";
                progress?.Report(new ApplicationStatus { Status = $"{action} horizon limits..." });

                // Use APCC service to set horizon limits
                bool debugMode = Properties.Settings.Default.DebugMode;
                var apccService = new APCCCommandService(_telescopeMediator);
                
                var (success, message) = await apccService.SetHorizonLimitsAsync(EnableHorizonLimits, debugMode, token);

                if (success)
                {
                    string statusText = EnableHorizonLimits ? "enabled" : "disabled";
                    LastResult = $"Horizon limits {statusText} successfully";
                    Logger.Info($"AP Set Horizon Limit: Horizon limits {statusText} successfully");
                    progress?.Report(new ApplicationStatus { Status = $"Horizon limits {statusText}" });
                }
                else
                {
                    LastResult = $"Failed: {message}";
                    throw new SequenceEntityFailedException(message);
                }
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
                Logger.Error($"Error setting horizon limits: {ex.Message}");
                LastResult = $"Error: {ex.Message}";
                throw new SequenceEntityFailedException($"Failed to set horizon limits: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Query current horizon limit status from mount
        /// </summary>
        public async Task<bool?> GetCurrentHorizonLimitStatusAsync()
        {
            try
            {
                var telescopeInfo = _telescopeMediator.GetInfo();
                if (!telescopeInfo.Connected)
                {
                    return null;
                }

                var apccService = new APCCCommandService(_telescopeMediator);
                return await apccService.GetHorizonLimitsStatusAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                Logger.Error($"Error querying horizon limit status: {ex.Message}");
                return null;
            }
        }

        #region Editor buttons

        public ICommand ApplyNowCommand { get; }
        public ICommand GetStatusCommand { get; }

        private async Task ApplyNowAsync()
        {
            if (!EditorActions.EnsureMountConnected(_telescopeMediator))
                return;

            try
            {
                var apccService = new APCCCommandService(_telescopeMediator);
                var (success, message) = await apccService.SetHorizonLimitsAsync(EnableHorizonLimits, false, CancellationToken.None);
                string statusText = EnableHorizonLimits ? "enabled" : "disabled";

                if (success)
                {
                    LastResult = $"Horizon limits {statusText} successfully";
                    Logger.Info($"AP Set Horizon Limit: Horizon limits {statusText} (Apply Now)");
                    Notification.ShowSuccess($"Horizon limits {statusText}");
                }
                else
                {
                    LastResult = $"Failed: {message}";
                    Logger.Warning($"AP Set Horizon Limit: Failed to set horizon limits - {message}");
                    Notification.ShowError($"Failed to set horizon limits: {message}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"AP Set Horizon Limit: Error applying horizon limits: {ex.Message}");
                LastResult = $"Error: {ex.Message}";
                Notification.ShowError($"Error applying horizon limits: {ex.Message}");
            }
        }

        private async Task GetStatusAsync()
        {
            if (!EditorActions.EnsureMountConnected(_telescopeMediator))
                return;

            bool? status = await GetCurrentHorizonLimitStatusAsync();
            LastResult = status.HasValue
                ? $"Current status: Horizon limits are {(status.Value ? "ENABLED" : "DISABLED")}"
                : "Could not determine current status";
            Logger.Info($"AP Set Horizon Limit: {LastResult}");
        }

        #endregion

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
            return issues.Count == 0;
        }

        public override string ToString()
        {
            return $"Category: {Category}, Item: AP Set Horizon Limit ({EnableHorizonLimitsDisplay})";
        }
    }
}
