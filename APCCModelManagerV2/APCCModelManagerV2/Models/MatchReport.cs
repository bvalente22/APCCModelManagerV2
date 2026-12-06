using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace APCCModelManagerV2.Models
{
    /// <summary>
    /// The options page "Test Match" report: which models pass the matching criteria for a
    /// declination, why the others fail, and which one automatic selection would pick. The
    /// pick uses MatchCriteria, the same rule the Load Model instructions use.
    /// </summary>
    public static class MatchReport
    {
        /// <param name="models">The model database contents, or null when the database isn't initialized.</param>
        /// <param name="rawInput">The declination as typed (a comma decimal separator is accepted).</param>
        public static string Build(IReadOnlyCollection<PointingModel> models, MatchCriteria criteria, string rawInput, bool verbose)
        {
            var sb = new StringBuilder();

            if (verbose)
            {
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] TEST MODEL MATCHING STARTED");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                sb.AppendLine();
            }

            // Get test declination
            double testDec = 0;
            
            if (verbose)
            {
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Raw input value: \"{rawInput}\"");
            }
            
            if (!string.IsNullOrWhiteSpace(rawInput))
            {
                string normalizedInput = rawInput.Trim().Replace(',', '.');
                
                if (!double.TryParse(normalizedInput, 
                    System.Globalization.NumberStyles.Float, 
                    System.Globalization.CultureInfo.InvariantCulture, 
                    out testDec))
                {
                    sb.AppendLine($"ERROR: Could not parse \"{rawInput}\" as a number!");
                    sb.AppendLine($"Please enter a valid declination (e.g., 15.25 or -30.50)");
                    
                    return sb.ToString();
                }
            }

            double tolerance = criteria.DecTolerance;
            int minLines = criteria.MinLines;
            int maxAgeDays = criteria.MaxAgeDays;
            int minPoints = criteria.MinPoints;

            bool checkAppmVersion = criteria.CheckAppmVersion;
            string requiredAppmVersion = criteria.AppmVersion;
            bool checkMountType = criteria.CheckMountType;
            string requiredMountType = criteria.MountType;
            bool checkMountFirmware = criteria.CheckMountFirmware;
            string requiredMountFirmware = criteria.MountFirmware;
            bool checkUserName = criteria.CheckUserName;
            string requiredUserName = criteria.UserName;
            bool checkSiteLocation = criteria.CheckSiteLocation;
            string requiredSiteLocation = criteria.SiteLocation;
            bool checkTelescopeDesc = criteria.CheckTelescopeDesc;
            string requiredTelescopeDesc = criteria.TelescopeDesc;
            bool checkSiteLatitude = criteria.CheckSiteLatitude;
            double requiredSiteLatitude = criteria.SiteLatitude;
            double siteLatTolerance = criteria.SiteLatitudeTolerance;
            bool checkSiteElevation = criteria.CheckSiteElevation;
            double requiredSiteElevation = criteria.SiteElevation;
            double siteElevTolerance = criteria.SiteElevationTolerance;

            bool useExtendedSearch = criteria.HasExtendedCriteria;

            if (verbose)
            {
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Parsed declination: {testDec:F2}°");
                sb.AppendLine();
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] BASIC CRITERIA:");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   TargetDecTolerance = {tolerance:F2}°");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   MinMatchingLines = {minLines}");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ModelExpirationDays = {maxAgeDays}");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   MinPointCount = {minPoints}");
                sb.AppendLine();
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] EXTENDED CRITERIA (enabled={useExtendedSearch}):");
                if (checkAppmVersion) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ APPM Version = \"{requiredAppmVersion}\"");
                if (checkMountType) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Mount Type = \"{requiredMountType}\"");
                if (checkMountFirmware) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Mount Firmware = \"{requiredMountFirmware}\"");
                if (checkUserName) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ User Name = \"{requiredUserName}\"");
                if (checkSiteLocation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Site Location = \"{requiredSiteLocation}\"");
                if (checkTelescopeDesc) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Telescope Desc = \"{requiredTelescopeDesc}\"");
                if (checkSiteLatitude) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                if (checkSiteElevation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   ✓ Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                if (!useExtendedSearch) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   (none enabled)");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine($"Test Declination: {testDec:F2}°");
                sb.AppendLine($"Tolerance: ±{tolerance:F2}° (valid range: {testDec - tolerance:F2}° to {testDec + tolerance:F2}°)");
                if (useExtendedSearch)
                {
                    sb.AppendLine();
                    sb.AppendLine("Extended criteria enabled:");
                    if (checkAppmVersion) sb.AppendLine($"  • APPM Version = \"{requiredAppmVersion}\"");
                    if (checkMountType) sb.AppendLine($"  • Mount Type = \"{requiredMountType}\"");
                    if (checkMountFirmware) sb.AppendLine($"  • Mount Firmware = \"{requiredMountFirmware}\"");
                    if (checkUserName) sb.AppendLine($"  • User Name = \"{requiredUserName}\"");
                    if (checkSiteLocation) sb.AppendLine($"  • Site Location = \"{requiredSiteLocation}\"");
                    if (checkTelescopeDesc) sb.AppendLine($"  • Telescope Desc = \"{requiredTelescopeDesc}\"");
                    if (checkSiteLatitude) sb.AppendLine($"  • Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                    if (checkSiteElevation) sb.AppendLine($"  • Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                }
                sb.AppendLine();
            }

            if (models == null)
            {
                sb.AppendLine("ERROR: Model database is not initialized.");
                sb.AppendLine("Set the model folder and click 'Refresh Now' first.");
                
                return sb.ToString();
            }

            if (verbose)
            {
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] DATABASE STATUS");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Models in database: {models.Count}");
                sb.AppendLine();
            }

            if (models.Count == 0)
            {
                sb.AppendLine("WARNING: Database is empty!");
                sb.AppendLine("Set the model folder and click 'Refresh Now'.");
                
                return sb.ToString();
            }

            // Analyze models
            int modelIndex = 0;
            int validCount = 0;
            int invalidCount = 0;

            if (verbose)
            {
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ANALYZING ALL MODELS");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                sb.AppendLine();
            }

            foreach (var model in models.OrderByDescending(m => m.DateCreated))
            {
                modelIndex++;
                
                // Check each basic criterion
                bool ageOk = model.AgeDays <= maxAgeDays;
                bool pointsOk = model.TotalPoints >= minPoints;
                int matchingLines = model.GetMatchingDecLineCount(testDec, tolerance);
                bool linesOk = matchingLines >= minLines;
                
                // Get straddling info
                var lowerLines = model.GetLowerDecLines(testDec, tolerance);
                var upperLines = model.GetUpperDecLines(testDec, tolerance);
                bool straddlesOk = lowerLines.Count > 0 && upperLines.Count > 0;
                
                // Check extended criteria
                bool appmVersionOk = !checkAppmVersion || string.Equals(model.AppmVersion, requiredAppmVersion, StringComparison.OrdinalIgnoreCase);
                bool mountTypeOk = !checkMountType || string.Equals(model.MountType, requiredMountType, StringComparison.OrdinalIgnoreCase);
                bool mountFirmwareOk = !checkMountFirmware || string.Equals(model.MountFirmware, requiredMountFirmware, StringComparison.OrdinalIgnoreCase);
                bool userNameOk = !checkUserName || string.Equals(model.UserName, requiredUserName, StringComparison.OrdinalIgnoreCase);
                bool siteLocationOk = !checkSiteLocation || string.Equals(model.SiteLocation, requiredSiteLocation, StringComparison.OrdinalIgnoreCase);
                bool telescopeDescOk = !checkTelescopeDesc || string.Equals(model.TelescopeDesc, requiredTelescopeDesc, StringComparison.OrdinalIgnoreCase);
                bool siteLatOk = !checkSiteLatitude || Math.Abs(model.SiteLatitude - requiredSiteLatitude) <= siteLatTolerance;
                bool siteElevOk = !checkSiteElevation || Math.Abs(model.SiteElevation - requiredSiteElevation) <= siteElevTolerance;
                
                // Authoritative validity uses the SAME methods the loader uses, so the Test
                // result can never diverge from automatic selection. The per-criterion booleans
                // above (ageOk, pointsOk, ...) remain for the detailed display only.
                bool isValid = criteria.Accepts(model, testDec);

                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ┌─ MODEL #{modelIndex}: {model.FileName}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Path: {model.FilePath}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Created: {model.DateCreated:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Age: {model.AgeDays:F1} days");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Total Points: {model.TotalPoints}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Covered Dec Lines: {model.CoveredDecLines.Count}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Dec Range: {model.MinDeclination:F2}° to {model.MaxDeclination:F2}°");
                    
                    // Show metadata
                    if (useExtendedSearch)
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  APPM Version: \"{model.AppmVersion}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Mount Type: \"{model.MountType}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Mount Firmware: \"{model.MountFirmware}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  User Name: \"{model.UserName}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Site Location: \"{model.SiteLocation}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Telescope Desc: \"{model.TelescopeDesc}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Site Latitude: {model.SiteLatitude:F4}°");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Site Elevation: {model.SiteElevation:F1}");
                    }
                    
                    // Show covered dec lines
                    if (model.CoveredDecLines.Count > 0)
                    {
                        var sortedDecLines = model.CoveredDecLines.OrderBy(d => d).ToList();
                        if (sortedDecLines.Count <= 10)
                        {
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Dec Lines: {string.Join(", ", sortedDecLines.Select(d => $"{d:F2}°"))}");
                        }
                        else
                        {
                            var first5 = sortedDecLines.Take(5);
                            var last5 = sortedDecLines.Skip(sortedDecLines.Count - 5);
                            sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  Dec Lines: {string.Join(", ", first5.Select(d => $"{d:F2}°"))} ... {string.Join(", ", last5.Select(d => $"{d:F2}°"))}");
                        }
                    }
                    
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  BASIC VALIDATION CHECKS:");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Age <= {maxAgeDays} days? {model.AgeDays:F1} days → {(ageOk ? "PASS ✓" : "FAIL ✗")}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Points >= {minPoints}? {model.TotalPoints} points → {(pointsOk ? "PASS ✓" : "FAIL ✗")}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Matching lines >= {minLines}? {matchingLines} lines → {(linesOk ? "PASS ✓" : "FAIL ✗")}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  STRADDLE CHECK (lines must be strictly above AND strictly below target {testDec:F2}°):");
                    
                    if (lowerLines.Any())
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines BELOW target (< {testDec:F2}°): {string.Join(", ", lowerLines.Select(d => $"{d:F2}°"))}");
                    }
                    else
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines BELOW target (< {testDec:F2}°): NONE");
                    }
                    
                    if (upperLines.Any())
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines ABOVE target (> {testDec:F2}°): {string.Join(", ", upperLines.Select(d => $"{d:F2}°"))}");
                    }
                    else
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Lines ABOVE target (> {testDec:F2}°): NONE");
                    }
                    
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Straddles target? → {(straddlesOk ? "PASS ✓" : "FAIL ✗")}");
                    
                    // Show extended criteria checks if enabled
                    if (useExtendedSearch)
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │  EXTENDED VALIDATION CHECKS:");
                        if (checkAppmVersion) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    APPM Version = \"{requiredAppmVersion}\"? \"{model.AppmVersion}\" → {(appmVersionOk ? "PASS ✓" : "FAIL ✗")}");
                        if (checkMountType) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Mount Type = \"{requiredMountType}\"? \"{model.MountType}\" → {(mountTypeOk ? "PASS ✓" : "FAIL ✗")}");
                        if (checkMountFirmware) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Mount Firmware = \"{requiredMountFirmware}\"? \"{model.MountFirmware}\" → {(mountFirmwareOk ? "PASS ✓" : "FAIL ✗")}");
                        if (checkUserName) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    User Name = \"{requiredUserName}\"? \"{model.UserName}\" → {(userNameOk ? "PASS ✓" : "FAIL ✗")}");
                        if (checkSiteLocation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Site Location = \"{requiredSiteLocation}\"? \"{model.SiteLocation}\" → {(siteLocationOk ? "PASS ✓" : "FAIL ✗")}");
                        if (checkTelescopeDesc) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Telescope Desc = \"{requiredTelescopeDesc}\"? \"{model.TelescopeDesc}\" → {(telescopeDescOk ? "PASS ✓" : "FAIL ✗")}");
                        if (checkSiteLatitude) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Site Lat = {requiredSiteLatitude:F4}° (±{siteLatTolerance})? {model.SiteLatitude:F4}° → {(siteLatOk ? "PASS ✓" : "FAIL ✗")}");
                        if (checkSiteElevation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │    Site Elev = {requiredSiteElevation:F1} (±{siteElevTolerance})? {model.SiteElevation:F1} → {(siteElevOk ? "PASS ✓" : "FAIL ✗")}");
                    }
                    
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] │");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] └─ OVERALL: {(isValid ? "VALID CANDIDATE ✓" : "NOT VALID ✗")}");
                    sb.AppendLine();
                }

                if (isValid) validCount++;
                else invalidCount++;
            }

            if (verbose)
            {
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ANALYSIS SUMMARY");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ──────────────────────────────────────────");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Total models analyzed: {modelIndex}");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Valid candidates: {validCount}");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Invalid models: {invalidCount}");
                sb.AppendLine();
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] RUNNING SELECTION ALGORITHM (newest, then most matching lines, then most points)");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine($"Models analyzed: {modelIndex}");
                sb.AppendLine($"Valid candidates: {validCount}");
                sb.AppendLine();
            }
            
            var bestMatch = criteria.SelectBest(models, testDec);

            if (verbose)
            {
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] RESULT");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
            }

            if (bestMatch != null)
            {
                var lowerLines = bestMatch.GetLowerDecLines(testDec, tolerance);
                var upperLines = bestMatch.GetUpperDecLines(testDec, tolerance);
                
                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ★★★ BEST MATCH FOUND ★★★");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] File: {bestMatch.FileName}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Full Path: {bestMatch.FilePath}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Created: {bestMatch.DateCreated:yyyy-MM-dd HH:mm:ss}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Age: {bestMatch.AgeDays:F1} days");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Total Points: {bestMatch.TotalPoints}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Covered Dec Lines: {bestMatch.CoveredDecLines.Count}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Lines below target: {string.Join(", ", lowerLines.Select(d => $"{d:F2}°"))}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Lines above target: {string.Join(", ", upperLines.Select(d => $"{d:F2}°"))}");
                    if (useExtendedSearch)
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Matched metadata:");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   APPM Version: \"{bestMatch.AppmVersion}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Mount Type: \"{bestMatch.MountType}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Mount Firmware: \"{bestMatch.MountFirmware}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   User Name: \"{bestMatch.UserName}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Site Location: \"{bestMatch.SiteLocation}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Telescope Desc: \"{bestMatch.TelescopeDesc}\"");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Site Latitude: {bestMatch.SiteLatitude:F4}°");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   Site Elevation: {bestMatch.SiteElevation:F1}");
                    }
                }
                else
                {
                    sb.AppendLine("═══ BEST MATCH FOUND ═══");
                    sb.AppendLine();
                    sb.AppendLine($"Valid candidates: {validCount} of {modelIndex} models");
                    sb.AppendLine();
                    sb.AppendLine($"Selected: {bestMatch.FileName}");
                    sb.AppendLine($"Path: {bestMatch.FilePath}");
                    sb.AppendLine($"Age: {bestMatch.AgeDays:F1} days");
                    sb.AppendLine($"Total Points: {bestMatch.TotalPoints}");
                    sb.AppendLine();
                    sb.AppendLine($"Straddling dec lines (target = {testDec:F2}°):");
                    sb.AppendLine($"  Below (< {testDec:F2}°): {string.Join(", ", lowerLines.Select(d => $"{d:F2}°"))}");
                    sb.AppendLine($"  Above (> {testDec:F2}°): {string.Join(", ", upperLines.Select(d => $"{d:F2}°"))}");
                    if (useExtendedSearch)
                    {
                        sb.AppendLine();
                        sb.AppendLine("Model metadata:");
                        if (checkAppmVersion) sb.AppendLine($"  APPM Version: \"{bestMatch.AppmVersion}\"");
                        if (checkMountType) sb.AppendLine($"  Mount Type: \"{bestMatch.MountType}\"");
                        if (checkMountFirmware) sb.AppendLine($"  Mount Firmware: \"{bestMatch.MountFirmware}\"");
                        if (checkUserName) sb.AppendLine($"  User Name: \"{bestMatch.UserName}\"");
                        if (checkSiteLocation) sb.AppendLine($"  Site Location: \"{bestMatch.SiteLocation}\"");
                        if (checkTelescopeDesc) sb.AppendLine($"  Telescope Desc: \"{bestMatch.TelescopeDesc}\"");
                        if (checkSiteLatitude) sb.AppendLine($"  Site Latitude: {bestMatch.SiteLatitude:F4}°");
                        if (checkSiteElevation) sb.AppendLine($"  Site Elevation: {bestMatch.SiteElevation:F1}");
                    }
                }
            }
            else
            {
                if (verbose)
                {
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ✗✗✗ NO MATCHING MODEL FOUND ✗✗✗");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] No model passed all validation criteria.");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Basic requirements:");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Age <= {maxAgeDays} days");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Points >= {minPoints}");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • At least {minLines} dec lines within ±{tolerance:F2}° of target");
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Dec lines must STRADDLE target (one strictly above AND one strictly below)");
                    if (useExtendedSearch)
                    {
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ");
                        sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] Extended requirements:");
                        if (checkAppmVersion) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • APPM Version = \"{requiredAppmVersion}\"");
                        if (checkMountType) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Mount Type = \"{requiredMountType}\"");
                        if (checkMountFirmware) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Mount Firmware = \"{requiredMountFirmware}\"");
                        if (checkUserName) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • User Name = \"{requiredUserName}\"");
                        if (checkSiteLocation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Site Location = \"{requiredSiteLocation}\"");
                        if (checkTelescopeDesc) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Telescope Desc = \"{requiredTelescopeDesc}\"");
                        if (checkSiteLatitude) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                        if (checkSiteElevation) sb.AppendLine($"[{DateTime.Now:HH:mm:ss}]   • Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                    }
                }
                else
                {
                    sb.AppendLine("═══ NO MATCHING MODEL FOUND ═══");
                    sb.AppendLine();
                    sb.AppendLine($"Valid candidates: {validCount} of {modelIndex} models");
                    sb.AppendLine();
                    sb.AppendLine("No model met all criteria:");
                    sb.AppendLine($"  • Age <= {maxAgeDays} days");
                    sb.AppendLine($"  • Points >= {minPoints}");
                    sb.AppendLine($"  • At least {minLines} dec lines within ±{tolerance:F2}° of {testDec:F2}°");
                    sb.AppendLine($"  • Dec lines must straddle target (one < {testDec:F2}° AND one > {testDec:F2}°)");
                    if (useExtendedSearch)
                    {
                        sb.AppendLine();
                        sb.AppendLine("Extended criteria (also required):");
                        if (checkAppmVersion) sb.AppendLine($"  • APPM Version = \"{requiredAppmVersion}\"");
                        if (checkMountType) sb.AppendLine($"  • Mount Type = \"{requiredMountType}\"");
                        if (checkMountFirmware) sb.AppendLine($"  • Mount Firmware = \"{requiredMountFirmware}\"");
                        if (checkUserName) sb.AppendLine($"  • User Name = \"{requiredUserName}\"");
                        if (checkSiteLocation) sb.AppendLine($"  • Site Location = \"{requiredSiteLocation}\"");
                        if (checkTelescopeDesc) sb.AppendLine($"  • Telescope Desc = \"{requiredTelescopeDesc}\"");
                        if (checkSiteLatitude) sb.AppendLine($"  • Site Latitude = {requiredSiteLatitude:F4}° (±{siteLatTolerance}°)");
                        if (checkSiteElevation) sb.AppendLine($"  • Site Elevation = {requiredSiteElevation:F1} (±{siteElevTolerance})");
                    }
                    sb.AppendLine();
                    sb.AppendLine("Enable 'Verbose output' for detailed analysis.");
                }
            }

            if (verbose)
            {
                sb.AppendLine();
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] TEST COMPLETE");
                sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] ══════════════════════════════════════════");
            }

            return sb.ToString();
        }
    }
}
