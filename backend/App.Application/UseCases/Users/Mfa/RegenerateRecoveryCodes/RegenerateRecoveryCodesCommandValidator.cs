using FluentValidation;

namespace App.Application.UseCases.Users.Mfa.RegenerateRecoveryCodes;

public class RegenerateRecoveryCodesCommandValidator : AbstractValidator<RegenerateRecoveryCodesCommand>
{
    public RegenerateRecoveryCodesCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Password is required.");
    }
}
