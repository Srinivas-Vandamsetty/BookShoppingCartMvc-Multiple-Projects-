using System.Buffers.Binary;
using System.Security.Cryptography;

namespace BookShoppingCart.Business.Services;

// Uses PBKDF2 for new passwords and supports existing Identity hashes during the POC transition.
public sealed class PasswordHashService
{
    private const int Iterations = 210_000;
    private const int SaltLength = 16;
    private const int KeyLength = 32;
    private const string Prefix = "$bsc-v1$";

    // Creates a salted, application-owned PBKDF2 password hash for new or upgraded accounts.
    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        // A unique random salt prevents identical passwords from producing identical hashes.
        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        var key = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA512,
            KeyLength);

        return $"{Prefix}{Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    // Verifies either the current format or an existing legacy Identity password hash.
    public bool VerifyPassword(string? passwordHash, string password)
    {
        if (string.IsNullOrEmpty(passwordHash) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        if (passwordHash.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return VerifyCurrent(passwordHash, password);
        }

        return VerifyLegacyIdentity(passwordHash, password);
    }

    // Parses and verifies the application's versioned password-hash format.
    private static bool VerifyCurrent(string hash, string password)
    {
        var parts = hash.Split('$', StringSplitOptions.None);

        if (parts.Length != 5 ||
            !int.TryParse(parts[2], out var iterations) ||
            iterations < 100_000)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[3]);
            var expected = Convert.FromBase64String(parts[4]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA512,
                expected.Length);

            // Constant-time comparison prevents password-hash timing leaks.
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // Supports existing Identity hashes during the staged move to custom JWT authentication.
    private static bool VerifyLegacyIdentity(string hash, string password)
    {
        try
        {
            var decoded = Convert.FromBase64String(hash);

            if (decoded.Length < 1)
            {
                return false;
            }

            if (decoded[0] == 0x00 && decoded.Length == 49)
            {
                return VerifyPbkdf2(
                    password,
                    decoded.AsSpan(1, 16),
                    decoded.AsSpan(17),
                    1_000,
                    HashAlgorithmName.SHA1);
            }

            if (decoded[0] == 0x01)
            {
                return VerifyIdentityV3(password, decoded);
            }

            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // Parses the version 3 ASP.NET Identity binary password-hash structure.
    private static bool VerifyIdentityV3(string password, byte[] decoded)
    {
        if (decoded.Length < 13)
        {
            return false;
        }

        var prf = BinaryPrimitives.ReadUInt32BigEndian(decoded.AsSpan(1, 4));
        var iterations = BinaryPrimitives.ReadInt32BigEndian(decoded.AsSpan(5, 4));
        var saltLength = BinaryPrimitives.ReadInt32BigEndian(decoded.AsSpan(9, 4));

        if (iterations < 1_000 || saltLength < 16 || decoded.Length <= 13 + saltLength)
        {
            return false;
        }

        var algorithm = GetAlgorithm(prf);

        if (algorithm == default)
        {
            return false;
        }

        return VerifyPbkdf2(
            password,
            decoded.AsSpan(13, saltLength),
            decoded.AsSpan(13 + saltLength),
            iterations,
            algorithm);
    }

    // Maps the legacy Identity PRF identifier to the matching .NET hash algorithm.
    private static HashAlgorithmName GetAlgorithm(uint prf)
    {
        return prf switch
        {
            0 => HashAlgorithmName.SHA1,
            1 => HashAlgorithmName.SHA256,
            2 => HashAlgorithmName.SHA512,
            _ => default
        };
    }

    // Recomputes a PBKDF2 key and compares it without exposing timing differences.
    private static bool VerifyPbkdf2(string password, ReadOnlySpan<byte> salt, ReadOnlySpan<byte> expected, int iterations, HashAlgorithmName algorithm)
    {
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, algorithm, expected.Length);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
