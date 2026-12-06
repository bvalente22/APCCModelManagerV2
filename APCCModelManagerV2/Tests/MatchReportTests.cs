using System;
using System.Collections.Generic;
using Xunit;
using APCCModelManagerV2.Models;

namespace APCCModelManagerV2.Tests
{
    /// <summary>The options page Test Match report must name the same model the instructions would load.</summary>
    public class MatchReportTests
    {
        private static PointingModel Model(string name, double[] decLines, double ageDays)
        {
            var m = new PointingModel
            {
                FileName = name,
                FilePath = @"C:\models\" + name,
                DateCreated = DateTime.Now.AddDays(-ageDays),
                TotalPoints = 100
            };
            foreach (var d in decLines)
            {
                m.CoveredDecLines.Add(d);
                m.Declinations.Add(d);
            }
            return m;
        }

        private static readonly MatchCriteria Criteria = new MatchCriteria
        {
            DecTolerance = 5,
            MinLines = 2,
            MaxAgeDays = 365,
            MinPoints = 20
        };

        private static readonly List<PointingModel> Models = new List<PointingModel>
        {
            Model("older.pnt", new[] { 15.0, 18.0, 22.0, 25.0 }, ageDays: 10),
            Model("newer.pnt", new[] { 16.0, 24.0 }, ageDays: 2),
            Model("south.pnt", new[] { -40.0, -30.0 }, ageDays: 1)
        };

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Names_the_model_SelectBest_picks(bool verbose)
        {
            string expected = Criteria.SelectBest(Models, 20.0).FileName;
            Assert.Equal("newer.pnt", expected);

            string report = MatchReport.Build(Models, Criteria, "20", verbose);

            Assert.Contains(expected, report);
            Assert.Contains("BEST MATCH FOUND", report);
        }

        [Fact]
        public void Accepts_a_comma_decimal_separator()
        {
            string report = MatchReport.Build(Models, Criteria, "20,5", verbose: false);
            Assert.Contains("Test Declination: 20.50", report.Replace(',', '.'));
        }

        [Fact]
        public void Reports_input_that_is_not_a_number()
        {
            string report = MatchReport.Build(Models, Criteria, "abc", verbose: false);
            Assert.StartsWith("ERROR: Could not parse", report);
        }

        [Fact]
        public void Reports_no_match_and_an_uninitialized_database()
        {
            Assert.Contains("NO MATCHING MODEL", MatchReport.Build(Models, Criteria, "70", verbose: false).ToUpperInvariant());
            Assert.Contains("not initialized", MatchReport.Build(null, Criteria, "20", verbose: false));
        }
    }
}
