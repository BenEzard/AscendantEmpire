namespace AscendantEmpire.FrontendContracts.Settlements.GetSettlementAssetInputs;

/// <summary>
/// What a Settlement's harvest has put into store lately, for the graph on the Settlement Manager's Stockpile page.
/// </summary>
public interface ISettlementAssetInputs
{
    int SettlementId { get; }

    /// <summary>The Rounds covered, oldest first and without gaps, ending with the current one.</summary>
    IReadOnlyList<int> RoundNumbers { get; }

    /// <summary>Every Asset stored over those Rounds, largest total first.</summary>
    IReadOnlyCollection<ISettlementAssetInput> Assets { get; }
}
