using System;
using System.Collections.Generic;
using System.Linq;

namespace APCCModelManagerV2.Models
{
    /// <summary>
    /// Everything automatic model selection matches on, and the rule for picking the best
    /// candidate. Used by both Load Model instructions, their "Check" buttons and the
    /// options "Test Match" panel, so they can never disagree. Kept free of NINA and the
    /// plugin settings so it can be unit tested; see ModelSelection.CriteriaFromSettings().
    /// </summary>
    public sealed class MatchCriteria
    {
        public double DecTolerance { get; set; }
        public int MinLines { get; set; }
        public int MaxAgeDays { get; set; }
        public int MinPoints { get; set; }

        public bool CheckAppmVersion { get; set; }
        public string AppmVersion { get; set; } = "";
        public bool CheckMountType { get; set; }
        public string MountType { get; set; } = "";
        public bool CheckMountFirmware { get; set; }
        public string MountFirmware { get; set; } = "";
        public bool CheckUserName { get; set; }
        public string UserName { get; set; } = "";
        public bool CheckSiteLocation { get; set; }
        public string SiteLocation { get; set; } = "";
        public bool CheckTelescopeDesc { get; set; }
        public string TelescopeDesc { get; set; } = "";
        public bool CheckSiteLatitude { get; set; }
        public double SiteLatitude { get; set; }
        public double SiteLatitudeTolerance { get; set; }
        public bool CheckSiteElevation { get; set; }
        public double SiteElevation { get; set; }
        public double SiteElevationTolerance { get; set; }

        /// <summary>True when any of the optional (extended) criteria is switched on.</summary>
        public bool HasExtendedCriteria =>
            CheckAppmVersion || CheckMountType || CheckMountFirmware || CheckUserName ||
            CheckSiteLocation || CheckTelescopeDesc || CheckSiteLatitude || CheckSiteElevation;

        /// <summary>Short list of the extended criteria in use, or "(none)".</summary>
        public string DescribeExtended()
        {
            var parts = new List<string>();
            if (CheckAppmVersion) parts.Add($"APPM={AppmVersion}");
            if (CheckMountType) parts.Add($"Mount={MountType}");
            if (CheckMountFirmware) parts.Add($"Firmware={MountFirmware}");
            if (CheckUserName) parts.Add($"User={UserName}");
            if (CheckSiteLocation) parts.Add($"Site={SiteLocation}");
            if (CheckTelescopeDesc) parts.Add($"Scope={TelescopeDesc}");
            if (CheckSiteLatitude) parts.Add($"Lat={SiteLatitude:F2}±{SiteLatitudeTolerance}");
            if (CheckSiteElevation) parts.Add($"Elev={SiteElevation:F0}±{SiteElevationTolerance}");
            return parts.Count > 0 ? string.Join(", ", parts) : "(none)";
        }

        /// <summary>Whether a model is a valid candidate for the target declination.</summary>
        public bool Accepts(PointingModel model, double targetDec)
        {
            return model != null && model.IsValidForTargetExtended(
                targetDec, DecTolerance, MinLines, MaxAgeDays, MinPoints,
                CheckAppmVersion, AppmVersion,
                CheckMountType, MountType,
                CheckMountFirmware, MountFirmware,
                CheckUserName, UserName,
                CheckSiteLocation, SiteLocation,
                CheckTelescopeDesc, TelescopeDesc,
                CheckSiteLatitude, SiteLatitude, SiteLatitudeTolerance,
                CheckSiteElevation, SiteElevation, SiteElevationTolerance);
        }

        /// <summary>
        /// The valid candidates, best first: newest model, then most matching dec lines,
        /// then most points.
        /// </summary>
        public List<PointingModel> RankCandidates(IEnumerable<PointingModel> models, double targetDec)
        {
            return (models ?? Enumerable.Empty<PointingModel>())
                .Where(m => Accepts(m, targetDec))
                .OrderByDescending(m => m.DateCreated)
                .ThenByDescending(m => m.GetMatchingDecLineCount(targetDec, DecTolerance))
                .ThenByDescending(m => m.TotalPoints)
                .ToList();
        }

        /// <summary>The best candidate for the target declination, or null if none is valid.</summary>
        public PointingModel SelectBest(IEnumerable<PointingModel> models, double targetDec)
        {
            return RankCandidates(models, targetDec).FirstOrDefault();
        }
    }
}
