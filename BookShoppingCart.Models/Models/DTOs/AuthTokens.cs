namespace BookShoppingCart.Models.Models.DTOs;

// Token pair returned by the authentication API after login or refresh.
public sealed record AuthTokens(string AccessToken, string RefreshToken,
    DateTime AccessTokenExpiresAtUtc, DateTime RefreshTokenExpiresAtUtc, string TokenType = "Bearer");

// Internal result returned by the JWT issuer before it is combined with a refresh token.
public sealed record IssuedAccessToken(string Token, DateTime ExpiresAtUtc);
