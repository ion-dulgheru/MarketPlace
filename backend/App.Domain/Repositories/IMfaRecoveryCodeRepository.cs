using App.Domain.Entities;

namespace App.Domain.Repositories;

public interface IMfaRecoveryCodeRepository
{
    Task AddRangeAsync(IEnumerable<MfaRecoveryCode> codes, CancellationToken ct);
    Task<MfaRecoveryCode?> FindUnusedByHashAsync(long userId, string codeHash, CancellationToken ct);
    Task<int> CountUnusedByUserIdAsync(long userId, CancellationToken ct);
    Task DeleteByUserIdAsync(long userId, CancellationToken ct);
}
