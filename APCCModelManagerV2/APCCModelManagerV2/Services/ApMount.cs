using System.Collections.Generic;
using NINA.Core.Utility;
using NINA.Equipment.Interfaces.Mediator;

namespace APCCModelManagerV2.Services
{
    /// <summary>
    /// Mount checks shared by every instruction's Validate().
    /// </summary>
    public static class ApMount
    {
        // NINA re-validates the whole sequence every few seconds, so the
        // "may not be an AP mount" warning is logged once per connected mount.
        private static string _nonApMountWarnedFor;

        /// <summary>
        /// Adds "Mount is not connected" to <paramref name="issues"/> when it isn't, and logs
        /// (once) when the connected mount doesn't look like an Astro-Physics mount - that is
        /// only a warning, because driver names vary. Returns whether the mount is connected.
        /// </summary>
        public static bool ValidateConnected(ITelescopeMediator telescopeMediator, IList<string> issues)
        {
            var info = telescopeMediator?.GetInfo();
            if (info == null || !info.Connected)
            {
                issues.Add("Mount is not connected");
                return false;
            }

            if (!LooksLikeAstroPhysics(info.DriverInfo, info.Name) && _nonApMountWarnedFor != info.Name)
            {
                _nonApMountWarnedFor = info.Name;
                Logger.Warning($"Connected mount '{info.Name}' may not be an Astro-Physics mount - APCC model commands may fail");
            }
            return true;
        }

        public static bool LooksLikeAstroPhysics(string driverInfo, string mountName)
        {
            string driver = driverInfo?.ToLowerInvariant() ?? "";
            string name = mountName?.ToLowerInvariant() ?? "";
            return driver.Contains("astro-physics") ||
                   driver.Contains("astrophysics") ||
                   driver.Contains("ap v2") ||
                   name.Contains("astro-physics") ||
                   name.Contains("astrophysics");
        }
    }
}
