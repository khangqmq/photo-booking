using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using MimeKit;

public sealed class GmailEmailSender(HttpClient http, IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.GmailClientId) ||
            string.IsNullOrWhiteSpace(settings.GmailClientSecret) ||
            string.IsNullOrWhiteSpace(settings.GmailRefreshToken))
            throw new InvalidOperationException("Gmail OAuth credentials are missing.");

        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(settings.From));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        using var raw = new MemoryStream();
        var format = FormatOptions.Default.Clone();
        format.NewLineFormat = NewLineFormat.Dos;
        await message.WriteToAsync(format, raw, ct);

        // shortcut: refreshes per email, cache access tokens if send volume grows.
        using var tokenRequest = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = settings.GmailClientId,
            ["client_secret"] = settings.GmailClientSecret,
            ["refresh_token"] = settings.GmailRefreshToken,
            ["grant_type"] = "refresh_token",
        });
        using var tokenResponse = await http.PostAsync("https://oauth2.googleapis.com/token", tokenRequest, ct);
        if (!tokenResponse.IsSuccessStatusCode)
            throw new HttpRequestException("Gmail OAuth token refresh failed.", null, tokenResponse.StatusCode);

        var token = await tokenResponse.Content.ReadFromJsonAsync<TokenResponse>(ct);
        if (string.IsNullOrWhiteSpace(token?.AccessToken))
            throw new InvalidOperationException("Google OAuth returned no access token.");

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/messages/send")
        {
            Content = JsonContent.Create(new { raw = WebEncoders.Base64UrlEncode(raw.ToArray()) }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string? AccessToken);
}
