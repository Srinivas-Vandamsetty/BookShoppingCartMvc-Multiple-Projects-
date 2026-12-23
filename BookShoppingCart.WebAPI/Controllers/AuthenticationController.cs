using System.ComponentModel.DataAnnotations;
using BookShoppingCart.Business.Services;
using BookShoppingCart.Models.Models.DTOs;
using BookShoppingCart.WebAPI.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookShoppingCart.WebAPI.Controllers;

// Represents the refresh token sent by a client when its access token expires.
public sealed class RefreshTokenRequest
{
    // Refresh tokens have a fixed Base64 URL-safe length.
    [Required]
    [StringLength(86, MinimumLength = 86)]
    public string RefreshToken { get; set; } = "";
}

// Handles the custom JWT login, refresh, and logout workflow.
[ApiController]
[RequestSizeLimit(4096)]
[Route("api/auth")]
[EnableRateLimiting("AuthenticationPolicy")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthenticationController(
    IApiAuthenticationService authentication) : ControllerBase
{
    private readonly IApiAuthenticationService _authentication = authentication;

    // Signs in with Basic credentials and returns access and refresh tokens.
    [HttpPost("login")]
    [ProducesResponseType<AuthTokens>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [Authorize(AuthenticationSchemes = BasicLoginHandler.SchemeName)]
    public async Task<IActionResult> Login(
        CancellationToken cancellationToken)
    {
        // Validates the Basic credentials and creates the JWT session and tokens.
        var tokens = await _authentication.LoginAsync(
            User,
            cancellationToken);

        if (tokens is null)
        {
            return Unauthorized(
                new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Invalid credentials or account unavailable."
                });
        }

        return Ok(tokens);
    }

    // Exchanges a valid refresh token for a new access token and refresh token.
    [HttpPost("refresh")]
    [ProducesResponseType<AuthTokens>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(
        RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        // Rotates the refresh token so a previously used token cannot be reused.
        var tokens = await _authentication.RefreshAsync(
            request.RefreshToken,
            cancellationToken);

        if (tokens is null)
        {
            return Unauthorized(
                new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Invalid or expired refresh token."
                });
        }

        return Ok(tokens);
    }

    // Revokes the active JWT session so its refresh token cannot be used again.
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> Logout(
        CancellationToken cancellationToken)
    {
        // Uses the validated access-token claims to revoke the current session.
        await _authentication.LogoutAsync(
            User,
            cancellationToken);

        return NoContent();
    }
}
