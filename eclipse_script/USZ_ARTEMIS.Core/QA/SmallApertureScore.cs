using System;
using System.Collections.Generic;

namespace USZ_ARTEMIS.Core.QA
{
    public enum SmallApertureScoreStatus
    {
        InvalidLeafPositions,
        NoControlPoints,
        NoMlc,
        NoOpenLeafPairs,
        Available
    }

    public readonly struct SmallApertureScoreResult
    {
        internal SmallApertureScoreResult(SmallApertureScoreStatus status, double? percentage = null)
        {
            Status = status;
            Percentage = percentage;
        }

        public SmallApertureScoreStatus Status { get; }
        public double? Percentage { get; }
    }

    public static class SmallApertureScore
    {
        private const double SmallGapMm = 10.0;

        // Leaf positions are single precision; a parked pair can read slightly above its nominal gap.
        private const double ClosedGapToleranceMm = 1e-3;

        public static SmallApertureScoreResult Calculate(IEnumerable<float[,]> controlPointLeafPositions)
        {
            int? leafPairCount = null;
            long openPairs = 0;
            long smallOpenPairs = 0;

            foreach (float[,] positions in controlPointLeafPositions)
            {
                if (positions == null)
                    return new SmallApertureScoreResult(SmallApertureScoreStatus.InvalidLeafPositions);

                int banks = positions.GetLength(0);
                int pairs = positions.GetLength(1);
                // ESAPI reports a [0, 0] array at each control point for beams without an MLC.
                bool noMlc = banks == 0 && pairs == 0;
                if ((!noMlc && (banks != 2 || pairs == 0)) ||
                    (leafPairCount.HasValue && leafPairCount.Value != pairs))
                {
                    return new SmallApertureScoreResult(SmallApertureScoreStatus.InvalidLeafPositions);
                }

                leafPairCount = pairs;
                for (int leaf = 0; leaf < pairs; leaf++)
                {
                    double gap = (double)positions[1, leaf] - positions[0, leaf];
                    if (double.IsNaN(gap) || double.IsInfinity(gap))
                        return new SmallApertureScoreResult(SmallApertureScoreStatus.InvalidLeafPositions);

                    if (gap <= 0)
                        continue;

                    openPairs++;
                    if (gap < SmallGapMm)
                        smallOpenPairs++;
                }
            }

            if (!leafPairCount.HasValue)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoControlPoints);
            if (leafPairCount.Value == 0)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoMlc);
            if (openPairs == 0)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoOpenLeafPairs);

            return new SmallApertureScoreResult(SmallApertureScoreStatus.Available, 100.0 * smallOpenPairs / openPairs);
        }

        /// <summary>
        /// SAS10 for a stacked multi-layer MLC. At each control point the aperture of every strip
        /// is the intersection of the layers covering it (largest bank-0 position to smallest
        /// bank-1 position). A strip is open only if that gap exceeds the geometry's closed leaf gap.
        /// Open strips are pooled over all control points with equal weight.
        /// </summary>
        public static SmallApertureScoreResult Calculate(
            IEnumerable<float[,]> controlPointLeafPositions, StackedMlcGeometry geometry)
        {
            if (geometry == null)
                throw new ArgumentNullException(nameof(geometry));

            double openThreshold = geometry.ClosedLeafGapMm + ClosedGapToleranceMm;
            int? leafPairCount = null;
            long openStrips = 0;
            long smallOpenStrips = 0;

            foreach (float[,] positions in controlPointLeafPositions)
            {
                if (positions == null)
                    return new SmallApertureScoreResult(SmallApertureScoreStatus.InvalidLeafPositions);

                int banks = positions.GetLength(0);
                int pairs = positions.GetLength(1);
                bool noMlc = banks == 0 && pairs == 0;
                if ((!noMlc && (banks != 2 || pairs != geometry.LeafPairCount)) ||
                    (leafPairCount.HasValue && leafPairCount.Value != pairs))
                {
                    return new SmallApertureScoreResult(SmallApertureScoreStatus.InvalidLeafPositions);
                }

                leafPairCount = pairs;
                if (noMlc)
                    continue;

                for (int leaf = 0; leaf < pairs; leaf++)
                {
                    if (!IsFinite(positions[0, leaf]) || !IsFinite(positions[1, leaf]))
                        return new SmallApertureScoreResult(SmallApertureScoreStatus.InvalidLeafPositions);
                }

                for (int strip = 0; strip < geometry.StripCount; strip++)
                {
                    double left = double.NegativeInfinity;
                    double right = double.PositiveInfinity;
                    foreach (int column in geometry.GetStripColumns(strip))
                    {
                        left = Math.Max(left, positions[0, column]);
                        right = Math.Min(right, positions[1, column]);
                    }

                    double gap = right - left;
                    if (gap <= openThreshold)
                        continue;

                    openStrips++;
                    if (gap < SmallGapMm)
                        smallOpenStrips++;
                }
            }

            if (!leafPairCount.HasValue)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoControlPoints);
            if (leafPairCount.Value == 0)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoMlc);
            if (openStrips == 0)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoOpenLeafPairs);

            return new SmallApertureScoreResult(SmallApertureScoreStatus.Available, 100.0 * smallOpenStrips / openStrips);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
