using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Vyracare.Auth.Features.Auth.Shared.Ports;

namespace Vyracare.Auth.Infrastructure.Security;

/// <summary>Writes salted PBKDF2 hashes and accepts existing SHA-256 credentials.</summary>
public sealed class AdaptivePasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<object> _hasher = new();
    private readonly Sha256PasswordHasher _legacy = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(storedHash)) return false;
        try
        {
            var bytes = Convert.FromBase64String(storedHash);
            if (bytes.Length == 32)
                return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(_legacy.Hash(password)), bytes);
            return _hasher.VerifyHashedPassword(null!, storedHash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException) { return false; }
    }
}
