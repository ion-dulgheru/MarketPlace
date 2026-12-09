using App.Domain.Common;

namespace App.Domain.Entities;

public class MfaRecoveryCode : BaseEntity
{
    public long UserId { get; private set; }
    public string CodeHash { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UsedAt { get; private set; }

    public bool IsUsed => UsedAt is not null;

    protected MfaRecoveryCode() { }

    private MfaRecoveryCode(long userId, string codeHash, DateTime createdAt)
    {
        UserId = userId;
        CodeHash = codeHash;
        CreatedAt = createdAt;
    }

    public static MfaRecoveryCode Create(long userId, string codeHash, DateTime createdAt) =>
        new(userId, codeHash, createdAt);

    public bool TryUse(DateTime now)
    {
        if (UsedAt is not null)
        {
            return false;
        }

        UsedAt = now;
        return true;
    }
}
