using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using NINA.Core.Utility;

namespace APCCModelManagerV2.Models
{
    /// <summary>
    /// Service to manage the pointing model database with smart matching
    /// </summary>
    public class ModelDatabase : IDisposable
    {
        private ConcurrentDictionary<string, PointingModel> _models = new ConcurrentDictionary<string, PointingModel>();
        private FileSystemWatcher _watcher;
        private Timer _pollingTimer;

        // Folder changes (watcher events, or files the poll sees still being written) only
        // schedule a refresh; it runs once the folder has been quiet for SettleDelay, so a .pnt
        // that APPM is still writing is never parsed half-finished.
        private Timer _settleTimer;
        private string _pendingChangeReason = "";
        private DateTime _firstPendingChange = DateTime.MinValue;
        private static readonly TimeSpan SettleDelay = TimeSpan.FromSeconds(5);
        // Upper bound on waiting, e.g. if a file carries a future timestamp from another PC.
        private static readonly TimeSpan MaxSettleWait = TimeSpan.FromSeconds(60);
        private string _basePath;
        private bool _disposed;
        private DateTime _lastFolderCheck = DateTime.MinValue;
        private readonly ConcurrentDictionary<string, DateTime> _fileLastModified = new ConcurrentDictionary<string, DateTime>();

        // Serializes RefreshDatabase so concurrent callers (constructor, polling timer,
        // folder-change dialog, options UI) cannot interleave and corrupt the collections.
        private readonly object _refreshLock = new object();

        // Scan statistics
        private int _filesScanned;
        private DateTime _lastScanTime;
        private string _lastAutoScanStatus = "";
        private DateTime _lastAutoScanTime = DateTime.MinValue;

        // Unique values for dropdown lists
        public HashSet<string> UniqueAppmVersions { get; private set; } = new HashSet<string>();
        public HashSet<string> UniqueMountTypes { get; private set; } = new HashSet<string>();
        public HashSet<string> UniqueMountFirmwares { get; private set; } = new HashSet<string>();
        public HashSet<string> UniqueUserNames { get; private set; } = new HashSet<string>();
        public HashSet<string> UniqueSiteLocations { get; private set; } = new HashSet<string>();
        public HashSet<string> UniqueTelescopeDescs { get; private set; } = new HashSet<string>();
        public HashSet<double> UniqueSiteLatitudes { get; private set; } = new HashSet<double>();
        public HashSet<double> UniqueSiteElevations { get; private set; } = new HashSet<double>();

        // Event for notifying UI of changes
        public event EventHandler DatabaseRefreshed;

        // Regex patterns for parsing .pnt files
        private static readonly Regex SiteLatitudeRegex = new Regex(@"#\s*Site Latitude\s*\|\s*([-\d.]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex DateTimeRegex = new Regex(@"#\s*DateTime\s*\|\s*(.+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MapPointsRegex = new Regex(@"#\s*Map Points\s*\|\s*(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        
        // New regex patterns for additional metadata
        private static readonly Regex AppmVersionRegex = new Regex(@"#\s*AP Point Mapper\s*\|[^|]*\|\s*v?([\d.]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MountTypeRegex = new Regex(@"#\s*Mount Type\s*\|\s*(.+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MountFirmwareRegex = new Regex(@"#\s*Mount Firmware\s*\|\s*(.+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex UserNameRegex = new Regex(@"#\s*User Name\s*\|\s*(.*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SiteLocationRegex = new Regex(@"#\s*Site Location\s*\|\s*(.*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex TelescopeDescRegex = new Regex(@"#\s*Telescope Description\s*\|\s*(.*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SiteElevationRegex = new Regex(@"#\s*Site Elevation\s*\|\s*([-\d.]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Resilient recursive enumeration: skip folders we can't read instead of
        // aborting the whole scan on the first UnauthorizedAccessException.
        private static readonly EnumerationOptions PntEnumOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true
        };

        /// <summary>
        /// Number of models in the database
        /// </summary>
        public int Count => _models.Count;

        /// <summary>
        /// Number of files scanned in last refresh
        /// </summary>
        public int FilesScanned => _filesScanned;

        /// <summary>
        /// Date/time of last database scan
        /// </summary>
        public DateTime LastScanTime => _lastScanTime;

        /// <summary>
        /// Status message from last auto-scan
        /// </summary>
        public string LastAutoScanStatus => _lastAutoScanStatus;

        /// <summary>
        /// Time of last auto-scan check
        /// </summary>
        public DateTime LastAutoScanTime => _lastAutoScanTime;

        /// <summary>
        /// Get all models in the database
        /// </summary>
        public IReadOnlyList<PointingModel> Models => _models.Values.ToList().AsReadOnly();

        /// <summary>
        /// Scan a directory for .pnt files and build the database
        /// </summary>
        public void RefreshDatabase(string basePath, int expirationDays)
        {
            lock (_refreshLock)
            {
            if (_disposed) return;
            _basePath = basePath;
            _filesScanned = 0;
            _lastScanTime = DateTime.Now;

            // Build into fresh local collections, then publish atomically so readers never
            // observe a half-cleared / half-populated set.
            var models = new ConcurrentDictionary<string, PointingModel>();
            var appmVersions = new HashSet<string>();
            var mountTypes = new HashSet<string>();
            var mountFirmwares = new HashSet<string>();
            var userNames = new HashSet<string>();
            var siteLocations = new HashSet<string>();
            var telescopeDescs = new HashSet<string>();
            var siteLatitudes = new HashSet<double>();
            var siteElevations = new HashSet<double>();

            if (!Directory.Exists(basePath))
            {
                Logger.Warning($"ModelDatabase: Base path does not exist: {basePath}");
                Publish(models, appmVersions, mountTypes, mountFirmwares, userNames,
                    siteLocations, telescopeDescs, siteLatitudes, siteElevations);
                return;
            }

            Logger.Info($"ModelDatabase: Scanning for models in {basePath}");

            try
            {
                var pntFiles = Directory.GetFiles(basePath, "*.pnt", PntEnumOptions);
                _filesScanned = pntFiles.Length;
                Logger.Info($"ModelDatabase: Found {pntFiles.Length} .pnt files");

                foreach (var file in pntFiles)
                {
                    try
                    {
                        var model = ParsePntFile(file, expirationDays);
                        if (model != null)
                        {
                            models[file] = model;
                            
                            // Track unique values for dropdown lists
                            if (!string.IsNullOrWhiteSpace(model.AppmVersion))
                                appmVersions.Add(model.AppmVersion);
                            if (!string.IsNullOrWhiteSpace(model.MountType))
                                mountTypes.Add(model.MountType);
                            if (!string.IsNullOrWhiteSpace(model.MountFirmware))
                                mountFirmwares.Add(model.MountFirmware);
                            if (!string.IsNullOrWhiteSpace(model.UserName))
                                userNames.Add(model.UserName);
                            if (!string.IsNullOrWhiteSpace(model.SiteLocation))
                                siteLocations.Add(model.SiteLocation);
                            if (!string.IsNullOrWhiteSpace(model.TelescopeDesc))
                                telescopeDescs.Add(model.TelescopeDesc);
                            if (model.SiteLatitude != 0)
                                siteLatitudes.Add(Math.Round(model.SiteLatitude, 4));
                            if (model.SiteElevation != 0)
                                siteElevations.Add(Math.Round(model.SiteElevation, 1));
                            
                            Logger.Debug($"ModelDatabase: Parsed {model.FileName}: {model.TotalPoints} points, {model.CoveredDecLines.Count} dec lines");
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Warning($"ModelDatabase: Failed to parse {file}: {ex.Message}");
                    }
                }

                Publish(models, appmVersions, mountTypes, mountFirmwares, userNames,
                    siteLocations, telescopeDescs, siteLatitudes, siteElevations);

                Logger.Info($"ModelDatabase: Successfully loaded {_models.Count} models");

                // Set up file watcher
                SetupFileWatcher(basePath);
            }
            catch (Exception ex)
            {
                Logger.Error($"ModelDatabase: Error scanning directory: {ex.Message}");
            }
            }
        }

        /// <summary>
        /// Atomically swaps in the freshly built model map and unique-value sets so that
        /// readers on other threads only ever see a fully-populated snapshot.
        /// </summary>
        private void Publish(
            ConcurrentDictionary<string, PointingModel> models,
            HashSet<string> appmVersions, HashSet<string> mountTypes, HashSet<string> mountFirmwares,
            HashSet<string> userNames, HashSet<string> siteLocations, HashSet<string> telescopeDescs,
            HashSet<double> siteLatitudes, HashSet<double> siteElevations)
        {
            _models = models;
            UniqueAppmVersions = appmVersions;
            UniqueMountTypes = mountTypes;
            UniqueMountFirmwares = mountFirmwares;
            UniqueUserNames = userNames;
            UniqueSiteLocations = siteLocations;
            UniqueTelescopeDescs = telescopeDescs;
            UniqueSiteLatitudes = siteLatitudes;
            UniqueSiteElevations = siteElevations;
        }

        /// <summary>
        /// Finds the best matching model for a target declination using V2 criteria
        /// </summary>
        public PointingModel FindBestMatch(double targetDec, double tolerance, int minLines, int maxAgeDays, int minPoints)
        {
            Logger.Info($"ModelDatabase: Finding best match for Dec={targetDec:F2}° (tol={tolerance}°, minLines={minLines}, maxAge={maxAgeDays}d, minPts={minPoints})");

            var validModels = _models.Values
                .Where(m => m.IsValidForTarget(targetDec, tolerance, minLines, maxAgeDays, minPoints))
                .OrderByDescending(m => m.DateCreated)  // Newest first
                .ThenByDescending(m => m.GetMatchingDecLineCount(targetDec, tolerance))  // Most matching lines
                .ThenByDescending(m => m.TotalPoints)  // Most points
                .ToList();

            Logger.Info($"ModelDatabase: Found {validModels.Count} valid models");

            if (validModels.Count > 0)
            {
                var best = validModels.First();
                Logger.Info($"ModelDatabase: Best match is {best.FileName} ({best.GetMatchingDecLineCount(targetDec, tolerance)} matching lines, {best.TotalPoints} points, {best.AgeDays:F0} days old)");
                return best;
            }

            Logger.Info("ModelDatabase: No valid models found");
            return null;
        }

        /// <summary>
        /// Finds the best matching model using extended validation criteria
        /// </summary>
        public PointingModel FindBestMatchExtended(
            double targetDec, double tolerance, int minLines, int maxAgeDays, int minPoints,
            bool checkAppmVersion, string requiredAppmVersion,
            bool checkMountType, string requiredMountType,
            bool checkMountFirmware, string requiredMountFirmware,
            bool checkUserName, string requiredUserName,
            bool checkSiteLocation, string requiredSiteLocation,
            bool checkTelescopeDesc, string requiredTelescopeDesc,
            bool checkSiteLatitude, double requiredSiteLatitude, double siteLatTolerance,
            bool checkSiteElevation, double requiredSiteElevation, double siteElevTolerance)
        {
            Logger.Info($"ModelDatabase: Finding best match (extended) for Dec={targetDec:F2}°");

            var validModels = _models.Values
                .Where(m => m.IsValidForTargetExtended(
                    targetDec, tolerance, minLines, maxAgeDays, minPoints,
                    checkAppmVersion, requiredAppmVersion,
                    checkMountType, requiredMountType,
                    checkMountFirmware, requiredMountFirmware,
                    checkUserName, requiredUserName,
                    checkSiteLocation, requiredSiteLocation,
                    checkTelescopeDesc, requiredTelescopeDesc,
                    checkSiteLatitude, requiredSiteLatitude, siteLatTolerance,
                    checkSiteElevation, requiredSiteElevation, siteElevTolerance))
                .OrderByDescending(m => m.DateCreated)
                .ThenByDescending(m => m.GetMatchingDecLineCount(targetDec, tolerance))
                .ThenByDescending(m => m.TotalPoints)
                .ToList();

            Logger.Info($"ModelDatabase: Found {validModels.Count} valid models (extended criteria)");

            if (validModels.Count > 0)
            {
                var best = validModels.First();
                Logger.Info($"ModelDatabase: Best match is {best.FileName}");
                return best;
            }

            Logger.Info("ModelDatabase: No valid models found (extended criteria)");
            return null;
        }

        /// <summary>
        /// Parse a .pnt file to extract model information with full declination coverage analysis
        /// </summary>
        private PointingModel ParsePntFile(string filePath, int expirationDays)
        {
            if (!File.Exists(filePath))
                return null;

            var model = new PointingModel
            {
                FileName = Path.GetFileName(filePath),
                FilePath = filePath,
                DateCreated = File.GetCreationTime(filePath)
            };

            var decPointCounts = new Dictionary<double, int>();
            var haPointCounts = new Dictionary<double, int>();
            var allDeclinations = new HashSet<double>();
            var allHourAngles = new HashSet<double>();
            int dataLinesFound = 0;

            try
            {
                var lines = File.ReadAllLines(filePath);

                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    // Parse header values from comment lines
                    var siteLatMatch = SiteLatitudeRegex.Match(line);
                    if (siteLatMatch.Success)
                    {
                        if (double.TryParse(siteLatMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double lat))
                        {
                            model.SiteLatitude = lat;
                        }
                        continue;
                    }

                    var dateMatch = DateTimeRegex.Match(line);
                    if (dateMatch.Success)
                    {
                        string dateStr = dateMatch.Groups[1].Value.Trim();
                        string[] formats = {
                            "M/d/yyyy h:mm:ss tt",
                            "MM/dd/yyyy HH:mm:ss",
                            "yyyy-MM-dd HH:mm:ss",
                            "M/d/yyyy H:mm:ss"
                        };
                        
                        foreach (var fmt in formats)
                        {
                            if (DateTime.TryParseExact(dateStr, fmt, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
                            {
                                model.DateCreated = dt;
                                break;
                            }
                        }
                        continue;
                    }

                    var mapPointsMatch = MapPointsRegex.Match(line);
                    if (mapPointsMatch.Success)
                    {
                        if (int.TryParse(mapPointsMatch.Groups[1].Value, out int pts))
                        {
                            model.TotalPoints = pts;
                        }
                        continue;
                    }

                    // Parse APPM Version (line 1: "# AP Point Mapper | 1.2 | v1.9.8.5")
                    var appmVersionMatch = AppmVersionRegex.Match(line);
                    if (appmVersionMatch.Success)
                    {
                        model.AppmVersion = appmVersionMatch.Groups[1].Value.Trim();
                        continue;
                    }

                    // Parse Mount Type (line 4)
                    var mountTypeMatch = MountTypeRegex.Match(line);
                    if (mountTypeMatch.Success)
                    {
                        model.MountType = mountTypeMatch.Groups[1].Value.Trim();
                        continue;
                    }

                    // Parse Mount Firmware (line 5)
                    var mountFirmwareMatch = MountFirmwareRegex.Match(line);
                    if (mountFirmwareMatch.Success)
                    {
                        model.MountFirmware = mountFirmwareMatch.Groups[1].Value.Trim();
                        continue;
                    }

                    // Parse User Name (line 8)
                    var userNameMatch = UserNameRegex.Match(line);
                    if (userNameMatch.Success)
                    {
                        model.UserName = userNameMatch.Groups[1].Value.Trim();
                        continue;
                    }

                    // Parse Site Location (line 9)
                    var siteLocationMatch = SiteLocationRegex.Match(line);
                    if (siteLocationMatch.Success)
                    {
                        model.SiteLocation = siteLocationMatch.Groups[1].Value.Trim();
                        continue;
                    }

                    // Parse Telescope Description (line 10)
                    var telescopeDescMatch = TelescopeDescRegex.Match(line);
                    if (telescopeDescMatch.Success)
                    {
                        model.TelescopeDesc = telescopeDescMatch.Groups[1].Value.Trim();
                        continue;
                    }

                    // Parse Site Elevation (line 13)
                    var siteElevationMatch = SiteElevationRegex.Match(line);
                    if (siteElevationMatch.Success)
                    {
                        if (double.TryParse(siteElevationMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double elev))
                        {
                            model.SiteElevation = elev;
                        }
                        continue;
                    }

                    // Check for column header line - marks transition to data section
                    // Format: "6DDE #                A,                    B,                    C, D, E"
                    if (line.Contains("#") && line.Contains("A,") && line.Contains("B,") && line.Contains("C,"))
                    {
                        continue;
                    }

                    // Skip other comment/header lines
                    if (line.Contains("#"))
                        continue;

                    // Try to parse as data line - format: "XXXX    NN| DEC| HA|PIERSIDE|CW| ..."
                    // The line should have multiple pipe characters and contain numeric data
                    if (line.Contains("|"))
                    {
                        var parts = line.Split('|');
                        if (parts.Length >= 3)
                        {
                            // Try to extract Dec from index 1 (second pipe-delimited field)
                            // Format: "CHECKSUM POINTNUM| DEC| HA|..."
                            string decStr = parts[1].Trim();
                            string haStr = parts[2].Trim();

                            if (double.TryParse(decStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double dec) &&
                                double.TryParse(haStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double ha))
                            {
                                // Valid data line found
                                dataLinesFound++;
                                
                                // Round to reasonable precision for grouping
                                dec = Math.Round(dec, 2);
                                ha = Math.Round(ha, 4);
                                
                                allDeclinations.Add(dec);
                                decPointCounts[dec] = decPointCounts.GetValueOrDefault(dec, 0) + 1;

                                allHourAngles.Add(ha);
                                haPointCounts[ha] = haPointCounts.GetValueOrDefault(ha, 0) + 1;
                            }
                        }
                    }
                }

                // A dec/ha line is "covered" if it has at least 2 points
                foreach (var kvp in decPointCounts)
                {
                    if (kvp.Value >= 2)
                    {
                        model.CoveredDecLines.Add(kvp.Key);
                    }
                }

                foreach (var kvp in haPointCounts)
                {
                    if (kvp.Value >= 2)
                    {
                        model.CoveredHaLines.Add(kvp.Key);
                    }
                }

                model.Declinations = allDeclinations.OrderBy(d => d).ToList();
                model.HourAngles = allHourAngles.OrderBy(h => h).ToList();

                // If we couldn't parse TotalPoints from header, count the data points
                if (model.TotalPoints == 0)
                {
                    model.TotalPoints = dataLinesFound;
                }
                model.PointCount = model.TotalPoints;

                // Determine expiry from the final DateCreated (which may have been overwritten
                // by the parsed "# DateTime" header above), not the raw file-creation timestamp.
                model.IsExpired = model.AgeDays > expirationDays;

                Logger.Debug($"ModelDatabase: Parsed {model.FileName}: {dataLinesFound} data lines, {model.CoveredDecLines.Count} covered dec lines, Dec range {model.MinDeclination:F2}° to {model.MaxDeclination:F2}°");

                return model;
            }
            catch (Exception ex)
            {
                Logger.Error($"ModelDatabase: Error parsing {filePath}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Sets up a FileSystemWatcher and polling timer to detect new/deleted/modified models
        /// </summary>
        private void SetupFileWatcher(string basePath)
        {
            if (_disposed || !Directory.Exists(basePath))
                return;

            try
            {
                // Dispose existing watcher and timer
                _watcher?.Dispose();
                _pollingTimer?.Dispose();

                _watcher = new FileSystemWatcher(basePath, "*.pnt")
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime
                };

                _watcher.Created += OnFileChanged;
                _watcher.Changed += OnFileChanged;
                _watcher.Deleted += OnFileChanged;
                _watcher.Renamed += OnFileChanged;
                _watcher.EnableRaisingEvents = true;

                Logger.Info($"ModelDatabase: FileSystemWatcher enabled for {basePath}");

                // Also set up a polling timer as a backup for the file watcher.
                int pollSeconds = Properties.Settings.Default.PollingIntervalSeconds;
                if (pollSeconds < 5) pollSeconds = 30;  // guard against unset / too-small values
                _pollingTimer = new Timer(OnPollingTimerElapsed, null, TimeSpan.FromSeconds(pollSeconds), TimeSpan.FromSeconds(pollSeconds));
                Logger.Info($"ModelDatabase: Polling timer enabled ({pollSeconds} second interval)");

                // Initialize file tracking
                UpdateFileTracking();
            }
            catch (Exception ex)
            {
                Logger.Warning($"ModelDatabase: Could not setup FileSystemWatcher: {ex.Message}");
            }
        }

        /// <summary>
        /// Updates the file modification tracking dictionary
        /// </summary>
        private void UpdateFileTracking()
        {
            if (string.IsNullOrEmpty(_basePath) || !Directory.Exists(_basePath))
                return;

            try
            {
                _fileLastModified.Clear();
                var pntFiles = Directory.GetFiles(_basePath, "*.pnt", PntEnumOptions);
                foreach (var file in pntFiles)
                {
                    _fileLastModified[file] = File.GetLastWriteTime(file);
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"ModelDatabase: Error updating file tracking: {ex.Message}");
            }
        }

        /// <summary>
        /// Polling timer callback - checks for file changes every 10 seconds
        /// </summary>
        private void OnPollingTimerElapsed(object state)
        {
            if (_disposed || string.IsNullOrEmpty(_basePath) || !Directory.Exists(_basePath))
                return;

            try
            {
                _lastAutoScanTime = DateTime.Now;
                
                var currentFiles = Directory.GetFiles(_basePath, "*.pnt", PntEnumOptions);
                var currentFileSet = new HashSet<string>(currentFiles);
                var trackedFileSet = new HashSet<string>(_fileLastModified.Keys);
                bool needsRefresh = false;
                string changeReason = "";

                // Check for new files
                foreach (var file in currentFiles)
                {
                    if (!_fileLastModified.ContainsKey(file))
                    {
                        Logger.Info($"ModelDatabase: Polling detected new file: {Path.GetFileName(file)}");
                        changeReason = $"New file: {Path.GetFileName(file)}";
                        needsRefresh = true;
                        break;
                    }

                    // Check for modified files
                    var lastModified = File.GetLastWriteTime(file);
                    if (lastModified > _fileLastModified[file])
                    {
                        Logger.Info($"ModelDatabase: Polling detected modified file: {Path.GetFileName(file)}");
                        changeReason = $"Modified: {Path.GetFileName(file)}";
                        needsRefresh = true;
                        break;
                    }
                }

                // Check for deleted files
                if (!needsRefresh)
                {
                    foreach (var trackedFile in trackedFileSet)
                    {
                        if (!currentFileSet.Contains(trackedFile))
                        {
                            Logger.Info($"ModelDatabase: Polling detected deleted file: {Path.GetFileName(trackedFile)}");
                            changeReason = $"Deleted: {Path.GetFileName(trackedFile)}";
                            needsRefresh = true;
                            break;
                        }
                    }
                }

                if (needsRefresh)
                {
                    if (IsFolderSettled())
                    {
                        Logger.Info("ModelDatabase: Polling triggered database refresh");
                        AutoRefresh(changeReason);
                    }
                    else
                    {
                        // A file is still being written; refresh once it has settled.
                        ScheduleSettledRefresh(changeReason);
                    }
                }
                else
                {
                    _lastAutoScanStatus = "No changes detected";
                }
            }
            catch (Exception ex)
            {
                _lastAutoScanStatus = $"Error: {ex.Message}";
                Logger.Warning($"ModelDatabase: Error in polling timer: {ex.Message}");
            }
        }

        /// <summary>
        /// Watcher event (created / changed / deleted / renamed): never parses the file here,
        /// only (re)schedules a full refresh for when the folder has been quiet for SettleDelay.
        /// </summary>
        private void OnFileChanged(object sender, FileSystemEventArgs e)
        {
            Logger.Debug($"ModelDatabase: Folder change detected ({e.ChangeType}): {e.Name}");
            ScheduleSettledRefresh($"{e.ChangeType}: {e.Name}");
        }

        /// <summary>
        /// Starts (or restarts) the settle timer. Each new change pushes the refresh out again.
        /// </summary>
        private void ScheduleSettledRefresh(string reason)
        {
            lock (_refreshLock)
            {
                if (_disposed) return;
                _pendingChangeReason = reason;
                if (_firstPendingChange == DateTime.MinValue)
                {
                    _firstPendingChange = DateTime.Now;
                }
                if (_settleTimer == null)
                {
                    _settleTimer = new Timer(OnSettleTimerElapsed, null, SettleDelay, Timeout.InfiniteTimeSpan);
                }
                else
                {
                    _settleTimer.Change(SettleDelay, Timeout.InfiniteTimeSpan);
                }
            }
        }

        private void OnSettleTimerElapsed(object state)
        {
            if (_disposed || string.IsNullOrEmpty(_basePath))
                return;

            bool waitedTooLong = DateTime.Now - _firstPendingChange > MaxSettleWait;
            if (!IsFolderSettled() && !waitedTooLong)
            {
                ScheduleSettledRefresh(_pendingChangeReason);
                return;
            }

            string reason = _pendingChangeReason;
            _firstPendingChange = DateTime.MinValue;
            Logger.Info($"ModelDatabase: Folder settled, refreshing database ({reason})");
            AutoRefresh(reason);
        }

        /// <summary>
        /// True when no .pnt file in the folder was written to within the last SettleDelay.
        /// </summary>
        private bool IsFolderSettled()
        {
            try
            {
                var cutoff = DateTime.Now - SettleDelay;
                return Directory.GetFiles(_basePath, "*.pnt", PntEnumOptions)
                    .All(f => File.GetLastWriteTime(f) <= cutoff);
            }
            catch (Exception ex)
            {
                Logger.Debug($"ModelDatabase: Could not check folder activity: {ex.Message}");
                return true;
            }
        }

        private void AutoRefresh(string reason)
        {
            try
            {
                _lastAutoScanStatus = $"Auto-refresh: {reason}";
                RefreshDatabase(_basePath, Properties.Settings.Default.ModelExpirationDays);
                DatabaseRefreshed?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                _lastAutoScanStatus = $"Error: {ex.Message}";
                Logger.Warning($"ModelDatabase: Automatic refresh failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Get a model by file path
        /// </summary>
        public PointingModel GetModelByPath(string filePath)
        {
            _models.TryGetValue(filePath, out var model);
            return model;
        }

        public void Dispose()
        {
            lock (_refreshLock)
            {
                if (_disposed) return;
                _disposed = true;
            }

            _settleTimer?.Dispose();
            _settleTimer = null;

            if (_pollingTimer != null)
            {
                _pollingTimer.Dispose();
                _pollingTimer = null;
            }

            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Dispose();
                _watcher = null;
            }
        }
    }
}
