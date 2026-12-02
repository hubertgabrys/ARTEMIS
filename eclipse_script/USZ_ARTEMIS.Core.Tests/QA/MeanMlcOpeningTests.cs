using System;
using USZ_ARTEMIS.Core.QA;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.QA;

public sealed class MeanMlcOpeningTests
{
    [Fact]
    public void Skips_the_first_pair_even_when_it_is_open()
    {
        var positions = new float[,] { { -2, 1 }, { 4, 11 } };

        Assert.Equal(10.0, MeanMlcOpening.Calculate(new[] { positions }));
    }

    [Fact]
    public void Counts_crossed_leaves_and_excludes_gaps_within_the_tolerance()
    {
        var positions = new float[,] { { 0, 5, 0, 0, 0 }, { 6, -5, 0, 0.01f, 10 } };

        Assert.Equal(10.0, MeanMlcOpening.Calculate(new[] { positions }));
    }

    [Fact]
    public void Averages_open_pairs_across_all_control_points()
    {
        var first = new float[,] { { 0, 0, 0, 0 }, { 0, 4, 0, 0 } };
        var second = new float[,] { { 0, 0, 0, 0 }, { 0, 8, 12, 16 } };

        Assert.Equal(10.0, MeanMlcOpening.Calculate(new[] { first, second }));
    }

    [Fact]
    public void Returns_unavailable_when_there_are_no_open_pairs()
    {
        var closed = new float[,] { { 0, 1 }, { 5, 1 } };

        Assert.True(double.IsNaN(MeanMlcOpening.Calculate(new[] { closed })));
        Assert.True(double.IsNaN(MeanMlcOpening.Calculate(new[] { new float[0, 0] })));
        Assert.True(double.IsNaN(MeanMlcOpening.Calculate(Array.Empty<float[,]>())));
    }

    [Fact]
    public void Returns_unavailable_for_invalid_data_after_a_valid_control_point()
    {
        var valid = new float[,] { { 0, 0 }, { 0, 4 } };
        var nonFinite = new float[,] { { 0, 0 }, { 0, float.PositiveInfinity } };

        Assert.True(double.IsNaN(MeanMlcOpening.Calculate(new[] { valid, new float[2, 3] })));
        Assert.True(double.IsNaN(MeanMlcOpening.Calculate(new[] { valid, nonFinite })));
    }
}
