using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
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

    [Fact]
    public async Task Gallery_serves_uploaded_images_publicly_and_only_admin_can_change_them()
    {
        const string publicPath = "/api/gallery";
        const string adminPath = "/api/admin/gallery";
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aY1kAAAAASUVORK5CYII=");
        using var admin = await LoginAsync();
        using var customer = await f.CustomerClientAsync();
        using var guest = Anonymous();

        (await guest.GetAsync(publicPath)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await customer.PostAsync(adminPath + "?name=test.png", new ByteArrayContent(png)))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var csrf = admin.DefaultRequestHeaders.GetValues("X-XSRF-TOKEN").Single();
        admin.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        (await admin.PostAsync(adminPath + "?name=test.png", new ByteArrayContent(png)))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        admin.DefaultRequestHeaders.Add("X-XSRF-TOKEN", csrf);
        (await admin.PostAsync(adminPath + "?name=invalid.png", new StringContent("<svg/>")))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PostAsync(adminPath + "?name=large.png", new ByteArrayContent(new byte[5 * 1024 * 1024 + 1])))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var created = await admin.PostAsync(adminPath + "?name=test.png", new ByteArrayContent(png));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var url = created.Headers.Location!;
        var id = url.ToString().Split('/').Last();
        var image = await guest.GetAsync(url);
        image.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        (await image.Content.ReadAsByteArrayAsync()).ShouldBe(png);
        var list = await guest.GetStringAsync(publicPath);
        list.ShouldContain("test.png");
        list.ShouldNotContain(Convert.ToBase64String(png));
        (await customer.DeleteAsync($"{adminPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await admin.DeleteAsync($"{adminPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await guest.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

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
        using var customer = await f.CustomerClientAsync(email);
        var r = await customer.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, start));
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
    public async Task Startup_clears_admin_lockout_and_wrong_passwords_cannot_lock_admin_again()
    {
        using var scope = f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var admin = (await users.FindByEmailAsync(ApiFactory.AdminEmail))!;
        admin.LockoutEnabled = true;
        admin.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);
        admin.AccessFailedCount = 2;
        (await users.UpdateAsync(admin)).Succeeded.ShouldBeTrue();

        await AdminSeeder.SeedAsync(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<IConfiguration>());
        admin.LockoutEnabled.ShouldBeFalse();
        admin.LockoutEnd.ShouldBeNull();
        admin.AccessFailedCount.ShouldBe(0);

        using var client = Anonymous();
        await TestData.SetCsrfAsync(client);
        for (var attempt = 0; attempt < 6; attempt++)
        {
            (await client.PostAsJsonAsync("/api/auth/login", new
            {
                email = ApiFactory.AdminEmail, password = "incorrect-password"
            })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var verifyScope = f.Services.CreateScope();
        var verifyUsers = verifyScope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var afterFailures = (await verifyUsers.FindByEmailAsync(ApiFactory.AdminEmail))!;
        afterFailures.LockoutEnd.ShouldBeNull();
        afterFailures.AccessFailedCount.ShouldBe(0);
        using var signedIn = await LoginAsync();
        (await signedIn.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_can_open_booking_details_and_save_a_note_visible_to_the_customer()
    {
        using var customer = await f.CustomerClientAsync();
        var created = await customer.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, f.UniqueSlot()));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var booking = (await created.Content.ReadFromJsonAsync<BookingDto>())!;
        var adminPath = $"/api/admin/bookings/{booking.Id}";
        (await customer.GetAsync(adminPath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var admin = await LoginAsync();
        var details = (await admin.GetFromJsonAsync<AdminBookingDetail>(adminPath))!;
        details.Booking.Id.ShouldBe(booking.Id);
        const string note = "Vui lòng đến studio trước 10 phút.";
        var saved = await admin.PutAsJsonAsync(adminPath, new { version = details.Booking.Version, studioNote = note });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PutAsJsonAsync(adminPath, new { version = details.Booking.Version, studioNote = "Phiên bản cũ" }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var shown = (await customer.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/customer/bookings/{booking.Id}"))
            .GetProperty("booking");
        shown.GetProperty("studioNote").GetString().ShouldBe(note);
        using var guest = Anonymous();
        var managed = await guest.GetFromJsonAsync<System.Text.Json.JsonElement>(
            "/api/bookings/manage/" + booking.ManageToken);
        managed.GetProperty("studioNote").GetString().ShouldBe(note);
    }

    [Fact]
    public async Task Makeup_and_overtime_use_the_fees_quoted_when_the_customer_booked()
    {
        using var admin = await LoginAsync();
        using var customer = await f.CustomerClientAsync();
        const string feesPath = "/api/admin/booking-fees";
        (await customer.PutAsJsonAsync(feesPath, new { makeupFee = 120000, overtimePer10Minutes = 50000 }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await admin.PutAsJsonAsync(feesPath, new { makeupFee = 120000, overtimePer10Minutes = 50000 }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var request = new
        {
            serviceId = f.ServiceId, startUtc = f.UniqueSlot(), customerName = "Khách makeup",
            customerPhone = "0912345678", turnstileToken = "test-pass-token", makeup = true,
            expectedTotal = 620000, expectedOvertimePer10Minutes = 50000
        };
        var created = await customer.PostAsJsonAsync("/api/bookings", request);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var booking = (await created.Content.ReadFromJsonAsync<BookingDto>())!;
        booking.Pricing!.MakeupFee.ShouldBe(120000m);
        booking.Pricing.Total.ShouldBe(620000m);
        (await admin.PutAsJsonAsync(feesPath, new { makeupFee = 180000, overtimePer10Minutes = 90000 }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await customer.PostAsJsonAsync("/api/bookings", request)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var path = $"/api/admin/bookings/{booking.Id}";
        var pending = (await admin.GetFromJsonAsync<AdminBookingDetail>(path))!;
        (await admin.PutAsJsonAsync(path, new { pending.Booking.Version, actualEndUtc = pending.Booking.EndUtc.AddMinutes(11) }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var confirmedResponse = await admin.PostAsJsonAsync(path + "/confirm", new { pending.Booking.Version });
        confirmedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var confirmed = (await confirmedResponse.Content.ReadFromJsonAsync<AdminBookingDto>())!;
        (await admin.PutAsJsonAsync(path, new { confirmed.Version, actualEndUtc = confirmed.EndUtc.AddMinutes(11) }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await admin.PostAsJsonAsync(path + "/complete", new { confirmed.Version }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var actualStart = DateTime.UtcNow.Date.AddDays(-2).AddHours(17); // 00:00 giờ Việt Nam
        var date = DateOnly.FromDateTime(VietnamTime.FromUtc(actualStart)).ToString("yyyy-MM-dd");
        var revenuePath = $"/api/admin/revenue?from={date}&to={date}";
        (await customer.GetAsync(revenuePath)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var before = await admin.GetFromJsonAsync<System.Text.Json.JsonElement>(revenuePath);
        before.GetProperty("completedCount").GetInt32().ShouldBe(0);
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.Bookings.SingleAsync(b => b.Id == booking.Id);
            stored.StartUtc = actualStart;
            stored.EndUtc = stored.StartUtc.AddHours(1);
            await db.SaveChangesAsync();
        }

        var detail = (await admin.GetFromJsonAsync<AdminBookingDetail>(path))!;
        (await admin.PutAsJsonAsync(path, new { detail.Booking.Version, actualEndUtc = actualStart.AddMinutes(71) }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await customer.PostAsJsonAsync(path + "/complete", new { detail.Booking.Version }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var complete = await admin.PostAsJsonAsync(path + "/complete", new { detail.Booking.Version });
        complete.StatusCode.ShouldBe(HttpStatusCode.OK);
        var completed = (await complete.Content.ReadFromJsonAsync<AdminBookingDto>())!;
        completed.Status.ShouldBe("Completed");
        var earned = await admin.GetFromJsonAsync<System.Text.Json.JsonElement>(revenuePath);
        earned.GetProperty("totalRevenue").GetDecimal().ShouldBe(620000m);
        detail = (await admin.GetFromJsonAsync<AdminBookingDetail>(path))!;
        detail.Pricing.ActualEndUtc.ShouldBeNull();

        (await admin.PutAsJsonAsync(path, new { detail.Booking.Version, actualEndUtc = actualStart }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        foreach (var (minutes, blocks, total) in new[] { (60, 0, 620000m), (70, 1, 670000m), (71, 2, 720000m) })
        {
            var end = actualStart.AddMinutes(minutes);
            var response = await admin.PutAsJsonAsync(path, new { detail.Booking.Version, actualEndUtc = end });
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            detail = (await response.Content.ReadFromJsonAsync<AdminBookingDetail>())!;
            detail.Booking.Status.ShouldBe("Completed");
            detail.Pricing.OvertimeBlocks.ShouldBe(blocks);
            detail.Pricing.ActualEndUtc.ShouldBe(end);
            detail.Pricing.OvertimeMinutes.ShouldBe(minutes - 60);
            detail.Pricing.Total.ShouldBe(total);
        }

        var customerDetail = (await customer.GetFromJsonAsync<CustomerBookingDetail>($"/api/customer/bookings/{booking.Id}"))!;
        customerDetail.Booking.Pricing!.ActualEndUtc.ShouldBe(actualStart.AddMinutes(71));
        customerDetail.Booking.Pricing!.OvertimeFee.ShouldBe(100000m);
        customerDetail.Booking.Pricing.Total.ShouldBe(720000m);
        var revenue = await admin.GetFromJsonAsync<System.Text.Json.JsonElement>(revenuePath);
        revenue.GetProperty("totalRevenue").GetDecimal().ShouldBe(720000m);
        revenue.GetProperty("completedCount").GetInt32().ShouldBe(1);
        revenue.GetProperty("daily")[0].GetProperty("date").GetString().ShouldBe(date);
        using var revenueScope = f.Services.CreateScope();
        var revenueDb = revenueScope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await revenueDb.Bookings.Where(b => b.Id == booking.Id)
            .Select(b => b.RecognizedRevenue).SingleAsync()).ShouldBe(720000m);
    }

    [Fact]
    public void PostgreSql_stores_booking_and_identity_tables_in_the_application_schema()
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.ProviderName.ShouldBe("Npgsql.EntityFrameworkCore.PostgreSQL");
        db.Model.FindEntityType(typeof(Booking))!.GetSchema().ShouldBe("photobooking");
        db.Model.FindEntityType(typeof(Microsoft.AspNetCore.Identity.IdentityUser))!.GetSchema().ShouldBe("photobooking");
        db.Model.FindEntityType(typeof(Booking))!.FindProperty(nameof(Booking.Version))!.GetColumnName().ShouldBe("xmin");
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
