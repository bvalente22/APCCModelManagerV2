using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Simple instruction to load an Astro-Physics pointing model. It has no contained
    /// instructions: it fails (so NINA's "on error" setting applies) when no model can be
    /// loaded. In automatic mode it first falls back to the default all-sky model.
    /// </summary>
    [ExportMetadata("Name", "AP Load Model Simple")]
    [ExportMetadata("Description", "Load an Astro-Physics pointing model file via APCC (simple version without failure handling)")]
    [ExportMetadata("Icon", "TelescopeSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class LoadAPModelSimpleInstruction : LoadAPModelInstructionBase
    {
        [ImportingConstructor]
        public LoadAPModelSimpleInstruction(ITelescopeMediator telescopeMediator) : base(telescopeMediator)
        {
        }

        private LoadAPModelSimpleInstruction(LoadAPModelSimpleInstruction cloneMe) : this(cloneMe._telescopeMediator)
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone() => CopySettingsTo(new LoadAPModelSimpleInstruction(this));

        protected override bool FallsBackToDefaultAllSky => true;

        public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            try
            {
                if (SelectionMode == ModelSelectionMode.Disabled)
                {
                    Logger.Info($"{LogName}: Disabled mode - skipping");
                    progress?.Report(new ApplicationStatus { Status = "AP Load Model Simple: Disabled - skipping" });
                    return;
                }

                if (!IsMountConnected)
                {
                    throw new SequenceEntityFailedException("Mount is not connected. Please connect your mount before running this instruction.");
                }

                progress?.Report(new ApplicationStatus { Status = "Preparing to load pointing model..." });

                var choice = ChooseModel();
                string modelToLoad = choice.Path;

                if (!choice.Succeeded)
                {
                    string defaultModel = DefaultAllSkyModelPath;
                    if (choice.NoAutomaticMatch && !string.IsNullOrWhiteSpace(defaultModel) && File.Exists(defaultModel))
                    {
                        Logger.Warning($"{LogName}: {choice.Failure}. Falling back to the default all-sky model.");
                        modelToLoad = defaultModel;
                    }
                    else
                    {
                        throw new SequenceEntityFailedException(choice.Failure);
                    }
                }

                var (success, message) = await LoadModelAsync(modelToLoad, progress, token);
                if (!success)
                {
                    throw new SequenceEntityFailedException($"Failed to load model: {message}");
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
                Logger.Error($"{LogName}: Error loading AP model: {ex.Message}");
                throw new SequenceEntityFailedException($"Failed to load AP model: {ex.Message}", ex);
            }
        }

        public override void AfterParentChanged()
        {
            base.AfterParentChanged();
            Validate();
        }

        public override bool Validate()
        {
            var issues = new List<string>();
            if (SelectionMode == ModelSelectionMode.SkipToInstructions)
            {
                // Only reachable from an edited sequence file: Simple has no contained instructions
                issues.Add("'Skip to Instructions' is not available in AP Load Model Simple - choose another mode");
                return PublishIssues(issues);
            }

            ValidateModelSelection(issues);
            return PublishIssues(issues);
        }

        public override string ToString()
        {
            return $"Category: {Category}, Item: AP Load Model Simple - {ModeSummary}";
        }
    }
}
