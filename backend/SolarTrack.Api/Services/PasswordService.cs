using Isopoh.Cryptography.Argon2;

namespace SolarTrack.Api.Services;

public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string passwordHash, string password);
}

/// <summary>Passwords are hashed with Argon2id (salted, memory-hard).</summary>
public class PasswordService : IPasswordService
{
    public string Hash(string password) => Argon2.Hash(password);

    public bool Verify(string passwordHash, string password)
    {
        // '!pending' (from seed.sql) and any other non-Argon2 value never matches.
        if (string.IsNullOrEmpty(passwordHash) || !passwordHash.StartsWith("$argon2")) return false;

        try
        {
            return Argon2.Verify(passwordHash, password);
        }
        catch
        {
            return false;
        }
    }
}
