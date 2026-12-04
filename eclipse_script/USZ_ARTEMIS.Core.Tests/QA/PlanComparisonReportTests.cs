using System;
using System.Globalization;
using System.Linq;
using USZ_ARTEMIS.Core.QA;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.QA;

/// <summary>
/// The lines of "Compare to original plan". The expected texts are those the QA text box showed before the
/// comparison was moved into Core, so Edge and TrueBeam plans keep their output.
/// </summary>
public sealed class PlanComparisonReportTests
{
    public PlanComparisonReportTests()
    {
        // The text box formats with the current culture; pin it so the expected decimal points hold.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    [Fact]
    public void Edge_plans_report_mmo_with_the_text_box_lines_and_separators()
    {
        var selected = new[] { BeamMlcMetrics.ForMmo("B1", 100, 10.0), BeamMlcMetrics.ForMmo("B2", 100, 7.0) };
        var reference = new[] { BeamMlcMetrics.ForMmo("B1", 100, 12.5), BeamMlcMetrics.ForMmo("B3", 100, 8.0) };
        var groups = PlanComparisonReport.PrescriptionChecks(true, true)
            .Concat(MlcMetricComparison.Groups(selected, reference))
            .Concat(new[]
            {
                new PlanComparisonGroup(PlanComparisonReport.TargetVolumesTitle, Array.Empty<PlanComparisonLine>()),
                PlanComparisonReport.MonitorUnitChange(200, 160)
            });

        var report = new PlanComparisonReport("P1A", "P1", groups);

        Assert.Equal(new[]
        {
            "Plan P1A compared with base plan P1",
            "✓ Dose/fx is identical",
            "________________",
            "✓ Ref. point is identical",
            "________________",
            "✓ MMO B1 = 10.0 mm (ref. 12.5 mm; -20.0%)",
            "⚠ MMO B2 = 7.0 mm (ref. n/a (beam ID absent); n/a)",
            "⚠ MMO B3 = n/a (beam ID absent) (ref. 8.0 mm; n/a)",
            "________________",
            "________________",
            "⚠ MUs Change = 25.0 %",
            "________________"
        }, PlanComparisonSamples.TextLines(report));
    }

    [Fact]
    public void Accela_plans_report_sas10_and_complexity_instead_of_mmo()
    {
        PlanComparisonReport report = PlanComparisonSamples.AccelaReport();

        Assert.Equal(new[]
        {
            PlanComparisonReport.ChecksTitle, PlanComparisonReport.ChecksTitle, MlcMetricComparison.Sas10Title,
            "Edge Penalty", "1 - MCS", "Penumbra Ratio", PlanComparisonReport.TargetVolumesTitle,
            PlanComparisonReport.MonitorUnitsTitle
        }, report.Groups.Select(group => group.Title));

        var text = PlanComparisonSamples.TextLines(report);
        Assert.Contains("✗ Ref. point is different!", text);
        Assert.Contains("SAS10 A1 = 20.0% (ref. 10.0%; +10.0 pp)", text);
        Assert.Contains("SAS10 plan = 20.0% (ref. 10.0%; +10.0 pp)", text);
        Assert.Contains("Edge penalty A1 = 0.121 1/mm (ref. 0.100 1/mm; +0.021 1/mm)", text);
        Assert.Contains("1-MCS A2 = 0.410 (ref. 0.400; +0.010)", text);
        Assert.Contains("Penumbra ratio plan = 30.0% (ref. 25.0%; +5.0 pp)", text);
        Assert.Contains("✓ MUs Change = 1.5 %", text);
        Assert.DoesNotContain(text, line => line.Contains("MMO"));
    }

    [Fact]
    public void Metric_lines_keep_their_parts_for_the_report_table()
    {
        PlanComparisonLine plan = PlanComparisonSamples.AccelaReport().Groups
            .Single(group => group.Title == MlcMetricComparison.Sas10Title).Lines.Last();

        Assert.True(plan.IsMetric);
        Assert.True(plan.IsPlan);
        Assert.Equal("plan", plan.Field);
        Assert.Equal("20.0%", plan.Selected);
        Assert.Equal("10.0%", plan.Reference);
        Assert.Equal("+10.0 pp", plan.Change);
        Assert.Null(plan.Status);
    }

    [Fact]
    public void A_beam_missing_from_one_plan_is_a_warning_without_change()
    {
        var selected = new[]
        {
            PlanComparisonSamples.Accela("A1", 100, 20, 0.1, 0.4, 25),
            PlanComparisonSamples.Accela("A2", 100, 20, 0.1, 0.4, 25)
        };
        var reference = new[] { PlanComparisonSamples.Accela("A1", 100, 10, 0.1, 0.4, 25) };

        PlanComparisonLine missing = MlcMetricComparison.Groups(selected, reference).First().Lines[1];

        Assert.Equal("SAS10 A2 = 20.0% (ref. n/a (beam ID absent))", missing.Text);
        Assert.Equal(QaStatus.Warning, missing.Status);
        Assert.Null(missing.Change);
    }

    [Fact]
    public void Plan_complexity_needs_every_beam_meterset_in_mu()
    {
        var selected = new[]
        {
            PlanComparisonSamples.Accela("A1", 100, 20, 0.1, 0.4, 25),
            PlanComparisonSamples.Accela("A2", double.NaN, 20, 0.1, 0.4, 25)
        };

        PlanComparisonLine plan = MlcMetricComparison.Groups(selected, selected)
            .Single(group => group.Title == "Edge Penalty").Lines.Last();

        Assert.Equal("Edge penalty plan = n/a (invalid monitor units) (ref. n/a (invalid monitor units))", plan.Text);
        Assert.Equal(QaStatus.Warning, plan.Status);
    }

    [Fact]
    public void Plans_without_treatment_beams_report_one_warning()
    {
        PlanComparisonGroup group = MlcMetricComparison.Groups(
            Array.Empty<BeamMlcMetrics>(), Array.Empty<BeamMlcMetrics>()).Single();

        Assert.Equal("MLC metrics = n/a (no treatment beams)", group.Lines.Single().Text);
        Assert.Equal(QaStatus.Warning, group.Lines.Single().Status);
    }

    [Fact]
    public void Mixed_units_report_mmo_and_the_accela_metrics()
    {
        var selected = new[] { PlanComparisonSamples.Accela("A1", 100, 20, 0.1, 0.4, 25) };
        var reference = new[] { BeamMlcMetrics.ForMmo("A1", 100, 10.0) };

        var groups = MlcMetricComparison.Groups(selected, reference).ToList();

        Assert.Equal(MlcMetricComparison.MmoTitle, groups[0].Title);
        Assert.Equal("MMO A1 = n/a (not for Accela) (ref. 10.0 mm; n/a)", groups[0].Lines.Single().Text);
        Assert.Equal("SAS10 A1 = 20.0% (ref. n/a (Accela only))", groups[1].Lines[0].Text);
    }

    [Fact]
    public void Counts_lines_by_status()
    {
        PlanComparisonReport report = PlanComparisonSamples.AccelaReport();

        Assert.Equal(3, report.Count(QaStatus.Acceptable));
        Assert.Equal(0, report.Count(QaStatus.Warning));
        Assert.Equal(2, report.Count(QaStatus.Error));
    }
}
