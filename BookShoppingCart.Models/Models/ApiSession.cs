namespace BookShoppingCart.Models.Models;

// Represents one server-side session created after a successful custom JWT login.
public sealed class ApiSession
{
    public Guid Id { get; set; }
    // Links this session to the application's custom authentication user record.
    public string UserId { get; set; } = "";
    // Invalidates existing sessions when the user's security-sensitive details change.
    public string SecurityStampHash { get; set; } = "";
    // Stores browser tokens only after they have been encrypted with Data Protection.
    public string? ProtectedBrowserTokens { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}

// Stores only a hash of a refresh token so the original token is never persisted.
public sealed class ApiRefreshToken
{
    public Guid Id { get; set; }
    public Guid SessionId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ConsumedAtUtc { get; set; }
    // EF Core navigation back to the owning login session.
    public ApiSession Session { get; set; } = null!;
}
