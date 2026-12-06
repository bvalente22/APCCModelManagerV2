using APCCModelManagerV2.Models;

namespace APCCModelManagerV2.Services
{
    /// <summary>
    /// Reads the automatic-selection criteria from the plugin settings.
    /// </summary>
    public static class ModelSelection
    {
        public static MatchCriteria CriteriaFromSettings()
        {
            var s = Properties.Settings.Default;
            return new MatchCriteria
            {
                DecTolerance = s.TargetDecTolerance,
                MinLines = s.MinMatchingLines,
                MaxAgeDays = s.ModelExpirationDays,
                MinPoints = s.MinPointCount,
                CheckAppmVersion = s.CheckAppmVersion,
                AppmVersion = s.RequiredAppmVersion ?? "",
                CheckMountType = s.CheckMountType,
                MountType = s.RequiredMountType ?? "",
                CheckMountFirmware = s.CheckMountFirmware,
                MountFirmware = s.RequiredMountFirmware ?? "",
                CheckUserName = s.CheckUserName,
                UserName = s.RequiredUserName ?? "",
                CheckSiteLocation = s.CheckSiteLocation,
                SiteLocation = s.RequiredSiteLocation ?? "",
                CheckTelescopeDesc = s.CheckTelescopeDesc,
                TelescopeDesc = s.RequiredTelescopeDesc ?? "",
                CheckSiteLatitude = s.CheckSiteLatitude,
                SiteLatitude = s.RequiredSiteLatitude,
                SiteLatitudeTolerance = s.SiteLatitudeTolerance,
                CheckSiteElevation = s.CheckSiteElevation,
                SiteElevation = s.RequiredSiteElevation,
                SiteElevationTolerance = s.SiteElevationTolerance,
            };
        }
    }
}
