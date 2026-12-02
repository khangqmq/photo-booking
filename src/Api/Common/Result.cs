public enum ErrorKind { Conflict, Invalid, NotFound }

public record Result<T>(T? Value, ErrorKind? Kind, string? Error = null,
    Dictionary<string, string[]>? FieldErrors = null)
{
    public bool IsSuccess => Kind is null;
    public static Result<T> Ok(T value) => new(value, null);
    public static Result<T> Fail(string error, ErrorKind kind = ErrorKind.Conflict) => new(default, kind, error);
    public static Result<T> NotFound() => new(default, ErrorKind.NotFound);
    public static Result<T> Invalid(Dictionary<string, string[]> errors) =>
        new(default, ErrorKind.Invalid, FieldErrors: errors);
}
