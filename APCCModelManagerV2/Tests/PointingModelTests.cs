using System;
using System.Collections.Generic;
using Xunit;
using APCCModelManagerV2.Models;

namespace APCCModelManagerV2.Tests
{
    /// <summary>
    /// Unit tests for the pure pointing-model matching logic. These methods are the single
    /// source of truth used by both automatic model selection and the options "Test Match"
    /// harness, so locking them down here guards against regressions in either.
    /// </summary>
    public class PointingModelTests
    {
        private static PointingModel MakeModel(
            double[] coveredDecLines,
            int totalPoints = 50,
            int ageDays = 1,
            double siteLatitude = 0,
            double siteElevation = 0,
            string mountType = "")
        {
            var m = new PointingModel
            {
                FileName = "test.pnt",
                FilePath = @"C:\models\test.pnt",
                DateCreated = DateTime.Now.AddDays(-ageDays),
                TotalPoints = totalPoints,
                SiteLatitude = siteLatitude,
                SiteElevation = siteElevation,
                MountType = mountType
            };
            foreach (var d in coveredDecLines)
            {
                m.CoveredDecLines.Add(d);
                m.Declinations.Add(d);
            }
            return m;
        }

        [Fact]
        public void GetMatchingDecLineCount_counts_lines_within_tolerance()
        {
            var m = MakeModel(new[] { 10.0, 12.0, 14.0, 20.0 });
            // 10, 12, 14 are within ±2 of 12; 20 is not.
            Assert.Equal(3, m.GetMatchingDecLineCount(12.0, 2.0));
        }

        [Fact]
        public void DoesStraddleTarget_true_when_lines_above_and_below()
        {
            var m = MakeModel(new[] { 18.0, 22.0 });
            Assert.True(m.DoesStraddleTarget(20.0, 2.0));
        }

        [Fact]
        public void DoesStraddleTarget_false_when_only_below()
        {
            var m = MakeModel(new[] { 18.0, 19.0 });
            Assert.False(m.DoesStraddleTarget(20.0, 2.0));
        }

        [Fact]
        public void GetLowerDecLines_returns_below_target_descending()
        {
            var m = MakeModel(new[] { 10.0, 12.0, 14.0 });
            Assert.Equal(new List<double> { 12.0, 10.0 }, m.GetLowerDecLines(13.0, 5.0));
        }

        [Fact]
        public void GetUpperDecLines_returns_above_target_ascending()
        {
            var m = MakeModel(new[] { 10.0, 14.0, 16.0 });
            Assert.Equal(new List<double> { 14.0, 16.0 }, m.GetUpperDecLines(13.0, 5.0));
        }

        [Fact]
        public void IsValidForTarget_true_for_recent_straddling_model()
        {
            var m = MakeModel(new[] { 18.0, 22.0 }, totalPoints: 50, ageDays: 1);
            Assert.True(m.IsValidForTarget(20.0, 2.0, minLines: 2, maxAgeDays: 365, minPoints: 20));
        }

        [Fact]
        public void IsValidForTarget_false_when_not_straddling()
        {
            var m = MakeModel(new[] { 18.0, 19.0 }, totalPoints: 50, ageDays: 1);
            Assert.False(m.IsValidForTarget(20.0, 2.0, 2, 365, 20));
        }

        [Fact]
        public void IsValidForTarget_false_when_too_few_points()
        {
            var m = MakeModel(new[] { 18.0, 22.0 }, totalPoints: 5, ageDays: 1);
            Assert.False(m.IsValidForTarget(20.0, 2.0, 2, 365, 20));
        }

        [Fact]
        public void IsValidForTarget_false_when_expired()
        {
            var m = MakeModel(new[] { 18.0, 22.0 }, totalPoints: 50, ageDays: 400);
            Assert.False(m.IsValidForTarget(20.0, 2.0, 2, 365, 20));
        }

        [Fact]
        public void IsValidForTargetExtended_false_on_mount_type_mismatch()
        {
            var m = MakeModel(new[] { 18.0, 22.0 }, totalPoints: 50, ageDays: 1, mountType: "AP1600");
            bool result = m.IsValidForTargetExtended(
                20.0, 2.0, 2, 365, 20,
                checkAppmVersion: false, requiredAppmVersion: "",
                checkMountType: true, requiredMountType: "AP1100",
                checkMountFirmware: false, requiredMountFirmware: "",
                checkUserName: false, requiredUserName: "",
                checkSiteLocation: false, requiredSiteLocation: "",
                checkTelescopeDesc: false, requiredTelescopeDesc: "",
                checkSiteLatitude: false, requiredSiteLatitude: 0, siteLatTolerance: 0,
                checkSiteElevation: false, requiredSiteElevation: 0, siteElevTolerance: 0);
            Assert.False(result);
        }

        [Fact]
        public void IsValidForTargetExtended_true_when_criteria_match()
        {
            var m = MakeModel(new[] { 18.0, 22.0 }, totalPoints: 50, ageDays: 1, mountType: "AP1100");
            bool result = m.IsValidForTargetExtended(
                20.0, 2.0, 2, 365, 20,
                false, "",
                true, "AP1100",
                false, "",
                false, "",
                false, "",
                false, "",
                false, 0, 0,
                false, 0, 0);
            Assert.True(result);
        }

        [Fact]
        public void CoversDeclinationRange_respects_margin()
        {
            var m = MakeModel(new[] { 10.0, 30.0 });
            Assert.True(m.CoversDeclinationRange(20.0, 1.0));   // needs 10<=19 and 30>=21
            Assert.False(m.CoversDeclinationRange(20.0, 11.0)); // needs 10<=9 -> false
        }
    }
}
