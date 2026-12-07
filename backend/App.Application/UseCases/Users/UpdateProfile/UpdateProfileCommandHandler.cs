using App.Application.Abstractions.Messaging;
using App.Domain.Repositories;
using App.Domain.Shared;

namespace App.Application.UseCases.Users.UpdateProfile;

public class UpdateProfileCommandHandler(
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProfileCommand>
{
    private static readonly Error UserNotFound = Error.NotFound("User.NotFound", "User not found.");

    public async Task<Result> Handle(UpdateProfileCommand command, CancellationToken ct)
    {
        var user = await userRepository.GetByUuidAsync(command.UserUuid, ct);
        if (user is null)
        {
            return Result.Failure(UserNotFound);
        }

        var details = await userRepository.GetDetailsByUserIdAsync(user.Id, ct);
        if (details is null)
        {
            return Result.Failure(UserNotFound);
        }

        details.Update(
            command.FirstName.Trim(),
            command.LastName.Trim(),
            command.DateOfBirth,
            string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim());

        await userRepository.UpdateDetailsAsync(details, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
