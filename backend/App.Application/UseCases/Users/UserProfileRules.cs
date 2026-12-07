using FluentValidation;

namespace App.Application.UseCases.Users;

/// <summary>
/// Validation rules for the profile fields, shared by registration and profile update
/// so both paths accept exactly the same values.
/// </summary>
public static class UserProfileRules
{
    public const int NameMaxLength = 100;
    public const int PhoneMaxLength = 30;
    public static readonly DateTime MinDateOfBirth = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // Letters in any script (Romanian ș/ț, Cyrillic, ...), combining marks, spaces, apostrophes,
    // hyphens and dots. No digits and no markup such as < > " =.
    private const string NamePattern = @"^[\p{L}\p{M}][\p{L}\p{M} '’.\-]*$";

    // Optional leading +, then digits with spaces, brackets or hyphens; 6 to 30 characters.
    private const string PhonePattern = @"^\+?[0-9][0-9 ()\-]{5,29}$";

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule, string field) =>
        rule
            .NotEmpty().WithMessage($"{field} is required.")
            .MaximumLength(NameMaxLength).WithMessage($"{field} must not exceed {NameMaxLength} characters.")
            .Matches(NamePattern).WithMessage($"{field} may contain only letters, spaces, apostrophes, hyphens and dots.");

    public static IRuleBuilderOptions<T, string?> PhoneNumber<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .MaximumLength(PhoneMaxLength).WithMessage($"Phone number must not exceed {PhoneMaxLength} characters.")
            .Matches(PhonePattern).WithMessage("Phone number may contain only digits, spaces, brackets, hyphens and a leading +.");

    public static IRuleBuilderOptions<T, DateTime?> DateOfBirth<T>(this IRuleBuilder<T, DateTime?> rule) =>
        rule
            .LessThan(_ => DateTime.UtcNow).WithMessage("Date of birth must be in the past.")
            .GreaterThanOrEqualTo(MinDateOfBirth).WithMessage("Date of birth must be on or after 1900-01-01.");
}
