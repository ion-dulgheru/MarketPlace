using App.Application.UseCases.Users.UpdateProfile;
using App.Domain.Entities;
using App.Domain.Repositories;
using App.Domain.Shared;
using Moq;

namespace App.Application.Tests.UseCases.Users.UpdateProfile;

public class UpdateProfileCommandHandlerTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private UpdateProfileCommandHandler Handler() => new(_users.Object, _unitOfWork.Object);

    [Fact]
    public async Task Handle_WhenUserExists_ShouldUpdateTrimmedDetailsAndSave()
    {
        var user = User.Create("ion@example.com", "hash");
        var details = UserDetails.Create(user.Id, "Old", "Name");
        _users.Setup(x => x.GetByUuidAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _users.Setup(x => x.GetDetailsByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(details);

        var result = await Handler().Handle(
            new UpdateProfileCommand(Guid.NewGuid(), "Ion ", "Popescu ", null, "  "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Ion", details.FirstName);
        Assert.Equal("Popescu", details.LastName);
        Assert.Null(details.PhoneNumber);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenUserDoesNotExist_ShouldReturnNotFound()
    {
        _users.Setup(x => x.GetByUuidAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var result = await Handler().Handle(
            new UpdateProfileCommand(Guid.NewGuid(), "Ion", "Popescu", null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenDetailsDoNotExist_ShouldReturnNotFound()
    {
        var user = User.Create("ion@example.com", "hash");
        _users.Setup(x => x.GetByUuidAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _users.Setup(x => x.GetDetailsByUserIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync((UserDetails?)null);

        var result = await Handler().Handle(
            new UpdateProfileCommand(Guid.NewGuid(), "Ion", "Popescu", null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }
}
