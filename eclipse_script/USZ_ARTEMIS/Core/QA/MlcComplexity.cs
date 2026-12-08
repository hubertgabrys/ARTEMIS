using System;
using System.Collections.Generic;

namespace USZ_ARTEMIS.Core.QA
{
    public enum MlcComplexityStatus
    {
        InvalidLeafPositions,
        InvalidMetersetWeights,
        InvalidMonitorUnits,
        NoControlPoints,
        NoMlc,
        NoOpenAperture,
        UnsupportedMlc,
        Available
    }

    public readonly struct MlcComplexityResult
    {
        internal MlcComplexityResult(
            MlcComplexityStatus status,
            double? edgePenaltyPerMm = null,
            double? oneMinusModulationComplexityScore = null,
            double? penumbraRatioPercent = null)
        {
            Status = status;
            EdgePenaltyPerMm = edgePenaltyPerMm;
            OneMinusModulationComplexityScore = oneMinusModulationComplexityScore;
            PenumbraRatioPercent = penumbraRatioPercent;
        }

        /// <summary>Result for an MLC whose geometry is not modelled.</summary>
        public static MlcComplexityResult UnsupportedMlc => new MlcComplexityResult(MlcComplexityStatus.UnsupportedMlc);

        public MlcComplexityStatus Status { get; }

        /// <summary>Edge Penalty (1/mm): exposed MLC leaf-side length over aperture area.</summary>
        public double? EdgePenaltyPerMm { get; }

        /// <summary>One minus the Modulation Complexity Score.</summary>
        public double? OneMinusModulationComplexityScore { get; }

        /// <summary>Penumbra Ratio (%): share of the aperture area within the penumbra distances.</summary>
        public double? PenumbraRatioPercent { get; }
    }

    /// <summary>
    /// Edge Penalty, 1-MCS and Penumbra Ratio as reported by Eclipse NEO, evaluated on the strips of a
    /// stacked MLC geometry. Strips at or below the closed leaf gap are closed. Each control point i
    /// is weighted by w(i) = 0.5 (CMW(i) - CMW(i-1)) + 0.5 (CMW(i+1) - CMW(i)), normalized over the
    /// control points that have an open aperture (Eclipse Neo Algorithms Reference Guide, Penumbra Ratio).
    /// <list type="bullet">
    /// <item>Edge Penalty (Younge et al. 2012, C1 = 0, C2 = 1): at each control point, the sum over the
    /// separate apertures of exposed leaf-side length divided by aperture area. Adjacent open strips
    /// whose openings overlap belong to the same aperture.</item>
    /// <item>MCS (McNiven et al. 2010): LSV of each bank over adjacent open strip pairs, multiplied
    /// together and by AAV, the open gap sum relative to the field's maximum aperture.</item>
    /// <item>Penumbra Ratio: aperture area within <see cref="PenumbraTipDistanceMm"/> of a leaf tip or
    /// <see cref="PenumbraSideDistanceMm"/> of an exposed leaf side, over the aperture area.</item>
    /// </list>
    /// Fields combine into a plan value as the MU-weighted mean.
    /// </summary>
    public static class MlcComplexity
    {
        public const double PenumbraTipDistanceMm = 2.8;
        public const double PenumbraSideDistanceMm = 2.3;

        public static MlcComplexityResult CalculateField(
            IReadOnlyList<float[,]> controlPointLeafPositions,
            IReadOnlyList<double> cumulativeMetersetWeights,
            StackedMlcGeometry geometry)
        {
            if (controlPointLeafPositions == null)
                throw new ArgumentNullException(nameof(controlPointLeafPositions));
            if (cumulativeMetersetWeights == null)
                throw new ArgumentNullException(nameof(cumulativeMetersetWeights));
            if (geometry == null)
                throw new ArgumentNullException(nameof(geometry));

            int count = controlPointLeafPositions.Count;
            if (count == 0)
                return new MlcComplexityResult(MlcComplexityStatus.NoControlPoints);
            if (cumulativeMetersetWeights.Count != count || !AreCumulative(cumulativeMetersetWeights))
                return new MlcComplexityResult(MlcComplexityStatus.InvalidMetersetWeights);

            int strips = geometry.StripCount;
            var left = new double[count][];
            var right = new double[count][];
            var open = new bool[count][];
            int controlPointsWithoutMlc = 0;
            for (int i = 0; i < count; i++)
            {
                float[,] positions = controlPointLeafPositions[i];
                if (positions == null)
                    return new MlcComplexityResult(MlcComplexityStatus.InvalidLeafPositions);
                if (positions.GetLength(0) == 0 && positions.GetLength(1) == 0)
                {
                    controlPointsWithoutMlc++;
                    continue;
                }

                left[i] = new double[strips];
                right[i] = new double[strips];
                if (!geometry.TryGetStripApertures(positions, left[i], right[i]))
                    return new MlcComplexityResult(MlcComplexityStatus.InvalidLeafPositions);

                open[i] = new bool[strips];
                for (int strip = 0; strip < strips; strip++)
                    open[i][strip] = geometry.IsOpen(right[i][strip] - left[i][strip]);
            }

            if (controlPointsWithoutMlc == count)
                return new MlcComplexityResult(MlcComplexityStatus.NoMlc);
            if (controlPointsWithoutMlc > 0)
                return new MlcComplexityResult(MlcComplexityStatus.InvalidLeafPositions);

            double maximumApertureSum = MaximumApertureSum(left, right, open, strips);
            if (maximumApertureSum <= 0)
                return new MlcComplexityResult(MlcComplexityStatus.NoOpenAperture);

            double weightSum = 0;
            double edgePenalty = 0;
            double modulationComplexity = 0;
            double penumbraRatio = 0;
            for (int i = 0; i < count; i++)
            {
                if (Array.IndexOf(open[i], true) < 0)
                    continue;

                double weight = ControlPointWeight(cumulativeMetersetWeights, i);
                weightSum += weight;
                edgePenalty += weight * EdgePenalty(left[i], right[i], open[i], geometry);
                modulationComplexity += weight *
                    ApertureAreaVariability(left[i], right[i], open[i], maximumApertureSum) *
                    LeafSequenceVariability(left[i], open[i]) *
                    LeafSequenceVariability(right[i], open[i]);
                penumbraRatio += weight * PenumbraRatio(left[i], right[i], open[i], geometry);
            }

            if (!(weightSum > 0))
                return new MlcComplexityResult(MlcComplexityStatus.InvalidMetersetWeights);

            return new MlcComplexityResult(
                MlcComplexityStatus.Available,
                edgePenalty / weightSum,
                1.0 - modulationComplexity / weightSum,
                100.0 * penumbraRatio / weightSum);
        }

        /// <summary>
        /// Plan value: the MU-weighted mean of the field values. Any field that cannot be scored makes the
        /// plan unavailable with that field's status.
        /// </summary>
        public static MlcComplexityResult CombineFields(
            IReadOnlyList<MlcComplexityResult> fields, IReadOnlyList<double> monitorUnits)
        {
            if (fields == null)
                throw new ArgumentNullException(nameof(fields));
            if (monitorUnits == null)
                throw new ArgumentNullException(nameof(monitorUnits));
            if (fields.Count != monitorUnits.Count)
                throw new ArgumentException("Each field needs its monitor units.", nameof(monitorUnits));
            if (fields.Count == 0)
                return new MlcComplexityResult(MlcComplexityStatus.NoControlPoints);

            double muSum = 0;
            double edgePenalty = 0;
            double oneMinusMcs = 0;
            double penumbraRatio = 0;
            for (int i = 0; i < fields.Count; i++)
            {
                MlcComplexityResult field = fields[i];
                if (field.Status != MlcComplexityStatus.Available)
                    return new MlcComplexityResult(field.Status);

                double mu = monitorUnits[i];
                if (double.IsNaN(mu) || double.IsInfinity(mu) || mu <= 0)
                    return new MlcComplexityResult(MlcComplexityStatus.InvalidMonitorUnits);

                muSum += mu;
                edgePenalty += mu * field.EdgePenaltyPerMm.Value;
                oneMinusMcs += mu * field.OneMinusModulationComplexityScore.Value;
                penumbraRatio += mu * field.PenumbraRatioPercent.Value;
            }

            return new MlcComplexityResult(
                MlcComplexityStatus.Available, edgePenalty / muSum, oneMinusMcs / muSum, penumbraRatio / muSum);
        }

        private static bool AreCumulative(IReadOnlyList<double> weights)
        {
            for (int i = 0; i < weights.Count; i++)
            {
                double weight = weights[i];
                if (double.IsNaN(weight) || double.IsInfinity(weight))
                    return false;
                if (i > 0 && weight < weights[i - 1])
                    return false;
            }

            return true;
        }

        private static double ControlPointWeight(IReadOnlyList<double> cumulative, int i)
        {
            double weight = 0;
            if (i > 0)
                weight += 0.5 * (cumulative[i] - cumulative[i - 1]);
            if (i < cumulative.Count - 1)
                weight += 0.5 * (cumulative[i + 1] - cumulative[i]);
            return weight;
        }

        private static double MaximumApertureSum(double[][] left, double[][] right, bool[][] open, int strips)
        {
            double sum = 0;
            for (int strip = 0; strip < strips; strip++)
            {
                double minLeft = double.PositiveInfinity;
                double maxRight = double.NegativeInfinity;
                for (int i = 0; i < open.Length; i++)
                {
                    if (!open[i][strip])
                        continue;
                    minLeft = Math.Min(minLeft, left[i][strip]);
                    maxRight = Math.Max(maxRight, right[i][strip]);
                }

                if (maxRight > minLeft)
                    sum += maxRight - minLeft;
            }

            return sum;
        }

        private static double EdgePenalty(double[] left, double[] right, bool[] open, StackedMlcGeometry geometry)
        {
            double sum = 0;
            double sideLength = 0;
            double area = 0;
            double lastGap = 0;
            bool inAperture = false;
            for (int strip = 0; strip < open.Length; strip++)
            {
                if (!open[strip])
                {
                    if (inAperture)
                        sum += (sideLength + lastGap) / area;
                    inAperture = false;
                    continue;
                }

                double gap = right[strip] - left[strip];
                double overlap = inAperture
                    ? Overlap(left[strip - 1], right[strip - 1], left[strip], right[strip])
                    : 0;
                if (overlap > 0)
                {
                    sideLength += lastGap + gap - 2 * overlap;
                    area += gap * geometry.GetStripWidth(strip);
                }
                else
                {
                    if (inAperture)
                        sum += (sideLength + lastGap) / area;
                    sideLength = gap;
                    area = gap * geometry.GetStripWidth(strip);
                    inAperture = true;
                }

                lastGap = gap;
            }

            if (inAperture)
                sum += (sideLength + lastGap) / area;
            return sum;
        }

        private static double ApertureAreaVariability(
            double[] left, double[] right, bool[] open, double maximumApertureSum)
        {
            double sum = 0;
            for (int strip = 0; strip < open.Length; strip++)
            {
                if (open[strip])
                    sum += right[strip] - left[strip];
            }

            return sum / maximumApertureSum;
        }

        private static double LeafSequenceVariability(double[] positions, bool[] open)
        {
            double min = double.PositiveInfinity;
            double max = double.NegativeInfinity;
            for (int strip = 0; strip < open.Length; strip++)
            {
                if (!open[strip])
                    continue;
                min = Math.Min(min, positions[strip]);
                max = Math.Max(max, positions[strip]);
            }

            double range = max - min;
            int pairs = 0;
            double sum = 0;
            for (int strip = 1; strip < open.Length; strip++)
            {
                if (!open[strip] || !open[strip - 1])
                    continue;
                pairs++;
                sum += range - Math.Abs(positions[strip] - positions[strip - 1]);
            }

            return pairs == 0 || !(range > 0) ? 1.0 : sum / (pairs * range);
        }

        private static double PenumbraRatio(double[] left, double[] right, bool[] open, StackedMlcGeometry geometry)
        {
            double penumbraArea = 0;
            double apertureArea = 0;
            for (int strip = 0; strip < open.Length; strip++)
            {
                if (!open[strip])
                    continue;

                double gap = right[strip] - left[strip];
                double width = geometry.GetStripWidth(strip);
                apertureArea += gap * width;

                // Leaf-tip bands cover the full strip width; side bands cover the rest of the gap
                // wherever the neighbouring strip does not continue the opening.
                double innerLeft = left[strip] + PenumbraTipDistanceMm;
                double innerRight = right[strip] - PenumbraTipDistanceMm;
                double inner = Math.Max(0, innerRight - innerLeft);
                double coveredBelow = Covered(innerLeft, innerRight, left, right, open, strip - 1);
                double coveredAbove = Covered(innerLeft, innerRight, left, right, open, strip + 1);
                double band = Math.Min(PenumbraSideDistanceMm, width);
                double area = width * Math.Min(gap, 2 * PenumbraTipDistanceMm) +
                              band * (inner - coveredBelow) + band * (inner - coveredAbove);

                double bandOverlap = 2 * band - width;
                if (bandOverlap > 0 && inner > 0)
                {
                    double coveredBoth = 0;
                    if (IsOpenNeighbour(open, strip - 1) && IsOpenNeighbour(open, strip + 1))
                    {
                        coveredBoth = Math.Max(0,
                            Math.Min(innerRight, Math.Min(right[strip - 1], right[strip + 1])) -
                            Math.Max(innerLeft, Math.Max(left[strip - 1], left[strip + 1])));
                    }

                    area -= bandOverlap * (inner - coveredBelow - coveredAbove + coveredBoth);
                }

                penumbraArea += area;
            }

            return penumbraArea / apertureArea;
        }

        private static double Covered(
            double innerLeft, double innerRight, double[] left, double[] right, bool[] open, int neighbour)
        {
            if (!IsOpenNeighbour(open, neighbour) || innerRight <= innerLeft)
                return 0;
            return Overlap(innerLeft, innerRight, left[neighbour], right[neighbour]);
        }

        private static bool IsOpenNeighbour(bool[] open, int strip) => strip >= 0 && strip < open.Length && open[strip];

        private static double Overlap(double left1, double right1, double left2, double right2)
        {
            return Math.Max(0, Math.Min(right1, right2) - Math.Max(left1, left2));
        }
    }
}
