namespace AscendantEmpire.Application.Features.Turns.Services.TurnPipeline.Campaign.EndRound;

internal class HealTroops : IEndCampaignRoundProcess
{
    public string ItemName { get => "Heal Troops"; }
    public int ExecutionOrder => (int)EndCampaignRoundProcessOrder.HealTroops;


    public Task<string> ProcessAsync(TurnPipelineContextData context)
    {
        // Get the wounded troops


        // TODO: Code the Heal Troops logic.
        //      Consider things like entourage including medics, doctors, suregeries etc
        //      Consider if they are on friendly territory, in a city, in a camp, in the wild etc
        //      ForceOrderType = Heal (3)


        return Task.FromResult(string.Empty);
    }
}
