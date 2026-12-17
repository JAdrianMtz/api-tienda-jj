using Core.Errors;
using Core.Interfaces;
using Core.Results;
using Infrastructure.Data;
using Infrastructure.Extensions;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.UnitOfWork;

public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<UnitOfWork> _logger;
    private IBrandRepository _brands = null!;
    private ICategoryRepository _categories = null!;
    private IProductRepository _products = null!;
    private IUserRepository _users = null!;
    private IRoleRepository _roles = null!;
    private IRefreshTokenRepository _refreshTokens = null!;

    public UnitOfWork(ApplicationDbContext context, ILogger<UnitOfWork> logger)
    {
        _context = context;
        _logger = logger;
    }

    public IBrandRepository Brands
    {
        get
        {
            if (_brands is null)
            {
                _brands = new BrandRepository(_context);
            }
            return _brands;
        }
    }

    public ICategoryRepository Categories
    {
        get
        {
            if (_categories is null)
            {
                _categories = new CategoryRepository(_context);
            }
            return _categories;
        }
    }

    public IProductRepository Products
    {
        get
        {
            if (_products is null)
            {
                _products = new ProductRepository(_context);
            }
            return _products;
        }
    }

    public IUserRepository Users
    {
        get
        {
            if (_users is null)
            {
                _users = new UserRepository(_context);
            }
            return _users;
        }
    }

    public IRoleRepository Roles
    {
        get
        {
            if (_roles is null)
            {
                _roles = new RoleRepository(_context);
            }
            return _roles;
        }
    }

    public IRefreshTokenRepository RefreshTokens
    {
        get
        {
            if (_refreshTokens is null)
            {
                _refreshTokens = new RefreshTokenRepository(_context);
            }
            return _refreshTokens;
        }
    }

    public async Task<OperationResult<PersistenceError, int>> SaveAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var affectedRows = await _context.SaveChangesAsync(cancellationToken);
            return affectedRows;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(
                ex,
                "Se produjo un conflicto de concurrencia al guardar los cambios.");

            return PersistenceError.ConcurrencyConflict;
        }
        catch (DbUpdateException ex)
            when (ex.IsUniqueConstraintViolation())
        {
            _logger.LogWarning(
                ex,
                "Se intentó guardar un registro que viola una restricción de unicidad.");

            return PersistenceError.UniqueConstraintViolation;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(
                ex,
                "Se produjo un error de persistencia al guardar los cambios.");

            return PersistenceError.DatabaseError;
        }
    }
}
