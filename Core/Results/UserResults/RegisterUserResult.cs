namespace Core.Results.UserResults;

public enum RegisterUserResult
{
    Success,
    UsernameAlreadyExists,
    DefaultRoleNotFound,
    PersistenceError
}
