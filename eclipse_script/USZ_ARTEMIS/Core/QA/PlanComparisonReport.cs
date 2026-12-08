using System;
using System.Collections.Generic;
using System.Linq;

namespace USZ_ARTEMIS.Core.QA
{
    /// <summary>
    /// One result of "Compare to original plan": a check with its status, or one metric of one field
    /// or of the whole plan. <see cref="Text"/> is the line shown in the QA text box.
    /// </summary>
    public sealed class PlanComparisonLine
    {
        private PlanComparisonLine(
            string text, QaStatus? status, string field, string selected, string reference, string change, bool isPlan)
        {
            Text = text;
            Status = status;
            Field = field;
            Selected = selected;
            Reference = reference;
            Change = change;
            IsPlan = isPlan;
        }

        /// <summary>The line in the QA text box, without the status symbol.</summary>
        public string Text { get; }

        /// <summary>The status of the line; null for a value that is shown without a judgement.</summary>
        public QaStatus? Status { get; }

        /// <summary>True for a metric line; false for a check.</summary>
        public bool IsMetric => Field != null;

        /// <summary>Beam ID, or "plan" for the plan value. Null for a check.</summary>
        public string Field { get; }

        /// <summary>Value of the selected plan, or why it is unavailable. Null for a check.</summary>
        public string Selected { get; }

        /// <summary>Value of the base plan, or why it is unavailable. Null for a check.</summary>
        public string Reference { get; }

        /// <summary>Selected minus base value, or "n/a"; null when it is not shown.</summary>
        public string Change { get; }

        /// <summary>True for the plan value of a metric.</summary>
        public bool IsPlan { get; }

        public static PlanComparisonLine Check(string text, QaStatus status)
        {
            if (text == null)
                throw new ArgumentNullException(nameof(text));
            return new PlanComparisonLine(text, status, null, null, null, null, false);
        }

        /// <summary>A metric line, shown as "metric field = selected (ref. reference; change)".</summary>
        public static PlanComparisonLine Metric(
            string metric, string field, string selected, string reference, string change, QaStatus? status,
            bool isPlan = false)
        {
            if (metric == null)
                throw new ArgumentNullException(nameof(metric));
            if (field == null)
                throw new ArgumentNullException(nameof(field));

            string text = $"{metric} {field} = {selected} (ref. {reference}" +
                (change == null ? ")" : $"; {change})");
            return new PlanComparisonLine(text, status, field, selected, reference, change, isPlan);
        }
    }

    /// <summary>
    /// A group of lines that the QA text box closes with a separator. Groups with the same
    /// <see cref="Title"/> that follow each other form one section of the report.
    /// </summary>
    public sealed class PlanComparisonGroup
    {
        public PlanComparisonGroup(string title, IEnumerable<PlanComparisonLine> lines)
        {
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Lines = (lines ?? throw new ArgumentNullException(nameof(lines))).ToList();
        }

        public string Title { get; }

        public IReadOnlyList<PlanComparisonLine> Lines { get; }
    }

    /// <summary>The comparison of a plan with its base plan, as shown in the QA text box and in the report.</summary>
    public sealed class PlanComparisonReport
    {
        public const string ChecksTitle = "Plan checks";
        public const string TargetVolumesTitle = "Target volumes";
        public const string MonitorUnitsTitle = "Monitor units";

        public PlanComparisonReport(string selectedPlanId, string referencePlanId, IEnumerable<PlanComparisonGroup> groups)
        {
            SelectedPlanId = selectedPlanId ?? throw new ArgumentNullException(nameof(selectedPlanId));
            ReferencePlanId = referencePlanId ?? throw new ArgumentNullException(nameof(referencePlanId));
            Groups = (groups ?? throw new ArgumentNullException(nameof(groups))).ToList();
        }

        public string SelectedPlanId { get; }

        public string ReferencePlanId { get; }

        public IReadOnlyList<PlanComparisonGroup> Groups { get; }

        /// <summary>The first line of the QA text box.</summary>
        public string Heading => $"Plan {SelectedPlanId} compared with base plan {ReferencePlanId}";

        public IEnumerable<PlanComparisonLine> Lines => Groups.SelectMany(group => group.Lines);

        public int Count(QaStatus status) => Lines.Count(line => line.Status == status);

        /// <summary>The checks the comparison always reports: dose per fraction and reference point.</summary>
        public static IEnumerable<PlanComparisonGroup> PrescriptionChecks(
            bool isDosePerFractionIdentical, bool isReferencePointIdentical)
        {
            yield return new PlanComparisonGroup(ChecksTitle, new[]
            {
                PlanComparisonLine.Check(
                    isDosePerFractionIdentical ? "Dose/fx is identical" : "Dose/fx is different!",
                    QaStatusClassifier.ForMatch(isDosePerFractionIdentical))
            });
            yield return new PlanComparisonGroup(ChecksTitle, new[]
            {
                PlanComparisonLine.Check(
                    isReferencePointIdentical ? "Ref. point is identical" : "Ref. point is different!",
                    QaStatusClassifier.ForMatch(isReferencePointIdentical))
            });
        }

        /// <summary>The change of the total MU of the treatment beams, relative to the base plan.</summary>
        public static PlanComparisonGroup MonitorUnitChange(double selectedTotal, double referenceTotal)
        {
            double change = 100 * (selectedTotal - referenceTotal) / referenceTotal;
            double displayed = QaStatusClassifier.RoundPercentageForDisplay(change, 1);
            return new PlanComparisonGroup(MonitorUnitsTitle, new[]
            {
                PlanComparisonLine.Check(
                    "MUs Change = " + displayed.ToString("F1") + " %",
                    QaStatusClassifier.ForSymmetricChange(displayed))
            });
        }
    }
}
