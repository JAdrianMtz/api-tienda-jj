using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Extensions;

public static class DbUpdateExceptionExtensions
{
    public static bool IsUniqueConstraintViolation(
        this DbUpdateException ex)
    {
        return ex.GetBaseException() is SqlException sqlException
            && sqlException.Number is 2601 or 2627;
    }
}
