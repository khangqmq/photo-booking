using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

[Collection("api")]
public class CustomerApiTests(ApiFactory factory)
{
    [Fact]
    public async Task Customers_are_still_locked_after_repeated_wrong_passwords()
    {
        const string email = "customer-lockout@example.com";
        using var client = await factory.CustomerClientAsync(email);
        (await client.PostAsync("/api/customer/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await TestData.SetCsrfAsync(client);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await client.PostAsJsonAsync("/api/customer/login", new { email, password = "incorrect-password" }))
                .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        (await client.PostAsJsonAsync("/api/customer/login", new { email, password = ApiFactory.CustomerPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Registered_customer_can_sign_in_without_confirmation_and_book_with_account_email()
    {
        const string email = "customer-auth@example.com";
        using var client = await factory.CustomerClientAsync(email);
        (await client.PostAsync("/api/customer/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await TestData.SetCsrfAsync(client);
        var credentials = new { email, password = ApiFactory.CustomerPassword };
        (await client.PostAsJsonAsync("/api/customer/login", credentials)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var session = await client.GetFromJsonAsync<JsonElement>("/api/customer/session");
        session.GetProperty("email").GetString().ShouldBe(email);
        session.GetProperty("name").GetString().ShouldBe("Nguyễn An");
        session.GetProperty("phone").GetString().ShouldBe("0912345678");
        (await client.GetAsync("/api/admin/services")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await TestData.SetCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/bookings", new
        {
            serviceId = factory.ServiceId, startUtc = factory.UniqueSlot(), customerName = "Test",
            customerEmail = "other@example.com", customerPhone = "0901234567", turnstileToken = "test-pass-token"
        });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var booking = (await response.Content.ReadFromJsonAsync<BookingDto>())!;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.Bookings.SingleAsync(b => b.Id == booking.Id);
        saved.CustomerEmail.ShouldBe(email);
        (await db.EmailOutbox.Where(m => m.To == email).CountAsync()).ShouldBe(1);

        var history = (await client.GetFromJsonAsync<List<BookingDto>>("/api/customer/bookings"))!;
        history.Single().Id.ShouldBe(booking.Id);
        history[0].ManageToken.ShouldBeNull();
        var path = $"/api/customer/bookings/{booking.Id}";
        var detail = await client.GetFromJsonAsync<JsonElement>(path);
        detail.GetProperty("booking").GetProperty("customerName").GetString().ShouldBe("Test");
        detail.GetProperty("customerEmail").GetString().ShouldBe(email);
        detail.GetProperty("customerPhone").GetString().ShouldBe("0901234567");
        using var anotherCustomer = await factory.CustomerClientAsync();
        (await anotherCustomer.GetFromJsonAsync<List<BookingDto>>("/api/customer/bookings"))!.ShouldBeEmpty();
        (await anotherCustomer.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var guest = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        (await guest.GetAsync("/api/customer/bookings")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await guest.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Older_accounts_use_their_own_booking_contact_if_the_profile_is_empty()
    {
        using var client = await factory.CustomerClientAsync(withProfile: false);
        var slot = factory.UniqueSlot();
        (await client.PostAsJsonAsync("/api/bookings", TestData.BookingRequest(factory.ServiceId, slot)))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var session = await client.GetFromJsonAsync<JsonElement>("/api/customer/session");
        session.GetProperty("name").GetString().ShouldBe("Khách Test");
        session.GetProperty("phone").GetString().ShouldBe("0901234567");
    }

    [Fact]
    public async Task Customer_can_edit_contact_and_must_authorize_an_email_change()
    {
        const string email = "profile-update@example.com";
        const string newEmail = "updated-profile@example.com";
        using var client = await factory.CustomerClientAsync(email);
        var oldBookingResponse = await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(factory.ServiceId, factory.UniqueSlot()));
        oldBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var oldBooking = (await oldBookingResponse.Content.ReadFromJsonAsync<BookingDto>())!;
        var request = new { name = "Nguyễn Bình", phone = "0987654321", email = newEmail };
        const string path = "/api/customer/profile";

        (await client.PutAsJsonAsync(path, request)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync(path, new
        {
            request.name, request.phone, request.email, currentPassword = "wrong-password"
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync(path, new
        {
            request.name, request.phone, email = ApiFactory.AdminEmail, currentPassword = ApiFactory.CustomerPassword
        })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var original = await client.GetFromJsonAsync<CustomerProfile>("/api/customer/session");
        original!.Name.ShouldBe("Nguyễn An");
        original.Email.ShouldBe(email);

        var contact = await client.PutAsJsonAsync(path, new { request.name, request.phone, email });
        contact.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await contact.Content.ReadFromJsonAsync<CustomerProfile>();
        updated!.Name.ShouldBe(request.name);
        updated.Phone.ShouldBe(request.phone);

        var change = await client.PutAsJsonAsync(path, new
        {
            request.name, request.phone, request.email, currentPassword = ApiFactory.CustomerPassword
        });
        change.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetFromJsonAsync<CustomerProfile>("/api/customer/session"))!.Email.ShouldBe(newEmail);

        await TestData.SetCsrfAsync(client);
        var previousDetail = await client.GetFromJsonAsync<CustomerBookingDetail>($"/api/customer/bookings/{oldBooking.Id}");
        previousDetail!.CustomerEmail.ShouldBe(email);
        var newBookingResponse = await client.PostAsJsonAsync("/api/bookings",
            TestData.BookingRequest(factory.ServiceId, factory.UniqueSlot()));
        newBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var newBooking = (await newBookingResponse.Content.ReadFromJsonAsync<BookingDto>())!;
        var newDetail = await client.GetFromJsonAsync<CustomerBookingDetail>($"/api/customer/bookings/{newBooking.Id}");
        newDetail!.CustomerEmail.ShouldBe(newEmail);
        (await client.PostAsync("/api/customer/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await TestData.SetCsrfAsync(client);
        (await client.PostAsJsonAsync("/api/customer/login", new { email, password = ApiFactory.CustomerPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/customer/login", new { email = newEmail, password = ApiFactory.CustomerPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
