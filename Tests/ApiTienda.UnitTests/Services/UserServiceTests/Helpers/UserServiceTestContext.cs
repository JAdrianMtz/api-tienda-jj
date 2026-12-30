using Api.Services;
using Core.Entities;
using Core.Interfaces;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace ApiTienda.UnitTests.Services.UserServiceTests.Helpers;

internal class UserServiceTestContext
{
    public Mock<IUnitOfWork> UnitOfWorkMock { get; } = new();
    public Mock<IUserRepository> UserRepositoryMock { get; } = new();
    public Mock<IRoleRepository> RoleRepositoryMock { get; } = new();
    public Mock<IRefreshTokenRepository> RefreshTokenRepositoryMock { get; } = new();

    public Mock<IPasswordHasher<User>> PasswordHasherMock { get; } = new();
    public Mock<IAccessTokenService> AccessTokenServiceMock { get; } = new();
    public Mock<IRefreshTokenService> RefreshTokenServiceMock { get; } = new();
    public Mock<IRefreshTokenHasher> RefreshTokenHasherMock { get; } = new();

    public UserService UserService { get; }

    public UserServiceTestContext()
    {
        UnitOfWorkMock
            .Setup(uow => uow.Users)
            .Returns(UserRepositoryMock.Object);

        UnitOfWorkMock
            .Setup(uow => uow.Roles)
            .Returns(RoleRepositoryMock.Object);

        UnitOfWorkMock
            .Setup(uow => uow.RefreshTokens)
            .Returns(RefreshTokenRepositoryMock.Object);

        UserService = new UserService(
            UnitOfWorkMock.Object,
            PasswordHasherMock.Object,
            AccessTokenServiceMock.Object,
            RefreshTokenServiceMock.Object,
            RefreshTokenHasherMock.Object);
    }
}
