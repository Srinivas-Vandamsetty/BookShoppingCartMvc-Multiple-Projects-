using BookShoppingCart.Data.Data;
using BookShoppingCart.Models.Models;
using Microsoft.EntityFrameworkCore;

namespace BookShoppingCart.Data.Repositories;

/// <summary>
/// Defines persistence operations for JWT sessions and refresh-token rotation.
/// </summary>
public interface IAuthSessionRepository
{
    Task CreateAsync(
        ApiSession session,
        ApiRefreshToken token,
        CancellationToken ct);

    Task<ApiSession?> FindSessionAsync(
        Guid id,
        CancellationToken ct);

    Task<ApiRefreshToken?> RotateAsync(
        string hash,
        string replacementHash,
        DateTime now,
        TimeSpan lifetime,
        CancellationToken ct);

    Task RevokeAsync(
        Guid sessionId,
        string userId,
        DateTime now,
        CancellationToken ct);

    Task PurgeExpiredAsync(
        DateTime cutoff,
        CancellationToken ct);
}

/// <summary>Persists revocable JWT sessions and one-time-use refresh tokens.</summary>
public sealed class AuthSessionRepository : IAuthSessionRepository
{
    private readonly ApplicationDbContext _db;

    public AuthSessionRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    // Saves the server-side session and its hashed refresh token as one unit.
    public async Task CreateAsync(ApiSession session, ApiRefreshToken token, CancellationToken ct)
    {
        _db.ApiSessions.Add(session);
        _db.ApiRefreshTokens.Add(token);

        await _db.SaveChangesAsync(ct);
    }

    // Reads session state without tracking because validation does not modify the entity.
    public Task<ApiSession?> FindSessionAsync(Guid id, CancellationToken ct)
    {
        return _db.ApiSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == id, ct);
    }

    // Consumes one token and creates its replacement while detecting replay attempts.
    public async Task<ApiRefreshToken?> RotateAsync(
        string hash,
        string replacementHash,
        DateTime now,
        TimeSpan lifetime,
        CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // Step 1: load the token together with its session.
        var token = await _db.ApiRefreshTokens
            .AsNoTracking()
            .Include(t => t.Session)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (token is null)
        {
            await tx.CommitAsync(ct);

            return null;
        }

        var session = token.Session;

        // Step 2: reject if the session is revoked or expired.
        if (session.RevokedAtUtc is not null || session.ExpiresAtUtc <= now)
        {
            await tx.CommitAsync(ct);

            return null;
        }

        // Step 3: reject (and revoke the session) if this token was already used.
        if (token.ConsumedAtUtc is not null)
        {
            // Reuse indicates a copied token (or concurrent refresh): revoke the whole family.
            await _db.ApiSessions
                .Where(s => s.Id == session.Id && s.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now), ct);

            await tx.CommitAsync(ct);

            return null;
        }

        // Step 4: reject if the token itself has expired.
        if (token.ExpiresAtUtc <= now)
        {
            await tx.CommitAsync(ct);

            return null;
        }

        // Step 5: atomically mark the token consumed so concurrent refreshes cannot both succeed.
        var consumed = await _db.ApiRefreshTokens
            .Where(t => t.Id == token.Id && t.ConsumedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAtUtc, (DateTime?)now), ct);

        if (consumed != 1)
        {
            await _db.ApiSessions
                .Where(s => s.Id == session.Id && s.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now), ct);

            await tx.CommitAsync(ct);

            return null;
        }

        // Step 6: create the replacement refresh token.
        var replacement = new ApiRefreshToken
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            TokenHash = replacementHash,
            CreatedAtUtc = now,
            ExpiresAtUtc = new[]
            {
                now.Add(lifetime),
                session.ExpiresAtUtc
            }.Min()
        };

        _db.ApiRefreshTokens.Add(replacement);

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return replacement;
    }

    // Revokes only the requested session after confirming that it belongs to the caller.
    public async Task RevokeAsync(Guid sessionId, string userId, DateTime now, CancellationToken ct)
    {
        await _db.ApiSessions
            .Where(s => s.Id == sessionId && s.UserId == userId && s.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, (DateTime?)now), ct);
    }

    // Deletes expired sessions; refresh tokens cascade-delete with their parent sessions.
    public Task PurgeExpiredAsync(DateTime cutoff, CancellationToken ct)
    {
        return _db.ApiSessions
            .Where(s => s.ExpiresAtUtc < cutoff)
            .ExecuteDeleteAsync(ct);
    }
}
