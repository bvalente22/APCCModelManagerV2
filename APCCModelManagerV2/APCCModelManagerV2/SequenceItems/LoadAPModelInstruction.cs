using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Container.ExecutionStrategy;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;
using NINA.Sequencer.Validations;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Loads an Astro-Physics pointing model via APCC. Contains instructions that run when the
    /// model can't be loaded (or always, in "Skip to Instructions" mode).
    /// Uses the SequenceItem + ISequenceContainer pattern for an instructions-only container.
    /// </summary>
    [ExportMetadata("Name", "AP Load Model")]
    [ExportMetadata("Description", "Load an Astro-Physics pointing model file via APCC. Contains failure instructions that run if loading fails.")]
    [ExportMetadata("Icon", "TelescopeSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceContainer))]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class LoadAPModelInstruction : LoadAPModelInstructionBase, ISequenceContainer
    {
        private bool _lastLoadWasSuccessful = false;

        [ImportingConstructor]
        public LoadAPModelInstruction(ITelescopeMediator telescopeMediator) : base(telescopeMediator)
        {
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
            var clone = CopySettingsTo(new LoadAPModelInstruction(this));

            clone.Instructions = (InstructionContainer)Instructions.Clone();
            clone.Instructions.AttachNewParent(clone.Parent);
            clone.Instructions.PseudoParent = clone;

            return clone;
        }

        #region Inner Container

        /// <summary>
        /// Inner container that holds the failure/skip instructions.
        /// This allows us to have a container UI without triggers and conditions.
        /// </summary>
        [JsonProperty]
        public InstructionContainer Instructions { get; set; }

        #endregion

        #region ISequenceContainer Implementation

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

        public void MoveUp(ISequenceItem item) => Instructions?.MoveUp(item);

        public void MoveDown(ISequenceItem item) => Instructions?.MoveDown(item);

        public bool Remove(ISequenceItem item)
        {
            var result = Instructions?.Remove(item) ?? false;
            RaisePropertyChanged(nameof(FailureInstructionCount));
            return result;
        }

        public bool Remove(ISequenceCondition item) => Instructions?.Remove(item) ?? false;

        public bool Remove(ISequenceTrigger item) => Instructions?.Remove(item) ?? false;

        public void ResetAll()
        {
            Instructions?.ResetAll();
            // Resets Status to CREATED but leaves a DISABLED instruction disabled
            base.ResetProgress();
        }

        public Task Interrupt() => Instructions?.Interrupt() ?? Task.CompletedTask;

        public ICollection<ISequenceItem> GetItemsSnapshot()
        {
            return Instructions?.GetItemsSnapshot() ?? new List<ISequenceItem>();
        }

        #endregion

        /// <summary>Whether the last load attempt was successful</summary>
        public bool LastLoadWasSuccessful
        {
            get => _lastLoadWasSuccessful;
            private set
            {
                _lastLoadWasSuccessful = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>Number of contained instructions</summary>
        public int FailureInstructionCount => Items?.Count ?? 0;

        public override void AfterParentChanged()
        {
            if (Instructions != null)
            {
                Instructions.AttachNewParent(Parent);
                Instructions.PseudoParent = this;

                foreach (var item in Instructions.Items)
                {
                    item.AfterParentChanged();
                }
            }

            base.AfterParentChanged();
        }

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
            if (SelectionMode == ModelSelectionMode.Disabled)
            {
                Logger.Info($"{LogName}: Disabled mode - skipping");
                progress?.Report(new ApplicationStatus { Status = "AP Load Model: Disabled - skipping" });
                LastLoadWasSuccessful = true;
                return;
            }

            if (SelectionMode == ModelSelectionMode.SkipToInstructions)
            {
                Logger.Info($"{LogName}: Skip to Instructions mode - running contained instructions");
                progress?.Report(new ApplicationStatus { Status = "AP Load Model: Running instructions..." });
                await RunContainedInstructions(progress, token);
                LastLoadWasSuccessful = true;
                return;
            }

            // Only the load is guarded: an error from a contained instruction must not
            // make the contained instructions run a second time.
            string failure = await TryLoadModelAsync(progress, token);
            if (failure == null)
            {
                LastLoadWasSuccessful = true;
                return;
            }

            await RunFailureInstructions(failure, progress, token);
        }

        /// <summary>Loads the model for the current mode. Returns null on success, else why it failed.</summary>
        private async Task<string> TryLoadModelAsync(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            try
            {
                if (!IsMountConnected)
                    return "Mount not connected";

                progress?.Report(new ApplicationStatus { Status = "Preparing to load pointing model..." });

                var choice = ChooseModel();
                if (!choice.Succeeded)
                    return choice.Failure;

                var (success, message) = await LoadModelAsync(choice.Path, progress, token);
                return success ? null : $"Model load failed: {message}";
            }
            catch (OperationCanceledException)
            {
                // Let NINA see the cancellation so the item is not marked finished
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error($"{LogName}: Error: {ex.Message}");
                return "Error loading model";
            }
        }

        private async Task RunFailureInstructions(string reason, IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            Logger.Warning($"{LogName}: {reason}. Executing failure instructions.");
            progress?.Report(new ApplicationStatus { Status = reason + " - executing failure instructions" });
            LastLoadWasSuccessful = false;
            await RunContainedInstructions(progress, token);
        }

        private async Task RunContainedInstructions(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            if (Items == null || Items.Count == 0)
            {
                Logger.Info($"{LogName}: No contained instructions to execute");
                return;
            }

            Logger.Info($"{LogName}: Executing {Items.Count} contained instruction(s)");

            // Run the children through NINA's own container strategy so error behaviours
            // ("skip instruction set", "abort"), block init/teardown, triggers and
            // cancellation work the same as in a built-in container.
            Instructions.ResetAll();
            await Instructions.Run(progress, token);
        }

        public override bool Validate()
        {
            var issues = new List<string>();
            bool childrenValid = true;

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

            ValidateModelSelection(issues);
            return PublishIssues(issues);
        }

        public override string ToString()
        {
            int count = Items?.Count ?? 0;
            string countInfo = count > 0 ? $" ({count} instruction(s))" : "";
            return $"Category: {Category}, Item: AP Load Model - {ModeSummary}{countInfo}";
        }
    }
}
