using App.Application.Abstractions.Interfaces;
using App.Application.Abstractions.JWT;
using App.Application.Abstractions.Messaging;
using App.Domain.Enums;
using App.Domain.Repositories;
using App.Domain.Shared;

namespace App.Application.UseCases.Users.RefreshToken;

public class RefreshTokenCommandHandler(
    IUserSessionRepository userSessionRepository,
    IUserRepository userRepository,
    IJwtTokenGenerator jwtTokenGenerator,
    IRefreshTokenGenerator refreshTokenGenerator,
    ISecurityAuditLogger auditLogger,
    IUnitOfWork unitOfWork)
    : ICommandHandler<RefreshTokenCommand, RefreshTokenResponse>
{
    private static readonly Error InvalidRefreshToken =
        Error.Unauthorized("Auth.InvalidRefreshToken", "Invalid or expired refresh token.");

    private const int RefreshTokenExpiryDays = 30;

    public async Task<Result<RefreshTokenResponse>> Handle(RefreshTokenCommand command, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var incomingHash = refreshTokenGenerator.Hash(command.RefreshToken);

        var session = await userSessionRepository.GetByRefreshTokenHashAsync(incomingHash, ct);

        if (session is null)
        {
            await auditLogger.LogAsync(
                SecurityEventType.RefreshFailed,
                success: false,
                details: "Session invalid or expired.",
                ct: ct);

            return Result.Failure<RefreshTokenResponse>(InvalidRefreshToken);
        }

        if (session.Redeemed)
        {
            var activeSessions = await userSessionRepository.GetActiveByUserIdAsync(session.UserId, ct);
            var revokedCount = 0;

            if (activeSessions is { Count: > 0 })
            {
                foreach (var activeSession in activeSessions)
                {
                    activeSession.Redeem();
                    revokedCount++;
                }

                await unitOfWork.SaveChangesAsync(ct);
            }

            var compromisedUser = await userRepository.GetByIdAsync(session.UserId, ct);
            await auditLogger.LogAsync(
                SecurityEventType.RefreshTokenReuseDetected,
                success: false,
                userId: compromisedUser?.Guid,
                email: compromisedUser?.Email,
                details: $"Redeemed refresh token replayed; revoked {revokedCount} active session(s).",
                ct: ct);

            return Result.Failure<RefreshTokenResponse>(InvalidRefreshToken);
        }

        if (!session.IsValid(now))
        {
            await auditLogger.LogAsync(
                SecurityEventType.RefreshFailed,
                success: false,
                details: "Session invalid or expired.",
                ct: ct);

            return Result.Failure<RefreshTokenResponse>(InvalidRefreshToken);
        }

        var user = await userRepository.GetByIdAsync(session.UserId, ct);

        if (user is null)
        {
            await auditLogger.LogAsync(
                SecurityEventType.RefreshFailed,
                success: false,
                details: "User not found for session.",
                ct: ct);

            return Result.Failure<RefreshTokenResponse>(InvalidRefreshToken);
        }

        session.Redeem();

        var (accessToken, jwtId) = jwtTokenGenerator.GenerateToken(user);

        var newRefreshToken = refreshTokenGenerator.GenerateToken();
        var newRefreshTokenHash = refreshTokenGenerator.Hash(newRefreshToken);

        var newSession = Domain.Entities.UserSession.Create(
            user.Id,
            newRefreshTokenHash,
            jwtId,
            now.AddDays(RefreshTokenExpiryDays));

        await userSessionRepository.AddAsync(newSession, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new RefreshTokenResponse(accessToken, newRefreshToken));
    }
}