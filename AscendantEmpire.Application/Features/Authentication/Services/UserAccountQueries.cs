using AscendantEmpire.Application.Data;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Authentication.Services;

internal static class UserAccountQueries
{
    public static Task<bool> IsUsernameTakenAsync(this AscendantEmpireContext context, string trimmedUsername, CancellationToken cancelToken)
    {
        return context.Users
            .AnyAsync(u => u.Username.Equals(trimmedUsername), cancelToken);
    }
}
