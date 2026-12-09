using App.Application.Abstractions.Messaging;

namespace App.Application.UseCases.Users.UpdateProfile;

public record UpdateProfileCommand(
    Guid UserUuid,
    string FirstName,
    string LastName,
    DateTime? DateOfBirth,
    string? PhoneNumber) : ICommand;
