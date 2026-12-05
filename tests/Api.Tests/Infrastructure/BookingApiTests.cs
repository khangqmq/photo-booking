using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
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
    public async Task Fourth_active_booking_gets_one_discount_even_with_concurrent_requests()
    {
        using var client = await f.CustomerClientAsync();
        var quotePath = $"/api/bookings/quote?serviceId={f.ServiceId}";
        async Task<decimal?> DiscountAsync()
        {
            var quote = await client.GetFromJsonAsync<JsonElement>(quotePath);
            var discount = quote.GetProperty("loyaltyDiscount");
            return discount.ValueKind == JsonValueKind.Null ? null : discount.GetDecimal();
        }
        Task<HttpResponseMessage> BookAsync(DateTime start) =>
            client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, start));

        var cancelled = await BookAsync(f.UniqueSlot());
        (await client.PostAsync(cancelled.Headers.Location + "/cancel", null)).EnsureSuccessStatusCode();
        for (var i = 0; i < 2; i++)
            (await BookAsync(f.UniqueSlot())).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await DiscountAsync()).ShouldBeNull();
        (await BookAsync(f.UniqueSlot())).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await DiscountAsync()).ShouldBe(50_000m);
        (await NewClient().GetAsync(quotePath)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var responses = await Task.WhenAll(BookAsync(f.UniqueSlot()), BookAsync(f.UniqueSlot()));
        responses.Select(response => response.StatusCode).ShouldAllBe(status => status == HttpStatusCode.Created);
        var orders = await Task.WhenAll(responses.Select(response => response.Content.ReadFromJsonAsync<JsonElement>()));
        var totals = orders.Select(order => order.GetProperty("pricing").GetProperty("total").GetDecimal());
        totals.Order().ShouldBe([450_000m, 500_000m]);
        (await DiscountAsync()).ShouldBeNull();

        var currentQuote = (await client.GetFromJsonAsync<BookingQuoteDto>(quotePath))!;
        var staleOrder = new CreateBookingRequest(f.ServiceId, f.UniqueSlot(), "Test", "0901234567", null,
            "test-pass-token", ExpectedTotal: 450_000m,
            ExpectedOvertimePer10Minutes: currentQuote.OvertimePer10Minutes);
        (await client.PostAsJsonAsync("/api/bookings", staleOrder)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var discountedOrder = Array.FindIndex(orders,
            order => order.GetProperty("pricing").GetProperty("total").GetDecimal() == 450_000m);
        (await client.PostAsync(responses[discountedOrder].Headers.Location + "/cancel", null)).EnsureSuccessStatusCode();
        (await DiscountAsync()).ShouldBe(50_000m);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    public async Task Booking_hides_every_overlapping_slot(DateTimeKind inputKind)
    {
        using var client = await f.CustomerClientAsync();
        var start = f.UniqueSlot(10);

        (await TestData.SlotsAsync(client, start, f.ServiceId)).ShouldContain(start);

        var input = inputKind == DateTimeKind.Local ? start.ToLocalTime() : DateTime.SpecifyKind(start, inputKind);
        var res = await client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, input));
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
        using var client = await f.CustomerClientAsync();
        using var other = await f.CustomerClientAsync();
        var start = f.UniqueSlot(14);

        var tasks = Enumerable.Range(0, 10).Select(i =>
            (i % 2 == 0 ? client : other).PostAsJsonAsync("/api/bookings",
                TestData.BookingRequest(f.ServiceId, start)));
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
        using var client = await f.CustomerClientAsync();
        var start = f.UniqueSlot(10);

        (await client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, start)))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        (await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, start.AddMinutes(30))))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, start.AddHours(1))))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Time_that_is_not_on_the_30_minute_grid_is_rejected()
    {
        using var client = await f.CustomerClientAsync();
        var res = await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, f.UniqueSlot(10, 15)));

        res.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_input_returns_400()
    {
        using var client = await f.CustomerClientAsync();
        var res = await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(f.ServiceId, f.UniqueSlot(10), name: "", phone: "123"));

        res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Customer_can_cancel_with_token_and_slot_is_freed()
    {
        using var client = await f.CustomerClientAsync();
        var start = f.UniqueSlot(10);

        var created = await client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(f.ServiceId, start));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var token = TokenFrom(created);
        (await created.Content.ReadFromJsonAsync<BookingDto>())!.ManageToken.ShouldBe(token);

        using var guest = NewClient();
        (await guest.GetAsync("/api/bookings/manage/" + token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var lowerCaseToken = token.ToLowerInvariant();
        (await guest.GetAsync("/api/bookings/manage/" + lowerCaseToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TestData.SlotsAsync(client, start, f.ServiceId)).ShouldNotContain(start);

        var cancel = await guest.PostAsync("/api/bookings/manage/" + lowerCaseToken + "/cancel", null);
        cancel.IsSuccessStatusCode.ShouldBeTrue();

        (await TestData.SlotsAsync(client, start, f.ServiceId)).ShouldContain(start);
    }

    [Fact]
    public async Task Visitors_can_browse_but_booking_requires_a_customer_session_and_csrf()
    {
        using var guest = NewClient();
        var start = f.UniqueSlot();
        (await guest.GetAsync("/api/services")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TestData.SlotsAsync(guest, start, f.ServiceId)).ShouldContain(start);
        var request = TestData.BookingRequest(f.ServiceId, start);
        (await guest.PostAsJsonAsync("/api/bookings", request)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var customer = await f.CustomerClientAsync();
        customer.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        (await customer.PostAsJsonAsync("/api/bookings", request)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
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
