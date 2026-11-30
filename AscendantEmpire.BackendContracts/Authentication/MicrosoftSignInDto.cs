namespace AscendantEmpire.BackendContracts.Authentication;

/// <summary>
/// A Microsoft access token for the API's <c>access_as_user</c> scope, to exchange for the app's own tokens.
/// </summary>
public record class MicrosoftSignInDto
{
    public required string AccessToken { get; init; }
}
