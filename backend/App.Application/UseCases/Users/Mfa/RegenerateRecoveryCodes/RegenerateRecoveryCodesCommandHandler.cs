using App.Application.Abstractions.Interfaces;
using App.Application.Abstractions.Messaging;
using App.Application.UseCases.Users.Mfa.EnableMfa;
using App.Domain.Enums;
using App.Domain.Repositories;
using App.Domain.Shared;

namespace App.Application.UseCases.Users.Mfa.RegenerateRecoveryCodes;

public class RegenerateRecoveryCodesCommandHandler(
    IUserRepository userRepository,
    RecoveryCodeIssuer recoveryCodeIssuer,
    MfaFailureRecorder failureRecorder,
    ISecurityAuditLogger auditLogger,
    IUnitOfWork unitOfWork) : ICommandHandler<RegenerateRecoveryCodesCommand, EnableMfaResponse>
{
    public async Task<Result<EnableMfaResponse>> Handle(
        RegenerateRecoveryCodesCommand request,
        CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByUuidAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<EnableMfaResponse>(MfaErrors.UserNotFound);
        }

        if (!user.TwoFactorEnabled)
        {
            return Result.Failure<EnableMfaResponse>(MfaErrors.NotEnabled);
        }

        var now = DateTime.UtcNow;
        if (user.IsLockedOut(now))
        {
            return Result.Failure<EnableMfaResponse>(MfaErrors.AccountLocked);
        }

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
        {
            await failureRecorder.RecordAsync(user, now, "recovery-codes", cancellationToken);
            return Result.Failure<EnableMfaResponse>(MfaErrors.InvalidPassword);
        }

        var codes = await recoveryCodeIssuer.IssueFreshCodesAsync(user.Id, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync(
            SecurityEventType.MfaRecoveryCodesRegenerated,
            true,
            user.Guid,
            user.Email,
            "Regenerated 10 MFA recovery codes",
            cancellationToken);

        return Result.Success(new EnableMfaResponse(codes));
    }
}
