using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.Application.Features.Maps.MapGallery.Services;

public sealed record CampaignMapGalleryProperties
{
    public required int Id { get; init; }
    public required string MapName { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required MapCreationStatus CreationStatus { get; init; }
    public required int CampaignMapOffsetId { get; init; }
    public required bool HorizontalWrap { get; init; }
    public required bool VerticalWrap { get; init; }
    public string? PropertiesJson { get; init; }
}
