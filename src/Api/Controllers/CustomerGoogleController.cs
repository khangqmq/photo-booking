using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

public static class CustomerGoogleController
{
    private const string FlowCookie = "PhotoBooking.GoogleFlow";
    private const string FlowPath = "/api/customer/google";
    public const string CallbackPath = FlowPath + "/callback";
    private static readonly TimeSpan FlowLifetime = TimeSpan.FromMinutes(10);

    public static void MapCustomerGoogle(this RouteGroupBuilder customer)
    {
        customer.MapGet("/google/status", (SupabaseGoogleAuth google) => Results.Ok(new { enabled = google.Enabled }));
        customer.MapGet("/google", Start).RequireRateLimiting("login");
        customer.MapGet("/google/callback", FinishAsync).RequireRateLimiting("login");
    }

    private static IResult Start(string? returnTo, HttpContext context, SupabaseGoogleAuth google,
        IDataProtectionProvider protection)
    {
        SetResponseHeaders(context);
        if (!google.Enabled) return Failure("unavailable", returnTo);

        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var flow = Protector(protection).Protect(verifier + "|" + ReturnPath(returnTo), FlowLifetime);
        context.Response.Cookies.Append(FlowCookie, flow, FlowOptions(google.CallbackUrl!));
        return Results.Redirect(google.AuthorizeUrl(verifier));
    }

    private static async Task<IResult> FinishAsync(string? code, HttpContext context, SupabaseGoogleAuth google,
        IDataProtectionProvider protection, AuthService auth, CancellationToken ct)
    {
        SetResponseHeaders(context);
        if (!google.Enabled) return Failure("unavailable", null);

        var cookie = context.Request.Cookies[FlowCookie];
        context.Response.Cookies.Delete(FlowCookie, FlowOptions(google.CallbackUrl!));
        if (string.IsNullOrEmpty(cookie)) return Failure("failed", null);

        string[] flow;
        try { flow = Protector(protection).Unprotect(cookie).Split('|', 2); }
        catch (CryptographicException) { return Failure("failed", null); }
        if (flow.Length != 2) return Failure("failed", null);

        if (string.IsNullOrWhiteSpace(code) || code.Length > 256) return Failure("failed", flow[1]);
        var identity = await google.ExchangeAsync(code, flow[0], ct);
        if (identity is null) return Failure("failed", flow[1]);

        var result = await auth.SignInGoogleCustomerAsync(identity, ct);
        return result.IsSuccess
            ? Results.LocalRedirect(ReturnPath(flow[1]))
            : Failure(result.Kind == ErrorKind.Conflict ? "existing" : "failed", flow[1]);
    }

    private static ITimeLimitedDataProtector Protector(IDataProtectionProvider protection) =>
        protection.CreateProtector("PhotoBooking.SupabaseGoogle.v1").ToTimeLimitedDataProtector();

    private static CookieOptions FlowOptions(Uri callback) => new()
    {
        HttpOnly = true, Secure = callback.Scheme == "https", SameSite = SameSiteMode.Lax,
        Path = CallbackPath, MaxAge = FlowLifetime, IsEssential = true,
    };

    private static string ReturnPath(string? path)
    {
        const string detailPrefix = "/profile/bookings/";
        if (path == "/profile" || path?.StartsWith(detailPrefix, StringComparison.Ordinal) == true &&
            Guid.TryParseExact(path[detailPrefix.Length..], "D", out _)) return path;
        return "/";
    }

    private static IResult Failure(string status, string? returnTo) =>
        Results.LocalRedirect(QueryHelpers.AddQueryString("/account/login",
            new Dictionary<string, string?> { ["google"] = status, ["returnTo"] = ReturnPath(returnTo) }));

    private static void SetResponseHeaders(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
    }
}
