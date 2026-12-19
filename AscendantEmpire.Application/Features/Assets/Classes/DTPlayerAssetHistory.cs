using AscendantEmpire.Domain.Enums.Settlements;
using AscendantEmpire.FrontendContracts.Assets.GetPlayerAssetHistory;

namespace AscendantEmpire.Application.Features.Assets.Classes;

public class DTPlayerAssetHistory : IPlayerAssetHistory
{
    public required int AssetId { get; set; }

    public required int CurrentRoundNumber { get; set; }

    public required IReadOnlyCollection<IPlayerAssetHistoryRound> Rounds { get; set; }

    public required IReadOnlyCollection<IPlayerAssetHistorySettlement> Settlements { get; set; }
}

public class DTPlayerAssetHistoryRound : IPlayerAssetHistoryRound
{
    public required int RoundNumber { get; set; }

    public required long Produced { get; set; }

    public required long Lost { get; set; }

    public required long Added { get; set; }

    public required long Used { get; set; }

    public required long GrandTotal { get; set; }

    public required long TotalWithoutReserves { get; set; }
}

public class DTPlayerAssetHistorySettlement : IPlayerAssetHistorySettlement
{
    public required int SettlementId { get; set; }

    public required string? Name { get; set; }

    public required SettlementTier Tier { get; set; }

    public required int XCoord { get; set; }

    public required int YCoord { get; set; }

    public required long ProducedThisRound { get; set; }

    public required long LostThisRound { get; set; }

    public required long? ProducedLastRound { get; set; }
}
