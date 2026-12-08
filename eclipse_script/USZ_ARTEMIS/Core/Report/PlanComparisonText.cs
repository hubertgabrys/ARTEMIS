using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using USZ_ARTEMIS.Core.QA;

namespace USZ_ARTEMIS.Core.Report
{
    /// <summary>A labelled explanation: a metric definition or a status criterion.</summary>
    public sealed class LegendEntry
    {
        internal LegendEntry(string name, string description, int? reference = null)
        {
            Name = name;
            Description = description;
            Reference = reference;
        }

        public string Name { get; }

        public string Description { get; }

        /// <summary>One-based index into <see cref="PlanComparisonText.References"/>, or null.</summary>
        public int? Reference { get; }

        /// <summary>The name followed by the reference marker, for example "SAS10 [3]".</summary>
        public string Heading => Reference.HasValue ? Name + " [" + Reference.Value + "]" : Name;
    }

    /// <summary>Consecutive comparison groups with the same title, shown as one section of the report.</summary>
    public sealed class PlanComparisonSection
    {
        internal PlanComparisonSection(string title, IReadOnlyList<PlanComparisonLine> lines)
        {
            Title = title;
            Lines = lines;
        }

        public string Title { get; }

        public IReadOnlyList<PlanComparisonLine> Lines { get; }

        /// <summary>True when the section is a table of metric values rather than a list of checks.</summary>
        public bool IsMetric => Lines.Count > 0 && Lines.All(line => line.IsMetric);
    }

    /// <summary>Who calculated a report, when and with which software.</summary>
    public sealed class ReportProvenance
    {
        public const string ScriptName = "USZ_ARTEMIS";
        public const string EsapiVersion = "19.0";

        /// <param name="version">Plug-in version.</param>
        /// <param name="calculated">Local time of the comparison, not of saving the PDF.</param>
        /// <param name="userName">Display name of the Eclipse user, or null.</param>
        /// <param name="userId">Identifier of the Eclipse user, or null.</param>
        public ReportProvenance(string version, DateTime calculated, string userName, string userId)
        {
            Version = version ?? throw new ArgumentNullException(nameof(version));
            CalculatedLine = string.Format(
                CultureInfo.InvariantCulture, "Calculated {0:yyyy-MM-dd HH:mm} by {1}", calculated, User(userName, userId));
        }

        public string Version { get; }

        public string CalculatedLine { get; }

        public string SoftwareLine => ScriptName + " v" + Version + "   |   ESAPI " + EsapiVersion;

        /// <summary>The footer of a PDF saved at <paramref name="saved"/>.</summary>
        public string SavedLine(DateTime saved) => string.Format(
            CultureInfo.InvariantCulture, "Saved {0:yyyy-MM-dd HH:mm} with {1} v{2}", saved, ScriptName, Version);

        private static string User(string name, string id)
        {
            bool hasName = !string.IsNullOrWhiteSpace(name);
            bool hasId = !string.IsNullOrWhiteSpace(id);
            if (hasName && hasId)
                return name + " (" + id + ")";
            if (hasName)
                return name;
            return hasId ? id : "n/a (unknown user)";
        }
    }

    /// <summary>
    /// Fixed texts shared by the report window and the PDF. The metric definitions and references follow
    /// the report of USZ_MLC_Calculator, which calculates the same SAS10 and complexity metrics.
    /// </summary>
    public static class PlanComparisonText
    {
        public const string Title = "ARTEMIS";

        /// <summary>Shown under the title in a smaller font.</summary>
        public const string Subtitle = "Comparison to base plan";

        public const string ChangeNote =
            "Change = selected plan minus base plan; pp = percentage points.";

        public const string FieldHeader = "Field";
        public const string ChangeHeader = "Change";
        public const string StatusHeader = "Status";
        public const string CheckHeader = "Result";

        /// <summary>Shown in place of an empty section, for example a plan without target volumes.</summary>
        public const string NoLines = "None found.";

        /// <summary>The headers of a metric table.</summary>
        public static string[] MetricHeaders(PlanComparisonReport report) => new[]
        {
            FieldHeader, report.SelectedPlanId, report.ReferencePlanId + " (base)", ChangeHeader, StatusHeader
        };

        /// <summary>The cells of a metric line, in the order of <see cref="MetricHeaders"/>.</summary>
        public static string[] MetricCells(PlanComparisonLine line) => new[]
        {
            line.IsPlan ? "Plan" : line.Field, line.Selected, line.Reference, line.Change ?? "n/a", StatusWord(line.Status)
        };

        public static string[] CheckHeaders => new[] { CheckHeader, StatusHeader };

        public static string[] CheckCells(PlanComparisonLine line) => new[] { line.Text, StatusWord(line.Status) };

        /// <summary>The status as a word; empty for a value shown without a judgement.</summary>
        public static string StatusWord(QaStatus? status)
        {
            if (!status.HasValue)
                return "";
            switch (status.Value)
            {
                case QaStatus.Acceptable:
                    return "OK";
                case QaStatus.Warning:
                    return "Warning";
                case QaStatus.Error:
                    return "Error";
                default:
                    throw new ArgumentOutOfRangeException(nameof(status), status, null);
            }
        }

        /// <summary>The number of lines of each status, for example "4 OK   |   1 warning   |   0 errors".</summary>
        public static string Summary(PlanComparisonReport report)
        {
            int warnings = report.Count(QaStatus.Warning);
            int errors = report.Count(QaStatus.Error);
            return string.Format(CultureInfo.InvariantCulture, "{0} OK   |   {1} warning{2}   |   {3} error{4}",
                report.Count(QaStatus.Acceptable), warnings, warnings == 1 ? "" : "s", errors, errors == 1 ? "" : "s");
        }

        /// <summary>The report sections: consecutive groups with the same title are merged.</summary>
        public static IReadOnlyList<PlanComparisonSection> Sections(PlanComparisonReport report)
        {
            var sections = new List<PlanComparisonSection>();
            string title = null;
            var lines = new List<PlanComparisonLine>();
            foreach (PlanComparisonGroup group in report.Groups)
            {
                if (title != null && group.Title != title)
                {
                    sections.Add(new PlanComparisonSection(title, lines));
                    lines = new List<PlanComparisonLine>();
                }
                title = group.Title;
                lines.AddRange(group.Lines);
            }
            if (title != null)
                sections.Add(new PlanComparisonSection(title, lines));
            return sections;
        }

        /// <summary>Definitions of the metrics that the report shows, in the order of its sections.</summary>
        public static IReadOnlyList<LegendEntry> Legend(PlanComparisonReport report)
        {
            var titles = new HashSet<string>(report.Groups.Select(group => group.Title));
            return MetricDefinitions.Where(entry => titles.Contains(entry.Key)).Select(entry => entry.Value).ToList();
        }

        /// <summary>How the statuses are assigned, for the checks and metrics that the report shows.</summary>
        public static IReadOnlyList<LegendEntry> StatusCriteria(PlanComparisonReport report)
        {
            var titles = new HashSet<string>(report.Groups.Select(group => group.Title));
            bool complexity = titles.Contains(MlcMetricComparison.Sas10Title);
            return AllStatusCriteria
                .Where(entry => entry.Key == null || titles.Contains(entry.Key) || (complexity && entry.Key == ComplexityKey))
                .Select(entry => entry.Value).ToList();
        }

        private const string ComplexityKey = "MLC complexity";

        private static readonly KeyValuePair<string, LegendEntry>[] AllStatusCriteria =
        {
            Definition(PlanComparisonReport.ChecksTitle, new LegendEntry("Dose/fx, ref. point",
                "Error if the selected plan differs from the base plan.")),
            Definition(PlanComparisonReport.TargetVolumesTitle, new LegendEntry("Target volumes",
                "Change of every target (DICOM type ending in TV, physics structures excluded) relative to the " +
                "structure with the same ID in the base plan. Warning above 20 %; error if no single structure " +
                "matches or a volume is zero.")),
            Definition(PlanComparisonReport.MonitorUnitsTitle, new LegendEntry("Monitor units",
                "Change of the total MU of the treatment beams. Warning above 20 %.")),
            Definition(MlcMetricComparison.MmoTitle, new LegendEntry("MMO",
                "Warning if the MMO decreases by more than 20 % or cannot be compared.")),
            Definition(ComplexityKey, new LegendEntry("MLC complexity",
                "SAS10, Edge Penalty, 1 - MCS and Penumbra Ratio are shown without a status. A warning marks a " +
                "value that is not available."))
        };

        /// <summary>The references, numbered from 1 in this order.</summary>
        public static readonly IReadOnlyList<string> References = new[]
        {
            "Younge KC, Matuszak MM, Moran JM, McShan DL, Fraass BA, Roberts DA. Penalization of aperture " +
            "complexity in inversely planned volumetric modulated arc therapy. Med Phys. 2012;39(11):7160–7170. " +
            "doi:10.1118/1.4762566",
            "McNiven AL, Sharpe MB, Purdie TG. A new metric for assessing IMRT modulation complexity and plan " +
            "deliverability. Med Phys. 2010;37(2):505–515. doi:10.1118/1.3276775",
            "Crowe SB, Kairn T, Kenny J, Knight RT, Hill B, Langton CM, Trapp JV. Treatment plan complexity metrics " +
            "for predicting IMRT pre-treatment quality assurance results. Australas Phys Eng Sci Med. " +
            "2014;37:475–482. doi:10.1007/s13246-014-0274-9",
            "Varian Medical Systems. Eclipse Neo Algorithms Reference Guide, P1068396-001-A. July 2026. " +
            "MLC Complexity Metrics and Penumbra Ratio, pp. 164–166."
        };

        private static readonly KeyValuePair<string, LegendEntry>[] MetricDefinitions =
        {
            Definition(MlcMetricComparison.MmoTitle, new LegendEntry("MMO",
                "Mean MLC opening: mean gap of the open leaf pairs over all control points.")),
            Definition(MlcMetricComparison.Sas10Title, new LegendEntry("SAS10",
                "Small Aperture Score: fraction of open MLC leaf pairs with an opening below 10 mm. The plan value " +
                "pools the leaf pairs of all fields.", 3)),
            Definition("Edge Penalty", new LegendEntry("Edge Penalty",
                "Ratio between the length of the exposed MLC leaf sides and the aperture area. The plan value is " +
                "the MU-weighted mean of the fields.", 1)),
            Definition("1 - MCS", new LegendEntry("1 - MCS",
                "The Modulation Complexity Score rates modulation by the relative variability of segment shape " +
                "and area. One minus MCS is shown, so a larger value means a more complex field. The plan value " +
                "is the MU-weighted mean of the fields.", 2)),
            Definition("Penumbra Ratio", new LegendEntry("Penumbra Ratio",
                "Fraction of the aperture area that is close to the aperture boundary. The plan value is the " +
                "MU-weighted mean of the fields.", 4))
        };

        private static KeyValuePair<string, LegendEntry> Definition(string title, LegendEntry entry) =>
            new KeyValuePair<string, LegendEntry>(title, entry);
    }
}
