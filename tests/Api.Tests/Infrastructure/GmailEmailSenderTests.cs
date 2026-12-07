using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using MimeKit;

public class GmailEmailSenderTests
{
    [Fact]
    public async Task Refreshes_access_token_and_sends_the_booking_email()
    {
        var handler = new GoogleHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);
        await Sender(http).SendAsync("customer@example.com", "Xác nhận đặt lịch", "Giờ chụp 10:00", default);

        Assert.Equal(2, handler.RequestCount);
        Assert.Equal("studio@gmail.com", handler.Message!.From.Mailboxes.Single().Address);
        Assert.Equal("customer@example.com", handler.Message.To.Mailboxes.Single().Address);
        Assert.Equal("Xác nhận đặt lịch", handler.Message.Subject);
        Assert.Equal("Giờ chụp 10:00", handler.Message.TextBody?.TrimEnd('\r', '\n'));
    }

    [Fact]
    public async Task Gmail_rejection_is_reported_as_a_send_failure()
    {
        using var http = new HttpClient(new GoogleHandler(HttpStatusCode.Forbidden));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            Sender(http).SendAsync("customer@example.com", "Booking", "Details", default));
        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
    }

    private static GmailEmailSender Sender(HttpClient http) => new(http, Options.Create(new EmailOptions
    {
        From = "Studio <studio@gmail.com>",
        GmailClientId = "test-client",
        GmailClientSecret = "test-secret",
        GmailRefreshToken = "test-refresh",
    }));

    private sealed class GoogleHandler(HttpStatusCode sendStatus) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public MimeMessage? Message { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            if (++RequestCount == 1)
            {
                Assert.Equal("https://oauth2.googleapis.com/token", request.RequestUri!.AbsoluteUri);
                var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
                Assert.Equal("refresh_token", form["grant_type"].ToString());
                Assert.Equal("test-client", form["client_id"].ToString());
                Assert.Equal("test-secret", form["client_secret"].ToString());
                Assert.Equal("test-refresh", form["refresh_token"].ToString());
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "test-access" }) };
            }

            Assert.Equal("https://gmail.googleapis.com/gmail/v1/users/me/messages/send", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer test-access", request.Headers.Authorization?.ToString());
            var payload = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            using var raw = new MemoryStream(WebEncoders.Base64UrlDecode(payload.GetProperty("raw").GetString()!));
            Message = await MimeMessage.LoadAsync(raw, ct);
            return new(sendStatus);
        }
    }
}
