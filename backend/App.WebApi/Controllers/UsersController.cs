using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using App.Domain.Repositories;
using App.Contracts.Requests.Users;
using App.Application.UseCases.Users.ChangePassword;

namespace App.WebApi.Controllers;

[Authorize]
[Route("api/users")]
public class UsersController(
    IUserRepository userRepository,
    IMfaRecoveryCodeRepository mfaRecoveryCodeRepository,
    IUnitOfWork unitOfWork,
    ISender sender) : BaseController
{
    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken ct = default)
    {
        var user = await userRepository.GetByUuidAsync(UserUuid, ct);
        if (user is null)
        {
            return NotFound();
        }

        var details = await userRepository.GetDetailsByUserIdAsync(user.Id, ct);
        var recoveryCodesRemaining = user.TwoFactorEnabled
            ? await mfaRecoveryCodeRepository.CountUnusedByUserIdAsync(user.Id, ct)
            : 0;

        return Ok(new
        {
            uuid = user.Guid,
            email = user.Email,
            firstName = details?.FirstName,
            lastName = details?.LastName,
            dateOfBirth = details?.DateOfBirth,
            phoneNumber = details?.PhoneNumber,
            role = user.Role.ToString(),
            twoFactorEnabled = user.TwoFactorEnabled,
            mfaRecoveryCodesRemaining = recoveryCodesRemaining
        });
    }

    [HttpPatch("me")]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateUserRequest request,
        CancellationToken ct = default)
    {
        var user = await userRepository.GetByUuidAsync(UserUuid, ct);
        if (user is null)
        {
            return NotFound();
        }

        var details = await userRepository.GetDetailsByUserIdAsync(user.Id, ct);
        if (details is null)
        {
            return NotFound();
        }

        details.Update(request.FirstName, request.LastName, request.DateOfBirth, request.PhoneNumber);
        await userRepository.UpdateDetailsAsync(details, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPatch("me/password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken ct = default)
    {
        var result = await sender.Send(
            new ChangePasswordCommand(UserUuid, request.CurrentPassword, request.NewPassword, JwtId),
            ct);

        return result.IsFailure ? HandleFailure(result) : NoContent();
    }
}