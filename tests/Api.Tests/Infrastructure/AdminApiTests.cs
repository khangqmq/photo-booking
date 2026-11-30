using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using Xunit;

[Collection("api")]
public class AdminApiTests(ApiFactory f)
{
    static readonly WebApplicationFactoryClientOptions Https = new()
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = true,
    };

    HttpClient Anonymous() => f.CreateClient(Https);

    async Task<HttpClient> LoginAsync()
    {
        var client = f.CreateClient(Https);

        // Token cho request đăng nhập.
        await TestData.SetCsrfAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = ApiFactory.AdminEmail,
                password = ApiFactory.AdminPassword
            });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Sau đăng nhập, danh tính đã thay đổi.
        // Lấy token mới cho các thao tác Admin.
        await TestData.SetCsrfAsync(client);

        return client;
    }

    async Task<(DateTime start, string email)> CreateBookingAsync()
    {
        var start = f.UniqueSlot(10);
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        var r = await f.CreateClient(Https).PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, start, email: email));
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (start, email);
    }

    static async Task<AdminBookingDto> FindAsync(HttpClient admin, DateTime start, string email)
    {
        var d = TestData.VnDate(start).ToString("yyyy-MM-dd");
        var list = await admin.GetFromJsonAsync<List<AdminBookingDto>>(
            $"/api/admin/bookings?from={d}&to={d}");
        return list!.Single(b => b.CustomerEmail == email);
    }

    [Theory]
    [InlineData("/api/admin/services")]
    [InlineData("/api/admin/bookings?from=2026-12-01&to=2026-12-07")]
    [InlineData("/api/admin/working-hours")]
    [InlineData("/api/admin/time-off")]
    public async Task Admin_endpoints_require_login(string url)
    {
        (await Anonymous().GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }


    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        // Tạo một HttpClient duy nhất.
        using var client = Anonymous();

        // Lấy CSRF token và cookie trước khi đăng nhập.
        await TestData.SetCsrfAsync(client);

        // Gửi yêu cầu đăng nhập với mật khẩu sai.
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = "khong-co@test.local",
                password = "sai-mat-khau"
            });

        // Có CSRF hợp lệ nhưng thông tin đăng nhập sai
        // thì phải trả về 401 Unauthorized.
        response.StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized);
    }


    [Fact]
    public async Task After_login_me_and_admin_endpoints_work()
    {
        var admin = await LoginAsync();

        (await admin.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.GetAsync("/api/admin/services")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Confirm_changes_status_and_a_stale_version_is_rejected()
    {
        var admin = await LoginAsync();
        var (start, email) = await CreateBookingAsync();
        var original = await FindAsync(admin, start, email);
        original.Status.ShouldBe("Pending");

        var confirm = await admin.PostAsJsonAsync(
            $"/api/admin/bookings/{original.Id}/confirm", new { version = original.Version });
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK);
        var confirmed = (await confirm.Content.ReadFromJsonAsync<AdminBookingDto>())!;
        confirmed.Status.ShouldBe("Confirmed");
        confirmed.Version.ShouldNotBe(original.Version);

        // Hủy bằng version cũ: bị chặn bởi kiểm tra sửa đồng thời
        var stale = await admin.PostAsJsonAsync(
            $"/api/admin/bookings/{original.Id}/cancel", new { version = original.Version, reason = "" });
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Hủy bằng version mới: thành công và nhả giờ
        var cancel = await admin.PostAsJsonAsync(
            $"/api/admin/bookings/{original.Id}/cancel", new { version = confirmed.Version, reason = "Test" });
        cancel.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TestData.SlotsAsync(admin, start, f.ServiceId)).ShouldContain(start);
    }

    [Fact]
    public async Task Time_off_hides_slots_and_reports_conflicting_bookings()
    {
        var admin = await LoginAsync();
        var (start, _) = await CreateBookingAsync();
        var date = TestData.VnDate(start).ToString("yyyy-MM-dd");

        var add = await admin.PostAsJsonAsync("/api/admin/time-off",
            new { fromDate = date, toDate = date, reason = "Test nghỉ" });
        add.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = (await add.Content.ReadFromJsonAsync<TimeOffResult>())!;
        result.Conflicts.Count.ShouldBe(1);   // đơn đã đặt ở ngày này, không bị tự hủy

        (await TestData.SlotsAsync(admin, start, f.ServiceId)).ShouldBeEmpty();

        (await admin.DeleteAsync($"/api/admin/time-off/{result.TimeOff.Id}"))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TestData.SlotsAsync(admin, start, f.ServiceId)).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Service_duration_must_be_a_multiple_of_30_minutes()
    {
        var admin = await LoginAsync();

        var bad = await admin.PostAsJsonAsync("/api/admin/services",
            new { name = "Gói lẻ", description = "", durationMinutes = 45, price = 100000, isActive = true });
        bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var good = await admin.PostAsJsonAsync("/api/admin/services",
            new { name = "Gói hợp lệ", description = "", durationMinutes = 90, price = 100000, isActive = true });
        good.StatusCode.ShouldBe(HttpStatusCode.Created);
    }
}