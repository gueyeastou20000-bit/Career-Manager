namespace Carreer_manager.Contracts.DTOs;

public sealed record OperationResult<T>(
    bool Success,
    string? ErrorCode,
    string? Message,
    T? Data)
{
    public static OperationResult<T> Ok(T data, string? message = null) => new(true, null, message, data);
    public static OperationResult<T> Fail(string code, string message) => new(false, code, message, default);
}

public sealed record OperationResult(
    bool Success,
    string? ErrorCode,
    string? Message)
{
    public static OperationResult Ok(string? message = null) => new(true, null, message);
    public static OperationResult Fail(string code, string message) => new(false, code, message);
}
