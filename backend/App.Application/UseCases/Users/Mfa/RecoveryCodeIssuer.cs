using App.Application.Abstractions.Mfa;
using App.Domain.Entities;
using App.Domain.Repositories;

namespace App.Application.UseCases.Users.Mfa;

/// <summary>
/// Replaces any previous recovery codes for a user with a fresh set of 10 single-use codes,
/// persisting only their hashes while returning the plaintext codes once to display to the user.
/// </summary>
public class RecoveryCodeIssuer(
    IMfaRecoveryCodeRepository recoveryCodeRepository,
    IRecoveryCodeService recoveryCodeService)
{
    public const int DefaultCodeCount = 10;

    public async Task<IReadOnlyList<string>> IssueFreshCodesAsync(long userId, DateTime now, CancellationToken ct)
    {
        await recoveryCodeRepository.DeleteByUserIdAsync(userId, ct);

        var plaintextCodes = recoveryCodeService.GenerateCodes(DefaultCodeCount);
        var entities = plaintextCodes
            .Select(code => MfaRecoveryCode.Create(userId, recoveryCodeService.Hash(code), now))
            .ToList();

        await recoveryCodeRepository.AddRangeAsync(entities, ct);
        return plaintextCodes;
    }
}
