using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.Biomes.GetTileSustenance;

namespace AscendantEmpire.Application.Features.Maps.Biomes.Classes;

public class DTTileSustenance : ITileSustenance
{
    public bool IsObserved { get; set; }

    public bool IsManaged { get; set; }

    public decimal? Forage { get; set; }

    public decimal? Hunt { get; set; }

    public decimal? Fish { get; set; }

    public decimal? Fodder { get; set; }

    public decimal? Wood { get; set; }

    public decimal? Stone { get; set; }

    public decimal? Bone { get; set; }

    public decimal? IndividualsFed { get; set; }

    public bool IsTotalEstimated { get; set; }

    public IReadOnlyList<ITileFoodContribution> FoodSources { get; set; } = [];

    public TileSupportLevel? SupportLevel { get; set; }
}
