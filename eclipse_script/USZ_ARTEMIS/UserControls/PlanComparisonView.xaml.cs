using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using USZ_ARTEMIS.Core.QA;
using USZ_ARTEMIS.Core.Report;

namespace USZ_ARTEMIS
{
    /// <summary>
    /// The plan comparison report for Accela plans, with a button that saves it as PDF. It shows the same lines as
    /// the QA text box, grouped into tables.
    /// </summary>
    public partial class PlanComparisonView : UserControl
    {
        private static readonly Brush AccentBrush = Frozen(Color.FromRgb(0x00, 0x69, 0x5C));
        private static readonly Brush TintBrush = Frozen(Color.FromRgb(0xEE, 0xF6, 0xF5));
        private static readonly Brush OkBrush = Frozen(Color.FromRgb(0x2E, 0x7D, 0x32));
        private static readonly Brush WarningBrush = Frozen(Color.FromRgb(0xE6, 0x51, 0x00));
        private static readonly Brush ErrorBrush = Frozen(Color.FromRgb(0xC6, 0x28, 0x28));

        private readonly PlanComparisonReport report;
        private readonly string planDescription;
        private readonly ReportProvenance provenance;
        private readonly string patientId;
        private readonly string defaultFileName;

        /// <param name="report">The comparison, as shown in the QA text box for other machines.</param>
        /// <param name="planDescription">Patient, course, plans and machine line under the statement box.</param>
        /// <param name="provenance">Who calculated the comparison, when and with which version.</param>
        /// <param name="patientId">Patient ID in the footer of the PDF.</param>
        /// <param name="defaultFileName">File name proposed when saving the PDF.</param>
        public PlanComparisonView(
            PlanComparisonReport report,
            string planDescription,
            ReportProvenance provenance,
            string patientId,
            string defaultFileName)
        {
            InitializeComponent();
            this.report = report ?? throw new ArgumentNullException(nameof(report));
            this.planDescription = planDescription;
            this.provenance = provenance ?? throw new ArgumentNullException(nameof(provenance));
            this.patientId = patientId;
            this.defaultFileName = defaultFileName;

            TitleText.Text = PlanComparisonText.Title;
            SubtitleText.Text = PlanComparisonText.Subtitle;
            HeadingText.Text = report.Heading + ".";
            CalculatedText.Text = provenance.CalculatedLine;
            SoftwareText.Text = provenance.SoftwareLine;
            PlanText.Text = planDescription;
            FillSummary();
            FillSections();
            FillLegend();
        }

        /// <summary>Removes characters that Windows does not allow in file names.</summary>
        public static string SafeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            return new string(name.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
        }

        private void SavePdf_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Save plan comparison as PDF",
                Filter = "PDF files (*.pdf)|*.pdf",
                DefaultExt = ".pdf",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = defaultFileName
            };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true)
                return;

            try
            {
                byte[] pdf = PlanComparisonPdf.Create(report, planDescription, provenance, patientId, DateTime.Now);
                File.WriteAllBytes(dialog.FileName, pdf);

                SaveStatusText.Text = "Saved: " + dialog.FileName;
                SaveStatusText.Visibility = Visibility.Visible;
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    Window.GetWindow(this),
                    "The PDF could not be saved.\n\n" + exception.Message,
                    "Save as PDF",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void FillSummary()
        {
            string[] parts = PlanComparisonText.Summary(report).Split(new[] { "   |   " }, StringSplitOptions.None);
            Brush[] brushes = { OkBrush, WarningBrush, ErrorBrush };
            for (int index = 0; index < parts.Length; index++)
            {
                if (index > 0)
                    SummaryText.Inlines.Add(new System.Windows.Documents.Run("   |   ") { Foreground = Brushes.Gray });
                SummaryText.Inlines.Add(new System.Windows.Documents.Run(parts[index]) { Foreground = brushes[index] });
            }
        }

        private void FillSections()
        {
            foreach (PlanComparisonSection section in PlanComparisonText.Sections(report))
            {
                SectionsPanel.Children.Add(new TextBlock
                {
                    Text = section.Title,
                    FontSize = 18,
                    Margin = new Thickness(0, 16, 0, 6)
                });

                bool isMetric = section.IsMetric;
                string[] headers = isMetric ? PlanComparisonText.MetricHeaders(report) : PlanComparisonText.CheckHeaders;
                var grid = new Grid();
                for (int column = 0; column < headers.Length; column++)
                {
                    bool stretch = !isMetric && column == 0;
                    grid.ColumnDefinitions.Add(new ColumnDefinition
                    {
                        Width = stretch ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
                        MinWidth = column == 0 ? 150 : 115
                    });
                }

                int row = 0;
                AddBand(grid, row, AccentBrush, Brushes.Transparent, new Thickness(0), headers.Length);
                AddRow(grid, row++, headers, null, Brushes.White, FontWeights.Normal, isMetric);
                if (section.Lines.Count == 0)
                {
                    AddRow(grid, row, new[] { PlanComparisonText.NoLines }, null, Brushes.Gray, FontWeights.Normal, false);
                }

                foreach (PlanComparisonLine line in section.Lines)
                {
                    string[] cells = isMetric ? PlanComparisonText.MetricCells(line) : PlanComparisonText.CheckCells(line);
                    if (line.IsPlan)
                        AddBand(grid, row, TintBrush, AccentBrush, new Thickness(0, 1, 0, 0), headers.Length);
                    else
                        AddBand(grid, row, Brushes.Transparent, Brushes.LightGray, new Thickness(0, 0, 0, 1), headers.Length);
                    AddRow(grid, row++, cells, line.Status, Brushes.Black,
                        line.IsPlan ? FontWeights.Bold : FontWeights.Normal, isMetric);
                }

                SectionsPanel.Children.Add(new Border
                {
                    BorderBrush = AccentBrush,
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = isMetric ? HorizontalAlignment.Left : HorizontalAlignment.Stretch,
                    Child = grid
                });
            }
        }

        private void FillLegend()
        {
            IReadOnlyList<LegendEntry> legend = PlanComparisonText.Legend(report);
            ChangeNoteText.Text = PlanComparisonText.ChangeNote;
            LegendPanel.Visibility = legend.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            FillHanging(LegendGrid, legend.Select(entry => entry.Heading), legend.Select(entry => entry.Description),
                AccentBrush);
            IReadOnlyList<LegendEntry> criteria = PlanComparisonText.StatusCriteria(report);
            FillHanging(CriteriaGrid, criteria.Select(entry => entry.Heading),
                criteria.Select(entry => entry.Description), AccentBrush);

            ReferencesPanel.Visibility = legend.Any(entry => entry.Reference.HasValue)
                ? Visibility.Visible
                : Visibility.Collapsed;
            FillHanging(ReferencesGrid,
                PlanComparisonText.References.Select((reference, index) => "[" + (index + 1) + "]"),
                PlanComparisonText.References, null);
        }

        private static void FillHanging(Grid grid, IEnumerable<string> labels, IEnumerable<string> texts, Brush labelBrush)
        {
            int row = 0;
            foreach (var entry in labels.Zip(texts, (label, text) => new { label, text }))
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var label = new TextBlock { Text = entry.label };
                if (labelBrush != null)
                    label.Foreground = labelBrush;
                var text = new TextBlock
                {
                    Text = entry.text,
                    Margin = new Thickness(0, 0, 0, 2),
                    TextWrapping = TextWrapping.Wrap
                };
                Grid.SetRow(label, row);
                Grid.SetRow(text, row++);
                Grid.SetColumn(text, 1);
                grid.Children.Add(label);
                grid.Children.Add(text);
            }
        }

        /// <summary>Background and rule behind one table row.</summary>
        private static void AddBand(Grid grid, int row, Brush background, Brush rule, Thickness ruleThickness, int columns)
        {
            var band = new Border { Background = background, BorderBrush = rule, BorderThickness = ruleThickness };
            Grid.SetRow(band, row);
            Grid.SetColumnSpan(band, columns);
            grid.Children.Add(band);
        }

        /// <summary>One table row; the last cell is the status and takes the colour of <paramref name="status"/>.</summary>
        private static void AddRow(Grid grid, int row, string[] cells, QaStatus? status, Brush foreground,
            FontWeight weight, bool isMetric)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int column = 0; column < cells.Length; column++)
            {
                bool isStatus = cells.Length > 1 && column == cells.Length - 1;
                var cell = new TextBlock
                {
                    Text = cells[column],
                    Foreground = isStatus && status.HasValue ? StatusBrush(status.Value) : foreground,
                    FontWeight = isStatus && status.HasValue ? FontWeights.Bold : weight,
                    Margin = new Thickness(8, 3, 8, 3),
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = isMetric && column > 0 && column < cells.Length - 1
                        ? TextAlignment.Right
                        : TextAlignment.Left
                };
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                if (cells.Length == 1)
                    Grid.SetColumnSpan(cell, grid.ColumnDefinitions.Count);
                grid.Children.Add(cell);
            }
        }

        private static Brush StatusBrush(QaStatus status)
        {
            switch (status)
            {
                case QaStatus.Acceptable:
                    return OkBrush;
                case QaStatus.Warning:
                    return WarningBrush;
                default:
                    return ErrorBrush;
            }
        }

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
