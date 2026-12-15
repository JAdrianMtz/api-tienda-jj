using System.Diagnostics.CodeAnalysis;

namespace Core.Results;

/// <summary>
/// Representa el resultado de una operación de servicio que devuelve un valor en caso de éxito
/// o un enum de error en caso de fallo.
/// </summary>
public abstract record OperationResult<TError, TValue>
    where TError : struct, Enum
    where TValue : notnull
{
    private OperationResult() { }

    public sealed record Success(TValue Value) : OperationResult<TError, TValue>;
    public sealed record Failure(TError Error) : OperationResult<TError, TValue>;

    public bool IsSuccess => this is Success;
    public bool IsFailure => this is Failure;

    public TResult Match<TResult>(
        Func<TValue, TResult> onSuccess,
        Func<TError, TResult> onFailure) => this switch
    {
        Success s => onSuccess(s.Value),
        Failure f => onFailure(f.Error),
        _ => throw new InvalidOperationException("Estado no soportado.")
    };

    public bool TryGetValue([NotNullWhen(true)] out TValue? value)
    {
        if (this is Success s)
        {
            value = s.Value;
            return true;
        }

        value = default;
        return false;
    }

    public bool TryGetError(out TError error)
    {
        if (this is Failure f)
        {
            error = f.Error;
            return true;
        }

        error = default;
        return false;
    }

    public static implicit operator OperationResult<TError, TValue>(TValue value)
        => new Success(value);

    public static implicit operator OperationResult<TError, TValue>(TError error)
        => new Failure(error);
}

/// <summary>
/// Representa el resultado de una operación de servicio que no devuelve ningún valor en caso de éxito,
/// o devuelve un enum de error en caso de fallo.
/// </summary>
public abstract record OperationResult<TError>
    where TError : struct, Enum
{
    private static readonly Success _successInstance = new();

    private OperationResult() { }

    public sealed record Success : OperationResult<TError>;
    public sealed record Failure(TError Error) : OperationResult<TError>;

    public static OperationResult<TError> Ok() => _successInstance;

    public bool IsSuccess => this is Success;
    public bool IsFailure => this is Failure;

    public TResult Match<TResult>(
        Func<TResult> onSuccess,
        Func<TError, TResult> onFailure) => this switch
    {
        Success => onSuccess(),
        Failure f => onFailure(f.Error),
        _ => throw new InvalidOperationException("Estado no soportado.")
    };

    public bool TryGetError(out TError error)
    {
        if (this is Failure f)
        {
            error = f.Error;
            return true;
        }

        error = default;
        return false;
    }

    public static implicit operator OperationResult<TError>(TError error)
        => new Failure(error);
}
