using AscendantEmpire.Domain.Enums.Authentication;

namespace AscendantEmpire.Domain.Entities.Identity;

public class UserExternalLogin
{
    public const int PROVIDER_KEY_MAX_LENGTH = 100;

    public int Id { get; set; }
    public required int UserId { get; set; }
    public User User { get; set; } = null!;
    public required ExternalLoginProviderType ProviderType { get; set; }
    public required string ProviderKey { get; set; }
    public required DateTimeOffset CreatedAt { get; set; }
}
