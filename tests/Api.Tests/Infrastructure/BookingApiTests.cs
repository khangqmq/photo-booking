using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

[Collection("api")]
public class BookingApiTests(ApiFactory f)
{
    static readonly WebApplicationFactoryClientOptions Https = new()
    {
        BaseAddress = new Uri("https://localhost"),
    };

    HttpClient NewClient() => f.CreateClient(Https);

    static string TokenFrom(HttpResponseMessage r) =>
        r.Headers.Location!.ToString().Split('/').Last();

    [Fact]
    public async Task Booking_hides_every_overlapping_slot()
    {
        var client = NewClient();
        var start = f.UniqueSlot(10);

        (await TestData.SlotsAsync(client, start, f.ServiceId)).ShouldContain(start);

        var res = await client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, start));
        res.StatusCode.ShouldBe(HttpStatusCode.Created);

        var after = await TestData.SlotsAsync(client, start, f.ServiceId);
        after.ShouldNotContain(start);
        after.ShouldNotContain(start.AddMinutes(30));    // 10:30–11:30 chồng lên
        after.ShouldNotContain(start.AddMinutes(-30));   // 9:30–10:30 chồng lên
        after.ShouldContain(start.AddHours(1));          // 11:00 vẫn trống
        after.ShouldContain(start.AddHours(-1));         // 9:00 vẫn trống
    }

    [Fact]
    public async Task Ten_simultaneous_requests_for_one_slot_produce_exactly_one_booking()
    {
        var client = NewClient();
        var start = f.UniqueSlot(14);

        var tasks = Enumerable.Range(0, 10).Select(i =>
            client.PostAsJsonAsync("/api/bookings",
                TestData.BookingRequest(f.ServiceId, start, email: $"u{i}@example.com")));
        var results = await Task.WhenAll(tasks);

        var codes = results.Select(r => r.StatusCode).ToList();
        codes.ShouldAllBe(c => c == HttpStatusCode.Created || c == HttpStatusCode.Conflict);
        codes.Count(c => c == HttpStatusCode.Created).ShouldBe(1);
        codes.Count(c => c == HttpStatusCode.Conflict).ShouldBe(9);

        // Kiểm tra trực tiếp trong database
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Bookings.CountAsync(b => b.StartUtc == start && b.Status != BookingStatus.Cancelled))
            .ShouldBe(1);
        (await db.BookingSlots.CountAsync(s => s.SlotStartUtc >= start && s.SlotStartUtc < start.AddHours(1)))
            .ShouldBe(2);   // gói 60 phút giữ 2 ô 30 phút
    }

    [Fact]
    public async Task Shifted_overlapping_booking_is_rejected_but_adjacent_one_is_accepted()
    {
        var client = NewClient();
        var start = f.UniqueSlot(10);

        (await client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, start)))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        (await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, start.AddMinutes(30), email: "b@example.com")))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, start.AddHours(1), email: "c@example.com")))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Time_that_is_not_on_the_30_minute_grid_is_rejected()
    {
        var res = await NewClient().PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, f.UniqueSlot(10, 15)));

        res.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_input_returns_400()
    {
        var res = await NewClient().PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, f.UniqueSlot(10), name: "", email: "khong-phai-email", phone: "123"));

        res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Customer_can_cancel_with_token_and_slot_is_freed()
    {
        var client = NewClient();
        var start = f.UniqueSlot(10);

        var created = await client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, start));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var token = TokenFrom(created);

        (await client.GetAsync("/api/bookings/manage/" + token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TestData.SlotsAsync(client, start, f.ServiceId)).ShouldNotContain(start);

        var cancel = await client.PostAsync("/api/bookings/manage/" + token + "/cancel", null);
        cancel.IsSuccessStatusCode.ShouldBeTrue();

        (await TestData.SlotsAsync(client, start, f.ServiceId)).ShouldContain(start);
    }

    [Fact]
    public async Task Cancel_less_than_24_hours_before_is_rejected()
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var id = Guid.NewGuid();

        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var start = DateTime.UtcNow.AddHours(5);
            db.Bookings.Add(new Booking
            {
                Id = id, ServiceId = f.ServiceId,
                StartUtc = start, EndUtc = start.AddHours(1), Status = BookingStatus.Confirmed,
                CustomerName = "Gấp", CustomerEmail = "gap@example.com", CustomerPhone = "0900000000",
                ManageToken = token,
            });
            await db.SaveChangesAsync();
        }

        var res = await NewClient().PostAsync("/api/bookings/manage/" + token + "/cancel", null);
        res.IsSuccessStatusCode.ShouldBeFalse();

        using var check = f.Services.CreateScope();
        var status = await check.ServiceProvider.GetRequiredService<AppDbContext>()
            .Bookings.Where(b => b.Id == id).Select(b => b.Status).SingleAsync();
        status.ShouldBe(BookingStatus.Confirmed);
    }

    [Fact]
    public async Task Unknown_token_returns_404()
    {
        (await NewClient().GetAsync("/api/bookings/manage/khong-ton-tai"))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}