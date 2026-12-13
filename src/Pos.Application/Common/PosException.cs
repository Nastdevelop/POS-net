namespace Pos.Application.Common;

public class PosException : Exception
{
    public PosException(int statusCode, string message, IDictionary<string, string[]>? errors = null)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors;
    }

    public int StatusCode { get; }

    public IDictionary<string, string[]>? Errors { get; }

    public static PosException Validation(IDictionary<string, string[]> errors) =>
        new(StatusCodes.Status400BadRequest, "One or more validation errors occurred.", errors);

    public static PosException NotFound(string message = "Resource not found.") =>
        new(StatusCodes.Status404NotFound, message);

    public static PosException Conflict(string message) =>
        new(StatusCodes.Status409Conflict, message);

    public static PosException Forbidden(string message = "You are not allowed to perform this action.") =>
        new(StatusCodes.Status403Forbidden, message);

    public static PosException Unauthorized(string message = "Unauthorized.") =>
        new(StatusCodes.Status401Unauthorized, message);
}

internal static class StatusCodes
{
    public const int Status400BadRequest = 400;
    public const int Status401Unauthorized = 401;
    public const int Status403Forbidden = 403;
    public const int Status404NotFound = 404;
    public const int Status409Conflict = 409;
}
