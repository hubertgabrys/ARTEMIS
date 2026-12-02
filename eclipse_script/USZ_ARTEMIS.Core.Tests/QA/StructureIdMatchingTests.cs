using USZ_ARTEMIS.Core.QA;
using Xunit;

namespace USZ_ARTEMIS.Core.Tests.QA;

public sealed class StructureIdMatchingTests
{
    [Fact]
    public void Matches_target_ids_that_differ_only_in_case()
    {
        var original = new[] { (Id: "ptv_high", Volume: 10.0), (Id: "CTV", Volume: 5.0) };

        var match = StructureIdMatching.FindById(original, "PTV_High", s => s.Id);

        Assert.Equal(StructureIdMatchStatus.Matched, match.Status);
        Assert.Equal(10.0, match.Match.Volume);
    }

    [Fact]
    public void Prefers_the_exact_case_match_when_case_only_variants_also_exist()
    {
        var original = new[] { (Id: "ptv", Volume: 1.0), (Id: "PTV", Volume: 2.0) };

        var match = StructureIdMatching.FindById(original, "PTV", s => s.Id);

        Assert.Equal(StructureIdMatchStatus.Matched, match.Status);
        Assert.Equal(2.0, match.Match.Volume);
    }

    [Fact]
    public void Reports_ambiguity_when_several_ids_match_only_by_case()
    {
        var original = new[] { (Id: "ptv", Volume: 1.0), (Id: "Ptv", Volume: 2.0) };

        var match = StructureIdMatching.FindById(original, "PTV", s => s.Id);

        Assert.Equal(StructureIdMatchStatus.Ambiguous, match.Status);
        Assert.Equal(default, match.Match);
    }

    [Fact]
    public void Reports_ambiguity_for_duplicate_exact_ids()
    {
        var original = new[] { (Id: "PTV", Volume: 1.0), (Id: "PTV", Volume: 2.0) };

        var match = StructureIdMatching.FindById(original, "PTV", s => s.Id);

        Assert.Equal(StructureIdMatchStatus.Ambiguous, match.Status);
    }

    [Fact]
    public void Reports_not_found_for_absent_ids()
    {
        var original = new[] { (Id: "PTV1", Volume: 1.0) };

        var match = StructureIdMatching.FindById(original, "PTV", s => s.Id);

        Assert.Equal(StructureIdMatchStatus.NotFound, match.Status);
    }
}
