using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using USZ_ARTEMIS.Core.Pdf;
using USZ_ARTEMIS.Core.QA;
using USZ_ARTEMIS.Core.Report;
using USZ_ARTEMIS.Core.Tests.QA;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.Report;

public sealed class PlanComparisonPdfTests
{
    private static readonly DateTime Saved = new DateTime(2026, 12, 4, 14, 30, 0);

    private static readonly ReportProvenance Provenance =
        new ReportProvenance("1.2.3.4", new DateTime(2026, 12, 4, 14, 5, 0), "Demo User", "demo");

    public PlanComparisonPdfTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    [Fact]
    public void Writes_a_pdf_whose_cross_reference_table_points_at_every_object()
    {
        string pdf = Create(PlanComparisonSamples.AccelaReport());

        Assert.StartsWith("%PDF-1.4\n", pdf);
        Assert.EndsWith("%%EOF\n", pdf);
        int startXref = int.Parse(Regex.Match(pdf, @"startxref\n(\d+)\n").Groups[1].Value);
        Assert.StartsWith("xref\n", pdf.Substring(startXref));
        MatchCollection entries = Regex.Matches(pdf.Substring(startXref), @"(\d{10}) 00000 n ");
        Assert.NotEmpty(entries);
        for (int index = 0; index < entries.Count; index++)
        {
            int offset = int.Parse(entries[index].Groups[1].Value);
            Assert.StartsWith((index + 1) + " 0 obj\n", pdf.Substring(offset));
        }

        foreach (Match match in Regex.Matches(pdf, @"<< /Length (\d+) >>\nstream\n"))
        {
            int length = int.Parse(match.Groups[1].Value);
            Assert.StartsWith("\nendstream", pdf.Substring(match.Index + match.Length + length));
        }
    }

    [Fact]
    public void Contains_every_value_of_the_qa_text_box()
    {
        PlanComparisonReport report = PlanComparisonSamples.AccelaReport();
        string pdf = Create(report);

        Assert.Contains(Literal(report.Heading + "."), pdf);
        foreach (PlanComparisonLine line in report.Lines)
        {
            string[] cells = line.IsMetric ? PlanComparisonText.MetricCells(line) : PlanComparisonText.CheckCells(line);
            foreach (string cell in cells.Where(cell => cell.Length > 0))
                Assert.Contains(Literal(cell), pdf);
        }
        foreach (PlanComparisonSection section in PlanComparisonText.Sections(report))
            Assert.Contains(Literal(section.Title), pdf);
        Assert.Contains(Literal("SBxyz01-02_1a (base)"), pdf);
    }

    [Fact]
    public void Every_line_of_the_text_box_is_in_one_report_section()
    {
        PlanComparisonReport report = PlanComparisonSamples.AccelaReport();

        var sections = PlanComparisonText.Sections(report);

        Assert.Equal(report.Lines, sections.SelectMany(section => section.Lines));
        Assert.Equal(PlanComparisonReport.ChecksTitle, sections[0].Title);
        Assert.Equal(2, sections[0].Lines.Count);
        Assert.False(sections[0].IsMetric);
        Assert.True(sections[1].IsMetric);
    }

    [Fact]
    public void Shows_the_status_summary_and_status_words()
    {
        string pdf = Create(PlanComparisonSamples.AccelaReport());

        Assert.Contains(Literal("3 OK"), pdf);
        Assert.Contains(Literal("0 warnings"), pdf);
        Assert.Contains(Literal("2 errors"), pdf);
        Assert.Contains(Literal("Error"), pdf);
        Assert.Contains(Literal("OK"), pdf);
    }

    [Fact]
    public void Defines_every_metric_group_that_the_comparison_can_report()
    {
        var titles = new[] { MlcMetricComparison.MmoTitle, MlcMetricComparison.Sas10Title }
            .Concat(MlcMetricComparison.ComplexityTitles).ToList();
        var report = new PlanComparisonReport("P1A", "P1",
            titles.Select(title => new PlanComparisonGroup(title, Array.Empty<PlanComparisonLine>())));

        Assert.Equal(titles.Count, PlanComparisonText.Legend(report).Count);
    }

    [Fact]
    public void States_the_title_user_time_footer_and_references()
    {
        string pdf = Create(PlanComparisonSamples.AccelaReport());

        Assert.Contains(Literal("ARTEMIS"), pdf);
        Assert.Contains(Literal("Comparison to base plan"), pdf);
        Assert.Contains("/Title (ARTEMIS - Comparison to base plan - SBxyz01-02_1aA / SBxyz01-02_1a)", pdf);
        Assert.DoesNotContain("Not an Eclipse report", pdf);
        Assert.Contains(Literal("Calculated 2026-12-04 14:05 by Demo User (demo)"), pdf);
        Assert.Contains(Literal("USZ_ARTEMIS v1.2.3.4   |   ESAPI 19.0"), pdf);
        Assert.Contains(Literal("Patient ID TEST-001   |   Saved 2026-12-04 14:30 with USZ_ARTEMIS v1.2.3.4"), pdf);
        Assert.Contains(Literal("SAS10 [3]"), pdf);
        Assert.Contains(Literal("References"), pdf);
        Assert.Contains("/CreationDate (D:20261204143000)", pdf);
    }

    [Fact]
    public void Explains_only_the_status_criteria_of_the_sections_shown()
    {
        var names = PlanComparisonText.StatusCriteria(PlanComparisonSamples.AccelaReport())
            .Select(entry => entry.Name).ToList();

        Assert.Equal(new[] { "Dose/fx, ref. point", "Target volumes", "Monitor units", "MLC complexity" }, names);
    }

    [Fact]
    public void Leaves_out_references_when_no_cited_metric_is_shown()
    {
        var report = new PlanComparisonReport("P1A", "P1", PlanComparisonReport.PrescriptionChecks(true, true));

        string pdf = Create(report);

        Assert.DoesNotContain(Literal("References"), pdf);
        Assert.Contains(Literal("Status criteria"), pdf);
    }

    [Fact]
    public void Continues_long_tables_on_new_pages_with_the_header_row_repeated()
    {
        string pdf = Create(PlanComparisonSamples.AccelaReport(fields: 40));

        int pages = Regex.Matches(pdf, @"/Type /Page /Parent").Count;
        Assert.True(pages >= 3);
        Assert.Contains(Literal("Page " + pages + " of " + pages), pdf);
        // Four metric tables; at least one continues on a new page with its header row.
        Assert.True(Regex.Matches(pdf, Regex.Escape(Literal(PlanComparisonText.FieldHeader))).Count > 4);
        Assert.Contains(Literal("A40"), pdf);
    }

    [Fact]
    public void Encodes_text_outside_ascii_as_windows_1252()
    {
        byte[] bytes = PlanComparisonPdf.Create(PlanComparisonSamples.AccelaReport(), "Patient Zürich Ω",
            Provenance, null, Saved);

        Assert.All(bytes, b => Assert.True(b < 128));
        Assert.Contains(@"(Patient Z\374rich ?)", Encoding.ASCII.GetString(bytes));
    }

    [Fact]
    public void Wraps_text_to_the_given_width_without_losing_words()
    {
        string text = PlanComparisonText.References[0];

        var lines = PlanComparisonPdf.Wrap(text, 200, 10);

        Assert.True(lines.Count > 1);
        Assert.All(lines, line => Assert.True(SimplePdf.TextWidth(line, 10) <= 200));
        Assert.Equal(text, string.Join(" ", lines));
    }

    private static string Create(PlanComparisonReport report) =>
        Encoding.ASCII.GetString(PlanComparisonPdf.Create(
            report, "Patient TEST-001   |   Course C1   |   Plan P1A", Provenance, "TEST-001", Saved));

    /// <summary>A PDF literal string as SimplePdf writes it (ASCII text only).</summary>
    private static string Literal(string text) =>
        "(" + text.Replace(@"\", @"\\").Replace("(", @"\(").Replace(")", @"\)") + ")";
}
