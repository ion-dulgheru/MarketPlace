using App.Application.UseCases.Users.Register;
using App.Application.UseCases.Users.UpdateProfile;
using FluentValidation.TestHelper;

namespace App.Application.Tests.UseCases.Users.UpdateProfile;

public class UpdateProfileCommandValidatorTests
{
    private readonly UpdateProfileCommandValidator _validator = new();

    private static UpdateProfileCommand Command(
        string firstName = "Ion",
        string lastName = "Popescu",
        DateTime? dateOfBirth = null,
        string? phoneNumber = null) =>
        new(Guid.NewGuid(), firstName, lastName, dateOfBirth, phoneNumber);

    [Theory]
    [InlineData("Ion", "Popescu")]
    [InlineData("Ștefan", "Țurcanu")]
    [InlineData("Анна", "Иванова")]
    [InlineData("Jean-Luc", "O'Neil")]
    [InlineData("Mary Ann", "St. John")]
    public void Validate_WhenNamesAreReal_ShouldPass(string firstName, string lastName)
    {
        var result = _validator.TestValidate(Command(firstName, lastName, new DateTime(1990, 5, 1), "+373 69 123-456"));

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("<script>")]
    [InlineData("Ion1")]
    [InlineData("-Ion")]
    [InlineData(" Ion")]
    public void Validate_WhenFirstNameIsInvalid_ShouldFail(string firstName)
    {
        var result = _validator.TestValidate(Command(firstName: firstName));

        result.ShouldHaveValidationErrorFor(x => x.FirstName);
    }

    [Fact]
    public void Validate_WhenNameIsTooLong_ShouldFail()
    {
        var result = _validator.TestValidate(Command(lastName: new string('A', 101)));

        result.ShouldHaveValidationErrorFor(x => x.LastName)
            .WithErrorMessage("Last name must not exceed 100 characters.");
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("call me")]
    [InlineData("+373<b>")]
    [InlineData("++37369123456")]
    public void Validate_WhenPhoneIsInvalid_ShouldFail(string phone)
    {
        var result = _validator.TestValidate(Command(phoneNumber: phone));

        result.ShouldHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WhenPhoneIsMissing_ShouldPass(string? phone)
    {
        var result = _validator.TestValidate(Command(phoneNumber: phone));

        result.ShouldNotHaveValidationErrorFor(x => x.PhoneNumber);
    }

    [Fact]
    public void Validate_WhenDateOfBirthIsBefore1900_ShouldFail()
    {
        var result = _validator.TestValidate(Command(dateOfBirth: new DateTime(1800, 1, 1)));

        result.ShouldHaveValidationErrorFor(x => x.DateOfBirth);
    }

    [Fact]
    public void Validate_WhenDateOfBirthIsInTheFuture_ShouldFail()
    {
        var result = _validator.TestValidate(Command(dateOfBirth: DateTime.UtcNow.AddDays(1)));

        result.ShouldHaveValidationErrorFor(x => x.DateOfBirth);
    }

    [Fact]
    public void RegisterValidator_ShouldRejectMarkupInNames_SameAsProfileUpdate()
    {
        var command = new RegisterUserCommand(
            "ion@example.com", "Password123!", "<img src=x>", "Popescu", null, null, "captcha");

        var result = new RegisterUserCommandValidator().TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.FirstName);
    }
}
