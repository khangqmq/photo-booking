using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;

public static class AuthController
{
    public static void MapAuthEndpoints(
        this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");

        // Cấp CSRF token cho frontend.
        auth.MapGet("/csrf",
            (HttpContext context, IAntiforgery antiforgery) =>
            {
                var tokens =
                    antiforgery.GetAndStoreTokens(context);

                context.Response.Cookies.Append(
                    "XSRF-TOKEN",
                    tokens.RequestToken!,
                    new CookieOptions
                    {
                        HttpOnly = false,
                        Secure = context.Request.IsHttps,
                        SameSite = SameSiteMode.Lax,
                        Path = "/",
                        IsEssential = true
                    });

                return Results.Ok(new
                {
                    token = tokens.RequestToken
                });
            });

        // Đăng nhập Admin.
        auth.MapPost("/login",
            async (
                LoginRequest request,
                AuthService service) =>
            {
                return await service.SignInAsync(request, "Admin")
                    ? Results.Ok()
                    : Results.Unauthorized();
            })
            .AddEndpointFilter<CsrfFilter>()
            .RequireRateLimiting("login");

        // Đăng xuất Admin.
        auth.MapPost("/logout",
            async (AuthService service) =>
            {
                await service.SignOutAsync();
                return Results.Ok();
            })
            .RequireAuthorization("Admin")
            .AddEndpointFilter<CsrfFilter>();

        // Thông tin Admin đang đăng nhập.
        auth.MapGet("/me",
            (ClaimsPrincipal user) =>
                Results.Ok(new
                {
                    email = user.Identity!.Name
                }))
            .RequireAuthorization("Admin");

        var customer = app.MapGroup("/api/customer");
        customer.MapCustomerGoogle();
        customer.MapGet("/session", async (HttpContext context, AuthService service, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var user = context.User;
            return Results.Ok(user.IsInRole("Customer") && user.FindFirstValue(ClaimTypes.NameIdentifier) is { } id
                ? await service.GetCustomerProfileAsync(id, ct)
                : new CustomerProfile(null, null, null));
        });

        customer.MapGet("/bookings", async (HttpContext context, BookingService service, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await service.ListForCustomerAsync(
                context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct));
        }).RequireAuthorization("Customer");

        customer.MapGet("/bookings/{id:guid}", async (Guid id, HttpContext context, BookingService service, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var booking = await service.FindForCustomerAsync(
                context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, ct);
            return booking is null ? Results.NotFound() : Results.Ok(booking);
        }).RequireAuthorization("Customer");

        customer.MapPut("/profile",
            async (UpdateCustomerProfileRequest request, HttpContext context, AuthService service, CancellationToken ct) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return (await service.UpdateCustomerProfileAsync(
                    context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, request, ct)).ToHttp();
            })
            .RequireAuthorization("Customer")
            .AddEndpointFilter<CsrfFilter>()
            .RequireRateLimiting("login");

        customer.MapPost("/register", async (RegisterCustomerRequest request, AuthService service, CancellationToken ct) =>
            (await service.RegisterCustomerAsync(request, ct)).ToHttp(_ => Results.NoContent()))
            .AddEndpointFilter<CsrfFilter>()
            .RequireRateLimiting("login");

        customer.MapPost("/login", async (LoginRequest request, AuthService service) =>
            await service.SignInAsync(request, "Customer")
                ? Results.NoContent()
                : Results.Problem("Email hoặc mật khẩu chưa đúng.", statusCode: StatusCodes.Status401Unauthorized))
            .AddEndpointFilter<CsrfFilter>()
            .RequireRateLimiting("login");

        customer.MapPost("/logout", async (AuthService service) =>
        {
            await service.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization("Customer").AddEndpointFilter<CsrfFilter>();
    }
}
