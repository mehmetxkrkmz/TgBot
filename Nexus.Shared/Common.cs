/// <summary>
/// Result object for operations that can succeed or fail
/// </summary>
public record OperationResult
{
    public bool IsSuccess { get; init; }
    public string? ErrorMessage { get; init; }
    public int ErrorCode { get; init; }

    public static OperationResult Success() => new() { IsSuccess = true };
    public static OperationResult Failure(string errorMessage, int errorCode = 0) => new() { IsSuccess = false, ErrorMessage = errorMessage, ErrorCode = errorCode };
}
