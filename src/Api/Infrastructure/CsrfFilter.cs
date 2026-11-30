using Microsoft.AspNetCore.Antiforgery;

public sealed class CsrfFilter(
    IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var method = context.HttpContext.Request.Method;

        // Các request chỉ đọc không cần CSRF token.
        if (HttpMethods.IsGet(method) ||
            HttpMethods.IsHead(method) ||
            HttpMethods.IsOptions(method))
        {
            return await next(context);
        }

        // Kiểm tra CSRF token ở phía server.
        var valid = await antiforgery.IsRequestValidAsync(
            context.HttpContext);

        if (!valid)
        {
            return Results.Problem(
                "CSRF token không hợp lệ hoặc đã hết hạn.",
                statusCode: 400);
        }

        return await next(context);
    }
}