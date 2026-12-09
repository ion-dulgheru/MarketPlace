using App.Domain.Entities;
using App.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Repositories;

public class MfaRecoveryCodeRepository(DataContext context) : IMfaRecoveryCodeRepository
{
    public async Task AddRangeAsync(IEnumerable<MfaRecoveryCode> codes, CancellationToken ct)
    {
        await context.MfaRecoveryCodes.AddRangeAsync(codes, ct);
    }

    public Task<MfaRecoveryCode?> FindUnusedByHashAsync(long userId, string codeHash, CancellationToken ct)
    {
        return context.MfaRecoveryCodes
            .FirstOrDefaultAsync(c => c.UserId == userId && c.CodeHash == codeHash && c.UsedAt == null, ct);
    }

    public Task<int> CountUnusedByUserIdAsync(long userId, CancellationToken ct)
    {
        return context.MfaRecoveryCodes
            .CountAsync(c => c.UserId == userId && c.UsedAt == null, ct);
    }

    public async Task DeleteByUserIdAsync(long userId, CancellationToken ct)
    {
        var existing = await context.MfaRecoveryCodes
            .Where(c => c.UserId == userId)
            .ToListAsync(ct);

        if (existing.Count > 0)
        {
            context.MfaRecoveryCodes.RemoveRange(existing);
        }
    }
}
