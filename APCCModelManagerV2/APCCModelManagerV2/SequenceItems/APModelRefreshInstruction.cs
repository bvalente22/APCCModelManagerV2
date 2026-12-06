using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Model;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Container;
using NINA.Sequencer.Container.ExecutionStrategy;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Trigger;
using NINA.Core.Utility;
using NINA.Sequencer.Validations;
using System.Windows.Input;
using APCCModelManagerV2.Services;
using RelayCommand = CommunityToolkit.Mvvm.Input.RelayCommand;
using Newtonsoft.Json;

namespace APCCModelManagerV2.SequenceItems
{
    /// <summary>
    /// Sequence instruction that checks the age of the default all-sky model.
    /// If the model is older than the specified number of days, the contained instructions will run.
    /// Uses the SequenceItem + ISequenceContainer pattern for a cleaner instructions-only container.
    /// </summary>
    [ExportMetadata("Name", "AP Model Refresh")]
    [ExportMetadata("Description", "Check the age of the default all-sky model and run instructions if it's older than the specified threshold.")]
    [ExportMetadata("Icon", "ClockSVG")]
    [ExportMetadata("Category", "APCCModelManagerV2")]
    [Export(typeof(ISequenceContainer))]
    [Export(typeof(ISequenceItem))]
    [JsonObject(MemberSerialization.OptIn)]
    public class APModelRefreshInstruction : SequenceItem, ISequenceContainer, IValidatable
    {
        [ImportingConstructor]
        public APModelRefreshInstruction()
        {
            // Initialize inner instruction container
            Instructions = new InstructionContainer();
            Instructions.AttachNewParent(Parent);
            Instructions.PseudoParent = this;

            SelectModelCommand = new RelayCommand(SelectModel);
            RefreshAgeCommand = new RelayCommand(RefreshAgeDisplay);
        }

        private APModelRefreshInstruction(APModelRefreshInstruction cloneMe) : this()
        {
            CopyMetaData(cloneMe);
        }

        public override object Clone()
        {
            var clone = new APModelRefreshInstruction(this)
            {
                MaxAgeDays = MaxAgeDays
            };
            
            // Clone the instructions container
            clone.Instructions = (InstructionContainer)Instructions.Clone();
            clone.Instructions.AttachNewParent(clone.Parent);
            clone.Instructions.PseudoParent = clone;
            
            return clone;
        }

        #region Inner Container

        /// <summary>
        /// Inner container that holds the refresh instructions.
        /// </summary>
        [JsonProperty]
        public InstructionContainer Instructions { get; set; }

        #endregion

        #region ISequenceContainer Implementation

        /// <summary>
        /// Exposes Items from the inner Instructions container
        /// </summary>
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
            RaisePropertyChanged(nameof(InstructionCount));
        }

        public void MoveUp(ISequenceItem item)
        {
            Instructions?.MoveUp(item);
        }

        public void MoveDown(ISequenceItem item)
        {
            Instructions?.MoveDown(item);
        }

        public bool Remove(ISequenceItem item)
        {
            var result = Instructions?.Remove(item) ?? false;
            RaisePropertyChanged(nameof(InstructionCount));
            return result;
        }

        public bool Remove(ISequenceCondition item)
        {
            return Instructions?.Remove(item) ?? false;
        }

        public bool Remove(ISequenceTrigger item)
        {
            return Instructions?.Remove(item) ?? false;
        }

        public void ResetAll()
        {
            Instructions?.ResetAll();
            // Resets Status to CREATED but leaves a DISABLED instruction disabled
            base.ResetProgress();
        }

        public Task Interrupt()
        {
            return Instructions?.Interrupt() ?? Task.CompletedTask;
        }

        public ICollection<ISequenceItem> GetItemsSnapshot()
        {
            return Instructions?.GetItemsSnapshot() ?? new List<ISequenceItem>();
        }

        #endregion

        #region Properties

        private int _maxAgeDays = 30;
        /// <summary>
        /// Maximum age in days before the model is considered stale and instructions should run.
        /// </summary>
        [JsonProperty]
        public int MaxAgeDays
        {
            get => _maxAgeDays;
            set
            {
                _maxAgeDays = value;
                RaisePropertyChanged();
            }
        }

        /// <summary>
        /// Gets the default all-sky model path from plugin settings
        /// </summary>
        public string DefaultAllSkyModelPath
        {
            get => Properties.Settings.Default.DefaultAllSkyModel ?? string.Empty;
        }

        /// <summary>
        /// Sets the default all-sky model path in plugin settings
        /// </summary>
        public void SetDefaultAllSkyModelPath(string path)
        {
            Properties.Settings.Default.DefaultAllSkyModel = path;
            NINA.Core.Utility.CoreUtil.SaveSettings(Properties.Settings.Default);
            RaisePropertyChanged(nameof(DefaultAllSkyModelPath));
            RaisePropertyChanged(nameof(ModelAgeDisplay));
        }

        /// <summary>
        /// Tries to parse the creation date from a filename like "ApPointData-2024-07-22-213624.pnt"
        /// </summary>
        /// <param name="filename">The filename (not full path) to parse</param>
        /// <returns>The parsed DateTime, or null if parsing fails</returns>
        private DateTime? TryParseDateFromFilename(string filename)
        {
            try
            {
                // Pattern: anything followed by YYYY-MM-DD-HHMMSS
                // Example: ApPointData-2024-07-22-213624.pnt
                var match = Regex.Match(filename, @"(\d{4})-(\d{2})-(\d{2})-(\d{2})(\d{2})(\d{2})");
                
                if (match.Success)
                {
                    int year = int.Parse(match.Groups[1].Value);
                    int month = int.Parse(match.Groups[2].Value);
                    int day = int.Parse(match.Groups[3].Value);
                    int hour = int.Parse(match.Groups[4].Value);
                    int minute = int.Parse(match.Groups[5].Value);
                    int second = int.Parse(match.Groups[6].Value);
                    
                    var parsedDate = new DateTime(year, month, day, hour, minute, second);
                    Logger.Debug($"APModelRefreshInstruction: Parsed date from filename '{filename}': {parsedDate}");
                    return parsedDate;
                }
            }
            catch (Exception ex)
            {
                Logger.Debug($"APModelRefreshInstruction: Failed to parse date from filename '{filename}': {ex.Message}");
            }
            
            return null;
        }

        /// <summary>
        /// Gets the creation date of the model file, either from filename or file system metadata
        /// </summary>
        /// <param name="filePath">Full path to the model file</param>
        /// <returns>The creation date, or null if it cannot be determined</returns>
        private DateTime? GetModelCreationDate(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return null;
            }

            // Check if we should try filename first
            bool tryFilenameFirst = Properties.Settings.Default.TryFilenameForAging;
            
            if (tryFilenameFirst)
            {
                string filename = Path.GetFileName(filePath);
                var parsedDate = TryParseDateFromFilename(filename);
                if (parsedDate.HasValue)
                {
                    return parsedDate;
                }
                Logger.Debug($"APModelRefreshInstruction: Could not parse date from filename, falling back to file system metadata");
            }
            
            // Fall back to file system creation time
            var fileInfo = new FileInfo(filePath);
            return fileInfo.CreationTime;
        }

        /// <summary>
        /// Gets the age of the default all-sky model in days
        /// </summary>
        public double? ModelAgeDays
        {
            get
            {
                try
                {
                    string modelPath = DefaultAllSkyModelPath;
                    var creationDate = GetModelCreationDate(modelPath);
                    
                    if (!creationDate.HasValue)
                    {
                        return null;
                    }

                    var age = DateTime.Now - creationDate.Value;
                    return age.TotalDays;
                }
                catch (Exception ex)
                {
                    Logger.Warning($"APModelRefreshInstruction: Error getting model age: {ex.Message}");
                    return null;
                }
            }
        }

        /// <summary>
        /// Display string for model age
        /// </summary>
        public string ModelAgeDisplay
        {
            get
            {
                var age = ModelAgeDays;
                if (!age.HasValue)
                {
                    return "(No model selected)";
                }
                return $"{age.Value:F1} days old";
            }
        }

        /// <summary>
        /// Refreshes the model age display
        /// </summary>
        public void RefreshAgeDisplay()
        {
            RaisePropertyChanged(nameof(ModelAgeDays));
            RaisePropertyChanged(nameof(ModelAgeDisplay));
        }

        public ICommand SelectModelCommand { get; }
        public ICommand RefreshAgeCommand { get; }

        private void SelectModel()
        {
            try
            {
                string file = EditorActions.PickModelFile("Select Default All-Sky Model File");
                if (file != null)
                {
                    SetDefaultAllSkyModelPath(file);
                    Logger.Info($"APModelRefreshInstruction: Default all-sky model set to {file}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"APModelRefreshInstruction: Error browsing for model file: {ex.Message}");
                NINA.Core.Utility.Notification.Notification.ShowError($"Failed to open file browser: {ex.Message}");
            }
        }

        /// <summary>
        /// Number of instructions in the container
        /// </summary>
        public int InstructionCount => Items?.Count ?? 0;

        /// <summary>
        /// Whether the last check resulted in running instructions
        /// </summary>
        private bool _lastCheckTriggeredRefresh = false;
        public bool LastCheckTriggeredRefresh
        {
            get => _lastCheckTriggeredRefresh;
            private set
            {
                _lastCheckTriggeredRefresh = value;
                RaisePropertyChanged();
            }
        }

        #endregion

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

        public override void AfterParentChanged()
        {
            base.AfterParentChanged();
            
            // Update the inner container's parent
            if (Instructions != null)
            {
                Instructions.AttachNewParent(Parent);
                Instructions.PseudoParent = this;
                
                // Also update child items
                foreach (var item in Instructions.Items)
                {
                    item.AfterParentChanged();
                }
            }
        }

        public override async Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            try
            {
                string modelPath = DefaultAllSkyModelPath;
                
                // Check if model path is configured
                if (string.IsNullOrWhiteSpace(modelPath))
                {
                    Logger.Warning("APModelRefreshInstruction: No default all-sky model configured");
                    progress?.Report(new ApplicationStatus { Status = "AP Model Refresh: No model configured - skipping" });
                    LastCheckTriggeredRefresh = false;
                    return;
                }

                // Check if model file exists
                if (!File.Exists(modelPath))
                {
                    Logger.Warning($"APModelRefreshInstruction: Model file not found: {modelPath}");
                    progress?.Report(new ApplicationStatus { Status = "AP Model Refresh: Model file not found - running instructions" });
                    
                    // File doesn't exist, so run instructions (user probably needs to create it)
                    LastCheckTriggeredRefresh = true;
                    await ExecuteRefreshInstructions(progress, token);
                    return;
                }

                // Get model creation date (from filename or file system)
                var creationDate = GetModelCreationDate(modelPath);
                if (!creationDate.HasValue)
                {
                    Logger.Warning($"APModelRefreshInstruction: Could not determine model age for: {modelPath}");
                    progress?.Report(new ApplicationStatus { Status = "AP Model Refresh: Could not determine model age - skipping" });
                    LastCheckTriggeredRefresh = false;
                    return;
                }
                
                var age = DateTime.Now - creationDate.Value;
                double ageDays = age.TotalDays;
                
                bool usedFilename = Properties.Settings.Default.TryFilenameForAging;
                string ageSource = usedFilename ? "(from filename)" : "(from file system)";

                Logger.Info($"APModelRefreshInstruction: Model '{Path.GetFileName(modelPath)}' is {ageDays:F1} days old {ageSource} (threshold: {MaxAgeDays} days)");

                if (ageDays > MaxAgeDays)
                {
                    Logger.Info($"APModelRefreshInstruction: Model is older than {MaxAgeDays} days - running refresh instructions");
                    progress?.Report(new ApplicationStatus { Status = $"AP Model Refresh: Model is {ageDays:F0} days old - running instructions" });
                    
                    LastCheckTriggeredRefresh = true;
                    await ExecuteRefreshInstructions(progress, token);
                }
                else
                {
                    Logger.Info($"APModelRefreshInstruction: Model is within age limit ({ageDays:F1} <= {MaxAgeDays} days) - skipping");
                    progress?.Report(new ApplicationStatus { Status = $"AP Model Refresh: Model is {ageDays:F0} days old - OK, skipping" });
                    LastCheckTriggeredRefresh = false;
                }
            }
            catch (OperationCanceledException)
            {
                // Let NINA see the cancellation so the item is not marked finished
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error($"APModelRefreshInstruction: Error: {ex.Message}");
                progress?.Report(new ApplicationStatus { Status = "AP Model Refresh: Error checking model age" });
                LastCheckTriggeredRefresh = false;
            }
        }

        /// <summary>
        /// Execute the contained refresh instructions
        /// </summary>
        private async Task ExecuteRefreshInstructions(IProgress<ApplicationStatus> progress, CancellationToken token)
        {
            if (Items == null || Items.Count == 0)
            {
                Logger.Info("APModelRefreshInstruction: No refresh instructions to execute");
                return;
            }

            Logger.Info($"APModelRefreshInstruction: Executing {Items.Count} refresh instruction(s)");

            // Run the children through NINA's own container strategy so error behaviours
            // ("skip instruction set", "abort"), block init/teardown, triggers and
            // cancellation work the same as in a built-in container.
            Instructions.ResetAll();
            await Instructions.Run(progress, token);

            Logger.Info("APModelRefreshInstruction: All refresh instructions completed");
        }

        public IList<string> Issues { get; set; } = new List<string>();

        public bool Validate()
        {
            var issues = new List<string>();
            bool childrenValid = true;

            // Validate child instructions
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

            if (!childrenValid)
            {
                issues.Add("One or more contained instructions have issues");
            }

            // Check if default all-sky model is configured
            if (string.IsNullOrWhiteSpace(DefaultAllSkyModelPath))
            {
                issues.Add("No default all-sky model configured in plugin settings");
            }
            else if (!File.Exists(DefaultAllSkyModelPath))
            {
                issues.Add("Default all-sky model file does not exist");
            }

            // Check age threshold
            if (MaxAgeDays <= 0)
            {
                issues.Add("Age threshold must be greater than 0 days");
            }

            Issues = issues;
            RaisePropertyChanged(nameof(Issues));
            return issues.Count == 0;
        }

        public override string ToString()
        {
            int instructionCount = Items?.Count ?? 0;
            string instructionInfo = instructionCount > 0 ? $" ({instructionCount} instruction(s))" : "";
            
            return $"Category: {Category}, Item: AP Model Refresh - older than {MaxAgeDays} days{instructionInfo}";
        }
    }
}
