using BookShoppingCart.Data.Data;
using BookShoppingCart.Models.Models;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;

namespace BookShoppingCart.Data.Repositories;

/// <summary>
/// Defines legacy user-store access required by custom JWT authentication.
/// </summary>
public interface IAuthenticationUserRepository
{
    Task<AuthenticationUser?> FindByIdentifierAsync(
        string identifier,
        CancellationToken ct);

    Task<AuthenticationUser?> FindByIdAsync(
        string userId,
        CancellationToken ct);

    Task RecordFailedSignInAsync(
        string userId,
        DateTimeOffset lockoutEnd,
        CancellationToken ct);

    Task ResetFailedSignInAsync(
        string userId,
        CancellationToken ct);

    Task UpdatePhoneNumberAsync(
        string userId,
        string? phoneNumber,
        CancellationToken ct);
}

// Compatibility store for the existing AspNetUsers/AspNetRoles schema.
// The JWT flow uses this repository rather than UserManager, SignInManager, or IdentityUser.
/// <summary>Reads and updates legacy user-table data for the custom JWT authentication flow.</summary>
public sealed class AuthenticationUserRepository : IAuthenticationUserRepository
{
    private readonly ApplicationDbContext _db;

    // Replaces the primary constructor with a normal constructor and an explicit field.
    public AuthenticationUserRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    // Finds a user by email or username, depending on the shape of the identifier.
    public Task<AuthenticationUser?> FindByIdentifierAsync(string identifier, CancellationToken ct)
    {
        var normalized = identifier.Trim().ToUpperInvariant();

        // Treat email-shaped identifiers as email-only lookups to avoid cross-field duplicate matches.
        if (identifier.Contains('@'))
        {
            return FindAsync(user => user.NormalizedEmail == normalized, ct);
        }

        return FindAsync(user => user.NormalizedUserName == normalized, ct);
    }

    // Finds a user by id.
    public Task<AuthenticationUser?> FindByIdAsync(string userId, CancellationToken ct)
    {
        return FindAsync(user => user.Id == userId, ct);
    }

    // Atomically increments failures and applies lockout after the configured threshold.
    public Task RecordFailedSignInAsync(string userId, DateTimeOffset lockoutEnd, CancellationToken ct)
    {
        var updateTask = _db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        user => user.LockoutEnd,
                        user => user.AccessFailedCount >= 4 ? lockoutEnd : user.LockoutEnd)
                    .SetProperty(
                        user => user.AccessFailedCount,
                        user => user.AccessFailedCount + 1),
                ct);

        return EnsureUserUpdatedAsync(updateTask);
    }

    // Clears failed-login attempts after successful credential verification.
    public Task ResetFailedSignInAsync(string userId, CancellationToken ct)
    {
        var updateTask = _db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(user => user.AccessFailedCount, 0),
                ct);

        return EnsureUserUpdatedAsync(updateTask);
    }

    // Updates a phone number and resets its confirmation state.
    public Task UpdatePhoneNumberAsync(string userId, string? phoneNumber, CancellationToken ct)
    {
        var updateTask = _db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(user => user.PhoneNumber, phoneNumber)
                    .SetProperty(user => user.PhoneNumberConfirmed, false),
                ct);

        return EnsureUserUpdatedAsync(updateTask);
    }

    // Converts a silent ExecuteUpdate no-op into a clear not-found result.
    private static async Task EnsureUserUpdatedAsync(Task<int> updateTask)
    {
        var updatedRows = await updateTask;

        if (updatedRows != 1)
        {
            throw new KeyNotFoundException("User not found.");
        }
    }

    // Projects the required legacy user fields and current roles into the custom authentication model.
    private async Task<AuthenticationUser?> FindAsync(
        Expression<Func<IdentityUser, bool>> predicate,
        CancellationToken ct)
    {
        // Step 1: load the user row (read-only).
        var legacyUser = await _db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(predicate, ct);

        if (legacyUser is null)
        {
            return null;
        }

        // Step 2: load the role names of this user.
        var roles = await (
                from userRole in _db.UserRoles
                join role in _db.Roles on userRole.RoleId equals role.Id
                where userRole.UserId == legacyUser.Id
                select role.Name!)
            .ToArrayAsync(ct);

        // Step 3: map the legacy row into the custom authentication model.
        return new AuthenticationUser
        {
            Id = legacyUser.Id,
            UserName = legacyUser.UserName ?? "",
            Email = legacyUser.Email ?? "",
            PhoneNumber = legacyUser.PhoneNumber,
            PasswordHash = legacyUser.PasswordHash,
            SecurityStamp = legacyUser.SecurityStamp ?? "",
            EmailConfirmed = legacyUser.EmailConfirmed,
            TwoFactorEnabled = legacyUser.TwoFactorEnabled,
            LockoutEnabled = legacyUser.LockoutEnabled,
            LockoutEnd = legacyUser.LockoutEnd,
            AccessFailedCount = legacyUser.AccessFailedCount,
            Roles = roles
        };
    }
}
