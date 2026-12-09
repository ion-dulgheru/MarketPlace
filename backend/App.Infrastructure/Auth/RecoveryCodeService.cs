using System.Security.Cryptography;
using System.Text;
using App.Application.Abstractions.Mfa;

namespace App.Infrastructure.Auth;

public sealed class RecoveryCodeService : IRecoveryCodeService
{
    // Unambiguous uppercase alphanumeric alphabet (32 characters = 5 bits/char, 40 bits per 8-char code).
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const int CodeLength = 8;
    private const string HashDomainPrefix = "mfa-recovery:";

    public IReadOnlyList<string> GenerateCodes(int count = 10)
    {
        var codes = new string[count];
        for (var i = 0; i < count; i++)
        {
            var chars = new char[CodeLength];
            for (var j = 0; j < CodeLength; j++)
            {
                chars[j] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            }

            codes[i] = $"{new string(chars, 0, 4)}-{new string(chars, 4, 4)}";
        }

        return codes;
    }

    public string Hash(string code)
    {
        var normalized = Normalize(code);
        var bytes = Encoding.UTF8.GetBytes($"{HashDomainPrefix}{normalized}");
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static string Normalize(string code) =>
        string.Concat(code.Where(char.IsLetterOrDigit)).ToUpperInvariant();
}
