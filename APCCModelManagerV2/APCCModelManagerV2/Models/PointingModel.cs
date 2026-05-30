using System;
using System.Collections.Generic;
using System.Linq;

namespace APCCModelManagerV2.Models
{
    /// <summary>
    /// Represents a pointing model file with its metadata and coverage analysis
    /// </summary>
    public class PointingModel
    {
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public DateTime DateCreated { get; set; }
        public double SiteLatitude { get; set; }
        public int TotalPoints { get; set; }
        
        // New metadata fields parsed from pnt file
        public string AppmVersion { get; set; } = "";
        public string MountType { get; set; } = "";
        public string MountFirmware { get; set; } = "";
        public string UserName { get; set; } = "";
        public string SiteLocation { get; set; } = "";
        public string TelescopeDesc { get; set; } = "";
        public double SiteElevation { get; set; }
        
        /// <summary>
        /// All declination values from the model
        /// </summary>
        public List<double> Declinations { get; set; } = new List<double>();
        
        /// <summary>
        /// All hour angle values from the model
        /// </summary>
        public List<double> HourAngles { get; set; } = new List<double>();
        
        /// <summary>
        /// Declination values that have at least 2 points (considered a "covered" dec line)
        /// </summary>
        public HashSet<double> CoveredDecLines { get; set; } = new HashSet<double>();
        
        /// <summary>
        /// Hour Angle values that have at least 2 points (considered a "covered" HA line)
        /// </summary>
        public HashSet<double> CoveredHaLines { get; set; } = new HashSet<double>();

        public bool IsExpired { get; set; }
        public int PointCount { get; set; }

        /// <summary>
        /// Age of the model in days
        /// </summary>
        public double AgeDays => (DateTime.Now - DateCreated).TotalDays;

        public double MinDeclination => Declinations.Count > 0 ? Declinations.Min() : 0;
        public double MaxDeclination => Declinations.Count > 0 ? Declinations.Max() : 0;
        public double MinHourAngle => HourAngles.Count > 0 ? HourAngles.Min() : 0;
        public double MaxHourAngle => HourAngles.Count > 0 ? HourAngles.Max() : 0;

        /// <summary>
        /// Gets the number of covered declination lines within tolerance of the target
        /// </summary>
        /// <param name="targetDec">Target declination in degrees</param>
        /// <param name="tolerance">Tolerance in degrees (default 2.0)</param>
        /// <returns>Number of matching dec lines</returns>
        public int GetMatchingDecLineCount(double targetDec, double tolerance = 2.0)
        {
            return CoveredDecLines.Count(dec => Math.Abs(dec - targetDec) <= tolerance);
        }

        /// <summary>
        /// Gets the dec lines within tolerance that are strictly below the target
        /// </summary>
        public List<double> GetLowerDecLines(double targetDec, double tolerance = 2.0)
        {
            return CoveredDecLines
                .Where(dec => dec < targetDec && (targetDec - dec) <= tolerance)
                .OrderByDescending(d => d)
                .ToList();
        }

        /// <summary>
        /// Gets the dec lines within tolerance that are strictly above the target
        /// </summary>
        public List<double> GetUpperDecLines(double targetDec, double tolerance = 2.0)
        {
            return CoveredDecLines
                .Where(dec => dec > targetDec && (dec - targetDec) <= tolerance)
                .OrderBy(d => d)
                .ToList();
        }

        /// <summary>
        /// Checks if the dec lines straddle the target (at least one strictly below AND at least one strictly above)
        /// </summary>
        /// <param name="targetDec">Target declination in degrees</param>
        /// <param name="tolerance">Tolerance in degrees</param>
        /// <returns>True if dec lines straddle the target</returns>
        public bool DoesStraddleTarget(double targetDec, double tolerance = 2.0)
        {
            var lowerLines = GetLowerDecLines(targetDec, tolerance);
            var upperLines = GetUpperDecLines(targetDec, tolerance);
            
            // Must have at least one line strictly below AND at least one strictly above
            return lowerLines.Count > 0 && upperLines.Count > 0;
        }

        /// <summary>
        /// Checks if this model is valid for a given target declination
        /// </summary>
        /// <param name="targetDec">Target declination in degrees</param>
        /// <param name="tolerance">Tolerance in degrees</param>
        /// <param name="minLines">Minimum number of matching lines required</param>
        /// <param name="maxAgeDays">Maximum age in days</param>
        /// <param name="minPoints">Minimum total point count</param>
        /// <returns>True if this model meets all criteria</returns>
        public bool IsValidForTarget(double targetDec, double tolerance, int minLines, int maxAgeDays, int minPoints)
        {
            // Check age
            if (AgeDays > maxAgeDays)
                return false;

            // Check minimum points
            if (TotalPoints < minPoints)
                return false;

            // Check matching dec lines
            int matchingLines = GetMatchingDecLineCount(targetDec, tolerance);
            if (matchingLines < minLines)
                return false;

            // Check that dec lines straddle the target (at least one above AND one below)
            if (!DoesStraddleTarget(targetDec, tolerance))
                return false;

            return true;
        }

        /// <summary>
        /// Checks if this model is valid for a given target with extended criteria
        /// </summary>
        public bool IsValidForTargetExtended(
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
            // First check basic criteria
            if (!IsValidForTarget(targetDec, tolerance, minLines, maxAgeDays, minPoints))
                return false;

            // Check APPM Version
            if (checkAppmVersion && !string.IsNullOrEmpty(requiredAppmVersion))
            {
                if (!string.Equals(AppmVersion, requiredAppmVersion, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check Mount Type
            if (checkMountType && !string.IsNullOrEmpty(requiredMountType))
            {
                if (!string.Equals(MountType, requiredMountType, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check Mount Firmware
            if (checkMountFirmware && !string.IsNullOrEmpty(requiredMountFirmware))
            {
                if (!string.Equals(MountFirmware, requiredMountFirmware, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check User Name
            if (checkUserName && !string.IsNullOrEmpty(requiredUserName))
            {
                if (!string.Equals(UserName, requiredUserName, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check Site Location
            if (checkSiteLocation && !string.IsNullOrEmpty(requiredSiteLocation))
            {
                if (!string.Equals(SiteLocation, requiredSiteLocation, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check Telescope Description
            if (checkTelescopeDesc && !string.IsNullOrEmpty(requiredTelescopeDesc))
            {
                if (!string.Equals(TelescopeDesc, requiredTelescopeDesc, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Check Site Latitude (with tolerance)
            if (checkSiteLatitude)
            {
                if (Math.Abs(SiteLatitude - requiredSiteLatitude) > siteLatTolerance)
                    return false;
            }

            // Check Site Elevation (with tolerance)
            if (checkSiteElevation)
            {
                if (Math.Abs(SiteElevation - requiredSiteElevation) > siteElevTolerance)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Check if this model covers the specified declination range
        /// </summary>
        public bool CoversDeclinationRange(double targetDec, double marginDegrees = 1.0)
        {
            if (Declinations.Count == 0) return false;
            
            // Check if we have coverage at target dec and at least 1 degree on each side
            double minRequired = targetDec - marginDegrees;
            double maxRequired = targetDec + marginDegrees;
            
            return MinDeclination <= minRequired && MaxDeclination >= maxRequired;
        }

        /// <summary>
        /// Check if this model covers the specified hour angle range
        /// </summary>
        public bool CoversHourAngleRange(double minHA, double maxHA)
        {
            if (HourAngles.Count == 0) return false;
            return MinHourAngle <= minHA && MaxHourAngle >= maxHA;
        }

        public override string ToString()
        {
            return $"{FileName} ({TotalPoints} pts, {CoveredDecLines.Count} dec lines, {AgeDays:F0} days old)";
        }
    }

    /// <summary>
    /// Model selection mode
    /// </summary>
    public enum ModelSelectionMode
    {
        Manual,
        Automatic,
        CreateNew
    }
}
