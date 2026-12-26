namespace AscendantEmpire.BackendContracts.Military.GetOrganisationTags;

/// <summary>
/// The response envelope for "get the MilitaryOrganisationalGroup tags" (the feed for the Military Organisation page's list).
/// </summary>
public record GetOrganisationTagsResult
{
    public required IReadOnlyCollection<OrganisationTagView> Tags { get; init; }
}
