using System;
using System.Linq;
using USZ_ARTEMIS.Core.QA;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.QA;

public sealed class StackedMlcSmallApertureScoreTests
{
    // Layer A pairs cover [0, 10] and [10, 20]; layer B pairs cover [5, 15] and [15, 25].
    // Columns: A0, A1, B0, B1. Strips: {A0}, {A0, B0}, {A1, B0}, {A1, B1}, {B1}.
    private static readonly StackedMlcGeometry Staggered = new(
        new[] { new[] { 0.0, 10, 20 }, new[] { 5.0, 15, 25 } }, closedLeafGapMm: 0.5);

    private static readonly StackedMlcGeometry SingleLayer = new(
        new[] { new[] { 0.0, 10, 20, 30 } }, closedLeafGapMm: 0.5);

    [Fact]
    public void Uses_the_layer_intersection_of_each_strip()
    {
        float[,] positions = Leaves((-10, 10), (-10, 2), (-5, 15), (0, 30));

        SmallApertureScoreResult stacked = SmallApertureScore.Calculate(new[] { positions }, Staggered);
        SmallApertureScoreResult perPair = SmallApertureScore.Calculate(new[] { positions });

        // Strip gaps: 20, 15, 7, 2, 30 mm. Every individual leaf pair is at least 12 mm wide.
        Assert.Equal(SmallApertureScoreStatus.Available, stacked.Status);
        Assert.Equal(40.0, stacked.Percentage);
        Assert.Equal(0.0, perPair.Percentage);
    }

    [Fact]
    public void Excludes_closed_pairs_at_the_parking_gap_and_overlaps_below_it()
    {
        float[,] singleLayer = Leaves((0, 0.5f), (0, 0.5004f), (0, 0.6f));
        // Two closed pairs offset by 0.3 mm leave a 0.2 mm overlap; the outer strips are 0.5 mm.
        float[,] offsetClosed = Leaves((0, 0.5f), (0, 0.5f), (0.3f, 0.8f), (0.3f, 0.8f));

        SmallApertureScoreResult result = SmallApertureScore.Calculate(new[] { singleLayer }, SingleLayer);

        Assert.Equal(SmallApertureScoreStatus.Available, result.Status);
        Assert.Equal(100.0, result.Percentage);
        AssertUnavailable(new[] { offsetClosed }, Staggered, SmallApertureScoreStatus.NoOpenLeafPairs);
    }

    [Fact]
    public void Uses_a_strict_ten_mm_threshold_on_the_effective_gap()
    {
        float[,] positions = Leaves((-5, 4.99f), (-5, 5), (0, 0.5f));

        SmallApertureScoreResult result = SmallApertureScore.Calculate(new[] { positions }, SingleLayer);

        Assert.Equal(50.0, result.Percentage);
    }

    [Fact]
    public void Pools_strips_across_control_points()
    {
        float[,] first = Leaves((0, 9), (0, 0.5f), (0, 0.5f));
        float[,] second = Leaves((0, 11), (0, 12), (0, 13));

        SmallApertureScoreResult result = SmallApertureScore.Calculate(new[] { first, second }, SingleLayer);

        Assert.Equal(25.0, result.Percentage);
    }

    [Fact]
    public void Distinguishes_no_control_points_and_no_mlc()
    {
        AssertUnavailable(Array.Empty<float[,]>(), Staggered, SmallApertureScoreStatus.NoControlPoints);
        AssertUnavailable(new[] { new float[0, 0], new float[0, 0] }, Staggered, SmallApertureScoreStatus.NoMlc);
    }

    [Fact]
    public void Rejects_missing_mismatched_or_inconsistent_leaf_arrays()
    {
        float[,] valid = Leaves((0, 9), (0, 9), (0, 9), (0, 9));

        AssertUnavailable(new[] { valid, null! }, Staggered, SmallApertureScoreStatus.InvalidLeafPositions);
        AssertUnavailable(new[] { valid, new float[0, 0] }, Staggered, SmallApertureScoreStatus.InvalidLeafPositions);
        AssertUnavailable(new[] { new float[2, 3] }, Staggered, SmallApertureScoreStatus.InvalidLeafPositions);
        AssertUnavailable(new[] { new float[1, 4] }, Staggered, SmallApertureScoreStatus.InvalidLeafPositions);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Rejects_non_finite_positions_even_in_a_covered_strip(float position)
    {
        float[,] positions = Leaves((0, 9), (0, 9), (0, 9), (0, position));

        AssertUnavailable(new[] { positions }, Staggered, SmallApertureScoreStatus.InvalidLeafPositions);
    }

    [Fact]
    public void Rejects_invalid_geometry()
    {
        Assert.Throws<ArgumentNullException>(() => new StackedMlcGeometry(null!, 0.5));
        Assert.Throws<ArgumentException>(() => new StackedMlcGeometry(Array.Empty<double[]>(), 0.5));
        Assert.Throws<ArgumentException>(() => new StackedMlcGeometry(new[] { new[] { 0.0 } }, 0.5));
        Assert.Throws<ArgumentException>(() => new StackedMlcGeometry(new[] { new[] { 0.0, 10, 10 } }, 0.5));
        Assert.Throws<ArgumentException>(() => new StackedMlcGeometry(new[] { new[] { 0.0, double.NaN } }, 0.5));
        Assert.Throws<ArgumentException>(() => new StackedMlcGeometry(new[] { new[] { 0.0, 10 }, new[] { 20.0, 30 } }, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StackedMlcGeometry(new[] { new[] { 0.0, 10 } }, -0.1));
        Assert.Throws<ArgumentNullException>(() => SmallApertureScore.Calculate(Array.Empty<float[,]>(), null!));
    }

    [Fact]
    public void Accela_geometry_has_two_staggered_layers()
    {
        Assert.Equal(93, StackedMlcGeometry.Accela.LeafPairCount);
        Assert.Equal(94, StackedMlcGeometry.Accela.StripCount);
        Assert.Equal(0.5, StackedMlcGeometry.Accela.ClosedLeafGapMm);
    }

    [Fact]
    public void Accela_layer_block_order_only_affects_the_outermost_strips()
    {
        // 46 distal pairs then 47 proximal pairs; the outermost pairs of both layers stay closed.
        var random = new Random(20261202);
        float[,] distalFirst = new float[2, 93];
        for (int column = 0; column < 93; column++)
        {
            bool outermost = column == 0 || column == 45 || column == 46 || column == 92;
            float centre = (float)(random.NextDouble() * 20 - 10);
            float half = outermost ? 0.25f : (float)(random.NextDouble() * 15);
            distalFirst[0, column] = centre - half;
            distalFirst[1, column] = centre + half;
        }

        float[,] proximalFirst = new float[2, 93];
        for (int bank = 0; bank < 2; bank++)
        {
            for (int column = 0; column < 47; column++)
                proximalFirst[bank, column] = distalFirst[bank, 46 + column];
            for (int column = 0; column < 46; column++)
                proximalFirst[bank, 47 + column] = distalFirst[bank, column];
        }

        SmallApertureScoreResult expected = SmallApertureScore.Calculate(new[] { distalFirst }, StackedMlcGeometry.Accela);
        SmallApertureScoreResult swapped = SmallApertureScore.Calculate(new[] { proximalFirst }, StackedMlcGeometry.Accela);

        Assert.Equal(SmallApertureScoreStatus.Available, expected.Status);
        Assert.Equal(expected.Percentage, swapped.Percentage);
    }

    private static float[,] Leaves(params (float Bank0, float Bank1)[] pairs)
    {
        var positions = new float[2, pairs.Length];
        foreach (var (pair, index) in pairs.Select((pair, index) => (pair, index)))
        {
            positions[0, index] = pair.Bank0;
            positions[1, index] = pair.Bank1;
        }

        return positions;
    }

    private static void AssertUnavailable(
        float[][,] positions, StackedMlcGeometry geometry, SmallApertureScoreStatus expectedStatus)
    {
        SmallApertureScoreResult result = SmallApertureScore.Calculate(positions, geometry);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Null(result.Percentage);
    }
}
