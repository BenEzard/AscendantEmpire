using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.BackendContracts.Settlements.UpsertBuildings;
using AscendantEmpire.Domain.Entities.Settlements;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Settlements.Handlers;

public record UpsertBuildingsRequest(IReadOnlyCollection<UpsertBuildingDto> Buildings) : IRequest<ServiceResultBase>;

/// <summary>
/// Creates or updates rows in the <c>settlement.Building</c> catalogue with their storage grants, matching on Code.
/// </summary>
/// <remarks>
/// Writes everything or nothing. Buildings may be listed in any order, whichever upgrades from which.
/// </remarks>
internal class UpsertBuildingsHandler(
    ILogger<UpsertBuildingsHandler> logger,
    AscendantEmpireContext context
    ) : IRequestHandler<UpsertBuildingsRequest, ServiceResultBase>
{
    /// <summary>
    /// The comparer every code comparison in this handler uses, matching the collation the codes are stored and indexed under.
    /// </summary>
    private static readonly StringComparer _CODE_COMPARER = StringComparer.OrdinalIgnoreCase;

    public async Task<ServiceResultBase> Handle(UpsertBuildingsRequest request, CancellationToken cancellationToken)
    {
        if (request.Buildings.Count == 0)
        {
            return Fail("At least one building must be provided.");
        }

        List<string> errors = [.. request.Buildings.SelectMany(ValidateFields)];

        string[] duplicateCodes = [.. request.Buildings
            .GroupBy(building => building.Code, _CODE_COMPARER)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)];

        if (duplicateCodes.Length > 0)
        {
            errors.Add($"Duplicate building code(s): {string.Join(", ", duplicateCodes)}");
        }

        if (errors.Count > 0)
        {
            return Refuse(errors);
        }

        Dictionary<string, Building> buildingsByCode = await context.Buildings
            .Include(building => building.StorageGrants)
            .Include(building => building.UpgradesFrom)
            .ToDictionaryAsync(building => building.Code, _CODE_COMPARER, cancellationToken);

        Dictionary<string, int> storageClassIdsByCode = await context.StorageClasses
            .ToDictionaryAsync(storageClass => storageClass.Code, storageClass => storageClass.Id, _CODE_COMPARER, cancellationToken);

        errors.AddRange(ValidateUpgradePaths(request.Buildings, buildingsByCode));
        errors.AddRange(ValidateStorageClasses(request.Buildings, storageClassIdsByCode));

        if (errors.Count > 0)
        {
            return Refuse(errors);
        }

        foreach (UpsertBuildingDto dto in request.Buildings)
        {
            if (buildingsByCode.TryGetValue(dto.Code, out Building? building) == false)
            {
                building = new Building { Code = dto.Code, DisplayName = dto.DisplayName, ImagePath = dto.ImagePath };

                context.Buildings.Add(building);
                buildingsByCode[dto.Code] = building;
            }

            ApplyFields(dto, building);
            ApplyStorageGrants(dto, building, storageClassIdsByCode);
        }

        // After every row exists, and through the navigation, so EF inserts each building ahead of its upgrades whatever order they were listed in.
        foreach (UpsertBuildingDto dto in request.Buildings)
        {
            buildingsByCode[dto.Code].UpgradesFrom = dto.UpgradesFromCode is null ? null : buildingsByCode[dto.UpgradesFromCode];
        }

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Upserted {Count} building(s).", request.Buildings.Count);

        return SuccessNoContent();
    }

    private ServiceResultBase Refuse(List<string> errors)
    {
        logger.LogWarning("Validation failed for {Request}: {Errors}", nameof(UpsertBuildingsRequest), string.Join("; ", errors));

        return Fail(errors);
    }

    /// <summary>
    /// Checks everything about one building that can be judged without the catalogue.
    /// </summary>
    private static IEnumerable<string> ValidateFields(UpsertBuildingDto building)
    {
        if (string.IsNullOrWhiteSpace(building.Code))
        {
            yield return $"Building code is required, and is missing for: {building.DisplayName}";
        }

        if (string.IsNullOrWhiteSpace(building.DisplayName))
        {
            yield return $"Building '{building.Code}' has no display name.";
        }

        if (string.IsNullOrWhiteSpace(building.ImagePath))
        {
            yield return $"Building '{building.Code}' has no image path.";
        }

        if (building.Code?.Length > Building.CODE_MAX_LENGTH)
        {
            yield return $"Building code '{building.Code}' is longer than {Building.CODE_MAX_LENGTH} characters.";
        }

        if (building.DisplayName?.Length > Building.DISPLAY_NAME_MAX_LENGTH)
        {
            yield return $"Building '{building.Code}' has a display name longer than {Building.DISPLAY_NAME_MAX_LENGTH} characters.";
        }

        if (building.Description?.Length > Building.DESCRIPTION_MAX_LENGTH)
        {
            yield return $"Building '{building.Code}' has a description longer than {Building.DESCRIPTION_MAX_LENGTH} characters.";
        }

        if (building.ImagePath?.Length > Building.IMAGE_PATH_MAX_LENGTH)
        {
            yield return $"Building '{building.Code}' has an image path longer than {Building.IMAGE_PATH_MAX_LENGTH} characters.";
        }

        if (Enum.IsDefined(building.MinSettlementTier) == false || (building.MaxSettlementTier is not null && Enum.IsDefined(building.MaxSettlementTier.Value) == false))
        {
            yield return $"Building '{building.Code}' names a settlement tier that does not exist.";
        }

        if (building.MaxSettlementTier < building.MinSettlementTier)
        {
            yield return $"Building '{building.Code}' has a maximum settlement tier ({building.MaxSettlementTier}) below its minimum ({building.MinSettlementTier}).";
        }

        if (building.Footprint < 0)
        {
            yield return $"Building '{building.Code}' has a negative footprint ({building.Footprint}).";
        }

        if (building.CoExistInSettlement < 1 || building.CoExistInEmpire < 1)
        {
            yield return $"Building '{building.Code}' has a co-existence limit below 1. Leave a limit empty for no limit.";
        }

        if (building.BuildPointsRequired < 0)
        {
            yield return $"Building '{building.Code}' has negative build points ({building.BuildPointsRequired}).";
        }

        if (building.MaxHitPoints <= 0)
        {
            yield return $"Building '{building.Code}' must have more than 0 hit points.";
        }

        if (building.StorageGrants.Any(grant => grant.Capacity <= 0))
        {
            yield return $"Building '{building.Code}' has a storage grant of 0 or less.";
        }

        // A null class is generic storage, which a group key can hold as it stands.
        string[] repeatedClasses = [.. building.StorageGrants
            .GroupBy(grant => grant.StorageClassCode, _CODE_COMPARER)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key ?? "general storage")];

        if (repeatedClasses.Length > 0)
        {
            yield return $"Building '{building.Code}' grants the same storage more than once: {string.Join(", ", repeatedClasses)}";
        }
    }

    /// <summary>
    /// Refuses an upgrade from a building that does not exist, and a path that loops.
    /// </summary>
    /// <remarks>
    /// Judged on the catalogue as it would stand after the write, since a loop can be closed by a stored row the request never names.
    /// </remarks>
    private static List<string> ValidateUpgradePaths(IReadOnlyCollection<UpsertBuildingDto> requested, Dictionary<string, Building> storedByCode)
    {
        Dictionary<string, string?> parentCodeByCode = storedByCode.Values
            .ToDictionary(building => building.Code, building => building.UpgradesFrom?.Code, _CODE_COMPARER);

        foreach (UpsertBuildingDto building in requested)
        {
            parentCodeByCode[building.Code] = building.UpgradesFromCode;
        }

        List<string> errors = [];

        foreach (UpsertBuildingDto building in requested)
        {
            if (building.UpgradesFromCode is not null && parentCodeByCode.ContainsKey(building.UpgradesFromCode) == false)
            {
                errors.Add($"Building '{building.Code}' upgrades from '{building.UpgradesFromCode}', which does not exist.");
            }
            else if (LoopsBackToItself(building.Code, parentCodeByCode))
            {
                errors.Add($"Building '{building.Code}' is part of an upgrade path that loops back to itself.");
            }
        }

        return errors;
    }

    private static bool LoopsBackToItself(string code, Dictionary<string, string?> parentCodeByCode)
    {
        HashSet<string> visited = new(_CODE_COMPARER);
        string? current = code;

        while (current is not null && visited.Add(current))
        {
            current = parentCodeByCode.GetValueOrDefault(current);
        }

        return current is not null;
    }

    private static IEnumerable<string> ValidateStorageClasses(IReadOnlyCollection<UpsertBuildingDto> requested, Dictionary<string, int> storageClassIdsByCode)
    {
        return requested.SelectMany(building => building.StorageGrants
            .Where(grant => grant.StorageClassCode is not null && storageClassIdsByCode.ContainsKey(grant.StorageClassCode) == false)
            .Select(grant => $"Building '{building.Code}' grants storage for '{grant.StorageClassCode}', which is not a storage class."));
    }

    /// <summary>
    /// Overwrites everything but the Code and the upgrade.
    /// </summary>
    private static void ApplyFields(UpsertBuildingDto dto, Building building)
    {
        building.DisplayName = dto.DisplayName;
        building.Description = dto.Description;
        building.ImagePath = dto.ImagePath;
        building.MinSettlementTier = dto.MinSettlementTier;
        building.MaxSettlementTier = dto.MaxSettlementTier;
        building.Footprint = dto.Footprint;
        building.CoExistInSettlement = dto.CoExistInSettlement;
        building.CoExistInEmpire = dto.CoExistInEmpire;
        building.BuildPointsRequired = dto.BuildPointsRequired;
        building.MaxHitPoints = dto.MaxHitPoints;
    }

    /// <summary>
    /// Makes the building's storage grants match the request, updating a grant it already has in place.
    /// </summary>
    private void ApplyStorageGrants(UpsertBuildingDto dto, Building building, Dictionary<string, int> storageClassIdsByCode)
    {
        List<BuildingStorageGrant> unclaimed = [.. building.StorageGrants];

        foreach (UpsertBuildingStorageGrantDto grantDto in dto.StorageGrants)
        {
            int? storageClassId = grantDto.StorageClassCode is null ? null : storageClassIdsByCode[grantDto.StorageClassCode];

            BuildingStorageGrant? grant = unclaimed.SingleOrDefault(stored => stored.StorageClassId == storageClassId);

            if (grant is null)
            {
                building.StorageGrants.Add(new BuildingStorageGrant { StorageClassId = storageClassId, Capacity = grantDto.Capacity });
            }
            else
            {
                grant.Capacity = grantDto.Capacity;
                unclaimed.Remove(grant);
            }
        }

        context.BuildingStorageGrants.RemoveRange(unclaimed);
    }
}
