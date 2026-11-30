using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
using Microsoft.Extensions.Caching.Hybrid;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) =>
    cfg.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console());

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(tags: ["ready"]);
builder.Services.AddIdentityCore<IdentityUser>(o =>
    {
        o.Password.RequiredLength = 12;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Admin", p => p.RequireRole("Admin"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AvailabilityService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddHttpClient<
    ITurnstileVerifier,
    TurnstileVerifier>();

builder.Services.AddCors(o => o.AddPolicy("web", p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>()!)
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var bookingLimit = builder.Configuration.GetValue("RateLimit:BookingPermitLimit", 5);
var loginLimit = builder.Configuration.GetValue("RateLimit:LoginPermitLimit", 5);

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("booking", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = bookingLimit,
            Window = TimeSpan.FromMinutes(1),
        }));
    o.AddPolicy("login", ctx =>
    RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = loginLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddHostedService<EmailWorker>();
builder.Services.AddHostedService<ReminderWorker>();

var trustedProxyIp =
    builder.Configuration["ReverseProxy:KnownIp"];

if (!string.IsNullOrWhiteSpace(trustedProxyIp))
{
    builder.Services.Configure<ForwardedHeadersOptions>(
        options =>
        {
            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor |
                ForwardedHeaders.XForwardedProto;

            options.KnownProxies.Add(
                IPAddress.Parse(trustedProxyIp));
        });
}

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
});
builder.Services.AddHybridCache();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;

    var knownIp = builder.Configuration["ReverseProxy:KnownIp"];

    if (IPAddress.TryParse(knownIp, out var proxyIp))
    {
        options.KnownProxies.Add(proxyIp);
    }
});

var app = builder.Build();

app.UseForwardedHeaders();

// Chỉ bật HSTS/HTTPS redirection ngoài Development.
// Khi triển khai sau reverse proxy, cần cấu hình
// forwarded headers trước các middleware này.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Security Headers
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;

    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] =
        "strict-origin-when-cross-origin";

    await next();
});

app.UseExceptionHandler();
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();
app.UseCors("web");
app.UseAntiforgery();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") });

var api = app.MapGroup("/api");

app.MapAuthEndpoints();
app.MapAdminEndpoints();

api.MapGet("/services",
    async (
        AppDbContext db,
        HybridCache cache,
        CancellationToken ct) =>
    {
        var services = await cache.GetOrCreateAsync(
            "services:active",

            async token => await db.Services
                .AsNoTracking()
                .Where(s => s.IsActive)
                .Select(s => new ServiceDto(
                    s.Id,
                    s.Name,
                    s.Description,
                    s.DurationMinutes,
                    s.Price))
                .ToListAsync(token),

            new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(5)
            },

            cancellationToken: ct
        );

        return Results.Ok(services);
    });

api.MapGet("/availability",
    async (DateOnly date, int serviceId, AvailabilityService svc, CancellationToken ct) =>
        TypedResults.Ok(await svc.GetSlotsAsync(date, serviceId, ct)));

api.MapPost("/bookings",
    async (
        CreateBookingRequest req,
        BookingService svc,
        ITurnstileVerifier turnstile,
        CancellationToken ct) =>
    {
        // 1. Xác minh CAPTCHA trước khi tạo booking
        var validCaptcha = await turnstile.VerifyAsync(
            req.TurnstileToken, ct);

        if (!validCaptcha)
        {
            return Results.Problem(
                "Xác minh CAPTCHA thất bại.",
                statusCode: 400);
        }

        // 2. CAPTCHA hợp lệ -> xử lý đặt lịch
        var result = await svc.CreateAsync(req, ct);

        if (!result.IsSuccess)
        {
            return Results.Problem(
                result.Error,
                statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Created(
            "/api/bookings/manage/" + result.Value!.ManageToken,
            BookingDto.From(result.Value));
    })
    .AddEndpointFilter<ValidationFilter<CreateBookingRequest>>()
    .RequireRateLimiting("booking");

api.MapGet("/bookings/manage/{token}",
    async (string token, AppDbContext db, CancellationToken ct) =>
    {
        var b = await db.Bookings.AsNoTracking().Include(x => x.Service)
            .FirstOrDefaultAsync(x => x.ManageToken == token, ct);
        return b is null ? Results.NotFound() : Results.Ok(BookingDto.From(b));
    });

api.MapPost("/bookings/manage/{token}/cancel",
    async (string token, BookingService svc, CancellationToken ct) =>
    {
        var r = await svc.CancelAsync(token, ct);
        if (r.IsSuccess) return Results.NoContent();
        return r.Error == BookingService.NotFound
            ? Results.NotFound()
            : Results.Problem(r.Error, statusCode: StatusCodes.Status409Conflict);
    })
    .RequireRateLimiting("booking");

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

using (var scope = app.Services.CreateScope())
{
    var sp = scope.ServiceProvider;
    if (app.Environment.IsDevelopment())
    {
        var db = sp.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        await DbSeeder.SeedAsync(db);
    }
    await AdminSeeder.SeedAsync(sp, app.Configuration);
}

app.Run();
public partial class Program { }