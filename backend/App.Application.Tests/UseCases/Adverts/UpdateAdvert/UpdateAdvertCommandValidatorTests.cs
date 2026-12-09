using App.Application.UseCases.Adverts.UpdateAdvert;
using App.Contracts.Requests.Adverts;
using FluentValidation.TestHelper;

namespace App.Application.Tests.UseCases.Adverts.UpdateAdvert;

public class UpdateAdvertCommandValidatorTests
{
    private readonly UpdateAdvertCommandValidator _validator = new();

    private static UpdateAdvertCommand Command(string? apartmentNumber = null, string? apartmentBlock = null) =>
        new(Guid.NewGuid(),
            new UpdateAdvertRequest(null, null, null, null, null, null, null,
                ApartmentNumber: apartmentNumber, ApartmentBlock: apartmentBlock),
            Guid.NewGuid());

    [Fact]
    public void Validate_WhenApartmentBlockIsLongerThan50_ShouldHaveValidationError()
    {
        var result = _validator.TestValidate(Command(apartmentBlock: new string('B', 51)));

        result.ShouldHaveValidationErrorFor(x => x.Request.ApartmentBlock);
    }

    [Fact]
    public void Validate_WhenApartmentNumberIsLongerThan50_ShouldHaveValidationError()
    {
        var result = _validator.TestValidate(Command(apartmentNumber: new string('1', 51)));

        result.ShouldHaveValidationErrorFor(x => x.Request.ApartmentNumber);
    }

    [Fact]
    public void Validate_WhenApartmentFieldsAreWithinLimit_ShouldPass()
    {
        var result = _validator.TestValidate(Command("12A", "scara 2"));

        result.ShouldNotHaveAnyValidationErrors();
    }
}
