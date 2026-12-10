using Core.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Core.Interfaces;

public interface IUserRepository : IGenericRepository<User>
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken, bool noTracking = true);
}
