using App.Application.Abstractions.Messaging;
using App.Application.UseCases.Users.Mfa.EnableMfa;

namespace App.Application.UseCases.Users.Mfa.RegenerateRecoveryCodes;

public record RegenerateRecoveryCodesCommand(Guid UserId, string CurrentPassword) : ICommand<EnableMfaResponse>;
