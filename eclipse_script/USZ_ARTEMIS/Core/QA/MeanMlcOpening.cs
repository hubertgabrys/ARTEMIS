using System;
using System.Collections.Generic;

namespace USZ_ARTEMIS.Core.QA
{
    public static class MeanMlcOpening
    {
        private const double ClosedGapToleranceMm = 0.01;

        public static double Calculate(IEnumerable<float[,]> controlPointLeafPositions)
        {
            int? leafPairCount = null;
            long openPairs = 0;
            double totalGap = 0;

            foreach (float[,] positions in controlPointLeafPositions)
            {
                if (positions == null || positions.GetLength(0) != 2)
                    return double.NaN;

                int pairs = positions.GetLength(1);
                if (leafPairCount.HasValue && leafPairCount.Value != pairs)
                    return double.NaN;

                leafPairCount = pairs;
                // Match the historical MMO calculation, which starts at leaf index 1.
                for (int leaf = 1; leaf < pairs; leaf++)
                {
                    float gap = Math.Abs(positions[0, leaf] - positions[1, leaf]);
                    if (float.IsNaN(gap) || float.IsInfinity(gap))
                        return double.NaN;

                    if (gap > ClosedGapToleranceMm)
                    {
                        totalGap += gap;
                        openPairs++;
                    }
                }
            }

            return openPairs == 0 ? double.NaN : totalGap / openPairs;
        }
    }
}
