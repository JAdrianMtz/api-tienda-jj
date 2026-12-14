namespace Core.Results;

public record ServiceOperationResult<TResult, TValue>(
    TResult Result,
    TValue? Value
)
    where TResult : Enum;
