public static class HttpResults
{
    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult>? onSuccess = null)
    {
        if (result.IsSuccess)
            return onSuccess is null ? Results.Ok(result.Value) : onSuccess(result.Value!);

        if (result.FieldErrors is { } errors) return Results.ValidationProblem(errors);

        return result.Kind switch
        {
            ErrorKind.NotFound => Results.NotFound(),
            ErrorKind.Invalid => Results.Problem(result.Error, statusCode: StatusCodes.Status400BadRequest),
            _ => Results.Problem(result.Error, statusCode: StatusCodes.Status409Conflict)
        };
    }
}
