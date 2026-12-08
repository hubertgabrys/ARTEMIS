using System;
using System.Collections.Generic;
using System.Linq;

namespace USZ_ARTEMIS.Core.QA
{
    /// <summary>The MLC metrics of one treatment beam, read from ESAPI outside Core.</summary>
    public sealed class BeamMlcMetrics
    {
        private BeamMlcMetrics(
            string id, bool isAccela, double monitorUnits, double meanMlcOpening,
            SmallApertureScoreResult sas10, MlcComplexityResult complexity)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            IsAccela = isAccela;
            MonitorUnits = monitorUnits;
            MeanMlcOpening = meanMlcOpening;
            Sas10 = sas10;
            Complexity = complexity;
        }

        public string Id { get; }

        public bool IsAccela { get; }

        /// <summary>Beam meterset in MU, or NaN if it is not available in MU.</summary>
        public double MonitorUnits { get; }

        /// <summary>Mean MLC opening in mm; NaN for Accela, which does not report MMO.</summary>
        public double MeanMlcOpening { get; }

        /// <summary>SAS10; unsupported unless the beam is on Accela.</summary>
        public SmallApertureScoreResult Sas10 { get; }

        /// <summary>Edge Penalty, 1-MCS and Penumbra Ratio; unsupported unless the beam is on Accela.</summary>
        public MlcComplexityResult Complexity { get; }

        /// <summary>A beam on a treatment unit that reports MMO (Edge, TrueBeam).</summary>
        public static BeamMlcMetrics ForMmo(string id, double monitorUnits, double meanMlcOpening) =>
            new BeamMlcMetrics(id, false, monitorUnits, meanMlcOpening,
                SmallApertureScoreResult.UnsupportedMlc, MlcComplexityResult.UnsupportedMlc);

        /// <summary>A beam on Accela, which reports SAS10 and the complexity metrics instead of MMO.</summary>
        public static BeamMlcMetrics ForAccela(
            string id, double monitorUnits, SmallApertureScoreResult sas10, MlcComplexityResult complexity) =>
            new BeamMlcMetrics(id, true, monitorUnits, double.NaN, sas10, complexity);
    }

    /// <summary>
    /// The MLC metric lines of the plan comparison. Edge and TrueBeam beams report MMO only. Accela beams
    /// report SAS10 and the complexity metrics instead. A group is shown when either plan has a beam that
    /// it applies to. Beams are paired by ID and listed in the order of the selected plan.
    /// </summary>
    public static class MlcMetricComparison
    {
        public const string MmoTitle = "Mean MLC opening (MMO)";
        public const string Sas10Title = "SAS10";
        public const string NoBeamsTitle = "MLC metrics";

        private sealed class ComplexityMetric
        {
            public ComplexityMetric(string name, string title, Func<MlcComplexityResult, double?> value,
                int decimals, string unit, string changeUnit)
            {
                Name = name;
                Title = title;
                Value = value;
                Decimals = decimals;
                Unit = unit;
                ChangeUnit = changeUnit;
            }

            public string Name { get; }
            public string Title { get; }
            public Func<MlcComplexityResult, double?> Value { get; }
            public int Decimals { get; }
            public string Unit { get; }
            public string ChangeUnit { get; }
        }

        private static readonly ComplexityMetric[] ComplexityMetrics =
        {
            new ComplexityMetric("Edge penalty", "Edge Penalty", result => result.EdgePenaltyPerMm, 3, " 1/mm", " 1/mm"),
            new ComplexityMetric("1-MCS", "1 - MCS", result => result.OneMinusModulationComplexityScore, 3, "", ""),
            new ComplexityMetric("Penumbra ratio", "Penumbra Ratio", result => result.PenumbraRatioPercent, 1, "%", " pp")
        };

        /// <summary>The titles of the complexity metric groups, in the order they are reported.</summary>
        public static IReadOnlyList<string> ComplexityTitles => ComplexityMetrics.Select(metric => metric.Title).ToList();

        public static IEnumerable<PlanComparisonGroup> Groups(
            IReadOnlyList<BeamMlcMetrics> selectedBeams, IReadOnlyList<BeamMlcMetrics> referenceBeams)
        {
            if (selectedBeams == null)
                throw new ArgumentNullException(nameof(selectedBeams));
            if (referenceBeams == null)
                throw new ArgumentNullException(nameof(referenceBeams));

            List<BeamMlcMetrics> allBeams = selectedBeams.Concat(referenceBeams).ToList();
            if (allBeams.Count == 0)
            {
                yield return new PlanComparisonGroup(NoBeamsTitle, new[]
                {
                    PlanComparisonLine.Check("MLC metrics = n/a (no treatment beams)", QaStatus.Warning)
                });
                yield break;
            }

            if (!allBeams.All(beam => beam.IsAccela))
                yield return Mmo(selectedBeams, referenceBeams);

            if (allBeams.Any(beam => beam.IsAccela))
            {
                yield return Sas10(selectedBeams, referenceBeams);
                foreach (PlanComparisonGroup group in Complexity(selectedBeams, referenceBeams))
                    yield return group;
            }
        }

        private static PlanComparisonGroup Mmo(
            IReadOnlyList<BeamMlcMetrics> selectedBeams, IReadOnlyList<BeamMlcMetrics> referenceBeams)
        {
            var lines = new List<PlanComparisonLine>();
            foreach (BeamPair<BeamMlcMetrics> pair in BeamPairing.ById(selectedBeams, referenceBeams, beam => beam.Id))
            {
                string selectedText = DescribeMmo(pair.Selected, out double? selectedMmo);
                string referenceText = DescribeMmo(pair.Reference, out double? referenceMmo);
                double? displayedChange = null;
                string changeText = "n/a";
                if (selectedMmo.HasValue && referenceMmo.HasValue && Math.Abs(referenceMmo.Value) >= 1e-9)
                {
                    double change = 100.0 * (selectedMmo.Value - referenceMmo.Value) / referenceMmo.Value;
                    displayedChange = QaStatusClassifier.RoundPercentageForDisplay(change, 1);
                    string sign = displayedChange.Value >= 0 ? "+" : "";
                    changeText = $"{sign}{displayedChange:F1}%";
                }

                lines.Add(PlanComparisonLine.Metric("MMO", pair.Id, selectedText, referenceText, changeText,
                    QaStatusClassifier.ForMmoChange(displayedChange)));
            }

            return new PlanComparisonGroup(MmoTitle, lines);
        }

        private static string DescribeMmo(IReadOnlyList<BeamMlcMetrics> beamsWithSameId, out double? mmo)
        {
            mmo = null;
            string unavailable = DescribeUnavailableBeam(beamsWithSameId.Count);
            if (unavailable != null)
                return unavailable;

            if (beamsWithSameId[0].IsAccela)
                return "n/a (not for Accela)";

            double opening = beamsWithSameId[0].MeanMlcOpening;
            if (double.IsNaN(opening) || double.IsInfinity(opening))
                return "n/a (unavailable MLC opening)";

            mmo = opening;
            return $"{opening:F1} mm";
        }

        private static PlanComparisonGroup Sas10(
            IReadOnlyList<BeamMlcMetrics> selectedBeams, IReadOnlyList<BeamMlcMetrics> referenceBeams)
        {
            var lines = new List<PlanComparisonLine>();
            foreach (BeamPair<BeamMlcMetrics> pair in BeamPairing.ById(selectedBeams, referenceBeams, beam => beam.Id))
            {
                string selectedText = DescribeBeamSas10(pair.Selected, out double? selectedPercentage);
                string referenceText = DescribeBeamSas10(pair.Reference, out double? referencePercentage);
                lines.Add(ComparisonLine("SAS10", pair.Id, selectedText, selectedPercentage,
                    referenceText, referencePercentage, 1, " pp", false));
            }

            string selectedPlanText = DescribePlanSas10(selectedBeams, out double? selectedPlanPercentage);
            string referencePlanText = DescribePlanSas10(referenceBeams, out double? referencePlanPercentage);
            lines.Add(ComparisonLine("SAS10", "plan", selectedPlanText, selectedPlanPercentage,
                referencePlanText, referencePlanPercentage, 1, " pp", true));
            return new PlanComparisonGroup(Sas10Title, lines);
        }

        private static IEnumerable<PlanComparisonGroup> Complexity(
            IReadOnlyList<BeamMlcMetrics> selectedBeams, IReadOnlyList<BeamMlcMetrics> referenceBeams)
        {
            List<BeamPair<BeamMlcMetrics>> pairs =
                BeamPairing.ById(selectedBeams, referenceBeams, beam => beam.Id).ToList();
            MlcComplexityResult? selectedPlan = CombineMlcComplexity(selectedBeams);
            MlcComplexityResult? referencePlan = CombineMlcComplexity(referenceBeams);
            foreach (ComplexityMetric metric in ComplexityMetrics)
            {
                var lines = new List<PlanComparisonLine>();
                foreach (BeamPair<BeamMlcMetrics> pair in pairs)
                {
                    string selectedText = DescribeBeamComplexity(pair.Selected, metric, out double? selectedValue);
                    string referenceText = DescribeBeamComplexity(pair.Reference, metric, out double? referenceValue);
                    lines.Add(ComparisonLine(metric.Name, pair.Id, selectedText, selectedValue,
                        referenceText, referenceValue, metric.Decimals, metric.ChangeUnit, false));
                }

                string selectedPlanText = DescribePlanComplexity(selectedPlan, metric, out double? selectedPlanValue);
                string referencePlanText = DescribePlanComplexity(referencePlan, metric, out double? referencePlanValue);
                lines.Add(ComparisonLine(metric.Name, "plan", selectedPlanText, selectedPlanValue,
                    referencePlanText, referencePlanValue, metric.Decimals, metric.ChangeUnit, true));
                yield return new PlanComparisonGroup(metric.Title, lines);
            }
        }

        private static MlcComplexityResult? CombineMlcComplexity(IReadOnlyList<BeamMlcMetrics> beams)
        {
            if (beams.Count == 0)
                return null;

            return MlcComplexity.CombineFields(
                beams.Select(beam => beam.Complexity).ToList(),
                beams.Select(beam => beam.MonitorUnits).ToList());
        }

        private static string DescribeBeamComplexity(
            IReadOnlyList<BeamMlcMetrics> beamsWithSameId, ComplexityMetric metric, out double? value)
        {
            value = null;
            string unavailable = DescribeUnavailableBeam(beamsWithSameId.Count);
            if (unavailable != null)
                return unavailable;

            return DescribeComplexity(beamsWithSameId[0].Complexity, metric, out value);
        }

        private static string DescribePlanComplexity(MlcComplexityResult? plan, ComplexityMetric metric, out double? value)
        {
            value = null;
            if (!plan.HasValue)
                return "n/a (no treatment beams)";

            return DescribeComplexity(plan.Value, metric, out value);
        }

        private static string DescribeComplexity(MlcComplexityResult result, ComplexityMetric metric, out double? value)
        {
            value = metric.Value(result);
            switch (result.Status)
            {
                case MlcComplexityStatus.Available:
                    return value.Value.ToString("F" + metric.Decimals) + metric.Unit;
                case MlcComplexityStatus.UnsupportedMlc:
                    return "n/a (Accela only)";
                case MlcComplexityStatus.NoMlc:
                    return "n/a (no MLC)";
                case MlcComplexityStatus.NoControlPoints:
                    return "n/a (no control points)";
                case MlcComplexityStatus.NoOpenAperture:
                    return "n/a (no open MLC aperture)";
                case MlcComplexityStatus.InvalidMetersetWeights:
                    return "n/a (invalid meterset weights)";
                case MlcComplexityStatus.InvalidMonitorUnits:
                    return "n/a (invalid monitor units)";
                default:
                    return "n/a (invalid MLC leaf positions)";
            }
        }

        /// <summary>
        /// A value that is shown without a judgement. A line without both values is a warning and has no change.
        /// </summary>
        private static PlanComparisonLine ComparisonLine(string metric, string field,
            string selectedText, double? selectedValue, string referenceText, double? referenceValue,
            int decimals, string changeUnit, bool isPlan)
        {
            if (!selectedValue.HasValue || !referenceValue.HasValue)
                return PlanComparisonLine.Metric(metric, field, selectedText, referenceText, null, QaStatus.Warning, isPlan);

            double change = QaStatusClassifier.RoundPercentageForDisplay(
                selectedValue.Value - referenceValue.Value, decimals);
            string digits = new string('0', decimals);
            string format = $"+0.{digits};-0.{digits};0.{digits}";
            return PlanComparisonLine.Metric(metric, field, selectedText, referenceText,
                change.ToString(format) + changeUnit, null, isPlan);
        }

        private static string DescribeUnavailableBeam(int count)
        {
            if (count == 0)
                return "n/a (beam ID absent)";
            if (count > 1)
                return "n/a (duplicate beam ID)";
            return null;
        }

        private static string DescribeBeamSas10(IReadOnlyList<BeamMlcMetrics> beamsWithSameId, out double? percentage)
        {
            percentage = null;
            string unavailable = DescribeUnavailableBeam(beamsWithSameId.Count);
            if (unavailable != null)
                return unavailable;

            return DescribeSas10(beamsWithSameId[0].Sas10, out percentage);
        }

        private static string DescribePlanSas10(IReadOnlyList<BeamMlcMetrics> planBeams, out double? percentage)
        {
            percentage = null;
            if (planBeams.Count == 0)
                return "n/a (no treatment beams)";

            return DescribeSas10(SmallApertureScore.CombineBeams(planBeams.Select(beam => beam.Sas10)), out percentage);
        }

        private static string DescribeSas10(SmallApertureScoreResult score, out double? percentage)
        {
            percentage = score.Percentage;
            switch (score.Status)
            {
                case SmallApertureScoreStatus.Available:
                    return $"{percentage:F1}%";
                case SmallApertureScoreStatus.UnsupportedMlc:
                    return "n/a (Accela only)";
                case SmallApertureScoreStatus.NoMlc:
                    return "n/a (no MLC)";
                case SmallApertureScoreStatus.NoControlPoints:
                    return "n/a (no control points)";
                case SmallApertureScoreStatus.NoOpenLeafPairs:
                    return "n/a (no open MLC leaf pairs)";
                default:
                    return "n/a (invalid MLC leaf positions)";
            }
        }
    }
}
