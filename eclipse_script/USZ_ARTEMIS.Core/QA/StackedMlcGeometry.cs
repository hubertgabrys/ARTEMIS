using System;
using System.Collections.Generic;
using System.Linq;

namespace USZ_ARTEMIS.Core.QA
{
    /// <summary>
    /// Leaf-pair boundaries of an MLC with several stacked layers whose leaf pairs ESAPI reports
    /// side by side in one <c>ControlPoint.LeafPositions</c> array. Layers are listed in column order.
    /// The beam aperture is the intersection of the layers, evaluated on strips bounded by the
    /// union of all leaf-pair boundaries.
    /// </summary>
    public sealed class StackedMlcGeometry
    {
        /// <summary>
        /// Accela dual-layer MLC, boundaries in mm at the isocenter plane, taken from the
        /// Eclipse NEO RT Plan export (Enhanced RT Beam Limiting Device module):
        /// MLCX1 (distal, 46 pairs) followed by MLCX2 (proximal, 47 pairs). Closed leaf pairs
        /// sit at a 0.5 mm gap. The 93 ESAPI 19.0 columns are assumed to hold the two layers as
        /// consecutive blocks in DICOM device index order. Because the layers are staggered, the
        /// strips form one alternating chain of leaf pairs, so swapping the block order changes
        /// only the outermost strips. Verify the layout on the Eclipse 19.0 workstation.
        /// </summary>
        public static StackedMlcGeometry Accela { get; } = new StackedMlcGeometry(
            new[]
            {
                new[]
                {
                    -200.0, -190.0, -180.0, -170.0, -160.0, -150.0, -140.0, -130.0, -120.0, -110.0,
                    -100.0, -90.0, -82.5, -75.0, -67.5, -60.0, -52.5, -45.0, -37.5, -30.0,
                    -22.5, -15.0, -7.5, 0.0, 7.5, 15.0, 22.5, 30.0, 37.5, 45.0,
                    52.5, 60.0, 67.5, 75.0, 82.5, 90.0, 100.0, 110.0, 120.0, 130.0,
                    140.0, 150.0, 160.0, 170.0, 180.0, 190.0, 200.0
                },
                new[]
                {
                    -205.0, -195.0, -185.0, -175.0, -165.0, -155.0, -145.0, -135.0, -125.0, -115.0,
                    -105.0, -95.0, -86.25, -78.75, -71.25, -63.75, -56.25, -48.75, -41.25, -33.75,
                    -26.25, -18.75, -11.25, -3.75, 3.75, 11.25, 18.75, 26.25, 33.75, 41.25,
                    48.75, 56.25, 63.75, 71.25, 78.75, 86.25, 95.0, 105.0, 115.0, 125.0,
                    135.0, 145.0, 155.0, 165.0, 175.0, 185.0, 195.0, 205.0
                }
            },
            closedLeafGapMm: 0.5);

        // Leaf positions are single precision; a parked pair can read slightly above its nominal gap.
        internal const double ClosedGapToleranceMm = 1e-3;

        private readonly int[][] stripColumns;
        private readonly double[] stripWidths;

        public StackedMlcGeometry(IEnumerable<IEnumerable<double>> layerLeafBoundaries, double closedLeafGapMm)
        {
            if (layerLeafBoundaries == null)
                throw new ArgumentNullException(nameof(layerLeafBoundaries));
            if (double.IsNaN(closedLeafGapMm) || double.IsInfinity(closedLeafGapMm) || closedLeafGapMm < 0)
                throw new ArgumentOutOfRangeException(nameof(closedLeafGapMm), "The closed leaf gap must be finite and non-negative.");

            double[][] layers = layerLeafBoundaries
                .Select(boundaries => (boundaries ?? throw new ArgumentException("A layer has no leaf boundaries.", nameof(layerLeafBoundaries))).ToArray())
                .ToArray();
            if (layers.Length == 0)
                throw new ArgumentException("At least one MLC layer is required.", nameof(layerLeafBoundaries));

            foreach (double[] boundaries in layers)
            {
                if (boundaries.Length < 2)
                    throw new ArgumentException("Each MLC layer needs at least one leaf pair.", nameof(layerLeafBoundaries));
                for (int i = 0; i < boundaries.Length; i++)
                {
                    if (double.IsNaN(boundaries[i]) || double.IsInfinity(boundaries[i]))
                        throw new ArgumentException("Leaf boundaries must be finite.", nameof(layerLeafBoundaries));
                    if (i > 0 && boundaries[i] <= boundaries[i - 1])
                        throw new ArgumentException("Leaf boundaries must be strictly increasing.", nameof(layerLeafBoundaries));
                }
            }

            double[] edges = layers.SelectMany(boundaries => boundaries).Distinct().OrderBy(edge => edge).ToArray();
            var strips = new List<int[]>();
            for (int i = 0; i < edges.Length - 1; i++)
            {
                double middle = (edges[i] + edges[i + 1]) / 2;
                var columns = new List<int>();
                int firstColumn = 0;
                foreach (double[] boundaries in layers)
                {
                    int leaf = FindLeaf(boundaries, middle);
                    if (leaf >= 0)
                        columns.Add(firstColumn + leaf);
                    firstColumn += boundaries.Length - 1;
                }

                if (columns.Count == 0)
                    throw new ArgumentException("The MLC layers leave an uncovered gap between their leaf boundaries.", nameof(layerLeafBoundaries));
                strips.Add(columns.ToArray());
            }

            stripColumns = strips.ToArray();
            stripWidths = edges.Skip(1).Zip(edges, (upper, lower) => upper - lower).ToArray();
            LeafPairCount = layers.Sum(boundaries => boundaries.Length - 1);
            ClosedLeafGapMm = closedLeafGapMm;
        }

        /// <summary>Total number of leaf pairs over all layers (columns of <c>LeafPositions</c>).</summary>
        public int LeafPairCount { get; }

        /// <summary>Gap (mm) at which the treatment planning system parks closed leaf pairs.</summary>
        public double ClosedLeafGapMm { get; }

        /// <summary>Number of strips bounded by the union of all layers' leaf boundaries.</summary>
        public int StripCount => stripColumns.Length;

        /// <summary>Leaf-pair columns of all layers that cover the given strip.</summary>
        internal int[] GetStripColumns(int strip) => stripColumns[strip];

        /// <summary>Width (mm, across the leaf direction) of the given strip.</summary>
        internal double GetStripWidth(int strip) => stripWidths[strip];

        /// <summary>
        /// Aperture of every strip at one control point: the largest bank-0 and smallest bank-1
        /// position of the layers covering it. Returns false if the array does not match the geometry
        /// or holds a non-finite position.
        /// </summary>
        internal bool TryGetStripApertures(float[,] positions, double[] left, double[] right)
        {
            if (positions.GetLength(0) != 2 || positions.GetLength(1) != LeafPairCount)
                return false;

            for (int leaf = 0; leaf < LeafPairCount; leaf++)
            {
                if (!IsFinite(positions[0, leaf]) || !IsFinite(positions[1, leaf]))
                    return false;
            }

            for (int strip = 0; strip < stripColumns.Length; strip++)
            {
                double l = double.NegativeInfinity;
                double r = double.PositiveInfinity;
                foreach (int column in stripColumns[strip])
                {
                    l = Math.Max(l, positions[0, column]);
                    r = Math.Min(r, positions[1, column]);
                }

                left[strip] = l;
                right[strip] = r;
            }

            return true;
        }

        /// <summary>True if the strip gap exceeds the parking gap of closed leaves.</summary>
        internal bool IsOpen(double gap) => gap > ClosedLeafGapMm + ClosedGapToleranceMm;

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static int FindLeaf(double[] boundaries, double position)
        {
            for (int leaf = 0; leaf < boundaries.Length - 1; leaf++)
            {
                if (position > boundaries[leaf] && position < boundaries[leaf + 1])
                    return leaf;
            }

            return -1;
        }
    }
}
