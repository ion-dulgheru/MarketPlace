using App.Application.Abstractions.Interfaces;
using App.Application.Abstractions.Messaging;
using App.Domain.Enums;
using App.Domain.Repositories;
using App.Domain.Shared;

namespace App.Application.UseCases.Users.Mfa.EnableMfa;

public class EnableMfaCommandHandler(
    IUserRepository userRepository,
    MfaCodeVerifier codeVerifier,
    RecoveryCodeIssuer recoveryCodeIssuer,
    ISecurityAuditLogger auditLogger,
    IUnitOfWork unitOfWork) : ICommandHandler<EnableMfaCommand, EnableMfaResponse>
{
    public async Task<Result<EnableMfaResponse>> Handle(EnableMfaCommand request, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByUuidAsync(request.UserId, cancellationToken);

        if (user is null)
        {
            return Result.Failure<EnableMfaResponse>(MfaErrors.UserNotFound);
        }

        if (user.TwoFactorEnabled)
        {
            return Result.Failure<EnableMfaResponse>(MfaErrors.AlreadyEnabled);
        }

        var verification = codeVerifier.Verify(user, request.Code);

        if (verification.IsFailure)
        {
            return Result.Failure<EnableMfaResponse>(verification.Error);
        }

        user.EnableMfa(verification.Value);
        var recoveryCodes = await recoveryCodeIssuer.IssueFreshCodesAsync(user.Id, DateTime.UtcNow, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await auditLogger.LogAsync(
            SecurityEventType.MfaEnabled, true, user.Guid, user.Email, ct: cancellationToken);

        return Result.Success(new EnableMfaResponse(recoveryCodes));
    }
}
