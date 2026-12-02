using System;
using USZ_ARTEMIS.Core.QA;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.QA;

public sealed class MlcComplexityTests
{
    private const int Precision = 9;

    // Four 5 mm strips; closed pairs park at 0.5 mm.
    private static readonly StackedMlcGeometry FourStrips = new(new[] { new[] { 0.0, 5, 10, 15, 20 } }, 0.5);
    private static readonly StackedMlcGeometry TwoStrips = new(new[] { new[] { 0.0, 5, 10 } }, 0.5);
    private static readonly (float, float) Closed = (0, 0.5f);
    private static readonly double[] TwoEqualWeights = { 0, 1 };

    [Fact]
    public void Scores_a_rectangular_aperture()
    {
        float[,] rectangle = Leaves(Closed, (-10, 10), (-10, 10), Closed);

        MlcComplexityResult result = Field(FourStrips, TwoEqualWeights, rectangle, rectangle);

        // Sides 2 x 20 mm over 200 mm2. Each strip: tip bands 5 x 5.6 plus the outer side band 2.3 x 14.4.
        Assert.Equal(MlcComplexityStatus.Available, result.Status);
        Assert.Equal(0.2, result.EdgePenaltyPerMm!.Value, Precision);
        Assert.Equal(0.0, result.OneMinusModulationComplexityScore!.Value, Precision);
        Assert.Equal(61.12, result.PenumbraRatioPercent!.Value, Precision);
    }

    [Fact]
    public void Sums_edge_penalty_over_separate_apertures()
    {
        float[,] touching = Leaves(Closed, (0, 10), (10, 20), Closed);
        float[,] overlapping = Leaves(Closed, (0, 10), (9, 19), Closed);

        // Strips that only touch form two apertures (2 x 20 / 50); an overlap joins them (38 / 100).
        Assert.Equal(0.8, Field(FourStrips, TwoEqualWeights, touching, touching).EdgePenaltyPerMm!.Value, Precision);
        Assert.Equal(0.38, Field(FourStrips, TwoEqualWeights, overlapping, overlapping).EdgePenaltyPerMm!.Value, Precision);
    }

    [Fact]
    public void Uses_the_layer_intersection_of_a_stacked_mlc()
    {
        var staggered = new StackedMlcGeometry(new[] { new[] { 0.0, 10, 20 }, new[] { 5.0, 15, 25 } }, 0.5);
        float[,] positions = Leaves((-10, 10), (-10, 10), (-10, 10), (-10, 0));

        MlcComplexityResult result = Field(staggered, TwoEqualWeights, positions, positions);

        // Strip gaps 20, 20, 20, 10, 10 mm: sides 20 + 10 + 10 = 40 mm over 400 mm2.
        Assert.Equal(0.1, result.EdgePenaltyPerMm!.Value, Precision);
    }

    [Fact]
    public void Computes_leaf_sequence_variability_over_adjacent_open_strips()
    {
        float[,] stepped = Leaves((-10, 10), (-10, 10), (-11, 10), (-11, 10));
        float[,] split = Leaves((-10, 10), Closed, (-15, 10), Closed);

        // Bank 0 range 1 mm, steps 0, 1, 0: LSV = 2 / 3; bank 1 is flat. AAV is 1.
        Assert.Equal(1.0 / 3, Field(FourStrips, TwoEqualWeights, stepped, stepped).OneMinusModulationComplexityScore!.Value, Precision);
        // Open strips separated by a closed strip have no adjacent pair, so LSV is 1.
        Assert.Equal(0.0, Field(FourStrips, TwoEqualWeights, split, split).OneMinusModulationComplexityScore!.Value, Precision);
    }

    [Fact]
    public void Weights_control_points_by_half_of_each_adjacent_meterset_segment()
    {
        float[,] wide = Leaves((-10, 10), (-10, 10));
        float[,] narrow = Leaves((-10, 0), (-10, 0));

        MlcComplexityResult result = Field(TwoStrips, new[] { 0, 0.2, 1 }, wide, narrow, narrow);

        // Weights 0.1, 0.5, 0.4. AAV 1, 0.5, 0.5 against a 40 mm maximum aperture.
        Assert.Equal(0.2, result.EdgePenaltyPerMm!.Value, Precision);
        Assert.Equal(0.45, result.OneMinusModulationComplexityScore!.Value, Precision);
        Assert.Equal(0.1 * 61.12 + 0.9 * 76.24, result.PenumbraRatioPercent!.Value, Precision);
    }

    [Fact]
    public void Counts_overlapping_side_bands_and_short_gaps_once()
    {
        var narrowStrip = new StackedMlcGeometry(new[] { new[] { 0.0, 4 } }, 0.5);
        float[,] longGap = Leaves((0, 20));
        float[,] shortGap = Leaves(Closed, (0, 4), Closed, Closed);

        Assert.Equal(100.0, Field(narrowStrip, TwoEqualWeights, longGap, longGap).PenumbraRatioPercent!.Value, Precision);
        Assert.Equal(100.0, Field(FourStrips, TwoEqualWeights, shortGap, shortGap).PenumbraRatioPercent!.Value, Precision);
    }

    [Fact]
    public void Reports_why_a_field_cannot_be_scored()
    {
        float[,] open = Leaves((-10, 10), (-10, 10));
        float[,] closed = Leaves(Closed, Closed);
        float[,] nonFinite = Leaves((-10, 10), (-10, float.NaN));

        AssertStatus(MlcComplexityStatus.NoControlPoints, Array.Empty<float[,]>(), Array.Empty<double>());
        AssertStatus(MlcComplexityStatus.InvalidMetersetWeights, new[] { open, open }, new[] { 0.0 });
        AssertStatus(MlcComplexityStatus.InvalidMetersetWeights, new[] { open, open }, new[] { 1.0, 0.5 });
        AssertStatus(MlcComplexityStatus.InvalidMetersetWeights, new[] { open, open }, new[] { 0, double.NaN });
        AssertStatus(MlcComplexityStatus.InvalidMetersetWeights, new[] { open, open }, new[] { 0.0, 0.0 });
        AssertStatus(MlcComplexityStatus.NoMlc, new[] { new float[0, 0], new float[0, 0] }, TwoEqualWeights);
        AssertStatus(MlcComplexityStatus.InvalidLeafPositions, new[] { open, new float[0, 0] }, TwoEqualWeights);
        AssertStatus(MlcComplexityStatus.InvalidLeafPositions, new[] { open, new float[2, 3] }, TwoEqualWeights);
        AssertStatus(MlcComplexityStatus.InvalidLeafPositions, new[] { open, null! }, TwoEqualWeights);
        AssertStatus(MlcComplexityStatus.InvalidLeafPositions, new[] { open, nonFinite }, TwoEqualWeights);
        AssertStatus(MlcComplexityStatus.NoOpenAperture, new[] { closed, closed }, TwoEqualWeights);
        Assert.Throws<ArgumentNullException>(() => MlcComplexity.CalculateField(null!, TwoEqualWeights, TwoStrips));
        Assert.Throws<ArgumentNullException>(() => MlcComplexity.CalculateField(new[] { open }, null!, TwoStrips));
        Assert.Throws<ArgumentNullException>(() => MlcComplexity.CalculateField(new[] { open }, new[] { 0.0 }, null!));
    }

    [Fact]
    public void Combines_fields_as_the_mu_weighted_mean()
    {
        float[,] rectangle = Leaves(Closed, (-10, 10), (-10, 10), Closed);
        float[,] wide = Leaves((-10, 10), (-10, 10));
        float[,] narrow = Leaves((-10, 0), (-10, 0));
        MlcComplexityResult first = Field(FourStrips, TwoEqualWeights, rectangle, rectangle);
        MlcComplexityResult second = Field(TwoStrips, new[] { 0, 0.2, 1 }, wide, narrow, narrow);

        MlcComplexityResult plan = MlcComplexity.CombineFields(new[] { first, second }, new[] { 100.0, 300.0 });

        Assert.Equal(MlcComplexityStatus.Available, plan.Status);
        Assert.Equal(0.2, plan.EdgePenaltyPerMm!.Value, Precision);
        Assert.Equal(0.3375, plan.OneMinusModulationComplexityScore!.Value, Precision);
        Assert.Equal((61.12 * 100 + second.PenumbraRatioPercent!.Value * 300) / 400, plan.PenumbraRatioPercent!.Value, Precision);
    }

    [Fact]
    public void Reports_the_plan_unavailable_when_a_field_or_its_monitor_units_are_invalid()
    {
        float[,] rectangle = Leaves(Closed, (-10, 10), (-10, 10), Closed);
        MlcComplexityResult field = Field(FourStrips, TwoEqualWeights, rectangle, rectangle);

        AssertPlan(MlcComplexityStatus.UnsupportedMlc, new[] { field, MlcComplexityResult.UnsupportedMlc }, new[] { 100.0, 100.0 });
        AssertPlan(MlcComplexityStatus.InvalidMonitorUnits, new[] { field }, new[] { 0.0 });
        AssertPlan(MlcComplexityStatus.InvalidMonitorUnits, new[] { field }, new[] { double.NaN });
        AssertPlan(MlcComplexityStatus.NoControlPoints, Array.Empty<MlcComplexityResult>(), Array.Empty<double>());
        Assert.Throws<ArgumentException>(() => MlcComplexity.CombineFields(new[] { field }, Array.Empty<double>()));
        Assert.Throws<ArgumentNullException>(() => MlcComplexity.CombineFields(null!, Array.Empty<double>()));
    }

    private static MlcComplexityResult Field(StackedMlcGeometry geometry, double[] cumulativeWeights, params float[][,] controlPoints)
    {
        return MlcComplexity.CalculateField(controlPoints, cumulativeWeights, geometry);
    }

    private static float[,] Leaves(params (float Bank0, float Bank1)[] pairs)
    {
        var positions = new float[2, pairs.Length];
        for (int leaf = 0; leaf < pairs.Length; leaf++)
        {
            positions[0, leaf] = pairs[leaf].Bank0;
            positions[1, leaf] = pairs[leaf].Bank1;
        }

        return positions;
    }

    private static void AssertStatus(MlcComplexityStatus expected, float[][,] controlPoints, double[] weights)
    {
        MlcComplexityResult result = MlcComplexity.CalculateField(controlPoints, weights, TwoStrips);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.EdgePenaltyPerMm);
        Assert.Null(result.OneMinusModulationComplexityScore);
        Assert.Null(result.PenumbraRatioPercent);
    }

    private static void AssertPlan(MlcComplexityStatus expected, MlcComplexityResult[] fields, double[] monitorUnits)
    {
        MlcComplexityResult plan = MlcComplexity.CombineFields(fields, monitorUnits);

        Assert.Equal(expected, plan.Status);
        Assert.Null(plan.EdgePenaltyPerMm);
    }
}
