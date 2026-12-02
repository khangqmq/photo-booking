using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;
using Xunit;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net;
using System.Net.Http.Json;

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory> { }

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Test-Admin-Pass-123!";
    public const string CustomerPassword = "Test-Customer-Pass-123!";

    // Nếu báo WithImage đã lỗi thời: dùng new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
    private readonly MsSqlContainer _sql = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    private int _week = 1;

    public int ServiceId { get; private set; }

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();

        // Dùng database riêng thay vì master; EF sẽ tự tạo khi migrate
        var cs = new SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = "photobooking_test",
        }.ConnectionString;

        Environment.SetEnvironmentVariable("ConnectionStrings__Default", cs);
        Environment.SetEnvironmentVariable("Database__MigrateOnStartup", "true");
        Environment.SetEnvironmentVariable("Admin__Email", AdminEmail);
        Environment.SetEnvironmentVariable("Admin__Password", AdminPassword);
        Environment.SetEnvironmentVariable("RateLimit__BookingPermitLimit", "100000");
        Environment.SetEnvironmentVariable("RateLimit__LoginPermitLimit", "100000");
        // Truy cập Services sẽ khởi động app: migrate và tạo tài khoản admin
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var service = new Service
        {
            Name = "Chân dung",
            Description = "",
            DurationMinutes = 60,
            Price = 500_000,
            IsActive = true,
        };
        db.Services.Add(service);

        // Thứ Hai đến Thứ Bảy, 09:00–17:00
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                                    DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday })
        {
            db.WorkingHours.Add(new WorkingHour
            {
                Day = day,
                Start = new TimeOnly(9, 0),
                End = new TimeOnly(17, 0),
            });
        }

        await db.SaveChangesAsync();
        ServiceId = service.Id;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Môi trường riêng: không chạy seed/OpenAPI của Development
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ITurnstileVerifier>();
            services.AddSingleton<
                ITurnstileVerifier,
                FakeTurnstileVerifier>();
            // Tắt worker nền (gửi email, nhắc lịch) để test không phụ thuộc SMTP
            var workers = services
                .Where(d => d.ServiceType == typeof(IHostedService)
                         && d.ImplementationType?.Assembly == typeof(Program).Assembly)
                .ToList();
            foreach (var w in workers) services.Remove(w);
        });
    }

    // Mỗi lần gọi trả về một ngày Thứ Hai khác nhau, nên các test không giẫm lên nhau
    public DateTime UniqueSlot(int hourVn = 10, int minute = 0) =>
        TestData.MondayAt(Interlocked.Increment(ref _week), hourVn, minute);

    public async Task<HttpClient> CustomerClientAsync(string? email = null, bool withProfile = true)
    {
        var client = CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        await TestData.SetCsrfAsync(client);
        var registration = await client.PostAsJsonAsync("/api/customer/register", new
        {
            email = email ?? $"{Guid.NewGuid():N}@example.com",
            password = CustomerPassword,
            name = withProfile ? "Nguyễn An" : null,
            phone = withProfile ? "0912345678" : null,
        });
        Assert.Equal(HttpStatusCode.NoContent, registration.StatusCode);
        await TestData.SetCsrfAsync(client);
        return client;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
    }
}
