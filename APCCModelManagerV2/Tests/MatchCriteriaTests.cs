using System;
using System.Collections.Generic;
using Xunit;
using APCCModelManagerV2.Models;

namespace APCCModelManagerV2.Tests
{
    /// <summary>
    /// MatchCriteria is what both Load Model instructions, their Check buttons and the
    /// options Test Match use to pick a model, so its ranking rule is locked down here.
    /// </summary>
    public class MatchCriteriaTests
    {
        private static readonly DateTime Now = DateTime.Now;

        private static PointingModel Model(string name, double[] decLines, int points = 50, double ageDays = 1, string mountType = "")
        {
            var m = new PointingModel
            {
                FileName = name,
                FilePath = @"C:\models\" + name,
                DateCreated = Now.AddDays(-ageDays),
                TotalPoints = points,
                MountType = mountType
            };
            foreach (var d in decLines)
            {
                m.CoveredDecLines.Add(d);
                m.Declinations.Add(d);
            }
            return m;
        }

        private static MatchCriteria Basic() => new MatchCriteria
        {
            DecTolerance = 5,
            MinLines = 2,
            MaxAgeDays = 365,
            MinPoints = 20
        };

        [Fact]
        public void SelectBest_prefers_the_newest_valid_model()
        {
            var older = Model("older.pnt", new[] { 15.0, 18.0, 22.0, 25.0 }, points: 200, ageDays: 10);
            var newer = Model("newer.pnt", new[] { 18.0, 22.0 }, points: 30, ageDays: 2);

            Assert.Same(newer, Basic().SelectBest(new[] { older, newer }, 20.0));
        }

        [Fact]
        public void SelectBest_breaks_date_ties_on_matching_lines_then_points()
        {
            var fewLines = Model("few.pnt", new[] { 18.0, 22.0 }, points: 300, ageDays: 1);
            var moreLines = Model("more.pnt", new[] { 17.0, 18.0, 22.0, 23.0 }, points: 40, ageDays: 1);
            var morePoints = Model("morepts.pnt", new[] { 17.0, 18.0, 22.0, 23.0 }, points: 90, ageDays: 1);

            Assert.Same(morePoints, Basic().SelectBest(new[] { fewLines, moreLines, morePoints }, 20.0));
        }

        [Fact]
        public void SelectBest_skips_invalid_models_and_returns_null_when_none_match()
        {
            var expired = Model("expired.pnt", new[] { 18.0, 22.0 }, ageDays: 400);
            var tooFewPoints = Model("small.pnt", new[] { 18.0, 22.0 }, points: 5);
            var notStraddling = Model("below.pnt", new[] { 16.0, 18.0 });

            Assert.Null(Basic().SelectBest(new[] { expired, tooFewPoints, notStraddling }, 20.0));
            Assert.Null(Basic().SelectBest(null, 20.0));
        }

        [Fact]
        public void Without_extended_criteria_Accepts_matches_the_basic_rule()
        {
            var c = Basic();
            var models = new[]
            {
                Model("a.pnt", new[] { 18.0, 22.0 }),
                Model("b.pnt", new[] { 18.0, 19.0 }),
                Model("c.pnt", new[] { 18.0, 22.0 }, points: 5),
                Model("d.pnt", new[] { 18.0, 22.0 }, ageDays: 400),
            };

            foreach (var m in models)
            {
                Assert.Equal(m.IsValidForTarget(20.0, c.DecTolerance, c.MinLines, c.MaxAgeDays, c.MinPoints), c.Accepts(m, 20.0));
            }
        }

        [Fact]
        public void Extended_criteria_filter_candidates()
        {
            var ap1600 = Model("ap1600.pnt", new[] { 18.0, 22.0 }, ageDays: 1, mountType: "AP1600");
            var ap1100 = Model("ap1100.pnt", new[] { 18.0, 22.0 }, ageDays: 5, mountType: "ap1100");
            var c = Basic();
            c.CheckMountType = true;
            c.MountType = "AP1100";

            // The newer AP1600 model is skipped; the mount type match ignores case.
            Assert.Same(ap1100, c.SelectBest(new[] { ap1600, ap1100 }, 20.0));
        }

        [Fact]
        public void DescribeExtended_lists_only_enabled_criteria()
        {
            var c = Basic();
            Assert.False(c.HasExtendedCriteria);
            Assert.Equal("(none)", c.DescribeExtended());

            c.CheckMountType = true;
            c.MountType = "AP1100";
            c.CheckAppmVersion = false;
            c.AppmVersion = "ignored";
            Assert.True(c.HasExtendedCriteria);
            Assert.Equal("Mount=AP1100", c.DescribeExtended());
        }
    }
}
