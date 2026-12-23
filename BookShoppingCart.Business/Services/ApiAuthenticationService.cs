using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BookShoppingCart.Data.Repositories;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
namespace BookShoppingCart.Business.Services;

/// <summary>Creates, refreshes, validates, and revokes custom JWT sessions.</summary>
public sealed class ApiAuthenticationService : IApiAuthenticationService
{
    private readonly IAuthSessionRepository _sessions;
    private readonly IAuthenticationUserRepository _users;
    private readonly IAccessTokenIssuer _issuer;
    private readonly ApiTokenLifetimes _lifetimes;
    private readonly TimeProvider _clock;

    public ApiAuthenticationService(
        IAuthSessionRepository sessions,
        IAuthenticationUserRepository users,
        IAccessTokenIssuer issuer,
        ApiTokenLifetimes lifetimes,
        TimeProvider clock)
    {
        _sessions = sessions;
        _users = users;
        _issuer = issuer;
        _lifetimes = lifetimes;
        _clock = clock;
    }

    // Reads time through TimeProvider so token behavior can be tested reliably.
    private DateTime Now
    {
        get
        {
            return _clock.GetUtcNow().UtcDateTime;
        }
    }

    // Converts secrets and security stamps into non-reversible SHA-256 values before storage/comparison.
    public static string Hash(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }

    // Generates 64 random bytes and encodes them in a URL-safe format for browser/API use.
    private static string CreateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);

        return Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(bytes);
    }

    // Blocks unconfirmed, locked, or two-factor-enabled accounts from the custom JWT flow.
    private static bool IsUsable(AuthenticationUser user, DateTime now)
    {
        var isLockedOut = user.LockoutEnabled &&
                          user.LockoutEnd is not null &&
                          user.LockoutEnd > new DateTimeOffset(now);

        return user.EmailConfirmed &&
               !user.TwoFactorEnabled &&
               !isLockedOut;
    }

    // Rejects malformed tokens before hashing or querying the database.
    private static bool IsValidRefreshToken(string token)
    {
        return token.Length == 86 &&
               token.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
    }

    // Issues a short-lived access token and returns it with the already-created refresh token.
    private AuthTokens CreateTokens(
        AuthenticationUser user,
        ApiSession session,
        ApiRefreshToken refreshToken,
        string rawRefreshToken,
        DateTime now)
    {
        var accessToken = _issuer.Issue(
            user.Id,
            user.UserName,
            user.Roles,
            session.Id,
            now);

        return new AuthTokens(
            accessToken.Token,
            rawRefreshToken,
            accessToken.ExpiresAtUtc,
            refreshToken.ExpiresAtUtc);
    }

    // Exchanges a successfully Basic-authenticated principal for a JWT session and refresh token.
    public async Task<AuthTokens?> LoginAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        var user = await _users.FindByIdAsync(userId, ct);
        var now = Now;

        if (user is null || !IsUsable(user, now))
        {
            return null;
        }

        // Ensures the Basic-authentication result was created with the user's current credentials.
        var credentialStamp = principal.FindFirstValue("credential_stamp");

        if (credentialStamp != Hash(user.SecurityStamp))
        {
            return null;
        }

        // Creates a server-side session so access can be revoked before JWT expiry.
        var session = new ApiSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SecurityStampHash = Hash(user.SecurityStamp),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(_lifetimes.SessionLifetime)
        };

        // Keeps the raw refresh token only for the response; the database stores its hash.
        var rawRefreshToken = CreateRefreshToken();

        var refresh = new ApiRefreshToken
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            TokenHash = Hash(rawRefreshToken),
            CreatedAtUtc = now,
            ExpiresAtUtc = new[]
            {
                now.Add(_lifetimes.RefreshLifetime),
                session.ExpiresAtUtc
            }.Min()
        };

        await _sessions.CreateAsync(session, refresh, ct);

        return CreateTokens(user, session, refresh, rawRefreshToken, now);
    }

    // Rotates one valid refresh token into a new token pair.
    public async Task<AuthTokens?> RefreshAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || !IsValidRefreshToken(token))
        {
            return null;
        }

        var now = Now;
        var rawRefreshToken = CreateRefreshToken();

        // Rotation invalidates the submitted token and detects replay attempts.
        var replacement = await _sessions.RotateAsync(
            Hash(token),
            Hash(rawRefreshToken),
            now,
            _lifetimes.RefreshLifetime,
            ct);

        if (replacement is null)
        {
            return null;
        }

        var session = await _sessions.FindSessionAsync(replacement.SessionId, ct);

        if (session is null)
        {
            return null;
        }

        var user = await _users.FindByIdAsync(session.UserId, ct);

        // Revoke the full session when account state or the security stamp has changed.
        if (user is null ||
            session.RevokedAtUtc is not null ||
            !IsUsable(user, now) ||
            session.SecurityStampHash != Hash(user.SecurityStamp))
        {
            await _sessions.RevokeAsync(session.Id, session.UserId, now, ct);

            return null;
        }

        return CreateTokens(user, session, replacement, rawRefreshToken, now);
    }

    // Validates the server-side session in addition to normal JWT signature validation.
    public async Task<bool> ValidateAccessAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var hasSessionId = Guid.TryParse(principal.FindFirstValue("sid"), out var sessionId);
        var hasTokenId = Guid.TryParse(principal.FindFirstValue("jti"), out _);

        if (!hasSessionId || !hasTokenId)
        {
            return false;
        }

        var session = await _sessions.FindSessionAsync(sessionId, ct);
        var now = Now;

        if (session is null ||
            principal.FindFirstValue("sub") != session.UserId ||
            session.RevokedAtUtc is not null ||
            session.ExpiresAtUtc <= now)
        {
            return false;
        }

        var user = await _users.FindByIdAsync(session.UserId, ct);

        if (user is null ||
            !IsUsable(user, now) ||
            session.SecurityStampHash != Hash(user.SecurityStamp))
        {
            return false;
        }

        // Rejects stale access tokens after a user's roles change.
        var currentRoles = user.Roles.OrderBy(role => role, StringComparer.Ordinal);
        var tokenRoles = principal.FindAll("role")
            .Select(claim => claim.Value)
            .OrderBy(role => role, StringComparer.Ordinal);

        return currentRoles.SequenceEqual(tokenRoles);
    }

    // Revokes the current server-side session so its access and refresh tokens stop working.
    public async Task LogoutAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var hasSessionId = Guid.TryParse(principal.FindFirstValue("sid"), out var sessionId);
        var userId = principal.FindFirstValue("sub");

        if (hasSessionId && !string.IsNullOrWhiteSpace(userId))
        {
            await _sessions.RevokeAsync(sessionId, userId, Now, ct);
        }
    }
}
