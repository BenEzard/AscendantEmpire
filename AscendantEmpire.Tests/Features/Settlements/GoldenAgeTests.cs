using AscendantEmpire.Application.Features.Settlements.Classes;

namespace AscendantEmpire.Tests.Features.Settlements;

/// <summary>
/// Tests for <see cref="GoldenAge"/>: the first and last Rounds it covers.
/// </summary>
[TestFixture]
internal class GoldenAgeTests
{
    private const int _COMPLETED_ON_ROUND = 7;

    [TestCase(0, false, Description = "The completion round has no meal, so it must not use up one of the golden age's rounds.")]
    [TestCase(1, true, Description = "The village's first meal is the first round that counts.")]
    [TestCase(GoldenAge.LENGTH_IN_ROUNDS, true, Description = "Counting from the first meal, the last round is the full length after completion.")]
    [TestCase(GoldenAge.LENGTH_IN_ROUNDS + 1, false, Description = "The round after the last is an ordinary one.")]
    public void ShouldCoverExactlyItsLengthFromTheFirstMeal(int roundsSinceCompletion, bool expected)
    {
        Assert.That(GoldenAge.IsRunning(_COMPLETED_ON_ROUND, _COMPLETED_ON_ROUND + roundsSinceCompletion), Is.EqualTo(expected));
    }
}
