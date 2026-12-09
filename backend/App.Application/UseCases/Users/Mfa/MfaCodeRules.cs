using FluentValidation;

namespace App.Application.UseCases.Users.Mfa;

internal static class MfaCodeRules
{
    // [0-9], not \d: \d also matches non-ASCII digits. \z, not $: $ allows a trailing newline.
    public static IRuleBuilderOptions<T, string> MfaCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Code is required.")
            .Matches(@"^[0-9]{6}\z").WithMessage("Code must have 6 digits.");

    public static IRuleBuilderOptions<T, string> MfaCodeOrRecoveryCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Code is required.")
            .MaximumLength(24).WithMessage("Invalid verification code format.")
            .Must(IsValidTotpOrRecoveryFormat).WithMessage("Enter a 6-digit code or an 8-character recovery code.");

    public static bool IsTotpFormat(string code) =>
        code.Length == 6 && code.All(char.IsAsciiDigit);

    private static bool IsValidTotpOrRecoveryFormat(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        if (IsTotpFormat(code))
        {
            return true;
        }

        var normalized = string.Concat(code.Where(c => c != '-' && c != ' '));
        return normalized.Length == 8 && normalized.All(char.IsAsciiLetterOrDigit);
    }
}
