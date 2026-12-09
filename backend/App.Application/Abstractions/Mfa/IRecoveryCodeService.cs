namespace App.Application.Abstractions.Mfa;

public interface IRecoveryCodeService
{
    IReadOnlyList<string> GenerateCodes(int count = 10);
    string Hash(string code);
}
