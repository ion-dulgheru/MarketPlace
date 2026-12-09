using FluentValidation;

namespace App.Application.UseCases.Users.UpdateProfile;

public class UpdateProfileCommandValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileCommandValidator()
    {
        RuleFor(x => x.UserUuid).NotEqual(Guid.Empty);

        RuleFor(x => x.FirstName).PersonName("First name");
        RuleFor(x => x.LastName).PersonName("Last name");

        RuleFor(x => x.PhoneNumber)
            .PhoneNumber()
            .When(x => !string.IsNullOrEmpty(x.PhoneNumber));

        RuleFor(x => x.DateOfBirth)
            .DateOfBirth()
            .When(x => x.DateOfBirth is not null);
    }
}
