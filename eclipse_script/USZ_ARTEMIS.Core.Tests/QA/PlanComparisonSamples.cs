using System.Collections.Generic;
using System.Linq;
using USZ_ARTEMIS.Core.QA;

namespace USZ_ARTEMIS.Core.Tests.QA;

/// <summary>Synthetic plan comparisons, built as the QA tab builds them from ESAPI.</summary>
internal static class PlanComparisonSamples
{
    public static BeamMlcMetrics Accela(string id, double mu, double sas10, double edgePenalty, double oneMinusMcs,
        double penumbraRatio, long openCount = 100) =>
        BeamMlcMetrics.ForAccela(id, mu,
            new SmallApertureScoreResult(SmallApertureScoreStatus.Available, sas10, openCount,
                (long)System.Math.Round(sas10 * openCount / 100.0)),
            new MlcComplexityResult(MlcComplexityStatus.Available, edgePenalty, oneMinusMcs, penumbraRatio));

    public static PlanComparisonReport AccelaReport(int fields = 2)
    {
        List<BeamMlcMetrics> selected = Enumerable.Range(1, fields)
            .Select(i => Accela("A" + i, 100 + i, 20, 0.120 + i / 1000.0, 0.410, 30.0)).ToList();
        List<BeamMlcMetrics> reference = Enumerable.Range(1, fields)
            .Select(i => Accela("A" + i, 100, 10, 0.100, 0.400, 25.0)).ToList();

        var groups = new List<PlanComparisonGroup>();
        groups.AddRange(PlanComparisonReport.PrescriptionChecks(true, false));
        groups.AddRange(MlcMetricComparison.Groups(selected, reference));
        groups.Add(new PlanComparisonGroup(PlanComparisonReport.TargetVolumesTitle, new[]
        {
            PlanComparisonLine.Check("PTV_High change = 2.00 % (1.50 cc)", QaStatus.Acceptable),
            PlanComparisonLine.Check("CTV_High not matched or zero volume", QaStatus.Error)
        }));
        groups.Add(PlanComparisonReport.MonitorUnitChange(selected.Sum(b => b.MonitorUnits), 100.0 * fields));
        return new PlanComparisonReport("SBxyz01-02_1aA", "SBxyz01-02_1a", groups);
    }

    /// <summary>The QA text box as plain lines: heading, then each group and a separator, with status symbols.</summary>
    public static List<string> TextLines(PlanComparisonReport report)
    {
        var lines = new List<string> { report.Heading };
        foreach (PlanComparisonGroup group in report.Groups)
        {
            lines.AddRange(group.Lines.Select(line => Prefix(line.Status) + line.Text));
            lines.Add("________________");
        }
        return lines;
    }

    private static string Prefix(QaStatus? status)
    {
        switch (status)
        {
            case QaStatus.Acceptable: return "✓ ";
            case QaStatus.Warning: return "⚠ ";
            case QaStatus.Error: return "✗ ";
            default: return "";
        }
    }
}
