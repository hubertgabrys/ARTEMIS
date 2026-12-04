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
        UnsupportedMlc,
        Available
    }

    public readonly struct SmallApertureScoreResult
    {
        internal SmallApertureScoreResult(
            SmallApertureScoreStatus status, double? percentage = null, long openCount = 0, long smallCount = 0)
        {
            Status = status;
            Percentage = percentage;
            OpenCount = openCount;
            SmallCount = smallCount;
        }

        /// <summary>Result for a beam whose treatment unit does not report SAS10.</summary>
        public static SmallApertureScoreResult UnsupportedMlc =>
            new SmallApertureScoreResult(SmallApertureScoreStatus.UnsupportedMlc);

        public SmallApertureScoreStatus Status { get; }
        public double? Percentage { get; }

        /// <summary>Open leaf-pair (or strip) observations pooled over all control points.</summary>
        public long OpenCount { get; }

        /// <summary>Open observations with a gap below 10 mm.</summary>
        public long SmallCount { get; }
    }

    public static class SmallApertureScore
    {
        private const double SmallGapMm = 10.0;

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

            return FromCounts(openPairs, smallOpenPairs);
        }

        /// <summary>
        /// Plan SAS10: pools the open observations of all beams, so every open leaf pair or strip
        /// at every control point counts equally. A beam whose score is unavailable for any reason
        /// other than having no open leaf pairs makes the plan score unavailable with that status.
        /// </summary>
        public static SmallApertureScoreResult CombineBeams(IEnumerable<SmallApertureScoreResult> beamScores)
        {
            if (beamScores == null)
                throw new ArgumentNullException(nameof(beamScores));

            bool anyBeam = false;
            long open = 0;
            long small = 0;
            foreach (SmallApertureScoreResult beam in beamScores)
            {
                anyBeam = true;
                if (beam.Status != SmallApertureScoreStatus.Available &&
                    beam.Status != SmallApertureScoreStatus.NoOpenLeafPairs)
                {
                    return new SmallApertureScoreResult(beam.Status);
                }

                open += beam.OpenCount;
                small += beam.SmallCount;
            }

            if (!anyBeam)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoControlPoints);

            return FromCounts(open, small);
        }

        private static SmallApertureScoreResult FromCounts(long open, long small)
        {
            if (open == 0)
                return new SmallApertureScoreResult(SmallApertureScoreStatus.NoOpenLeafPairs);

            return new SmallApertureScoreResult(SmallApertureScoreStatus.Available, 100.0 * small / open, open, small);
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

            var left = new double[geometry.StripCount];
            var right = new double[geometry.StripCount];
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

                if (!geometry.TryGetStripApertures(positions, left, right))
                    return new SmallApertureScoreResult(SmallApertureScoreStatus.InvalidLeafPositions);

                for (int strip = 0; strip < geometry.StripCount; strip++)
                {
                    double gap = right[strip] - left[strip];
                    if (!geometry.IsOpen(gap))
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

            return FromCounts(openStrips, smallOpenStrips);
        }
    }
}
