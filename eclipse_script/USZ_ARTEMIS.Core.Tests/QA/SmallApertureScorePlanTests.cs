using System;
using USZ_ARTEMIS.Core.QA;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.QA;

public sealed class SmallApertureScorePlanTests
{
    [Fact]
    public void Beam_scores_report_their_pooled_counts()
    {
        SmallApertureScoreResult beam = Beam((0, 9), (0, 11), (0, 0));

        Assert.Equal(2, beam.OpenCount);
        Assert.Equal(1, beam.SmallCount);
    }

    [Fact]
    public void Pools_open_observations_across_beams_instead_of_averaging_beam_scores()
    {
        SmallApertureScoreResult smallOnly = Beam((0, 9));
        SmallApertureScoreResult largeOnly = Beam((0, 11), (0, 12), (0, 13));

        SmallApertureScoreResult plan = SmallApertureScore.CombineBeams(new[] { smallOnly, largeOnly });

        Assert.Equal(SmallApertureScoreStatus.Available, plan.Status);
        Assert.Equal(25.0, plan.Percentage);
        Assert.Equal(4, plan.OpenCount);
        Assert.Equal(1, plan.SmallCount);
    }

    [Fact]
    public void Includes_beams_without_open_leaf_pairs()
    {
        SmallApertureScoreResult closed = Beam((0, 0));
        SmallApertureScoreResult open = Beam((0, 9), (0, 11));

        SmallApertureScoreResult plan = SmallApertureScore.CombineBeams(new[] { closed, open });

        Assert.Equal(SmallApertureScoreStatus.NoOpenLeafPairs, closed.Status);
        Assert.Equal(50.0, plan.Percentage);
        Assert.Equal(SmallApertureScoreStatus.NoOpenLeafPairs, SmallApertureScore.CombineBeams(new[] { closed }).Status);
    }

    [Fact]
    public void Reports_the_plan_unavailable_when_any_beam_cannot_be_scored()
    {
        SmallApertureScoreResult open = Beam((0, 9));
        SmallApertureScoreResult noMlc = SmallApertureScore.Calculate(new[] { new float[0, 0] });
        SmallApertureScoreResult invalid = SmallApertureScore.Calculate(new float[][,] { null! });
        SmallApertureScoreResult noControlPoints = SmallApertureScore.Calculate(Array.Empty<float[,]>());

        AssertPlanUnavailable(new[] { open, noMlc }, SmallApertureScoreStatus.NoMlc);
        AssertPlanUnavailable(new[] { open, invalid }, SmallApertureScoreStatus.InvalidLeafPositions);
        AssertPlanUnavailable(new[] { noControlPoints, open }, SmallApertureScoreStatus.NoControlPoints);
        AssertPlanUnavailable(Array.Empty<SmallApertureScoreResult>(), SmallApertureScoreStatus.NoControlPoints);
    }

    [Fact]
    public void Reports_the_plan_unavailable_when_a_beam_is_on_a_unit_without_sas10()
    {
        SmallApertureScoreResult open = Beam((0, 9));

        Assert.Null(SmallApertureScoreResult.UnsupportedMlc.Percentage);
        AssertPlanUnavailable(
            new[] { open, SmallApertureScoreResult.UnsupportedMlc }, SmallApertureScoreStatus.UnsupportedMlc);
    }

    [Fact]
    public void Rejects_a_missing_beam_list()
    {
        Assert.Throws<ArgumentNullException>(() => SmallApertureScore.CombineBeams(null!));
    }

    private static SmallApertureScoreResult Beam(params (float Bank0, float Bank1)[] pairs)
    {
        var positions = new float[2, pairs.Length];
        for (int leaf = 0; leaf < pairs.Length; leaf++)
        {
            positions[0, leaf] = pairs[leaf].Bank0;
            positions[1, leaf] = pairs[leaf].Bank1;
        }

        return SmallApertureScore.Calculate(new[] { positions });
    }

    private static void AssertPlanUnavailable(SmallApertureScoreResult[] beams, SmallApertureScoreStatus expected)
    {
        SmallApertureScoreResult plan = SmallApertureScore.CombineBeams(beams);

        Assert.Equal(expected, plan.Status);
        Assert.Null(plan.Percentage);
    }
}
