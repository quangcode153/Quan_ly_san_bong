namespace BTLtruc_quan.Shared.DTOs;

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public bool IsSuccess => Success;
    public int StatusCode { get; set; } = 200;
    public string Message { get; set; } = string.Empty;
    public string? ErrorMessage => Success ? null : Message;
    public T? Data { get; set; }
    public List<string> Errors { get; set; } = new();

    public static ApiResponse<T> Ok(T data, string message = "Thao tác thành công.", int statusCode = 200)
    {
        return new ApiResponse<T>
        {
            Success = true,
            StatusCode = statusCode,
            Message = message,
            Data = data
        };
    }

    public static ApiResponse<T> Fail(string message, int statusCode = 400, List<string>? errors = null)
    {
        return new ApiResponse<T>
        {
            Success = false,
            StatusCode = statusCode,
            Message = message,
            Errors = errors ?? new List<string>()
        };
    }

    public static ApiResponse<T> Fail(string message, List<string>? errors)
        => Fail(message, 400, errors);
}

public class ApiResponse : ApiResponse<object>
{
    public static ApiResponse Ok(string message = "Thao tác thành công.")
    {
        return new ApiResponse
        {
            Success = true,
            Message = message
        };
    }

    public static new ApiResponse Fail(string message, List<string>? errors = null)
    {
        return new ApiResponse
        {
            Success = false,
            Message = message,
            Errors = errors ?? new List<string>()
        };
    }
}
