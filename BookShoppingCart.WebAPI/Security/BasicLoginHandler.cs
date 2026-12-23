using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using BookShoppingCart.Business.Services;
using BookShoppingCart.Data.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
namespace BookShoppingCart.WebAPI.Security;
public sealed class BasicLoginHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logs,
    UrlEncoder encoder,
    IAuthenticationUserRepository users,
    PasswordHashService passwords,
    TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logs, encoder)
{
    public const string SchemeName = "BasicLogin";
    private static readonly string DummyHash = new PasswordHashService().HashPassword(
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps) return AuthenticateResult.Fail("HTTPS is required.");
        var header = Request.Headers.Authorization.ToString();
        if (header.Length > 4096 || !AuthenticationHeaderValue.TryParse(header, out var authorization) ||
            !authorization.Scheme.Equals("Basic", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(authorization.Parameter))
            return AuthenticateResult.NoResult();
        string decoded;
        try { decoded = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(authorization.Parameter)); }
        catch (Exception ex) when (ex is FormatException or DecoderFallbackException)
        { return AuthenticateResult.Fail("Invalid credentials."); }
        var colon = decoded.IndexOf(':');
        if (colon < 1 || colon > 256 || colon == decoded.Length - 1 || decoded.Length - colon - 1 > 1024)
            return AuthenticateResult.Fail("Invalid credentials.");
        var identifier = decoded[..colon];
        var password = decoded[(colon + 1)..];
        var user = await users.FindByIdentifierAsync(identifier, Context.RequestAborted);
        if (user is null)
        {
            _ = passwords.VerifyPassword(DummyHash, password);
            return AuthenticateResult.Fail("Invalid credentials.");
        }
        // Use the shared clock so security timing is predictable and testable.
        var now = clock.GetUtcNow();
        var unavailable = !user.EmailConfirmed || user.TwoFactorEnabled ||
            (user.LockoutEnabled && user.LockoutEnd is { } lockoutEnd && lockoutEnd > now);
        if (unavailable)
        {
            _ = passwords.VerifyPassword(user.PasswordHash ?? DummyHash, password);
            return AuthenticateResult.Fail("Invalid credentials.");
        }
        if (!passwords.VerifyPassword(user.PasswordHash, password))
        {
            await users.RecordFailedSignInAsync(user.Id, now.AddMinutes(15), Context.RequestAborted);
            return AuthenticateResult.Fail("Invalid credentials.");
        }
        await users.ResetFailedSignInAsync(user.Id, Context.RequestAborted);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier,user.Id),
            new Claim("credential_stamp",ApiAuthenticationService.Hash(user.SecurityStamp))
        ], SchemeName));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Basic realm=\"BookShoppingCart\", charset=\"UTF-8\"";
        Response.Headers.CacheControl = "no-store";
        Response.StatusCode = 401;
        await Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
        { Status = 401, Title = "Invalid credentials or account unavailable." });
    }
}
