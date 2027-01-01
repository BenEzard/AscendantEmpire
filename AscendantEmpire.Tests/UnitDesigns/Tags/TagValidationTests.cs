using AscendantEmpire.Application.Features.UnitComponents.Classes;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Tests.UnitDesigns.Tags;

/// <summary>
/// Tests for the organisation-field rules shared by every path that writes a tag.
/// </summary>
[TestFixture]
internal class TagValidationTests
{
    [Test, Description("Only an Unled organisation tag can be left out of the troop limit, so no soldier organisation can be exempted by mistake.")]
    public void ShouldOnlyLetAnUnledOrganisationTagSkipTheTroopLimit([Values] TagType tagType, [Values] LeadershipModel? leadershipModel)
    {
        // Compared with the same tag counting, because some of these combinations are already invalid for other reasons.
        List<string> errorsWhenCounting = Validate(tagType, leadershipModel, countsTowardsCommandLimit: true);
        List<string> errorsWhenExempt = Validate(tagType, leadershipModel, countsTowardsCommandLimit: false);

        bool mayBeExempt = tagType == TagType.MilitaryOrganisationalGroup && leadershipModel == LeadershipModel.Unled;

        Assert.That(errorsWhenExempt.Except(errorsWhenCounting).Any(), Is.EqualTo(mayBeExempt == false));
    }

    private static List<string> Validate(TagType tagType, LeadershipModel? leadershipModel, bool countsTowardsCommandLimit)
    {
        return TagValidation.ValidateOrganisationFields(
            tagType,
            movementDomain: null,
            leadershipModel,
            unledBaseSize: null,
            unledDefaultSize: null,
            unledMaxSize: null,
            countsTowardsCommandLimit);
    }
}
