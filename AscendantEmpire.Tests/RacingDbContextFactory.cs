using AscendantEmpire.Application.Data;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Tests;

/// <summary>
/// Gives out contexts that run a competing request to completion just before their first save, so a race always falls the same way.
/// </summary>
internal sealed class RacingDbContextFactory(IDbContextFactory<AscendantEmpireContext> inner, Func<Task> competingRequest) : IDbContextFactory<AscendantEmpireContext>
{
    private bool _hasRaced;

    public AscendantEmpireContext CreateDbContext()
    {
        AscendantEmpireContext context = inner.CreateDbContext();

        context.SavingChanges += (_, _) =>
        {
            if (_hasRaced == false)
            {
                _hasRaced = true;
                Task.Run(competingRequest).GetAwaiter().GetResult();
            }
        };

        return context;
    }
}
