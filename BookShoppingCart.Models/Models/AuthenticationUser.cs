namespace BookShoppingCart.Models.Models;

// Represents only the data needed by the custom JWT authentication flow.
// It deliberately does not inherit from, or expose, ASP.NET Identity types.
public sealed class AuthenticationUser
{
    // Values below are loaded from the existing user table without inheriting IdentityUser.
    public string Id { get; set; } = "";
    public string UserName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? PhoneNumber { get; set; }
    public string? PasswordHash { get; set; }
    // Changes when credentials change, allowing issued tokens to be invalidated.
    public string SecurityStamp { get; set; } = "";
    public bool EmailConfirmed { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public bool LockoutEnabled { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public int AccessFailedCount { get; set; }
    // Roles become JWT claims and control API and UI authorization.
    public IReadOnlyList<string> Roles { get; set; } = [];
}
