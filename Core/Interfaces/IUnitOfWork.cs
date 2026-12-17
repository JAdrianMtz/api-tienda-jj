using Core.Errors;
using Core.Results;

namespace Core.Interfaces;

public interface IUnitOfWork
{
    IBrandRepository Brands { get; }
    ICategoryRepository Categories { get; }
    IProductRepository Products { get; }
    IUserRepository Users { get; }
    IRoleRepository Roles { get; }
    IRefreshTokenRepository RefreshTokens { get; }
    Task<OperationResult<PersistenceError, int>> SaveAsync(
        CancellationToken cancellationToken);
}
