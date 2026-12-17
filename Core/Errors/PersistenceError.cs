namespace Core.Errors;

public enum PersistenceError
{
    UniqueConstraintViolation,
    ConcurrencyConflict,
    DatabaseError
}
