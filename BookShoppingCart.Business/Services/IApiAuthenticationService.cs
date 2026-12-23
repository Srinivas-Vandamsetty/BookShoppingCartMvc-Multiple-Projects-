using System.Security.Claims;
using BookShoppingCart.Models.Models.DTOs;
namespace BookShoppingCart.Business.Services;
/// <summary>Defines custom JWT login, refresh, validation, and logout operations.</summary>
public interface IApiAuthenticationService
{
    Task<AuthTokens?> LoginAsync(ClaimsPrincipal principal, CancellationToken ct);
    Task<AuthTokens?> RefreshAsync(string token, CancellationToken ct);
    Task LogoutAsync(ClaimsPrincipal principal, CancellationToken ct);
    Task<bool> ValidateAccessAsync(ClaimsPrincipal principal, CancellationToken ct);
}
/// <summary>Creates signed access tokens for authenticated sessions.</summary>
public interface IAccessTokenIssuer
{
    IssuedAccessToken Issue(string userId, string name, IEnumerable<string> roles, Guid sessionId, DateTime now);
}
/// <summary>Supplies configured expiration periods for API sessions and refresh tokens.</summary>
public sealed class ApiTokenLifetimes
{
    public TimeSpan RefreshLifetime { get; init; } = TimeSpan.FromDays(7);
    public TimeSpan SessionLifetime { get; init; } = TimeSpan.FromDays(30);
}
