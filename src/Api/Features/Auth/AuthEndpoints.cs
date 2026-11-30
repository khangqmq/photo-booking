using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Antiforgery;

public record LoginRequest(
    string Email,
    string Password);

public static class AuthEndpoints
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
                SignInManager<IdentityUser> sm) =>
            {
                var result = await sm.PasswordSignInAsync(
                    request.Email,
                    request.Password,
                    isPersistent: false,
                    lockoutOnFailure: true);

                return result.Succeeded
                    ? Results.Ok()
                    : Results.Unauthorized();
            })
            .AddEndpointFilter<CsrfFilter>()
            .RequireRateLimiting("login");

        // Đăng xuất Admin.
        auth.MapPost("/logout",
            async (SignInManager<IdentityUser> sm) =>
            {
                await sm.SignOutAsync();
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
    }
}