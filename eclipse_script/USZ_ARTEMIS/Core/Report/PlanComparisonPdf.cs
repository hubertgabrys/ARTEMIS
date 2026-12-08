using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using USZ_ARTEMIS.Core.Pdf;
using USZ_ARTEMIS.Core.QA;

namespace USZ_ARTEMIS.Core.Report
{
    /// <summary>
    /// The plan comparison as an A4 PDF: title and subtitle, a box with the compared plans and the provenance, plan
    /// description, status summary, one section per group of the QA text box, metric definitions, status criteria and
    /// references. The layout and colours follow the PDFs of USZ_MLC_Calculator and USZ_ContourComparison. Text is
    /// WinAnsi: characters outside Windows-1252 are printed as '?'.
    /// </summary>
    public static class PlanComparisonPdf
    {
        private const double Margin = 50;
        private const double BodySize = 10;
        private const double TableSize = 9.5;
        private const double MinimumTableSize = 6;
        private const double SectionSize = 14;
        private const double SmallSectionSize = 12;
        private const double LegendSize = 9;
        private const double LegendNameWidth = 110;
        private const double ReferenceSize = 8;
        private const double ReferenceNumberWidth = 20;
        private const double StatementSize = 12;
        private const double SubtitleSize = 14;
        private const double FooterOffset = 30;
        private const double BottomSpace = 60;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal static readonly PdfColor Black = new PdfColor(0, 0, 0);
        internal static readonly PdfColor White = new PdfColor(1, 1, 1);
        internal static readonly PdfColor Accent = PdfColor.FromRgb(0x00, 0x69, 0x5C);
        internal static readonly PdfColor DarkAccent = PdfColor.FromRgb(0x00, 0x4D, 0x40);
        internal static readonly PdfColor Tint = PdfColor.FromRgb(0xEE, 0xF6, 0xF5);
        internal static readonly PdfColor Gray = PdfColor.FromRgb(0x55, 0x55, 0x55);
        internal static readonly PdfColor LightGray = PdfColor.FromRgb(0x77, 0x77, 0x77);
        internal static readonly PdfColor Rule = PdfColor.FromRgb(0xD3, 0xD3, 0xD3);
        // The status colours of the QA text box, darkened where needed for print: green, dark orange and red.
        internal static readonly PdfColor Ok = PdfColor.FromRgb(0x2E, 0x7D, 0x32);
        internal static readonly PdfColor Warning = PdfColor.FromRgb(0xE6, 0x51, 0x00);
        internal static readonly PdfColor Error = PdfColor.FromRgb(0xC6, 0x28, 0x28);

        /// <param name="report">The comparison, as shown in the QA text box.</param>
        /// <param name="planDescription">Patient, course, plans and machine line under the statement box.</param>
        /// <param name="provenance">Who calculated the comparison, when and with which version.</param>
        /// <param name="patientId">Patient ID in the footer of every page, or null.</param>
        /// <param name="saved">Time of saving, printed in the footer and stored in the PDF properties.</param>
        public static byte[] Create(
            PlanComparisonReport report,
            string planDescription,
            ReportProvenance provenance,
            string patientId,
            DateTime saved)
        {
            if (report == null)
                throw new ArgumentNullException(nameof(report));
            if (provenance == null)
                throw new ArgumentNullException(nameof(provenance));

            var layout = new Layout(new SimplePdf());
            layout.Paragraph(PlanComparisonText.Title, Margin, layout.ContentWidth, 22, Black, false);
            layout.Paragraph(PlanComparisonText.Subtitle, Margin, layout.ContentWidth, SubtitleSize, Gray, false);
            layout.Space(6);
            layout.StatementBox(report.Heading + ".", new[] { provenance.CalculatedLine, provenance.SoftwareLine });
            layout.Space(6);
            layout.Paragraph(planDescription ?? "", Margin, layout.ContentWidth, BodySize, Gray, false);
            layout.Space(4);
            layout.StatusSummary(report);

            foreach (PlanComparisonSection section in PlanComparisonText.Sections(report))
            {
                layout.Section(section.Title, SectionSize);
                if (section.IsMetric)
                {
                    layout.Table(
                        PlanComparisonText.MetricHeaders(report),
                        new[] { false, true, true, true, false },
                        section.Lines.Select(line => new TableRow(
                            PlanComparisonText.MetricCells(line), line.Status, line.IsPlan)).ToList(),
                        stretchColumn: -1);
                }
                else
                {
                    layout.Table(
                        PlanComparisonText.CheckHeaders,
                        new[] { false, false },
                        section.Lines.Select(line => new TableRow(
                            PlanComparisonText.CheckCells(line), line.Status, false)).ToList(),
                        stretchColumn: 0);
                }
            }

            IReadOnlyList<LegendEntry> legend = PlanComparisonText.Legend(report);
            if (legend.Count > 0)
            {
                layout.Section("Metrics", SmallSectionSize);
                layout.Paragraph(PlanComparisonText.ChangeNote, Margin, layout.ContentWidth, LegendSize, Gray, false);
                layout.Space(3);
                foreach (LegendEntry entry in legend)
                    layout.Hanging(entry.Heading, LegendNameWidth, entry.Description, LegendSize, Accent, Black);
            }

            layout.Section("Status criteria", SmallSectionSize);
            foreach (LegendEntry entry in PlanComparisonText.StatusCriteria(report))
                layout.Hanging(entry.Heading, LegendNameWidth, entry.Description, LegendSize, Accent, Black);

            if (legend.Any(entry => entry.Reference.HasValue))
            {
                layout.Section("References", SmallSectionSize);
                for (int index = 0; index < PlanComparisonText.References.Count; index++)
                {
                    layout.Hanging("[" + (index + 1) + "]", ReferenceNumberWidth, PlanComparisonText.References[index],
                        ReferenceSize, Gray, Gray);
                }
            }

            string footer = (string.IsNullOrWhiteSpace(patientId) ? "" : "Patient ID " + patientId + "   |   ") +
                provenance.SavedLine(saved);
            layout.Footers(footer);
            return layout.Pdf.ToBytes(
                PlanComparisonText.Title + " - " + PlanComparisonText.Subtitle + " - " + report.SelectedPlanId + " / " + report.ReferencePlanId, saved);
        }

        /// <summary>The PDF colour of a status; black for a value shown without a judgement.</summary>
        internal static PdfColor StatusColor(QaStatus? status)
        {
            if (!status.HasValue)
                return Black;
            switch (status.Value)
            {
                case QaStatus.Acceptable:
                    return Ok;
                case QaStatus.Warning:
                    return Warning;
                default:
                    return Error;
            }
        }

        /// <summary>
        /// Splits text into lines no wider than <paramref name="width"/>. Line breaks and tabs count as spaces; a word
        /// that is wider than a line is split between characters.
        /// </summary>
        public static List<string> Wrap(string text, double width, double fontSize, bool bold = false)
        {
            var lines = new List<string>();
            string line = "";
            string normalised = new string((text ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray());
            foreach (string word in normalised.Split(' '))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (SimplePdf.TextWidth(candidate, fontSize, bold) <= width)
                {
                    line = candidate;
                    continue;
                }
                if (line.Length > 0)
                    lines.Add(line);
                line = word;
                while (line.Length > 1 && SimplePdf.TextWidth(line, fontSize, bold) > width)
                {
                    int fit = 1;
                    while (fit < line.Length && SimplePdf.TextWidth(line.Substring(0, fit + 1), fontSize, bold) <= width)
                        fit++;
                    lines.Add(line.Substring(0, fit));
                    line = line.Substring(fit);
                }
            }
            lines.Add(line);
            return lines;
        }

        private sealed class TableRow
        {
            public TableRow(string[] cells, QaStatus? status, bool isPlan)
            {
                Cells = cells;
                Status = status;
                IsPlan = isPlan;
            }

            public string[] Cells { get; }

            public QaStatus? Status { get; }

            /// <summary>Drawn bold on a tinted band, like the plan row of the MLC Calculator report.</summary>
            public bool IsPlan { get; }
        }

        /// <summary>Places content from top to bottom and starts a new page when the current one is full.</summary>
        private sealed class Layout
        {
            private const double CellPadding = 6;
            private const double FrameLine = 0.75;

            private int page;
            private double top;

            public Layout(SimplePdf pdf)
            {
                Pdf = pdf;
                ContentWidth = pdf.PageWidth - 2 * Margin;
                page = pdf.AddPage();
                top = Margin;
            }

            public SimplePdf Pdf { get; }

            public double ContentWidth { get; }

            private double BottomLimit => Pdf.PageHeight - BottomSpace;

            private static double LineHeight(double fontSize) => fontSize * 1.3;

            public void Space(double height) => top += height;

            /// <summary>Starts a new page unless <paramref name="height"/> still fits on this one.</summary>
            private void KeepTogether(double height)
            {
                if (top + height > BottomLimit)
                {
                    page = Pdf.AddPage();
                    top = Margin;
                }
            }

            /// <summary>The bold comparison line followed by the provenance lines, in a tinted box.</summary>
            public void StatementBox(string heading, IList<string> lines)
            {
                const double bar = 4, border = 0.75, padding = 8;
                double x = Margin + bar + padding;
                double width = ContentWidth - bar - 2 * padding;
                double height = 2 * padding +
                    Wrap(heading, width, StatementSize, true).Count * LineHeight(StatementSize) +
                    lines.Sum(line => Wrap(line, width, BodySize).Count) * LineHeight(BodySize);

                KeepTogether(height);
                Pdf.FillRectangle(page, Margin, top, ContentWidth, height, Accent);
                Pdf.FillRectangle(page, Margin + bar, top + border, ContentWidth - bar - border, height - 2 * border, Tint);
                top += padding;
                Paragraph(heading, x, width, StatementSize, DarkAccent, true);
                foreach (string line in lines)
                    Paragraph(line, x, width, BodySize, Gray, false);
                top += padding;
            }

            /// <summary>The number of OK, warning and error lines, each in its status colour.</summary>
            public void StatusSummary(PlanComparisonReport report)
            {
                KeepTogether(LineHeight(BodySize));
                double x = Margin;
                double baseline = top + BodySize;
                string[] parts = PlanComparisonText.Summary(report).Split(new[] { "   |   " }, StringSplitOptions.None);
                QaStatus[] statuses = { QaStatus.Acceptable, QaStatus.Warning, QaStatus.Error };
                for (int index = 0; index < parts.Length; index++)
                {
                    if (index > 0)
                    {
                        Pdf.Text(page, x, baseline, BodySize, LightGray, "   |   ");
                        x += SimplePdf.TextWidth("   |   ", BodySize);
                    }
                    Pdf.Text(page, x, baseline, BodySize, StatusColor(statuses[index]), parts[index], true);
                    x += SimplePdf.TextWidth(parts[index], BodySize, true);
                }
                top += LineHeight(BodySize);
            }

            public void Section(string heading, double fontSize)
            {
                Space(12);
                // Keep the heading with its table header and at least two rows.
                KeepTogether(LineHeight(fontSize) + 3 + 3 * TableSize * 1.7);
                Paragraph(heading, Margin, ContentWidth, fontSize, Black, false);
                Space(3);
            }

            public void Paragraph(string text, double x, double width, double fontSize, PdfColor color, bool bold)
            {
                foreach (string line in Wrap(text, width, fontSize, bold))
                {
                    KeepTogether(LineHeight(fontSize));
                    Pdf.Text(page, x, top + fontSize, fontSize, color, line, bold);
                    top += LineHeight(fontSize);
                }
            }

            /// <summary>A label with the text wrapped in a column to its right.</summary>
            public void Hanging(
                string label, double labelWidth, string text, double fontSize, PdfColor labelColor, PdfColor textColor)
            {
                List<string> lines = Wrap(text, ContentWidth - labelWidth, fontSize);
                KeepTogether(lines.Count * LineHeight(fontSize));
                Pdf.Text(page, Margin, top + fontSize, fontSize, labelColor, label);
                foreach (string line in lines)
                {
                    Pdf.Text(page, Margin + labelWidth, top + fontSize, fontSize, textColor, line);
                    top += LineHeight(fontSize);
                }
                Space(2);
            }

            /// <summary>
            /// A table in the colours of the MLC Calculator report. The status column is coloured by status; the plan
            /// row is bold on a tinted band. Cells that are too wide wrap within their column. The font shrinks if the
            /// table is wider than the page. The header row is repeated after a page break.
            /// </summary>
            /// <param name="stretchColumn">Column that takes the remaining page width, or -1 to share it.</param>
            public void Table(string[] headers, bool[] rightAligned, List<TableRow> rows, int stretchColumn)
            {
                double fontSize = TableSize;
                double[] widths = ColumnWidths(headers, rows, fontSize);
                while (widths.Sum() > ContentWidth && fontSize > MinimumTableSize)
                {
                    fontSize = Math.Max(MinimumTableSize, Math.Floor(fontSize * ContentWidth / widths.Sum() * 4) / 4);
                    widths = ColumnWidths(headers, rows, fontSize);
                }
                if (widths.Sum() > ContentWidth)
                {
                    // Take the overflow from the chosen, else the widest, column; its cells wrap.
                    int column = stretchColumn >= 0 ? stretchColumn : Array.IndexOf(widths, widths.Max());
                    widths[column] = Math.Max(4 * CellPadding, widths[column] + ContentWidth - widths.Sum());
                }
                else if (stretchColumn >= 0)
                {
                    widths[stretchColumn] += ContentWidth - widths.Sum();
                }
                else
                {
                    // Every table spans the page width, so that the sections line up.
                    double extra = (ContentWidth - widths.Sum()) / widths.Length;
                    for (int column = 0; column < widths.Length; column++)
                        widths[column] += extra;
                }

                double rowHeight = fontSize * 1.7;
                double tableWidth = widths.Sum();

                KeepTogether(2 * rowHeight);
                double tableTop = top;
                Heading(headers, rightAligned, widths, fontSize, rowHeight, tableWidth);
                if (rows.Count == 0)
                {
                    Pdf.Text(page, Margin + CellPadding, top + (rowHeight + fontSize * 0.7) / 2, fontSize, LightGray,
                        PlanComparisonText.NoLines);
                    top += rowHeight;
                }

                foreach (TableRow row in rows)
                {
                    List<string>[] cellLines = row.Cells
                        .Select((cell, column) => Wrap(cell, widths[column] - 2 * CellPadding, fontSize, row.IsPlan))
                        .ToArray();
                    double height = rowHeight + (cellLines.Max(lines => lines.Count) - 1) * LineHeight(fontSize);
                    if (top + height > BottomLimit)
                    {
                        Frame(tableTop, tableWidth);
                        KeepTogether(BottomLimit);
                        tableTop = top;
                        Heading(headers, rightAligned, widths, fontSize, rowHeight, tableWidth);
                    }

                    if (row.IsPlan)
                    {
                        Pdf.FillRectangle(page, Margin, top, tableWidth, height, Tint);
                        Pdf.FillRectangle(page, Margin, top, tableWidth, FrameLine, Accent);
                    }

                    double left = Margin;
                    int statusColumn = headers.Length - 1;
                    for (int column = 0; column < headers.Length; column++)
                    {
                        bool isStatus = column == statusColumn;
                        bool bold = row.IsPlan || isStatus;
                        PdfColor color = isStatus ? StatusColor(row.Status) : Black;
                        double baseline = top + (rowHeight + fontSize * 0.7) / 2;
                        foreach (string line in cellLines[column])
                        {
                            double x = rightAligned[column]
                                ? left + widths[column] - CellPadding - SimplePdf.TextWidth(line, fontSize, bold)
                                : left + CellPadding;
                            Pdf.Text(page, x, baseline, fontSize, color, line, bold);
                            baseline += LineHeight(fontSize);
                        }
                        left += widths[column];
                    }
                    top += height;
                    if (!row.IsPlan)
                        Pdf.FillRectangle(page, Margin, top - 0.5, tableWidth, 0.5, Rule);
                }
                Frame(tableTop, tableWidth);
            }

            public void Footers(string footer)
            {
                double baseline = Pdf.PageHeight - FooterOffset;
                for (int index = 0; index < Pdf.PageCount; index++)
                {
                    string pageText = string.Format(Inv, "Page {0} of {1}", index + 1, Pdf.PageCount);
                    Pdf.Text(index, Margin, baseline, 8, LightGray, footer);
                    Pdf.Text(index, Margin + ContentWidth - SimplePdf.TextWidth(pageText, 8), baseline, 8, LightGray,
                        pageText);
                }
            }

            private void Heading(
                string[] headers, bool[] rightAligned, double[] widths, double fontSize, double rowHeight,
                double tableWidth)
            {
                Pdf.FillRectangle(page, Margin, top, tableWidth, rowHeight, Accent);
                double baseline = top + (rowHeight + fontSize * 0.7) / 2;
                double left = Margin;
                for (int column = 0; column < headers.Length; column++)
                {
                    double x = rightAligned[column]
                        ? left + widths[column] - CellPadding - SimplePdf.TextWidth(headers[column], fontSize)
                        : left + CellPadding;
                    Pdf.Text(page, x, baseline, fontSize, White, headers[column]);
                    left += widths[column];
                }
                top += rowHeight;
            }

            private void Frame(double tableTop, double tableWidth)
            {
                Pdf.FillRectangle(page, Margin, tableTop, tableWidth, FrameLine, Accent);
                Pdf.FillRectangle(page, Margin, top - FrameLine, tableWidth, FrameLine, Accent);
                Pdf.FillRectangle(page, Margin, tableTop, FrameLine, top - tableTop, Accent);
                Pdf.FillRectangle(page, Margin + tableWidth - FrameLine, tableTop, FrameLine, top - tableTop, Accent);
            }

            /// <summary>Column widths from the widest cell; plan rows and the status column are measured bold.</summary>
            private static double[] ColumnWidths(string[] headers, List<TableRow> rows, double fontSize)
            {
                var widths = new double[headers.Length];
                for (int column = 0; column < headers.Length; column++)
                {
                    bool isStatus = column == headers.Length - 1;
                    double widest = SimplePdf.TextWidth(headers[column], fontSize);
                    foreach (TableRow row in rows)
                    {
                        widest = Math.Max(widest,
                            SimplePdf.TextWidth(row.Cells[column], fontSize, row.IsPlan || isStatus));
                    }
                    // Same proportions as the minimum column widths of the MLC Calculator report.
                    double minimum = (column == 0 ? 80 : 60) * fontSize / TableSize;
                    widths[column] = Math.Max(minimum, widest + 2 * CellPadding);
                }
                return widths;
            }
        }
    }
}
