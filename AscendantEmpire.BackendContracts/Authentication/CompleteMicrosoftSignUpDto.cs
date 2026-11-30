namespace AscendantEmpire.BackendContracts.Authentication;

/// <summary>
/// A first Microsoft sign-in's chosen username, with the access token that proves the identity being linked.
/// </summary>
public record class CompleteMicrosoftSignUpDto
{
    public required string AccessToken { get; init; }
    public required string Username { get; init; }
    public string? Email { get; init; }
}
